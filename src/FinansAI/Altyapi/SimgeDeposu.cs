using System.Collections.Concurrent;
using System.Text;
using DevExpress.Utils.Svg;

namespace FinansAI.Altyapi;

/// <summary>Programa gömülü SVG simgelerini istenen renkle verir. Vektör oldukları için her çözünürlükte nettirler.</summary>
public static class SimgeDeposu
{
    private static readonly ConcurrentDictionary<(string Ad, int Renk), SvgImage> _onbellek = new();

    public static SvgImage Al(string ad, Color renk) => _onbellek.GetOrAdd((ad, renk.ToArgb()), Yukle);

    private static SvgImage Yukle((string Ad, int Renk) anahtar)
    {
        using var akis = typeof(SimgeDeposu).Assembly.GetManifestResourceStream("simge." + anahtar.Ad)
            ?? throw new ArgumentException($"\"{anahtar.Ad}\" adında bir simge yok.");
        using var okuyucu = new StreamReader(akis);
        var svg = okuyucu.ReadToEnd().Replace("currentColor", ColorTranslator.ToHtml(Color.FromArgb(anahtar.Renk)));
        using var bellek = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(bellek);
    }
}
