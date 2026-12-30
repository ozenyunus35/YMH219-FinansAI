using DevExpress.LookAndFeel;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Tıklanınca seçenekleri açılan hap düğme. Üstünde seçili olan yazar.</summary>
public sealed class SecimDugmesi<T> : HapDugme
{
    private IReadOnlyList<(string Metin, T Deger)> _secenekler = [];

    public SecimDugmesi(string ad, string simge) : base("", simge, DugmeTuru.Soluk)
    {
        AccessibleName = ad;
        OkGoster = true;
        Click += (_, _) => MenuyuAc();
    }

    public T Secili { get; private set; } = default!;

    /// <summary>Uzun hesap adı yanındaki kutuları ezmesin diye genişlik sınırlıdır; sığmayan ad üç noktayla kısalır.</summary>
    public override Size GetPreferredSize(Size onerilen)
    {
        var boyut = base.GetPreferredSize(onerilen);
        return boyut with { Width = Math.Min(boyut.Width, (int)(250 * Olcek)) };
    }

    /// <summary>Kullanıcı başka bir seçeneğe geçince.</summary>
    public event EventHandler? Degisti;

    public void Doldur(IReadOnlyList<(string Metin, T Deger)> secenekler, T secili)
    {
        _secenekler = secenekler;
        Ayarla(secili);
    }

    /// <summary>Koddan seçer; olay başlatmaz.</summary>
    public void Ayarla(T deger)
    {
        var bulunan = _secenekler.FirstOrDefault(s => EqualityComparer<T>.Default.Equals(s.Deger, deger), _secenekler[0]);
        (Text, Secili) = (bulunan.Metin, bulunan.Deger);
        AccessibleDescription = Text;
        Parent?.PerformLayout();
    }

    private void MenuyuAc()
    {
        var menu = new DXPopupMenu();
        foreach (var (metin, deger) in _secenekler)
            menu.Items.Add(new DXMenuCheckItem(metin, EqualityComparer<T>.Default.Equals(deger, Secili), null, (_, _) =>
            {
                if (EqualityComparer<T>.Default.Equals(deger, Secili)) return;
                Ayarla(deger);
                Degisti?.Invoke(this, EventArgs.Empty);
            }));
        MenuManagerHelper.ShowMenu(menu, UserLookAndFeel.Default, null, this, new Point(0, Height + 4));
    }
}

/// <summary>Hap biçimli arama kutusu. Yazma durunca haber verir.</summary>
public sealed class AramaKutusu : CizimKontrolu
{
    private readonly TextEdit _kutu = new() { Name = "txtAra", BorderStyle = BorderStyles.NoBorder };
    private readonly System.Windows.Forms.Timer _bekleme = new() { Interval = 250 };
    private readonly int _genislik;

    public AramaKutusu(string ipucu, int genislik = 230)
    {
        _genislik = genislik;
        _kutu.AccessibleName = AccessibleName = ipucu;
        _kutu.Properties.NullValuePrompt = ipucu;
        _kutu.Properties.AutoHeight = false;
        _kutu.EditValueChanged += (_, _) => { _bekleme.Stop(); _bekleme.Start(); };
        _bekleme.Tick += (_, _) => { _bekleme.Stop(); Aranan?.Invoke(this, EventArgs.Empty); };
        _kutu.GotFocus += (_, _) => Invalidate();
        _kutu.LostFocus += (_, _) => Invalidate();
        Controls.Add(_kutu);
        Tema.Degisti += Boya;
        Boya(null, EventArgs.Empty);
    }

    public string Metin
    {
        get => _kutu.Text.Trim();
        set => _kutu.Text = value;
    }

    public event EventHandler? Aranan;

    public override Size GetPreferredSize(Size onerilen) => new((int)(_genislik * Olcek), (int)(36 * Olcek));

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var k = Olcek;
        var boy = (int)(22 * k);
        _kutu.Bounds = new Rectangle((int)(36 * k), (Height - boy) / 2, Width - (int)(50 * k), boy);
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); _kutu.Focus(); }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Cizim.Yuzey(g, r, r.Height / 2, p.Girdi, p.Girdi, _kutu.ContainsFocus ? p.SolukMetin : p.GucluKenar, p.KenarIsigi);
        Cizim.Simge(g, "search", p.SolukMetin, 14 * k, Height / 2f - 7.5f * k, 15 * k);
    }

    private void Boya(object? gonderen, EventArgs e)
    {
        _kutu.BackColor = Tema.Renkler.Girdi;
        _kutu.ForeColor = Tema.Renkler.Metin;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Tema.Degisti -= Boya;
            _bekleme.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Sayfalarda ortak kullanılan dönem seçenekleri.</summary>
public sealed record Donem(string Ad, DateOnly? Baslangic, DateOnly? Bitis)
{
    public static IReadOnlyList<(string Metin, Donem Deger)> Secenekler(DateOnly bugun)
    {
        var ay = new DateOnly(bugun.Year, bugun.Month, 1);
        Donem[] donemler =
        [
            new(Bicim.Ay(ay), ay, ay.AddMonths(1).AddDays(-1)),
            new(Bicim.Ay(ay.AddMonths(-1)), ay.AddMonths(-1), ay.AddDays(-1)),
            new("Son 3 ay", ay.AddMonths(-2), bugun),
            new("Son 12 ay", ay.AddMonths(-11), bugun),
            new($"{bugun.Year} yılı", new(bugun.Year, 1, 1), new(bugun.Year, 12, 31)),
            new("Bütün zamanlar", null, null)
        ];
        return [.. donemler.Select(d => (d.Ad, d))];
    }
}
