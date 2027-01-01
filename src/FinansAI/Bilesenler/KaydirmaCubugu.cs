using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Sayfanın sağ kenarındaki ince kaydırma çubuğu. Tutup sürüklenir; boşluğuna tıklanınca bir ekran kayar.</summary>
internal sealed class KaydirmaCubugu : CizimKontrolu
{
    private int _konum;
    private int _toplam;
    private int? _tutulan;

    public KaydirmaCubugu()
    {
        SetStyle(ControlStyles.Selectable, false);
        AccessibleRole = AccessibleRole.ScrollBar;
        AccessibleName = "Sayfayı kaydır";
    }

    /// <summary>Kullanıcı çubukla başka bir yere gidince; değer yeni konumdur.</summary>
    public event EventHandler<int>? Kaydirildi;

    public void Goster(int konum, int toplam)
    {
        if (konum == _konum && toplam == _toplam) return;
        (_konum, _toplam) = (konum, toplam);
        Invalidate();
    }

    /// <summary>Çubuğun tutulan bölümü.</summary>
    private RectangleF Tutamak
    {
        get
        {
            var k = Olcek;
            var yol = Height - 4 * k;
            var boy = Math.Max(36 * k, yol * Height / Math.Max(1, _toplam));
            var en = (Uzerinde || _tutulan is not null ? 7 : 5) * k;
            return new RectangleF(Width - en - 3 * k, 2 * k + (yol - boy) * _konum / Math.Max(1, _toplam - Height), en, boy);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var t = Tutamak;
        if (e.Y < t.Top) Kaydirildi?.Invoke(this, _konum - Height * 9 / 10);
        else if (e.Y > t.Bottom) Kaydirildi?.Invoke(this, _konum + Height * 9 / 10);
        else _tutulan = e.Y - (int)t.Top;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        // Sürüklerken pencere değişirse bırakma iletisi gelmeyebilir; düğme basılı değilse çubuk bırakılmış sayılır.
        if (e.Button != MouseButtons.Left) _tutulan = null;
        if (_tutulan is not { } tutulan) return;
        var (k, boy) = (Olcek, Tutamak.Height);
        Kaydirildi?.Invoke(this, (int)((e.Y - tutulan - 2 * k) * (_toplam - Height) / Math.Max(1, Height - 4 * k - boy)));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _tutulan = null;
        Invalidate();
    }

    protected override void Ciz(Graphics g)
    {
        var (t, p) = (Tutamak, Tema.Renkler);
        var renk = Uzerinde || _tutulan is not null ? p.SilikMetin : p.GucluKenar;
        Cizim.Yuzey(g, t, t.Width / 2, renk, renk);
    }
}
