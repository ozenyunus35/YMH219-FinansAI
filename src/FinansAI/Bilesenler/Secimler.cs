using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Yan yana seçeneklerden birinin seçildiği bileşenlerin ortak davranışı (fare, ok tuşları, erişilebilirlik).</summary>
public abstract class SecimSeridi : CizimKontrolu
{
    private string[] _secenekler = [];
    private int _secili;
    private int _uzerindeki = -1;
    private RectangleF[]? _alanlar;

    protected SecimSeridi(params string[] secenekler)
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
        _secenekler = secenekler;
    }

    /// <summary>Kullanıcı başka bir seçeneğe geçince. Koddan değiştirmek olayı başlatmaz.</summary>
    public event EventHandler? SecimDegisti;

    public IReadOnlyList<string> Secenekler => _secenekler;

    public int SeciliIndeks
    {
        get => _secili;
        set
        {
            _secili = value;
            AccessibleDescription = value >= 0 && value < _secenekler.Length ? _secenekler[value] : "";
            Invalidate();
        }
    }

    protected int UzerindekiIndeks => _uzerindeki;

    public void SecenekleriDegistir(string[] secenekler, int secili)
    {
        _secenekler = secenekler;
        _alanlar = null;
        SeciliIndeks = secili;
    }

    /// <summary>Her seçeneğin kapladığı alan.</summary>
    protected abstract RectangleF[] Alanlar(Graphics g);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var yeni = Bul(e.Location);
        if (yeni == _uzerindeki) return;
        _uzerindeki = yeni;
        Cursor = yeni >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _uzerindeki = -1; base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (Bul(e.Location) is var i and >= 0) Sec(i);
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Left or Keys.Right || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var yon = e.KeyCode switch { Keys.Left => -1, Keys.Right => 1, _ => 0 };
        if (yon != 0 && _secenekler.Length > 0) Sec(Math.Clamp(_secili + yon, 0, _secenekler.Length - 1));
    }

    public void Sec(int indeks)
    {
        if (indeks == _secili) return;
        SeciliIndeks = indeks;
        SecimDegisti?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); _alanlar = null; }

    private int Bul(Point nokta)
    {
        // Fare her kımıldadığında yazıları yeniden ölçmemek için alanlar saklanır.
        if (_alanlar is null)
        {
            using var g = CreateGraphics();
            Cizim.Hazirla(g);
            _alanlar = Alanlar(g);
        }
        return Array.FindIndex(_alanlar, a => a.Contains(nokta));
    }
}

/// <summary>Hap biçimli seçim çubuğu: üst menü, tür ve dönem seçimleri.</summary>
public sealed class Segment(params string[] secenekler) : SecimSeridi(secenekler)
{
    /// <summary>96 DPI'daki yükseklik.</summary>
    public int Yukseklik { get; init; } = 36;
    public float YanBosluk { get; init; } = 14;
    public float YaziBoyu { get; init; } = 13;

    /// <summary>Seçenekler verilen genişliği eşit paylaşır.</summary>
    public bool Yayilsin { get; init; }

    public override Size GetPreferredSize(Size onerilen)
    {
        var k = Olcek;
        var font = YaziTipi.Orta(YaziBoyu * k);
        var en = Secenekler.Sum(s => Cizim.Genislik(s, font) + 2 * YanBosluk * k) + 8 * k + Math.Max(0, Secenekler.Count - 1) * 2 * k;
        return new Size((int)Math.Ceiling(en), (int)(Yukseklik * k));
    }

