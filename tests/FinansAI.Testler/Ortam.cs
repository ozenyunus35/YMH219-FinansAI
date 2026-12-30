using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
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
    public SahteKurSaglayici KurKaynagi { get; } = new();
    public KurServisi Kurlar { get; private set; } = null!;
    public HesapServisi Hesaplar { get; private set; } = null!;
    public KategoriServisi Kategoriler { get; private set; } = null!;
    public IslemServisi Islemler { get; private set; } = null!;
    public AnalizServisi Analiz { get; private set; } = null!;
    public ButceServisi Butceler { get; private set; } = null!;
    public HedefServisi Hedefler { get; private set; } = null!;
    public AbonelikServisi Abonelikler { get; private set; } = null!;
    public BorcServisi Borclar { get; private set; } = null!;
    public OrnekVeriServisi Ornek { get; private set; } = null!;
    public DateOnly Bugun => Saat.Bugun();

    public async Task InitializeAsync()
    {
        var anahtarlar = new KorumasizAnahtarDeposu(Yollar);
        Secenekler = VeritabaniKurulumu.Secenekler(Yollar, anahtarlar);
        await VeritabaniKurulumu.HazirlaAsync(Secenekler);
        Fabrika = new CalismaBirimiFabrikasi(Secenekler, Oturum, Saat);
        Denetim = new DenetimServisi(Fabrika, new HmacImzalayici(anahtarlar), Saat);
        Kimlik = new KimlikServisi(Fabrika, new ParolaOzetleyici(), Oturum, Denetim, Saat);
        Kurlar = new KurServisi(Fabrika, KurKaynagi, Saat);
        Hesaplar = new HesapServisi(Fabrika, Kurlar, Saat);
        Kategoriler = new KategoriServisi(Fabrika);
        Islemler = new IslemServisi(Fabrika, Saat);
        Analiz = new AnalizServisi(Fabrika, Kurlar, Saat);
        Butceler = new ButceServisi(Fabrika, Analiz);
        Hedefler = new HedefServisi(Fabrika, Saat);
        Abonelikler = new AbonelikServisi(Fabrika, Kurlar, Saat);
        Borclar = new BorcServisi(Fabrika, Saat);
        Ornek = new OrnekVeriServisi(Fabrika, new ParolaOzetleyici(), Oturum, Denetim, Saat);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(Yollar.Klasor, recursive: true);
        return Task.CompletedTask;
    }

    public FinansVeritabani Baglam(int? kullaniciId = null) => new(Secenekler, Saat, kullaniciId);
}

/// <summary>İnternete çıkmadan, testte belirlenen kurları verir.</summary>
public sealed class SahteKurSaglayici : IKurSaglayici
{
    public Dictionary<ParaBirimi, decimal> Tablo { get; } = new() { [ParaBirimi.USD] = 40.1234m, [ParaBirimi.EUR] = 45m };

    public Task<IReadOnlyDictionary<ParaBirimi, decimal>> GetirAsync(CancellationToken iptal = default) =>
        Task.FromResult<IReadOnlyDictionary<ParaBirimi, decimal>>(Tablo);
}

/// <summary>Her testin kendi temiz ortamı olsun diye kullanılan ata sınıf.</summary>
public abstract class OrtamliTest : IAsyncLifetime
{
    protected Ortam O { get; } = new();
    public Task InitializeAsync() => O.InitializeAsync();
    public Task DisposeAsync() => O.DisposeAsync();
}
