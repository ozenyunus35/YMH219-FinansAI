using FinansAI.Core.Arayuzler;

namespace FinansAI.Core.Servisler;

/// <summary>Giriş denemesinin olası sonuçları. Arayüz, hangi alt türün geldiğine göre davranır.</summary>
public abstract record GirisSonucu
{
    private GirisSonucu() { }

    public sealed record Basarili(OturumBilgisi Oturum) : GirisSonucu;

    /// <summary>Parola doğru, şimdi telefondaki kod isteniyor.</summary>
    public sealed record IkiAdimGerekli : GirisSonucu;

    public sealed record Basarisiz(string Mesaj) : GirisSonucu;

    public sealed record Kilitli(TimeSpan Kalan) : GirisSonucu;
}
