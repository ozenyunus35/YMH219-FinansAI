using System.Globalization;
using FinansAI.Core.Ortak;

namespace FinansAI.Core.Ekstre;

/// <summary>Banka dökümündeki tek satır. Harcamalarda tutar eksi, para girişlerinde artıdır.</summary>
public sealed record EkstreSatiri(DateOnly Tarih, string Aciklama, decimal Tutar);

/// <param name="Atlanan">Tarihi ya da tutarı okunamadığı için alınmayan satır sayısı.</param>
public sealed record EkstreSonucu(IReadOnlyList<EkstreSatiri> Satirlar, int Atlanan);

/// <summary>
/// Banka dökümü okuma adımlarının iskeleti. Dosya biçimine özgü olan tek adım
/// <see cref="HucreleriOku"/>; başlık bulma, tarih ve tutar çözme bütün biçimlerde ortaktır.
/// </summary>
public abstract class EkstreOkuyucu
{
    private const int BaslikAranacakSatir = 40;
    private const int EnCokSatir = 20_000;

    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] _tarihAdlari = ["işlem tarihi", "tarih", "date", "valör"];
    private static readonly string[] _aciklamaAdlari = ["açıklama", "işlem açıklaması", "işlem", "description", "detay"];
    private static readonly string[] _tutarAdlari = ["işlem tutarı", "tutar", "amount", "tutar (tl)"];
    private static readonly string[] _borcAdlari = ["borç", "giden", "çıkan", "debit"];
    private static readonly string[] _alacakAdlari = ["alacak", "gelen", "giren", "credit"];


    /// <summary>Tutarın yönünü ayrı bir sütunda B ya da A harfiyle veren dökümler.</summary>
    private static readonly string[] _yonAdlari = ["borç/alacak", "borç / alacak", "b/a", "borç alacak"];

    private static readonly string[] _adliTarihBicimleri = ["d MMMM yyyy", "d MMM yyyy", "d.MMM.yyyy", "d-MMM-yyyy", "d.MMMM.yyyy"];

    private static readonly string[] _tarihBicimleri =
        ["dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "dd.MM.yy"];

    /// <summary>Noktasıyla birlikte dosya uzantıları.</summary>
    public abstract IReadOnlyCollection<string> Uzantilar { get; }

    protected abstract IEnumerable<string[]> HucreleriOku(Stream dosya);

    public EkstreSonucu Oku(Stream dosya)
    {
        var tablo = HucreleriOku(dosya).Take(EnCokSatir).ToList();
        var (baslikSatiri, sutunlar) = BasligiBul(tablo);
        var satirlar = new List<EkstreSatiri>();
        var atlanan = 0;
        foreach (var hucreler in tablo.Skip(baslikSatiri + 1))
        {
            if (hucreler.All(string.IsNullOrWhiteSpace)) continue;
            if (SatiriCoz(hucreler, sutunlar) is { } satir) satirlar.Add(satir);
            else atlanan++;
        }
        if (satirlar.Count == 0)
            throw new DogrulamaHatasi("Dosya", "Dosyada okunabilen bir işlem bulunamadı.");
        return new EkstreSonucu(satirlar, atlanan);
    }

    /// <summary>"1.234,56", "1,234.56", "-250,00 TL", "(99.90)" ve "100,00-" biçimlerini tanır.</summary>
    public static decimal? TutarCoz(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var eksi = metin.Contains('-') || metin.Contains('−') || (metin.Contains('(') && metin.Contains(')'));
        var temiz = string.Concat(metin.Where(c => char.IsAsciiDigit(c) || c is '.' or ','));
        if (!temiz.Any(char.IsAsciiDigit)) return null;

        // Son ayraçtan sonra bir ya da iki hane varsa o ondalık ayracıdır, diğerleri binlik ayracı.
        var son = temiz.LastIndexOfAny(['.', ',']);
        var ondalik = son >= 0 && temiz.Length - son - 1 is 1 or 2;
        var rakam = string.Concat((ondalik ? temiz[..son] : temiz).Where(char.IsAsciiDigit));
        if (ondalik) rakam += "." + temiz[(son + 1)..];
        if (!decimal.TryParse(rakam, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var tutar)) return null;
        return eksi ? -tutar : tutar;
    }

    public static DateOnly? TarihCoz(string? metin)
    {
        // "30.12.2026 14:05" gibi saatli değerlerde yalnızca ilk parça tarihtir.
        var temiz = metin?.Trim().Split(' ', 'T')[0];
        if (metin is not null && metin.Any(char.IsLetter))
        {
            var parca = string.Join(' ', metin.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3));
            foreach (var aday in new[] { parca, parca.Split(' ')[0] })
                if (DateOnly.TryParseExact(aday, _adliTarihBicimleri, _tr, DateTimeStyles.None, out var adli) && adli.Year is >= 2000 and <= 2100) return adli;
        }
        return DateOnly.TryParseExact(temiz, _tarihBicimleri, CultureInfo.InvariantCulture, DateTimeStyles.None, out var tarih)
               && tarih.Year is >= 2000 and <= 2100 ? tarih : null;
    }

    private static EkstreSatiri? SatiriCoz(string[] h, Sutunlar s)
    {
        if (TarihCoz(Hucre(h, s.Tarih)) is not { } tarih) return null;
        var tutar = s.Tutar >= 0
            ? TutarCoz(Hucre(h, s.Tutar))
            : Math.Abs(TutarCoz(Hucre(h, s.Alacak)) ?? 0) - Math.Abs(TutarCoz(Hucre(h, s.Borc)) ?? 0);
        if (tutar is null or 0) return null;
        if (s.Tutar >= 0 && Hucre(h, s.Yon)?.Trim() is { Length: > 0 } yon)
            tutar = char.ToUpper(yon[0], _tr) switch { 'B' => -Math.Abs(tutar.Value), 'A' => Math.Abs(tutar.Value), _ => tutar };
        var aciklama = string.Join(' ', (Hucre(h, s.Aciklama) ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (aciklama.Length == 0) aciklama = "Açıklamasız işlem";
        return new EkstreSatiri(tarih, aciklama.Length > 200 ? aciklama[..200] : aciklama, Math.Round(tutar.Value, 2));
    }

    private static (int Satir, Sutunlar Sutunlar) BasligiBul(List<string[]> tablo)
    {
        for (var i = 0; i < Math.Min(tablo.Count, BaslikAranacakSatir); i++)
        {
            var adlar = tablo[i].Select(h => (h ?? "").Trim().ToLower(_tr)).ToArray();
            var s = new Sutunlar(Bul(adlar, _tarihAdlari), Bul(adlar, _aciklamaAdlari), Bul(adlar, _tutarAdlari), Bul(adlar, _borcAdlari), Bul(adlar, _alacakAdlari), Array.FindIndex(adlar, a => _yonAdlari.Contains(a)));
            if (s.Tarih >= 0 && s.Aciklama >= 0 && (s.Tutar >= 0 || (s.Borc >= 0 && s.Alacak >= 0))) return (i, s);
        }
        throw new DogrulamaHatasi("Dosya", "Tarih, açıklama ve tutar sütunları bulunamadı. Bankanın hesap hareketleri dökümünü seç.");
    }

    /// <summary>Önce birebir eşleşen, yoksa o sözcükle başlayan sütunu bulur.</summary>
    private static int Bul(string[] adlar, string[] arananlar)
    {
        foreach (var aranan in arananlar)
            if (Array.IndexOf(adlar, aranan) is >= 0 and var tam) return tam;
        foreach (var aranan in arananlar)
            if (Array.FindIndex(adlar, a => a.StartsWith(aranan, StringComparison.Ordinal)) is >= 0 and var bas) return bas;
        return -1;
    }

    private static string? Hucre(string[] h, int i) => i >= 0 && i < h.Length ? h[i] : null;

    private readonly record struct Sutunlar(int Tarih, int Aciklama, int Tutar, int Borc, int Alacak, int Yon);
}
