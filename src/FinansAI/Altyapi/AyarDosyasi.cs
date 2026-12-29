using System.Text.Json;
using FinansAI.Veri;

namespace FinansAI.Altyapi;

/// <summary>Girişten önce de gereken, gizli olmayan cihaz ayarları (tema gibi).</summary>
public sealed class AyarDosyasi
{
    private readonly string _yol;

    public AyarDosyasi(UygulamaYollari yollar)
    {
        _yol = Path.Combine(yollar.Klasor, "ayarlar.json");
        Ayarlar = Oku();
    }

    public CihazAyarlari Ayarlar { get; private set; }

    public void Kaydet(CihazAyarlari ayarlar)
    {
        Ayarlar = ayarlar;
        try
        {
            File.WriteAllText(_yol, JsonSerializer.Serialize(ayarlar));
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            // Tema tercihi yazılamazsa uygulama çalışmaya devam eder; bir sonraki açılışta varsayılan gelir.
            HataGunlugu.Yaz(hata);
        }
    }

    private CihazAyarlari Oku()
    {
        try
        {
            if (File.Exists(_yol))
                return JsonSerializer.Deserialize<CihazAyarlari>(File.ReadAllText(_yol)) ?? new();
        }
        catch (Exception hata) when (hata is IOException or JsonException or UnauthorizedAccessException)
        {
            HataGunlugu.Yaz(hata);
        }
        return new();
    }
}

public sealed record CihazAyarlari(TemaTuru Tema = TemaTuru.Koyu, string SonKullanici = "");
