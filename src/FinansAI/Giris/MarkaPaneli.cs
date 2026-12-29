using System.Drawing.Drawing2D;
using System.Drawing.Text;
using FinansAI.Altyapi;

namespace FinansAI.Giris;

/// <summary>Giriş penceresinin sol yarısı: logo, tanıtım cümlesi ve örnek bir harcama grafiği. Tamamı elle çizilir.</summary>
internal sealed class MarkaPaneli : Control
{
    private static readonly Color _ust = Color.FromArgb(6, 78, 59);
    private static readonly Color _alt = Color.FromArgb(10, 22, 38);
    private static readonly Color _acikYesil = Color.FromArgb(110, 231, 183);

    private static readonly (string Simge, string Metin)[] _ozellikler =
    [
        ("sparkles", "Harcamalarını yapay zekâ sınıflandırır"),
        ("trending-up", "Ay sonunu bugünden tahmin eder"),
        ("shield-check", "Verilerin bu bilgisayarda, şifreli kalır")
    ];

    private static readonly float[] _cizgi = [0.30f, 0.38f, 0.33f, 0.47f, 0.42f, 0.58f, 0.52f, 0.69f, 0.64f, 0.82f];

    public MarkaPaneli()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        AccessibleName = "FinansAI tanıtım alanı";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var k = DeviceDpi / 96f;

        using (var zemin = new LinearGradientBrush(ClientRectangle, _ust, _alt, 65f))
            g.FillRectangle(zemin, ClientRectangle);
        Isik(g, Width * 0.95f, -Height * 0.05f, 320 * k);
        Isik(g, -40 * k, Height * 0.95f, 260 * k);

        var x = 48 * k;
        LogoCiz(g, x, 46 * k, k);

        using var baslik = Yazi("Segoe UI Semibold", 30, k);
        using var govde = Yazi("Segoe UI", 15, k);
        g.DrawString("Paranın nereye\ngittiğini bil.", baslik, Brushes.White, x - 4 * k, 118 * k);

        GrafikCiz(g, new RectangleF(x, 228 * k, Width - 2 * x, 176 * k), k);

        using var acikMetin = new SolidBrush(Color.FromArgb(214, 226, 236));
        var y = 436 * k;
        foreach (var (simge, metin) in _ozellikler)
        {
            SimgeCiz(g, simge, _acikYesil, x, y, 20 * k);
            g.DrawString(metin, govde, acikMetin, x + 32 * k, y - 1 * k);
            y += 38 * k;
        }
    }

    private static void LogoCiz(Graphics g, float x, float y, float k)
    {
        var kutu = new RectangleF(x, y, 40 * k, 40 * k);
        using (var yol = YuvarlakKose(kutu, 11 * k))
        using (var dolgu = new LinearGradientBrush(kutu, Color.FromArgb(52, 211, 153), Color.FromArgb(5, 150, 105), 45f))
            g.FillPath(dolgu, yol);
        SimgeCiz(g, "wallet", Color.White, x + 9 * k, y + 9 * k, 22 * k);
        using var ad = Yazi("Segoe UI Semibold", 21, k);
        g.DrawString("FinansAI", ad, Brushes.White, x + 50 * k, y + 5 * k);
    }

    private static void GrafikCiz(Graphics g, RectangleF kart, float k)
    {
        using (var yol = YuvarlakKose(kart, 16 * k))
        using (var dolgu = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
        using (var kenar = new Pen(Color.FromArgb(38, 255, 255, 255), k))
        {
            g.FillPath(dolgu, yol);
            g.DrawPath(kenar, yol);
        }

        using var kucuk = Yazi("Segoe UI", 12.5f, k);
        using var buyuk = Yazi("Segoe UI Semibold", 23, k);
        using var soluk = new SolidBrush(Color.FromArgb(170, 196, 206));
        using var yesil = new SolidBrush(_acikYesil);
        g.DrawString("Birikim (örnek)", kucuk, soluk, kart.X + 18 * k, kart.Y + 14 * k);
        g.DrawString("₺24.850", buyuk, Brushes.White, kart.X + 15 * k, kart.Y + 32 * k);
        g.DrawString("+%12 bu ay", kucuk, yesil, kart.Right - 92 * k, kart.Y + 42 * k);

        var alan = RectangleF.FromLTRB(kart.X + 18 * k, kart.Y + 78 * k, kart.Right - 18 * k, kart.Bottom - 18 * k);
        var noktalar = _cizgi.Select((d, i) =>
            new PointF(alan.X + alan.Width * i / (_cizgi.Length - 1), alan.Bottom - alan.Height * d)).ToArray();
        using (var dolguYolu = new GraphicsPath())
        {
            dolguYolu.AddCurve(noktalar, 0.4f);
            dolguYolu.AddLine(noktalar[^1], new PointF(alan.Right, alan.Bottom));
            dolguYolu.AddLine(new PointF(alan.Right, alan.Bottom), new PointF(alan.X, alan.Bottom));
            using var gecis = new LinearGradientBrush(RectangleF.Inflate(alan, 2, 2), Color.FromArgb(110, 52, 211, 153), Color.FromArgb(0, 52, 211, 153), 90f);
            g.FillPath(gecis, dolguYolu);
        }
        using (var kalem = new Pen(_acikYesil, 2.4f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(kalem, noktalar, 0.4f);
        var son = noktalar[^1];
        g.FillEllipse(Brushes.White, son.X - 4.5f * k, son.Y - 4.5f * k, 9 * k, 9 * k);
    }

    private static void SimgeCiz(Graphics g, string ad, Color renk, float x, float y, float boyut)
    {
        using var resim = DevExpress.Utils.Svg.SvgBitmap.Create(SimgeDeposu.Al(ad, renk)).Render(new Size((int)boyut, (int)boyut), null);
        g.DrawImage(resim, x, y);
    }

    private static void Isik(Graphics g, float x, float y, float yaricap)
    {
        using var yol = new GraphicsPath();
        yol.AddEllipse(x - yaricap, y - yaricap, yaricap * 2, yaricap * 2);
        using var firca = new PathGradientBrush(yol) { CenterColor = Color.FromArgb(70, 16, 185, 129), SurroundColors = [Color.Transparent] };
        g.FillPath(firca, yol);
    }

    private static Font Yazi(string ad, float piksel, float k) => new(ad, piksel * k, FontStyle.Regular, GraphicsUnit.Pixel);

    private static GraphicsPath YuvarlakKose(RectangleF r, float yaricap)
    {
        var cap = yaricap * 2;
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, cap, cap, 180, 90);
        yol.AddArc(r.Right - cap, r.Y, cap, cap, 270, 90);
        yol.AddArc(r.Right - cap, r.Bottom - cap, cap, cap, 0, 90);
        yol.AddArc(r.X, r.Bottom - cap, cap, cap, 90, 90);
        yol.CloseFigure();
        return yol;
    }
}
