using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Testler;

public class VarlikTestleri
{
    private static readonly DateOnly _bugun = new(2026, 12, 30);
    private static readonly Kategori _market = new("Market", KategoriTuru.Gider, "#F59E0B", "market");
    private static readonly Kategori _maas = new("Maaş", KategoriTuru.Gelir, "#10B981", "maas");

    [Fact]
    public void Her_hesap_turu_bakiye_sinirini_kendi_kuraliyla_uygular()
    {
        Hesap nakit = new NakitHesap("Cüzdan");
        Hesap banka = new BankaHesabi("Maaş hesabı", ekHesapLimiti: 5000);
        Hesap kart = new KrediKarti("Bonus", 20_000, 15, 25);

        Assert.Throws<DogrulamaHatasi>(() => nakit.BakiyeyiDenetle(-0.01m));
        banka.BakiyeyiDenetle(-5000);
        Assert.Throws<DogrulamaHatasi>(() => banka.BakiyeyiDenetle(-5000.01m));
        kart.BakiyeyiDenetle(-20_000);
        Assert.Throws<DogrulamaHatasi>(() => kart.BakiyeyiDenetle(-20_001));

        Assert.Equal(100, nakit.KullanilabilirTutar(100));
        Assert.Equal(5100, banka.KullanilabilirTutar(100));
        Assert.Equal(12_000, kart.KullanilabilirTutar(-8000));
    }

    [Theory]
    [InlineData("2026-12-10", "2026-12-31")]
    [InlineData("2027-02-10", "2027-02-28")]
    [InlineData("2028-02-29", "2028-02-29")]
    public void Kart_kesim_gunu_kisa_aylarda_ayin_sonuna_kayar(string bugun, string beklenen) =>
        Assert.Equal(DateOnly.Parse(beklenen), new KrediKarti("Kart", 1000, 31, 10).SonrakiHesapKesimi(DateOnly.Parse(bugun)));

    [Fact]
    public void Islemler_hesaba_turune_gore_yansir()
    {
        Islem[] islemler =
        [
            new GelirIslemi(1, 1000, _bugun, "Maaş", _maas),
            new GiderIslemi(1, 250.50m, _bugun, "Market", _market),
            new TransferIslemi(1, 2, 100, _bugun, "Birikime")
        ];
        Assert.Equal(649.50m, islemler.Sum(i => i.HesapEtkisi(1)));
        Assert.Equal(100, islemler.Sum(i => i.HesapEtkisi(2)));
        Assert.Equal(0, islemler.Sum(i => i.HesapEtkisi(3)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.234)]
    [InlineData(1_000_000_001)]
    public void Gecersiz_tutar_reddedilir(double tutar) =>
        Assert.Throws<DogrulamaHatasi>(() => new GiderIslemi(1, (decimal)tutar, _bugun, "x"));

    [Fact]
    public void Gidere_gelir_kategorisi_atanamaz() =>
        Assert.Throws<DogrulamaHatasi>(() => new GiderIslemi(1, 10, _bugun, "x", _maas));

    [Fact]
    public void Kullanici_kategoriyi_secince_tahmin_isareti_kalkar()
    {
        var gider = new GiderIslemi(1, 10, _bugun, "MIGROS");
        gider.TahminiUygula(_market, 0.87);
        Assert.Equal(0.87, gider.TahminGuveni);
        gider.KategoriyiDegistir(_market);
        Assert.Null(gider.TahminGuveni);
    }

    [Fact]
    public void Kategori_en_fazla_iki_duzey_olur()
    {
        var yemek = new Kategori("Yemek", KategoriTuru.Gider, "#F97316", "yemek");
        var market = new Kategori("Market", KategoriTuru.Gider, "#F97316", "market", yemek);
        Assert.Throws<DogrulamaHatasi>(() => new Kategori("Sebze", KategoriTuru.Gider, "#F97316", "sebze", market));
        Assert.Throws<DogrulamaHatasi>(() => new Kategori("Prim", KategoriTuru.Gelir, "#F97316", "prim", yemek));
        Assert.Throws<DogrulamaHatasi>(() => yemek.UstKategoriyiDegistir(yemek));
    }

    [Theory]
    [InlineData(799.99, ButceDurumu.Normal)]
    [InlineData(800, ButceDurumu.Yaklasti)]
    [InlineData(1000, ButceDurumu.Yaklasti)]
    [InlineData(1000.01, ButceDurumu.Asildi)]
    public void Butce_durumu_sinirlarda_dogru(double harcanan, ButceDurumu beklenen) =>
        Assert.Equal(beklenen, new Butce(_market, 2026, 12, 1000).Durum((decimal)harcanan));

    [Fact]
    public void Taksitler_kurusu_kurusuna_toplami_verir()
    {
        var borc = new Borc("Teknosa", BorcYonu.Borcum, 1000, 3, new DateOnly(2027, 1, 31));
        Assert.Equal([333.33m, 333.33m, 333.34m], borc.Taksitler.Select(t => t.Tutar));
        Assert.Equal([new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31)], borc.Taksitler.Select(t => t.Vade));

        borc.TaksitOde(1, _bugun);
        Assert.Equal(666.67m, borc.Kalan);
        Assert.Equal(2, borc.SiradakiTaksit!.Sira);
        Assert.Throws<DogrulamaHatasi>(() => borc.TaksitOde(1, _bugun));
        borc.TaksitOde(2, _bugun);
        borc.TaksitOde(3, _bugun);
        Assert.True(borc.Kapandi);
        Assert.Equal(0, borc.Kalan);
    }

