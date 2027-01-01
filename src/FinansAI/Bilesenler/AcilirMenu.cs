using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <param name="Simge">Solda görünen simge; boşsa yer ayrılmaz.</param>
/// <param name="Secili">Sağında onay işareti görünür.</param>
/// <param name="Ayrac">Üstüne ince bir çizgi çizer.</param>
public sealed record MenuOgesi(string Metin, Action Tiklaninca, string Simge = "", bool Secili = false, bool Etkin = true, bool Ayrac = false);

/// <summary>Programdaki bütün açılır menüler ve seçim listeleri. Fare, ok tuşları ve harf yazarak bulma ile kullanılır.</summary>
public sealed class AcilirMenu : Katman
{
    private const float SatirBoyu = 36, Pay = 6, AyracBoyu = 9;
    private const int EnCokSatir = 9;
    private static readonly TimeSpan _yazmaArasi = TimeSpan.FromSeconds(1);

    private readonly IReadOnlyList<MenuOgesi> _ogeler;
    private readonly Tekerlek _tekerlek = new();
    private readonly bool _simgeli;
    private int _vurgulu;
    private float _kaydirma;
    private string _yazilan = "";
    private DateTime _sonYazma;

    private AcilirMenu(Control capa, IReadOnlyList<MenuOgesi> ogeler) : base(capa)
    {
        _ogeler = ogeler;
        _simgeli = ogeler.Any(o => o.Simge.Length > 0);
        _vurgulu = ogeler.ToList().FindIndex(o => o.Secili);
        AccessibleRole = AccessibleRole.MenuPopup;
        AccessibleName = capa.AccessibleName;
    }

    /// <param name="capaAlani">Çapanın içinde menünün yaslanacağı yer; verilmezse çapanın tamamı.</param>
    /// <param name="enAz">96 DPI'daki en dar genişlik. Menü çapadan dar olmaz.</param>
    public static void Ac(Control capa, IReadOnlyList<MenuOgesi> ogeler, RectangleF? capaAlani = null, bool sagaYasla = false, int enAz = 170)
    {
        if (ogeler.Count == 0) return;
        var k = capa.DeviceDpi / 96f;
        var alan = capaAlani ?? capa.ClientRectangle;
        var menu = new AcilirMenu(capa, ogeler);
        var metin = ogeler.Max(o => Cizim.Genislik(o.Metin, YaziTipi.Metin(13.5f * k)));
        var en = Math.Max(Math.Max(enAz * k, alan.Width), metin + (menu._simgeli ? 28 : 0) * k + (ogeler.Any(o => o.Secili) ? 30 : 0) * k + 34 * k);
        var tam = ogeler.Count * SatirBoyu + ogeler.Count(o => o.Ayrac) * AyracBoyu + 2 * Pay;
        menu.Ac(new SizeF(Math.Min(en, 420 * k), Math.Min(tam, EnCokSatir * SatirBoyu + SatirBoyu / 2 + Pay) * k), alan, sagaYasla);
        menu.GorunurYap(menu._vurgulu);
        menu.Invalidate();
    }

    private float EnCokKaydirma => Math.Max(0, UstY(_ogeler.Count) + Pay * Olcek - Yuz.Height);

    /// <summary>Satırın, kaydırma hariç, yüzeyin üstünden uzaklığı.</summary>
    private float UstY(int sira) => (Pay + sira * SatirBoyu + _ogeler.Take(Math.Min(sira + 1, _ogeler.Count)).Count(o => o.Ayrac) * AyracBoyu) * Olcek;

    private RectangleF Satir(int sira) => new(Yuz.X + Pay * Olcek, Yuz.Y + UstY(sira) - _kaydirma, Yuz.Width - 2 * Pay * Olcek, SatirBoyu * Olcek);

    protected override bool Tus(Keys tus)
    {
        switch (tus)
        {
            case Keys.Down: Tasi(_vurgulu + 1, 1); return true;
            case Keys.Up: Tasi(_vurgulu < 0 ? _ogeler.Count - 1 : _vurgulu - 1, -1); return true;
            case Keys.Home: Tasi(0, 1); return true;
            case Keys.End: Tasi(_ogeler.Count - 1, -1); return true;
            case Keys.Enter: Sec(_vurgulu); return true;
            default: return false;
        }
    }

    protected override void Yazildi(char harf)
    {
        if (char.IsControl(harf)) return;
        if (DateTime.UtcNow - _sonYazma > _yazmaArasi) _yazilan = "";
        (_yazilan, _sonYazma) = (_yazilan + harf, DateTime.UtcNow);
        var aranan = HizliArama.Sadelestir(_yazilan);
        // Önce o harflerle başlayan, yoksa içinde geçen satır ("Yemek, Market" için "mar").
        var i = Bul(m => m.StartsWith(aranan)) is var bas and >= 0 ? bas : Bul(m => m.Contains(aranan));
        if (i >= 0) Tasi(i, 1);

        int Bul(Func<string, bool> kosul) => _ogeler.ToList().FindIndex(o => o.Etkin && kosul(HizliArama.Sadelestir(o.Metin)));
    }

