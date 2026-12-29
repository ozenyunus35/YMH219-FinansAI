using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Solda dikey sayfa menüsü (Ayarlar).</summary>
public sealed class YanMenu : CizimKontrolu
{
    private const float SatirBoyu = 42;

    private readonly (string Ad, string Simge)[] _ogeler;
    private int _uzerindeki = -1;
    private int _secili;

    public YanMenu(params (string Ad, string Simge)[] ogeler)
    {
        _ogeler = ogeler;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.MenuBar;
    }

    public event EventHandler? SecimDegisti;

    public int SeciliIndeks
    {
        get => _secili;
        set
        {
            if (_secili == value) return;
            _secili = value;
            AccessibleDescription = _ogeler[value].Ad;
            Invalidate();
            SecimDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = Bul(e.Y);
        if (i == _uzerindeki) return;
        _uzerindeki = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _uzerindeki = -1; base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (Bul(e.Y) is var i and >= 0) SeciliIndeks = i;
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Up or Keys.Down) SeciliIndeks = Math.Clamp(_secili + (e.KeyCode == Keys.Up ? -1 : 1), 0, _ogeler.Length - 1);
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        for (var i = 0; i < _ogeler.Length; i++)
        {
            var r = new RectangleF(0, i * SatirBoyu * k, Width, (SatirBoyu - 3) * k);
            var acik = i == _secili;
            if (acik || i == _uzerindeki) Cizim.Dolgu(g, r, 11 * k, acik ? p.SatirSecili : Cizim.Seffaf(p.SatirSecili, p.SatirSecili.A / 2));
            var renk = acik ? p.Metin : p.SolukMetin;
            Cizim.Simge(g, _ogeler[i].Simge, renk, 13 * k, r.Y + r.Height / 2 - 8.5f * k, 17 * k);
            Cizim.Metin(g, _ogeler[i].Ad, YaziTipi.Orta(13.5f * k), renk, new RectangleF(41 * k, r.Y, r.Width - 46 * k, r.Height));
        }
    }

    private int Bul(int y) => (int)(y / (SatirBoyu * Olcek)) is var i && i < _ogeler.Length ? i : -1;
}

/// <summary>Bir ayarın adı, ne işe yaradığı ve sağındaki denetimi.</summary>
public sealed record AyarSatiri(string Ad, string Aciklama, Control? Denetim = null);

/// <summary>Ayar satırlarını alt alta gösteren kart.</summary>
public sealed class AyarKarti : Kart
{
    private const float SatirBoyu = 68;

    private AyarSatiri[] _satirlar = [];

    public AyarKarti(string baslik, params AyarSatiri[] satirlar) : base(baslik) => Goster(satirlar);

    /// <summary>Kartın bütün satırlarıyla gereken yüksekliği (96 DPI).</summary>
    public float GerekenYukseklik => _satirlar.Length * SatirBoyu + 74;

    public void Goster(params AyarSatiri[] satirlar)
    {
        SuspendLayout();
        foreach (var eski in _satirlar.Select(s => s.Denetim).OfType<Control>().Except(satirlar.Select(s => s.Denetim).OfType<Control>()))
        {
            Controls.Remove(eski);
            // Bu düğmenin kendi olayı sürüyor olabilir; silinmesi sıradaki tura bırakılır.
            if (IsHandleCreated) BeginInvoke(eski.Dispose);
        }
        _satirlar = satirlar;
        foreach (var d in satirlar.Select(s => s.Denetim).OfType<Control>())
            if (d.Parent != this) Controls.Add(d);
        ResumeLayout(true);
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_satirlar is null) return;
        var (k, a) = (Olcek, IcAlan);
        for (var i = 0; i < _satirlar.Length; i++)
        {
            if (_satirlar[i].Denetim is not { } d) continue;
            var b = d.GetPreferredSize(Size.Empty);
            d.Bounds = new Rectangle(a.Right - b.Width, (int)(a.Y + (i + 0.5f) * SatirBoyu * k - b.Height / 2f), b.Width, b.Height);
        }
    }

    protected override void IcerigiCiz(Graphics g, RectangleF a)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        for (var i = 0; i < _satirlar.Length; i++)
        {
            var s = _satirlar[i];
            var y = a.Y + i * SatirBoyu * k;
            if (i > 0) Cizim.Cizgi(g, p.Kenar, a.X, y, a.Right, y);
            var en = (s.Denetim?.Left ?? a.Right) - a.X - 16 * k;
            Cizim.Metin(g, s.Ad, YaziTipi.Orta(14 * k), p.Metin, new RectangleF(a.X, y + 13 * k, en, 22 * k));
            Cizim.Metin(g, s.Aciklama, YaziTipi.Metin(13 * k), p.SolukMetin, new RectangleF(a.X, y + 35 * k, en, 20 * k));
        }
    }
}
