using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Testler;

public class NakitAkisiTestleri : OrtamliTest
{
    private static readonly DateOnly _bugun = new(2026, 12, 30);

    private NakitAkisiTahmincisi Tahminci => new(O.Hesaplar, O.Analiz, O.Abonelikler, O.Borclar, O.Saat);

    private static Hareket H(DateOnly tarih, string ad, decimal tl, bool gelir = false) =>
        new(tarih.DayNumber, tarih, gelir, tl, ad, null, "Kategorisiz", "#000000", null, "Kategorisiz", "#000000", IslemKaynagi.Elle, 1);

    [Fact]
    public void Ayda_bir_gelen_maas_bulunur_her_hafta_gidilen_market_bulunmaz()
    {
        List<Hareket> liste = [];
        for (var i = 0; i < 4; i++) liste.Add(H(_bugun.AddMonths(-i), "MAAS ODEMESI", 48_500, gelir: true));
        for (var i = 0; i < 16; i++) liste.Add(H(_bugun.AddDays(-7 * i), "MIGROS", 500));
        var t = Assert.Single(TekrarBulucu.Bul(liste, _bugun));
        Assert.Equal(("MAAS ODEMESI", true, 48_500m, 4), (t.Ad, t.Gelir, t.Tutar, t.Adet));
        Assert.Equal(new DateOnly(2027, 1, 30), t.Siradaki(_bugun));
    }

    [Fact]
    public void Birakilan_abonelik_ve_tutari_cok_degisen_harcama_duzenli_sayilmaz()
    {
        List<Hareket> liste = [];
        for (var i = 3; i < 7; i++) liste.Add(H(_bugun.AddMonths(-i), "BIRAKILAN DERGI", 90));
        foreach (var (i, tutar) in new[] { 100m, 900m, 250m }.Index()) liste.Add(H(_bugun.AddMonths(-i), "KAPICI", tutar));
        Assert.Empty(TekrarBulucu.Bul(liste, _bugun));
    }

    [Fact]
    public void Tek_seferlik_buyuk_harcama_gunluk_ortalamayi_bozmaz()
    {
        var giderler = Enumerable.Range(0, 90).Select(i => H(_bugun.AddDays(-i), "BAKKAL", 100)).Append(H(_bugun.AddDays(-4), "TELEFON", 25_000)).ToList();
        Assert.Equal(100, NakitAkisiTahmincisi.GunlukOrtalama(giderler, _bugun.AddDays(-89), _bugun));
    }

    [Fact]
    public async Task Kayitli_odemeler_kendi_gununde_duser()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var banka = await O.Hesaplar.EkleAsync(new BankaHesabi("Banka", acilisBakiyesi: 1_000));
        await O.Abonelikler.EkleAsync("Kira", 800, OdemePeriyodu.Aylik, _bugun.AddDays(5), banka, null);
        await O.Borclar.EkleAsync(new Borc("Mert", BorcYonu.Alacagim, 300, 1, _bugun.AddDays(10)));

        var akis = await Tahminci.HesaplaAsync(60);

        Assert.Equal(61, akis.Gunler.Count);
        Assert.Equal((1_000m, 1_000m, 200m, 500m, -300m), (akis.Gunler[0].Bakiye, akis.Gunler[4].Bakiye, akis.Gunler[5].Bakiye, akis.Gunler[10].Bakiye, akis.Son));
        Assert.Equal(_bugun.AddDays(5).AddMonths(1), akis.EksiyeDustuguGun?.Tarih);
        Assert.Equal("Bu gidişle 4 Şubat günü paran eksiye düşüyor. En kötü gün 4 Şubat: −300 TL.", akis.Yorum());
    }

    [Fact]
    public async Task Denenen_harcama_taksitlere_bolunur_ve_asil_akisi_degistirmez()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        await O.Hesaplar.EkleAsync(new BankaHesabi("Banka", acilisBakiyesi: 1_000));
        var akis = await Tahminci.HesaplaAsync(45);
        var deneme = akis.Dene(new DenemeHarcama("Kulaklık", 900, _bugun, 3));
        Assert.Equal((1_000m, 700m, 400m), (akis.Son, deneme.Gunler[0].Bakiye, deneme.Son));
        Assert.StartsWith("Bunu alırsan 45 gün boyunca paran yetiyor.", deneme.Yorum(deneme: true));
    }

    [Fact]
    public async Task Ornek_hesapta_kira_iki_kez_dusulmez_ve_maas_beklenir()
    {
        await O.Ornek.TanitimiAcAsync();
        var akis = await Tahminci.HesaplaAsync(30);
        Assert.Single(akis.Olaylar, o => o.Ad.StartsWith("kira", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(akis.Olaylar, o => o is { Ad: "MAAS ODEMESI", Tl: 48_500, Tahmin: true });
        Assert.InRange(akis.GunlukHarcama, 200, 900);
    }

    [Fact]
    public async Task Kaydedilmemis_fatura_onerilir_kayitli_olan_onerilmez()
    {
        await O.Ornek.TanitimiAcAsync();
        var bulucu = new TekrarBulucu(O.Analiz, O.Abonelikler, new KapatilanlarDefteri(new AyarServisi(O.Fabrika)), O.Saat);
        var bulunan = await bulucu.KayitsizOdemelerAsync();
        var oneriler = bulunan.Select(t => t.Ad).ToList();
        Assert.Contains("ELEKTRIK FATURASI", oneriler);
        Assert.DoesNotContain("NETFLIX.COM", oneriler);
        Assert.DoesNotContain("TURKCELL FATURA", oneriler);
        Assert.DoesNotContain("MIGROS", oneriler);

        await bulucu.KapatAsync(bulunan[0]);
        Assert.Equal(oneriler.Skip(1), (await bulucu.KayitsizOdemelerAsync()).Select(t => t.Ad));
    }
}
