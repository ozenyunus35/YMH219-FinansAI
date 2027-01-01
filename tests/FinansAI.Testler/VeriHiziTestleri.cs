using System.Diagnostics;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Veri;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Testler;

/// <summary>Yıllarca biriken veride servislerin doğru sonuç vermesi ve kabul edilebilir sürede dönmesi.</summary>
public class VeriHiziTestleri : OrtamliTest
{
    private static readonly string[] _yerler = ["Migros", "Bim", "Shell", "Netflix", "Kahve", "Eczane", "Kira"];

    /// <summary>İşlemleri doğrudan bağlama yazar; servisler bir bir eklese test dakikalar sürerdi.</summary>
    private async Task<(List<Hesap> Hesaplar, List<Islem> Islemler)> TohumlaAsync(int adet)
    {
        var bilgi = await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        await using var vt = O.Baglam(bilgi.KullaniciId);
        vt.ChangeTracker.AutoDetectChangesEnabled = false;
        List<Hesap> hesaplar = [new BankaHesabi("Deneme banka", acilisBakiyesi: 5000), new NakitHesap("Deneme nakit", acilisBakiyesi: 300), new BankaHesabi("Deneme dolar", ParaBirimi.USD, 100)];
        vt.Hesaplar.AddRange(hesaplar);
        var kategori = new Kategori("Deneme kategori", KategoriTuru.Gider, "#112233", "x");
        var etiket = new Etiket("deneme");
        vt.Kategoriler.Add(kategori);
        vt.Etiketler.Add(etiket);
        await vt.SaveChangesAsync();

        var rnd = new Random(7);
        var bas = O.Bugun.AddYears(-4);
        var gunler = O.Bugun.DayNumber - bas.DayNumber;
        List<Islem> islemler = [];
        for (var i = 0; i < adet; i++)
        {
            var tarih = DateOnly.FromDayNumber(bas.DayNumber + rnd.Next(gunler + 1));
            var tutar = Math.Round((decimal)(rnd.NextDouble() * 500 + 1), 2);
            var hesap = hesaplar[rnd.Next(hesaplar.Count)];
            var tur = rnd.Next(10);
            Islem islem = tur switch
            {
                0 => new GelirIslemi(hesap.Id, tutar, tarih, "Maaş"),
                1 => new TransferIslemi(hesap.Id, hesaplar[(hesaplar.IndexOf(hesap) + 1) % 3].Id, tutar, tarih, "Transfer",
                    hesap.ParaBirimi == hesaplar[(hesaplar.IndexOf(hesap) + 1) % 3].ParaBirimi ? null : Math.Round(tutar / 40, 2)),
                _ => new GiderIslemi(hesap.Id, tutar, tarih, _yerler[rnd.Next(_yerler.Length)], rnd.Next(3) == 0 ? kategori : null)
            };
            if (rnd.Next(8) == 0) islem.EtiketleriDegistir([etiket]);
            islemler.Add(islem);
        }
        vt.Islemler.AddRange(islemler);
        await vt.SaveChangesAsync();
        return (hesaplar, islemler);
    }

    private static async Task<long> Sure<T>(Func<Task<T>> is_)
    {
        await is_();
        var sw = Stopwatch.StartNew();
        await is_();
        return sw.ElapsedMilliseconds;
    }

