using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Testler;

public class FisCozucuTestleri
{
    private static readonly DateOnly _bugun = new(2026, 12, 30);

    [Fact]
    public void Market_fisi_okunur()
    {
        var fis = FisCozucu.Coz("""
            MİGROS TİCARET A.Ş.
            Fırat Mah. No: 12 ELAZIĞ
            TARİH: 28.12.2026  SAAT: 18:42
            FİŞ NO: 0045
            SÜT 1 LT          %1   *42,50
            EKMEK             %1   *15,00
            ARA TOPLAM            *57,50
            TOPKDV                 *0,57
            TOPLAM              *57,50
            NAKİT              *100,00
            PARA ÜSTÜ           *42,50
            """, _bugun);
        Assert.Equal(new FisBilgisi("MİGROS TİCARET A.Ş.", new(2026, 12, 28), 57.50m), fis);
    }

    [Fact]
    public void Genel_toplam_ara_toplama_tercih_edilir() =>
        Assert.Equal(1234.56m, FisCozucu.Coz("LOKANTA\nTOPLAM 1.100,00\nGENEL TOPLAM 1.234,56\nKREDİ KARTI 1.234,56", _bugun).Tutar);

    [Theory]
    [InlineData("TOPLAM 59 , oo", 59.00)]
    [InlineData("TOPLAM *1.5øø, 30", 1500.30)]
    [InlineData("TOPLAM 284 75", 284.75)]
    [InlineData("TOPLAM 1 234,50", 1234.50)]
    public void Kusurlu_okunan_tutar_duzeltilir(string satir, double beklenen) => Assert.Equal((decimal)beklenen, FisCozucu.Coz("KAFE\n" + satir, _bugun).Tutar);

    [Fact]
    public void Tutarin_onundeki_yildiz_silinir_harfin_noktasi_silinmez()
    {
        // 12 rakam (dolu dikdörtgen), aralarında virgül, ilkinin solunda yıldız; ayrıca noktası üstünde duran bir harf.
        const int en = 700, boy = 120;
        var gri = Enumerable.Repeat((byte)240, en * boy).ToArray();
        void Ciz(int x, int y, int w, int h) { for (var j = y; j < y + h; j++) gri.AsSpan(j * en + x, w).Clear(); }
        for (var i = 0; i < 12; i++) Ciz(200 + i * 30, 40, 16, 30);
        Ciz(280, 64, 6, 9);
        Ciz(178, 42, 12, 12);
        Ciz(60, 48, 16, 22);
        Ciz(62, 36, 8, 8);
        Assert.Equal(1, FisGoruntusu.YildizlariSil(gri, en, boy));
        Assert.Equal((240, 0), (gri[48 * en + 184], gri[40 * en + 66]));
    }

    [Fact]
    public void Alt_satira_dusen_tutar_bulunur() => Assert.Equal(89.90m, FisCozucu.Coz("KAFE\nTOPLAM\n*89,90", _bugun).Tutar);

    [Theory]
    [InlineData("28/12/26", 2026, 12, 28)]
    [InlineData("5-11-2026", 2026, 11, 5)]
    public void Tarih_bicimleri(string metin, int yil, int ay, int gun) => Assert.Equal(new DateOnly(yil, ay, gun), FisCozucu.Coz(metin, _bugun).Tarih);

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("01.01.2031")]
    [InlineData("rastgele yazı")]
    public void Anlamsiz_tarih_yazilmaz(string metin) => Assert.Null(FisCozucu.Coz(metin, _bugun).Tarih);

    [Fact]
    public void Ayni_hizadaki_sozcukler_tek_satirda_birlesir() =>
        Assert.Equal("KAFE\nÇAY *89,90\nTOPLAM *89,90", FisCozucu.SatirlaraTopla(
        [
            [new("TOPLAM", 20, 200, 90, 20)], [new("KAFE", 100, 20, 60, 22)], [new("*89,90", 320, 203, 70, 18)], [new("ÇAY", 20, 100, 40, 20)], [new("*89,90", 320, 98, 70, 20)]
        ]));

    [Theory]
    [InlineData(6)]
    [InlineData(-6)]
    public void Egri_cekilmis_fotografta_da_satirlar_bulunur(double derece)
    {
        // Bu eğimde sağdaki tutarlar yaklaşık bir satır aşağıda ya da yukarıda görünür.
        var egim = Math.Tan(derece * Math.PI / 180);
        OkunanKelime Kelime(string m, double x, double y) => new(m, x, y + x * egim, 60, 20);
        var metin = FisCozucu.SatirlaraTopla(
        [
            [Kelime("SÜT", 0, 100), Kelime("1", 70, 100), Kelime("LT", 140, 100)], [Kelime("42,50", 400, 100)],
            [Kelime("GENEL", 0, 140), Kelime("TOPLAM", 80, 140)], [Kelime("57,50", 400, 140)]
        ]);
        Assert.Equal("SÜT 1 LT 42,50\nGENEL TOPLAM 57,50", metin);
    }

    [Fact]
    public void Bos_yazidan_bilgi_uydurulmaz() => Assert.True(FisCozucu.Coz("12 34\n###", _bugun).Bos);
}

