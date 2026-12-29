using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;
using FinansAI.Core.Ortak;

namespace FinansAI.Giris;

/// <summary>
/// Giriş, kayıt ve doğrulama panellerinin ortak iskeleti: alanları yerleştirir, düğmeye basılınca
/// işlemi başlatır, hatayı gösterir. Alt sınıflar yalnızca kendi alanlarını ve işini tanımlar.
/// </summary>
internal abstract class KimlikPaneli : XtraUserControl
{
    protected const int IcGenislik = 360;

    private readonly LabelControl _hata;
    private readonly List<(LabelControl Etiket, bool Soluk)> _etiketler = [];
    private SimpleButton? _ornek;
    private int _y;

    protected KimlikPaneli(string baslik, string aciklama)
    {
        Width = IcGenislik;
        Etiket(baslik, "Segoe UI Semibold", 19, false, 38);
        _y += 2;
        AciklamaEtiketi = Etiket(aciklama, "Segoe UI", 10, true, 22);
        _y += 16;

        _hata = new LabelControl
        {
            Name = "lblHata",
            AutoSizeMode = LabelAutoSizeMode.None,
            Visible = false,
            ImageAlignToText = ImageAlignToText.LeftCenter,
            IndentBetweenImageAndText = 8,
            AccessibleRole = AccessibleRole.Alert
        };
        _hata.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _hata.ImageOptions.SvgImageSize = new Size(18, 18);
        Controls.Add(_hata);

        Tema.Degisti += TemaDegisti;
    }

    /// <summary>Panelin ana düğmesi. Enter tuşu da bunu çalıştırır.</summary>
    public SimpleButton AnaDugme { get; private set; } = null!;

    protected LabelControl AciklamaEtiketi { get; }

    /// <summary>Panel açılınca imlecin duracağı alan.</summary>
    protected abstract Control IlkAlan { get; }

    /// <summary>Ana düğmeye basılınca yapılacak iş.</summary>
    protected abstract Task CalistirAsync();

    /// <summary>Panel her gösterildiğinde çağrılır; alanları temizler.</summary>
    public virtual void Hazirla()
    {
        HatayiGizle();
        IlkAlan.Select();
    }

    protected ButtonEdit Alan(string ad, string etiket, string ipucu, bool parola = false)
    {
        Etiket(etiket, "Segoe UI", 9.5f, false, 22);
        var kutu = new ButtonEdit { Name = ad, Bounds = new Rectangle(0, _y, IcGenislik, 38), TabIndex = Controls.Count, AccessibleName = etiket };
        kutu.Properties.AutoHeight = false;
        kutu.Height = 38;
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.Appearance.Font = new Font("Segoe UI", 10.5f);
        kutu.Properties.Buttons.Clear();
        kutu.EditValueChanged += (_, _) => HatayiGizle();
        if (parola) ParolaKutusuYap(kutu);
        Controls.Add(kutu);
        _y += 38 + 12;
        return kutu;
    }

    protected void Yerlestir(Control kontrol, int yukseklik, int bosluk = 12)
    {
        kontrol.Bounds = new Rectangle(0, _y, IcGenislik, yukseklik);
        Controls.Add(kontrol);
        _y += yukseklik + bosluk;
    }

    /// <summary>Hata satırını, ana düğmeyi ve altındaki bağlantıları ekleyip paneli tamamlar.</summary>
    protected void Tamamla(string dugmeMetni, Func<Task> ornekHesapAc, params (string Metin, Action Tiklaninca)[] baglantilar)
    {
        _hata.Bounds = new Rectangle(0, _y - 4, IcGenislik, 40);
        _y += 40;

        AnaDugme = new SimpleButton { Name = "btnAna", Text = dugmeMetni, Bounds = new Rectangle(0, _y, IcGenislik, 42), TabIndex = 90 };
        AnaDugme.Appearance.Font = new Font("Segoe UI Semibold", 10.5f);
        AnaDugme.Appearance.ForeColor = Color.White;
        AnaDugme.Click += async (_, _) => await GuvenliCalistirAsync(CalistirAsync);
        Controls.Add(AnaDugme);
        _y += 42 + 10;

        _ornek = new SimpleButton { Name = "btnOrnek", Text = "Örnek hesapla gez", Bounds = new Rectangle(0, _y, IcGenislik, 38), TabIndex = 91 };
        _ornek.ToolTip = "Uydurma verilerle dolu bir hesap açar. Kendi verine karışmaz.";
        _ornek.Click += async (_, _) => await GuvenliCalistirAsync(ornekHesapAc);
        Controls.Add(_ornek);
        _y += 38 + 14;

        foreach (var (metin, tiklaninca) in baglantilar)
        {
            var baglanti = new HyperlinkLabelControl
            {
                Text = metin,
                AutoSizeMode = LabelAutoSizeMode.None,
                Bounds = new Rectangle(0, _y, IcGenislik, 24),
                TabStop = true,
                TabIndex = 92
            };
            baglanti.Appearance.Font = new Font("Segoe UI", 10f);
            baglanti.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            baglanti.Click += (_, _) => tiklaninca();
            Controls.Add(baglanti);
            _y += 28;
        }
        Height = _y;
        RenkleriUygula();
    }