    [Fact]
    public async Task Yirmi_bin_islemde_bakiyeler_ve_net_varlik_serisi_dogru_ve_hizlidir()
    {
        var (hesaplar, islemler) = await TohumlaAsync(20_000);
        var bugun = O.Bugun;

        // Beklenen değer bellekte, alan sınıfların kendi kuralıyla hesaplanır.
        decimal Beklenen(Hesap h, DateOnly son) => h.AcilisBakiyesi + islemler.Where(i => i.Tarih <= son).Sum(i => i.HesapEtkisi(h.Id));

        var liste = await O.Hesaplar.ListeleAsync(true);
        foreach (var h in hesaplar)
            Assert.Equal(Beklenen(h, bugun), liste.Single(x => x.Hesap.Id == h.Id).Bakiye);

        // Dolar hesabı kur olmadan toplama girmez; kuru girip seriyi her ayın son günündeki bakiyelerle karşılaştır.
        await O.Kurlar.KaydetAsync(ParaBirimi.USD, 40m);
        var kur = await O.Kurlar.SonKurlarAsync();
        var seri = await O.Analiz.NetVarlikSerisiAsync(14);
        Assert.Equal(14, seri.Count);
        foreach (var (ay, net) in seri)
        {
            var son = ay == bugun.AyinIlkGunu() ? bugun : ay.AyinSonGunu();
            Assert.Equal(hesaplar.Sum(h => kur.TlyeCevir(Beklenen(h, son), h.ParaBirimi) ?? 0), net);
        }

        Assert.True(await Sure(() => O.Hesaplar.ListeleAsync(true)) < 1000);
        Assert.True(await Sure(() => O.Analiz.NetVarlikSerisiAsync(12)) < 1000);
    }

    [Fact]
    public async Task Yirmi_bin_islemde_liste_suzgecleri_ayni_sonucu_verir()
    {
        var (_, islemler) = await TohumlaAsync(20_000);
        var kategoriId = islemler.OfType<KategoriliIslem>().First(i => i.KategoriId is not null).KategoriId;

        var hepsi = await O.Islemler.ListeleAsync(new IslemFiltresi());
        Assert.Equal(islemler.Count, hepsi.Count);
        // Yeniden eskiye, aynı günde büyük numara önce.
        Assert.Equal(hepsi.OrderByDescending(s => s.Tarih).ThenByDescending(s => s.Id).Select(s => s.Id), hepsi.Select(s => s.Id));
        Assert.Equal(islemler.Count(i => i is GiderIslemi), (await O.Islemler.ListeleAsync(new IslemFiltresi(Tur: IslemTuru.Gider))).Count);
        Assert.Equal(islemler.Count(i => i is TransferIslemi), (await O.Islemler.ListeleAsync(new IslemFiltresi(Tur: IslemTuru.Transfer))).Count);
        Assert.Equal(islemler.OfType<KategoriliIslem>().Count(i => i.KategoriId == kategoriId),
            (await O.Islemler.ListeleAsync(new IslemFiltresi(KategoriId: kategoriId))).Count);
        Assert.Equal(islemler.Count(i => i.Etiketler.Count > 0), hepsi.Count(s => s.Etiketler == "deneme"));

        Assert.True(await Sure(() => O.Islemler.ListeleAsync(new IslemFiltresi())) < 2000);
        Assert.True(await Sure(() => O.Islemler.ListeleAsync(new IslemFiltresi(O.Bugun.AyinIlkGunu(), O.Bugun))) < 1000);
    }

    [Fact]
    public async Task Yirmi_bin_islemde_sayfalarin_kullandigi_servisler_hizlidir()
    {
        await TohumlaAsync(20_000);
        var ay = O.Bugun.AyinIlkGunu();
        Assert.True(await Sure(() => O.Analiz.HareketlerAsync(ay.AddMonths(-6), O.Bugun)) < 1000);
        Assert.True(await Sure(() => O.Analiz.AylikSeriAsync(12)) < 1000);
        Assert.True(await Sure(() => O.Butceler.DurumAsync(O.Bugun.Year, O.Bugun.Month)) < 1000);
    }

    [Fact]
    public async Task Her_para_biriminin_en_son_kuru_okunur()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        await using (var vt = O.Baglam())
        {
            vt.Set<Kur>().AddRange(new Kur(ParaBirimi.USD, O.Bugun.AddDays(-5), 30m), new Kur(ParaBirimi.USD, O.Bugun.AddDays(-2), 31.5m),
                new Kur(ParaBirimi.USD, O.Bugun.AddDays(-9), 29m), new Kur(ParaBirimi.EUR, O.Bugun.AddDays(-7), 44m), new Kur(ParaBirimi.EUR, O.Bugun.AddDays(-8), 43m));
            await vt.SaveChangesAsync();
        }

