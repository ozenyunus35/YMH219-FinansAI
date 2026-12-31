using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DevExpress.Utils.Svg;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Elle çizilen bileşenlerin ortak çizim yardımcıları.</summary>
internal static class Cizim
{
    private static readonly ConcurrentDictionary<(string Ad, int Renk, int Boyut), Bitmap> _simgeler = new();
    private static readonly StringFormat _tekSatir = BicimKur(StringFormatFlags.NoWrap);
    private static readonly StringFormat _cokSatir = BicimKur(0);

    /// <summary>Kenarları yumuşak, yazıları okunur çizim için.</summary>
    public static void Hazirla(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
    }

    public static GraphicsPath YuvarlakKose(RectangleF r, float yaricap)
    {
        var yol = new GraphicsPath();
        var cap = Math.Min(yaricap * 2, Math.Min(r.Width, r.Height));
        if (cap <= 0)
        {
            yol.AddRectangle(r);
            return yol;
        }
        yol.AddArc(r.X, r.Y, cap, cap, 180, 90);
        yol.AddArc(r.Right - cap, r.Y, cap, cap, 270, 90);
        yol.AddArc(r.Right - cap, r.Bottom - cap, cap, cap, 0, 90);
        yol.AddArc(r.X, r.Bottom - cap, cap, cap, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    /// <summary>Yukarıdan aşağı renk geçişli, ince kenarlı yuvarlak yüzey: kart, düğme ve menüler.</summary>
    public static void Yuzey(Graphics g, RectangleF r, float yaricap, Color ust, Color alt, Color? kenar = null, Color? isik = null)
    {
        if (r.Width < 1 || r.Height < 1) return;
        using var yol = YuvarlakKose(r, yaricap);
        using (var dolgu = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), ust, alt, LinearGradientMode.Vertical)) g.FillPath(dolgu, yol);
        if (kenar is { } k)
        {
            // Wine kenar çizgisini yarım piksel sağa ve alta kaydırır; pay bırakılmazsa o iki kenar dışarıda kalır.
            using var cerceve = YuvarlakKose(CalismaOrtami.Wine ? r with { Width = r.Width - 1, Height = r.Height - 1 } : r, yaricap);
            using var kalem = new Pen(k);
            g.DrawPath(kalem, cerceve);
        }
        if (isik is not { } renk || r.Width <= yaricap * 2) return;
        using var cizgi = new Pen(renk);
        var x = Math.Min(yaricap, r.Height / 2);
        g.DrawLine(cizgi, r.X + x, r.Y + 1, r.Right - x, r.Y + 1);
    }

