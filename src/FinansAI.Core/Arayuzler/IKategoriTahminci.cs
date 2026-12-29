using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Arayuzler;

/// <summary>Yapay zekânın bir işlem için önerdiği kategori adı ve 0-1 arası güveni.</summary>
public sealed record KategoriTahmini(string KategoriAdi, double Guven);

/// <summary>Kullanıcının kendi seçtiği bir kategori. Model bunlardan öğrenir.</summary>
public sealed record EgitimOrnegi(string Aciklama, string KategoriAdi, KategoriTuru Tur);

public interface IKategoriTahminci
{
    /// <summary>Hazır örnekler ile kullanıcının seçimlerini birleştirip modeli yeniden eğitir.</summary>
    Task EgitAsync(IReadOnlyCollection<EgitimOrnegi> kullaniciOrnekleri, CancellationToken iptal = default);

    /// <summary>Yeterince emin değilse null döner; yanlış tahmin göstermektense boş bırakılır.</summary>
    KategoriTahmini? TahminEt(string aciklama, KategoriTuru tur);
}
