using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// İş bitince pencerenin altında kısa süre görünen onay yazısı. İstenirse sağında "Geri al" gibi bir düğme taşır;
/// o zaman daha uzun kalır ve fare üzerindeyken kapanmaz.
/// </summary>
public sealed class Bildirim : CizimKontrolu
{
    private const int DugmeliSure = 9000;

    private readonly System.Windows.Forms.Timer _sure = new() { Interval = 2600 };
    private readonly string _dugme;
    private readonly Action? _eylem;
    private RectangleF _dugmeAlani;

    private Bildirim(string metin, string dugme, Action? eylem)
    {
        SetStyle(ControlStyles.Selectable, false);
        (_dugme, _eylem) = (dugme, eylem);
        Text = AccessibleName = metin;
        AccessibleRole = AccessibleRole.Alert;
        AccessibleDefaultActionDescription = dugme;
        _sure.Tick += (_, _) =>
        {
            if (_eylem is null || !Uzerinde) Dispose();
        };
    }

    public static void Goster(Control sahip, string metin, string dugme = "", Action? eylem = null)
    {
        if (sahip.IsDisposed || sahip.FindForm() is not { IsDisposed: false } form) return;
        foreach (var eski in form.Controls.OfType<Bildirim>().ToList()) eski.Dispose();
        var b = new Bildirim(metin, dugme, eylem) { Name = "bildirim" };
        form.Controls.Add(b);
        var k = b.Olcek;
        var dugmeEni = eylem is null ? 0 : Cizim.Genislik(dugme, YaziTipi.Orta(13 * k)) + 28 * k;
        b.Size = new Size((int)(Cizim.Genislik(metin, YaziTipi.Orta(14 * k)) + 62 * k + (dugmeEni > 0 ? dugmeEni + 2 * k : 0)), (int)(42 * k));
        b._dugmeAlani = new RectangleF(b.Width - dugmeEni - 6 * k, 6 * k, dugmeEni, b.Height - 12 * k);
        b.Location = new Point((form.ClientSize.Width - b.Width) / 2, form.ClientSize.Height - b.Height - (int)(26 * k));
        // Köşeleri yuvarlatmak için bölge kullanılır; altındaki sayfa saydam çizilemez.
        using (var yol = Cizim.YuvarlakKose(new RectangleF(0, 0, b.Width, b.Height), b.Height / 2f)) b.Region = new Region(yol);
        b.BringToFront();
        // Uzun yazı okunabilsin diye daha geç kapanır.
        b._sure.Interval = Math.Max(eylem is null ? 2600 : DugmeliSure, 1400 + 55 * metin.Length);
        b._sure.Start();
    }

    /// <summary>Penceredeki bildirimin düğmesine klavyeyle basar (Ctrl+Z). Basılacak düğme yoksa false döner.</summary>
    public static bool EylemiCalistir(Form form)
    {
        if (form.Controls.OfType<Bildirim>().FirstOrDefault(b => b._eylem is not null) is not { } b) return false;
        b.Calistir();
        return true;
    }

    private void Calistir()
    {
        var eylem = _eylem;
        Dispose();
        eylem?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _eylem is not null && _dugmeAlani.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_eylem is not null && e.Button == MouseButtons.Left && _dugmeAlani.Contains(e.Location)) Calistir();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        g.Clear(p.AnaUst);
        Cizim.Simge(g, "check", p.AnaMetin, 18 * k, Height / 2f - 8 * k, 16 * k);
        Cizim.Metin(g, Text, YaziTipi.Orta(14 * k), p.AnaMetin, new RectangleF(42 * k, 0, Width - 46 * k - _dugmeAlani.Width, Height));
        if (_eylem is null) return;
        Cizim.Yuzey(g, _dugmeAlani, _dugmeAlani.Height / 2, p.AnaMetin, p.AnaMetin);
        Cizim.Metin(g, _dugme, YaziTipi.Orta(13 * k), p.AnaUst, _dugmeAlani, StringAlignment.Center);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _sure.Dispose();
        base.Dispose(disposing);
    }
}