    public static void Dolgu(Graphics g, RectangleF r, float yaricap, Color renk)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using var yol = YuvarlakKose(r, yaricap);
        using var firca = new SolidBrush(renk);
        g.FillPath(firca, yol);
    }

    /// <summary>Soldan sağa dolan ilerleme çubuğu. Renk verilmezse griden kroma geçer.</summary>
    public static void Cubuk(Graphics g, RectangleF r, decimal oran, Color? renk = null)
    {
        var p = Tema.Renkler;
        Dolgu(g, r, r.Height / 2, p.Iz);
        if (oran <= 0) return;
        var dolu = r with { Width = Math.Max(r.Height, r.Width * (float)Math.Min(1, oran)) };
        using var yol = YuvarlakKose(dolu, r.Height / 2);
        using Brush firca = renk is { } duz ? new SolidBrush(duz) : new LinearGradientBrush(RectangleF.Inflate(dolu, 1, 1), p.Gri, p.VurguUst, LinearGradientMode.Horizontal);
        g.FillPath(firca, yol);
    }

    public static void Metin(Graphics g, string metin, Font yazi, Color renk, RectangleF alan,
        StringAlignment yatay = StringAlignment.Near, StringAlignment dikey = StringAlignment.Center, bool cokSatir = false)
    {
        if (metin.Length == 0 || alan.Width <= 0) return;
        using var bicim = (StringFormat)(cokSatir ? _cokSatir : _tekSatir).Clone();
        bicim.Alignment = yatay;
        bicim.LineAlignment = dikey;
        using var firca = new SolidBrush(renk);
        g.DrawString(metin, yazi, firca, alan, bicim);
    }

    public static float Genislik(Graphics g, string metin, Font yazi) => g.MeasureString(metin, yazi, PointF.Empty, _tekSatir).Width;

    public static float Yukseklik(Graphics g, string metin, Font yazi, float genislik) => g.MeasureString(metin, yazi, new SizeF(genislik, 10000), _cokSatir).Height;

    /// <summary>Kontrol henüz çizilmeden yazı ölçmek için.</summary>
    public static float Genislik(string metin, Font yazi)
    {
        using var resim = new Bitmap(1, 1);
        using var g = Graphics.FromImage(resim);
        Hazirla(g);
        return Genislik(g, metin, yazi);
    }

    public static void Simge(Graphics g, string ad, Color renk, float x, float y, float boyut)
    {
        var kenar = Math.Max(1, (int)Math.Round(boyut));
        var resim = _simgeler.GetOrAdd((ad, renk.ToArgb(), kenar),
            a => new Bitmap(SvgBitmap.Create(SimgeDeposu.Al(a.Ad, Color.FromArgb(a.Renk))).Render(new Size(a.Boyut, a.Boyut), null)));
        g.DrawImage(resim, new Rectangle((int)Math.Round(x), (int)Math.Round(y), kenar, kenar));
    }

    /// <summary>Uygulamanın küçük amblemi.</summary>
    public static void Amblem(Graphics g, float x, float y, float boyut)
    {
        var kenar = (int)Math.Round(boyut);
        var resim = _simgeler.GetOrAdd(("#amblem", 0, kenar), a =>
        {
            using var buyuk = UygulamaSimgesi.Resim(256);
            var kucuk = new Bitmap(a.Boyut, a.Boyut);
            using var tuval = Graphics.FromImage(kucuk);
            tuval.InterpolationMode = InterpolationMode.HighQualityBicubic;
            tuval.PixelOffsetMode = PixelOffsetMode.HighQuality;
            tuval.DrawImage(buyuk, 0, 0, a.Boyut, a.Boyut);
            return kucuk;
        });
        g.DrawImage(resim, new Rectangle((int)x, (int)y, kenar, kenar));
    }

    /// <summary>Artışı ya da azalışı gösteren küçük üçgen.</summary>
    public static void Ucgen(Graphics g, bool yukari, Color renk, float x, float y, float boyut)
    {
        using var firca = new SolidBrush(renk);
        g.FillPolygon(firca, yukari
            ? [new PointF(x, y + boyut), new PointF(x + boyut, y + boyut), new PointF(x + boyut / 2, y)]
            : [new PointF(x, y), new PointF(x + boyut, y), new PointF(x + boyut / 2, y + boyut)]);
    }

    public static void Nokta(Graphics g, Color renk, float x, float y, float cap)
    {
        using var firca = new SolidBrush(renk);
        g.FillEllipse(firca, x, y, cap, cap);
    }

    public static void Cizgi(Graphics g, Color renk, float x1, float y1, float x2, float y2, float kalinlik = 1)
    {
        using var kalem = new Pen(renk, kalinlik);
        g.DrawLine(kalem, x1, y1, x2, y2);
    }

    public static Color Seffaf(Color renk, int alfa) => Color.FromArgb(alfa, renk);

    /// <summary>Yarı saydam rengin zemin üstünde görünen düz karşılığı (DevExpress bileşenleri için).</summary>
    public static Color Karistir(Color ust, Color zemin)
    {
        var a = ust.A / 255f;
        return Color.FromArgb((int)(ust.R * a + zemin.R * (1 - a)), (int)(ust.G * a + zemin.G * (1 - a)), (int)(ust.B * a + zemin.B * (1 - a)));
    }

    public static Color Renk(string kod) => ColorTranslator.FromHtml(kod);

    private static StringFormat BicimKur(StringFormatFlags ek) => new(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormat.GenericTypographic.FormatFlags & ~StringFormatFlags.LineLimit | StringFormatFlags.MeasureTrailingSpaces | ek,
        Trimming = StringTrimming.EllipsisCharacter
    };
}

/// <summary>Kendi kendini çizen bileşenlerin ortak davranışı: titremesiz çizim, tema ve fare takibi.</summary>
public abstract class CizimKontrolu : Control
{
    protected CizimKontrolu()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        BackColor = Color.Transparent;
        Tema.Degisti += TemaDegisti;
    }

    protected float Olcek => DeviceDpi / 96f;
    protected bool Uzerinde { get; private set; }

    protected abstract void Ciz(Graphics g);

    protected sealed override void OnPaint(PaintEventArgs e)
    {
        Cizim.Hazirla(e.Graphics);
        Ciz(e.Graphics);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Uzerinde = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Uzerinde = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    private void TemaDegisti(object? gonderen, EventArgs e) => Invalidate();

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}
