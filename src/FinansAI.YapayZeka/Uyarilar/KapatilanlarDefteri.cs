using FinansAI.Core.Servisler;

namespace FinansAI.YapayZeka.Uyarilar;

/// <summary>Kullanıcının "gördüm" deyip kapattığı uyarı ve önerilerin listesi. Tek bir ayarda saklanır.</summary>
public sealed class KapatilanlarDefteri(AyarServisi ayarlar)
{
    private const char Ayrac = '|';

    /// <summary>Ayar değerinin sığabileceği uzunluk. Aşılınca en eski kapatmalar unutulur.</summary>
    private const int EnUzunKayit = 1900;

    public async Task<IReadOnlyList<string>> OkuAsync(CancellationToken iptal = default) =>
        (await ayarlar.OkuAsync(AyarAdlari.KapatilanUyarilar, iptal))?.Split(Ayrac, StringSplitOptions.RemoveEmptyEntries) ?? [];

    public async Task EkleAsync(string anahtar, CancellationToken iptal = default)
    {
        anahtar = anahtar.Replace(Ayrac, ' ');
        var liste = (await OkuAsync(iptal)).ToList();
        if (liste.Contains(anahtar)) return;
        liste.Add(anahtar);
        while (liste.Sum(a => a.Length + 1) > EnUzunKayit) liste.RemoveAt(0);
        await ayarlar.YazAsync(AyarAdlari.KapatilanUyarilar, string.Join(Ayrac, liste), iptal);
    }

    public Task TemizleAsync(CancellationToken iptal = default) => ayarlar.YazAsync(AyarAdlari.KapatilanUyarilar, null, iptal);
}
