using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.YapayZeka;

/// <param name="AylikOrtalama">Son aylarda bu kategoriye ayda ortalama harcanan.</param>
/// <param name="AylikKazanc">Harcama beşte bir azalırsa ayda cepte kalacak tutar.</param>
public sealed record TasarrufOnerisi(string Kategori, decimal AylikOrtalama, decimal AylikKazanc);

/// <summary>Son üç tam aya bakıp kısılması en kolay harcamaları bulur. Kira ve fatura gibi zorunlu kalemler önerilmez.</summary>
public sealed class TasarrufOnericisi(AnalizServisi analiz, TimeProvider saat)
{
    public const decimal AzaltmaOrani = 0.2m;

    private const int EnCok = 3;

    private static readonly string[] _esnek = ["Restoran ve kafe", "Eğlence", "Giyim", "Abonelikler", "Teknoloji"];

    /// <summary>Geçmişte hiç gider yoksa null, gider var ama kısılabilir kalem yoksa boş liste döner.</summary>
    public async Task<IReadOnlyList<TasarrufOnerisi>?> BulAsync(CancellationToken iptal = default)
    {
        var ayBasi = saat.Bugun().AyinIlkGunu();
        var giderler = (await analiz.HareketlerAsync(ayBasi.AddMonths(-3), ayBasi.AddDays(-1), iptal)).Where(h => !h.Gelir).ToList();
        if (giderler.Count == 0) return null;
        var ayAdedi = giderler.Select(h => h.Tarih.AyinIlkGunu()).Distinct().Count();
        // Bir kez alınan telefon kısılacak bir alışkanlık değildir; en az iki ayda görülen harcamalar önerilir.
        return [.. giderler.Where(h => _esnek.Contains(h.Kategori)).GroupBy(h => h.Kategori)
            .Where(g => ayAdedi == 1 || g.Select(h => h.Tarih.AyinIlkGunu()).Distinct().Count() > 1)
            .Select(g => (Ad: g.Key, Aylik: g.Sum(h => h.Tl) / ayAdedi)).OrderByDescending(g => g.Aylik).Take(EnCok)
            .Select(g => new TasarrufOnerisi(g.Ad, g.Aylik, g.Aylik * AzaltmaOrani))];
    }
}
