using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.YapayZeka.Asistan;

/// <summary>
/// Soruyu uygun motora iletir. Claude yalnızca kullanıcı açıkça izin verdiyse ve anahtar girdiyse kullanılır;
/// yanıt alınamazsa soru yerel motorla yanıtlanır, böylece sohbet hiç kesilmez.
/// </summary>
public sealed class AsistanServisi : IDisposable
{
    private const int EnUzunSoru = 1000;

    private readonly AyarServisi _ayarlar;
    private readonly YerelAsistan _yerel;
    private readonly Func<string, IAsistan> _bulutOlustur;
    private (string Anahtar, IAsistan Asistan)? _bulut;

    public AsistanServisi(AyarServisi ayarlar, YerelAsistan yerel, Func<string, IAsistan> bulutOlustur, IOturum oturum)
    {
        (_ayarlar, _yerel, _bulutOlustur) = (ayarlar, yerel, bulutOlustur);
        // Bir kullanıcının konuşması, sonra giren kullanıcıya taşınmamalı.
        oturum.Degisti += (_, _) => Sifirla();
    }

    public async Task<bool> BulutAcikMiAsync(CancellationToken iptal = default) =>
        await _ayarlar.OkuAsync(AyarAdlari.BulutAsistanIzni, iptal) == "evet" && await _ayarlar.OkuAsync(AyarAdlari.ClaudeAnahtari, iptal) is { Length: > 0 };

    public async Task<AsistanYaniti> SorAsync(string soru, CancellationToken iptal = default)
    {
        var temiz = Dogrula.Metin(soru, "Soru", "Soru", EnUzunSoru);
        if (!await BulutAcikMiAsync(iptal)) return await _yerel.SorAsync(temiz, iptal);
        try
        {
            return await BulutuAl((await _ayarlar.OkuAsync(AyarAdlari.ClaudeAnahtari, iptal))!).SorAsync(temiz, iptal);
        }
        catch (AsistanHatasi hata)
        {
            return await _yerel.SorAsync(temiz, iptal) with { Not = hata.Message + " Yanıt yerel motordan." };
        }
    }

    public void Sifirla()
    {
        (_bulut?.Asistan as IDisposable)?.Dispose();
        _bulut = null;
        _yerel.Sifirla();
    }

    public void Dispose() => Sifirla();

    private IAsistan BulutuAl(string anahtar)
    {
        if (_bulut is { } mevcut && mevcut.Anahtar == anahtar) return mevcut.Asistan;
        Sifirla();
        _bulut = (anahtar, _bulutOlustur(anahtar));
        return _bulut.Value.Asistan;
    }
}
