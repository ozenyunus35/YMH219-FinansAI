using FinansAI.Altyapi;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.Bilesenler;

/// <summary>
/// Bir ayı haftalar halinde gösterir. Çok harcanan gün daha belirgin boyanır, bekleyen ödemeler adıyla yazılır.
/// Fare ve ok tuşlarıyla gün seçilir; ayın dışına çıkınca komşu aya geçilir.
/// </summary>
public sealed class AyTakvimi : CizimKontrolu
{
    private const float BaslikBoyu = 30;
    private const float Ara = 6;

    private static readonly string[] _gunAdlari = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];

    private IReadOnlyList<TakvimGunu> _gunler = [];
    private DateOnly _bugun;
    private int _uzerindeki = -1;
    private decimal _enCok;

    public AyTakvimi()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "Ay takvimi";
    }

    /// <summary>Seçili gün. Gösterilen ayın içinde olmayabilir; o zaman hiçbir kutu seçili görünmez.</summary>
    public DateOnly Secili { get; private set; }

    /// <summary>Kullanıcı başka bir gün seçince. Gün komşu aydaysa sayfa o ayı yükler.</summary>
    public event EventHandler? SecimDegisti;

    public void Goster(IReadOnlyList<TakvimGunu> gunler, DateOnly secili, DateOnly bugun)
    {
        (_gunler, _bugun, Secili) = (gunler, bugun, secili);
        // Kira gibi tek büyük ödeme diğer günleri soluk bırakmasın diye en yüksek değil, en yüksek üçüncü güne göre boyanır.
        _enCok = gunler.Select(g => g.Gider).Where(t => t > 0).OrderDescending().Skip(2).FirstOrDefault(gunler.Max(g => g.Gider));
        Anlat();
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = Bul(e.Location);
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
        if (Bul(e.Location) is var i and >= 0) Sec(_gunler[i].Tarih);
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        DateOnly? yeni = e.KeyCode switch
        {
            Keys.Left => Secili.AddDays(-1),
            Keys.Right => Secili.AddDays(1),
            Keys.Up => Secili.AddDays(-7),
            Keys.Down => Secili.AddDays(7),
            Keys.PageUp => Secili.AddMonths(-1),
            Keys.PageDown => Secili.AddMonths(1),
            Keys.Home => _bugun,
            _ => null
        };
        if (yeni is not { } gun) return;
        e.Handled = true;
        Sec(gun);
    }

    private void Sec(DateOnly gun)
    {
        if (gun == Secili) return;
        Secili = gun;
        Anlat();
        Invalidate();
        SecimDegisti?.Invoke(this, EventArgs.Empty);
    }

    private void Anlat()
    {
        if (_gunler.FirstOrDefault(g => g.Tarih == Secili) is not { } g) return;
        AccessibleDescription = $"{Bicim.Tarih(g.Tarih)}. Gider {Bicim.TlKisa(g.Gider)}, gelir {Bicim.TlKisa(g.Gelir)}, bekleyen {g.Odemeler.Count} ödeme.";
    }

    protected override void Ciz(Graphics g)
    {
        if (_gunler.Count == 0) return;
        var (k, p, kirpma) = (Olcek, Tema.Renkler, g.ClipBounds);
        for (var i = 0; i < 7; i++)
            Cizim.Metin(g, _gunAdlari[i], YaziTipi.Orta(12.5f * k), p.SilikMetin, Kutu(i) with { Y = 0, Height = (BaslikBoyu - 6) * k }, StringAlignment.Center);
        for (var i = 0; i < _gunler.Count; i++)
            if (Kutu(i + Kaydirma) is var kutu && kutu.IntersectsWith(kirpma)) GunuCiz(g, _gunler[i], kutu, i == _uzerindeki, k, p);
    }

    private void GunuCiz(Graphics g, TakvimGunu gun, RectangleF r, bool uzerinde, float k, Palet p)
    {
        var secili = gun.Tarih == Secili;
        var zemin = p.Girdi;
        if (gun.Gider > 0 && _enCok > 0) zemin = Cizim.Karistir(Cizim.Seffaf(p.VurguUst, 8 + (int)(38 * Math.Min(1, gun.Gider / _enCok))), zemin);
        if (uzerinde) zemin = Cizim.Karistir(p.SatirSecili, zemin);
        Cizim.Yuzey(g, r, 11 * k, zemin, zemin, secili ? p.Metin : p.Kenar, kalinlik: secili ? 1.6f * k : 1);

        var (x, en) = (r.X + 10 * k, r.Width - 20 * k);
        var sayi = gun.Tarih.Day.ToString();
        if (gun.Tarih == _bugun)
        {
            var daire = new RectangleF(r.X + 6 * k, r.Y + 6 * k, 24 * k, 24 * k);
            Cizim.Dolgu(g, daire, daire.Height / 2, p.Metin);
            Cizim.Metin(g, sayi, YaziTipi.Orta(12.5f * k), p.Zemin, daire, StringAlignment.Center);
        }
        else Cizim.Metin(g, sayi, YaziTipi.Orta(13 * k), gun.Tarih > _bugun ? p.SolukMetin : p.Metin, new RectangleF(x, r.Y + 8 * k, en, 20 * k));

        if (gun.Gelir > 0)
        {
            // Dar pencerede tutar kesilip yanlış okunmasın; sığana kadar küçülür.
            var (tutar, yer) = ("+" + Bicim.Sayi(gun.Gelir, 0), en - 22 * k);
            var boy = Math.Min(12 * k, 12 * k * yer / Math.Max(1, Cizim.Genislik(g, tutar, YaziTipi.Orta(12 * k))));
            if (boy >= 7 * k) Cizim.Metin(g, tutar, YaziTipi.Orta(boy), p.Iyi, new RectangleF(x + 20 * k, r.Y + 8 * k, yer + 2 * k, 20 * k), StringAlignment.Far);
        }
        var y = r.Bottom - 26 * k;
        if (gun.Gider > 0)
        {
            Cizim.Metin(g, Bicim.Sayi(gun.Gider, 0), YaziTipi.Orta(13.5f * k), p.Metin, new RectangleF(x, y, en, 18 * k));
            y -= 18 * k;
        }
        else if (gun.BekleyenGider > 0)
        {
            Cizim.Metin(g, Bicim.Sayi(gun.BekleyenGider, 0), YaziTipi.Metin(13.5f * k), p.SolukMetin, new RectangleF(x, y, en, 18 * k));
            y -= 18 * k;
        }
        if (gun.Odemeler.Count == 0 || y < r.Y + 26 * k) return;
        var renk = gun.Odemeler.Any(o => o.Tarih < _bugun) ? p.Hata : p.Uyari;
        var metin = gun.Odemeler[0].Ad + (gun.Odemeler.Count > 1 ? $" +{gun.Odemeler.Count - 1}" : "");
        // Alttaki sayı o gün harcanan paraysa bekleyen tutar ayrıca yazılır; ikisi birbirine karışmaz.
        if (gun.Gider > 0 && gun.BekleyenGider > 0) metin = $"{Bicim.Sayi(gun.BekleyenGider, 0)} {metin}";
        Cizim.Nokta(g, gun.Odemeler[0].Tur == OdemeTuru.Alacak ? p.Iyi : renk, x, y + 6 * k, 6 * k);
        Cizim.Metin(g, metin, YaziTipi.Metin(12 * k), p.SolukMetin, new RectangleF(x + 11 * k, y, en - 11 * k, 18 * k));
    }

    /// <summary>Ayın ilk gününden önceki boş kutu sayısı (hafta pazartesi başlar).</summary>
    private int Kaydirma => ((int)_gunler[0].Tarih.DayOfWeek + 6) % 7;

    private RectangleF Kutu(int sira)
    {
        var k = Olcek;
        var satirAdedi = (Kaydirma + _gunler.Count + 6) / 7;
        var (en, boy) = ((Width - 1 - 6 * Ara * k) / 7, (Height - 1 - BaslikBoyu * k - (satirAdedi - 1) * Ara * k) / satirAdedi);
        return new RectangleF(0.5f + sira % 7 * (en + Ara * k), BaslikBoyu * k + sira / 7 * (boy + Ara * k), en, boy);
    }

    private int Bul(Point nokta)
    {
        for (var i = 0; i < _gunler.Count; i++)
            if (Kutu(i + Kaydirma).Contains(nokta)) return i;
        return -1;
    }
}
