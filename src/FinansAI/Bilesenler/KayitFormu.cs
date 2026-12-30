using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Mask;
using FinansAI.Altyapi;
using FinansAI.Core.Ortak;

namespace FinansAI.Bilesenler;

public sealed record ListeOgesi(int Id, string Ad);

/// <summary>
/// Ekleme ve düzenleme formlarının ortak iskeleti: alanları alt alta dizer, Kaydet'e basılınca
/// <see cref="KaydetAsync"/> işini yapar, doğrulama hatasını formun içinde gösterir.
/// Aynı form hem pencerede hem de sayfanın sağındaki kartta çalışır.
/// </summary>
public abstract class KayitFormu : UserControl
{
    private const int KutuBoyu = 40;

    private readonly List<(Control? Etiket, Control Kutu, int Boy)> _alanlar = [];
    private readonly LabelControl _hata = new() { Name = "lblHata", AutoSizeMode = LabelAutoSizeMode.None, AccessibleRole = AccessibleRole.Alert };
    private readonly List<LabelControl> _etiketler = [];
    private readonly HashSet<Control> _gizliler = [];
    private readonly Dictionary<Control, Control> _yanindaki = [];
    private HapDugme? _kaydet;
    private HapDugme[] _yanDugmeler = [];

    protected KayitFormu()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Transparent;
        Tema.Degisti += TemaDegisti;
    }

    /// <summary>Kayıt başarıyla bitince.</summary>
    public event EventHandler? Kaydedildi;

    public HapDugme KaydetDugmesi => _kaydet ?? throw new InvalidOperationException("Form Tamamla() ile bitirilmemiş.");

    protected abstract Task KaydetAsync();

    /// <summary>Pencere kaydetmeden kapatılırken sorulur; kullanıcının geri dönüşü olmayan bir kaybı varsa false döner.</summary>
    public virtual bool KapatilabilirMi() => true;

    /// <summary>Sayfanın içindeki formda da Enter kaydeder. Pencerelerde bunu pencerenin varsayılan düğmesi yapar.</summary>
    protected override bool ProcessDialogKey(Keys tus)
    {
        if (tus != Keys.Enter || _kaydet is null || FindForm()?.AcceptButton is not null) return base.ProcessDialogKey(tus);
        _kaydet.PerformClick();
        return true;
    }

    /// <summary>İş sürerken ana düğmede görünen yazı.</summary>
    protected virtual string BekleMetni => "Kaydediliyor...";

    /// <summary>Düğme dışından başlatılan bir işi (örnek hesap açmak gibi) aynı kilit ve hata gösterimiyle çalıştırır.</summary>
    public Task CalistirAsync(Func<Task> isler) => GuvenliCalistirAsync(isler);

    protected void HataGoster(string mesaj) => _hata.Text = mesaj;

    /// <summary>Bütün alanlar eklendikten sonra çağrılır; hata satırını ve düğmeleri yerleştirir.</summary>
    protected void Tamamla(string kaydetMetni = "Kaydet", params HapDugme[] yanDugmeler)
    {
        _hata.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _hata.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        _hata.BackColor = Color.Transparent;
        _kaydet = new HapDugme(kaydetMetni, "", DugmeTuru.Ana, async (_, _) => await GuvenliKaydetAsync()) { Name = "btnKaydet", Yukseklik = 42, YaziBoyu = 14, TabIndex = 90 };
        _yanDugmeler = yanDugmeler;
        Controls.Add(_hata);
        Controls.Add(_kaydet);
        Controls.AddRange(yanDugmeler);
        Boya();
    }

    public override Size GetPreferredSize(Size onerilen)
    {
        var k = DeviceDpi / 96f;
        return new Size(onerilen.Width, (int)((_alanlar.Where(a => !_gizliler.Contains(a.Kutu) && !_yanindaki.ContainsValue(a.Kutu)).Sum(AlanBoyu) + 26 + 42) * k));
    }

    /// <summary>Bir alanı etiketiyle birlikte gizler ya da gösterir.</summary>
    protected void Goster(Control kutu, bool gorunur)
    {
        var alan = _alanlar.First(a => a.Kutu == kutu);
        if (gorunur) _gizliler.Remove(kutu);
        else _gizliler.Add(kutu);
        kutu.Visible = gorunur;
        if (alan.Etiket is not null) alan.Etiket.Visible = gorunur;
        PerformLayout();
    }

    /// <summary>İki kısa alanı aynı satıra koyar. Sağdaki gizliyse soldaki satırı kaplar.</summary>
    protected void YanYana(Control sol, Control sag) => _yanindaki[sol] = sag;

    protected bool Gorunur(Control kutu) => !_gizliler.Contains(kutu);

    protected void EtiketYaz(Control kutu, string metin)
    {
        if (_alanlar.First(a => a.Kutu == kutu).Etiket is LabelControl etiket) etiket.Text = metin;
        kutu.AccessibleName = metin;
    }

    protected T Alan<T>(string ad, string etiket, T kutu, int yukseklik = KutuBoyu) where T : Control
    {
        LabelControl? yazi = null;
        if (etiket.Length > 0)
        {
            yazi = new LabelControl { Text = etiket, AutoSizeMode = LabelAutoSizeMode.None, BackColor = Color.Transparent };
            Controls.Add(yazi);
            _etiketler.Add(yazi);
        }
        kutu.Name = ad;
        kutu.AccessibleName = etiket;
        kutu.TabIndex = _alanlar.Count;
        if (kutu is BaseEdit duzenleyici)
        {
            // Kutunun yuvarlak çerçevesini form kendisi çizer; DevExpress kutusu onun içinde kenarsız durur.
            duzenleyici.Properties.AutoHeight = false;
            duzenleyici.Properties.BorderStyle = BorderStyles.NoBorder;
            duzenleyici.EditValueChanged += (_, _) => HatayiGizle();
            duzenleyici.Enter += (_, _) => Invalidate();
            duzenleyici.Leave += (_, _) => Invalidate();
        }
        Controls.Add(kutu);
        _alanlar.Add((yazi, kutu, yukseklik));
        return kutu;
    }

    protected TextEdit Metin(string ad, string etiket, string? deger = null, string ipucu = "", int enFazla = 0)
    {
        var kutu = Alan(ad, etiket, new TextEdit());
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.MaxLength = enFazla;
        kutu.Text = deger ?? "";
        return kutu;
    }

    /// <summary>İçeriği gizli, göz düğmesiyle açılabilen parola kutusu.</summary>
    protected ButtonEdit Parola(string ad, string etiket, string ipucu = "")
    {
        var kutu = Alan(ad, etiket, new ButtonEdit());
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.MaxLength = 128;
        kutu.Properties.UseSystemPasswordChar = true;
        kutu.Properties.Buttons.Clear();
        var goz = new EditorButton(ButtonPredefines.Glyph) { ToolTip = "Parolayı göster" };
        goz.ImageOptions.SvgImageSize = new Size(17, 17);
        kutu.Properties.Buttons.Add(goz);
        GozuBoya(null, EventArgs.Empty);
        kutu.ButtonClick += (_, _) =>
        {
            kutu.Properties.UseSystemPasswordChar = !kutu.Properties.UseSystemPasswordChar;
            goz.ToolTip = kutu.Properties.UseSystemPasswordChar ? "Parolayı göster" : "Parolayı gizle";
            GozuBoya(null, EventArgs.Empty);
        };
        Tema.Degisti += GozuBoya;
        kutu.Disposed += (_, _) => Tema.Degisti -= GozuBoya;
        return kutu;

        void GozuBoya(object? gonderen, EventArgs e) => goz.ImageOptions.SvgImage =
            SimgeDeposu.Al(kutu.Properties.UseSystemPasswordChar ? "eye" : "eye-off", Tema.Renkler.SolukMetin);
    }

    protected TextEdit Tutar(string ad, string etiket, decimal? deger = null)
    {
        var kutu = Alan(ad, etiket, new TextEdit());
        kutu.Properties.MaskSettings.Configure<MaskSettings.Numeric>(m =>
        {
            m.MaskExpression = "n2";
            m.ValueType = typeof(decimal);
        });
        kutu.Properties.UseMaskAsDisplayFormat = true;
        kutu.EditValue = deger;
        return kutu;
    }

    protected DateEdit Tarih(string ad, string etiket, DateOnly? deger, bool bosOlabilir = false)
    {
        var kutu = Alan(ad, etiket, new DateEdit());
        kutu.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        kutu.Properties.DisplayFormat.FormatString = "d MMMM yyyy";
        kutu.Properties.AllowNullInput = bosOlabilir ? DefaultBoolean.True : DefaultBoolean.False;
        kutu.Properties.NullText = bosOlabilir ? "Belirtilmedi" : "";
        kutu.EditValue = deger?.Zaman();
        return kutu;
    }

    protected SpinEdit Sayi(string ad, string etiket, int deger, int enAz, int enCok)
    {
        var kutu = Alan(ad, etiket, new SpinEdit());
        kutu.Properties.IsFloatValue = false;
        kutu.Properties.Appearance.TextOptions.HAlignment = HorzAlignment.Near;
        kutu.Properties.MinValue = enAz;
        kutu.Properties.MaxValue = enCok;
        kutu.EditValue = (decimal)deger;
        return kutu;
    }

    /// <summary>Formun başında, bütün genişliği kaplayan seçim çubuğu (Gider / Gelir / Transfer gibi).</summary>
    protected Segment SecimCubugu(string ad, int secili, params string[] secenekler)
    {
        var cubuk = new Segment(secenekler) { Yayilsin = true, SeciliIndeks = secili };
        return Alan(ad, "", cubuk, 38);
    }

    /// <summary>Sabit seçenekler (enum gibi).</summary>
    protected ImageComboBoxEdit Secim<T>(string ad, string etiket, T secili, params (string Metin, T Deger)[] secenekler) where T : notnull
    {
        var kutu = Alan(ad, etiket, new ImageComboBoxEdit());
        foreach (var (metin, deger) in secenekler) kutu.Properties.Items.Add(new ImageComboBoxItem(metin, deger, -1));
        kutu.EditValue = secili;
        return kutu;
    }

    /// <summary>Veritabanından gelen liste. Seçilen öğenin numarası EditValue'dadır.</summary>
    protected LookUpEdit Liste(string ad, string etiket, IReadOnlyCollection<ListeOgesi> ogeler, int? secili, string bosMetin = "Seç")
    {
        var kutu = Alan(ad, etiket, new LookUpEdit());
        kutu.Properties.DisplayMember = nameof(ListeOgesi.Ad);
        kutu.Properties.ValueMember = nameof(ListeOgesi.Id);
        kutu.Properties.Columns.Add(new LookUpColumnInfo(nameof(ListeOgesi.Ad)));
        kutu.Properties.ShowHeader = kutu.Properties.ShowFooter = false;
        kutu.Properties.NullText = bosMetin;
        ListeyiDoldur(kutu, ogeler, secili);
        return kutu;
    }

    protected static void ListeyiDoldur(LookUpEdit kutu, IReadOnlyCollection<ListeOgesi> ogeler, int? secili)
    {
        kutu.Properties.DataSource = ogeler;
        kutu.Properties.DropDownRows = Math.Min(12, Math.Max(3, ogeler.Count));
        kutu.EditValue = secili;
    }

    protected static decimal TutarOku(BaseEdit kutu, string ad) =>
        kutu.EditValue is null or "" ? throw new DogrulamaHatasi(kutu.Name, $"{ad} yaz.") : Convert.ToDecimal(kutu.EditValue, Bicim.Tr);

    protected static DateOnly TarihOku(DateEdit kutu) =>
        kutu.EditValue is DateTime t ? t.Gun() : throw new DogrulamaHatasi(kutu.Name, "Tarih seç.");

    protected static int NumaraOku(LookUpEdit kutu, string mesaj) => kutu.EditValue as int? ?? throw new DogrulamaHatasi(kutu.Name, mesaj);

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_kaydet is null || Width == 0) return;
        var k = DeviceDpi / 96f;
        var y = 0f;
        foreach (var alan in _alanlar)
        {
            if (_gizliler.Contains(alan.Kutu) || _yanindaki.ContainsValue(alan.Kutu)) continue;
            if (_yanindaki.TryGetValue(alan.Kutu, out var sag) && !_gizliler.Contains(sag))
            {
                var en = (Width - 12 * k) / 2;
                Yerlestir(alan, 0, y, en, k);
                Yerlestir(_alanlar.First(a => a.Kutu == sag), en + 12 * k, y, en, k);
            }
            else Yerlestir(alan, 0, y, Width, k);
            y += AlanBoyu(alan) * k;
        }
        _hata.Bounds = Rectangle.Round(new RectangleF(1 * k, y - 8 * k, Width - 2 * k, 34 * k));
        y += 26 * k;
        var x = Width;
        foreach (var dugme in _yanDugmeler)
        {
            if (!dugme.Visible && Visible) continue;
            var boyut = dugme.GetPreferredSize(Size.Empty);
            x -= boyut.Width;
            dugme.Bounds = new Rectangle(x, (int)(y + (42 * k - boyut.Height) / 2), boyut.Width, boyut.Height);
            x -= (int)(8 * k);
        }
        _kaydet.Bounds = new Rectangle(0, (int)y, x, (int)(42 * k));
    }

    private static void Yerlestir((Control? Etiket, Control Kutu, int Boy) alan, float x, float y, float en, float k)
    {
        if (alan.Etiket is { } etiket)
        {
            etiket.Bounds = Rectangle.Round(new RectangleF(x + 1 * k, y, en - 2 * k, 18 * k));
            y += 22 * k;
        }
        var kutu = new RectangleF(x, y, en, alan.Boy * k);
        alan.Kutu.Bounds = Rectangle.Round(alan.Kutu is BaseEdit ? RectangleF.FromLTRB(kutu.X + 11 * k, kutu.Y + 5 * k, kutu.Right - 7 * k, kutu.Bottom - 5 * k) : kutu);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var (g, k, p) = (e.Graphics, DeviceDpi / 96f, Tema.Renkler);
        Cizim.Hazirla(g);
        foreach (var (_, kutu, boy) in _alanlar)
        {
            if (kutu is not BaseEdit || _gizliler.Contains(kutu)) continue;
            var r = new RectangleF(kutu.Left - 11 * k + 0.5f, kutu.Top - 5 * k + 0.5f, kutu.Width + 18 * k - 1, boy * k - 1);
            Cizim.Yuzey(g, r, 12 * k, p.Girdi, p.Girdi, kutu.ContainsFocus ? p.SolukMetin : p.GucluKenar);
        }
    }

    private static int AlanBoyu((Control? Etiket, Control Kutu, int Boy) a) => a.Boy + (a.Etiket is null ? 0 : 22) + 13;

    private void HatayiGizle() => _hata.Text = "";

    private Task GuvenliKaydetAsync() => GuvenliCalistirAsync(async () =>
    {
        await KaydetAsync();
        if (_hata.Text.Length == 0) Kaydedildi?.Invoke(this, EventArgs.Empty);
    });

    private async Task GuvenliCalistirAsync(Func<Task> isler)
    {
        if (!KaydetDugmesi.Enabled) return;
        HatayiGizle();
        var metin = KaydetDugmesi.Text;
        KaydetDugmesi.Enabled = false;
        KaydetDugmesi.Text = BekleMetni;
        try
        {
            await isler();
        }
        catch (FinansHatasi hata)
        {
            HataGoster(hata.Message);
        }
        catch (Exception hata)
        {
            Guvenli.HatayiGoster(FindForm(), hata);
        }
        finally
        {
            if (!IsDisposed)
            {
                KaydetDugmesi.Text = metin;
                KaydetDugmesi.Enabled = true;
            }
        }
    }

    private void TemaDegisti(object? gonderen, EventArgs e) => Boya();

    private void Boya()
    {
        foreach (var etiket in _etiketler) etiket.Appearance.ForeColor = Tema.Renkler.SolukMetin;
        _hata.Appearance.ForeColor = Tema.Renkler.Hata;
        foreach (var kutu in _alanlar.Select(a => a.Kutu).OfType<BaseEdit>())
        {
            kutu.BackColor = Tema.Renkler.Girdi;
            kutu.ForeColor = Tema.Renkler.Metin;
        }
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}

