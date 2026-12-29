using System.Security.Cryptography;
using System.Text;

namespace FinansAI.Core.Guvenlik;

/// <summary>Telefon kaybolursa kullanılacak tek seferlik kodlar.</summary>
public static class KurtarmaKodlari
{
    public const int Adet = 8;

    /// <summary>Birbirine benzeyen karakterler (0/O, 1/I/L) yok; elle yazarken karışmaz.</summary>
    private const string Alfabe = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string[] Uret() =>
        [.. Enumerable.Range(0, Adet).Select(_ =>
        {
            var ham = RandomNumberGenerator.GetString(Alfabe, 12);
            return $"{ham[..4]}-{ham[4..8]}-{ham[8..]}";
        })];

    public static string Ozetle(string kod)
    {
        var temiz = string.Concat(kod.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("FinansAI-kurtarma:" + temiz)));
    }
}
