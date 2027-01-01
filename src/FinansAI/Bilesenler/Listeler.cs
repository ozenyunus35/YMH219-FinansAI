using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <param name="Nokta">Satır başındaki durum noktası; null ise gri.</param>
/// <param name="Tiklaninca">Verilirse satır tıklanabilir olur ve sağında ok görünür.</param>
/// <param name="Kapat">Verilirse satırın sağında, onu listeden kaldıran bir çarpı görünür (klavyede Delete).</param>
public sealed record ListeSatiri(string Baslik, string Alt, string Sag = "", Color? Nokta = null, Action? Tiklaninca = null, Color? SagRenk = null, Action? Kapat = null);

/// <summary>Durum noktalı, iki satırlı kayıt listesi.</summary>
public sealed class Liste : SatirListesi
{
    private IReadOnlyList<ListeSatiri> _satirlar = [];
    private bool _kapatUstunde;
    private int _fareY;

    /// <summary>Satırdaki çarpının ne yaptığını anlatan ipucu.</summary>
    public string KapatIpucu { get; init; } = "";

    protected override float SatirBoyu => 53;
    protected override int SatirAdedi => _satirlar.Count;

    public void Goster(IReadOnlyList<ListeSatiri> satirlar)
    {
        _satirlar = satirlar;
        SatirlarDegisti(secilebilir: satirlar.Any(s => s.Tiklaninca is not null));
    }

    protected override string SatirAdi(int sira) => _satirlar[sira] is var s ? $"{s.Baslik}, {s.Alt} {s.Sag}".TrimEnd() : "";
    protected override bool Tiklanir(int sira) => _satirlar[sira].Tiklaninca is not null;
    protected override void Kaldir(int sira) => _satirlar[sira].Kapat?.Invoke();

    protected override void Sec(int sira, int x)
    {
        if (_satirlar[sira].Kapat is { } kapat && KapatmaYeri(x)) kapat();
        else _satirlar[sira].Tiklaninca!();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _fareY = e.Y;
        base.OnMouseMove(e);
    }

    protected override void Gez(int sira, int x)
    {
        var kapat = sira >= 0 && _satirlar[sira].Kapat is not null && KapatmaYeri(x);
        if (kapat == _kapatUstunde) return;
        _kapatUstunde = kapat;
        if (kapat) Ipucu.Iste(this, new Rectangle(Width - (int)(30 * Olcek), 0, (int)(30 * Olcek), (int)Math.Min(Height, _fareY + 14 * Olcek)), KapatIpucu);
        else Ipucu.Gizle();
        Invalidate();
    }

    protected override void SatirCiz(Graphics g, int sira, RectangleF satir)
    {
        var (k, p, s) = (Olcek, Tema.Renkler, _satirlar[sira]);
        var y = satir.Y;
        if (sira == Vurgulu) Cizim.Dolgu(g, new RectangleF(0, y + 3 * k, satir.Width, satir.Height - 6 * k), 10 * k, p.SatirSecili);
        var ic = s.Tiklaninca is not null && sira == Uzerindeki ? 8 * k : 0;
        Cizim.Nokta(g, s.Nokta ?? p.SilikMetin, ic, y + satir.Height / 2 - 4 * k, 8 * k);
        var sagEn = (s.Sag.Length > 0 ? Cizim.Genislik(g, s.Sag, YaziTipi.Metin(13 * k)) + 10 * k : 18 * k) + (s.Kapat is null ? 0 : 26 * k);
        var alan = new RectangleF(21 * k + ic, y + 8 * k, satir.Width - 21 * k - ic - sagEn, 20 * k);
        Cizim.Metin(g, s.Baslik, YaziTipi.Orta(14 * k), p.Metin, alan);
        Cizim.Metin(g, s.Alt, YaziTipi.Metin(12.5f * k), p.SolukMetin, alan with { Y = y + 27 * k, Height = 18 * k });
        if (s.Kapat is not null)
            Cizim.Simge(g, "x", sira == Uzerindeki && _kapatUstunde ? p.Metin : p.SilikMetin, satir.Right - 21 * k, y + satir.Height / 2 - 7.5f * k, 15 * k);
        else if (s.Sag.Length > 0)
            Cizim.Metin(g, s.Sag, YaziTipi.Metin(13 * k), s.SagRenk ?? p.SolukMetin, satir with { Width = satir.Width - ic }, StringAlignment.Far);
        else if (s.Tiklaninca is not null)
            Cizim.Metin(g, "›", YaziTipi.Orta(15 * k), p.SilikMetin, satir with { Width = satir.Width - 2 * k - ic }, StringAlignment.Far);
    }

