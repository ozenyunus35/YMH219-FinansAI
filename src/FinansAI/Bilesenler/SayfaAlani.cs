using DevExpress.XtraEditors;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Bir satırdaki tek bileşen. Genişlik verilmezse satırın kalanı paylara göre bölüşülür.</summary>
public readonly record struct Hucre(Control Kontrol, float Pay = 1, int Genislik = 0)
{
    public static implicit operator Hucre(Control kontrol) => new(kontrol);
    public static implicit operator Hucre((Control Kontrol, float Pay) h) => new(h.Kontrol, h.Pay);
}

/// <summary>Sayfadaki bir satır.</summary>
public sealed class SayfaSatiri(float yukseklik, bool dolgu, Hucre[] hucreler)
{
    /// <summary>96 DPI'daki yükseklik. Dolgu satırında en az yüksekliktir.</summary>
    public float Yukseklik { get; set; } = yukseklik;
    public bool Dolgu { get; } = dolgu;
    public IReadOnlyList<Hucre> Hucreler { get; } = hucreler;
    public bool Gorunur { get; set; } = true;
}

/// <summary>
/// Kartları satır satır dizen, sığmayınca kaydırılan sayfa. Bütün ölçüler 96 DPI'a göre verilir,
/// ekranın ölçeğine göre burada büyütülür.
/// </summary>
public sealed class SayfaAlani : XtraScrollableControl
{
    public const int Kenar = 28;
    public const int Ara = 14;
    private const int EnGenis = 1400;

    private readonly Tuval _ic = new();
    private readonly List<SayfaSatiri> _satirlar = [];
    private bool _diziyor;

