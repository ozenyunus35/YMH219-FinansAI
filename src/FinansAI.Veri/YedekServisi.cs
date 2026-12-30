using System.Security.Cryptography;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Veri;

/// <summary>
/// Bütün veritabanını, seçilen parolayla şifrelenmiş tek bir dosyaya yedekler. Veritabanının kendi anahtarı
/// bu bilgisayara bağlı olduğu için yedeğin içine o da konur; böylece yedek başka bir bilgisayarda da açılır.
/// Dosya: imza, tuz, nonce, doğrulama etiketi, AES-256-GCM ile şifreli (anahtar + veritabanı).
/// </summary>
public sealed class YedekServisi(UygulamaYollari yollar, DosyadaAnahtarDeposu anahtarlar, DbContextOptions<FinansVeritabani> secenekler,
    IOturum oturum, DenetimServisi denetim, TimeProvider saat)
{
    public const string Uzanti = ".finansai-yedek";

    private const int Tuz = 16, Nonce = 12, Etiket = 16, Anahtar = 32, Yineleme = 210_000;

    private static readonly byte[] _imza = "FINANSAI-YEDEK-1"u8.ToArray();
    private static int BaslikUzunlugu => _imza.Length + Tuz + Nonce + Etiket;

    public string OnerilenDosyaAdi => $"FinansAI-{saat.GetLocalNow():yyyy-MM-dd-HHmm}{Uzanti}";

    public async Task YedekleAsync(string hedef, string parola, CancellationToken iptal = default)
    {
        YoneticiOlmali();
        ParolaKurallari.Denetle(parola, oturum.Zorunlu.KullaniciAdi);
        var gecici = Path.Combine(yollar.Klasor, $"yedek-{Guid.NewGuid():N}.tmp");
        var yarim = hedef + ".tmp";
        try
        {
            // Uygulama çalışırken bile tutarlı bir kopya verir; kopya da aynı anahtarla şifrelidir.
            await using (var veritabani = new FinansVeritabani(secenekler, saat))
                await veritabani.Database.ExecuteSqlAsync($"VACUUM INTO {gecici}", iptal);
            byte[] acik = [.. anahtarlar.AnaAnahtar(), .. await File.ReadAllBytesAsync(gecici, iptal)];

            var tuz = RandomNumberGenerator.GetBytes(Tuz);
            var nonce = RandomNumberGenerator.GetBytes(Nonce);
            var etiket = new byte[Etiket];
            var sifreli = new byte[acik.Length];
            using (var aes = new AesGcm(await AnahtarTuretAsync(parola, tuz), Etiket))
                aes.Encrypt(nonce, acik, sifreli, etiket, _imza);
            CryptographicOperations.ZeroMemory(acik);
            // Yazma yarıda kalırsa aynı adlı eski yedek bozulmasın diye önce yanına yazılır.
            await File.WriteAllBytesAsync(yarim, [.. _imza, .. tuz, .. nonce, .. etiket, .. sifreli], iptal);
            File.Move(yarim, hedef, overwrite: true);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepolamaHatasi("Yedek yazılamadı. Klasöre yazma iznin ve diskte yeterli yer olduğundan emin ol.", hata);
        }
        finally
        {
            File.Delete(gecici);
            File.Delete(yarim);
        }
        await denetim.YazAsync(DenetimOlayi.YedekAlindi, oturum.Zorunlu.KullaniciAdi, iptal: iptal);
    }

    /// <summary>
    /// Yedeği açıp geçerliyse şu anki verinin yerine koyar. Eski veritabanı ve anahtarı, adına tarih
    /// eklenerek saklanır; arka arkaya iki kez geri yüklense de ilk veri kaybolmaz.
    /// Bağlantı ayarları değiştiği için ardından uygulama yeniden başlatılmalıdır.
    /// </summary>
    public async Task GeriYukleAsync(string kaynak, string parola, CancellationToken iptal = default)
    {
        YoneticiOlmali();
        var acik = await CozAsync(kaynak, parola, iptal);
        var yeniAnahtar = acik[..Anahtar];
        var gecici = Path.Combine(yollar.Klasor, $"geri-{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(gecici, acik[Anahtar..], iptal);
            var yeniSecenekler = VeritabaniKurulumu.Secenekler(gecici, yeniAnahtar);
            await VeritabaniKurulumu.HazirlaAsync(yeniSecenekler, iptal);
            await using (var deneme = new FinansVeritabani(yeniSecenekler, saat))
            {
                if (!await deneme.Kullanicilar.AnyAsync(iptal)) throw new DepolamaHatasi("Yedekte kullanıcı bulunamadı.");
                await deneme.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE)", iptal);
            }

            anahtarlar.YeniyiHazirla(yeniAnahtar);
            SqliteConnection.ClearAllPools();
            foreach (var ek in new[] { "-wal", "-shm" })
            {
                File.Delete(yollar.Veritabani + ek);
                File.Delete(gecici + ek);
            }
            VeriyiDegistir(gecici, yeniAnahtar);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepolamaHatasi("Yedek geri yüklenemedi. Verilerin değişmedi.", hata);
        }
        finally
        {
            // Denemek için açılan bağlantı havuzda kalırsa Windows dosyayı kilitli tutar ve silinemez.
            SqliteConnection.ClearAllPools();
            File.Delete(gecici);
        }
    }

    /// <summary>Veritabanı ile anahtarı birlikte değiştirir; ikisinden biri olmazsa eski ikisi de yerine döner.</summary>
    private void VeriyiDegistir(string yeniVeritabani, byte[] yeniAnahtar)
    {
        var eskiAd = $".onceki-{saat.GetLocalNow():yyyyMMdd-HHmmss-fff}";
        File.Move(yollar.Veritabani, yollar.Veritabani + eskiAd);
        try
        {
            File.Move(yeniVeritabani, yollar.Veritabani);
            anahtarlar.YeniyeGec(yeniAnahtar, eskiAd);
        }
        catch
        {
            File.Move(yollar.Veritabani + eskiAd, yollar.Veritabani, overwrite: true);
            throw;
        }
    }

    private static async Task<byte[]> CozAsync(string kaynak, string parola, CancellationToken iptal)
    {
        byte[] dosya;
        try
        {
            dosya = await File.ReadAllBytesAsync(kaynak, iptal);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepolamaHatasi("Yedek dosyası okunamadı.", hata);
        }
        if (dosya.Length <= BaslikUzunlugu + Anahtar || !dosya.AsSpan(0, _imza.Length).SequenceEqual(_imza))
            throw new DogrulamaHatasi("Dosya", "Bu dosya bir FinansAI yedeği değil.");

        var konum = _imza.Length;
        var tuz = dosya[konum..(konum += Tuz)];
        var nonce = dosya[konum..(konum += Nonce)];
        var etiket = dosya[konum..(konum += Etiket)];
        var acik = new byte[dosya.Length - konum];
        try
        {
            using var aes = new AesGcm(await AnahtarTuretAsync(parola, tuz), Etiket);
            aes.Decrypt(nonce, dosya.AsSpan(konum), etiket, acik, _imza);
            return acik;
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new DogrulamaHatasi("Parola", "Yedek parolası hatalı ya da dosya bozulmuş.");
        }
    }

    private static Task<byte[]> AnahtarTuretAsync(string parola, byte[] tuz) =>
        Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(parola, tuz, Yineleme, HashAlgorithmName.SHA512, Anahtar));

    /// <summary>Yedek bütün kullanıcıların verisini içerdiği için yalnızca yönetici alabilir.</summary>
    private void YoneticiOlmali()
    {
        if (oturum.Zorunlu.Rol != KullaniciRolu.Yonetici) throw new YetkiHatasi("Yedekleme işlemlerini yalnızca yönetici yapabilir.");
    }
}