    private bool KapatmaYeri(int x) => x > Width - 46 * Olcek;

}

/// <param name="Oran">0 ile 1 arası; 1'den büyükse çubuk dolu görünür.</param>
/// <param name="Renk">Null ise krom geçiş.</param>
public sealed record OranSatiri(string Ad, decimal Oran, string Deger, Color? Renk = null);

/// <summary>Ad, yatay çubuk ve değerden oluşan karşılaştırma listesi.</summary>
public sealed class OranListesi : CizimKontrolu
{
    public const float SatirBoyu = 34;

    private IReadOnlyList<OranSatiri> _satirlar = [];

    public string BosMetin { get; set; } = "Bu dönemde kayıt yok";

    public void Goster(IReadOnlyList<OranSatiri> satirlar)
    {
        _satirlar = satirlar;
        AccessibleDescription = string.Join(". ", satirlar.Select(s => $"{s.Ad} {s.Deger}"));
        Invalidate();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        if (_satirlar.Count == 0)
        {
            Cizim.Metin(g, BosMetin, YaziTipi.Metin(13.5f * k), p.SolukMetin, ClientRectangle, StringAlignment.Center, cokSatir: true);
            return;
        }
        var adEni = Math.Min(Width * 0.36f, _satirlar.Max(s => Cizim.Genislik(g, s.Ad, YaziTipi.Metin(13.5f * k))) + 18 * k);
        var degerEni = _satirlar.Max(s => Cizim.Genislik(g, s.Deger, YaziTipi.Orta(13.5f * k))) + 18 * k;
        for (var i = 0; i < _satirlar.Count; i++)
        {
            var s = _satirlar[i];
            var y = i * SatirBoyu * k;
            if (y + SatirBoyu * k > Height + 8 * k) break;
            var satir = new RectangleF(0, y, Width, SatirBoyu * k);
            Cizim.Metin(g, s.Ad, YaziTipi.Metin(13.5f * k), p.SolukMetin, satir with { Width = adEni - 8 * k });
            Cizim.Cubuk(g, new RectangleF(adEni, y + (SatirBoyu / 2 - 3.5f) * k, Width - adEni - degerEni, 7 * k), s.Oran, s.Renk);
            Cizim.Metin(g, s.Deger, YaziTipi.Orta(13.5f * k), p.Metin, satir, StringAlignment.Far);
        }
    }
}

/// <summary>Yuvarlak ilerleme göstergesi.</summary>
public static class Halka
{
    public static void Ciz(Graphics g, RectangleF r, decimal yuzde, float k, Color? renk = null)
    {
        var p = Tema.Renkler;
        var kalinlik = 9 * k;
        var ic = RectangleF.Inflate(r, -kalinlik / 2, -kalinlik / 2);
        using (var iz = new Pen(p.Iz, kalinlik)) g.DrawEllipse(iz, ic);
        var aci = 360 * (float)Math.Clamp(yuzde, 0, 100) / 100;
        if (aci > 0)
        {
            using Brush firca = renk is { } duz ? new SolidBrush(duz) : new System.Drawing.Drawing2D.LinearGradientBrush(r, p.Gri, p.VurguUst, 315f);
            using var kalem = new Pen(firca, kalinlik) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            if (aci >= 359.9f) g.DrawEllipse(kalem, ic);
            else g.DrawArc(kalem, ic, -90, aci);
        }
        Cizim.Metin(g, "%" + yuzde.ToString("N0"), YaziTipi.Baslik(28 * k), p.Metin, r, StringAlignment.Center);
    }
}
