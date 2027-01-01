using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Servisler;

namespace FinansAI.Giris;

/// <summary>Uygulamanın açılış penceresi. Giriş, kayıt ve doğrulama formları arasında geçiş yapar.</summary>
public sealed class FrmGiris : XtraForm
{
    private readonly KimlikServisi _kimlik;
    private readonly OrnekVeriServisi _ornek;
    private readonly AyarDosyasi _ayarlar;
    private readonly IServiceProvider _kap;
    private readonly Sahne _sahne = new();
    private readonly HapDugme _temaDugmesi;
    private readonly HazirOluncaGoster _acilis;
    private KimlikKarti? _kart;

    public FrmGiris(KimlikServisi kimlik, OrnekVeriServisi ornek, AyarDosyasi ayarlar, IServiceProvider kap)
    {
        _kap = kap;
        _kimlik = kimlik;
        _ornek = ornek;
        _ayarlar = ayarlar;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        Text = "FinansAI";
        IconOptions.Icon = UygulamaSimgesi.Al();
        _acilis = new HazirOluncaGoster(this, () => _kart is not null);

        _temaDugmesi = Dugmeler.SimgeDugmesi("Temayı değiştir", "sun", (_, _) =>
        {
            Tema.Degistir();
            _ayarlar.Kaydet(_ayarlar.Ayarlar with { Tema = Tema.Aktif });
        }, DugmeTuru.Soluk);
        _temaDugmesi.Name = "btnTema";
        _temaDugmesi.TabIndex = 99;
        _sahne.Controls.Add(_temaDugmesi);
        Controls.Add(_sahne);
        Tema.Degisti += TemaDegisti;
        TemaDegisti(null, EventArgs.Empty);
    }

    /// <summary>Giriş başarılı olunca, bu pencere kapanmadan önce yapılacak iş. Ana pencere burada arkada hazırlanır.</summary>
    public Func<Task> AcilisiHazirla { get; set; } = () => Task.CompletedTask;

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var k = DeviceDpi / 96f;
        var ekran = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size((int)Math.Min(1180 * k, ekran.Width * 0.94f), (int)Math.Min(744 * k, ekran.Height - 40 * k));
        Location = new Point(ekran.X + (ekran.Width - Width) / 2, ekran.Y + (ekran.Height - Height) / 2);
        var boyut = _temaDugmesi.GetPreferredSize(Size.Empty);
        _temaDugmesi.Bounds = new Rectangle(_sahne.Width - boyut.Width - (int)(20 * k), (int)(20 * k), boyut.Width, boyut.Height);

        if (await _kimlik.KullaniciVarMiAsync()) GirisAc();
        else KayitAc(ilkKullanici: true);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await _acilis.Bitti;
        await Isinma.BaslatAsync(this, _kap);
    }

    private void GirisAc() => Goster(new GirisFormu(_kimlik, _ayarlar.Ayarlar.SonKullanici, SonuclandiAsync, () => KayitAc(false)));
    private void KayitAc(bool ilkKullanici) => Goster(new KayitOlFormu(_kimlik, ilkKullanici, SonuclandiAsync, GirisAc));

    private async Task OrnekAcAsync() => await SonuclandiAsync(new GirisSonucu.Basarili(await _ornek.TanitimiAcAsync()));

    private async Task SonuclandiAsync(GirisSonucu sonuc)
    {
        switch (sonuc)
        {
            case GirisSonucu.IkiAdimGerekli:
                Goster(new IkiAdimFormu(_kimlik, SonuclandiAsync, GirisAc));
                break;
            case GirisSonucu.Basarili { Oturum: var oturum }:
                if (!oturum.Tanitim) _ayarlar.Kaydet(_ayarlar.Ayarlar with { SonKullanici = oturum.KullaniciAdi });
                await AcilisiHazirla();
                DialogResult = DialogResult.OK;
                Close();
                break;
        }
    }

    private void Goster(KimlikFormu form)
    {
        var eski = _kart;
        _kart = new KimlikKarti(form, OrnekAcAsync);
        _sahne.Controls.Add(_kart);
        var k = DeviceDpi / 96f;
        var boyut = _kart.GetPreferredSize(Size.Empty);
        _kart.Bounds = new Rectangle(_sahne.Width - boyut.Width - (int)(72 * k), Math.Max(4, (_sahne.Height - boyut.Height) / 2), boyut.Width, boyut.Height);
        _sahne.KartSol = _kart.Left;
        _sahne.Invalidate();
        AcceptButton = _kart.AnaDugme;
        _kart.Hazirla();
        if (eski is null) return;
        _sahne.Controls.Remove(eski);
        // Eski formun düğmesi hâlâ kendi olayını bitiriyor olabilir; bu yüzden hemen değil, sıradaki turda silinir.
        BeginInvoke(eski.Dispose);
    }

    private void TemaDegisti(object? gonderen, EventArgs e) => _temaDugmesi.Simge = Tema.Aktif == TemaTuru.Koyu ? "sun" : "moon";

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= TemaDegisti;
        base.Dispose(disposing);
    }
}
