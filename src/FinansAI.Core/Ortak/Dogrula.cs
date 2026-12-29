namespace FinansAI.Core.Ortak;

/// <summary>Varlıkların kurucu ve metotlarında ortak kullanılan girdi denetimleri.</summary>
public static class Dogrula
{
    /// <summary>Tek kayıtta izin verilen en büyük tutar. Yanlışlıkla fazla basılan sıfırları yakalar.</summary>
    public const decimal EnBuyukTutar = 1_000_000_000m;

    public static string Metin(string? deger, string alan, string ad, int enFazla, int enAz = 1)
    {
        var temiz = (deger ?? string.Empty).Trim();
        if (temiz.Length == 0 && enAz > 0)
            throw new DogrulamaHatasi(alan, $"{ad} boş bırakılamaz.");
        if (temiz.Length < enAz)
            throw new DogrulamaHatasi(alan, $"{ad} en az {enAz} karakter olmalı.");
        if (temiz.Length > enFazla)
            throw new DogrulamaHatasi(alan, $"{ad} en fazla {enFazla} karakter olabilir.");
        return temiz;
    }

    /// <summary>Boş metni null yapar; doluysa uzunluğunu denetler.</summary>
    public static string? SecimlikMetin(string? deger, string alan, string ad, int enFazla) =>
        string.IsNullOrWhiteSpace(deger) ? null : Metin(deger, alan, ad, enFazla);

    /// <summary>Sıfırdan büyük, en fazla iki ondalıklı para tutarı.</summary>
    public static decimal PozitifTutar(decimal deger, string alan, string ad)
    {
        if (deger <= 0)
            throw new DogrulamaHatasi(alan, $"{ad} sıfırdan büyük olmalı.");
        return Tutar(deger, alan, ad);
    }

    /// <summary>Eksi de olabilen para tutarı.</summary>
    public static decimal Tutar(decimal deger, string alan, string ad)
    {
        if (Math.Abs(deger) > EnBuyukTutar)
            throw new DogrulamaHatasi(alan, $"{ad} çok büyük. En fazla {EnBuyukTutar:N0} girilebilir.");
        if (decimal.Round(deger, 2) != deger)
            throw new DogrulamaHatasi(alan, $"{ad} en fazla iki ondalık basamak içerebilir.");
        return deger;
    }

    public static int Aralik(int deger, int enAz, int enCok, string alan, string ad) =>
        deger >= enAz && deger <= enCok
            ? deger
            : throw new DogrulamaHatasi(alan, $"{ad} {enAz} ile {enCok} arasında olmalı.");

    /// <summary>"#RRGGBB" biçiminde renk kodu.</summary>
    public static string Renk(string? deger, string alan)
    {
        var temiz = (deger ?? string.Empty).Trim().ToUpperInvariant();
        if (temiz.Length != 7 || temiz[0] != '#' || !temiz.AsSpan(1).ContainsOnlyHex())
            throw new DogrulamaHatasi(alan, "Renk #RRGGBB biçiminde olmalı.");
        return temiz;
    }

    private static bool ContainsOnlyHex(this ReadOnlySpan<char> metin)
    {
        foreach (var c in metin)
            if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }
}
