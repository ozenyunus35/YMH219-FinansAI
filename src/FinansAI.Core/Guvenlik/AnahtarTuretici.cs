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
}

/// <summary>Güvenlik günlüğünü HMAC-SHA256 ile imzalar.</summary>
public sealed class HmacImzalayici(IAnahtarDeposu anahtarlar) : IImzalayici
{
    private readonly Lazy<byte[]> _anahtar = new(() => AnahtarTuretici.Turet(anahtarlar.AnaAnahtar(), AnahtarTuretici.Denetim));

    public string Imzala(string metin) =>
        Convert.ToHexString(HMACSHA256.HashData(_anahtar.Value, Encoding.UTF8.GetBytes(metin)));
}
