using System.Linq.Expressions;

namespace FinansAI.Core.Arayuzler;

/// <summary>Tek bir tabloya erişim. İş mantığı, arkada hangi veritabanı olduğunu bilmez.</summary>
public interface IDepo<T> where T : class
{
    Task<T?> BulAsync(Expression<Func<T, bool>> kosul, CancellationToken iptal = default);
    Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? kosul = null, CancellationToken iptal = default);
    Task<bool> VarMiAsync(Expression<Func<T, bool>> kosul, CancellationToken iptal = default);

    /// <summary>Sıralama, gruplama gibi özel sorgular için. Sonuç salt okunurdur.</summary>
    Task<List<TSonuc>> SecAsync<TSonuc>(Func<IQueryable<T>, IQueryable<TSonuc>> sorgu, CancellationToken iptal = default);

    void Ekle(T varlik);
    void Sil(T varlik);
}
