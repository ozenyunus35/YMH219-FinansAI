using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FinansAI.Veri;

/// <summary>
/// Para tutarlarını kuruş cinsinden tam sayı saklar. SQLite'ın ondalık türü olmadığı için
/// bu yöntem hem yuvarlama hatasını önler hem de veritabanında sıralama ve toplama yapılmasını sağlar.
/// </summary>
internal sealed class KurusDonusturucu() : ValueConverter<decimal, long>(
    tutar => decimal.ToInt64(tutar * 100m),
    kurus => kurus / 100m);

/// <summary>SQLite saat dilimi saklamaz; okunan zamanların UTC olduğunu yeniden belirtir.</summary>
internal sealed class UtcDonusturucu() : ValueConverter<DateTime, DateTime>(
    zaman => zaman.ToUniversalTime(),
    zaman => DateTime.SpecifyKind(zaman, DateTimeKind.Utc));
