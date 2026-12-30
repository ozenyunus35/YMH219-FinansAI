using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>İş bitince pencerenin altında kısa süre görünen onay yazısı. Kullanıcının bir şeye basması gerekmez.</summary>
public sealed class Bildirim : CizimKontrolu
{
    private readonly System.Windows.Forms.Timer _sure = new() { Interval = 2600 };

    private Bildirim(string metin)
    {
        SetStyle(ControlStyles.Selectable, false);
        Text = AccessibleName = metin;
        AccessibleRole = AccessibleRole.Alert;
        _sure.Tick += (_, _) => Dispose();
    }

    public static void Goster(Control sahip, string metin)
    {
        if (sahip.IsDisposed || sahip.FindForm() is not { IsDisposed: false } form) return;
        foreach (var eski in form.Controls.OfType<Bildirim>().ToList()) eski.Dispose();
        var b = new Bildirim(metin);
        form.Controls.Add(b);
        var k = b.Olcek;
        b.Size = new Size((int)(Cizim.Genislik(metin, YaziTipi.Orta(14 * k)) + 62 * k), (int)(42 * k));
        b.Location = new Point((form.ClientSize.Width - b.Width) / 2, form.ClientSize.Height - b.Height - (int)(26 * k));
        // Köşeleri yuvarlatmak için bölge kullanılır; altındaki sayfa saydam çizilemez.
        using (var yol = Cizim.YuvarlakKose(new RectangleF(0, 0, b.Width, b.Height), b.Height / 2f)) b.Region = new Region(yol);
        b.BringToFront();
        // Uzun yazı okunabilsin diye daha geç kapanır.
        b._sure.Interval = Math.Max(2600, 1400 + 55 * metin.Length);
        b._sure.Start();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        g.Clear(p.AnaUst);
        Cizim.Simge(g, "check", p.AnaMetin, 18 * k, Height / 2f - 8 * k, 16 * k);
        Cizim.Metin(g, Text, YaziTipi.Orta(14 * k), p.AnaMetin, new RectangleF(42 * k, 0, Width - 46 * k, Height));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _sure.Dispose();
        base.Dispose(disposing);
    }
}
