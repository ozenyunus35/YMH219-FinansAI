using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <param name="TlKarsiligi">Kur bilinmiyorsa null.</param>
public sealed record HesapOzeti(Hesap Hesap, decimal Bakiye, decimal? TlKarsiligi)
{
    public decimal Kullanilabilir => Hesap.KullanilabilirTutar(Bakiye);
}

/// <param name="Varliklar">Artı bakiyelerin TL toplamı.</param>
/// <param name="Borclar">Eksi bakiyelerin TL toplamı (artı sayı olarak).</param>
/// <param name="EksikKur">Kuru bilinmediği için toplama katılmayan hesap var mı?</param>
public sealed record NetVarlik(decimal Varliklar, decimal Borclar, bool EksikKur)
{
    public decimal Net => Varliklar - Borclar;
}

public sealed class HesapServisi(ICalismaBirimiFabrikasi fabrika, KurServisi kurlar, TimeProvider saat)
{
    public async Task<List<HesapOzeti>> ListeleAsync(bool arsivDahil = false, CancellationToken iptal = default)
    {
        var kur = await kurlar.SonKurlarAsync(iptal);
        await using var birim = fabrika.Olustur();
        // İleri tarihli kayıtlar günü gelene kadar bakiyeye katılmaz.
        var bakiyeler = await Bakiyeler.HesaplaAsync(birim, saat.Bugun(), iptal);
        var hesaplar = await birim.Depo<Hesap>().SecAsync(s => s.Where(h => arsivDahil || !h.Arsivlendi).OrderBy(h => h.Id), iptal);
        return [.. hesaplar.Select(h => new HesapOzeti(h, bakiyeler[h.Id], kur.TlyeCevir(bakiyeler[h.Id], h.ParaBirimi)))];
    }

    public async Task<NetVarlik> NetVarlikAsync(CancellationToken iptal = default) => Topla(await ListeleAsync(true, iptal));

    public static NetVarlik Topla(IReadOnlyCollection<HesapOzeti> hesaplar)
    {
        var bilinen = hesaplar.Where(h => h.TlKarsiligi is not null).Select(h => h.TlKarsiligi!.Value).ToList();
        return new NetVarlik(bilinen.Where(t => t > 0).Sum(), -bilinen.Where(t => t < 0).Sum(),
            hesaplar.Any(h => h.TlKarsiligi is null && h.Bakiye != 0));
    }

    public async Task<int> EkleAsync(Hesap hesap, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        birim.Depo<Hesap>().Ekle(hesap);
        await birim.KaydetAsync(iptal);
        return hesap.Id;
    }

    /// <summary>Hesabı değiştirir. Yeni limitler mevcut bakiyeyi karşılamıyorsa kaydetmez.</summary>
    public async Task GuncelleAsync(int id, Action<Hesap> degisiklik, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hesap = await BulAsync(birim, id, iptal);
        degisiklik(hesap);
        hesap.BakiyeyiDenetle((await Bakiyeler.HesaplaAsync(birim, saat.Bugun(), iptal))[id]);
        await birim.KaydetAsync(iptal);
    }

    /// <summary>Hiç hareketi olmayan hesabı siler, hareketi olanı arşivler ve düzenli ödemelerini durdurur. Silindiyse true döner.</summary>
    public async Task<bool> KaldirAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hesap = await BulAsync(birim, id, iptal);
        var kullaniliyor =
            await birim.Depo<Islem>().VarMiAsync(i => i.HesapId == id || (i is TransferIslemi && ((TransferIslemi)i).KarsiHesapId == id), iptal) ||
            await birim.Depo<Abonelik>().VarMiAsync(a => a.HesapId == id, iptal);
        if (kullaniliyor)
        {
            hesap.Arsivle();
            // Görünmeyen bir hesaptan ödeme işlenmeye devam etmesin.
            foreach (var abonelik in await birim.Depo<Abonelik>().ListeleAsync(a => a.HesapId == id && a.Aktif, iptal)) abonelik.Durdur();
        }
        else birim.Depo<Hesap>().Sil(hesap);
        await birim.KaydetAsync(iptal);
        return !kullaniliyor;
    }

    internal static async Task<Hesap> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Hesap>().BulAsync(h => h.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("Hesap bulunamadı.");
}
