using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Servisler;
using FinansAI.Veri;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace FinansAI.Testler;

/// <summary>Her test için geçici klasörde gerçek, şifreli bir veritabanı kurar ve sonunda siler.</summary>
public sealed class Ortam : IAsyncLifetime
{
    public const string Parola = "Mavi-Kedi-42-Bulut";

    public UygulamaYollari Yollar { get; } = new(Path.Combine(Path.GetTempPath(), "finansai-test-" + Guid.NewGuid().ToString("N")));
    public FakeTimeProvider Saat { get; } = new(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
    public Oturum Oturum { get; } = new();
    public DbContextOptions<FinansVeritabani> Secenekler { get; private set; } = null!;
    public ICalismaBirimiFabrikasi Fabrika { get; private set; } = null!;
    public DenetimServisi Denetim { get; private set; } = null!;
    public KimlikServisi Kimlik { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var anahtarlar = new KorumasizAnahtarDeposu(Yollar);
        Secenekler = VeritabaniKurulumu.Secenekler(Yollar, anahtarlar);
        await VeritabaniKurulumu.HazirlaAsync(Secenekler);
        Fabrika = new CalismaBirimiFabrikasi(Secenekler, Oturum, Saat);
        Denetim = new DenetimServisi(Fabrika, new HmacImzalayici(anahtarlar), Saat);
        Kimlik = new KimlikServisi(Fabrika, new ParolaOzetleyici(), Oturum, Denetim, Saat);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(Yollar.Klasor, recursive: true);
        return Task.CompletedTask;
    }

    public FinansVeritabani Baglam(int? kullaniciId = null) => new(Secenekler, Saat, kullaniciId);
}

/// <summary>Her testin kendi temiz ortamı olsun diye kullanılan ata sınıf.</summary>
public abstract class OrtamliTest : IAsyncLifetime
{
    protected Ortam O { get; } = new();
    public Task InitializeAsync() => O.InitializeAsync();
    public Task DisposeAsync() => O.DisposeAsync();
}
