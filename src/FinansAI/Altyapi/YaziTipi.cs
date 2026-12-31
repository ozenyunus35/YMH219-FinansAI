using System.Collections.Concurrent;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using DevExpress.Drawing;

namespace FinansAI.Altyapi;

/// <summary>
/// Programa gömülü yazı tiplerini (Inter ailesi) yükler. Bilgisayara kurulmaları gerekmez;
/// hem elle çizilen bölümler hem DevExpress bileşenleri hem de PDF raporlar aynı yazıyı kullanır.
/// </summary>
public static class YaziTipi
{
    private const string Yedek = "Segoe UI";

    private static readonly PrivateFontCollection _aileler = new();
    private static readonly ConcurrentDictionary<(string Aile, float Piksel), Font> _onbellek = new();
    private static bool _yuklendi;

    /// <summary>Gövde yazısı.</summary>
    public static Font Metin(float piksel) => Al("FinansAI Metin", piksel);

    /// <summary>Biraz daha kalın gövde yazısı: düğmeler, adlar, sekmeler.</summary>
    public static Font Orta(float piksel) => Al("FinansAI Orta", piksel);

    /// <summary>Başlıklar ve büyük sayılar.</summary>
    public static Font Baslik(float piksel) => Al("FinansAI Baslik", piksel);

    /// <summary>DevExpress bileşenleri için punto cinsinden yazı; DPI'a göre kendileri büyütür.</summary>
    public static Font Punto(string aile, float punto) => new(Aile("FinansAI " + aile), punto, FontStyle.Regular, GraphicsUnit.Point);

    public static void Yukle()
    {
        if (_yuklendi) return;
        _yuklendi = true;
        foreach (var ad in new[] { "metin", "orta", "baslik" })
        {
            using var akis = typeof(YaziTipi).Assembly.GetManifestResourceStream("yazi." + ad)
                ?? throw new InvalidOperationException($"\"{ad}\" yazı tipi programda bulunamadı.");
            var veri = new byte[akis.Length];
            akis.ReadExactly(veri);

            // GDI+ bu belleği uygulama kapanana kadar okur; bu yüzden bilerek serbest bırakılmaz.
            var bellek = Marshal.AllocCoTaskMem(veri.Length);
            Marshal.Copy(veri, 0, bellek, veri.Length);
            _aileler.AddMemoryFont(bellek, veri.Length);
            AddFontMemResourceEx(bellek, (uint)veri.Length, IntPtr.Zero, out _);
            // Wine, DevExpress'in yazı tipi yükleme biçimini desteklemez; orada yazı tipleri paket hazırlanırken sisteme kurulur.
            if (!CalismaOrtami.Wine) DXFontRepository.Instance.AddFont(new MemoryStream(veri));
        }
    }

    private static Font Al(string aile, float piksel) =>
        _onbellek.GetOrAdd((aile, piksel), a => new Font(Aile(a.Aile), a.Piksel, FontStyle.Regular, GraphicsUnit.Pixel));

    private static FontFamily Aile(string ad) => _aileler.Families.FirstOrDefault(f => f.Name == ad) ?? new FontFamily(Yedek);

    [DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(IntPtr veri, uint boyut, IntPtr ayrilmis, out uint adet);
}
