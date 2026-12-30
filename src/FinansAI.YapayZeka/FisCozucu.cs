using System.Globalization;
using System.Text.RegularExpressions;
using FinansAI.YapayZeka.Kategori;

namespace FinansAI.YapayZeka;

/// <summary>Fişten okunabilen bilgiler. Bulunamayan alan null kalır; uydurma değer yazılmaz.</summary>
public sealed record FisBilgisi(string? Isyeri, DateOnly? Tarih, decimal? Tutar)
{
    public bool Bos => Isyeri is null && Tarih is null && Tutar is null;
}

/// <summary>Fotoğrafta tanınan bir sözcük ve sol üst köşesine göre yeri (piksel).</summary>
public readonly record struct OkunanKelime(string Metin, double X, double Y, double En, double Boy)
{
    public double OrtaX => X + En / 2;
    public double OrtaY => Y + Boy / 2;
}

/// <summary>
/// Fotoğraftan çıkarılan düz yazıda iş yerini, tarihi ve ödenen toplamı bulur. Yazı tanıma kusurlu
/// olabildiği için (O yerine 0, virgül yerine nokta gibi) kurallar buna göre esnektir.
/// </summary>
public static partial class FisCozucu
{
    /// <summary>Toplamı gösteren sözcükler, güvenilirden az güvenilire.</summary>
    private static readonly string[][] _toplamAdlari = [["genel toplam", "odenecek", "odenen"], ["toplam", "toplan", "t0plam"], ["tutar", "nakit", "kredi karti", "kredi"]];

    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] _toplamDegil = ["kdv", "ara toplam", "indirim", "para ustu", "topkdv", "matrah", "puan"];

    private static readonly string[] _isyeriDegil = ["tarih", "saat", "fis", "fatura", "vergi", "mersis", "tel", "adres", "kasa", "kasiyer", "tesekkur", "hosgeldiniz", "hos geldiniz", "ettn", "e arsiv", "bilgi fisi", "musteri"];

    public static FisBilgisi Coz(string metin, DateOnly bugun)
    {
        var satirlar = metin.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new FisBilgisi(IsyeriBul(satirlar), TarihBul(metin, bugun), TutarBul(satirlar));
    }

    /// <summary>
    /// Sözcükleri konumlarına göre satırlara toplar. Yazı tanıma, "TOPLAM" ile karşısındaki tutarı ayrı
    /// parçalar olarak verir; aynı hizadakiler birleştirilmezse tutarın neye ait olduğu anlaşılmaz.
    /// </summary>
    /// <param name="parcalar">Yazı tanımanın bulduğu parçalar; her biri yan yana duran sözcüklerden oluşur.</param>
    public static string SatirlaraTopla(IEnumerable<IReadOnlyList<OkunanKelime>> parcalar)
    {
        var liste = parcalar.Where(p => p.Count > 0).ToList();
        var egim = Egim(liste);
        var satirlar = new List<(double Orta, double Boy, List<OkunanKelime> Kelimeler)>();
        foreach (var kelime in liste.SelectMany(p => p).OrderBy(Hiza))
        {
            var i = satirlar.FindLastIndex(s => Math.Abs(s.Orta - Hiza(kelime)) < Math.Max(s.Boy, kelime.Boy) * 0.6);
            if (i < 0) satirlar.Add((Hiza(kelime), kelime.Boy, [kelime]));
            else satirlar[i].Kelimeler.Add(kelime);
        }
        return string.Join('\n', satirlar.OrderBy(s => s.Orta).Select(s => string.Join(' ', s.Kelimeler.OrderBy(k => k.X).Select(k => k.Metin))));

        // Eğri çekilmiş fotoğrafta sağdaki tutar bir satır aşağıda ya da yukarıda görünür; eğim kadar geri alınır.
        double Hiza(OkunanKelime k) => k.OrtaY - egim * k.OrtaX;
    }

    /// <summary>Yazının eğimi: aynı parçadaki ilk ve son sözcüğün yükseklik farkından, bütün parçaların ortancası.</summary>
    private static double Egim(IEnumerable<IReadOnlyList<OkunanKelime>> parcalar)
    {
        var egimler = parcalar.Where(p => p[^1].OrtaX - p[0].OrtaX > p[0].Boy * 2)
            .Select(p => (p[^1].OrtaY - p[0].OrtaY) / (p[^1].OrtaX - p[0].OrtaX)).ToList();
        return egimler.Count == 0 ? 0 : HarcamaTahmincisi.Ortanca(egimler);
    }

    private static string? IsyeriBul(IEnumerable<string> satirlar)
    {
        foreach (var satir in satirlar.Take(6))
        {
            var sade = Sade(satir);
            if (sade.Count(char.IsLetter) < 3 || satir.Count(char.IsDigit) > satir.Length / 3 || _isyeriDegil.Any(sade.Contains)) continue;
            return Duzelt(satir.Length > 60 ? satir[..60] : satir);
        }
        return null;

        // Türkçe dil paketi olmayan Windows "MİGROS"u "MiGROS" okur; büyük harfli adda küçük harf kalmaz.
        static string Duzelt(string ad) => ad.Count(char.IsUpper) > ad.Count(char.IsLower) ? ad.ToUpper(_tr) : ad;
    }

    private static DateOnly? TarihBul(string metin, DateOnly bugun)
    {
        foreach (Match m in TarihKalibi().Matches(metin))
        {
            var yil = int.Parse(m.Groups[3].Value);
            if (yil < 100) yil += 2000;
            var (gun, ay) = (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
            if (ay is < 1 or > 12 || gun < 1 || yil < 2000 || yil > 2100 || gun > DateTime.DaysInMonth(yil, ay)) continue;
            var tarih = new DateOnly(yil, ay, gun);
            // Gelecekteki ya da çok eski bir tarih büyük olasılıkla yanlış okunmuştur.
            if (tarih <= bugun.AddDays(1) && tarih > bugun.AddYears(-3)) return tarih;
        }
        return null;
    }

    private static decimal? TutarBul(IReadOnlyList<string> satirlar)
    {
        foreach (var adlar in _toplamAdlari)
            for (var i = satirlar.Count - 1; i >= 0; i--)
            {
                var sade = Sade(satirlar[i]);
                if (!adlar.Any(sade.Contains) || _toplamDegil.Any(sade.Contains)) continue;
                // Sağa yaslı tutar bazen bir alt satıra ayrı yazı olarak düşer.
                var tutar = SonTutar(satirlar[i]);
                if (tutar is null && i + 1 < satirlar.Count && !satirlar[i + 1].Any(char.IsLetter)) tutar = SonTutar(satirlar[i + 1]);
                if (tutar is not null) return tutar;
            }
        return null;
    }

    private static decimal? SonTutar(string satir)
    {
        // Yazı tanıma sıfırı "o" okuyabilir ("59,oo") ve virgülü kaçırabilir ("284 75").
        satir = SifirKalibi().Replace(satir, m => new string('0', m.Length));
        var eslesme = TutarKalibi().Matches(satir).LastOrDefault() ?? VirgulsuzKalibi().Matches(satir).LastOrDefault();
        if (eslesme is null) return null;
        var tam = eslesme.Groups[1].Value.Replace(".", "").Replace(",", "").Replace(" ", "");
        return decimal.TryParse($"{tam}.{eslesme.Groups[2].Value}", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var tutar) && tutar > 0 ? tutar : null;
    }

    private static string Sade(string metin) => MetinTemizleyici.HarfleriSadelestir(metin);

    [GeneratedRegex(@"\b(\d{1,2})\s?[./\-]\s?(\d{1,2})\s?[./\-]\s?(\d{4}|\d{2})\b")]
    private static partial Regex TarihKalibi();

    [GeneratedRegex(@"(?<=[\d.,] ?)[oOøØ]{1,2}(?!\p{L})")]
    private static partial Regex SifirKalibi();

    [GeneratedRegex(@"\b(\d{1,4}) (\d{2})$")]
    private static partial Regex VirgulsuzKalibi();

    /// <summary>Kuruşu olan sayılar: 1.234,56 ya da 45.90 ya da "1 234,50".</summary>
    [GeneratedRegex(@"(\d{1,3}(?:[., ]\d{3})+|\d+)\s?[.,]\s?(\d{2})(?!\d)")]
    private static partial Regex TutarKalibi();
}
