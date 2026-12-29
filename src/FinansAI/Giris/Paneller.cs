using DevExpress.Utils;
using DevExpress.XtraEditors;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.Giris;

/// <summary>Kullanıcı adı ve parolayla giriş.</summary>
internal sealed class GirisPaneli : KimlikPaneli
{
    private readonly KimlikServisi _kimlik;
    private readonly Action<GirisSonucu> _sonuclandi;
    private readonly ButtonEdit _kullaniciAdi;
    private readonly ButtonEdit _parola;

    public GirisPaneli(KimlikServisi kimlik, string sonKullanici, Action<GirisSonucu> sonuclandi, Func<Task> ornekAc, Action kayitAc)
        : base("Oturum aç", "Devam etmek için hesabına giriş yap.")
    {
        _kimlik = kimlik;
        _sonuclandi = sonuclandi;
        _kullaniciAdi = Alan("txtKullaniciAdi", "Kullanıcı adı", "ornek.kullanici");
        _parola = Alan("txtParola", "Parola", "Parolanı yaz", parola: true);
        _kullaniciAdi.Text = sonKullanici;
        Tamamla("Giriş yap", ornekAc, ("Hesabın yok mu? Yeni hesap oluştur", kayitAc));
    }

    protected override Control IlkAlan => _kullaniciAdi.Text.Length == 0 ? _kullaniciAdi : _parola;

    public override void Hazirla()
    {
        _parola.Text = "";
        base.Hazirla();
    }

    protected override async Task CalistirAsync()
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
        _sonuclandi(sonuc);
    }
}

/// <summary>Yeni hesap oluşturma.</summary>
internal sealed class KayitPaneli : KimlikPaneli
{
    private readonly KimlikServisi _kimlik;
    private readonly Action<GirisSonucu> _sonuclandi;
    private readonly ButtonEdit _adSoyad;
    private readonly ButtonEdit _kullaniciAdi;
    private readonly ButtonEdit _parola;
    private readonly ButtonEdit _tekrar;

    public KayitPaneli(KimlikServisi kimlik, bool ilkKullanici, Action<GirisSonucu> sonuclandi, Func<Task> ornekAc, Action girisAc)
        : base("Hesap oluştur", ilkKullanici
            ? "Bu bilgisayardaki ilk hesap yönetici olur."
            : "Verilerin diğer kullanıcılardan ayrı tutulur.")
    {
        _kimlik = kimlik;
        _sonuclandi = sonuclandi;
        _adSoyad = Alan("txtAdSoyad", "Ad soyad", "Adın ve soyadın");
        _kullaniciAdi = Alan("txtYeniKullanici", "Kullanıcı adı", "ornek.kullanici");
        _parola = Alan("txtYeniParola", "Parola", $"En az {ParolaKurallari.EnAzUzunluk} karakter", parola: true);
        var guc = new ParolaGucuCubugu();
        Yerlestir(guc, 20);
        _parola.EditValueChanged += (_, _) => guc.Goster(_parola.Text);
        _tekrar = Alan("txtParolaTekrar", "Parola (tekrar)", "Aynı parolayı yaz", parola: true);
        Tamamla("Hesabı oluştur", ornekAc, ilkKullanici ? [] : [("Zaten hesabın var mı? Giriş yap", girisAc)]);
    }

    protected override Control IlkAlan => _adSoyad;

    public override void Hazirla()
    {
        _parola.Text = _tekrar.Text = "";
        base.Hazirla();
    }

    protected override async Task CalistirAsync()
    {
        if (_parola.Text != _tekrar.Text)
            throw new DogrulamaHatasi("Parola", "Parolalar birbirinden farklı.");
        _sonuclandi(new GirisSonucu.Basarili(await _kimlik.KayitOlAsync(_kullaniciAdi.Text, _adSoyad.Text, _parola.Text)));
    }
}

/// <summary>İki adımlı doğrulama kodu.</summary>
internal sealed class IkiAdimPaneli : KimlikPaneli
{
    private readonly KimlikServisi _kimlik;
    private readonly Action<GirisSonucu> _sonuclandi;
    private readonly ButtonEdit _kod;

    public IkiAdimPaneli(KimlikServisi kimlik, Action<GirisSonucu> sonuclandi, Func<Task> ornekAc, Action girisAc)
        : base("Doğrulama kodu", "Telefonundaki uygulamada görünen altı haneli kodu yaz.")
    {
        _kimlik = kimlik;
        _sonuclandi = sonuclandi;
        _kod = Alan("txtKod", "Kod", "000000");
        _kod.Properties.MaxLength = 20;
        _kod.Properties.Appearance.Font = new Font("Segoe UI Semibold", 13f);
        _kod.Properties.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        var bilgi = new LabelControl
        {
            Text = "Telefonun yanında değilse kurtarma kodlarından birini yazabilirsin.",
            AutoSizeMode = LabelAutoSizeMode.None
        };
        bilgi.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        Yerlestir(bilgi, 36, 4);
        Tamamla("Doğrula", ornekAc, ("Giriş ekranına dön", girisAc));
    }

    protected override Control IlkAlan => _kod;

    public override void Hazirla()
    {
        _kod.Text = "";
        base.Hazirla();
    }

    protected override async Task CalistirAsync()
    {
        var sonuc = await _kimlik.IkiAdimiDogrulaAsync(_kod.Text);
        if (sonuc is GirisSonucu.Basarili)
        {
            _sonuclandi(sonuc);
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
