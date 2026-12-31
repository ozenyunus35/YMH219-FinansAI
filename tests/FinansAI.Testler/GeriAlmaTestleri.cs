using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka.Kategori;

namespace FinansAI.Testler;

public class GeriAlmaTestleri : OrtamliTest
{
    private int _banka, _nakit, _market, _yemek;

    private async Task GirisAsync()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        _nakit = (await O.Hesaplar.ListeleAsync()).Single().Hesap.Id;
        _banka = await O.Hesaplar.EkleAsync(new BankaHesabi("Banka", acilisBakiyesi: 10_000));
        var kategoriler = await O.Kategoriler.ListeleAsync();
        (_market, _yemek) = (kategoriler.Single(k => k.Ad == "Market").Id, kategoriler.Single(k => k.Ad == "Yemek").Id);
    }

    private Task<int> Gider(decimal tutar, string aciklama = "Migros", int? kategori = null, string[]? etiketler = null) =>
        O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, _banka, tutar, O.Bugun, aciklama, kategori ?? _market, Not: "not", Etiketler: etiketler));

    private Task<List<IslemSatiri>> Islemler() => O.Islemler.ListeleAsync(new IslemFiltresi());

    private async Task<decimal> Bakiye(int hesap) => (await O.Hesaplar.ListeleAsync(true)).Single(h => h.Hesap.Id == hesap).Bakiye;

    [Fact]
    public async Task Silinen_islem_butun_bilgileriyle_geri_gelir()
    {
        await GirisAsync();
        var id = await Gider(250, etiketler: ["tatil", "ev"]);
        var once = (await Islemler()).Single();
        var geriAl = await O.Islemler.SilAsync(id);
        Assert.Empty(await Islemler());
        Assert.Equal(10_000, await Bakiye(_banka));

        await geriAl.UygulaAsync();
        var sonra = (await Islemler()).Single();
        Assert.Equal(once with { Id = sonra.Id }, sonra);
        Assert.Equal(9_750, await Bakiye(_banka));
    }

    [Fact]
    public async Task Geri_al_iki_kez_basilinca_kayit_ikilenmez()
    {
        await GirisAsync();
        var geriAl = await O.Islemler.SilAsync(await Gider(100));
        await Task.WhenAll(geriAl.UygulaAsync(), geriAl.UygulaAsync());
        await geriAl.UygulaAsync();
        Assert.Single(await Islemler());
        Assert.True(geriAl.Kullanildi);
    }

    [Fact]
    public async Task Silinen_transfer_iki_hesabi_da_eski_haline_getirir()
    {
        await GirisAsync();
        var id = await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Transfer, _banka, 400, O.Bugun, "ATM", KarsiHesapId: _nakit));
        await (await O.Islemler.SilAsync(id)).UygulaAsync();
        Assert.Equal((9_600m, 400m), (await Bakiye(_banka), await Bakiye(_nakit)));
    }

    [Fact]
    public async Task Para_bu_arada_harcandiysa_geri_alma_reddedilir_ve_yeniden_denenebilir()
    {
        await GirisAsync();
        var geriAl = await O.Islemler.SilAsync(await Gider(6_000));
        var arada = await Gider(9_000, "Laptop");
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => geriAl.UygulaAsync());
        Assert.Single(await Islemler());

        await O.Islemler.SilAsync(arada);
        await geriAl.UygulaAsync();
        Assert.Equal(4_000, await Bakiye(_banka));
    }

    [Fact]
    public async Task Kategorisi_silinen_islem_kategorisiz_geri_gelir()
    {
        await GirisAsync();
        var kategori = await O.Kategoriler.EkleAsync("Geçici", KategoriTuru.Gider, "#FFFFFF", "tag");
        var geriAl = await O.Islemler.SilAsync(await Gider(10, kategori: kategori));
        await O.Kategoriler.SilAsync(kategori);
        await geriAl.UygulaAsync();
        Assert.Null((await Islemler()).Single().KategoriId);
    }

    [Fact]
    public async Task Butce_hedef_ve_duzenli_odeme_geri_gelir()
    {
        await GirisAsync();
        await O.Butceler.KaydetAsync(_market, O.Bugun.Year, O.Bugun.Month, 3_000, 70);
        var butce = (await O.Butceler.DurumAsync(O.Bugun.Year, O.Bugun.Month)).Single();
        await (await O.Butceler.SilAsync(butce.Id)).UygulaAsync();
        Assert.Equal(butce with { Id = 0 }, (await O.Butceler.DurumAsync(O.Bugun.Year, O.Bugun.Month)).Single() with { Id = 0 });

        var hedef = await O.Hedefler.EkleAsync("Tatil", 30_000, O.Bugun.AddMonths(6), "#F59E0B");
        await O.Hedefler.KatkiEkleAsync(hedef, 5_000);
        await O.Hedefler.KatkiEkleAsync(hedef, -1_000);
        await (await O.Hedefler.SilAsync(hedef)).UygulaAsync();
        var gelen = Assert.Single(await O.Hedefler.ListeleAsync());
        Assert.Equal(("Tatil", 4_000m, 2), (gelen.Ad, gelen.Biriken, gelen.Katkilar.Count));

        var odeme = await O.Abonelikler.EkleAsync("Netflix", 200, OdemePeriyodu.Aylik, O.Bugun.AddMonths(-2), _banka, _yemek);
        await O.Abonelikler.VadesiGelenleriIsleAsync();
        var once = (await O.Abonelikler.ListeleAsync()).Single();
        await (await O.Abonelikler.SilAsync(odeme)).UygulaAsync();
        var sonra = Assert.Single(await O.Abonelikler.ListeleAsync());
        Assert.Equal((once.SonrakiOdeme, once.OdenenSayisi, true, (int?)_yemek), (sonra.SonrakiOdeme, sonra.OdenenSayisi, sonra.Aktif, sonra.KategoriId));
        // Geri gelen ödeme, daha önce işlenenleri bir daha yazmaz.
        Assert.Equal(0, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
    }

    [Fact]
    public async Task Silinen_borc_odemelerine_yeniden_baglanir()
    {
        await GirisAsync();
        var id = await O.Borclar.EkleAsync(new Borc("Ali", BorcYonu.Borcum, 1_000, 3, O.Bugun, "telefon"));
        await O.Borclar.TaksitOdeAsync(id, 1, _banka);
        await O.Borclar.TaksitOdeAsync(id, 2, _banka);
        var geriAl = await O.Borclar.SilAsync(id);
        // Borç yokken ilk ödemenin hesap hareketi sıradan bir işlem gibi silinebilir.
        await O.Islemler.SilAsync((await Islemler()).Single(i => i.Aciklama.Contains("1.")).Id);

        await geriAl.UygulaAsync();
        var borc = Assert.Single(await O.Borclar.ListeleAsync());
        Assert.Equal((1_000m, 333.34m, 2), (borc.Toplam, borc.Kalan, borc.Taksitler.Count(t => t.Odendi)));
        Assert.Null(borc.Taksitler.Single(t => t.Sira == 1).IslemId);
        Assert.Equal(IslemKaynagi.Taksit, (await Islemler()).Single().Kaynak);

        await O.Borclar.OdemeyiGeriAlAsync(borc.Id, 2);
        Assert.Empty(await Islemler());
        Assert.Equal(10_000, await Bakiye(_banka));
    }

    [Fact]
    public async Task Baska_kullanici_geri_alinan_kaydi_goremez()
    {
        await GirisAsync();
        await (await O.Islemler.SilAsync(await Gider(75))).UygulaAsync();
        await O.Kimlik.CikisYapAsync();
        await O.Kimlik.KayitOlAsync("ayse", "Ayşe", Ortam.Parola);
        Assert.Empty(await Islemler());
    }

    [Fact]
    public async Task Duzeltilen_kategori_ayni_yerin_diger_kayitlarina_uygulanir_ve_geri_alinir()
    {
        await GirisAsync();
        await Gider(10, "MİGROS 4412 ELAZIĞ", _yemek);
        await Gider(20, "Migros Sanal POS", _yemek);
        await Gider(30, "Migros", _market);
        await Gider(40, "Şok Market", _yemek);
        var benzer = new BenzerIslemler(O.Islemler);
        var idler = await benzer.BulAsync("Migros", IslemTuru.Gider, _market);
        Assert.Equal(2, idler.Count);

        var geriAl = await O.Islemler.TopluKategoriAsync(idler, _market);
        Assert.Empty(await benzer.BulAsync("Migros", IslemTuru.Gider, _market));
        Assert.Equal(3, (await Islemler()).Count(i => i.KategoriId == _market));
        Assert.Equal(_yemek, (await Islemler()).Single(i => i.Aciklama == "Şok Market").KategoriId);

        await geriAl.UygulaAsync();
        Assert.Equal(1, (await Islemler()).Count(i => i.KategoriId == _market));
    }

    [Fact]
    public async Task Gider_kategorisi_gelirlere_yazilmaz()
    {
        await GirisAsync();
        var gelir = await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gelir, _banka, 500, O.Bugun, "Migros iade"));
        await O.Islemler.TopluKategoriAsync([gelir], _market);
        Assert.Null((await Islemler()).Single().KategoriId);
        Assert.Empty(await new BenzerIslemler(O.Islemler).BulAsync("ab", IslemTuru.Gider, _market));
    }
}
