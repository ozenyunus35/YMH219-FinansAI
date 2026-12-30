using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

public enum OdemeTuru
{
    Duzenli,
    Borc,
    Alacak
}

/// <summary>Takvimde henüz gerçekleşmemiş bir ödeme.</summary>
/// <param name="Tl">TL karşılığı; kur bilinmiyorsa null.</param>
public sealed record PlanliOdeme(DateOnly Tarih, string Ad, decimal Tutar, ParaBirimi Birim, decimal? Tl, OdemeTuru Tur);

/// <summary>Takvimin tek günü.</summary>
public sealed record TakvimGunu(DateOnly Tarih, IReadOnlyList<Hareket> Hareketler, IReadOnlyList<PlanliOdeme> Odemeler)
{
    public decimal Gider => Hareketler.Where(h => !h.Gelir).Sum(h => h.Tl);
    public decimal Gelir => Hareketler.Where(h => h.Gelir).Sum(h => h.Tl);

    /// <summary>O gün cepten çıkacak para. Alacaklar katılmaz.</summary>
    public decimal BekleyenGider => Odemeler.Where(o => o.Tur != OdemeTuru.Alacak).Sum(o => o.Tl ?? 0);
}

/// <summary>Bir ayın günlerini geçmiş hareketler ve beklenen ödemelerle birlikte verir.</summary>
public sealed class TakvimServisi(AnalizServisi analiz, AbonelikServisi abonelikler, BorcServisi borclar, TimeProvider saat)
{
    public async Task<List<TakvimGunu>> AyAsync(DateOnly ay, CancellationToken iptal = default)
    {
        var (ilk, son) = (ay.AyinIlkGunu(), ay.AyinSonGunu());
        var hareketler = (await analiz.HareketlerAsync(ilk, son, iptal)).ToLookup(h => h.Tarih);
        // İçinde bulunulan ayda, önceki aylardan kalan gecikmiş ödemeler bugünün altında görünür.
        var bugun = saat.Bugun();
        var enEski = bugun >= ilk && bugun <= son ? DateOnly.MinValue : ilk;
        var odemeler = (await abonelikler.AraliktakilerAsync(enEski, son, iptal))
            .Select(y => new PlanliOdeme(y.Tarih, y.Abonelik.Ad, y.Abonelik.Tutar, y.Birim, y.Tl, OdemeTuru.Duzenli)).ToList();
        foreach (var b in await borclar.ListeleAsync(iptal))
            foreach (var t in b.Taksitler.Where(t => !t.Odendi && t.Vade >= enEski && t.Vade <= son))
                odemeler.Add(new PlanliOdeme(t.Vade, b.KisiVeyaKurum, t.Tutar, ParaBirimi.TRY, t.Tutar, b.Yon == BorcYonu.Borcum ? OdemeTuru.Borc : OdemeTuru.Alacak));

        var gunluk = odemeler.OrderBy(o => o.Tur == OdemeTuru.Alacak).ThenByDescending(o => o.Tl).ToLookup(o => o.Tarih < ilk ? bugun : o.Tarih);
        return [.. Enumerable.Range(0, son.Day).Select(ilk.AddDays).Select(gun => new TakvimGunu(gun, [.. hareketler[gun]], [.. gunluk[gun]]))];
    }
}
