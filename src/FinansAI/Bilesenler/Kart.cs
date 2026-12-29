using System.Drawing.Drawing2D;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Yuvarlak köşeli, başlıklı yüzey. İçine konan bileşen kalan alanı kaplar.</summary>
public class Kart : Panel
{
    private string _baslik = "";

    public Kart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        Margin = new Padding(8);
        Padding = new Padding(16);
        Tema.Degisti += TemaDegisti;
        RenkleriUygula();
    }

    public string Baslik
    {
        get => _baslik;
        set
        {
            _baslik = value;
            Padding = new Padding(16, value.Length == 0 ? 16 : 46, 16, 16);
            AccessibleName = value;
            Invalidate();
        }
    }

    protected float Olcek => DeviceDpi / 96f;

    /// <summary>Kartın köşelerinin dışında kalan, zeminle aynı renkteki alan için.</summary>
    protected static Color DisRenk => Tema.Renkler.Zemin;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(DisRenk);
        using (var yol = Cizim.YuvarlakKose(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14 * Olcek))
        using (var dolgu = new SolidBrush(Tema.Renkler.Yuzey))
        using (var kenar = new Pen(Tema.Renkler.Kenar))
        {
            g.FillPath(dolgu, yol);
            g.DrawPath(kenar, yol);
        }
        if (_baslik.Length > 0)
        {
            using var yazi = Cizim.Yazi("Segoe UI Semibold", 15, Olcek);
            TextRenderer.DrawText(g, _baslik, yazi, new Rectangle((int)(14 * Olcek), (int)(12 * Olcek), Width - (int)(28 * Olcek), (int)(26 * Olcek)),
                Tema.Renkler.Metin, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        IcerigiCiz(g);
    }

    /// <summary>Alt sınıflar kart yüzeyinin üstüne kendi içeriğini çizer.</summary>
    protected virtual void IcerigiCiz(Graphics g) { }

    protected virtual void RenkleriUygula() => BackColor = Tema.Renkler.Yuzey;

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
        RenkleriUygula();
        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}

/// <summary>Tek bir büyük sayıyı öne çıkaran kart: simge, ad, değer ve açıklama.</summary>
public sealed class GostergeKarti : Kart
{
    private readonly string _ad;
    private readonly string _simge;
    private readonly Func<Palet, Color> _renk;
    private string _deger = "—";
    private string _aciklama = "";
    private bool? _iyi;

    public GostergeKarti(string ad, string simge, Func<Palet, Color> renk)
    {
        (_ad, _simge, _renk) = (ad, simge, renk);
        AccessibleName = ad;
    }

    /// <param name="iyi">Açıklama yeşil (true), kırmızı (false) ya da soluk (null) yazılır.</param>
    public void Goster(string deger, string aciklama, bool? iyi = null)
    {
        (_deger, _aciklama, _iyi) = (deger, aciklama, iyi);
        AccessibleDescription = $"{deger}. {aciklama}";
        Invalidate();
    }

    protected override void IcerigiCiz(Graphics g)
    {
        var k = Olcek;
        var renk = _renk(Tema.Renkler);
        var kutu = new RectangleF(16 * k, 16 * k, 38 * k, 38 * k);
        using (var yol = Cizim.YuvarlakKose(kutu, 10 * k))
        using (var dolgu = new SolidBrush(Cizim.Seffaf(renk, 36)))
            g.FillPath(dolgu, yol);
        Cizim.Simge(g, _simge, renk, kutu.X + 9 * k, kutu.Y + 9 * k, 20 * k);

        using var kucuk = Cizim.Yazi("Segoe UI", 13, k);
        using var buyuk = Cizim.Yazi("Segoe UI Semibold", 25, k);
        var sol = (int)(16 * k);
        var genislik = Width - sol * 2;
        const TextFormatFlags bicim = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, _ad, kucuk, new Rectangle((int)(64 * k), (int)(16 * k), Width - (int)(80 * k), (int)(38 * k)), Tema.Renkler.SolukMetin, bicim);
        TextRenderer.DrawText(g, _deger, buyuk, new Rectangle(sol, (int)(62 * k), genislik, (int)(36 * k)), Tema.Renkler.Metin, bicim);
        TextRenderer.DrawText(g, _aciklama, kucuk, new Rectangle(sol, (int)(98 * k), genislik, (int)(22 * k)),
            _iyi switch { true => Tema.Renkler.Vurgu, false => Tema.Renkler.Hata, null => Tema.Renkler.SolukMetin }, bicim);
    }
}

