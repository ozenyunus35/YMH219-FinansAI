using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Testler;

public class KimlikTestleri : OrtamliTest
{
    private async Task KayitVeCikis()
    {
        await Kayit();
        await O.Kimlik.CikisYapAsync();
    }

    private Task<FinansAI.Core.Arayuzler.OturumBilgisi> Kayit() => O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);

    [Fact]
    public async Task Ilk_kullanici_yonetici_sonraki_standart_olur()
    {
        Assert.False(await O.Kimlik.KullaniciVarMiAsync());
        Assert.Equal(KullaniciRolu.Yonetici, (await Kayit()).Rol);
        await Assert.ThrowsAsync<YetkiHatasi>(() => O.Kimlik.KayitOlAsync("ayse", "Ayşe", Ortam.Parola));
        await O.Kimlik.CikisYapAsync();
        Assert.Equal(KullaniciRolu.Standart, (await O.Kimlik.KayitOlAsync("ayse", "Ayşe", Ortam.Parola)).Rol);
        Assert.True(await O.Kimlik.KullaniciVarMiAsync());
    }

    [Fact]
    public async Task Kayit_hazir_kategorileri_ve_cuzdani_ekler()
    {
        var kimlik = await Kayit();
        await using var vt = O.Baglam(kimlik.KullaniciId);
        Assert.Equal(VarsayilanVeriler.Kategoriler().Count, await vt.Kategoriler.CountAsync());
        Assert.Equal("Yemek", (await vt.Kategoriler.Include(k => k.UstKategori).SingleAsync(k => k.Ad == "Market")).UstKategori!.Ad);
        Assert.Equal("Cüzdan", (await vt.Hesaplar.SingleAsync()).Ad);
    }

    [Fact]
    public async Task Ayni_kullanici_adi_buyuk_harfle_de_alinamaz()
    {
        await KayitVeCikis();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.KayitOlAsync("YUNUS", "Başkası", Ortam.Parola));
    }

    [Fact]
    public async Task Parola_duz_metin_saklanmaz()
    {
        await Kayit();
        await using var vt = O.Baglam();
        Assert.StartsWith("pbkdf2-sha512$210000$", (await vt.Kullanicilar.SingleAsync()).ParolaOzeti);
    }

    [Fact]
    public async Task Dogru_parolayla_girilir_cikista_oturum_kapanir()
    {
        await KayitVeCikis();
        Assert.Null(O.Oturum.Aktif);
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.GirisYapAsync("Yunus", Ortam.Parola));
        Assert.Equal("yunus", O.Oturum.Aktif!.KullaniciAdi);
    }

    [Fact]
    public async Task Yanlis_parola_ile_olmayan_kullanici_ayni_mesaji_verir()
    {
        await KayitVeCikis();
        var yanlis = Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.GirisYapAsync("yunus", "yanlis"));
        var yok = Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.GirisYapAsync("olmayan", "yanlis"));
        var gecersiz = Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.GirisYapAsync("' OR 1=1 --", "yanlis"));
        Assert.Equal(yanlis.Mesaj, yok.Mesaj);
        Assert.Equal(yanlis.Mesaj, gecersiz.Mesaj);
        Assert.Null(O.Oturum.Aktif);
    }

    [Fact]
    public async Task Bes_hatadan_sonra_kilitlenir_dogru_parola_bile_acmaz_sure_katlanir()
    {
        await KayitVeCikis();
        for (var i = 0; i < 4; i++)
            Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.GirisYapAsync("yunus", "yanlis"));
        Assert.Equal(TimeSpan.FromMinutes(1), Assert.IsType<GirisSonucu.Kilitli>(await O.Kimlik.GirisYapAsync("yunus", "yanlis")).Kalan);
        Assert.IsType<GirisSonucu.Kilitli>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));

        O.Saat.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromMinutes(2), Assert.IsType<GirisSonucu.Kilitli>(await O.Kimlik.GirisYapAsync("yunus", "yanlis")).Kalan);

        O.Saat.Advance(TimeSpan.FromMinutes(2));
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));
    }

    [Fact]
    public async Task Iki_adimli_dogrulama_bastan_sona()
    {
        await Kayit();
        var sir = TotpDogrulayici.YeniSir();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.IkiAdimiAcAsync(sir, "000000x"));
        var kodlar = await O.Kimlik.IkiAdimiAcAsync(sir, Kod(sir));
        Assert.Equal(KurtarmaKodlari.Adet, kodlar.Length);
        await O.Kimlik.CikisYapAsync();

        // Parola tek başına yetmez.
        Assert.IsType<GirisSonucu.IkiAdimGerekli>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));
        Assert.Null(O.Oturum.Aktif);

        // Kurulumda kullanılan kod yeniden kullanılamaz.
        Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.IkiAdimiDogrulaAsync(Kod(sir)));
        O.Saat.Advance(TimeSpan.FromSeconds(30));
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.IkiAdimiDogrulaAsync(Kod(sir)));
        await O.Kimlik.CikisYapAsync();

        // Kurtarma kodu bir kez çalışır.
        await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola);
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.IkiAdimiDogrulaAsync(kodlar[0]));
        await O.Kimlik.CikisYapAsync();
        await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola);
        Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.IkiAdimiDogrulaAsync(kodlar[0]));

        // Bekleyen giriş beş dakika sonra düşer.
        O.Saat.Advance(TimeSpan.FromMinutes(6));
        Assert.Contains("Süre doldu", Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.IkiAdimiDogrulaAsync(Kod(sir))).Mesaj);
    }

    [Fact]
    public async Task Parolayi_bilen_biri_kodu_sinirsiz_deneyemez()
    {
        await Kayit();
        var sir = TotpDogrulayici.YeniSir();
        await O.Kimlik.IkiAdimiAcAsync(sir, Kod(sir));
        await O.Kimlik.CikisYapAsync();

        GirisSonucu sonuc = new GirisSonucu.IkiAdimGerekli();
        for (var i = 0; i < Kullanici.KilitEsigi; i++)
        {
            await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola);
            sonuc = await O.Kimlik.IkiAdimiDogrulaAsync("abcdef");
        }
        Assert.IsType<GirisSonucu.Kilitli>(sonuc);
        Assert.IsType<GirisSonucu.Kilitli>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));
    }

    [Fact]
    public async Task Parola_degistirme_eski_parolayi_ister()
    {
        await Kayit();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.ParolaDegistirAsync("yanlis", "Yeni-Parolam-2027"));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.ParolaDegistirAsync(Ortam.Parola, "kisa"));
        await O.Kimlik.ParolaDegistirAsync(Ortam.Parola, "Yeni-Parolam-2027");
        await O.Kimlik.CikisYapAsync();
        Assert.IsType<GirisSonucu.Basarisiz>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.GirisYapAsync("yunus", "Yeni-Parolam-2027"));
    }

    [Fact]
    public async Task Iki_adimi_kapatmak_parola_ister()
    {
        await Kayit();
        var sir = TotpDogrulayici.YeniSir();
        await O.Kimlik.IkiAdimiAcAsync(sir, Kod(sir));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Kimlik.IkiAdimiKapatAsync("yanlis"));
        await O.Kimlik.IkiAdimiKapatAsync(Ortam.Parola);
        await O.Kimlik.CikisYapAsync();
        Assert.IsType<GirisSonucu.Basarili>(await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola));
    }

    [Fact]
    public async Task Denetim_gunlugu_tutulur_ve_oynanirsa_anlasilir()
    {
        await KayitVeCikis();
        await O.Kimlik.GirisYapAsync("yunus", "yanlis");
        await O.Kimlik.GirisYapAsync("yunus", Ortam.Parola);
        var olaylar = (await O.Denetim.SonKayitlarAsync("yunus")).Select(d => d.Olay);
        Assert.Equal([DenetimOlayi.GirisYapildi, DenetimOlayi.GirisBasarisiz, DenetimOlayi.CikisYapildi, DenetimOlayi.KayitOlundu], olaylar);
        Assert.Null(await O.Denetim.IlkBozukSatirAsync());

        await using var vt = O.Baglam();
        await vt.Database.ExecuteSqlRawAsync("DELETE FROM DenetimKayitlari WHERE Olay = {0}", (int)DenetimOlayi.GirisBasarisiz);
        Assert.NotNull(await O.Denetim.IlkBozukSatirAsync());
    }

    private string Kod(string sir) => TotpDogrulayici.KodUret(sir, TotpDogrulayici.ZamanAdimi(O.Saat.GetUtcNow()));
}
