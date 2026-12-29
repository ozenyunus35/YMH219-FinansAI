using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

public sealed class KategoriServisi(ICalismaBirimiFabrikasi fabrika)
{
    /// <summary>Üst kategoriler ve hemen altlarında kendi alt kategorileri.</summary>
    public async Task<List<Kategori>> ListeleAsync(KategoriTuru? tur = null, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hepsi = await birim.Depo<Kategori>().ListeleAsync(k => tur == null || k.Tur == tur, iptal);
        var altlar = hepsi.Where(k => k.UstKategoriId is not null).ToLookup(k => k.UstKategoriId!.Value);
        return [.. hepsi.Where(k => k.UstKategoriId is null).OrderBy(k => k.Tur).ThenBy(k => k.Id).SelectMany(k => altlar[k.Id].Prepend(k))];
    }

    public async Task<int> EkleAsync(string ad, KategoriTuru tur, string renk, string simge, int? ustId = null, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var ust = ustId is { } id ? await BulAsync(birim, id, iptal) : null;
        var kategori = new Kategori(ad, tur, renk, simge, ust);
        birim.Depo<Kategori>().Ekle(kategori);
        await birim.KaydetAsync(iptal);
        return kategori.Id;
    }

    public async Task GuncelleAsync(int id, string ad, string renk, string simge, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        (await BulAsync(birim, id, iptal)).Duzenle(ad, renk, simge);
        await birim.KaydetAsync(iptal);
    }

    /// <summary>Kategoriyi siler; içindeki işlemler silinmez, kategorisiz kalır.</summary>
    public async Task SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var kategori = await BulAsync(birim, id, iptal);
        if (await birim.Depo<Kategori>().VarMiAsync(k => k.UstKategoriId == id, iptal))
            throw new DogrulamaHatasi("Kategori", $"\"{kategori.Ad}\" altında başka kategoriler var. Önce onları silin.");
        birim.Depo<Kategori>().Sil(kategori);
        await birim.KaydetAsync(iptal);
    }

    internal static async Task<Kategori> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Kategori>().BulAsync(k => k.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("Kategori bulunamadı.");
}