        var kur = await O.Kurlar.SonKurlarAsync();
        Assert.Equal((31.5m, 44m, null), (kur.Deger(ParaBirimi.USD), kur.Deger(ParaBirimi.EUR), kur.Deger(ParaBirimi.GBP)));
        Assert.Equal(O.Bugun.AddDays(-2), await O.Kurlar.SonGuncellemeAsync());
    }

    [Fact]
    public async Task Kur_yoksa_son_guncelleme_bos_doner()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        Assert.Null(await O.Kurlar.SonGuncellemeAsync());
        Assert.Null((await O.Kurlar.SonKurlarAsync()).Deger(ParaBirimi.USD));
    }

    [Fact]
    public async Task Islem_listesi_etiket_karsi_hesap_ve_kategoriyi_tasir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var nakit = (await O.Hesaplar.ListeleAsync()).Single().Hesap.Id;
        var dolar = await O.Hesaplar.EkleAsync(new BankaHesabi("Dolar", ParaBirimi.USD, 10));
        var market = (await O.Kategoriler.ListeleAsync()).Single(k => k.Ad == "Market").Id;
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gelir, nakit, 1000, O.Bugun, "Maaş"));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, nakit, 50, O.Bugun, "Migros", market, Etiketler: ["ev", "haftalık"]));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Transfer, nakit, 400, O.Bugun, "Dövize", KarsiHesapId: dolar, KarsiTutar: 10));

        var satirlar = await O.Islemler.ListeleAsync(new IslemFiltresi());
        var gider = satirlar.Single(s => s.Tur == IslemTuru.Gider);
        Assert.Equal(("Market", -50m, "ev, haftalık"), (gider.Kategori, gider.Tutar, string.Join(", ", gider.Etiketler.Split(", ").Order())));
        var transfer = satirlar.Single(s => s.Tur == IslemTuru.Transfer);
        Assert.Equal(("Transfer", "Dolar", -400m, 10m, ParaBirimi.TRY), (transfer.Kategori, transfer.KarsiHesap, transfer.Tutar, transfer.KarsiTutar, transfer.ParaBirimi));
        Assert.Equal(("Kategorisiz", 1000m, ""), (satirlar.Single(s => s.Tur == IslemTuru.Gelir).Kategori, satirlar.Single(s => s.Tur == IslemTuru.Gelir).Tutar, satirlar.Single(s => s.Tur == IslemTuru.Gelir).Etiketler));

        // Karşı hesabın listesinde de görünür; süzgeçler birlikte çalışır.
        Assert.Single(await O.Islemler.ListeleAsync(new IslemFiltresi(HesapId: dolar)));
        Assert.Single(await O.Islemler.ListeleAsync(new IslemFiltresi(Tur: IslemTuru.Gider, KategoriId: market, HesapId: nakit)));
        Assert.Empty(await O.Islemler.ListeleAsync(new IslemFiltresi(Tur: IslemTuru.Gelir, KategoriId: market)));
    }

    [Fact]
    public async Task Acilista_sorgu_istatistikleri_guncellenir_ve_veri_korunur()
    {
        await TohumlaAsync(500);
        var once = (await O.Islemler.ListeleAsync(new IslemFiltresi())).Count;
        await VeritabaniKurulumu.HazirlaAsync(O.Secenekler);
        await VeritabaniKurulumu.HazirlaAsync(O.Secenekler);

        await using var vt = O.Baglam();
        var istatistik = await vt.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_stat1").SingleAsync();
        Assert.True(istatistik > 0);
        SqliteConnection.ClearAllPools();
        Assert.Equal(once, (await O.Islemler.ListeleAsync(new IslemFiltresi())).Count);
    }
}
