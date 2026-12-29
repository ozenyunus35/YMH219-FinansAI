using System.Drawing.Drawing2D;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Giris;

/// <summary>Giriş penceresinin arka planı: amblem, tanıtım cümlesi ve alttaki üç özellik. Kart bunun üstünde durur.</summary>
internal sealed class Sahne : Panel
{
    private static readonly (string Baslik, string Aciklama)[] _ozellikler =
    [
        ("Şifreli kayıt", "Veriler bu bilgisayarda"),
        ("Akıllı kategori", "Harcama kendi ayrılır"),
        ("Ay sonu tahmini", "Geçmişe bakarak")
    ];

    private readonly Image _amblem;
    private Bitmap? _hazir;

    public Sahne()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        AccessibleName = "FinansAI tanıtım alanı";
        _amblem = Image.FromStream(typeof(Sahne).Assembly.GetManifestResourceStream("gorsel.amblem")!);
        Tema.Degisti += TemaDegisti;
        BackColor = Tema.Renkler.Zemin;
    }

    /// <summary>Kartın sol kenarı; amblem ve yazılar bunun solunda kalır.</summary>
    public int KartSol { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width == 0 || Height == 0) return;
        if (_hazir is null || _hazir.Size != ClientSize)
        {
            _hazir?.Dispose();
            _hazir = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(_hazir);
            Cizim.Hazirla(g);
            SahneyiCiz(g);
        }
        e.Graphics.DrawImageUnscaled(_hazir, 0, 0);
    }

    private void SahneyiCiz(Graphics g)
    {
        var (k, p) = (DeviceDpi / 96f, Tema.Renkler);
        g.Clear(p.Zemin);

        // Amblem: karta kadar olan alanın sağında, altı zemine karışarak durur.
        var boy = Math.Min(Height * 0.84f, KartSol * 0.56f * _amblem.Height / _amblem.Width);
        var en = boy * _amblem.Width / _amblem.Height;
        var kutu = new RectangleF(KartSol - en - 26 * k, Height * 0.035f, en, boy);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(_amblem, kutu);
        var solma = new RectangleF(0, kutu.Bottom - boy * 0.5f, KartSol, boy * 0.5f + 2);
        using (var perde = new LinearGradientBrush(RectangleF.Inflate(solma, 0, 1), Color.FromArgb(0, p.Zemin), p.Zemin, LinearGradientMode.Vertical)
               { InterpolationColors = new ColorBlend { Colors = [Color.FromArgb(0, p.Zemin), Color.FromArgb(200, p.Zemin), p.Zemin], Positions = [0, 0.7f, 1] } })
            g.FillRectangle(perde, solma);

        var x = 40 * k;
        MarkaCiz(g, x, 28 * k, k);

        var baslik = YaziTipi.Baslik(39 * k);
        var y = Height - 262 * k;
        const string ilk = "Paranı ";
        Cizim.Metin(g, ilk, baslik, p.Metin, new RectangleF(x - 2 * k, y, 300 * k, 48 * k));
        var sol = x - 2 * k + Cizim.Genislik(g, ilk, baslik);
        using (var egik = new Font("Georgia", 40 * k, FontStyle.Italic, GraphicsUnit.Pixel))
        using (var krom = new LinearGradientBrush(new RectangleF(sol, y, 170 * k, 48 * k), p.Metin, p.Gri, 20f))
            g.DrawString("akıllıca", egik, krom, sol, y - 1 * k, StringFormat.GenericTypographic);
        Cizim.Metin(g, "yönet", baslik, p.Metin, new RectangleF(x - 2 * k, y + 45 * k, 300 * k, 48 * k));
        Cizim.Metin(g, "Gelir, gider, bütçe ve hedefler tek yerde.\nVerilerin bilgisayarında şifreli durur.", YaziTipi.Metin(15 * k), p.SolukMetin,
            new RectangleF(x, y + 102 * k, 330 * k, 50 * k), dikey: StringAlignment.Near, cokSatir: true);

        var altY = Height - 74 * k;
        var alan = KartSol - x - 26 * k;
        Cizim.Cizgi(g, p.Kenar, x, altY, x + alan, altY);
        for (var i = 0; i < _ozellikler.Length; i++)
        {
            var sutun = x + alan * i / 3;
            if (i > 0) Cizim.Cizgi(g, p.Kenar, sutun, altY, sutun, Height);
            var ic = i == 0 ? 0 : 14 * k;
            Cizim.Metin(g, _ozellikler[i].Baslik, YaziTipi.Baslik(16.5f * k), p.Metin, new RectangleF(sutun + ic, altY + 12 * k, alan / 3 - ic, 24 * k));
            Cizim.Metin(g, _ozellikler[i].Aciklama, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(sutun + ic, altY + 37 * k, alan / 3 - ic, 20 * k));
        }
    }

    /// <summary>Küçük amblem ve uygulamanın adı.</summary>
    internal static void MarkaCiz(Graphics g, float x, float y, float k)
    {
        Cizim.Amblem(g, x, y, 30 * k);
        Cizim.Metin(g, "FinansAI", YaziTipi.Baslik(17.5f * k), Tema.Renkler.Metin, new RectangleF(x + 40 * k, y, 140 * k, 30 * k));
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Sifirla(); }

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
        BackColor = Tema.Renkler.Zemin;
        Sifirla();
    }

    private void Sifirla()
    {
        _hazir?.Dispose();
        _hazir = null;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Tema.Degisti -= TemaDegisti;
            _hazir?.Dispose();
            _amblem.Dispose();
        }
        base.Dispose(disposing);
    }
}
