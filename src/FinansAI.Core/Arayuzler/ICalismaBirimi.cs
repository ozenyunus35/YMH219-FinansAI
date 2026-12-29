namespace FinansAI.Core.Arayuzler;

/// <summary>Birlikte kaydedilecek değişiklikler. Kaydedilmeden atılırsa hiçbir şey yazılmaz.</summary>
public interface ICalismaBirimi : IAsyncDisposable
{
    IDepo<T> Depo<T>() where T : class;

    Task KaydetAsync(CancellationToken iptal = default);

    /// <summary>İçindeki bütün kayıtlar ya hep birlikte yazılır ya da hiç yazılmaz.</summary>
    Task AtomikAsync(Func<Task> isler, CancellationToken iptal = default);

    /// <summary>Henüz oturum yokken (ilk kayıtta) eklenen verinin sahibini belirler.</summary>
    void KullaniciyaBagla(int kullaniciId);
}

public interface ICalismaBirimiFabrikasi
{
    ICalismaBirimi Olustur();
}
