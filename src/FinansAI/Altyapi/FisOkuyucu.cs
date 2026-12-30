using System.Runtime.InteropServices.WindowsRuntime;
using FinansAI.Core.Ortak;
using FinansAI.YapayZeka;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace FinansAI.Altyapi;

/// <summary>
/// Fiş fotoğrafını okur. Yazı tanımayı Windows'un kendi bileşeni yapar: internet gerekmez,
/// fotoğraf bilgisayardan çıkmaz ve ücreti yoktur.
/// </summary>
public sealed class FisOkuyucu(TimeProvider saat)
{
    /// <summary>Küçük fotoğraflarda ince fiş yazısı tanınmaz; kısa kenar en az bu kadar piksele büyütülür.</summary>
    private const double EnAzKenar = 1000;

    public static readonly string[] Uzantilar = [".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".heic", ".webp"];

    public async Task<FisBilgisi> OkuAsync(Stream fotograf) => FisCozucu.Coz(await MetniOkuAsync(fotograf), saat.Bugun());

    /// <summary>Fotoğraftaki yazıyı, fişteki satır düzeniyle verir.</summary>
    public static async Task<string> MetniOkuAsync(Stream fotograf)
    {
        var tanima = Tanima() ?? throw new FisOkumaHatasi("Windows'unda yazı tanıma bileşeni kurulu değil.\nAyarlar > Zaman ve dil > Dil bölümünden Türkçe için \"Optik karakter tanıma\"yı ekleyebilirsin.");
        using var resim = await ResmiAcAsync(fotograf);
        var sonuc = await tanima.RecognizeAsync(resim);
        return FisCozucu.SatirlaraTopla(sonuc.Lines.Select(s => s.Words
            .Select(k => new OkunanKelime(k.Text, k.BoundingRect.X, k.BoundingRect.Y, k.BoundingRect.Width, k.BoundingRect.Height)).ToList()));
    }

    /// <summary>Türkçe varsa o, yoksa Windows'un kurulu dillerinden biri; rakamlar her dilde aynı okunur.</summary>
    private static OcrEngine? Tanima() =>
        OcrEngine.TryCreateFromLanguage(new Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages()
        ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();

    private static async Task<SoftwareBitmap> ResmiAcAsync(Stream fotograf)
    {
        using var bellek = new MemoryStream();
        await fotograf.CopyToAsync(bellek);
        bellek.Position = 0;
        using var akis = bellek.AsRandomAccessStream();
        BitmapDecoder cozucu;
        try
        {
            cozucu = await BitmapDecoder.CreateAsync(akis);
        }
        catch (Exception hata) when (hata is not OperationCanceledException)
        {
            throw new FisOkumaHatasi("Bu dosya bir fotoğraf olarak açılamadı. JPG ya da PNG dene.", hata);
        }
        var (en, boy) = ((double)cozucu.PixelWidth, (double)cozucu.PixelHeight);
        var olcek = Math.Min(Math.Max(1, EnAzKenar / Math.Min(en, boy)), OcrEngine.MaxImageDimension / Math.Max(en, boy));
        var donusum = new BitmapTransform { ScaledWidth = (uint)(en * olcek), ScaledHeight = (uint)(boy * olcek), InterpolationMode = BitmapInterpolationMode.Fant };
        // Telefon fotoğrafı yan kaydedip yönünü ayrıca yazar; okumadan önce doğru yöne çevrilir.
        return await cozucu.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, donusum, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
    }
}