    protected override RectangleF[] Alanlar(Graphics g)
    {
        var k = Olcek;
        var font = YaziTipi.Orta(YaziBoyu * k);
        var ic = 4 * k;
        var sonuc = new RectangleF[Secenekler.Count];
        var esit = (Width - 2 * ic - (Secenekler.Count - 1) * 2 * k) / Math.Max(1, Secenekler.Count);
        var x = ic;
        for (var i = 0; i < sonuc.Length; i++)
        {
            var en = Yayilsin ? esit : Cizim.Genislik(g, Secenekler[i], font) + 2 * YanBosluk * k;
            sonuc[i] = new RectangleF(x, ic, en, Height - 2 * ic);
            x += en + 2 * k;
        }
        return sonuc;
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Cizim.Yuzey(g, r, r.Height / 2, p.Girdi, p.Girdi, Focused && ShowFocusCues ? p.SilikMetin : p.Kenar, p.KenarIsigi);
        var alanlar = Alanlar(g);
        for (var i = 0; i < alanlar.Length; i++)
        {
            var secili = i == SeciliIndeks;
            if (secili) Cizim.Yuzey(g, alanlar[i], alanlar[i].Height / 2, p.SeciliUst, p.SeciliAlt, null, Cizim.Seffaf(Color.White, 38));
            Cizim.Metin(g, Secenekler[i], YaziTipi.Orta(YaziBoyu * k), secili ? p.SeciliMetin : i == UzerindekiIndeks ? p.Metin : p.SolukMetin, alanlar[i], StringAlignment.Center);
        }
    }
}

/// <summary>Bir bölümün alt sayfaları arasında geçiş: altı çizili sekmeler.</summary>
public sealed class AltSekmeler(params string[] secenekler) : SecimSeridi(secenekler)
{
    public override Size GetPreferredSize(Size onerilen) => new(onerilen.Width, (int)(46 * Olcek));

    protected override RectangleF[] Alanlar(Graphics g)
    {
        var k = Olcek;
        var font = YaziTipi.Orta(14 * k);
        var sonuc = new RectangleF[Secenekler.Count];
        var x = 0f;
        for (var i = 0; i < sonuc.Length; i++)
        {
            var en = Cizim.Genislik(g, Secenekler[i], font);
            sonuc[i] = new RectangleF(x, 0, en, Height);
            x += en + 26 * k;
        }
        return sonuc;
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        Cizim.Cizgi(g, p.Kenar, 0, Height - 1, Width, Height - 1);
        var alanlar = Alanlar(g);
        for (var i = 0; i < alanlar.Length; i++)
        {
            var secili = i == SeciliIndeks;
            Cizim.Metin(g, Secenekler[i], YaziTipi.Orta(14 * k), secili || i == UzerindekiIndeks ? p.Metin : p.SolukMetin, alanlar[i] with { Width = alanlar[i].Width + 4 * k });
            if (secili) Cizim.Dolgu(g, new RectangleF(alanlar[i].X, Height - 2 * k, alanlar[i].Width, 2 * k), k, p.Metin);
        }
    }
}

/// <summary>Açık/kapalı anahtarı.</summary>
public sealed class Anahtar : CizimKontrolu
{
    private bool _acik;

    public Anahtar(string ad)
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.CheckButton;
        AccessibleName = ad;
    }

    /// <summary>Kullanıcı anahtara basınca. Yeni durumu dinleyen belirler; işlem başarısızsa anahtar eski yerinde kalır.</summary>
    public event EventHandler? Basildi;

    public bool Acik
    {
        get => _acik;
        set
        {
            _acik = value;
            AccessibleDescription = value ? "Açık" : "Kapalı";
            Invalidate();
        }
    }

    public override Size GetPreferredSize(Size onerilen) => new((int)(46 * Olcek), (int)(28 * Olcek));

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        Basildi?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) Basildi?.Invoke(this, EventArgs.Empty);
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var r = new RectangleF(0.5f, (Height - 26 * k) / 2, 44 * k, 26 * k);
        if (_acik) Cizim.Yuzey(g, r, r.Height / 2, p.AnaUst, p.AnaAlt);
        else Cizim.Yuzey(g, r, r.Height / 2, p.Iz, p.Iz, Uzerinde || Focused ? p.SilikMetin : p.GucluKenar);
        var cap = 19 * k;
        Cizim.Nokta(g, _acik ? p.AnaMetin : p.SilikMetin, _acik ? r.Right - cap - 3.5f * k : r.X + 3.5f * k, r.Y + (r.Height - cap) / 2, cap);
    }
}