    private void Tasi(int sira, int yon)
    {
        // Seçilemeyen satırlar atlanır; listenin sonundan başa dönülür.
        for (var adim = 0; adim < _ogeler.Count; adim++, sira += yon)
        {
            sira = (sira + _ogeler.Count) % _ogeler.Count;
            if (!_ogeler[sira].Etkin) continue;
            _vurgulu = sira;
            GorunurYap(sira);
            AccessibilityNotifyClients(AccessibleEvents.Focus, sira);
            Invalidate();
            return;
        }
    }

    private void GorunurYap(int sira)
    {
        if (sira < 0) return;
        var (ust, boy) = (UstY(sira), SatirBoyu * Olcek);
        _kaydirma = Math.Clamp(Math.Clamp(_kaydirma, ust + boy + Pay * Olcek - Yuz.Height, ust - Pay * Olcek), 0, EnCokKaydirma);
    }

    private void Sec(int sira)
    {
        if (sira < 0 || sira >= _ogeler.Count || !_ogeler[sira].Etkin) return;
        var eylem = _ogeler[sira].Tiklaninca;
        Kapat();
        eylem();
    }

    private int Bul(Point nokta)
    {
        if (!Yuz.Contains(nokta)) return -1;
        for (var i = 0; i < _ogeler.Count; i++)
            if (Satir(i).Contains(nokta)) return _ogeler[i].Etkin ? i : -1;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = Bul(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i < 0 || i == _vurgulu) return;
        _vurgulu = i;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (Yuz.Contains(e.Location)) Sec(Bul(e.Location));
        else Kapat();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e is HandledMouseEventArgs islenen) islenen.Handled = true;
        _kaydirma = Math.Clamp(_kaydirma + _tekerlek.Kaydir(e.Delta, Olcek), 0, EnCokKaydirma);
        Invalidate();
    }

    protected override void IcerigiCiz(Graphics g, RectangleF yuz)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var kayar = EnCokKaydirma > 0;
        var durum = g.Save();
        if (kayar) g.SetClip(RectangleF.Inflate(yuz, -1, -Pay * k / 2));
        for (var i = 0; i < _ogeler.Count; i++)
        {
            var (oge, satir) = (_ogeler[i], Satir(i));
            if (satir.Bottom < yuz.Y || satir.Y > yuz.Bottom) continue;
            if (oge.Ayrac) Cizim.Cizgi(g, p.Kenar, satir.X + 8 * k, satir.Y - AyracBoyu * k / 2, satir.Right - 8 * k, satir.Y - AyracBoyu * k / 2);
            if (i == _vurgulu && oge.Etkin) Cizim.Dolgu(g, satir, 9 * k, p.SatirSecili);
            var renk = !oge.Etkin ? Cizim.Seffaf(p.SilikMetin, 150) : p.Metin;
            var x = satir.X + 11 * k;
            if (oge.Simge.Length > 0) Cizim.Simge(g, oge.Simge, oge.Etkin ? p.SolukMetin : renk, x, satir.Y + satir.Height / 2 - 8 * k, 16 * k);
            if (_simgeli) x += 28 * k;
            var sag = satir.Right - 11 * k - (oge.Secili ? 24 * k : 0);
            Cizim.Metin(g, oge.Metin, oge.Secili ? YaziTipi.Orta(13.5f * k) : YaziTipi.Metin(13.5f * k), renk, RectangleF.FromLTRB(x, satir.Y, sag, satir.Bottom));
            if (oge.Secili) Cizim.Simge(g, "check", p.Metin, satir.Right - 27 * k, satir.Y + satir.Height / 2 - 8 * k, 16 * k);
        }
        g.Restore(durum);
        if (!kayar) return;
        var toplam = yuz.Height + EnCokKaydirma;
        var cubuk = new RectangleF(yuz.Right - 6 * k, yuz.Y + Pay * k + _kaydirma / toplam * (yuz.Height - 2 * Pay * k), 3 * k, Math.Max(24 * k, yuz.Height * yuz.Height / toplam - 2 * Pay * k));
        Cizim.Dolgu(g, cubuk, 1.5f * k, p.GucluKenar);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new MenuErisimi(this);

    private sealed class MenuErisimi(AcilirMenu sahip) : ControlAccessibleObject(sahip)
    {
        public override int GetChildCount() => sahip._ogeler.Count;
        public override AccessibleObject? GetChild(int sira) => sira >= 0 && sira < sahip._ogeler.Count ? new OgeErisimi(sahip, this, sira) : null;
        public override AccessibleObject? GetFocused() => GetChild(sahip._vurgulu);
    }

    private sealed class OgeErisimi(AcilirMenu sahip, AccessibleObject menu, int sira) : AccessibleObject
    {
        public override string? Name { get => sahip._ogeler[sira].Metin; set { } }
        public override AccessibleRole Role => AccessibleRole.MenuItem;
        public override AccessibleObject Parent => menu;
        public override AccessibleStates State => (sahip._ogeler[sira].Etkin ? AccessibleStates.Focusable : AccessibleStates.Unavailable)
            | (sahip._ogeler[sira].Secili ? AccessibleStates.Checked : 0) | (sahip._vurgulu == sira ? AccessibleStates.Focused : 0);
        public override Rectangle Bounds => sahip.RectangleToScreen(Rectangle.Round(sahip.Satir(sira)));
        public override void DoDefaultAction() => sahip.Sec(sira);
    }
}
