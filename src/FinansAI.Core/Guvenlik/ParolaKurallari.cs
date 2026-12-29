using FinansAI.Core.Ortak;

namespace FinansAI.Core.Guvenlik;

public enum ParolaGucu
{
    CokZayif = 0,
    Zayif = 1,
    Orta = 2,
    Guclu = 3,
    CokGuclu = 4
}

/// <summary>Parola kabul kuralları ve kayıt ekranındaki güç göstergesi.</summary>
public static class ParolaKurallari
{
    public const int EnAzUzunluk = 10;
    public const int EnCokUzunluk = 128;

    /// <summary>En sık denenen parolaların kökleri. Sonuna rakam eklenmiş halleri de yakalanır.</summary>
    private static readonly string[] _yayginKokler =
    [
        "password", "parola", "sifre", "qwerty", "asdfgh", "zxcvbn", "123456", "654321", "111111", "000000",
        "abc123", "iloveyou", "admin", "letmein", "welcome", "galatasaray", "fenerbahce", "besiktas",
        "trabzonspor", "istanbul", "ankara", "elazig", "turkiye", "ataturk", "finansai"
    ];

    /// <summary>Parola kurallara uymuyorsa nedenini söyleyen bir hata fırlatır.</summary>
    public static void Denetle(string parola, string kullaniciAdi)
    {
        if (parola.Length < EnAzUzunluk)
            throw Hata($"Parola en az {EnAzUzunluk} karakter olmalı.");
        if (parola.Length > EnCokUzunluk)
            throw Hata($"Parola en fazla {EnCokUzunluk} karakter olabilir.");
        if (kullaniciAdi.Length >= 3 && parola.Contains(kullaniciAdi, StringComparison.OrdinalIgnoreCase))
            throw Hata("Parola kullanıcı adınızı içeremez.");
        if (parola.Distinct().Count() < 5)
            throw Hata("Parola çok tekrarlı. Daha farklı karakterler kullanın.");
        if (YayginMi(parola))
            throw Hata("Bu parola çok yaygın ve kolay tahmin edilir. Başka bir parola seçin.");
    }

    public static ParolaGucu Gucu(string parola)
    {
        if (parola.Length < EnAzUzunluk || YayginMi(parola) || parola.Distinct().Count() < 5)
            return parola.Length == 0 ? ParolaGucu.CokZayif : ParolaGucu.Zayif;

        var cesit = 0;
        if (parola.Any(char.IsLower)) cesit += 26;
        if (parola.Any(char.IsUpper)) cesit += 26;
        if (parola.Any(char.IsDigit)) cesit += 10;
        if (parola.Any(c => !char.IsLetterOrDigit(c))) cesit += 32;
        var bit = parola.Length * Math.Log2(Math.Max(cesit, 2));

        return bit switch
        {
            >= 90 => ParolaGucu.CokGuclu,
            >= 65 => ParolaGucu.Guclu,
            _ => ParolaGucu.Orta
        };
    }

    /// <summary>Parolanın büyük bölümü bilinen bir kökse yaygın sayılır; uzun bir cümlenin içinde geçmesi sorun değildir.</summary>
    private static bool YayginMi(string parola) =>
        Array.Exists(_yayginKokler, kok =>
            parola.Contains(kok, StringComparison.OrdinalIgnoreCase) && parola.Length - kok.Length <= 6);

    private static DogrulamaHatasi Hata(string mesaj) => new("Parola", mesaj);
}
