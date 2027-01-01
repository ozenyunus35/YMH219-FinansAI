using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinansAI.Veri;

/// <summary>Şifreli veritabanının bağlantı ayarları ve açılıştaki tablo güncellemeleri.</summary>
public static class VeritabaniKurulumu
{
    public static DbContextOptions<FinansVeritabani> Secenekler(UygulamaYollari yollar, IAnahtarDeposu anahtarlar) =>
        Secenekler(yollar.Veritabani, anahtarlar.AnaAnahtar());

    internal static DbContextOptions<FinansVeritabani> Secenekler(string dosya, byte[] anaAnahtar)
    {
        // "raw:" öneki, anahtarın zaten rastgele 32 bayt olduğunu ve yeniden türetilmesine gerek olmadığını söyler.
        var anahtar = AnahtarTuretici.Turet(anaAnahtar, AnahtarTuretici.Veritabani);
        var baglanti = new SqliteConnectionStringBuilder
        {
            DataSource = dosya,
            Password = "raw:" + Convert.ToHexString(anahtar),
            ForeignKeys = true
        };
        return new DbContextOptionsBuilder<FinansVeritabani>().UseSqlite(baglanti.ToString()).Options;
    }

    /// <summary>Veritabanını yoksa oluşturur, eskiyse son sürüme günceller.</summary>
    public static async Task HazirlaAsync(DbContextOptions<FinansVeritabani> secenekler, CancellationToken iptal = default)
    {
        try
        {
            await using var veritabani = new FinansVeritabani(secenekler, TimeProvider.System);
            await veritabani.Database.MigrateAsync(iptal);
            // SQLite tablo boyutlarını bilmezse birleştirmeleri kötü sırayla yapar (20 bin işlemde etiket sorgusu 10 kat yavaşlar).
            // Örnekleme sınırı, büyük veritabanında da açılışı saniyelere uzatmaz.
            await veritabani.Database.ExecuteSqlRawAsync("PRAGMA analysis_limit = 1000; ANALYZE;", iptal);
        }
        catch (SqliteException hata) when (SqliteHatalari.SifreUyusmuyor(hata))
        {
            throw new DepolamaHatasi("Veritabanı açılamadı: şifreleme anahtarı uyuşmuyor ya da dosya bozuk.", hata);
        }
        catch (SqliteException hata)
        {
            throw new DepolamaHatasi("Veritabanı açılamadı.", hata);
        }
    }
}

/// <summary>Yalnızca "dotnet ef migrations" komutu kullanır; uygulama çalışırken çağrılmaz.</summary>
internal sealed class TasarimZamaniFabrikasi : IDesignTimeDbContextFactory<FinansVeritabani>
{
    public FinansVeritabani CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<FinansVeritabani>().UseSqlite("Data Source=:memory:").Options, TimeProvider.System);
}
