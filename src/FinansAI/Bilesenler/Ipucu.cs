using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Fare bir simgenin üstünde durunca çıkan kısa açıklama. İstenirse altında başlıklı satırlar da olur.</summary>
internal sealed class Ipucu : CizimKontrolu
{
    private const int GolgeEni = 18, Bekleme = 450, FareGecsin = -1, FareNerede = 0x0084;

    private static readonly System.Windows.Forms.Timer _sayac = new() { Interval = Bekleme };
    private static Ipucu? _acik;
    private static Action? _bekleyen;

    private readonly string _metin;
    private readonly IReadOnlyList<(string Ad, string Aciklama)> _satirlar;
    private readonly PencereGoruntusu _arka;

    static Ipucu() => _sayac.Tick += (_, _) =>
    {
        _sayac.Stop();
        _bekleyen?.Invoke();
    };

    private Ipucu(Form form, Rectangle yer, string metin, IReadOnlyList<(string, string)> satirlar)
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.Opaque, true);
        (_metin, _satirlar) = (metin, satirlar);
        AccessibleRole = AccessibleRole.ToolTip;
        AccessibleName = metin;
        Bounds = yer;
        _arka = new PencereGoruntusu(form, yer);
    }

    /// <summary>Bileşenin ipucunu bağlar. Metin her gösterimde yeniden sorulur; boşsa ipucu çıkmaz.</summary>
    public static void Bagla(Control sahip, Func<string> metin, Func<IReadOnlyList<(string, string)>>? satirlar = null)
    {
        sahip.MouseEnter += (_, _) => Bekle(() => Goster(sahip, sahip.ClientRectangle, metin(), satirlar?.Invoke() ?? []));
        sahip.MouseLeave += (_, _) => Gizle();
        sahip.MouseDown += (_, _) => Gizle();
        sahip.Disposed += (_, _) => Gizle();
    }

    /// <summary>Bileşenin yalnızca bir bölümü için (listedeki çarpı gibi).</summary>
    public static void Iste(Control sahip, Rectangle bolum, string metin, IReadOnlyList<(string, string)>? satirlar = null) => Bekle(() => Goster(sahip, bolum, metin, satirlar ?? []));

    public static void Gizle()
    {
        _sayac.Stop();
        _bekleyen = null;
        _acik?.Dispose();
        _acik = null;
    }

    private static void Bekle(Action goster)
    {
        Gizle();
        _bekleyen = goster;
        _sayac.Start();
    }

    private static void Goster(Control sahip, Rectangle bolum, string metin, IReadOnlyList<(string Ad, string Aciklama)> satirlar)
    {
        if (metin.Length == 0 || sahip.IsDisposed || !sahip.Visible || sahip.FindForm() is not { } form || Form.ActiveForm != form) return;
        var k = sahip.DeviceDpi / 96f;
        var (pay, en) = ((int)(GolgeEni * k), satirlar.Count > 0 ? 330 * k : Math.Min(300 * k, Cizim.Genislik(metin, YaziTipi.Orta(12.5f * k)) + 24 * k));
        var boy = satirlar.Count == 0 ? 30 * k : 46 * k + satirlar.Sum(s => SatirBoyu(s.Aciklama, k));
        var capa = form.RectangleToClient(sahip.RectangleToScreen(bolum));
        var x = Math.Clamp(capa.X + (capa.Width - en) / 2, 8 * k, Math.Max(8 * k, form.ClientSize.Width - en - 8 * k));
        var y = capa.Bottom + 8 * k + boy < form.ClientSize.Height ? capa.Bottom + 8 * k : capa.Top - 8 * k - boy;
        _acik = new Ipucu(form, Rectangle.Inflate(Rectangle.Round(new RectangleF(x, Math.Max(8 * k, y), en, boy)), pay, pay), metin, satirlar);
        form.Controls.Add(_acik);
        _acik.BringToFront();
    }

    private static float SatirBoyu(string aciklama, float k) => Cizim.Yukseklik(Cizim.Olcu, aciklama, YaziTipi.Metin(12.5f * k), 302 * k) + 30 * k;

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var pay = (int)(GolgeEni * k);
        var yuz = new RectangleF(pay, pay, Width - 2 * pay, Height - 2 * pay);
        _arka.Bas(g, Rectangle.Inflate(Rectangle.Ceiling(g.VisibleClipBounds), 2, 2));
        Katman.Yuzey(g, yuz, k, p, _satirlar.Count == 0 ? 9 : 14);
        if (_satirlar.Count == 0)
        {
            Cizim.Metin(g, _metin, YaziTipi.Orta(12.5f * k), p.Metin, yuz, StringAlignment.Center);
            return;
        }
        Cizim.Metin(g, _metin, YaziTipi.Baslik(14.5f * k), p.Metin, new RectangleF(yuz.X + 14 * k, yuz.Y + 10 * k, yuz.Width - 28 * k, 24 * k));
        var y = yuz.Y + 40 * k;
        foreach (var (ad, aciklama) in _satirlar)
        {
            Cizim.Metin(g, ad, YaziTipi.Orta(13 * k), p.Metin, new RectangleF(yuz.X + 14 * k, y, yuz.Width - 28 * k, 20 * k));
            Cizim.Metin(g, aciklama, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(yuz.X + 14 * k, y + 20 * k, yuz.Width - 28 * k, SatirBoyu(aciklama, k) - 22 * k), dikey: StringAlignment.Near, cokSatir: true);
            y += SatirBoyu(aciklama, k);
        }
    }

    protected override void WndProc(ref Message m)
    {
        // Fare ipucunun üstüne gelirse altındaki bileşene gitsin; yoksa ipucu kendi kendini açıp kapatır.
        if (m.Msg == FareNerede) m.Result = FareGecsin;
        else base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _arka.Dispose();
        base.Dispose(disposing);
    }
}
