using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

public enum DugmeTuru
{
    /// <summary>Sayfanın ana işi: krom zemin.</summary>
    Ana,

    /// <summary>Yardımcı iş: ince kenarlı.</summary>
    Yan,

    /// <summary>Süzgeç ve öneri: soluk yazılı.</summary>
    Soluk,

    /// <summary>Silme gibi geri alınamayan iş.</summary>
    Tehlikeli
}

/// <summary>Uygulamanın hap biçimli düğmesi. Klavyeyle ve Enter/Esc ile de çalışır.</summary>
public class HapDugme : CizimKontrolu, IButtonControl
{
    private bool _basili;
    private readonly ToolTip? _ipucu;

    public HapDugme(string metin, string simge = "", DugmeTuru tur = DugmeTuru.Yan, EventHandler? tiklaninca = null)
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        Text = metin;
        AccessibleName = metin;
        Simge = simge;
        Tur = tur;
        if (tiklaninca is not null) Click += tiklaninca;
    }

    public DugmeTuru Tur { get; set; }
    public string Simge { get; set; }

    /// <summary>Metnin sağında açılır liste oku çizer.</summary>
    public bool OkGoster { get; init; }

    /// <summary>Düğmenin sağında küçük kutu içinde gösterilen klavye kısayolu.</summary>
    public string Kisayol { get; init; } = "";

    /// <summary>96 DPI'daki yükseklik.</summary>
    public int Yukseklik { get; init; } = 36;
    public float YaziBoyu { get; init; } = 13.5f;

    /// <summary>Yalnızca simgesi olan yuvarlak düğme. Adı ekran okuyucular için yine verilir.</summary>
    public bool YalnizSimge
    {
        get;
        init
        {
            field = value;
            if (value) (_ipucu = new ToolTip()).SetToolTip(this, AccessibleName);
        }
    }

    public DialogResult DialogResult { get; set; }

    public override Size GetPreferredSize(Size onerilen)
    {
        var k = Olcek;
        var boy = (int)(Yukseklik * k);
        if (YalnizSimge) return new Size(boy, boy);
        var en = Cizim.Genislik(Text, YaziTipi.Orta(YaziBoyu * k)) + 32 * k;
        if (Simge.Length > 0) en += 24 * k;
        if (OkGoster) en += 18 * k;
        en += KisayolEni(k);
        return new Size((int)Math.Ceiling(en), boy);
    }

    public void NotifyDefault(bool varsayilan) { }

    public void PerformClick()
    {
        if (Enabled && Visible) OnClick(EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (DialogResult != DialogResult.None && FindForm() is { } form) form.DialogResult = DialogResult;
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); _basili = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _basili = false; Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Enter or Keys.Space)) return;
        e.Handled = true;
        PerformClick();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        var saydam = Enabled ? 255 : 110;
        Color yazi;
        if (Tur == DugmeTuru.Ana)
        {
            var (ust, alt) = _basili ? (p.AnaAlt, p.AnaAlt) : Uzerinde ? (p.AnaUst, p.AnaUst) : (p.AnaUst, p.AnaAlt);
            Cizim.Yuzey(g, r, r.Height / 2, Cizim.Seffaf(ust, saydam), Cizim.Seffaf(alt, saydam));
            yazi = p.AnaMetin;
        }
        else
        {
            Cizim.Yuzey(g, r, r.Height / 2, p.Girdi, p.Girdi, Uzerinde || Focused ? p.SilikMetin : p.GucluKenar, p.KenarIsigi);
            if (_basili) Cizim.Dolgu(g, r, r.Height / 2, p.SatirSecili);
            yazi = Tur switch { DugmeTuru.Tehlikeli => p.Hata, DugmeTuru.Soluk when !Uzerinde => p.SolukMetin, _ => p.Metin };
        }
        if (Focused && ShowFocusCues)
            using (var yol = Cizim.YuvarlakKose(RectangleF.Inflate(r, -2.5f * k, -2.5f * k), r.Height / 2))
            using (var kalem = new Pen(Cizim.Seffaf(yazi, 130), 1.2f * k)) g.DrawPath(kalem, yol);

        yazi = Cizim.Seffaf(yazi, Enabled ? 255 : 140);
        var simgeBoyu = (YalnizSimge ? 17 : 16) * k;
        if (YalnizSimge)
        {
            Cizim.Simge(g, Simge, yazi, (Width - simgeBoyu) / 2, (Height - simgeBoyu) / 2, simgeBoyu);
            return;
        }
        var font = YaziTipi.Orta(YaziBoyu * k);
        var ekler = (Simge.Length > 0 ? 24 * k : 0) + (OkGoster ? 18 * k : 0) + KisayolEni(k);
        var metinEni = Math.Min(Cizim.Genislik(g, Text, font), Width - 20 * k - ekler);
        var toplam = metinEni + ekler;
        var x = (Width - toplam) / 2;
        if (Simge.Length > 0)
        {
            Cizim.Simge(g, Simge, yazi, x, (Height - simgeBoyu) / 2, simgeBoyu);
            x += 24 * k;
        }
        Cizim.Metin(g, Text, font, yazi, new RectangleF(x, 0, metinEni + 4 * k, Height));
        if (Kisayol.Length > 0)
        {
            var kutu = new RectangleF(x + metinEni + 10 * k, Height / 2f - 9.5f * k, KisayolEni(k) - 12 * k, 19 * k);
            using (var yol = Cizim.YuvarlakKose(kutu, 5 * k))
            using (var kalem = new Pen(p.GucluKenar)) g.DrawPath(kalem, yol);
            Cizim.Metin(g, Kisayol, YaziTipi.Orta(11 * k), p.SilikMetin, kutu, StringAlignment.Center);
        }
        if (OkGoster) AsagiOk(g, Cizim.Seffaf(p.SilikMetin, saydam), x + metinEni + 9 * k, Height / 2f, k);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ipucu?.Dispose();
        base.Dispose(disposing);
    }

    private float KisayolEni(float k) => Kisayol.Length == 0 ? 0 : Cizim.Genislik(Kisayol, YaziTipi.Orta(11 * k)) + 24 * k;

    internal static void AsagiOk(Graphics g, Color renk, float x, float ortaY, float k)
    {
        using var kalem = new Pen(renk, 1.5f * k);
        g.DrawLines(kalem, [new PointF(x, ortaY - 2 * k), new PointF(x + 4 * k, ortaY + 2 * k), new PointF(x + 8 * k, ortaY - 2 * k)]);
    }
}

/// <summary>Sık kullanılan düğme kalıpları.</summary>
internal static class Dugmeler
{
    public static HapDugme Ana(string metin, string simge, EventHandler tiklaninca) => new(metin, simge, DugmeTuru.Ana, tiklaninca);
    public static HapDugme Yan(string metin, string simge, EventHandler tiklaninca) => new(metin, simge, DugmeTuru.Yan, tiklaninca);
    public static HapDugme Soluk(string metin, string simge, EventHandler tiklaninca) => new(metin, simge, DugmeTuru.Soluk, tiklaninca);
    public static HapDugme Tehlikeli(string metin, string simge, EventHandler tiklaninca) => new(metin, simge, DugmeTuru.Tehlikeli, tiklaninca);
    public static HapDugme SimgeDugmesi(string ad, string simge, EventHandler tiklaninca, DugmeTuru tur = DugmeTuru.Yan) => new(ad, simge, tur, tiklaninca) { YalnizSimge = true };
}
