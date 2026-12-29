using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Uygulamadaki düğmelerin tek tip görünmesi için hazır kalıplar.</summary>
internal static class Dugmeler
{
    public static SimpleButton Ana(string metin, string simge, EventHandler tiklaninca) => Olustur(metin, simge, tiklaninca, d =>
    {
        d.Appearance.BackColor = DXSkinColors.FillColors.Success;
        d.Appearance.Options.UseBackColor = true;
    }, () => Color.White);

    public static SimpleButton Yan(string metin, string simge, EventHandler tiklaninca) => Olustur(metin, simge, tiklaninca, _ => { }, () => Tema.Renkler.Metin);

    public static SimpleButton Tehlikeli(string metin, string simge, EventHandler tiklaninca) => Olustur(metin, simge, tiklaninca, _ => { }, () => Tema.Renkler.Hata);

    private static SimpleButton Olustur(string metin, string simge, EventHandler tiklaninca, Action<SimpleButton> bicim, Func<Color> renk)
    {
        var dugme = new SimpleButton { Text = metin, Height = 36, AutoWidthInLayoutControl = true, Margin = new Padding(0, 0, 8, 0), AccessibleName = metin };
        dugme.ImageOptions.SvgImageSize = new Size(18, 18);
        dugme.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
        dugme.Width = TextRenderer.MeasureText(metin, new Font("Segoe UI", 9.75f)).Width + 54;
        bicim(dugme);
        dugme.Click += tiklaninca;
        Boya(null, EventArgs.Empty);
        Tema.Degisti += Boya;
        dugme.Disposed += (_, _) => Tema.Degisti -= Boya;
        return dugme;

        void Boya(object? gonderen, EventArgs e) => dugme.ImageOptions.SvgImage = SimgeDeposu.Al(simge, renk());
    }
}
