using FinansAI.Core.Servisler;

namespace FinansAI.YapayZeka.Kategori;

/// <summary>
/// Aynı yerde yapılmış ama başka kategoride duran işlemleri bulur. Kullanıcı bir kaydı düzeltince
/// "MİGROS 4412 ELAZIĞ" ile "Migros" aynı yer sayılır ve düzeltme hepsine birden uygulanabilir.
/// </summary>
public sealed class BenzerIslemler(IslemServisi islemler)
{
    public async Task<List<int>> BulAsync(string aciklama, IslemTuru tur, int kategoriId, CancellationToken iptal = default)
    {
        var ad = MetinTemizleyici.Temizle(aciklama);
        // "su", "a1" gibi çok kısa adlar yanlış eşleşir.
        if (tur == IslemTuru.Transfer || ad.Length < 3) return [];
        return [.. (await islemler.ListeleAsync(new IslemFiltresi(Tur: tur), iptal))
            .Where(i => i.KategoriId != kategoriId && MetinTemizleyici.Temizle(i.Aciklama) == ad).Select(i => i.Id)];
    }
}