    public SayfaAlani()
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        AlwaysScrollActiveControlIntoView = false;
        Controls.Add(_ic);
        Boya();
    }

    public SayfaSatiri Satir(float yukseklik, params Hucre[] hucreler) => Ekle(new SayfaSatiri(yukseklik, false, hucreler));

    /// <summary>Pencerede kalan yüksekliği dolduran satır.</summary>
    public SayfaSatiri DolanSatir(float enAz, params Hucre[] hucreler) => Ekle(new SayfaSatiri(enAz, true, hucreler));

    public void Boya() => BackColor = _ic.BackColor = Tema.Renkler.Zemin;

    /// <summary>Satır yüksekliği ya da görünürlüğü değişince yeniden yerleştirir.</summary>
    public void Diz()
    {
        if (_diziyor || !IsHandleCreated || Width == 0) return;
        _diziyor = true;
        try
        {
            var k = DeviceDpi / 96f;
            var (en, boy) = (ClientSize.Width, ClientSize.Height);
            var kullanilan = Math.Min(en - 2 * Kenar * k, EnGenis * k);
            var sol = (en - kullanilan) / 2;
            var gorunen = _satirlar.Where(s => s.Gorunur).ToList();
            var sabit = gorunen.Sum(s => s.Yukseklik * k) + Math.Max(0, gorunen.Count - 1) * Ara * k + 46 * k;
            var kalan = Math.Max(0, boy - sabit) / Math.Max(1, gorunen.Count(s => s.Dolgu));

            _ic.SuspendLayout();
            var y = 22 * k;
            foreach (var satir in _satirlar)
            {
                foreach (var h in satir.Hucreler) h.Kontrol.Visible = satir.Gorunur;
                if (!satir.Gorunur) continue;
                var yukseklik = satir.Yukseklik * k + (satir.Dolgu ? kalan : 0);
                var sabitEn = satir.Hucreler.Sum(h => h.Genislik * k) + (satir.Hucreler.Count - 1) * Ara * k;
                var pay = Math.Max(0.001f, satir.Hucreler.Where(h => h.Genislik == 0).Sum(h => h.Pay));
                var x = sol;
                foreach (var h in satir.Hucreler)
                {
                    var hucreEni = h.Genislik > 0 ? h.Genislik * k : (kullanilan - sabitEn) * h.Pay / pay;
                    h.Kontrol.Bounds = Rectangle.Round(new RectangleF(x, y, hucreEni, yukseklik));
                    x += hucreEni + Ara * k;
                }
                y += yukseklik + Ara * k;
            }
            _ic.Bounds = new Rectangle(AutoScrollPosition.X, AutoScrollPosition.Y, en, Math.Max(boy, (int)(y - Ara * k + 24 * k)));
            _ic.ResumeLayout(true);
        }
        finally
        {
            _diziyor = false;
        }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Diz(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Diz(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Diz(); }

    private SayfaSatiri Ekle(SayfaSatiri satir)
    {
        _satirlar.Add(satir);
        foreach (var h in satir.Hucreler) _ic.Controls.Add(h.Kontrol);
        Diz();
        return satir;
    }

    private sealed class Tuval : Panel
    {
        public Tuval() => SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }
}

/// <summary>Sayfanın adı, tek cümlelik özeti ve sağdaki düğmeleri.</summary>
public sealed class SayfaBasligi : CizimKontrolu
{
    private string _aciklama = "";

    public SayfaBasligi() => SetStyle(ControlStyles.Selectable, false);

    public void Goster(string baslik, string aciklama = "")
    {
        _aciklama = aciklama;
        Text = AccessibleName = baslik;
        AccessibleDescription = aciklama;
        Invalidate();
    }

    public void Ekle(params Control[] kontroller)
    {
        Controls.AddRange(kontroller);
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var x = Width;
        for (var i = Controls.Count - 1; i >= 0; i--)
        {
            var c = Controls[i];
            if (!c.Visible && IsHandleCreated && Visible) continue;
            var boyut = c.GetPreferredSize(Size.Empty);
            x -= boyut.Width;
            c.Bounds = new Rectangle(x, Height - boyut.Height - (int)(6 * Olcek), boyut.Width, boyut.Height);
            x -= (int)(10 * Olcek);
        }
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var sag = Controls.Count == 0 ? Width : Controls.Cast<Control>().Where(c => c.Visible).Select(c => c.Left).DefaultIfEmpty(Width).Min() - 16 * k;
        Cizim.Metin(g, Text, YaziTipi.Baslik(29 * k), p.Metin, new RectangleF(-1 * k, 0, sag, 36 * k));
        Cizim.Metin(g, _aciklama, YaziTipi.Metin(14 * k), p.SolukMetin, new RectangleF(0, 38 * k, sag, 22 * k));
    }
}

/// <summary>Süzgeç satırı: soldakiler yan yana, ayraçtan sonrakiler sağa yaslı durur.</summary>
public sealed class AracSatiri : Panel
{
    private readonly List<Control> _sol = [];
    private readonly List<Control> _sag = [];

    public AracSatiri(IEnumerable<Control> sol, IEnumerable<Control>? sag = null)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.Transparent;
        _sol.AddRange(sol);
        _sag.AddRange(sag ?? []);
        Controls.AddRange([.. _sol, .. _sag]);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var k = DeviceDpi / 96f;
        var x = 0;
        foreach (var c in _sol)
        {
            Yerlestir(c, x);
            x = c.Right + (int)(10 * k);
        }
        x = Width;
        foreach (var c in Enumerable.Reverse(_sag))
        {
            Yerlestir(c, 0);
            c.Left = x - c.Width;
            x = c.Left - (int)(10 * k);
        }

        void Yerlestir(Control c, int sol)
        {
            // DevExpress kutularının genişliği Tag ile verilir; diğerleri kendi genişliğini bilir.
            var boyut = c.Tag is int en ? new Size((int)(en * k), (int)(36 * k)) : c.GetPreferredSize(Size.Empty);
            c.Bounds = new Rectangle(sol, (Height - boyut.Height) / 2, boyut.Width, boyut.Height);
        }
    }
}