/// <summary>Bütçe, hedef ve hesapların listelendiği, tıklanabilen kart. İlerleme çubuğu isteğe bağlıdır.</summary>
public sealed class OzetKarti : Kart
{
    private bool _uzerinde;

    public OzetKarti()
    {
        Dock = DockStyle.None;
        Size = new Size(320, 156);
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    public required string Ad { get; init; }
    public required string Deger { get; init; }
    public string AltMetin { get; init; } = "";
    public string SagMetin { get; init; } = "";
    public string Simge { get; init; } = "wallet";
    public Color Renk { get; init; } = Color.SeaGreen;

    /// <summary>0-100. Null ise çubuk çizilmez.</summary>
    public decimal? Yuzde { get; init; }

    /// <summary>Karta tıklanınca ya da Enter/Boşluk tuşuna basılınca.</summary>
    public event EventHandler? Secildi;

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        Secildi?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Enter or Keys.Space)) return;
        e.Handled = true;
        Secildi?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _uzerinde = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _uzerinde = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void IcerigiCiz(Graphics g)
    {
        var k = Olcek;
        if (_uzerinde || Focused)
            using (var yol = Cizim.YuvarlakKose(new RectangleF(1, 1, Width - 3, Height - 3), 14 * k))
            using (var kalem = new Pen(Renk, (Focused ? 2 : 1.2f) * k))
                g.DrawPath(kalem, yol);

        var kutu = new RectangleF(16 * k, 16 * k, 36 * k, 36 * k);
        using (var yol = Cizim.YuvarlakKose(kutu, 10 * k))
        using (var dolgu = new SolidBrush(Cizim.Seffaf(Renk, 40)))
            g.FillPath(dolgu, yol);
        Cizim.Simge(g, Simge, Renk, kutu.X + 8 * k, kutu.Y + 8 * k, 20 * k);

        using var ad = Cizim.Yazi("Segoe UI Semibold", 14.5f, k);
        using var kucuk = Cizim.Yazi("Segoe UI", 12.5f, k);
        using var deger = Cizim.Yazi("Segoe UI Semibold", 21, k);
        const TextFormatFlags sol = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        const TextFormatFlags sag = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        var x = (int)(16 * k);
        var genislik = Width - x * 2;
        TextRenderer.DrawText(g, Ad, ad, new Rectangle((int)(62 * k), (int)(16 * k), Width - (int)(78 * k), (int)(36 * k)), Tema.Renkler.Metin, sol);
        TextRenderer.DrawText(g, Deger, deger, new Rectangle(x, (int)(62 * k), genislik, (int)(32 * k)), Tema.Renkler.Metin, sol);

        var altY = (int)((Yuzde is null ? 100 : 118) * k);
        TextRenderer.DrawText(g, AltMetin, kucuk, new Rectangle(x, altY, genislik * 2 / 3, (int)(22 * k)), Tema.Renkler.SolukMetin, sol);
        TextRenderer.DrawText(g, SagMetin, kucuk, new Rectangle(x + genislik / 2, altY, genislik - genislik / 2, (int)(22 * k)), Renk, sag);
        if (Yuzde is not { } yuzde) return;

        var cubuk = new RectangleF(x, 102 * k, genislik, 8 * k);
        using (var yol = Cizim.YuvarlakKose(cubuk, 4 * k))
        using (var dolgu = new SolidBrush(Tema.Renkler.Kenar))
            g.FillPath(dolgu, yol);
        var dolu = cubuk with { Width = Math.Max(8 * k, cubuk.Width * (float)Math.Clamp(yuzde, 0, 100) / 100) };
        if (yuzde <= 0) return;
        using (var yol = Cizim.YuvarlakKose(dolu, 4 * k))
        using (var dolgu = new SolidBrush(Renk))
            g.FillPath(dolgu, yol);
    }
}
