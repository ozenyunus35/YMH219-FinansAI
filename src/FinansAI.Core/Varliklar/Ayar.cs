using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

/// <summary>Kullanıcıya özel bir ayar. Şifreli veritabanında durduğu için API anahtarı gibi gizli değerler de burada tutulur.</summary>
public sealed class Ayar : KullaniciyaAitVarlik
{
    private Ayar() { }

    public Ayar(string ad, string deger)
    {
        Ad = Dogrula.Metin(ad, nameof(Ad), "Ayar adı", 60);
        Degistir(deger);
    }

    public string Ad { get; private set; } = "";
    public string Deger { get; private set; } = "";

    public void Degistir(string deger) => Deger = Dogrula.Metin(deger, nameof(Deger), "Ayar değeri", 2000, 0);
}
