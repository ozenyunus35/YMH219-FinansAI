using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Arayuzler;

/// <summary>Giriş yapmış kullanıcının kimliği.</summary>
public sealed record OturumBilgisi(int KullaniciId, string KullaniciAdi, string AdSoyad, KullaniciRolu Rol, bool Tanitim = false);

public interface IOturum
{
    OturumBilgisi? Aktif { get; }

    /// <summary>Oturum açık değilse <see cref="YetkiHatasi"/> fırlatır.</summary>
    OturumBilgisi Zorunlu => Aktif ?? throw new YetkiHatasi("Bu işlem için giriş yapmalısınız.");

    event EventHandler? Degisti;

    void Baslat(OturumBilgisi bilgi);
    void Bitir();
}
