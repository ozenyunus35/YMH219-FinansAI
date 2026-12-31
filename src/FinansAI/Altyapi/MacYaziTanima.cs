using System.Diagnostics;
using System.Globalization;
using FinansAI.Core.Ortak;
using FinansAI.YapayZeka;

namespace FinansAI.Altyapi;

/// <summary>
/// Program Mac'te açıldığında fişi macOS'un kendi yazı tanımasına okutur. İşi, paketin içindeki küçük
/// "fis-oku" yardımcısı yapar (kurulum/mac-fis-oku.swift). Fotoğraf bilgisayardan çıkmaz, iş bitince silinir.
/// </summary>
public sealed class MacYaziTanima : IYaziTanima
{
    private static readonly TimeSpan _enCok = TimeSpan.FromSeconds(20);

    /// <summary>Paketi açan betik, yardımcının ve kullanıcının geçici klasörünün yerini bu değişkenlerle bildirir.</summary>
    private static readonly string? _yardimci = Environment.GetEnvironmentVariable("FINANSAI_FIS_OKU"), _gecici = Environment.GetEnvironmentVariable("FINANSAI_GECICI");

    public static bool Kullanilabilir => CalismaOrtami.Wine && _yardimci is not null && _gecici is not null && File.Exists(Dosya(_yardimci));

    public async Task<IReadOnlyList<IReadOnlyList<OkunanKelime>>> TaniAsync(Stream fotograf)
    {
        var ad = $"{_gecici!.TrimEnd('/')}/finansai-fis-{Guid.NewGuid():N}";
        var (resim, sonuc) = (Dosya(ad + ".resim"), Dosya(ad + ".txt"));
        try
        {
            await using (var dosya = File.Create(resim)) await fotograf.CopyToAsync(dosya);
            using var surec = Process.Start(new ProcessStartInfo(Dosya(_yardimci!), [ad + ".resim", ad + ".txt"]) { UseShellExecute = false });
            // Wine, Mac programının bittiğini bildirmez; yardımcı sonucu tek seferde yazdığı için dosyanın çıkması beklenir.
            var sure = Stopwatch.StartNew();
            while (!File.Exists(sonuc))
            {
                if (sure.Elapsed > _enCok) throw new FisOkumaHatasi("Fiş okunamadı. Fotoğrafı JPG ya da PNG olarak yeniden dene.");
                await Task.Delay(60);
            }
            return Coz(await File.ReadAllLinesAsync(sonuc));
        }
        finally
        {
            File.Delete(resim);
            File.Delete(sonuc);
        }
    }

    private static List<IReadOnlyList<OkunanKelime>> Coz(string[] satirlar) =>
        [.. satirlar.Select(s => s.Split('\t')).Where(p => p.Length == 6).GroupBy(p => p[0]).Select(g => (IReadOnlyList<OkunanKelime>)
            [.. g.Select(p => new OkunanKelime(p[5], Sayi(p[1]), Sayi(p[2]), Sayi(p[3]), Sayi(p[4])))])];

    private static double Sayi(string metin) => double.Parse(metin, CultureInfo.InvariantCulture);

    /// <summary>Mac'in dosya sistemi Wine'da Z: sürücüsüdür.</summary>
    private static string Dosya(string macYolu) => "Z:" + macYolu.Replace('/', '\\');
}
