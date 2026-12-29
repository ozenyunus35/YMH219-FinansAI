using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;

namespace FinansAI.Veri;

/// <summary>
/// Ana anahtarı dosyada saklayan depoların ortak iskeleti. Dosyayı okuma, ilk kez üretme ve
/// güvenli yazma burada; anahtarın nasıl korunacağı alt sınıflarda belirlenir.
/// </summary>
public abstract class DosyadaAnahtarDeposu(UygulamaYollari yollar) : IAnahtarDeposu
{
    private const int AnahtarUzunlugu = 32;

    private readonly Lock _kilit = new();
    private byte[]? _anahtar;

    public byte[] AnaAnahtar()
    {
        lock (_kilit)
            return _anahtar ??= File.Exists(yollar.Anahtar) ? Oku() : Uret();
    }

    /// <summary>Yedekten dönerken anahtarı değiştirir. Eski anahtar dosyası ".onceki" adıyla saklanır.</summary>
    internal void Degistir(byte[] yeniAnahtar)
    {
        lock (_kilit)
        {
            if (File.Exists(yollar.Anahtar)) File.Move(yollar.Anahtar, yollar.Anahtar + ".onceki", overwrite: true);
            Yaz(yeniAnahtar);
            _anahtar = yeniAnahtar;
        }
    }

    protected abstract byte[] Koru(byte[] anahtar);
    protected abstract byte[] Coz(byte[] korunan);

    private byte[] Oku()
    {
        try
        {
            var anahtar = Coz(File.ReadAllBytes(yollar.Anahtar));
            if (anahtar.Length == AnahtarUzunlugu) return anahtar;
        }
        catch (CryptographicException hata)
        {
            throw new DepolamaHatasi(
                "Şifreleme anahtarı açılamadı. Veriler yalnızca oluşturuldukları Windows kullanıcısıyla açılabilir.", hata);
        }
        throw new DepolamaHatasi("Şifreleme anahtarı dosyası bozuk.");
    }

    private byte[] Uret()
    {
        // Veritabanı varken anahtar yoksa yenisini üretmek eski veriyi sonsuza dek erişilmez yapardı.
        if (File.Exists(yollar.Veritabani))
            throw new DepolamaHatasi("Veritabanı var ama şifreleme anahtarı bulunamadı. Anahtar dosyasını yedekten geri yükleyin.");

        var anahtar = RandomNumberGenerator.GetBytes(AnahtarUzunlugu);
        Yaz(anahtar);
        return anahtar;
    }

    private void Yaz(byte[] anahtar)
    {
        var gecici = yollar.Anahtar + ".gecici";
        File.WriteAllBytes(gecici, Koru(anahtar));
        File.Move(gecici, yollar.Anahtar);
    }
}

/// <summary>
/// Anahtarı Windows'un DPAPI servisiyle korur: dosya kopyalansa bile başka bir Windows hesabında açılamaz.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiAnahtarDeposu(UygulamaYollari yollar) : DosyadaAnahtarDeposu(yollar)
{
    private static readonly byte[] _ek = Encoding.UTF8.GetBytes("FinansAI/ana-anahtar/v1");

    protected override byte[] Koru(byte[] anahtar) => ProtectedData.Protect(anahtar, _ek, DataProtectionScope.CurrentUser);
    protected override byte[] Coz(byte[] korunan) => ProtectedData.Unprotect(korunan, _ek, DataProtectionScope.CurrentUser);
}

/// <summary>
/// Anahtarı korumasız saklar. DPAPI'nin olmadığı sistemlerde testleri çalıştırmak içindir,
/// uygulamanın kendisi bunu kullanmaz.
/// </summary>
public sealed class KorumasizAnahtarDeposu(UygulamaYollari yollar) : DosyadaAnahtarDeposu(yollar)
{
    protected override byte[] Koru(byte[] anahtar) => anahtar;
    protected override byte[] Coz(byte[] korunan) => korunan;
}