public class TakvimTestleri : OrtamliTest
{
    [Fact]
    public async Task Gunlerin_toplami_ayin_toplamidir()
    {
        await O.Ornek.TanitimiAcAsync();
        var gunler = await new TakvimServisi(O.Analiz, O.Abonelikler, O.Borclar, O.Saat).AyAsync(O.Bugun);
        var ozet = (await O.Analiz.OzetAsync(O.Bugun)).BuAy;
        Assert.Equal(31, gunler.Count);
        Assert.Equal((ozet.Gelir, ozet.Gider), (gunler.Sum(g => g.Gelir), gunler.Sum(g => g.Gider)));
    }

    [Fact]
    public async Task Gelecek_ayin_odemeleri_kendi_gununde_gorunur()
    {
        await O.Ornek.TanitimiAcAsync();
        var ocak = await new TakvimServisi(O.Analiz, O.Abonelikler, O.Borclar, O.Saat).AyAsync(new(2027, 1, 1));
        var beklenen = (await O.Abonelikler.ListeleAsync()).Where(a => a.Aktif && a.SonrakiOdeme is { Year: 2027, Month: 1 }).ToList();
        Assert.NotEmpty(beklenen);
        foreach (var a in beklenen) Assert.Contains(ocak[a.SonrakiOdeme.Day - 1].Odemeler, o => o.Ad == a.Ad && o.Tutar == a.Tutar);
        Assert.Contains(ocak.SelectMany(g => g.Odemeler), o => o.Tur == OdemeTuru.Borc);
    }
}

public class GecikenOdemeTestleri : OrtamliTest
{
    [Fact]
    public async Task Onceki_aydan_kalan_taksit_bugunun_altinda_gorunur()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        await O.Borclar.EkleAsync(new Borc("Banka", BorcYonu.Borcum, 3_000, 3, new(2026, 10, 15)));
        var servis = new TakvimServisi(O.Analiz, O.Abonelikler, O.Borclar, O.Saat);
        var aralik = await servis.AyAsync(O.Bugun);
        Assert.Equal([new(2026, 10, 15), new(2026, 11, 15)], aralik[29].Odemeler.Select(o => o.Tarih).Order());
        Assert.Single(aralik[14].Odemeler);
        Assert.Single((await servis.AyAsync(new(2026, 10, 1))).SelectMany(g => g.Odemeler));
    }
}

public class DovizliOdemeTestleri : OrtamliTest
{
    [Fact]
    public async Task Dovizli_duzenli_odeme_toplama_tl_karsiligiyla_katilir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        await O.Kurlar.KaydetAsync(ParaBirimi.USD, 40);
        var tl = await O.Hesaplar.EkleAsync(new BankaHesabi("Vadesiz", ParaBirimi.TRY, 1000));
        var dolar = await O.Hesaplar.EkleAsync(new BankaHesabi("Dolar", ParaBirimi.USD, 1000));
        await O.Abonelikler.EkleAsync("Kira", 500, OdemePeriyodu.Aylik, O.Bugun.AddDays(3), tl, null);
        await O.Abonelikler.EkleAsync("Bulut", 10, OdemePeriyodu.Aylik, O.Bugun.AddDays(5), dolar, null);

        Assert.Equal([(ParaBirimi.TRY, 500m), (ParaBirimi.USD, 400m)], (await O.Abonelikler.YaklasanlarAsync(10)).Select(y => (y.Birim, y.Tl!.Value)));
        Assert.Equal(900, await O.Abonelikler.AylikToplamAsync());
    }
}

public class UyariKapatmaTestleri : OrtamliTest
{
    [Fact]
    public async Task Kapatilan_uyari_bir_daha_cikmaz_digerleri_kalir()
    {
        await O.Ornek.TanitimiAcAsync();
        var servis = new UyariServisi(O.Analiz, UyariServisi.TumKurallar(), new KapatilanlarDefteri(new AyarServisi(O.Fabrika)), O.Saat);
        var once = await servis.BulAsync();
        Assert.True(once.Count >= 2);
        await servis.KapatAsync(once[0]);
        await servis.KapatAsync(once[0]);
        Assert.Equal(once.Skip(1).Select(u => u.Aciklama), (await servis.BulAsync()).Select(u => u.Aciklama));
    }

    [Fact]
    public async Task Kapatilanlar_geri_getirilir()
    {
        await O.Ornek.TanitimiAcAsync();
        var defter = new KapatilanlarDefteri(new AyarServisi(O.Fabrika));
        var servis = new UyariServisi(O.Analiz, UyariServisi.TumKurallar(), defter, O.Saat);
        var once = await servis.BulAsync();
        foreach (var u in once) await servis.KapatAsync(u);
        Assert.Empty(await servis.BulAsync());
        await defter.TemizleAsync();
        Assert.Equal(once.Count, (await servis.BulAsync()).Count);
    }

    [Fact]
    public async Task Cok_sayida_kapatma_ayar_sinirini_asmaz_son_kapatilan_kalir()
    {
        await O.Ornek.TanitimiAcAsync();
        var defter = new KapatilanlarDefteri(new AyarServisi(O.Fabrika));
        for (var i = 0; i < 300; i++) await defter.EkleAsync($"i{100_000 + i}|Alı");
        var liste = await defter.OkuAsync();
        Assert.InRange(liste.Count, 50, 299);
        Assert.Equal("i100299 Alı", liste[^1]);
    }
}