/// <summary>Bir <see cref="KayitFormu"/> gösteren küçük pencere. Esc ile kapanır, Enter ile kaydeder.</summary>
public sealed class KayitPenceresi : XtraForm
{
    private const int Kenar = 24;

    private readonly KayitFormu _form;
    private readonly HapDugme _kapat = new("Vazgeç") { DialogResult = DialogResult.Cancel, Size = Size.Empty, TabStop = false };

    public KayitPenceresi(string baslik, KayitFormu form)
    {
        _form = form;
        AutoScaleMode = AutoScaleMode.None;
        Text = baslik;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        IconOptions.ShowIcon = false;
        BackColor = Kart.DuzRenk;
        Controls.Add(form);
        Controls.Add(_kapat);
        AcceptButton = form.KaydetDugmesi;
        CancelButton = _kapat;
        form.Kaydedildi += (_, _) => DialogResult = DialogResult.OK;
        Boyutla();
    }

    protected override void OnLoad(EventArgs e)
    {
        Boyutla();
        base.OnLoad(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (DialogResult != DialogResult.OK && e.CloseReason == CloseReason.UserClosing && !_form.KapatilabilirMi())
        {
            DialogResult = DialogResult.None;
            e.Cancel = true;
        }
    }

    /// <summary>Formun alanları değişince pencereyi içeriğine göre yeniden boyutlar.</summary>
    public void Boyutla()
    {
        var k = DeviceDpi / 96f;
        var en = (int)(392 * k);
        var boy = _form.GetPreferredSize(new Size(en, 0)).Height;
        _form.Bounds = new Rectangle((int)(Kenar * k), (int)(Kenar * k), en, boy);
        ClientSize = new Size(en + (int)(2 * Kenar * k), boy + (int)(2 * Kenar * k));
    }
}
