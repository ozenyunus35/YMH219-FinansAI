using System.Linq.Expressions;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Veri;

/// <summary><see cref="IDepo{T}"/> arayüzünün bütün tablolar için ortak, generic uygulaması.</summary>
internal sealed class Depo<T>(DbSet<T> tablo) : IDepo<T> where T : class
{
    public Task<T?> BulAsync(Expression<Func<T, bool>> kosul, CancellationToken iptal = default) =>
        tablo.FirstOrDefaultAsync(kosul, iptal);

    public Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? kosul = null, CancellationToken iptal = default) =>
        (kosul is null ? tablo : tablo.Where(kosul)).ToListAsync(iptal);

    public Task<bool> VarMiAsync(Expression<Func<T, bool>> kosul, CancellationToken iptal = default) =>
        tablo.AnyAsync(kosul, iptal);

    public Task<List<TSonuc>> SecAsync<TSonuc>(Func<IQueryable<T>, IQueryable<TSonuc>> sorgu, CancellationToken iptal = default) =>
        sorgu(tablo.AsNoTracking()).ToListAsync(iptal);

    public void Ekle(T varlik) => tablo.Add(varlik);
    public void Sil(T varlik) => tablo.Remove(varlik);
}

internal sealed class CalismaBirimi(FinansVeritabani veritabani) : ICalismaBirimi
{
    private readonly Dictionary<Type, object> _depolar = [];

    public IDepo<T> Depo<T>() where T : class
    {
        if (!_depolar.TryGetValue(typeof(T), out var depo))
            _depolar[typeof(T)] = depo = new Depo<T>(veritabani.Set<T>());
        return (IDepo<T>)depo;
    }

    public async Task KaydetAsync(CancellationToken iptal = default)
    {
        try
        {
            await veritabani.SaveChangesAsync(iptal);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new KayitBulunamadiHatasi();
        }
        catch (DbUpdateException hata)
        {
            throw SqliteHatalari.Cevir(hata);
        }
    }

    public async Task AtomikAsync(Func<Task> isler, CancellationToken iptal = default)
    {
        await using var islem = await veritabani.Database.BeginTransactionAsync(iptal);
        await isler();
        await islem.CommitAsync(iptal);
    }

    public void KullaniciyaBagla(int kullaniciId) => veritabani.KullaniciyaBagla(kullaniciId);

    public ValueTask DisposeAsync() => veritabani.DisposeAsync();
}

/// <summary>Her iş için kısa ömürlü yeni bir bağlam açar ve oturumdaki kullanıcıya bağlar.</summary>
public sealed class CalismaBirimiFabrikasi(DbContextOptions<FinansVeritabani> secenekler, IOturum oturum, TimeProvider saat)
    : ICalismaBirimiFabrikasi
{
    public ICalismaBirimi Olustur() =>
        new CalismaBirimi(new FinansVeritabani(secenekler, saat, oturum.Aktif?.KullaniciId));
}
