using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Veri;

/// <summary>
/// Entity Framework Core bağlamı. Kullanıcı verisinin ayrılığı burada, tek yerde sağlanır:
/// okurken otomatik filtre, yazarken sahiplik denetimi. Ekranlardan biri filtreyi unutsa bile
/// başka bir kullanıcının verisi görünmez.
/// </summary>
public sealed class FinansVeritabani(DbContextOptions<FinansVeritabani> secenekler, TimeProvider saat, int? kullaniciId = null)
    : DbContext(secenekler)
{
    /// <summary>Oturumdaki kullanıcı. Null ise kullanıcıya ait hiçbir kayıt okunamaz ve yazılamaz.</summary>
    public int? KullaniciId { get; private set; } = kullaniciId;

    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<Hesap> Hesaplar => Set<Hesap>();
    public DbSet<Kategori> Kategoriler => Set<Kategori>();
    public DbSet<Islem> Islemler => Set<Islem>();
    public DbSet<Etiket> Etiketler => Set<Etiket>();
    public DbSet<Butce> Butceler => Set<Butce>();
    public DbSet<Hedef> Hedefler => Set<Hedef>();
    public DbSet<Abonelik> Abonelikler => Set<Abonelik>();
    public DbSet<Borc> Borclar => Set<Borc>();
    public DbSet<DenetimKaydi> DenetimKayitlari => Set<DenetimKaydi>();

    internal void KullaniciyaBagla(int id)
    {
        if (KullaniciId is { } onceki && onceki != id)
            throw new YetkiHatasi("Açık bir oturum başka bir kullanıcıya bağlanamaz.");
        KullaniciId = id;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        DegisiklikleriHazirla();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        DegisiklikleriHazirla();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder yapilandirici)
    {
        yapilandirici.Properties<decimal>().HaveConversion<KurusDonusturucu>();
        yapilandirici.Properties<DateTime>().HaveConversion<UtcDonusturucu>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfigurationsFromAssembly(typeof(FinansVeritabani).Assembly);

        foreach (var tur in model.Model.GetEntityTypes().Where(t => t.BaseType is null).Select(t => t.ClrType).ToList())
            if (typeof(KullaniciyaAitVarlik).IsAssignableFrom(tur))
                GetType().GetMethod(nameof(SahipligiKur), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .MakeGenericMethod(tur).Invoke(this, [model]);
    }

    /// <summary>Kullanıcıya ait bir tabloya sahip ilişkisini ve otomatik filtreyi ekler.</summary>
    private void SahipligiKur<T>(ModelBuilder model) where T : KullaniciyaAitVarlik
    {
        model.Entity<T>().HasQueryFilter(v => v.KullaniciId == KullaniciId);
        model.Entity<T>().HasOne<Kullanici>().WithMany().HasForeignKey(v => v.KullaniciId).OnDelete(DeleteBehavior.Cascade);
    }

    private void DegisiklikleriHazirla()
    {
        ChangeTracker.DetectChanges();
        var simdi = saat.GetUtcNow().UtcDateTime;
        foreach (var kayit in ChangeTracker.Entries<TemelVarlik>())
        {
            if (kayit.State is EntityState.Unchanged or EntityState.Detached) continue;

            if (kayit.Entity is KullaniciyaAitVarlik)
            {
                var sahip = kayit.Property(nameof(KullaniciyaAitVarlik.KullaniciId));
                if (KullaniciId is not { } aktif) throw new YetkiHatasi("Oturum olmadan kayıt değiştirilemez.");
                if (kayit.State == EntityState.Added && (int)sahip.CurrentValue! == 0) sahip.CurrentValue = aktif;
                if ((int)sahip.CurrentValue! != aktif) throw new YetkiHatasi();
            }

            if (kayit.State == EntityState.Added)
                kayit.Property(nameof(TemelVarlik.OlusturulmaUtc)).CurrentValue = simdi;
            else if (kayit.State == EntityState.Modified)
                kayit.Property(nameof(TemelVarlik.GuncellenmeUtc)).CurrentValue = simdi;
        }
    }
}
