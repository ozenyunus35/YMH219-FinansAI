using FinansAI.Altyapi;
using FinansAI.Core.Ortak;

namespace FinansAI.Bilesenler;

/// <summary>Tarih kutusunun altında açılan küçük ay takvimi.</summary>
public sealed class TarihSecici : Katman
{
    private const float Hucre = 36, Pay = 12, UstBoy = 40, GunBoy = 24, AltBoy = 40;

    private static readonly string[] _gunAdlari = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];

    private readonly DateOnly? _secili;
    private readonly DateOnly _bugun = DateOnly.FromDateTime(DateTime.Today);
    private readonly Action<DateOnly?> _secilince;
    private readonly bool _bosOlabilir;
    private DateOnly _gun;
    private Point _fare = new(-1, -1);

    private TarihSecici(Control capa, DateOnly? secili, bool bosOlabilir, Action<DateOnly?> secilince) : base(capa)
    {
        (_secili, _bosOlabilir, _secilince) = (secili, bosOlabilir, secilince);
        _gun = secili ?? _bugun;
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "Tarih seç";
    }

    public static void Ac(Control capa, RectangleF capaAlani, DateOnly? secili, bool bosOlabilir, Action<DateOnly?> secilince)
    {
        var k = capa.DeviceDpi / 96f;
        new TarihSecici(capa, secili, bosOlabilir, secilince).Ac(new SizeF((7 * Hucre + 2 * Pay) * k, (Pay + UstBoy + GunBoy + 6 * Hucre + AltBoy + 6) * k), capaAlani, sagaYasla: true);
    }

    private DateOnly IlkKutu => _gun.AyinIlkGunu().AddDays(-(((int)_gun.AyinIlkGunu().DayOfWeek + 6) % 7));

    private RectangleF Kutu(int sira) => new(Yuz.X + (Pay + sira % 7 * Hucre) * Olcek, Yuz.Y + (Pay + UstBoy + GunBoy + sira / 7 * Hucre) * Olcek, Hucre * Olcek, Hucre * Olcek);

    private RectangleF Onceki => new(Yuz.Right - (Pay + 68) * Olcek, Yuz.Y + Pay * Olcek, 32 * Olcek, 32 * Olcek);
    private RectangleF Sonraki => new(Yuz.Right - (Pay + 32) * Olcek, Yuz.Y + Pay * Olcek, 32 * Olcek, 32 * Olcek);
    private RectangleF BugunDugmesi => new(Yuz.X + Pay * Olcek, Yuz.Bottom - AltBoy * Olcek, 76 * Olcek, 30 * Olcek);
    private RectangleF TemizleDugmesi => new(Yuz.Right - (Pay + 84) * Olcek, Yuz.Bottom - AltBoy * Olcek, 84 * Olcek, 30 * Olcek);

    protected override bool Tus(Keys tus)
    {
        switch (tus)
        {
            case Keys.Left: Git(_gun.AddDays(-1)); return true;
            case Keys.Right: Git(_gun.AddDays(1)); return true;
            case Keys.Up: Git(_gun.AddDays(-7)); return true;
            case Keys.Down: Git(_gun.AddDays(7)); return true;
            case Keys.PageUp: Git(_gun.AddMonths(-1)); return true;
            case Keys.PageDown: Git(_gun.AddMonths(1)); return true;
            case Keys.Home: Git(_bugun); return true;
            case Keys.Enter: Sec(_gun); return true;
            default: return false;
        }
    }

    private void Git(DateOnly gun)
    {
        _gun = gun;
        AccessibleDescription = Bicim.Tarih(gun);
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
    }

    private void Sec(DateOnly? gun)
    {
        Kapat();
        _secilince(gun);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _fare = e.Location;
        Cursor = Tiklanir(e.Location) ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _fare = new(-1, -1);
        base.OnMouseLeave(e);
    }

    private bool Tiklanir(Point n) => Onceki.Contains(n) || Sonraki.Contains(n) || BugunDugmesi.Contains(n) || (_bosOlabilir && TemizleDugmesi.Contains(n)) || Enumerable.Range(0, 42).Any(i => Kutu(i).Contains(n));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (!Yuz.Contains(e.Location)) Kapat();
        else if (Onceki.Contains(e.Location)) Git(_gun.AddMonths(-1));
        else if (Sonraki.Contains(e.Location)) Git(_gun.AddMonths(1));
        else if (BugunDugmesi.Contains(e.Location)) Sec(_bugun);
        else if (_bosOlabilir && TemizleDugmesi.Contains(e.Location)) Sec(null);
        else if (Enumerable.Range(0, 42).FirstOrDefault(i => Kutu(i).Contains(e.Location), -1) is var i and >= 0) Sec(IlkKutu.AddDays(i));
    }

    protected override void IcerigiCiz(Graphics g, RectangleF yuz)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        Cizim.Metin(g, Bicim.Ay(_gun), YaziTipi.Baslik(15.5f * k), p.Metin, new RectangleF(yuz.X + (Pay + 6) * k, yuz.Y + Pay * k, 160 * k, 32 * k));
        foreach (var (yer, simge) in new[] { (Onceki, "chevron-left"), (Sonraki, "chevron-right") })
        {
            if (yer.Contains(_fare)) Cizim.Dolgu(g, yer, yer.Height / 2, p.SatirSecili);
            Cizim.Simge(g, simge, p.SolukMetin, yer.X + 8 * k, yer.Y + 8 * k, 16 * k);
        }
        for (var i = 0; i < 7; i++)
            Cizim.Metin(g, _gunAdlari[i], YaziTipi.Orta(11.5f * k), p.SilikMetin, Kutu(i) with { Y = yuz.Y + (Pay + UstBoy) * k, Height = GunBoy * k }, StringAlignment.Center);
        for (var i = 0; i < 42; i++)
        {
            var (gun, kutu) = (IlkKutu.AddDays(i), Kutu(i));
            var daire = RectangleF.Inflate(kutu, -2 * k, -2 * k);
            var secili = gun == _secili;
            if (secili) Cizim.Yuzey(g, daire, daire.Height / 2, p.AnaUst, p.AnaAlt);
            else if (kutu.Contains(_fare) || gun == _gun) Cizim.Dolgu(g, daire, daire.Height / 2, p.SatirSecili);
            if (gun == _bugun && !secili) Cizim.Yuzey(g, daire, daire.Height / 2, Color.Empty, Color.Empty, p.SilikMetin);
            Cizim.Metin(g, gun.Day.ToString(), YaziTipi.Orta(13 * k), secili ? p.AnaMetin : gun.Month == _gun.Month ? p.Metin : p.SilikMetin, kutu, StringAlignment.Center);
        }
        AltDugme(BugunDugmesi, "Bugün");
        if (_bosOlabilir) AltDugme(TemizleDugmesi, "Temizle");

        void AltDugme(RectangleF yer, string metin)
        {
            if (yer.Contains(_fare)) Cizim.Dolgu(g, yer, yer.Height / 2, p.SatirSecili);
            Cizim.Metin(g, metin, YaziTipi.Orta(13 * k), yer.Contains(_fare) ? p.Metin : p.SolukMetin, yer, StringAlignment.Center);
        }
    }
}

