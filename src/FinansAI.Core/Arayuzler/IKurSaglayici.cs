using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Arayuzler;

/// <summary>Güncel döviz kurlarını dış bir kaynaktan getirir.</summary>
public interface IKurSaglayici
{
    /// <summary>1 birim dövizin TL karşılıkları.</summary>
    Task<IReadOnlyDictionary<ParaBirimi, decimal>> GetirAsync(CancellationToken iptal = default);
}
