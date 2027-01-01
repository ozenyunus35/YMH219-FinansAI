using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Aynı boydaki kartları sütunlara dizer. Sütun sayısı genişliğe göre değişir.</summary>
public sealed class KartIzgarasi : Panel
{
    private readonly float _kartBoyu;
    private readonly int _enCokSutun;
    private readonly int _enAzEn;

    public KartIzgarasi(float kartBoyu, int enCokSutun = 3, int enAzEn = 300)
    {
        (_kartBoyu, _enCokSutun, _enAzEn) = (kartBoyu, enCokSutun, enAzEn);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    /// <summary>Bütün kartların sığması için gereken yükseklik (96 DPI).</summary>
    public float GerekenYukseklik
    {
        get
        {
            var satir = (int)Math.Ceiling(Controls.Count / (double)Sutun);
            return Math.Max(1, satir) * _kartBoyu + Math.Max(0, satir - 1) * SayfaAlani.Ara;
        }
    }

    private float Olcek => DeviceDpi / 96f;
    private int Sutun => Math.Clamp((int)((Width / Olcek + SayfaAlani.Ara) / (_enAzEn + SayfaAlani.Ara)), 1, _enCokSutun);

    public void Doldur(IEnumerable<Control> kartlar)
    {
        SuspendLayout();
        var eskiler = Controls.Cast<Control>().ToList();
        Controls.Clear();
        eskiler.ForEach(e => e.Dispose());
        Controls.AddRange([.. kartlar]);
        ResumeLayout(true);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var (k, sutun) = (Olcek, Sutun);
        var ara = SayfaAlani.Ara * k;
        var en = (Width - (sutun - 1) * ara) / sutun;
        for (var i = 0; i < Controls.Count; i++)
            Controls[i].Bounds = Rectangle.Round(new RectangleF(i % sutun * (en + ara), i / sutun * (_kartBoyu * k + ara), en, _kartBoyu * k));
    }
}

/// <summary>Üzerine gelinince kenarı parlayan, tıklanan kart.</summary>
public abstract class SecilenKart : Kart
{
    private bool _uzerinde;
    private bool _secili;

    protected SecilenKart()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    public event EventHandler? Secildi;

    public bool Secili
    {
        get => _secili;
        set { _secili = value; Invalidate(); }
    }

    protected override void Yuzey(Graphics g, RectangleF r, float k, Palet p) =>
        Cizim.Yuzey(g, r, 18 * k, p.KartUst, p.KartAlt, _secili ? p.SolukMetin : _uzerinde || (Focused && KlavyeGezinmesi.Acik) ? p.SilikMetin : p.Kenar, p.KenarIsigi, p.Zemin);

    protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); Secildi?.Invoke(this, EventArgs.Empty); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _uzerinde = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _uzerinde = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) Secildi?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Kesik kenarlı "ekle" kartı.</summary>
public sealed class EkleKarti : SecilenKart
{
    private readonly string _aciklama;

    public EkleKarti(string metin, string aciklama, Action tiklaninca)
    {
        _aciklama = aciklama;
        Text = AccessibleName = metin;
        Secildi += (_, _) => tiklaninca();
    }

    protected override void Yuzey(Graphics g, RectangleF r, float k, Palet p)
    {
        g.Clear(p.Zemin);
        using var yol = Cizim.YuvarlakKose(r, 18 * k);
        using var kalem = new Pen(p.GucluKenar) { DashPattern = [4, 4] };
        g.DrawPath(kalem, yol);
    }

    protected override void IcerigiCiz(Graphics g, RectangleF alan)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var orta = Height / 2f;
        Cizim.Simge(g, "plus", p.SolukMetin, Width / 2f - 10 * k, orta - 36 * k, 20 * k);
        Cizim.Metin(g, Text, YaziTipi.Orta(14 * k), p.Metin, new RectangleF(0, orta - 8 * k, Width, 22 * k), StringAlignment.Center);
        Cizim.Metin(g, _aciklama, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(0, orta + 14 * k, Width, 20 * k), StringAlignment.Center);
    }
}
