using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// İnce kenarlı, yuvarlak köşeli yüzey. Başlığı, sağ üstte kısa bir notu ya da sayacı olabilir.
/// İçine konan bileşenler (Dock ile) başlığın altındaki alana yerleşir; alt sınıflar aynı alana çizim yapar.
/// </summary>
public class Kart : Panel
{
    private string _baslik = "";
    private string _not = "";
    private int? _sayac;

    public Kart(string baslik = "")
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _baslik = baslik;
        AccessibleName = baslik;
        Tema.Degisti += TemaDegisti;
        BackColor = Tema.Renkler.Zemin;
    }

    public string Baslik
    {
        get => _baslik;
        set { _baslik = value; AccessibleName = value; PerformLayout(); Invalidate(); }
    }

    /// <summary>Başlığın karşısındaki soluk yazı.</summary>
    public string Not
    {
        get => _not;
        set { _not = value; Invalidate(); }
    }

    /// <summary>Başlığın karşısında yuvarlak içinde gösterilen sayı.</summary>
    public int? Sayac
    {
        get => _sayac;
        set { _sayac = value; Invalidate(); }
    }

    /// <summary>İçerik ile kart kenarı arasındaki boşluk (96 DPI).</summary>
    public int IcBosluk { get; init; } = 20;

    /// <summary>Geçişsiz, düz yüzey. İçinde tablo olan kartlarda tablo zeminiyle kart zemini aynı görünür.</summary>
    public bool Duz { get; init; }

    protected float Olcek => DeviceDpi / 96f;

    /// <summary>Tabloların ve DevExpress bileşenlerinin kart üstündeki düz zemin rengi.</summary>
    public static Color DuzRenk => Cizim.Karistir(Cizim.Seffaf(Tema.Renkler.KartUst, 90), Tema.Renkler.KartAlt);

    protected virtual int BaslikYuksekligi => _baslik.Length > 0 ? 38 : 0;

    /// <summary>Kartın içeriğe ayrılan bölümü.</summary>
    protected Rectangle IcAlan
    {
        get
        {
            var k = Olcek;
            var b = (int)(IcBosluk * k);
            var ust = (_baslik.Length > 0 && IcBosluk < 16 ? (int)(18 * k) : b - (int)(2 * k)) + (int)(BaslikYuksekligi * k);
            return new Rectangle(b, ust, Math.Max(0, Width - 2 * b), Math.Max(0, Height - ust - b));
        }
    }

    public override Rectangle DisplayRectangle => IcAlan;

    /// <summary>Yüzey kartın tamamını kapladığı için arkasını ayrıca boyamak boşuna iştir.</summary>
    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected sealed override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Cizim.Hazirla(g);
        var (k, p) = (Olcek, Tema.Renkler);
        Yuzey(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), k, p);
        // Üstündeki saydam bir bileşen yalnızca arkasındaki yüzeyi istiyorsa yazıları yeniden çizmeye gerek yok.
        foreach (Control c in Controls)
            if (c.Visible && c.Bounds.Contains(e.ClipRectangle)) return;
        if (_baslik.Length > 0)
        {
            var yan = Math.Max(IcBosluk, 20) * k;
            var satir = new RectangleF(yan, 17 * k, Width - 2 * yan, 26 * k);
            Cizim.Metin(g, _baslik, YaziTipi.Baslik(16.5f * k), p.Metin, satir);
            if (_sayac is { } sayi) SayacCiz(g, sayi, satir.Right, satir.Y + 1 * k, k, p);
            else Cizim.Metin(g, _not, YaziTipi.Orta(13 * k), p.SolukMetin, satir, StringAlignment.Far);
        }
        IcerigiCiz(g, IcAlan);
    }

    /// <summary>Kartın bütün alanını, köşelerin arkası dahil, boyar.</summary>
    protected virtual void Yuzey(Graphics g, RectangleF r, float k, Palet p) =>
        Cizim.Yuzey(g, r, 18 * k, Duz ? DuzRenk : p.KartUst, Duz ? DuzRenk : p.KartAlt, p.Kenar, p.KenarIsigi, p.Zemin);

    /// <summary>Alt sınıflar kart yüzeyinin üstüne kendi içeriğini çizer.</summary>
    protected virtual void IcerigiCiz(Graphics g, RectangleF alan) { }

    protected virtual void RenkleriUygula() => BackColor = Tema.Renkler.Zemin;

    private static void SayacCiz(Graphics g, int sayi, float sag, float y, float k, Palet p)
    {
        var metin = sayi.ToString();
        var font = YaziTipi.Orta(12 * k);
        var en = Math.Max(24 * k, Cizim.Genislik(g, metin, font) + 14 * k);
        var r = new RectangleF(sag - en, y, en, 23 * k);
        Cizim.Dolgu(g, r, r.Height / 2, sayi > 0 ? p.Metin : p.Iz);
        Cizim.Metin(g, metin, font, sayi > 0 ? p.Zemin : p.SolukMetin, r, StringAlignment.Center);
    }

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
