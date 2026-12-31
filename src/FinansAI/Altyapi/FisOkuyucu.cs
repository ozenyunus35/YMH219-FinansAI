using System.Runtime.InteropServices;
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
    /// <summary>Kısa kenar bu aralığa getirilir: küçük fotoğrafta ince yazı tanınmaz, çok büyüğü yalnızca yavaşlatır.</summary>
    private const double EnAzKenar = 1100, EnCokKenar = 1700;

    public static readonly string[] Uzantilar = [".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".heic", ".webp"];

    public async Task<FisBilgisi> OkuAsync(Stream fotograf) => FisCozucu.Coz(await MetniOkuAsync(fotograf), saat.Bugun());

    /// <summary>Fotoğraftaki yazıyı, fişteki satır düzeniyle verir.</summary>
    public static async Task<string> MetniOkuAsync(Stream fotograf)
    {
        var tanima = Tanima() ?? throw new FisOkumaHatasi("Windows'unda yazı tanıma bileşeni kurulu değil.\nAyarlar > Zaman ve dil > Dil bölümünden Türkçe için \"Optik karakter tanıma\"yı ekleyebilirsin.");
        var (gri, en, boy) = await GriTonlaAcAsync(fotograf);
        await Task.Run(() => FisGoruntusu.YildizlariSil(gri, en, boy));
        using var resim = SoftwareBitmap.CreateCopyFromBuffer(gri.AsBuffer(), BitmapPixelFormat.Gray8, en, boy);
        var sonuc = await tanima.RecognizeAsync(resim);
        return FisCozucu.SatirlaraTopla(sonuc.Lines.Select(s => s.Words
            .Select(k => new OkunanKelime(k.Text, k.BoundingRect.X, k.BoundingRect.Y, k.BoundingRect.Width, k.BoundingRect.Height)).ToList()));
    }

    /// <summary>Türkçe varsa o, yoksa Windows'un kurulu dillerinden biri; rakamlar her dilde aynı okunur.</summary>
    private static OcrEngine? Tanima()
    {
        try
        {
            return OcrEngine.TryCreateFromLanguage(new Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();
        }
        catch (Exception hata) when (hata is COMException or TypeLoadException or NotImplementedException)
        {
            // Bileşen bazı Windows sürümlerinde (N, sunucu) ve Wine'da hiç yoktur; fiş okuma dışındaki her şey çalışmayı sürdürür.
            return null;
        }
    }

    private static async Task<(byte[] Gri, int En, int Boy)> GriTonlaAcAsync(Stream fotograf)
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
        var (kisa, uzun) = ((double)Math.Min(cozucu.PixelWidth, cozucu.PixelHeight), (double)Math.Max(cozucu.PixelWidth, cozucu.PixelHeight));
        var olcek = Math.Min(Math.Clamp(1, EnAzKenar / kisa, Math.Max(EnAzKenar, EnCokKenar) / kisa), OcrEngine.MaxImageDimension / uzun);
        var (en, boy) = ((int)(cozucu.PixelWidth * olcek), (int)(cozucu.PixelHeight * olcek));
        var donusum = new BitmapTransform { ScaledWidth = (uint)en, ScaledHeight = (uint)boy, InterpolationMode = BitmapInterpolationMode.Fant };
        // Telefon fotoğrafı yan kaydedip yönünü ayrıca yazar; okumadan önce doğru yöne çevrilir.
        var veri = await cozucu.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, donusum, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        if (cozucu.OrientedPixelWidth != cozucu.PixelWidth) (en, boy) = (boy, en);

        var renkli = veri.DetachPixelData();
        var gri = new byte[en * boy];
        for (var i = 0; i < gri.Length; i++) gri[i] = (byte)((renkli[4 * i] * 29 + renkli[4 * i + 1] * 150 + renkli[4 * i + 2] * 77) >> 8);
        return (gri, en, boy);
    }
}
