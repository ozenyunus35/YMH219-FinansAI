using System.Drawing.Drawing2D;
using DevExpress.Utils.Svg;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Elle çizilen bileşenlerin ortak çizim yardımcıları.</summary>
internal static class Cizim
{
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

    public static void Simge(Graphics g, string ad, Color renk, float x, float y, float boyut)
    {
        var kenar = Math.Max(1, (int)Math.Round(boyut));
        using var resim = SvgBitmap.Create(SimgeDeposu.Al(ad, renk)).Render(new Size(kenar, kenar), null);
        g.DrawImage(resim, x, y);
    }

    public static Font Yazi(string ad, float piksel, float olcek) => new(ad, piksel * olcek, FontStyle.Regular, GraphicsUnit.Pixel);

    public static Color Seffaf(Color renk, int alfa) => Color.FromArgb(alfa, renk);

    public static Color Renk(string kod) => ColorTranslator.FromHtml(kod);
}
