using FinansAI.Core.Arayuzler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Hesap bakiyelerini açılış bakiyesi ve işlemlerden hesaplar. Bakiye ayrıca saklanmaz, bu yüzden hiç kaymaz.</summary>
internal static class Bakiyeler
{
    public static async Task<Dictionary<int, decimal>> HesaplaAsync(ICalismaBirimi birim, DateOnly? tarihe = null, CancellationToken iptal = default)
    {
        var acilislar = await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.AcilisBakiyesi }), iptal);
        var bakiyeler = acilislar.ToDictionary(h => h.Id, h => h.AcilisBakiyesi);

        var son = tarihe ?? DateOnly.MaxValue;
        var hareketler = await birim.Depo<Islem>().SecAsync(s => s.Where(i => i.Tarih <= son).Select(i => new
        {
            i.HesapId,
            i.Tutar,
            Gelir = i is GelirIslemi,
            KarsiHesapId = i is TransferIslemi ? ((TransferIslemi)i).KarsiHesapId : (int?)null,
            KarsiTutar = i is TransferIslemi ? ((TransferIslemi)i).KarsiTutar : (decimal?)null
        }), iptal);

        foreach (var h in hareketler)
        {
            bakiyeler[h.HesapId] += h.Gelir ? h.Tutar : -h.Tutar;
            if (h.KarsiHesapId is { } karsi) bakiyeler[karsi] += h.KarsiTutar ?? 0;
        }
        return bakiyeler;
    }
}