/// <summary>Kategori rengi için hazır renkler. Kırmızı, sarı ve yeşil durum anlattığı için burada yoktur.</summary>
public sealed class RenkSecici : Katman
{
    private const float Hucre = 38, Pay = 12;
    private const int Sutun = 6;

    private static readonly (string Kod, string Ad)[] _renkler =
    [
        ("#3B82F6", "Mavi"), ("#60A5FA", "Açık mavi"), ("#0EA5E9", "Gök mavisi"), ("#06B6D4", "Turkuaz"), ("#67B7C9", "Buz mavisi"), ("#94A3D8", "Lavanta"),
        ("#6366F1", "Çivit mavisi"), ("#8B5CF6", "Mor"), ("#A78BFA", "Leylak"), ("#D946EF", "Fuşya"), ("#EC4899", "Pembe"), ("#F0A6CA", "Açık pembe"),
        ("#B98B73", "Tarçın"), ("#CFAE98", "Bej"), ("#A3765E", "Kahverengi"), ("#78716C", "Taş rengi"), ("#94A3B8", "Gri"), ("#64748B", "Koyu gri")
    ];

    private readonly Color _secili;
    private readonly Action<Color> _secilince;
    private int _vurgulu;

    private RenkSecici(Control capa, Color secili, Action<Color> secilince) : base(capa)
    {
        (_secili, _secilince) = (secili, secilince);
        _vurgulu = Math.Max(0, Array.FindIndex(_renkler, r => Cizim.Renk(r.Kod).ToArgb() == secili.ToArgb()));
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "Renk seç";
    }

    public static void Ac(Control capa, RectangleF capaAlani, Color secili, Action<Color> secilince)
    {
        var k = capa.DeviceDpi / 96f;
        new RenkSecici(capa, secili, secilince).Ac(new SizeF((Sutun * Hucre + 2 * Pay) * k, (_renkler.Length / Sutun * Hucre + 2 * Pay) * k), capaAlani, sagaYasla: false);
    }

    /// <summary>Rengin okunur adı; listede yoksa "Özel renk".</summary>
    public static string Ad(Color renk) => Array.Find(_renkler, r => Cizim.Renk(r.Kod).ToArgb() == renk.ToArgb()).Ad ?? "Özel renk";

    private RectangleF Kutu(int i) => new(Yuz.X + (Pay + i % Sutun * Hucre) * Olcek, Yuz.Y + (Pay + i / Sutun * Hucre) * Olcek, Hucre * Olcek, Hucre * Olcek);

    protected override bool Tus(Keys tus)
    {
        var adim = tus switch { Keys.Left => -1, Keys.Right => 1, Keys.Up => -Sutun, Keys.Down => Sutun, _ => 0 };
        if (tus == Keys.Enter) Sec(_vurgulu);
        else if (adim != 0)
        {
            _vurgulu = Math.Clamp(_vurgulu + adim, 0, _renkler.Length - 1);
            Invalidate();
        }
        return tus == Keys.Enter || adim != 0;
    }

    private void Sec(int i)
    {
        Kapat();
        _secilince(Cizim.Renk(_renkler[i].Kod));
    }

    private int Bul(Point n) => Enumerable.Range(0, _renkler.Length).FirstOrDefault(i => Kutu(i).Contains(n), -1);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = Bul(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i < 0 || i == _vurgulu) return;
        _vurgulu = i;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Bul(e.Location) is var i and >= 0) Sec(i);
        else if (!Yuz.Contains(e.Location)) Kapat();
    }

    protected override void IcerigiCiz(Graphics g, RectangleF yuz)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        for (var i = 0; i < _renkler.Length; i++)
        {
            var (kutu, renk) = (Kutu(i), Cizim.Renk(_renkler[i].Kod));
            if (i == _vurgulu) Cizim.Dolgu(g, RectangleF.Inflate(kutu, -3 * k, -3 * k), 10 * k, p.SatirSecili);
            Cizim.Nokta(g, renk, kutu.X + 9 * k, kutu.Y + 9 * k, kutu.Width - 18 * k);
            if (renk.ToArgb() == _secili.ToArgb()) Cizim.Simge(g, "check", Color.White, kutu.X + 12 * k, kutu.Y + 12 * k, 14 * k);
        }
    }
}
