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
    public async Task<Kurlar> SonKurlarAsync(CancellationToken iptal = default) =>
        new((await EnSonKayitlarAsync(iptal)).ToDictionary(k => k.ParaBirimi, k => k.TlKarsiligi));

    public async Task<DateOnly?> SonGuncellemeAsync(CancellationToken iptal = default)
    {
        var son = await EnSonKayitlarAsync(iptal);
        return son.Count == 0 ? null : son.Max(k => k.Tarih);
    }

    /// <summary>
    /// Her para biriminin en son kaydı. Günlük kur biriktikçe tablo yıllar içinde binlerce satıra çıkar;
    /// her sayfa bunu okuduğu için hepsini çekip bellekte süzmek yerine veritabanında süzülür.
    /// </summary>
    private async Task<List<(ParaBirimi ParaBirimi, DateOnly Tarih, decimal TlKarsiligi)>> EnSonKayitlarAsync(CancellationToken iptal)
    {
        await using var birim = fabrika.Olustur();
        var satirlar = await birim.Depo<Kur>().SecAsync(s => s
            .Where(k => k.Tarih == s.Where(o => o.ParaBirimi == k.ParaBirimi).Max(o => o.Tarih))
            .Select(k => new { k.ParaBirimi, k.Tarih, k.TlKarsiligi }), iptal);
        return [.. satirlar.Select(k => (k.ParaBirimi, k.Tarih, k.TlKarsiligi))];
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
