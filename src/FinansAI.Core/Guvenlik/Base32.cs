using System.Text;

namespace FinansAI.Core.Guvenlik;

/// <summary>RFC 4648 Base32. Doğrulama uygulamaları gizli anahtarı bu biçimde ister.</summary>
public static class Base32
{
    private const string Alfabe = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Kodla(ReadOnlySpan<byte> veri)
    {
        var sonuc = new StringBuilder((veri.Length * 8 + 4) / 5);
        int tampon = 0, bit = 0;
        foreach (var b in veri)
        {
            tampon = (tampon << 8) | b;
            bit += 8;
            while (bit >= 5)
            {
                sonuc.Append(Alfabe[(tampon >> (bit - 5)) & 31]);
                bit -= 5;
            }
            tampon &= (1 << bit) - 1;
        }
        if (bit > 0) sonuc.Append(Alfabe[(tampon << (5 - bit)) & 31]);
        return sonuc.ToString();
    }

    public static byte[] Coz(string metin)
    {
        var sonuc = new List<byte>(metin.Length * 5 / 8);
        int tampon = 0, bit = 0;
        foreach (var c in metin.TrimEnd('=').ToUpperInvariant())
        {
            var deger = Alfabe.IndexOf(c);
            if (deger < 0) throw new FormatException("Geçersiz Base32 karakteri.");
            tampon = (tampon << 5) | deger;
            bit += 5;
            if (bit < 8) continue;
            sonuc.Add((byte)(tampon >> (bit - 8)));
            bit -= 8;
            tampon &= (1 << bit) - 1;
        }
        return [.. sonuc];
    }
}
