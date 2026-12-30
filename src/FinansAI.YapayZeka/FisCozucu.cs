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
    private static readonly string[][] _toplamAdlari = [["genel toplam", "odenecek"], ["toplam", "toplan", "t0plam", "toplami"], ["tutar", "tutari", "odenen", "kredi karti", "kredi", "nakit"]];

    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] _toplamDegil = ["kdv", "ara toplam", "indirim", "para ustu", "topkdv", "matrah", "puan", "taksit", "kalem"];

    private static readonly string[] _isyeriDegil = ["tarih", "tarihi", "saat", "fis", "fatura", "vergi", "mersis", "tel", "telefon", "adres", "kasa", "kasiyer", "tesekkur", "tesekkurler", "hosgeldiniz", "hos geldiniz",
        "ettn", "e arsiv", "musteri", "toplam", "tutar", "akbank", "garanti", "bbva", "yapi kredi", "ziraat bankasi", "is bankasi", "vakifbank", "halkbank", "qnb", "denizbank"];

    public static FisBilgisi Coz(string metin, DateOnly bugun)
    {
        var satirlar = metin.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new FisBilgisi(IsyeriBul(satirlar), TarihBul(satirlar, bugun), TutarBul(satirlar));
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

    private static string? IsyeriBul(IReadOnlyList<string> satirlar)
    {
        // Kart slibinde ilk satır banka adıdır; iş yeri ayrıca "ÜYE İŞYERİ:" diye yazar.
        foreach (var satir in satirlar)
            if (IsyeriKalibi().Match(satir) is { Success: true } m) return Duzelt(m.Groups[1].Value);
        foreach (var satir in satirlar.Take(6))
        {
            var sade = Sade(satir);
            var kisaAd = KisaAdKalibi().IsMatch(satir);
            if (!kisaAd && (sade.Count(char.IsLetter) < 3 || satir.Count(char.IsDigit) > satir.Length / 3) || Gecer(sade, _isyeriDegil)) continue;
            return Duzelt(satir);
        }
        return null;

        // Türkçe dil paketi olmayan Windows "MİGROS"u "MiGROS" okur; büyük harfli adda küçük harf kalmaz.
        static string Duzelt(string ad)
        {
            ad = ad.Length > 60 ? ad[..60] : ad;
            return ad.Count(char.IsUpper) > ad.Count(char.IsLower) ? ad.ToUpper(_tr) : ad;
        }
    }

    private static DateOnly? TarihBul(IReadOnlyList<string> satirlar, DateOnly bugun)
    {
        // Faturada dönem ve son ödeme tarihi de yazar; önce "tarih" diye adı konmuş satıra bakılır.
        return satirlar.Where(s => Gecer(Sade(s), ["tarih", "tarihi"]) && !Gecer(Sade(s), ["donem", "son odeme"])).Concat(satirlar.Where(s => !Gecer(Sade(s), ["donem", "son odeme"])))
            .SelectMany(Tarihler).FirstOrDefault(t => t <= bugun.AddDays(1) && t > bugun.AddYears(-3)) is var tarih && tarih != default ? tarih : null;

        // Gelecekteki ya da çok eski bir tarih büyük olasılıkla yanlış okunmuştur; yukarıda elenir.
        static IEnumerable<DateOnly> Tarihler(string satir)
        {
            foreach (Match m in TarihKalibi().Matches(satir))
                if (Kur(m.Groups[3].Value, m.Groups[2].Value, m.Groups[1].Value) is { } t) yield return t;
            foreach (Match m in IsoTarihKalibi().Matches(satir))
                if (Kur(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value) is { } t) yield return t;
        }

        static DateOnly? Kur(string yilMetni, string ayMetni, string gunMetni)
        {
            var (yil, ay, gun) = (int.Parse(yilMetni), int.Parse(ayMetni), int.Parse(gunMetni));
            if (yil < 100) yil += 2000;
            return ay is >= 1 and <= 12 && yil is >= 2000 and <= 2100 && gun >= 1 && gun <= DateTime.DaysInMonth(yil, ay) ? new DateOnly(yil, ay, gun) : null;
        }
    }

    private static decimal? TutarBul(IReadOnlyList<string> satirlar)
    {
        foreach (var adlar in _toplamAdlari)
            for (var i = satirlar.Count - 1; i >= 0; i--)
            {
                // "KDV DAHİL TOPLAM" bir toplamdır, "TOPLAM KDV" değildir.
                var sade = Sade(satirlar[i]).Replace("kdv dahil", "").Replace("vergiler dahil", "");
                if (!Gecer(sade, adlar) || Gecer(sade, _toplamDegil)) continue;
                // Sağa yaslı tutar bazen bir alt satıra ayrı yazı olarak düşer.
                var tutar = SonTutar(satirlar[i]);
                if (tutar is null && i + 1 < satirlar.Count && !satirlar[i + 1].Any(char.IsLetter)) tutar = SonTutar(satirlar[i + 1]);
                if (tutar is null) continue;
                // Toplam okunamadıysa verilen nakitten para üstü çıkarılır.
                var ustu = Gecer(sade, ["nakit"]) ? satirlar.Where(s => Gecer(Sade(s), ["para ustu"])).Select(SonTutar).FirstOrDefault() : null;
                return ustu < tutar ? tutar - ustu : tutar;
            }
        return null;
    }

    /// <summary>Sözcükleri bütün olarak arar; "ofis" içindeki "fis", "otel" içindeki "tel" sayılmaz.</summary>
    private static bool Gecer(string sade, string[] sozcukler)
    {
        var metin = $" {string.Concat(sade.Select(c => char.IsLetterOrDigit(c) ? c : ' '))} ";
        while (metin.Contains("  ")) metin = metin.Replace("  ", " ");
        return sozcukler.Any(s => metin.Contains($" {s} ", StringComparison.Ordinal));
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

    [GeneratedRegex(@"\b(20\d{2})-(\d{2})-(\d{2})\b")]
    private static partial Regex IsoTarihKalibi();

    [GeneratedRegex(@"[İIiı][ŞSşs]\s?[Yy][Ee][Rr][İIiı]\s*(?:ADI|Adı)?\s*:\s*(\S.{2,})")]
    private static partial Regex IsyeriKalibi();

    /// <summary>A101 gibi, çoğu rakam olan mağaza adları.</summary>
    [GeneratedRegex(@"^[A-ZÇĞİÖŞÜ]\d{3}\b")]
    private static partial Regex KisaAdKalibi();

    [GeneratedRegex(@"(?<=[\d.,] ?)[oOøØ]{1,2}(?!\p{L})")]
    private static partial Regex SifirKalibi();

    [GeneratedRegex(@"\b(\d{1,4}) (\d{2})$")]
    private static partial Regex VirgulsuzKalibi();

    /// <summary>Kuruşu olan sayılar: 1.234,56 ya da 45.90 ya da "1 234,50".</summary>
    [GeneratedRegex(@"(\d{1,3}(?:[., ]\d{3})+|\d+)\s?[.,]\s?(\d{2})(?!\d)")]
    private static partial Regex TutarKalibi();
}
