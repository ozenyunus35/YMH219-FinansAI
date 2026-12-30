using FinansAI.Core.Arayuzler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Ayar adları tek yerde durur; yazım hatası yüzünden iki farklı ayar oluşmaz.</summary>
public static class AyarAdlari
{
    /// <summary>"evet" ise asistan soruları ve gereken özet rakamları Claude'a gönderebilir.</summary>
    public const string BulutAsistanIzni = "asistan.bulut-izni";
    public const string ClaudeAnahtari = "asistan.claude-anahtari";
    public const string OtomatikKilitDakikasi = "guvenlik.otomatik-kilit";
    public const string KapatilanUyarilar = "uyari.kapatilan";
}

public sealed class AyarServisi(ICalismaBirimiFabrikasi fabrika)
{
    public async Task<string?> OkuAsync(string ad, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return (await birim.Depo<Ayar>().BulAsync(a => a.Ad == ad, iptal))?.Deger;
    }

    /// <summary>Değer null ya da boşsa ayarı siler.</summary>
    public async Task YazAsync(string ad, string? deger, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var depo = birim.Depo<Ayar>();
        var mevcut = await depo.BulAsync(a => a.Ad == ad, iptal);
        if (string.IsNullOrWhiteSpace(deger))
        {
            if (mevcut is not null) depo.Sil(mevcut);
        }
        else if (mevcut is null) depo.Ekle(new Ayar(ad, deger.Trim()));
        else mevcut.Degistir(deger.Trim());
        await birim.KaydetAsync(iptal);
    }
}
