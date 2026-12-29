using System.Drawing.Drawing2D;
using FinansAI.Altyapi;
using FinansAI.Core.Guvenlik;

namespace FinansAI.Giris;

/// <summary>Parola yazılırken gücünü dört parçalı bir çubukla ve sözle gösterir.</summary>
internal sealed class ParolaGucuCubugu : Control
{
    private const int Parca = 4;

    private ParolaGucu _guc;
    private bool _bos = true;

    public ParolaGucuCubugu()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        AccessibleName = "Parola gücü";
    }

    public void Goster(string parola)
    {
        _bos = parola.Length == 0;
        _guc = ParolaKurallari.Gucu(parola);
        AccessibleDescription = Aciklama();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var k = DeviceDpi / 96f;
        var metinGenisligi = 92 * k;
        var bosluk = 5 * k;
        var genislik = (Width - metinGenisligi - bosluk * Parca) / Parca;
        var renk = Renk();
        for (var i = 0; i < Parca; i++)
        {
            using var firca = new SolidBrush(!_bos && i < (int)_guc ? renk : Tema.Renkler.Kenar);
            var kutu = new RectangleF(i * (genislik + bosluk), Height / 2f - 2 * k, genislik, 4 * k);
            using var yol = new GraphicsPath();
            yol.AddArc(kutu.X, kutu.Y, kutu.Height, kutu.Height, 90, 180);
            yol.AddArc(kutu.Right - kutu.Height, kutu.Y, kutu.Height, kutu.Height, 270, 180);
            yol.CloseFigure();
            g.FillPath(firca, yol);
        }
        if (_bos) return;
        using var yazi = new Font("Segoe UI", 12 * k, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, Aciklama(), yazi, new Rectangle((int)(Width - metinGenisligi), 0, (int)metinGenisligi, Height), renk,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }

    private Color Renk() => _guc switch
    {
        ParolaGucu.CokZayif or ParolaGucu.Zayif => Tema.Renkler.Hata,
        ParolaGucu.Orta => Tema.Renkler.Uyari,
        _ => Tema.Renkler.Vurgu
    };

    private string Aciklama() => _bos ? "" : _guc switch
    {
        ParolaGucu.CokZayif or ParolaGucu.Zayif => "Zayıf",
        ParolaGucu.Orta => "Orta",
        ParolaGucu.Guclu => "Güçlü",
        _ => "Çok güçlü"
    };
}
