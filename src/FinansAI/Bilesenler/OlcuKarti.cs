using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Tek bir sayıyı öne çıkaran küçük kart: üstte adı, ortada değeri, altta kısa açıklaması.</summary>
public sealed class OlcuKarti(string ad) : Kart
{
    /// <summary>96 DPI'daki yükseklik.</summary>
    public const int Boy = 112;

    private string _deger = "";
    private string _aciklama = "";
    private Color? _renk;

    public void Goster(string deger, string aciklama, Color? renk = null)
    {
        (_deger, _aciklama, _renk) = (deger, aciklama, renk);
        AccessibleName = ad;
        AccessibleDescription = $"{deger}. {aciklama}";
        Invalidate();
    }

    protected override void IcerigiCiz(Graphics g, RectangleF alan)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var x = 20 * k;
        var en = Width - 2 * x;
        Cizim.Metin(g, ad, YaziTipi.Orta(13 * k), p.SolukMetin, new RectangleF(x, 14 * k, en, 20 * k));
        Cizim.Metin(g, _deger, YaziTipi.Baslik(25 * k), _renk ?? p.Metin, new RectangleF(x - 1 * k, 37 * k, en, 34 * k));
        Cizim.Metin(g, _aciklama, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(x, 76 * k, en, 20 * k));
    }
}
