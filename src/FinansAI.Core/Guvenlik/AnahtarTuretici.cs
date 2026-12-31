using System.Security.Cryptography;
using System.Text;
using FinansAI.Core.Arayuzler;

namespace FinansAI.Core.Guvenlik;

/// <summary>Tek ana anahtardan, her iş için ayrı bir anahtar türetir (HKDF). Biri sızarsa diğerleri açığa çıkmaz.</summary>
public static class AnahtarTuretici
{
    public const string Veritabani = "finansai/veritabani/v1";
    public const string Denetim = "finansai/denetim/v1";

    public static byte[] Turet(byte[] anaAnahtar, string amac) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, anaAnahtar, 32, info: Encoding.UTF8.GetBytes(amac));

    /// <summary>Paroladan PBKDF2-HMAC-SHA512 ile anahtar türetir. Parola özeti ve yedek dosyası bunu kullanır.</summary>
    public static byte[] ParoladanTuret(string parola, byte[] tuz, int yineleme, int uzunluk)
    {
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(parola, tuz, yineleme, HashAlgorithmName.SHA512, uzunluk);
        }
        catch (CryptographicException)
        {
            // Hızlı yol işletim sisteminin PBKDF2 desteğini ister; Wine'da o yoktur.
            return ParoladanTuretYazilimla(parola, tuz, yineleme, uzunluk);
        }
    }

    /// <summary>Aynı standardın .NET içinde hesaplanan, sonucu birebir aynı olan yolu. Daha yavaştır.</summary>
    public static byte[] ParoladanTuretYazilimla(string parola, byte[] tuz, int yineleme, int uzunluk)
    {
#pragma warning disable SYSLIB0060 // Yerine önerilen Pbkdf2, bu yolun gerektiği yerde çalışmaz.
        using var turetici = new Rfc2898DeriveBytes(parola, tuz, yineleme, HashAlgorithmName.SHA512);
#pragma warning restore SYSLIB0060
        return turetici.GetBytes(uzunluk);
    }
}

/// <summary>Güvenlik günlüğünü HMAC-SHA256 ile imzalar.</summary>
public sealed class HmacImzalayici(IAnahtarDeposu anahtarlar) : IImzalayici
{
    private readonly Lazy<byte[]> _anahtar = new(() => AnahtarTuretici.Turet(anahtarlar.AnaAnahtar(), AnahtarTuretici.Denetim));

    public string Imzala(string metin) =>
        Convert.ToHexString(HMACSHA256.HashData(_anahtar.Value, Encoding.UTF8.GetBytes(metin)));
}
