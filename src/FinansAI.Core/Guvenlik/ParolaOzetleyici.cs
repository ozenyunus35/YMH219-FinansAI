using System.Globalization;
using System.Security.Cryptography;
using FinansAI.Core.Arayuzler;

namespace FinansAI.Core.Guvenlik;

/// <summary>
/// PBKDF2-HMAC-SHA512 ile parola özeti. Her parola için farklı rastgele tuz kullanılır;
/// yineleme sayısı OWASP'ın önerdiği değerdir ve özetin içinde saklandığı için ileride artırılabilir.
/// </summary>
public sealed class ParolaOzetleyici : IParolaOzetleyici
{
    private const string Etiket = "pbkdf2-sha512";
    private const int Yineleme = 210_000;
    private const int TuzUzunlugu = 16;
    private const int OzetUzunlugu = 32;

    public string Ozetle(string parola)
    {
        var tuz = RandomNumberGenerator.GetBytes(TuzUzunlugu);
        var ozet = Turet(parola, tuz, Yineleme, OzetUzunlugu);
        return string.Join('$', Etiket, Yineleme.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(tuz), Convert.ToBase64String(ozet));
    }

    public ParolaSonucu Dogrula(string parola, string ozet)
    {
        var parca = ozet.Split('$');
        if (parca.Length != 4 || parca[0] != Etiket ||
            !int.TryParse(parca[1], NumberStyles.None, CultureInfo.InvariantCulture, out var yineleme) || yineleme < 1)
            return ParolaSonucu.Yanlis;

        byte[] tuz, beklenen;
        try
        {
            tuz = Convert.FromBase64String(parca[2]);
            beklenen = Convert.FromBase64String(parca[3]);
        }
        catch (FormatException)
        {
            return ParolaSonucu.Yanlis;
        }
        if (beklenen.Length == 0) return ParolaSonucu.Yanlis;

        // Sabit süreli karşılaştırma: cevap süresinden parolanın ne kadarının tuttuğu anlaşılamaz.
        var hesaplanan = Turet(parola, tuz, yineleme, beklenen.Length);
        if (!CryptographicOperations.FixedTimeEquals(hesaplanan, beklenen)) return ParolaSonucu.Yanlis;
        return yineleme < Yineleme ? ParolaSonucu.DogruAmaYenilenmeli : ParolaSonucu.Dogru;
    }

    private static byte[] Turet(string parola, byte[] tuz, int yineleme, int uzunluk) =>
        Rfc2898DeriveBytes.Pbkdf2(parola, tuz, yineleme, HashAlgorithmName.SHA512, uzunluk);
}
