using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Mask;
using FinansAI.Altyapi;
using FinansAI.Core.Ortak;

namespace FinansAI.Bilesenler;

/// <summary>
/// Ekleme ve düzenleme pencerelerinin ortak iskeleti: alanları alt alta dizer, Kaydet'e basılınca
/// <see cref="KaydetAsync"/> işini yapar, doğrulama hatasını pencerenin içinde gösterir.
/// </summary>
public abstract class KayitPenceresi : XtraForm
{
    protected const int IcGenislik = 380;
    private const int Kenar = 24;

    private readonly LabelControl _hata = new() { AutoSizeMode = LabelAutoSizeMode.None, Visible = false, AccessibleRole = AccessibleRole.Alert };
    private readonly SimpleButton _kaydet;
    private readonly SimpleButton _vazgec;
    private int _y = Kenar;

    protected KayitPenceresi(string baslik, string kaydetMetni = "Kaydet")
    {
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = baslik;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        IconOptions.ShowIcon = false;
        _kaydet = Dugmeler.Ana(kaydetMetni, "check", async (_, _) => await GuvenliKaydetAsync());
        _vazgec = Dugmeler.Yan("Vazgeç", "arrow-left", (_, _) => DialogResult = DialogResult.Cancel);
        _kaydet.Name = "btnKaydet";
        AcceptButton = _kaydet;
        CancelButton = _vazgec;
    }

    protected abstract Task KaydetAsync();

    /// <summary>Bütün alanlar eklendikten sonra çağrılır; hata satırını ve düğmeleri yerleştirir.</summary>
    protected void Tamamla()
    {
        _hata.Bounds = new Rectangle(Kenar, _y, IcGenislik, 38);
        _hata.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _hata.Appearance.ForeColor = Tema.Renkler.Hata;
        _y += 42;
        _kaydet.Location = new Point(Kenar + IcGenislik - _kaydet.Width, _y);
        _vazgec.Location = new Point(_kaydet.Left - _vazgec.Width - 8, _y);
        _kaydet.TabIndex = 90;
        _vazgec.TabIndex = 91;
        Controls.AddRange([_hata, _kaydet, _vazgec]);
        ClientSize = new Size(IcGenislik + Kenar * 2, _y + _kaydet.Height + Kenar - 4);
    }

    protected T Alan<T>(string ad, string etiket, T kutu, int yukseklik = 34) where T : Control
    {
        if (etiket.Length > 0)
        {
            var yazi = new LabelControl { Text = etiket, Location = new Point(Kenar, _y), Tag = kutu };
            yazi.Appearance.ForeColor = Tema.Renkler.SolukMetin;
            Controls.Add(yazi);
            _y += 21;
        }
        kutu.Name = ad;
        kutu.AccessibleName = etiket;
        kutu.TabIndex = Controls.Count;
        if (kutu is BaseEdit duzenleyici) duzenleyici.Properties.AutoHeight = false;
        kutu.Bounds = new Rectangle(Kenar, _y, IcGenislik, yukseklik);
        Controls.Add(kutu);
        _y += yukseklik + 12;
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

    protected TextEdit Tutar(string ad, string etiket, decimal? deger = null)
    {
        var kutu = Alan(ad, etiket, new TextEdit());
        kutu.Properties.MaskSettings.Configure<MaskSettings.Numeric>(m =>
        {
            m.MaskExpression = "n2";
            m.ValueType = typeof(decimal);
        });
        kutu.Properties.UseMaskAsDisplayFormat = true;
        kutu.Properties.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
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
        kutu.Properties.MinValue = enAz;
        kutu.Properties.MaxValue = enCok;
        kutu.EditValue = (decimal)deger;
        return kutu;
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
        kutu.Properties.DataSource = ogeler;
        kutu.Properties.DisplayMember = nameof(ListeOgesi.Ad);
        kutu.Properties.ValueMember = nameof(ListeOgesi.Id);
        kutu.Properties.Columns.Add(new LookUpColumnInfo(nameof(ListeOgesi.Ad)));
        kutu.Properties.ShowHeader = kutu.Properties.ShowFooter = false;
        kutu.Properties.NullText = bosMetin;
        kutu.Properties.DropDownRows = Math.Min(12, Math.Max(3, ogeler.Count));
        kutu.EditValue = secili;
        return kutu;
    }

    protected static decimal TutarOku(BaseEdit kutu, string ad) =>
        kutu.EditValue is null or "" ? throw new DogrulamaHatasi(kutu.Name, $"{ad} yaz.") : Convert.ToDecimal(kutu.EditValue, Bicim.Tr);

    protected static DateOnly TarihOku(DateEdit kutu) =>
        kutu.EditValue is DateTime t ? t.Gun() : throw new DogrulamaHatasi(kutu.Name, "Tarih seç.");

    protected static int NumaraOku(LookUpEdit kutu, string mesaj) => kutu.EditValue as int? ?? throw new DogrulamaHatasi(kutu.Name, mesaj);

    private async Task GuvenliKaydetAsync()
    {
        if (!_kaydet.Enabled) return;
        _hata.Visible = false;
        _kaydet.Enabled = false;
        try
        {
            await KaydetAsync();
            DialogResult = DialogResult.OK;
        }
        catch (FinansHatasi hata)
        {
            _hata.Text = hata.Message;
            _hata.Visible = true;
        }
        catch (Exception hata)
        {
            Guvenli.HatayiGoster(this, hata);
        }
        finally
        {
            if (!IsDisposed) _kaydet.Enabled = true;
        }
    }
}

public sealed record ListeOgesi(int Id, string Ad);
