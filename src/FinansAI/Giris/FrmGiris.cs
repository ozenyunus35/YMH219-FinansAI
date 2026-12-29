using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;
using FinansAI.Core.Servisler;

namespace FinansAI.Giris;

/// <summary>Uygulamanın açılış penceresi. Giriş, kayıt ve doğrulama panelleri arasında geçiş yapar.</summary>
public sealed class FrmGiris : XtraForm
{
    private const int MarkaGenisligi = 460;

    private readonly KimlikServisi _kimlik;
    private readonly OrnekVeriServisi _ornek;
    private readonly AyarDosyasi _ayarlar;
    private readonly PanelControl _sag;
    private readonly SimpleButton _temaDugmesi;
    private KimlikPaneli? _panel;

    public FrmGiris(KimlikServisi kimlik, OrnekVeriServisi ornek, AyarDosyasi ayarlar)
    {
        _kimlik = kimlik;
        _ornek = ornek;
        _ayarlar = ayarlar;

        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(980, 650);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "FinansAI";
        IconOptions.SvgImage = SimgeDeposu.Al("wallet", Tema.Renkler.Vurgu);

        _temaDugmesi = new SimpleButton
        {
            Name = "btnTema",
            Size = new Size(38, 38),
            PaintStyle = PaintStyles.Light,
            ToolTip = "Açık / koyu tema",
            AccessibleName = "Temayı değiştir",
            TabIndex = 99
        };
        _temaDugmesi.ImageOptions.Location = ImageLocation.MiddleCenter;
        _temaDugmesi.ImageOptions.SvgImageSize = new Size(20, 20);
        _temaDugmesi.Click += (_, _) =>
        {
            Tema.Degistir();
            _ayarlar.Kaydet(_ayarlar.Ayarlar with { Tema = Tema.Aktif });
        };

        _sag = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        _sag.Controls.Add(_temaDugmesi);
        Controls.Add(_sag);
        Controls.Add(new MarkaPaneli { Dock = DockStyle.Left, Width = MarkaGenisligi });

        Tema.Degisti += TemaDegisti;
        TemaDegisti(null, EventArgs.Empty);
        _sag.Resize += (_, _) => _temaDugmesi.Location = new Point(_sag.ClientSize.Width - _temaDugmesi.Width - 14, 14);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (await _kimlik.KullaniciVarMiAsync()) GirisAc();
        else KayitAc(ilkKullanici: true);
    }

    private void GirisAc() => PaneliGoster(new GirisPaneli(_kimlik, _ayarlar.Ayarlar.SonKullanici, Sonuclandi, OrnekAcAsync, () => KayitAc(false)));
    private void KayitAc(bool ilkKullanici) => PaneliGoster(new KayitPaneli(_kimlik, ilkKullanici, Sonuclandi, OrnekAcAsync, GirisAc));

    private async Task OrnekAcAsync() => Sonuclandi(new GirisSonucu.Basarili(await _ornek.TanitimiAcAsync()));

    private void Sonuclandi(GirisSonucu sonuc)
    {
        switch (sonuc)
        {
            case GirisSonucu.IkiAdimGerekli:
                PaneliGoster(new IkiAdimPaneli(_kimlik, Sonuclandi, OrnekAcAsync, GirisAc));
                break;
            case GirisSonucu.Basarili { Oturum: var oturum }:
                if (!oturum.Tanitim) _ayarlar.Kaydet(_ayarlar.Ayarlar with { SonKullanici = oturum.KullaniciAdi });
                DialogResult = DialogResult.OK;
                Close();
                break;
        }
    }

    private void PaneliGoster(KimlikPaneli yeni)
    {
        var eski = _panel;
        _panel = yeni;
        if (DeviceDpi != 96) yeni.Scale(new SizeF(DeviceDpi / 96f, DeviceDpi / 96f));
        yeni.Location = new Point((_sag.ClientSize.Width - yeni.Width) / 2, Math.Max(0, (_sag.ClientSize.Height - yeni.Height) / 2));
        _sag.Controls.Add(yeni);
        AcceptButton = yeni.AnaDugme;
        yeni.Hazirla();
        if (eski is null) return;
        _sag.Controls.Remove(eski);
        // Eski panelin düğmesi hâlâ kendi olayını bitiriyor olabilir; bu yüzden hemen değil, sıradaki turda silinir.
        BeginInvoke(eski.Dispose);
    }

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
        _temaDugmesi.ImageOptions.SvgImage = SimgeDeposu.Al(Tema.Aktif == TemaTuru.Koyu ? "sun" : "moon", Tema.Renkler.SolukMetin);
        _sag.Appearance.BackColor = Tema.Renkler.Yuzey;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}
