using System.Runtime.InteropServices;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Pencerenin içinde, her şeyin üstünde açılan yüzey: menü, tarih ve renk seçici. Ayrı bir işletim sistemi penceresi
/// değildir; bu yüzden beklemeden açılır ve Windows'ta da Mac'te de aynı görünür. Dışına tıklanınca ya da Esc'e basılınca kapanır.
/// </summary>
public abstract class Katman : CizimKontrolu, IMessageFilter
{
    private const int GolgeEni = 18;
    private const int SolTus = 0x0201, SagTus = 0x0204, OrtaTus = 0x0207, SolCiftTus = 0x0203, CerceveSol = 0x00A1, CerceveSag = 0x00A4;
    private const int Teker = 0x020A, TusBasildi = 0x0100, SistemTusu = 0x0104, Harf = 0x0102;

    private static Katman? _acik;

    private readonly Control _capa;
    private readonly Form _form;
    private PencereGoruntusu? _arka;
    private Size _formBoyu;

    protected Katman(Control capa)
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.Opaque, true);
        _capa = capa;
        _form = capa.FindForm() ?? throw new InvalidOperationException("Menü yalnızca bir pencerenin içinde açılır.");
        Name = "katman";
    }

    /// <summary>Gölge payı çıkınca kalan, içeriğin durduğu yüzey.</summary>
    protected RectangleF Yuz
    {
        get
        {
            var pay = (int)(GolgeEni * Olcek);
            return new RectangleF(pay, pay, Width - 2 * pay, Height - 2 * pay);
        }
    }

    /// <summary>Şu an açık olanı kapatır.</summary>
    public static void AcigiKapat() => _acik?.Kapat();

    /// <summary>İçeriği çapanın altına, sığmazsa üstüne yerleştirip açar.</summary>
    /// <param name="capaAlani">Çapanın kendi koordinatlarında, menünün yaslanacağı yer.</param>
    protected void Ac(SizeF icerik, RectangleF capaAlani, bool sagaYasla)
    {
        AcigiKapat();
        var k = _capa.DeviceDpi / 96f;
        var (pay, ara, kenar) = ((int)(GolgeEni * k), (int)(6 * k), (int)(8 * k));
        var capa = _form.RectangleToClient(_capa.RectangleToScreen(Rectangle.Round(capaAlani)));
        var (en, boy) = ((int)Math.Ceiling(icerik.Width), (int)Math.Ceiling(icerik.Height));
        var alan = _form.ClientSize;
        var x = Math.Clamp(sagaYasla ? capa.Right - en : capa.X, kenar, Math.Max(kenar, alan.Width - en - kenar));
        var y = capa.Bottom + ara;
        if (y + boy > alan.Height - kenar) y = Math.Max(kenar, capa.Top - ara - boy >= kenar ? capa.Top - ara - boy : alan.Height - kenar - boy);
        Bounds = Rectangle.Inflate(new Rectangle(x, y, en, boy), pay, pay);

        _form.Update();
        (_arka, _formBoyu) = (new PencereGoruntusu(_form, Bounds), _form.ClientSize);
        _acik = this;
        _form.Controls.Add(this);
        BringToFront();
        Update();
        Application.AddMessageFilter(this);
        _form.Deactivate += FormDegisti;
        _form.SizeChanged += FormDegisti;
        _capa.VisibleChanged += FormDegisti;
    }

    protected abstract void IcerigiCiz(Graphics g, RectangleF yuz);

    /// <summary>Açıkken basılan tuş; odak çapada kaldığı için tuşlar buradan gelir. İşlendiyse true döner.</summary>
    protected abstract bool Tus(Keys tus);

    /// <summary>Açıkken yazılan harf.</summary>
    protected virtual void Yazildi(char harf) { }

    public void Kapat()
    {
        if (IsDisposed) return;
        if (_acik == this) _acik = null;
        var (arka, yer, ayniBoy) = (_arka, Location, _form.ClientSize == _formBoyu);
        _arka = null;
        Dispose();
        // Seçilen iş uzun sürse bile menünün izi ekranda kalmasın.
        if (ayniBoy && _form is { IsHandleCreated: true, Visible: true, IsDisposed: false, Disposing: false })
        {
            arka?.GeriBas(_form, yer);
            Gdi.BekleyeniCiz(_form);
        }
        arka?.Dispose();
    }

    public bool PreFilterMessage(ref Message m)
    {
        switch (m.Msg)
        {
            case SolTus or SagTus or OrtaTus or SolCiftTus or CerceveSol or CerceveSag:
                if (m.HWnd == Handle) return false;
                // Menüyü açan düğmeye yeniden basmak onu yalnızca kapatır.
                var capada = FromChildHandle(m.HWnd) is { } c && (c == _capa || _capa.Contains(c));
                Kapat();
                return capada;
            case Teker:
                if (m.HWnd == Handle) return false;
                Kapat();
                return false;
            case TusBasildi or SistemTusu:
                var tus = (Keys)(int)m.WParam | ModifierKeys;
                if (tus == Keys.Escape) Kapat();
                else if (tus == Keys.Tab)
                {
                    Kapat();
                    return false;
                }
                else if (!Tus(tus))
                {
                    // Harf tuşları çapadaki kutuya değil, buraya yazılır.
                    var ileti = new Ileti { Pencere = m.HWnd, No = (uint)m.Msg, W = m.WParam, L = m.LParam };
                    TranslateMessage(ref ileti);
                }
                return true;
            case Harf:
                Yazildi((char)m.WParam);
                return true;
            default:
                return false;
        }
    }

    protected sealed override void Ciz(Graphics g)
    {
        var (k, p, yuz) = (Olcek, Tema.Renkler, Yuz);
        _arka?.Bas(g, Rectangle.Inflate(Rectangle.Ceiling(g.VisibleClipBounds), 2, 2));
        Yuzey(g, yuz, k, p);
        IcerigiCiz(g, yuz);
    }

    /// <summary>Bütün açılır yüzeylerin ortak görünümü: yumuşak gölge, hafif geçiş, belirgin kenar.</summary>
    internal static void Yuzey(Graphics g, RectangleF yuz, float k, Palet p, float yaricap = 14)
    {
        YuzeyOnbellegi.Golge(g, Rectangle.Round(yuz), yaricap * k, (int)(GolgeEni * k), Color.FromArgb(Tema.Aktif == TemaTuru.Koyu ? 150 : 46, Color.Black));
        Cizim.Yuzey(g, new RectangleF(yuz.X + 0.5f, yuz.Y + 0.5f, yuz.Width - 1, yuz.Height - 1), yaricap * k, p.KartUst, p.KartAlt, p.GucluKenar, p.KenarIsigi);
    }

    private void FormDegisti(object? gonderen, EventArgs e) => Kapat();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.RemoveMessageFilter(this);
            _form.Deactivate -= FormDegisti;
            _form.SizeChanged -= FormDegisti;
            _capa.VisibleChanged -= FormDegisti;
            _arka?.Dispose();
            _arka = null;
        }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Ileti
    {
        public IntPtr Pencere;
        public uint No;
        public IntPtr W, L;
        public uint Zaman;
        public Point Nokta;
        public uint Ozel;
    }

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Ileti ileti);
}
