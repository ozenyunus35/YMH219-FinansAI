using DevExpress.XtraEditors;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Kayıt formu ve soru gibi, cevaplanmadan arkasına geçilemeyen pencerelerin ortak hali. Ana pencerenin üstünü kaplar,
/// arkadaki sayfayı karartarak gösterir ve ortasında bir kart taşır. Esc ile kapanır.
/// </summary>
public abstract class Kaplama : XtraForm
{
    private const int Kenar = 24, BaslikBoyu = 46, Golge = 18;
    private const byte Karartma = 150;

    private readonly HapDugme _x = new("Kapat", "x", DugmeTuru.Soluk) { YalnizSimge = true, Yukseklik = 32, TabStop = false, DialogResult = DialogResult.Cancel };
    private PencereGoruntusu? _arka;
    private bool _yerlesti;

    protected Kaplama(string baslik)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Text = baslik;
        BackColor = Kart.DuzRenk;
        CancelButton = _x;
        if (Baslikli) Controls.Add(_x);
    }

    protected virtual bool Baslikli => true;

    /// <summary>Kartın dışındaki karanlık alana tıklamak kapatır mı. Yazılanlar kaybolmasın diye formlarda kapalıdır.</summary>
    protected virtual bool DisariTiklayincaKapanir => false;

    protected float Olcek => DeviceDpi / 96f;

    /// <summary>Ortadaki kartın penceredeki yeri.</summary>
    protected Rectangle KartAlani { get; private set; }

    /// <summary>Başlığın altında kalan, içeriğin yerleştiği alan.</summary>
    protected Rectangle IcerikAlani
    {
        get
        {
            var (kenar, ust) = ((int)(Kenar * Olcek), (int)((Baslikli ? Kenar + BaslikBoyu : Kenar) * Olcek));
            return new Rectangle(KartAlani.X + kenar, KartAlani.Y + ust, KartAlani.Width - 2 * kenar, KartAlani.Height - ust - kenar);
        }
    }

    /// <summary>İçeriğin, başlık ve kenar boşlukları hariç boyutu (piksel).</summary>
    protected abstract Size IcerikBoyutu();

    protected abstract void IcerigiYerlestir(Rectangle alan);

    /// <summary>Kartın pencerede duracağı yer. Varsayılan ortadır.</summary>
    protected virtual Point KartYeri(Size pencere, Size kart) => new((pencere.Width - kart.Width) / 2, (pencere.Height - kart.Height) / 2);

    /// <summary>İçeriğin boyu değişince kartı yeniden ortalar.</summary>
    public void Boyutla()
    {
        if (!_yerlesti) return;
        var (k, icerik) = (Olcek, IcerikBoyutu());
        var kart = new Size(icerik.Width + (int)(2 * Kenar * k), icerik.Height + (int)((2 * Kenar + (Baslikli ? BaslikBoyu : 0)) * k));
        var pay = (int)(2 * Golge * k);
        if (Owner is null) ClientSize = new Size(kart.Width + pay, kart.Height + pay);
        // Küçültülmüş pencerede uzun form kesilmesin; kaplama gerekirse pencereden büyük olur.
        else if (ClientSize.Height < kart.Height + pay) ClientSize = new Size(ClientSize.Width, kart.Height + pay);
        KartAlani = new Rectangle(KartYeri(ClientSize, kart), kart);
        var x = _x.GetPreferredSize(Size.Empty);
        _x.Bounds = new Rectangle(KartAlani.Right - x.Width - (int)(14 * k), KartAlani.Y + (int)(18 * k), x.Width, x.Height);
        IcerigiYerlestir(IcerikAlani);
        Invalidate();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Katman.AcigiKapat();
        _yerlesti = true;
        if (Owner is { } sahip)
        {
            var alan = sahip.RectangleToScreen(sahip.ClientRectangle);
            _arka = new PencereGoruntusu(sahip, sahip.ClientRectangle, Karartma);
            Bounds = alan;
            Boyutla();
            return;
        }
        Boyutla();
        var ekran = Screen.FromControl(this).WorkingArea;
        Location = new Point(ekran.X + (ekran.Width - Width) / 2, ekran.Y + (ekran.Height - Height) / 2);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var (g, k, p) = (e.Graphics, Olcek, Tema.Renkler);
        if (_arka is null || e.ClipRectangle.Bottom > (Owner?.ClientSize.Height ?? 0)) g.Clear(p.Zemin);
        _arka?.Bas(g, e.ClipRectangle);
        Cizim.Hazirla(g);
        Katman.Yuzey(g, KartAlani, k, p, 20);
        if (Baslikli)
            Cizim.Metin(g, Text, YaziTipi.Baslik(18.5f * k), p.Metin, new RectangleF(KartAlani.X + Kenar * k, KartAlani.Y + 18 * k, KartAlani.Width - (2 * Kenar + 36) * k, 32 * k));
        IcerigiCiz(g);
    }

    protected virtual void IcerigiCiz(Graphics g) { }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (DisariTiklayincaKapanir && !KartAlani.Contains(e.Location)) DialogResult = DialogResult.Cancel;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _arka?.Dispose();
        _arka = null;
        base.Dispose(disposing);
    }
}

