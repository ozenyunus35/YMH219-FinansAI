using FinansAI.Core.Arayuzler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Güvenlik günlüğü: kim, ne zaman, ne yaptı. Satırlar birbirine imzayla zincirlenir.</summary>
public sealed class DenetimServisi(ICalismaBirimiFabrikasi fabrika, IImzalayici imzalayici, TimeProvider saat)
{
    private const string Baslangic = "BASLANGIC";

    private readonly SemaphoreSlim _sira = new(1, 1);

    /// <summary>
    /// Kaydı kendi işlemi içinde yazar; asıl iş başarısız olsa bile günlükte iz kalır.
    /// </summary>
    public async Task YazAsync(DenetimOlayi olay, string kullaniciAdi, string? ayrinti = null, CancellationToken iptal = default)
    {
        await _sira.WaitAsync(iptal);
        try
        {
            await using var birim = fabrika.Olustur();
            var depo = birim.Depo<DenetimKaydi>();
            var son = await depo.SecAsync(s => s.OrderByDescending(d => d.Id).Select(d => d.Ozet).Take(1), iptal);
            depo.Ekle(new DenetimKaydi(saat.GetUtcNow().UtcDateTime, olay, kullaniciAdi, ayrinti,
                son.Count == 0 ? Baslangic : son[0], imzalayici.Imzala));
            await birim.KaydetAsync(iptal);
        }
        finally
        {
            _sira.Release();
        }
    }

    public async Task<List<DenetimKaydi>> SonKayitlarAsync(string kullaniciAdi, int adet = 200, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return await birim.Depo<DenetimKaydi>().SecAsync(
            s => s.Where(d => d.KullaniciAdi == kullaniciAdi).OrderByDescending(d => d.Id).Take(adet), iptal);
    }

    /// <summary>Zinciri baştan sona yürür. Bozuk ilk satırın numarasını, hepsi sağlamsa null döndürür.</summary>
    public async Task<int?> IlkBozukSatirAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var onceki = Baslangic;
        foreach (var kayit in await birim.Depo<DenetimKaydi>().SecAsync(s => s.OrderBy(d => d.Id), iptal))
        {
            if (!kayit.Tutarli(onceki, imzalayici.Imzala)) return kayit.Id;
            onceki = kayit.Ozet;
        }
        return null;
    }
}