    [Fact]
    public void Bolunemeyecek_kadar_kucuk_tutar_reddedilir() =>
        Assert.Throws<DogrulamaHatasi>(() => new Borc("X", BorcYonu.Borcum, 0.05m, 10, _bugun));

    [Fact]
    public void Ay_sonu_aboneligi_subattan_sonra_yeniden_31ine_doner()
    {
        var kira = new Abonelik("Kira", 15_000, OdemePeriyodu.Aylik, new DateOnly(2027, 1, 31), 1);
        kira.OdemeyiIsle();
        Assert.Equal(new DateOnly(2027, 2, 28), kira.SonrakiOdeme);
        kira.OdemeyiIsle();
        Assert.Equal(new DateOnly(2027, 3, 31), kira.SonrakiOdeme);
    }

    [Theory]
    [InlineData(OdemePeriyodu.Haftalik, 520)]
    [InlineData(OdemePeriyodu.Aylik, 120)]
    [InlineData(OdemePeriyodu.UcAylik, 40)]
    [InlineData(OdemePeriyodu.Yillik, 10)]
    public void Abonelik_aylik_karsiligi(OdemePeriyodu periyot, double beklenen) =>
        Assert.Equal((decimal)beklenen, new Abonelik("A", 120, periyot, _bugun, 1).AylikKarsilik);

    [Fact]
    public void Hedef_ilerleme_ve_tahmini_bitis()
    {
        var tatil = new Hedef("Tatil", 30_000, new DateOnly(2027, 6, 30));
        Assert.Null(tatil.TahminiBitis(_bugun));

        tatil.KatkiEkle(5000, _bugun.AddDays(-61));
        tatil.KatkiEkle(5000, _bugun);
        Assert.Equal(33.3m, tatil.Yuzde);
        // 61 günde 10.000 birikti; kalan 20.000 için 122 gün daha gerekir.
        Assert.Equal(_bugun.AddDays(122), tatil.TahminiBitis(_bugun));
        Assert.NotNull(tatil.GerekenAylikTutar(_bugun));

        Assert.Throws<DogrulamaHatasi>(() => tatil.KatkiEkle(-10_001, _bugun));
        tatil.KatkiEkle(20_000, _bugun);
        Assert.True(tatil.Tamamlandi);
        Assert.Null(tatil.GerekenAylikTutar(_bugun));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("yunus emre")]
    [InlineData("ışık")]
    [InlineData("a'; DROP TABLE--")]
    public void Gecersiz_kullanici_adlari_reddedilir(string ad) =>
        Assert.Throws<DogrulamaHatasi>(() => Kullanici.KullaniciAdiniDuzenle(ad));

    [Fact]
    public void Hazir_kategorilerin_adlari_benzersizdir()
    {
        var kategoriler = VarsayilanVeriler.Kategoriler();
        Assert.Equal(kategoriler.Count, kategoriler.DistinctBy(k => (k.Tur, k.Ad)).Count());
        Assert.Contains(kategoriler, k => k.UstKategori?.Ad == "Yemek");
    }
}
