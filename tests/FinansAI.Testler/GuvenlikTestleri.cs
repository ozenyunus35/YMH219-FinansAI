using System.Text;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;

namespace FinansAI.Testler;

public class GuvenlikTestleri
{
    private readonly ParolaOzetleyici _ozetleyici = new();

    [Fact]
    public void Dogru_parola_kabul_yanlis_parola_reddedilir()
    {
        var ozet = _ozetleyici.Ozetle("Çok gizli şifre 1");
        Assert.Equal(ParolaSonucu.Dogru, _ozetleyici.Dogrula("Çok gizli şifre 1", ozet));
        Assert.Equal(ParolaSonucu.Yanlis, _ozetleyici.Dogrula("Çok gizli şifre 2", ozet));
        Assert.DoesNotContain("gizli", ozet);
    }

    [Fact]
    public void Ayni_parolanin_ozeti_her_seferinde_farklidir() =>
        Assert.NotEqual(_ozetleyici.Ozetle("aynı parola"), _ozetleyici.Ozetle("aynı parola"));

    [Theory]
    [InlineData("Çok gizli şifre 1", 1, 32)]
    [InlineData("parola", 5000, 64)]
    [InlineData("", 1000, 20)]
    public void Yazilimla_turetilen_anahtar_isletim_sisteminkiyle_aynidir(string parola, int yineleme, int uzunluk)
    {
        var tuz = Encoding.UTF8.GetBytes("0123456789abcdef");
        Assert.Equal(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(parola, tuz, yineleme, System.Security.Cryptography.HashAlgorithmName.SHA512, uzunluk),
            AnahtarTuretici.ParoladanTuretYazilimla(parola, tuz, yineleme, uzunluk));
    }

    [Fact]
    public void Eski_ayarla_uretilen_ozet_yenilenmeli_der()
    {
        var tuz = Encoding.UTF8.GetBytes("0123456789abcdef");
        var ham = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2("parola", tuz, 1000,
            System.Security.Cryptography.HashAlgorithmName.SHA512, 32);
        var eski = $"pbkdf2-sha512$1000${Convert.ToBase64String(tuz)}${Convert.ToBase64String(ham)}";
        Assert.Equal(ParolaSonucu.DogruAmaYenilenmeli, _ozetleyici.Dogrula("parola", eski));
    }

    [Theory]
    [InlineData("")]
    [InlineData("bozuk")]
    [InlineData("pbkdf2-sha512$210000$%%%$%%%")]
    [InlineData("pbkdf2-sha512$0$AAAA$AAAA")]
    [InlineData("pbkdf2-sha512$1$AAAA$")]
    public void Bozuk_ozet_cokmeden_reddedilir(string ozet) =>
        Assert.Equal(ParolaSonucu.Yanlis, _ozetleyici.Dogrula("parola", ozet));

    // RFC 4648, bölüm 10
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Base32_RFC_ornekleri(string duz, string kodlu)
    {
        Assert.Equal(kodlu, Base32.Kodla(Encoding.ASCII.GetBytes(duz)));
        Assert.Equal(duz, Encoding.ASCII.GetString(Base32.Coz(kodlu)));
    }

    // RFC 6238, Ek B (SHA-1 satırlarının son altı hanesi)
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void Totp_RFC_ornekleri(long saniye, string beklenen)
    {
        var sir = Base32.Kodla("12345678901234567890"u8);
        var zaman = DateTimeOffset.FromUnixTimeSeconds(saniye);
        Assert.Equal(beklenen, TotpDogrulayici.KodUret(sir, TotpDogrulayici.ZamanAdimi(zaman)));
        Assert.NotNull(TotpDogrulayici.Dogrula(sir, beklenen, zaman));
    }

    [Fact]
    public void Totp_yalnizca_bir_adim_kaymaya_izin_verir()
    {
        var sir = TotpDogrulayici.YeniSir();
        var simdi = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var kod = TotpDogrulayici.KodUret(sir, TotpDogrulayici.ZamanAdimi(simdi));
        Assert.NotNull(TotpDogrulayici.Dogrula(sir, kod, simdi.AddSeconds(30)));
        Assert.Null(TotpDogrulayici.Dogrula(sir, kod, simdi.AddSeconds(90)));
        Assert.Null(TotpDogrulayici.Dogrula(sir, "12a456", simdi));
    }

    [Theory]
    [InlineData("kisa1!")]
    [InlineData("aaaaaaaaaaaa")]
    [InlineData("Galatasaray1905")]
    [InlineData("password123")]
    [InlineData("yunusemre-gizli")]
    public void Zayif_parolalar_reddedilir(string parola) =>
        Assert.Throws<DogrulamaHatasi>(() => ParolaKurallari.Denetle(parola, "yunusemre"));

    [Fact]
    public void Uzun_cumle_icinde_yaygin_kelime_gecebilir() =>
        ParolaKurallari.Denetle("istanbulda yagmurlu bir aksam", "yunusemre");

    [Fact]
    public void Parola_gucu_uzunlukla_artar()
    {
        Assert.Equal(ParolaGucu.Zayif, ParolaKurallari.Gucu("abc"));
        Assert.True(ParolaKurallari.Gucu(Ortam.Parola) >= ParolaGucu.Guclu);
    }

    [Theory]
    [InlineData("TR330006100519786457841326", true)]
    [InlineData("TR330006100519786457841327", false)]
    [InlineData("TR33000610051978645784132", false)]
    [InlineData("DE89370400440532013000", false)]
    public void Iban_denetimi(string iban, bool beklenen) => Assert.Equal(beklenen, IbanDenetleyici.GecerliMi(iban));

    [Fact]
    public void Kurtarma_kodlari_benzersizdir_ve_yazim_farkini_tolere_eder()
    {
        var kodlar = KurtarmaKodlari.Uret();
        Assert.Equal(KurtarmaKodlari.Adet, kodlar.Distinct().Count());
        Assert.Equal(KurtarmaKodlari.Ozetle(kodlar[0]), KurtarmaKodlari.Ozetle(kodlar[0].Replace("-", " ").ToLowerInvariant()));
    }
}
