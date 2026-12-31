using FinansAI.Core.Ortak;
using FinansAI.YapayZeka;

namespace FinansAI.Altyapi;

/// <summary>Fiş fotoğrafından iş yerini, tarihi ve tutarı bulur. Yazıyı <see cref="IYaziTanima"/> tanır, anlamını <see cref="FisCozucu"/> çıkarır.</summary>
public sealed class FisOkuyucu(IYaziTanima tanima, TimeProvider saat)
{
    public static readonly string[] Uzantilar = [".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".heic", ".webp"];

    public async Task<FisBilgisi> OkuAsync(Stream fotograf) => FisCozucu.Coz(await MetniOkuAsync(fotograf), saat.Bugun());

    /// <summary>Fotoğraftaki yazıyı, fişteki satır düzeniyle verir.</summary>
    public async Task<string> MetniOkuAsync(Stream fotograf) => FisCozucu.SatirlaraTopla(await tanima.TaniAsync(fotograf));
}