    protected void HataGoster(string mesaj)
    {
        _hata.Text = mesaj;
        _hata.Visible = true;
    }

    private void HatayiGizle() => _hata.Visible = false;

    /// <summary>İş sürerken paneli kilitler. Beklenen hataları panelde gösterir, beklenmeyenleri üst katmana bırakır.</summary>
    private async Task GuvenliCalistirAsync(Func<Task> isler)
    {
        if (!AnaDugme.Enabled) return;
        HatayiGizle();
        var metin = AnaDugme.Text;
        AnaDugme.Enabled = _ornek!.Enabled = false;
        AnaDugme.Text = "Lütfen bekleyin...";
        try
        {
            await isler();
        }
        catch (FinansHatasi hata)
        {
            HataGoster(hata.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                AnaDugme.Text = metin;
                AnaDugme.Enabled = _ornek.Enabled = true;
            }
        }
    }

    private static void ParolaKutusuYap(ButtonEdit kutu)
    {
        kutu.Properties.UseSystemPasswordChar = true;
        var goz = new EditorButton(ButtonPredefines.Glyph) { ToolTip = "Parolayı göster" };
        goz.ImageOptions.SvgImageSize = new Size(18, 18);
        kutu.Properties.Buttons.Add(goz);
        Boya();
        kutu.ButtonClick += (_, _) =>
        {
            kutu.Properties.UseSystemPasswordChar = !kutu.Properties.UseSystemPasswordChar;
            goz.ToolTip = kutu.Properties.UseSystemPasswordChar ? "Parolayı göster" : "Parolayı gizle";
            Boya();
        };
        Tema.Degisti += TemaDegisince;
        kutu.Disposed += (_, _) => Tema.Degisti -= TemaDegisince;

        void TemaDegisince(object? gonderen, EventArgs e) => Boya();
        void Boya() => goz.ImageOptions.SvgImage =
            SimgeDeposu.Al(kutu.Properties.UseSystemPasswordChar ? "eye" : "eye-off", Tema.Renkler.SolukMetin);
    }

    private LabelControl Etiket(string metin, string yazi, float boyut, bool soluk, int yukseklik)
    {
        var etiket = new LabelControl
        {
            Text = metin,
            AutoSizeMode = LabelAutoSizeMode.None,
            Bounds = new Rectangle(0, _y, IcGenislik, yukseklik)
        };
        etiket.Appearance.Font = new Font(yazi, boyut);
        etiket.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        etiket.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        Controls.Add(etiket);
        _etiketler.Add((etiket, soluk));
        _y += yukseklik;
        return etiket;
    }

    private void TemaDegisti(object? gonderen, EventArgs e) => RenkleriUygula();

    private void RenkleriUygula()
    {
        BackColor = Tema.Renkler.Yuzey;
        foreach (var (etiket, soluk) in _etiketler)
            etiket.Appearance.ForeColor = soluk ? Tema.Renkler.SolukMetin : Tema.Renkler.Metin;
        _hata.Appearance.ForeColor = Tema.Renkler.Hata;
        AnaDugme.Appearance.BackColor = Tema.Renkler.AnaDugme;
        _hata.ImageOptions.SvgImage = SimgeDeposu.Al("circle-alert", Tema.Renkler.Hata);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}
