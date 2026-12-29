using FinansAI.Core.Arayuzler;
using FinansAI.Core.Varliklar;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.Text;

namespace FinansAI.YapayZeka.Kategori;

/// <summary>
/// Açıklamadan kategori tahmin eden ML.NET modeli. Metin, sözcük ve harf öbeklerine (n-gram) ayrılır;
/// SDCA maksimum entropi sınıflandırıcısı her kategori için bir olasılık verir. Her şey bu bilgisayarda
/// çalışır, açıklamalar dışarı gönderilmez.
/// </summary>
public sealed class KategoriTahminci : IKategoriTahminci
{
    /// <summary>Bu olasılığın altındaki tahminler gösterilmez.</summary>
    private const float EnAzGuven = 0.35f;

    /// <summary>Kullanıcının kendi seçimi, hazır örneklerden bu kadar kat daha ağırdır.</summary>
    private const float KullaniciAgirligi = 4f;

    private readonly Lock _kilit = new();
    private Dictionary<KategoriTuru, Model> _modeller = [];

    public async Task EgitAsync(IReadOnlyCollection<EgitimOrnegi> kullaniciOrnekleri, CancellationToken iptal = default)
    {
        var yeni = await Task.Run(() =>
        {
            var hepsi = HazirOrnekler().Select(o => (Ornek: o, Agirlik: 1f))
                .Concat(kullaniciOrnekleri.Select(o => (Ornek: o, Agirlik: KullaniciAgirligi))).ToList();
            var modeller = new Dictionary<KategoriTuru, Model>();
            foreach (var tur in Enum.GetValues<KategoriTuru>())
            {
                iptal.ThrowIfCancellationRequested();
                modeller[tur] = Model.Egit(hepsi.Where(o => o.Ornek.Tur == tur));
            }
            return modeller;
        }, iptal);
        lock (_kilit) _modeller = yeni;
    }

    public KategoriTahmini? TahminEt(string aciklama, KategoriTuru tur)
    {
        var metin = MetinTemizleyici.Temizle(aciklama);
        lock (_kilit)
        {
            if (metin.Length == 0 || !_modeller.TryGetValue(tur, out var model)) return null;
            var (ad, guven) = model.Tahmin(metin);
            return guven >= EnAzGuven ? new KategoriTahmini(ad, Math.Round(guven, 2)) : null;
        }
    }

    internal static List<EgitimOrnegi> HazirOrnekler()
    {
        using var akis = typeof(KategoriTahminci).Assembly.GetManifestResourceStream("hazir-ornekler")!;
        using var okuyucu = new StreamReader(akis);
        var sonuc = new List<EgitimOrnegi>();
        var (kategori, tur) = ("", KategoriTuru.Gider);
        while (okuyucu.ReadLine() is { } satir)
        {
            if (satir.Length == 0 || satir[0] == '#') continue;
            if (satir[0] == '[')
            {
                kategori = satir.Trim('[', ']', '+');
                tur = satir[1] == '+' ? KategoriTuru.Gelir : KategoriTuru.Gider;
            }
            else sonuc.Add(new EgitimOrnegi(satir, kategori, tur));
        }
        return sonuc;
    }

    /// <summary>Eğitilmiş tek bir sınıflandırıcı. Gelir ve gider için ayrı ayrı kurulur.</summary>
    private sealed class Model
    {
        private readonly PredictionEngine<Girdi, Cikti> _motor;

        private Model(PredictionEngine<Girdi, Cikti> motor) => _motor = motor;

        public static Model Egit(IEnumerable<(EgitimOrnegi Ornek, float Agirlik)> ornekler)
        {
            // Sabit tohum: aynı veriyle her eğitim aynı modeli verir.
            var ml = new MLContext(seed: 219);
            var veri = ml.Data.LoadFromEnumerable(ornekler
                .Select(o => new Girdi { Metin = MetinTemizleyici.Temizle(o.Ornek.Aciklama), Kategori = o.Ornek.KategoriAdi, Agirlik = o.Agirlik })
                .Where(g => g.Metin.Length > 0));

            var hat = ml.Transforms.Conversion.MapValueToKey("Etiket", nameof(Girdi.Kategori))
                .Append(ml.Transforms.Text.FeaturizeText("Ozellikler", new TextFeaturizingEstimator.Options
                {
                    WordFeatureExtractor = new WordBagEstimator.Options { NgramLength = 2, UseAllLengths = true },
                    CharFeatureExtractor = new WordBagEstimator.Options { NgramLength = 4, UseAllLengths = false }
                }, nameof(Girdi.Metin)))
                .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy(new Microsoft.ML.Trainers.SdcaMaximumEntropyMulticlassTrainer.Options
                {
                    LabelColumnName = "Etiket",
                    FeatureColumnName = "Ozellikler",
                    ExampleWeightColumnName = nameof(Girdi.Agirlik),
                    L2Regularization = 0.0001f,
                    MaximumNumberOfIterations = 100,
                    NumberOfThreads = 1
                }))
                .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));
            return new Model(ml.Model.CreatePredictionEngine<Girdi, Cikti>(hat.Fit(veri)));
        }

        public (string Kategori, float Guven) Tahmin(string metin)
        {
            var cikti = _motor.Predict(new Girdi { Metin = metin });
            return (cikti.Kategori, cikti.Olasiliklar.Max());
        }
    }

    private sealed class Girdi
    {
        public string Metin { get; set; } = "";
        public string Kategori { get; set; } = "";
        public float Agirlik { get; set; } = 1;
    }

    private sealed class Cikti
    {
        [ColumnName("PredictedLabel")] public string Kategori { get; set; } = "";
        [ColumnName("Score")] public float[] Olasiliklar { get; set; } = [];
    }
}
