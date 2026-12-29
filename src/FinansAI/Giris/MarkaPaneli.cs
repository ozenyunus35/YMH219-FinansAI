using System.Drawing.Drawing2D;
using System.Drawing.Text;
using FinansAI.Bilesenler;

namespace FinansAI.Giris;

/// <summary>Giriş penceresinin sol bölümü: amblem, tanıtım cümlesi ve örnek bir net varlık grafiği. Tamamı elle çizilir.</summary>
internal sealed class MarkaPaneli : Control
{
    private static readonly Color _lacivert = Color.FromArgb(0x0E, 0x23, 0x40);
    private static readonly Color _koyuLacivert = Color.FromArgb(0x09, 0x18, 0x2D);
    private static readonly Color _altin = Color.FromArgb(0xC9, 0x99, 0x4A);
    private static readonly Color _soluk = Color.FromArgb(0xA9, 0xB7, 0xCA);
    private static readonly Color _cizgiRengi = Color.FromArgb(0x24, 0x3B, 0x5C);

    private static readonly (string Baslik, string Aciklama)[] _ozellikler =
    [
        ("Harcama analizi", "İşlemler yapay zekâ ile sınıflandırılır."),
        ("Öngörü", "Ay sonu gideri geçmiş aylardan tahmin edilir."),
        ("Gizlilik", "Veriler bu bilgisayarda, şifreli saklanır.")
    ];

    /// <summary>Örnek hesabın altı aylık net varlığı (bin TL).</summary>
    private static readonly (string Ay, float Deger)[] _ornek = [("Tem", 105.3f), ("Ağu", 126.3f), ("Eyl", 142.0f), ("Eki", 163.1f), ("Kas", 178.5f), ("Ara", 174.8f)];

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

        using (var zemin = new LinearGradientBrush(ClientRectangle, _lacivert, _koyuLacivert, 90f)) g.FillRectangle(zemin, ClientRectangle);
        using (var serit = new SolidBrush(_altin)) g.FillRectangle(serit, Width - 3 * k, 0, 3 * k, Height);

        var x = 44 * k;
        AmblemCiz(g, x, 42 * k, k);
        using var baslik = Cizim.Yazi("Segoe UI Semibold", 25, k);
        using var govde = Cizim.Yazi("Segoe UI", 13.5f, k);
        using var solukFirca = new SolidBrush(_soluk);
        g.DrawString("Kişisel finans yönetimi\nve harcama analizi", baslik, Brushes.White, x - 3 * k, 112 * k);

        GrafikCiz(g, new RectangleF(x, 208 * k, Width - 2 * x, 180 * k), k);

        using var kalin = Cizim.Yazi("Segoe UI Semibold", 13.5f, k);
        using var ince = new Pen(_cizgiRengi, k);
        var y = 420 * k;
        foreach (var (ad, aciklama) in _ozellikler)
        {
            g.DrawLine(ince, x, y - 12 * k, Width - x, y - 12 * k);
            g.DrawString(ad, kalin, Brushes.White, x - 2 * k, y);
            g.DrawString(aciklama, govde, solukFirca, x + 124 * k, y);
            y += 43 * k;
        }

        using var kucuk = Cizim.Yazi("Segoe UI", 11.5f, k);
        g.DrawString("YMH219 Nesne Tabanlı Programlama · Dönem projesi", kucuk, solukFirca, x - 2 * k, Height - 40 * k);
    }

    private static void AmblemCiz(Graphics g, float x, float y, float k)
    {
        using var kalem = new Pen(_altin, 1.6f * k);
        var kutu = new RectangleF(x, y, 38 * k, 38 * k);
        g.DrawRectangle(kalem, kutu.X, kutu.Y, kutu.Width, kutu.Height);
        using var harf = Cizim.Yazi("Georgia", 17, k);
        using var altin = new SolidBrush(Color.FromArgb(0xE3, 0xBE, 0x7E));
        using var orta = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("FA", harf, altin, kutu with { Y = kutu.Y + k }, orta);
        using var ad = Cizim.Yazi("Segoe UI Semibold", 20, k);
        g.DrawString("FinansAI", ad, Brushes.White, x + 48 * k, y + 5 * k);
    }

    private static void GrafikCiz(Graphics g, RectangleF alan, float k)
    {
        using var kucuk = Cizim.Yazi("Segoe UI", 11.5f, k);
        using var soluk = new SolidBrush(_soluk);
        g.DrawString("Net varlık, bin TL (örnek veri)", kucuk, soluk, alan.X - 2 * k, alan.Y);

        var cizim = RectangleF.FromLTRB(alan.X + 34 * k, alan.Y + 30 * k, alan.Right - 18 * k, alan.Bottom - 22 * k);
        using var ince = new Pen(_cizgiRengi, k);
        for (var deger = 100; deger <= 200; deger += 50)
        {
            var y = Y(deger);
            g.DrawLine(ince, cizim.X, y, alan.Right, y);
            g.DrawString(deger.ToString(), kucuk, soluk, alan.X - 2 * k, y - 8 * k);
        }
        var noktalar = _ornek.Select((o, i) => new PointF(cizim.X + 12 * k + (cizim.Width - 12 * k) * i / (_ornek.Length - 1), Y(o.Deger))).ToArray();
        using (var kalem = new Pen(_altin, 2 * k) { LineJoin = LineJoin.Round }) g.DrawLines(kalem, noktalar);
        using var altin = new SolidBrush(_altin);
        using var orta = new StringFormat { Alignment = StringAlignment.Center };
        for (var i = 0; i < noktalar.Length; i++)
        {
            g.FillEllipse(altin, noktalar[i].X - 3 * k, noktalar[i].Y - 3 * k, 6 * k, 6 * k);
            g.DrawString(_ornek[i].Ay, kucuk, soluk, noktalar[i].X, cizim.Bottom + 5 * k, orta);
        }

        float Y(float deger) => cizim.Bottom - (deger - 100) / 100 * cizim.Height;
    }
}
