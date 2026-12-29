using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Bilinen en son kurlarla TL'ye çeviri yapar.</summary>
public sealed class Kurlar(IReadOnlyDictionary<ParaBirimi, decimal> tablo)
{
    /// <summary>Kuru bilinmeyen para birimi için null döner; toplamlara yanlış sayı karışmaz.</summary>
    public decimal? TlyeCevir(decimal tutar, ParaBirimi birim) =>
        birim == ParaBirimi.TRY ? tutar
        : tablo.TryGetValue(birim, out var kur) ? Math.Round(tutar * kur, 2)
        : null;

    public decimal? Deger(ParaBirimi birim) => birim == ParaBirimi.TRY ? 1 : tablo.TryGetValue(birim, out var kur) ? kur : null;
}

/// <summary>Kurları saklar; internet yoksa en son bilinen değerlerle çalışmaya devam eder.</summary>
public sealed class KurServisi(ICalismaBirimiFabrikasi fabrika, IKurSaglayici saglayici, TimeProvider saat)
{
    public async Task<Kurlar> SonKurlarAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hepsi = await birim.Depo<Kur>().SecAsync(s => s.OrderByDescending(k => k.Tarih), iptal);
        return new Kurlar(hepsi.DistinctBy(k => k.ParaBirimi).ToDictionary(k => k.ParaBirimi, k => k.TlKarsiligi));
    }

    public async Task<DateOnly?> SonGuncellemeAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var son = await birim.Depo<Kur>().SecAsync(s => s.OrderByDescending(k => k.Tarih).Select(k => k.Tarih).Take(1), iptal);
        return son.Count == 0 ? null : son[0];
    }

    /// <summary>Kurları kaynaktan çekip bugünün kaydı olarak yazar.</summary>
    public async Task GuncelleAsync(CancellationToken iptal = default)
    {
        foreach (var (birim, deger) in await saglayici.GetirAsync(iptal))
            await KaydetAsync(birim, deger, iptal);
    }

    /// <summary>Kuru elle girer. Merkez Bankası gram altın yayınlamadığı için altın böyle girilir.</summary>
    public async Task KaydetAsync(ParaBirimi paraBirimi, decimal tlKarsiligi, CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        await using var birim = fabrika.Olustur();
        var depo = birim.Depo<Kur>();
        if (await depo.BulAsync(k => k.ParaBirimi == paraBirimi && k.Tarih == bugun, iptal) is { } mevcut)
            mevcut.Guncelle(tlKarsiligi);
        else
            depo.Ekle(new Kur(paraBirimi, bugun, tlKarsiligi));
        await birim.KaydetAsync(iptal);
    }
}
