using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace FinansAI.Bilesenler;

/// <summary>Seçili rengi yuvarlak bir nokta ve adıyla gösteren kutu. Tıklanınca <see cref="RenkSecici"/> açılır.</summary>
public sealed class RenkKutusu : PopupContainerEdit
{
    private Color _renk;

    public RenkKutusu()
    {
        Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        Properties.ContextImageOptions.Alignment = ContextImageAlignment.Near;
    }

    public Color Renk
    {
        get => _renk;
        set
        {
            _renk = value;
            EditValue = RenkSecici.Ad(value);
            NoktayiCiz();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NoktayiCiz();
    }

    private void NoktayiCiz()
    {
        var k = DeviceDpi / 96f;
        var resim = new Bitmap((int)(18 * k), (int)(14 * k));
        using (var g = Graphics.FromImage(resim))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Cizim.Nokta(g, _renk, 0, k, 12 * k);
        }
        var eski = Properties.ContextImageOptions.Image;
        Properties.ContextImageOptions.Image = resim;
        eski?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Properties.ContextImageOptions.Image?.Dispose();
        base.Dispose(disposing);
    }
}
