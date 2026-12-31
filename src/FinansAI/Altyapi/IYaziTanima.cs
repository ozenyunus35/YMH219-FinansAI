using FinansAI.YapayZeka;

namespace FinansAI.Altyapi;

/// <summary>Bir fotoğraftaki yazıları bulan bileşen. Fiş okuyucu, işi hangi sistemin yaptığını bilmez.</summary>
public interface IYaziTanima
{
    /// <returns>Bulunan yazı parçaları; her parça, soldan sağa sözcükleriyle.</returns>
    Task<IReadOnlyList<IReadOnlyList<OkunanKelime>>> TaniAsync(Stream fotograf);
}
