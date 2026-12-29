using DevExpress.LookAndFeel;
using DevExpress.Utils.Menu;
using FinansAI.Altyapi;
using FinansAI.Giris;

namespace FinansAI.Bilesenler;

/// <summary>Pencerenin üstündeki çubuk: marka, bölüm menüsü, arama, tema ve profil.</summary>
public sealed class UstCubuk : CizimKontrolu
{
    private readonly HapDugme _ara;
    private readonly HapDugme _tema;
    private readonly HapDugme _profil;
    private readonly DXPopupMenu _profilMenusu = new();

    public UstCubuk(string[] bolumler, string kullanici)
    {
        SetStyle(ControlStyles.Selectable, false);
        Dock = DockStyle.Top;
        Menu = new Segment(bolumler) { Name = "ustMenu", Yukseklik = 42, YanBosluk = 17, YaziBoyu = 13.5f, AccessibleName = "Bölümler" };
        _ara = new HapDugme("Ara", "search", DugmeTuru.Soluk, (_, _) => AraBasildi?.Invoke(this, EventArgs.Empty)) { Name = "btnAra", AccessibleDescription = "Ctrl K", Kisayol = "Ctrl K", Yukseklik = 38 };
        _tema = new HapDugme("Temayı değiştir", "sun", DugmeTuru.Yan, (_, _) => TemaBasildi?.Invoke(this, EventArgs.Empty)) { Name = "btnTema", YalnizSimge = true, Yukseklik = 38 };
        _profil = new HapDugme($"Profil: {kullanici}", "user", DugmeTuru.Yan, (_, _) => ProfilMenusunuAc()) { Name = "btnProfil", YalnizSimge = true, Yukseklik = 38 };
        _profilMenusu.Items.Add(new DXMenuItem(kullanici) { Enabled = false });
        Controls.AddRange([Menu, _ara, _tema, _profil]);
        Tema.Degisti += TemaDegisti;
        TemaDegisti(null, EventArgs.Empty);
    }

    public Segment Menu { get; }

    public event EventHandler? AraBasildi;
    public event EventHandler? TemaBasildi;

    public void ProfileEkle(string metin, Action tiklaninca, bool ayrac = false) =>
        _profilMenusu.Items.Add(new DXMenuItem(metin, (_, _) => tiklaninca()) { BeginGroup = ayrac });

    /// <summary>Çubuğun 96 DPI'daki yüksekliği; pencere kurulurken ve ölçek değişince uygulanır.</summary>
    public void Boyutla() => Height = (int)(64 * Olcek);

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_profil is null) return;
        var k = Olcek;
        var x = Width - (int)(24 * k);
        foreach (var d in new[] { _profil, _tema, _ara })
        {
            var b = d.GetPreferredSize(Size.Empty);
            x -= b.Width;
            d.Bounds = new Rectangle(x, (Height - b.Height) / 2, b.Width, b.Height);
            x -= (int)(8 * k);
        }
        var m = Menu.GetPreferredSize(Size.Empty);
        Menu.Bounds = new Rectangle((Width - m.Width) / 2, (Height - m.Height) / 2, m.Width, m.Height);
    }

    protected override void Ciz(Graphics g)
    {
        var k = Olcek;
        g.Clear(Tema.Renkler.Zemin);
        Sahne.MarkaCiz(g, 26 * k, (Height - 30 * k) / 2, k);
        Cizim.Cizgi(g, Tema.Renkler.Kenar, 0, Height - 0.5f, Width, Height - 0.5f);
    }

    private void ProfilMenusunuAc() =>
        MenuManagerHelper.ShowMenu(_profilMenusu, UserLookAndFeel.Default, null, this, new Point(_profil.Left - (int)(120 * Olcek), Height));

    private void TemaDegisti(object? gonderen, EventArgs e) => _tema.Simge = Tema.Aktif == TemaTuru.Koyu ? "sun" : "moon";

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Tema.Degisti -= TemaDegisti;
            _profilMenusu.Dispose();
        }
        base.Dispose(disposing);
    }
}
