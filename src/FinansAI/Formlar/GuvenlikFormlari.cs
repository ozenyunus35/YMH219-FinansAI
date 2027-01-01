using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraPrinting.BarCode;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Giris;

namespace FinansAI.Formlar;

/// <summary>Giriş parolasını değiştirme.</summary>
public sealed class ParolaFormu : KayitFormu
{
    private readonly KimlikServisi _kimlik;
    private readonly ButtonEdit _eski;
    private readonly ButtonEdit _yeni;
    private readonly ButtonEdit _tekrar;

    public ParolaFormu(KimlikServisi kimlik)
    {
        _kimlik = kimlik;
        _eski = Parola("txtEski", "Şu anki parolan");
        _yeni = Parola("txtYeni", "Yeni parola", $"En az {ParolaKurallari.EnAzUzunluk} karakter");
        var guc = Alan("guc", "", new ParolaGucuCubugu(), 14);
        _yeni.EditValueChanged += (_, _) => guc.Goster(_yeni.Text);
        _tekrar = Parola("txtTekrar", "Yeni parola (tekrar)");
        Tamamla("Parolayı değiştir");
    }

    protected override Task KaydetAsync() =>
        _yeni.Text == _tekrar.Text ? _kimlik.ParolaDegistirAsync(_eski.Text, _yeni.Text) : throw new DogrulamaHatasi("Parola", "Yeni parolalar birbirinden farklı.");
}

/// <summary>Önemli bir işten önce parola isteyen form.</summary>
public sealed class ParolaOnayFormu : KayitFormu
{
    private readonly Func<string, Task> _isler;
    private readonly ButtonEdit _parola;
    private readonly ButtonEdit? _tekrar;

    /// <param name="isler">Yazılan parolayla yapılacak iş.</param>
    /// <param name="yeniParola">Yeni bir parola belirleniyorsa iki kez yazdırılır.</param>
    public ParolaOnayFormu(string etiket, string dugme, Func<string, Task> isler, bool yeniParola = false)
    {
        _isler = isler;
        _parola = Parola("txtParola", etiket);
        if (yeniParola) _tekrar = Parola("txtTekrar", "Aynı parola (tekrar)");
        Tamamla(dugme);
    }

    protected override string BekleMetni => "Lütfen bekle...";

    protected override Task KaydetAsync()
    {
        if (_parola.Text.Length == 0) throw new DogrulamaHatasi("Parola", "Parolayı yaz.");
        if (_tekrar is not null && _tekrar.Text != _parola.Text) throw new DogrulamaHatasi("Parola", "Parolalar birbirinden farklı.");
        return _isler(_parola.Text);
    }
}

/// <summary>İki adımlı girişi açma: karekod telefondaki doğrulama uygulamasıyla okutulur, gelen kod yazılır.</summary>
public sealed class IkiAdimKurulumFormu : KayitFormu
{
    private readonly KimlikServisi _kimlik;
    private readonly string _sir = TotpDogrulayici.YeniSir();
    private readonly TextEdit _kod;

    public IkiAdimKurulumFormu(KimlikServisi kimlik, IOturum oturum)
    {
        _kimlik = kimlik;
        var kare = new BarCodeControl
        {
            Symbology = new QRCodeGenerator { CompactionMode = QRCodeCompactionMode.Byte, ErrorCorrectionLevel = QRCodeErrorCorrectionLevel.M },
            Text = TotpDogrulayici.KurulumAdresi(_sir, oturum.Zorunlu.KullaniciAdi),
            AutoModule = true,
            ShowText = false,
            HorizontalAlignment = HorzAlignment.Center,
            VerticalAlignment = VertAlignment.Center,
            BackColor = Color.White,
            ForeColor = Color.Black,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        Alan("karekod", "1. Google Authenticator gibi bir uygulamayla bu karekodu okut", new KarekodCercevesi(kare), 216);
        var sir = Metin("txtSir", "Okutamıyorsan bu anahtarı elle yaz", string.Join(' ', _sir.Chunk(4).Select(p => new string(p))));
        sir.Properties.ReadOnly = true;
        _kod = Metin("txtKod", "2. Uygulamada görünen altı haneli kodu yaz", ipucu: "000000", enFazla: 6);
        Tamamla("İki adımlı girişi aç");
    }

    /// <summary>Başarılı olunca bir kez gösterilecek kurtarma kodları.</summary>
    public string[] KurtarmaKodlari { get; private set; } = [];

    protected override async Task KaydetAsync() => KurtarmaKodlari = await _kimlik.IkiAdimiAcAsync(_sir, _kod.Text);
}

/// <summary>Karekodun arkasındaki yuvarlak köşeli beyaz kare. Telefonun okuyabilmesi için kenarında boşluk bırakır.</summary>
internal sealed class KarekodCercevesi : Panel
{
    private readonly Control _kare;

    public KarekodCercevesi(Control kare)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Controls.Add(_kare = kare);
    }

    private RectangleF Yuz => new((Width - Boy) / 2, 0, Boy, Boy);
    private float Boy => Height - 16 * DeviceDpi / 96f;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _kare.Bounds = Rectangle.Round(RectangleF.Inflate(Yuz, -14 * DeviceDpi / 96f, -14 * DeviceDpi / 96f));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Cizim.Dolgu(e.Graphics, Yuz, 14 * DeviceDpi / 96f, Color.White);
    }
}

/// <summary>Kurtarma kodlarını bir kez gösterir; kopyalamaya izin verir.</summary>
public sealed class KurtarmaKodlariFormu : KayitFormu
{
    private readonly string _metin;

    public KurtarmaKodlariFormu(string[] kodlar)
    {
        _metin = string.Join(Environment.NewLine, kodlar);
        var kutu = new MemoEdit { Text = _metin };
        kutu.Properties.ReadOnly = true;
        kutu.Properties.ScrollBars = ScrollBars.None;
        Alan("kodlar", "Telefonunu kaybedersen bunlardan biriyle girersin. Bir daha gösterilmez.", kutu, 24 * kodlar.Length + 14);
        Tamamla("Kopyala ve kapat");
    }

    public override bool KapatilabilirMi() =>
        Guvenli.Onayla(this, "Kodları bir yere kaydettin mi?\nKapatırsan bir daha gösterilmez; telefonunu kaybedersen hesabına giremezsin.", "Kurtarma kodları", "Kaydettim, kapat");

    protected override Task KaydetAsync()
    {
        Clipboard.SetText(_metin);
        return Task.CompletedTask;
    }
}

/// <summary>Claude anahtarını kaydetme. Anahtar şifreli veritabanında durur.</summary>
public sealed class AnahtarFormu : KayitFormu
{
    private readonly AyarServisi _ayarlar;
    private readonly ButtonEdit _anahtar;

    public AnahtarFormu(AyarServisi ayarlar)
    {
        _ayarlar = ayarlar;
        _anahtar = Parola("txtAnahtar", "Claude API anahtarı", "sk-ant-…");
        Tamamla("Anahtarı kaydet");
    }

    protected override Task KaydetAsync() => _anahtar.Text.Trim() is { Length: > 20 } anahtar && anahtar.StartsWith("sk-")
        ? _ayarlar.YazAsync(AyarAdlari.ClaudeAnahtari, anahtar)
        : throw new DogrulamaHatasi("Anahtar", "Bu bir Claude anahtarına benzemiyor. Anahtar sk- ile başlar.");
}
