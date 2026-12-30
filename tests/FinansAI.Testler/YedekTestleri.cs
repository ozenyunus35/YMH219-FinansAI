using System.Text;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Veri;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Testler;

public class YedekTestleri : OrtamliTest
{
    private const string YedekParolasi = "Yedek-Parolam-2027";

    private YedekServisi Servis(Ortam o) => new(o.Yollar, new KorumasizAnahtarDeposu(o.Yollar), o.Secenekler, o.Oturum, o.Denetim, o.Saat);

    [Fact]
    public async Task Yedek_baska_bilgisayarda_acilir_ve_veriler_aynen_gelir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var hesap = await O.Hesaplar.EkleAsync(new BankaHesabi("Eski bilgisayar", acilisBakiyesi: 1234.56m));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, hesap, 34.56m, O.Bugun, "Migros"));
        var dosya = Path.Combine(O.Yollar.Klasor, Servis(O).OnerilenDosyaAdi);
        await Servis(O).YedekleAsync(dosya, YedekParolasi);

        var icerik = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(dosya));
        Assert.DoesNotContain("SQLite format 3", icerik);
        Assert.DoesNotContain("Migros", icerik);
        Assert.Empty(Directory.GetFiles(O.Yollar.Klasor, "*.tmp"));

        // Ayrı klasör ve ayrı ana anahtar: başka bir bilgisayar.
        var diger = new Ortam();
        await diger.InitializeAsync();
        try
        {
            await diger.Kimlik.KayitOlAsync("baskasi", "Başka Biri", Ortam.Parola);
            await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis(diger).GeriYukleAsync(dosya, "Yanlis-Parola-123"));
            Assert.Equal("Cüzdan", (await diger.Hesaplar.ListeleAsync()).Single().Hesap.Ad);

            await Servis(diger).GeriYukleAsync(dosya, YedekParolasi);
            var yeni = VeritabaniKurulumu.Secenekler(diger.Yollar, new KorumasizAnahtarDeposu(diger.Yollar));
            await using var vt = new FinansVeritabani(yeni, O.Saat, O.Oturum.Aktif!.KullaniciId);
            Assert.Equal("yunus", (await vt.Kullanicilar.SingleAsync()).KullaniciAdi);
            Assert.Equal(34.56m, (await vt.Islemler.SingleAsync()).Tutar);
            Assert.Single(Directory.GetFiles(diger.Yollar.Klasor, Path.GetFileName(diger.Yollar.Veritabani) + ".onceki-*"));
            Assert.Empty(Directory.GetFiles(diger.Yollar.Klasor, "*.tmp*"));
        }
        finally
        {
            await diger.DisposeAsync();
        }
    }

    [Fact]
    public async Task Anahtar_degistirilemezse_eski_veri_aynen_kalir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus", Ortam.Parola);
        var dosya = Path.Combine(O.Yollar.Klasor, "y" + YedekServisi.Uzanti);
        await Servis(O).YedekleAsync(dosya, YedekParolasi);
        await O.Hesaplar.EkleAsync(new BankaHesabi("Yedekten sonra", acilisBakiyesi: 10));

        // Anahtarın hazırlanacağı yerde aynı adlı bir klasör var: yazma başarısız olur.
        Directory.CreateDirectory(O.Yollar.Anahtar + ".yeni");
        await Assert.ThrowsAsync<DepolamaHatasi>(() => Servis(O).GeriYukleAsync(dosya, YedekParolasi));
        Assert.Contains(await O.Hesaplar.ListeleAsync(), h => h.Hesap.Ad == "Yedekten sonra");
        Assert.True(File.Exists(O.Yollar.Anahtar));
    }

    [Fact]
    public async Task Bozulan_ya_da_ilgisiz_dosya_veriye_dokunmadan_reddedilir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var dosya = Path.Combine(O.Yollar.Klasor, "y" + YedekServisi.Uzanti);
        await Servis(O).YedekleAsync(dosya, YedekParolasi);
        var baytlar = await File.ReadAllBytesAsync(dosya);
        baytlar[^10] ^= 1;
        await File.WriteAllBytesAsync(dosya, baytlar);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis(O).GeriYukleAsync(dosya, YedekParolasi));
        await File.WriteAllTextAsync(dosya, "merhaba");
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis(O).GeriYukleAsync(dosya, YedekParolasi));
        Assert.Single(await O.Hesaplar.ListeleAsync());
    }

    [Fact]
    public async Task Standart_kullanici_yedek_alamaz_zayif_parola_kabul_edilmez()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var dosya = Path.Combine(O.Yollar.Klasor, "y");
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis(O).YedekleAsync(dosya, "123"));
        await O.Kimlik.CikisYapAsync();
        await O.Kimlik.KayitOlAsync("ayse", "Ayşe Fatma", Ortam.Parola);
        await Assert.ThrowsAsync<YetkiHatasi>(() => Servis(O).YedekleAsync(dosya, YedekParolasi));
        await Assert.ThrowsAsync<YetkiHatasi>(() => Servis(O).GeriYukleAsync(dosya, YedekParolasi));
        Assert.False(File.Exists(dosya));
    }
}
