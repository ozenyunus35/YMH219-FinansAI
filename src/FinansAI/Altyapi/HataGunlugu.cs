using FinansAI.Veri;

namespace FinansAI.Altyapi;

/// <summary>Beklenmeyen hataların teknik ayrıntısını dosyaya yazar. Kullanıcı verisi yazılmaz.</summary>
public static class HataGunlugu
{
    private const long EnBuyukBoyut = 1_000_000;

    private static readonly Lock _kilit = new();

    public static string Yol { get; private set; } = "";

    public static void Kur(UygulamaYollari yollar) => Yol = Path.Combine(yollar.Klasor, "hata.log");

    public static void Yaz(Exception hata)
    {
        if (Yol.Length == 0) return;
        lock (_kilit)
        {
            try
            {
                if (File.Exists(Yol) && new FileInfo(Yol).Length > EnBuyukBoyut)
                    File.Move(Yol, Yol + ".eski", overwrite: true);
                File.AppendAllText(Yol, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {hata}{Environment.NewLine}{Environment.NewLine}");
            }
            catch (IOException)
            {
                // Günlük yazılamıyorsa yapılacak bir şey yok; asıl hata kullanıcıya yine gösterilir.
            }
        }
    }
}
