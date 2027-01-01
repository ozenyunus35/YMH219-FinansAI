using DevExpress.Utils;
using DevExpress.XtraEditors;
using FinansAI.Bilesenler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.Giris;

/// <summary>Giriş penceresindeki kartın içinde görünen formların ortak yanı.</summary>
internal abstract class KimlikFormu(Func<GirisSonucu, Task> sonuclandi) : KayitFormu
{
    public abstract string Baslik { get; }
    public abstract string Aciklama { get; }

    /// <summary>Kartın altındaki bağlantı: soru ve tıklanan kısım. Yoksa null.</summary>
    public virtual (string Soru, string Eylem, Action Tiklaninca)? Baglanti => null;

    protected override string BekleMetni => "Lütfen bekle...";

    protected Task SonuclandirAsync(GirisSonucu sonuc) => sonuclandi(sonuc);

    /// <summary>Form her gösterildiğinde çağrılır; parola alanlarını temizler, imleci yerleştirir.</summary>
    public abstract void Hazirla();
}

/// <summary>Kullanıcı adı ve parolayla giriş.</summary>
internal sealed class GirisFormu : KimlikFormu
{
    private readonly KimlikServisi _kimlik;
    private readonly Action _kayitAc;
    private readonly TextEdit _kullaniciAdi;
    private readonly ButtonEdit _parola;

    public GirisFormu(KimlikServisi kimlik, string sonKullanici, Func<GirisSonucu, Task> sonuclandi, Action kayitAc) : base(sonuclandi)
    {
        _kimlik = kimlik;
        _kayitAc = kayitAc;
        _kullaniciAdi = Metin("txtKullaniciAdi", "Kullanıcı adı", sonKullanici, "ornek.kullanici", 50);
        _parola = Parola("txtParola", "Parola", "Parolanı yaz");
        Tamamla("Giriş yap");
    }

    public override string Baslik => "Giriş yap";
    public override string Aciklama => "Kaldığın yerden devam et.";
    public override (string, string, Action)? Baglanti => ("Hesabın yok mu?", "Hesap oluştur", _kayitAc);

    public override void Hazirla()
    {
        _parola.Text = "";
        (_kullaniciAdi.Text.Length == 0 ? (Control)_kullaniciAdi : _parola).Select();
    }

    protected override async Task KaydetAsync()
    {
        if (string.IsNullOrWhiteSpace(_kullaniciAdi.Text) || _parola.Text.Length == 0)
        {
            HataGoster("Kullanıcı adını ve parolanı yaz.");
            return;
        }
        var sonuc = await _kimlik.GirisYapAsync(_kullaniciAdi.Text, _parola.Text);
        if (sonuc is GirisSonucu.Basarisiz or GirisSonucu.Kilitli)
        {
            _parola.Text = "";
            _parola.Select();
            HataGoster(SonucMetni.Yaz(sonuc));
            return;
        }
        await SonuclandirAsync(sonuc);
    }
}

/// <summary>Yeni hesap oluşturma.</summary>
internal sealed class KayitOlFormu : KimlikFormu
{
    private readonly KimlikServisi _kimlik;
    private readonly bool _ilkKullanici;
    private readonly Action _girisAc;
    private readonly TextEdit _adSoyad;
    private readonly TextEdit _kullaniciAdi;
    private readonly ButtonEdit _parola;
    private readonly ButtonEdit _tekrar;

    public KayitOlFormu(KimlikServisi kimlik, bool ilkKullanici, Func<GirisSonucu, Task> sonuclandi, Action girisAc) : base(sonuclandi)
    {
        _kimlik = kimlik;
        _ilkKullanici = ilkKullanici;
        _girisAc = girisAc;
        _adSoyad = Metin("txtAdSoyad", "Ad soyad", ipucu: "Adın ve soyadın", enFazla: 100);
        _kullaniciAdi = Metin("txtYeniKullanici", "Kullanıcı adı", ipucu: "ornek.kullanici", enFazla: 50);
        _parola = Parola("txtYeniParola", "Parola", $"En az {ParolaKurallari.EnAzUzunluk} karakter");
        var guc = Alan("parolaGucu", "", new ParolaGucuCubugu(), 14);
        _parola.EditValueChanged += (_, _) => guc.Goster(_parola.Text);
        _tekrar = Parola("txtParolaTekrar", "Parola (tekrar)", "Aynı parolayı yaz");
        Tamamla("Hesabı oluştur");
    }

    public override string Baslik => "Hesap oluştur";
    public override string Aciklama => _ilkKullanici ? "Bu bilgisayardaki ilk hesap yönetici olur." : "Verilerin diğer kullanıcılardan ayrı tutulur.";
    public override (string, string, Action)? Baglanti => _ilkKullanici ? null : ("Zaten hesabın var mı?", "Giriş yap", _girisAc);

    public override void Hazirla()
    {
        _parola.Text = _tekrar.Text = "";
        _adSoyad.Select();
    }

    protected override async Task KaydetAsync()
    {
        if (_parola.Text != _tekrar.Text) throw new DogrulamaHatasi("Parola", "Parolalar birbirinden farklı.");
        await SonuclandirAsync(new GirisSonucu.Basarili(await _kimlik.KayitOlAsync(_kullaniciAdi.Text, _adSoyad.Text, _parola.Text)));
    }
}

/// <summary>İki adımlı doğrulama kodu.</summary>
internal sealed class IkiAdimFormu : KimlikFormu
{
    private readonly KimlikServisi _kimlik;
    private readonly Action _girisAc;
    private readonly TextEdit _kod;

    public IkiAdimFormu(KimlikServisi kimlik, Func<GirisSonucu, Task> sonuclandi, Action girisAc) : base(sonuclandi)
    {
        _kimlik = kimlik;
        _girisAc = girisAc;
        _kod = Metin("txtKod", "Doğrulama ya da kurtarma kodu", ipucu: "000000", enFazla: 20);
        _kod.Properties.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        Tamamla("Doğrula");
    }

    public override string Baslik => "Doğrulama kodu";
    public override string Aciklama => "Doğrulama uygulamandaki altı haneli kodu yaz.";
    public override (string, string, Action)? Baglanti => ("Başka hesapla mı gireceksin?", "Geri dön", _girisAc);

    public override void Hazirla()
    {
        _kod.Text = "";
        _kod.Select();
    }

    protected override async Task KaydetAsync()
    {
        var sonuc = await _kimlik.IkiAdimiDogrulaAsync(_kod.Text);
        if (sonuc is GirisSonucu.Basarili)
        {
            await SonuclandirAsync(sonuc);
            return;
        }
        _kod.Text = "";
        _kod.Select();
        HataGoster(SonucMetni.Yaz(sonuc));
    }
}

internal static class SonucMetni
{
    public static string Yaz(GirisSonucu sonuc) => sonuc switch
    {
        GirisSonucu.Basarisiz b => b.Mesaj,
        GirisSonucu.Kilitli { Kalan: var kalan } => $"Çok fazla hatalı deneme. {Sure(kalan)} sonra yeniden dene.",
        _ => ""
    };

    private static string Sure(TimeSpan kalan) =>
        kalan.TotalSeconds < 60 ? $"{Math.Ceiling(kalan.TotalSeconds):N0} saniye" : $"{Math.Ceiling(kalan.TotalMinutes):N0} dakika";
}
