using FinansAI.Core.Ortak;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Veri;

/// <summary>SQLite'ın teknik hata kodlarını kullanıcının anlayacağı mesajlara çevirir.</summary>
internal static class SqliteHatalari
{
    private const int Mesgul = 5;
    private const int DiskDolu = 13;
    private const int VeritabaniDegil = 26;
    private const int YabanciAnahtar = 787;

    /// <summary>"Restrict" ile korunan bir kayıt silinirken SQLite bu kodu verir.</summary>
    private const int SilmeEngeli = 1811;
    private const int Benzersizlik = 2067;

    public static Exception Cevir(DbUpdateException hata) => hata.InnerException switch
    {
        SqliteException { SqliteExtendedErrorCode: Benzersizlik } => new DogrulamaHatasi("Ad", "Aynı adla bir kayıt zaten var."),
        SqliteException { SqliteExtendedErrorCode: YabanciAnahtar or SilmeEngeli } => new DogrulamaHatasi("Kayit", "Bu kayıt başka kayıtlarda kullanıldığı için silinemez."),
        SqliteException { SqliteErrorCode: DiskDolu } => new DepolamaHatasi("Diskte yer kalmadı, değişiklikler kaydedilemedi.", hata),
        SqliteException { SqliteErrorCode: Mesgul } => new DepolamaHatasi("Veritabanı şu an meşgul. Birkaç saniye sonra yeniden deneyin.", hata),
        _ => new DepolamaHatasi("Değişiklikler kaydedilemedi.", hata)
    };

    public static bool SifreUyusmuyor(SqliteException hata) => hata.SqliteErrorCode == VeritabaniDegil;
}
