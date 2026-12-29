using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Testler;

public class ServisTestleri : OrtamliTest
{
    private int _banka, _nakit, _market, _yemek, _maas;

    private async Task GirisAsync(decimal bankaBakiyesi = 10_000)
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        _nakit = (await O.Hesaplar.ListeleAsync()).Single().Hesap.Id;
        _banka = await O.Hesaplar.EkleAsync(new BankaHesabi("Banka", acilisBakiyesi: bankaBakiyesi));
        var kategoriler = await O.Kategoriler.ListeleAsync();
        _market = kategoriler.Single(k => k.Ad == "Market").Id;
        _yemek = kategoriler.Single(k => k.Ad == "Yemek").Id;
        _maas = kategoriler.Single(k => k.Ad == "Maaş").Id;
    }

    private Task<int> Gider(decimal tutar, DateOnly? tarih = null, int? kategori = null, string aciklama = "Migros", int? hesap = null) =>
        O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, hesap ?? _banka, tutar, tarih ?? O.Bugun, aciklama, kategori ?? _market));

    private Task<int> Gelir(decimal tutar, DateOnly? tarih = null) =>
        O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gelir, _banka, tutar, tarih ?? O.Bugun, "Maaş", _maas));

    private async Task<decimal> Bakiye(int hesap) => (await O.Hesaplar.ListeleAsync(true)).Single(h => h.Hesap.Id == hesap).Bakiye;

    [Fact]
    public async Task Bakiye_kurusu_kurusuna_tutar()
    {
        await GirisAsync();
        await Gelir(0.10m);
        await Gelir(0.20m);
        await Gider(1234.56m);
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Transfer, _banka, 500, O.Bugun, "ATM", KarsiHesapId: _nakit));
        Assert.Equal(8265.74m, await Bakiye(_banka));
        Assert.Equal(500, await Bakiye(_nakit));
        Assert.Equal(8765.74m, (await O.Hesaplar.NetVarlikAsync()).Net);
    }

    [Fact]
    public async Task Olmayan_para_harcanamaz_ve_kayit_olusmaz()
    {
        await GirisAsync();
        var hata = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Gider(50, hesap: _nakit));
        Assert.Contains("50,00", hata.Message.Replace('.', ','));
        Assert.Empty(await O.Islemler.ListeleAsync(new IslemFiltresi()));
    }

    [Fact]
    public async Task Harcanmis_geliri_silmek_bakiyeyi_eksiye_dusuremez()
    {
        await GirisAsync(0);
        var gelir = await Gelir(1000);
        await Gider(800);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Islemler.SilAsync(gelir));
        Assert.Equal(200, await Bakiye(_banka));
    }

    [Fact]
    public async Task Islem_turu_degistirilerek_guncellenir()
    {
        await GirisAsync();
        var id = await Gider(300);
        await O.Islemler.GuncelleAsync(id, new IslemGirdisi(IslemTuru.Transfer, _banka, 250, O.Bugun, "Cüzdana", KarsiHesapId: _nakit));
        var satir = Assert.Single(await O.Islemler.ListeleAsync(new IslemFiltresi()));
        Assert.Equal((IslemTuru.Transfer, -250m, "Cüzdan"), (satir.Tur, satir.Tutar, satir.KarsiHesap));
        Assert.Equal(9750, await Bakiye(_banka));
        Assert.Equal(250, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Arama_turkce_harflere_duyarlidir()
    {
        await GirisAsync();
        await Gider(10, aciklama: "ISPARTA ŞIRINYER");
        await Gider(20, aciklama: "İzmir çayı");
        async Task<int> Ara(string metin) => (await O.Islemler.ListeleAsync(new IslemFiltresi(Arama: metin))).Count;
        Assert.Equal(1, await Ara("ısparta"));
        Assert.Equal(1, await Ara("izmir"));
        Assert.Equal(1, await Ara("ÇAYI"));
        Assert.Equal(2, await Ara("market"));
        Assert.Equal(0, await Ara("ankara"));
    }

    [Fact]
    public async Task Filtreler_birlikte_calisir_ve_etiketler_tekrarlanmaz()
    {
        await GirisAsync();
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, _banka, 10, O.Bugun, "a", _market, Etiketler: ["Tatil", "ev"]));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, _banka, 20, O.Bugun.AddDays(-40), "b", _market, Etiketler: ["tatil"]));
        await Gelir(100);
        Assert.Equal(2, (await O.Islemler.ListeleAsync(new IslemFiltresi(Arama: "tatil"))).Count);
        Assert.Single(await O.Islemler.ListeleAsync(new IslemFiltresi(O.Bugun.AddDays(-7), O.Bugun, IslemTuru.Gider)));
        await using var vt = O.Baglam(O.Oturum.Aktif!.KullaniciId);
        Assert.Equal(2, vt.Etiketler.Count());
    }

    [Fact]
    public async Task Doviz_hesabi_kurla_cevrilir_kur_yoksa_toplama_katilmaz()
    {
        await GirisAsync();
        await O.Hesaplar.EkleAsync(new BankaHesabi("Dolar", ParaBirimi.USD, 100));
        var once = await O.Hesaplar.NetVarlikAsync();
        Assert.Equal((10_000m, true), (once.Net, once.EksikKur));

        await O.Kurlar.GuncelleAsync();
        var sonra = await O.Hesaplar.NetVarlikAsync();
        Assert.Equal((14_012.34m, false), (sonra.Net, sonra.EksikKur));
    }

    [Fact]
    public async Task Dovizli_transfer_karsi_tutari_ister()
    {
        await GirisAsync();
        var dolar = await O.Hesaplar.EkleAsync(new BankaHesabi("Dolar", ParaBirimi.USD));
        var girdi = new IslemGirdisi(IslemTuru.Transfer, _banka, 4000, O.Bugun, "Dolar aldım", KarsiHesapId: dolar);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Islemler.EkleAsync(girdi));
        await O.Islemler.EkleAsync(girdi with { KarsiTutar = 99.70m });
        Assert.Equal(99.70m, await Bakiye(dolar));
    }

    [Fact]
    public async Task Hareketsiz_hesap_silinir_hareketli_hesap_arsivlenir()
    {
        await GirisAsync();
        await Gider(10);
        Assert.False(await O.Hesaplar.KaldirAsync(_banka));
        Assert.True(await O.Hesaplar.KaldirAsync(_nakit));
        Assert.Empty(await O.Hesaplar.ListeleAsync());
        Assert.Equal("Banka", Assert.Single(await O.Hesaplar.ListeleAsync(arsivDahil: true)).Hesap.Ad);
    }

    [Fact]
    public async Task Kategori_silinince_islem_kalir_kategorisiz_olur()
    {
        await GirisAsync();
        await Gider(10);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kategoriler.SilAsync(_yemek));
        await O.Kategoriler.SilAsync(_market);
        Assert.Equal("Kategorisiz", (await O.Islemler.ListeleAsync(new IslemFiltresi())).Single().Kategori);
    }

    [Fact]
    public async Task Ust_kategori_butcesi_alt_kategorileri_sayar_transferi_saymaz()
    {
        await GirisAsync();
        await O.Butceler.KaydetAsync(_yemek, 2026, 12, 1000);
        await Gider(600);
        await Gider(250, kategori: _yemek);
        await Gider(999, new DateOnly(2026, 11, 30));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Transfer, _banka, 500, O.Bugun, "ATM", KarsiHesapId: _nakit));
        var butce = Assert.Single(await O.Butceler.DurumAsync(2026, 12));
        Assert.Equal((850m, 85m, ButceDurumu.Yaklasti, 150m), (butce.Harcanan, butce.Yuzde, butce.Durum, butce.Kalan));

        await O.Butceler.KaydetAsync(_yemek, 2026, 12, 800);
        Assert.Equal(ButceDurumu.Asildi, (await O.Butceler.DurumAsync(2026, 12)).Single().Durum);
        Assert.Equal(1, await O.Butceler.OncekiAydanKopyalaAsync(2027, 1));
        Assert.Equal(0, await O.Butceler.OncekiAydanKopyalaAsync(2027, 1));
    }

    [Fact]
    public async Task Vadesi_gelen_abonelik_bir_kez_islenir()
    {
        await GirisAsync();
        await O.Abonelikler.EkleAsync("Netflix", 229.99m, OdemePeriyodu.Aylik, new DateOnly(2026, 10, 31), _banka, null);
        Assert.Equal(2, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
        Assert.Equal(0, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
        Assert.Equal([new(2026, 11, 30), new(2026, 10, 31)], (await O.Islemler.ListeleAsync(new IslemFiltresi())).Select(i => i.Tarih));
        O.Saat.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
        Assert.Equal(10_000 - 3 * 229.99m, await Bakiye(_banka));
    }

    [Fact]
    public async Task Bakiye_yetmezse_abonelik_uyari_verir_sonra_islenir()
    {
        await GirisAsync(100);
        await O.Abonelikler.EkleAsync("Kira", 500, OdemePeriyodu.Aylik, O.Bugun, _banka, null);
        var sonuc = await O.Abonelikler.VadesiGelenleriIsleAsync();
        Assert.Equal(0, sonuc.Islenen);
        Assert.Contains("Kira", Assert.Single(sonuc.Uyarilar));
        await Gelir(1000);
        Assert.Equal(1, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
    }

    [Fact]
    public async Task Yaklasan_odemeler_tarih_sirasiyla_gelir()
    {
        await GirisAsync();
        await O.Abonelikler.EkleAsync("Aylık", 10, OdemePeriyodu.Aylik, O.Bugun.AddDays(9), _banka, null);
        await O.Abonelikler.EkleAsync("Haftalık", 5, OdemePeriyodu.Haftalik, O.Bugun.AddDays(2), _banka, null);
        Assert.Equal(["Haftalık", "Haftalık", "Aylık"], (await O.Abonelikler.YaklasanlarAsync(10)).Select(y => y.Abonelik.Ad));
    }

    [Fact]
    public async Task Taksit_odemesi_hesaba_yansir_ve_geri_alinir()
    {
        await GirisAsync();
        var borc = await O.Borclar.EkleAsync(new Borc("Teknosa", BorcYonu.Borcum, 3000, 3, O.Bugun));
        await O.Borclar.TaksitOdeAsync(borc, 1, _banka);
        Assert.Equal(9000, await Bakiye(_banka));
        var islem = Assert.Single(await O.Islemler.ListeleAsync(new IslemFiltresi()));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Islemler.SilAsync(islem.Id));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Borclar.TaksitOdeAsync(borc, 1, _banka));
        Assert.Equal(9000, await Bakiye(_banka));

        await O.Borclar.OdemeyiGeriAlAsync(borc, 1);
        Assert.Equal(10_000, await Bakiye(_banka));
        Assert.Equal(3000, (await O.Borclar.ListeleAsync()).Single().Kalan);
    }

    [Fact]
    public async Task Alacak_tahsil_edilince_bakiye_artar()
    {
        await GirisAsync();
        var alacak = await O.Borclar.EkleAsync(new Borc("Mert", BorcYonu.Alacagim, 750, 1, O.Bugun));
        await O.Borclar.TaksitOdeAsync(alacak, 1, _nakit);
        Assert.Equal(750, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Aylik_ozet_ve_dagilim()
    {
        await GirisAsync();
        await Gelir(5000);
        await Gider(1000, new DateOnly(2026, 11, 15));
        await Gider(900);
        await Gider(300, kategori: _yemek);
        var ozet = await O.Analiz.OzetAsync(O.Bugun);
        Assert.Equal((5000m, 1200m, 76m, 20m), (ozet.BuAy.Gelir, ozet.BuAy.Gider, ozet.BuAy.TasarrufOrani, ozet.OncekiAyaGore));

        var dilim = Assert.Single(await O.Analiz.GiderDagilimiAsync(O.Bugun.AyinIlkGunu(), O.Bugun));
        Assert.Equal(("Yemek", 1200m, 100m), (dilim.Kategori, dilim.Tutar, dilim.Yuzde));
        Assert.Equal([0, 0, 0, 0, 1000, 1200], (await O.Analiz.AylikSeriAsync(6)).Select(a => a.Gider));
        Assert.Equal([10_000m, 9000m, 12_800m], (await O.Analiz.NetVarlikSerisiAsync(3)).Select(n => n.Net));
    }

    [Fact]
    public async Task Saglik_puani_sinirlar_icinde_kalir()
    {
        await GirisAsync();
        Assert.Null(await O.Analiz.SaglikAsync(await O.Hesaplar.NetVarlikAsync(), 0, []));
        for (var i = 1; i <= 3; i++)
        {
            await Gelir(10_000, O.Bugun.AddMonths(-i));
            await Gider(5000, O.Bugun.AddMonths(-i));
        }
        var saglik = (await O.Analiz.SaglikAsync(await O.Hesaplar.NetVarlikAsync(), 0, []))!;
        Assert.Equal(90, saglik.Puan);
        Assert.Equal(100, saglik.Olcutler.Sum(o => o.EnCok));
        Assert.All(saglik.Olcutler, o => Assert.InRange(o.Puan, 0, o.EnCok));
    }

    [Fact]
    public async Task Baskasinin_kaydi_numarasi_bilinse_de_kullanilamaz()
    {
        await GirisAsync();
        var islem = await Gider(10);
        var borc = await O.Borclar.EkleAsync(new Borc("X", BorcYonu.Borcum, 100, 1, O.Bugun));
        await O.Kimlik.CikisYapAsync();
        await O.Kimlik.KayitOlAsync("ayse", "Ayşe Fatma", Ortam.Parola);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Gider(5));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => O.Islemler.SilAsync(islem));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => O.Hesaplar.KaldirAsync(_banka));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => O.Borclar.SilAsync(borc));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => O.Butceler.KaydetAsync(_market, 2026, 12, 100));
        Assert.Empty(await O.Islemler.ListeleAsync(new IslemFiltresi()));
    }

    [Fact]
    public async Task Tanitim_hesabi_tutarlidir_ve_iz_birakmadan_silinir()
    {
        var bilgi = await O.Ornek.TanitimiAcAsync();
        Assert.True(bilgi.Tanitim);
        Assert.False(await O.Kimlik.KullaniciVarMiAsync());

        var hesaplar = await O.Hesaplar.ListeleAsync();
        Assert.All(hesaplar, h => h.Hesap.BakiyeyiDenetle(h.Bakiye));
        Assert.All(await O.Analiz.AylikSeriAsync(6), a => Assert.True(a.Gelir > 0 && a.Gider > 0));
        Assert.True((await O.Islemler.ListeleAsync(new IslemFiltresi())).Count > 150);
        Assert.DoesNotContain(await O.Islemler.ListeleAsync(new IslemFiltresi()), i => i.Tarih > O.Bugun);

        await O.Kimlik.CikisYapAsync();
        await O.Ornek.TanitimiAcAsync();
        await O.Kimlik.CikisYapAsync();
        await O.Ornek.SilAsync();
        await using var vt = O.Baglam(bilgi.KullaniciId);
        Assert.Empty(vt.Kullanicilar);
        Assert.Empty(vt.Islemler);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.KayitOlAsync("tanitim", "Biri", Ortam.Parola));
    }
}
