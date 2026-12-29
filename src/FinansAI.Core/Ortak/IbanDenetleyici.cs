namespace FinansAI.Core.Ortak;

/// <summary>Türkiye IBAN'larını uluslararası mod-97 kuralıyla (ISO 13616) denetler.</summary>
public static class IbanDenetleyici
{
    private const int TurkiyeUzunlugu = 26;

    /// <summary>Boşlukları atıp büyük harfe çevirir; geçersizse hata fırlatır.</summary>
    public static string Duzenle(string iban)
    {
        var temiz = string.Concat(iban.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (!GecerliMi(temiz))
            throw new DogrulamaHatasi("Iban", "IBAN geçersiz. TR ile başlayan 26 haneyi kontrol edin.");
        return temiz;
    }

    public static bool GecerliMi(string iban)
    {
        if (iban.Length != TurkiyeUzunlugu || !iban.StartsWith("TR", StringComparison.Ordinal)) return false;
        if (!iban.AsSpan(2).ToString().All(char.IsAsciiDigit)) return false;

        // İlk dört karakter sona taşınır, harfler sayıya çevrilir (A=10 ... Z=35) ve 97'ye bölünür.
        var kalan = 0;
        foreach (var c in iban[4..] + iban[..4])
        {
            var deger = char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10;
            kalan = (kalan * (deger > 9 ? 100 : 10) + deger) % 97;
        }
        return kalan == 1;
    }
}
