using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Hesap bakiyelerini açılış bakiyesi ve işlemlerden hesaplar. Bakiye ayrıca saklanmaz, bu yüzden hiç kaymaz.</summary>
internal static class Bakiyeler
{
    public static async Task<Dictionary<int, decimal>> HesaplaAsync(ICalismaBirimi birim, DateOnly? tarihe = null, CancellationToken iptal = default)
    {
        var bakiyeler = await AcilislarAsync(birim, iptal);
        var son = tarihe ?? DateOnly.MaxValue;

        // Toplama veritabanında yapılır; tutarlar kuruş (tam sayı) saklandığı için toplam kaymaz. 20 bin işlem belleğe çekilmez.
        var toplamlar = await birim.Depo<Islem>().SecAsync(s => s.Where(i => i.Tarih <= son)
            .GroupBy(i => new { i.HesapId, Gelir = i is GelirIslemi })
            .Select(g => new { g.Key.HesapId, g.Key.Gelir, Tutar = g.Sum(i => i.Tutar) }), iptal);
        var karsilar = await birim.Depo<Islem>().SecAsync(s => s.Where(i => i.Tarih <= son).OfType<TransferIslemi>()
            .GroupBy(t => t.KarsiHesapId)
            .Select(g => new { HesapId = g.Key, Tutar = g.Sum(t => t.KarsiTutar) }), iptal);

        foreach (var t in toplamlar) bakiyeler[t.HesapId] += t.Gelir ? t.Tutar : -t.Tutar;
        foreach (var k in karsilar) bakiyeler[k.HesapId] += k.Tutar;
        return bakiyeler;
    }

    /// <summary>
    /// İlk aydan bugünün ayına kadar her ayın sonundaki bakiyeler (bugünün ayı için bugüne kadar). Aylık seri için
    /// her ayı ayrı sorgulamak yerine tek sorguda aylara bölünmüş toplamlar alınır.
    /// </summary>
    public static async Task<List<(DateOnly Ay, Dictionary<int, decimal> Bakiyeler)>> AySonlariAsync(ICalismaBirimi birim, DateOnly ilkAy, DateOnly bugun, CancellationToken iptal = default)
    {
        var bakiyeler = await AcilislarAsync(birim, iptal);
        var aylar = new Dictionary<int, List<(int HesapId, decimal Etki)>>();
        static int Anahtar(int yil, int ay) => yil * 12 + ay - 1;
        void Ekle(int yil, int ay, int hesapId, decimal etki)
        {
            if (!aylar.TryGetValue(Anahtar(yil, ay), out var liste)) aylar[Anahtar(yil, ay)] = liste = [];
            liste.Add((hesapId, etki));
        }

        var toplamlar = await birim.Depo<Islem>().SecAsync(s => s.Where(i => i.Tarih <= bugun)
            .GroupBy(i => new { i.HesapId, Gelir = i is GelirIslemi, i.Tarih.Year, i.Tarih.Month })
            .Select(g => new { g.Key.HesapId, g.Key.Gelir, g.Key.Year, g.Key.Month, Tutar = g.Sum(i => i.Tutar) }), iptal);
        var karsilar = await birim.Depo<Islem>().SecAsync(s => s.Where(i => i.Tarih <= bugun).OfType<TransferIslemi>()
            .GroupBy(t => new { t.KarsiHesapId, t.Tarih.Year, t.Tarih.Month })
            .Select(g => new { HesapId = g.Key.KarsiHesapId, g.Key.Year, g.Key.Month, Tutar = g.Sum(t => t.KarsiTutar) }), iptal);
        foreach (var t in toplamlar) Ekle(t.Year, t.Month, t.HesapId, t.Gelir ? t.Tutar : -t.Tutar);
        foreach (var k in karsilar) Ekle(k.Year, k.Month, k.HesapId, k.Tutar);

        var sonuc = new List<(DateOnly, Dictionary<int, decimal>)>();
        // İlk aydan önceki her şey açılışa eklenir; sonra ay ay ilerlenir.
        foreach (var liste in aylar.Where(a => a.Key < Anahtar(ilkAy.Year, ilkAy.Month)).Select(a => a.Value))
            foreach (var (hesapId, etki) in liste) bakiyeler[hesapId] += etki;
        for (var ay = ilkAy; ay <= bugun.AyinIlkGunu(); ay = ay.AddMonths(1))
        {
            if (aylar.TryGetValue(Anahtar(ay.Year, ay.Month), out var liste))
                foreach (var (hesapId, etki) in liste) bakiyeler[hesapId] += etki;
            sonuc.Add((ay, new Dictionary<int, decimal>(bakiyeler)));
        }
        return sonuc;
    }

    private static async Task<Dictionary<int, decimal>> AcilislarAsync(ICalismaBirimi birim, CancellationToken iptal) =>
        (await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.AcilisBakiyesi }), iptal)).ToDictionary(h => h.Id, h => h.AcilisBakiyesi);
}
