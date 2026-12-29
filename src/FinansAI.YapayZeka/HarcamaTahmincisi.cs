using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.YapayZeka;

/// <param name="SuAnaKadar">Bu ay bugüne kadar harcanan.</param>
/// <param name="AySonu">Ay sonunda beklenen toplam.</param>
/// <param name="EnAz">Olası aralığın alt ucu.</param>
/// <param name="EnCok">Olası aralığın üst ucu.</param>
/// <param name="GecmisAy">Tahminde kullanılan geçmiş ay sayısı.</param>
public sealed record AySonuTahmini(decimal SuAnaKadar, decimal AySonu, decimal EnAz, decimal EnCok, int GecmisAy);

/// <summary>
/// Ay sonu harcamasını tahmin eder. Kiranın ayın başında, kart ödemesinin sonunda çıkması gibi kalıpları
/// yakalamak için geçmiş aylarda "bugünden sonra" ne kadar harcandığına bakar; bunu bu ayın günlük
/// hızıyla birleştirir. Geçmiş arttıkça geçmişin ağırlığı artar.
/// </summary>
public sealed class HarcamaTahmincisi(AnalizServisi analiz, TimeProvider saat)
{
    private const int EnCokGecmis = 6;

    public async Task<AySonuTahmini?> TahminEtAsync(CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var hareketler = await analiz.HareketlerAsync(bugun.AyinIlkGunu().AddMonths(-EnCokGecmis), bugun, iptal);
        return Hesapla([.. hareketler.Where(h => !h.Gelir)], bugun);
    }

    public static AySonuTahmini? Hesapla(IReadOnlyCollection<Hareket> giderler, DateOnly bugun)
    {
        if (giderler.Count == 0) return null;
        var buAy = bugun.AyinIlkGunu();
        var gunSayisi = DateTime.DaysInMonth(bugun.Year, bugun.Month);
        var suAnaKadar = giderler.Where(g => g.Tarih >= buAy).Sum(g => g.Tl);
        var kalanGun = gunSayisi - bugun.Day;

        // Verinin başladığı ay yarım olabilir; bu yüzden ilk kayıttan sonraki tam aylar kullanılır.
        var ilkKayit = giderler.Min(g => g.Tarih);
        var ilkTamAy = ilkKayit.Day <= 3 ? ilkKayit.AyinIlkGunu() : ilkKayit.AyinIlkGunu().AddMonths(1);
        var kalanlar = new List<double>();
        for (var ay = ilkTamAy; ay < buAy; ay = ay.AddMonths(1))
        {
            // Ay uzunlukları farklı: 28 Şubat ile 31 Mart'ın "son günü" aynı oranla eşleştirilir.
            var esGun = (int)Math.Round((double)bugun.Day / gunSayisi * DateTime.DaysInMonth(ay.Year, ay.Month));
            kalanlar.Add((double)giderler.Where(g => g.Tarih.AyinIlkGunu() == ay && g.Tarih.Day > esGun).Sum(g => g.Tl));
        }

        var hizaGore = (double)suAnaKadar / bugun.Day * kalanGun;
        var gecmiseGore = kalanlar.Count > 0 ? Ortanca(kalanlar) : 0;
        var agirlik = kalanlar.Count / (kalanlar.Count + 1.0);
        var kalan = kalanGun == 0 ? 0 : agirlik * gecmiseGore + (1 - agirlik) * hizaGore;

        var sapma = kalanlar.Count >= 3 ? Math.Sqrt(kalanlar.Average(k => Math.Pow(k - kalanlar.Average(), 2))) : kalan * 0.35;
        var pay = kalanGun == 0 ? 0 : Math.Max(sapma, kalan * 0.1);
        return new AySonuTahmini(suAnaKadar, Yuvarla(suAnaKadar + (decimal)kalan),
            Yuvarla(suAnaKadar + (decimal)Math.Max(0, kalan - pay)), Yuvarla(suAnaKadar + (decimal)(kalan + pay)), kalanlar.Count);
    }

    internal static double Ortanca(IEnumerable<double> degerler)
    {
        var sirali = degerler.Order().ToArray();
        var orta = sirali.Length / 2;
        return sirali.Length % 2 == 1 ? sirali[orta] : (sirali[orta - 1] + sirali[orta]) / 2;
    }

    private static decimal Yuvarla(decimal d) => Math.Round(d, 0);
}
