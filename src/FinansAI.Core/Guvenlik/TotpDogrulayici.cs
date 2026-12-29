using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace FinansAI.Core.Guvenlik;

/// <summary>
/// Google Authenticator benzeri uygulamalarla uyumlu, 30 saniyede bir değişen altı haneli kod (RFC 6238).
/// </summary>
public static class TotpDogrulayici
{
    private const int AdimSaniye = 30;
    private const int Hane = 6;

    /// <summary>Telefon saati biraz kaymış olabilir diye bir önceki ve bir sonraki kod da kabul edilir.</summary>
    private const int Tolerans = 1;

    public static string YeniSir() => Base32.Kodla(RandomNumberGenerator.GetBytes(20));

    public static long ZamanAdimi(DateTimeOffset zaman) => zaman.ToUnixTimeSeconds() / AdimSaniye;

    public static string KodUret(string base32Sir, long zamanAdimi)
    {
        Span<byte> sayac = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(sayac, zamanAdimi);
        // RFC 6238'in standart algoritması SHA-1'dir; telefon uygulamalarının çoğu yalnızca bunu destekler.
        var ozet = HMACSHA1.HashData(Base32.Coz(base32Sir), sayac);
        var konum = ozet[^1] & 0x0F;
        var sayi = BinaryPrimitives.ReadInt32BigEndian(ozet.AsSpan(konum, 4)) & 0x7FFFFFFF;
        return (sayi % 1_000_000).ToString("D" + Hane, CultureInfo.InvariantCulture);
    }

    /// <summary>Kod geçerliyse ait olduğu zaman adımını, değilse null döndürür.</summary>
    public static long? Dogrula(string base32Sir, string kod, DateTimeOffset simdi)
    {
        if (kod.Length != Hane || !kod.All(char.IsAsciiDigit)) return null;
        var girilen = Encoding.ASCII.GetBytes(kod);
        var adim = ZamanAdimi(simdi);
        long? bulunan = null;
        for (var i = -Tolerans; i <= Tolerans; i++)
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(KodUret(base32Sir, adim + i)), girilen))
                bulunan = adim + i;
        return bulunan;
    }

    /// <summary>Karekod olarak gösterilip telefonla okutulan adres.</summary>
    public static string KurulumAdresi(string base32Sir, string kullaniciAdi) =>
        $"otpauth://totp/FinansAI:{Uri.EscapeDataString(kullaniciAdi)}?secret={base32Sir}&issuer=FinansAI&digits={Hane}&period={AdimSaniye}";
}
