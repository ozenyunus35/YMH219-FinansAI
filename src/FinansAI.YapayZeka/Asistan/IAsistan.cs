namespace FinansAI.YapayZeka.Asistan;

/// <param name="Motor">Yanıtı üreten: "Claude" ya da "Yerel".</param>
/// <param name="Not">Yedek motora geçildiyse nedeni.</param>
public sealed record AsistanYaniti(string Metin, string Motor, string? Not = null);

/// <summary>Finans sorularını yanıtlayan motor. İki uygulaması var: <see cref="ClaudeAsistani"/> ve <see cref="YerelAsistan"/>.</summary>
public interface IAsistan
{
    Task<AsistanYaniti> SorAsync(string soru, CancellationToken iptal = default);

    /// <summary>Konuşma geçmişini siler.</summary>
    void Sifirla();
}

/// <summary>Bulut motoru yanıt veremediğinde fırlatılır. Mesajı kullanıcıya gösterilir.</summary>
public sealed class AsistanHatasi(string mesaj, Exception? icHata = null) : Exception(mesaj, icHata);