/// <summary>Kısa bir bilgi, uyarı ya da evet-hayır sorusu.</summary>
public sealed class SoruPenceresi : Kaplama
{
    private const int En = 372;

    private readonly string _mesaj;
    private readonly string _simge;
    private readonly Color _renk;
    private readonly HapDugme _ana;
    private readonly HapDugme? _vazgec;
    private Rectangle _metinAlani;

    private SoruPenceresi(string baslik, string mesaj, string simge, Color renk, string ana, string? vazgec, bool tehlikeli) : base(baslik)
    {
        (_mesaj, _simge, _renk) = (mesaj, simge, renk);
        _ana = new HapDugme(ana, "", tehlikeli ? DugmeTuru.Tehlikeli : DugmeTuru.Ana) { DialogResult = DialogResult.OK, Yukseklik = 40, YaziBoyu = 14, TabIndex = 1, Name = "btnOnay" };
        Controls.Add(_ana);
        if (vazgec is not null) Controls.Add(_vazgec = new HapDugme(vazgec) { DialogResult = DialogResult.Cancel, Yukseklik = 40, YaziBoyu = 14, TabIndex = 0, Name = "btnVazgec" });
        AccessibleRole = AccessibleRole.Dialog;
        AccessibleDescription = mesaj;
        // Geri alınamayan işlerde Enter'a dalgınlıkla basmak bir şey silmesin.
        ActiveControl = _vazgec ?? _ana;
    }

    public static void Bilgi(Form? sahip, string mesaj, string baslik = "Bilgi") => Ac(sahip, new SoruPenceresi(baslik, mesaj, "info", Tema.Renkler.SolukMetin, "Tamam", null, false));

    public static void Uyari(Form? sahip, string mesaj, string baslik = "Olmadı") => Ac(sahip, new SoruPenceresi(baslik, mesaj, "info", Tema.Renkler.Uyari, "Tamam", null, false));

    public static void Hata(Form? sahip, string mesaj) => Ac(sahip, new SoruPenceresi("Beklenmeyen bir hata oluştu", mesaj, "x", Tema.Renkler.Hata, "Tamam", null, false));

    public static bool Sor(Form? sahip, string soru, string baslik, string evet) =>
        Ac(sahip, new SoruPenceresi(baslik, soru, "info", Tema.Renkler.Uyari, evet, "Vazgeç", true)) == DialogResult.OK;

    private static DialogResult Ac(Form? sahip, SoruPenceresi pencere)
    {
        using (pencere) return pencere.ShowDialog(sahip is { Visible: true, IsDisposed: false } ? sahip : null);
    }

    protected override bool DisariTiklayincaKapanir => true;

    protected override Size IcerikBoyutu()
    {
        using var g = CreateGraphics();
        Cizim.Hazirla(g);
        var k = Olcek;
        return new Size((int)(En * k), (int)(Cizim.Yukseklik(g, _mesaj, YaziTipi.Metin(14 * k), (En - 40) * k) + 24 * k) + (int)(40 * k));
    }

    protected override void IcerigiYerlestir(Rectangle alan)
    {
        var (k, boy) = (Olcek, (int)(40 * Olcek));
        _metinAlani = new Rectangle(alan.X, alan.Y, alan.Width, alan.Height - boy - (int)(20 * k));
        var ana = Math.Max(_ana.GetPreferredSize(Size.Empty).Width, (int)(104 * k));
        _ana.Bounds = new Rectangle(alan.Right - ana, alan.Bottom - boy, ana, boy);
        if (_vazgec is null) return;
        var en = Math.Max(_vazgec.GetPreferredSize(Size.Empty).Width, (int)(104 * k));
        _vazgec.Bounds = new Rectangle(_ana.Left - en - (int)(10 * k), alan.Bottom - boy, en, boy);
    }

    protected override void IcerigiCiz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        Cizim.Nokta(g, Cizim.Seffaf(_renk, 34), _metinAlani.X, _metinAlani.Y, 28 * k);
        Cizim.Simge(g, _simge, _renk, _metinAlani.X + 6 * k, _metinAlani.Y + 6 * k, 16 * k);
        Cizim.Metin(g, _mesaj, YaziTipi.Metin(14 * k), p.SolukMetin, RectangleF.FromLTRB(_metinAlani.X + 40 * k, _metinAlani.Y + 4 * k, _metinAlani.Right, _metinAlani.Bottom + 8 * k), dikey: StringAlignment.Near, cokSatir: true);
    }
}
