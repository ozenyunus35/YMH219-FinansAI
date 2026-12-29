using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinansAI.Veri.Eslemeler;

internal sealed class ButceEslemesi : IEntityTypeConfiguration<Butce>
{
    public void Configure(EntityTypeBuilder<Butce> tablo)
    {
        tablo.ToTable("Butceler", t => t.HasCheckConstraint("CK_Butceler_Limit", "\"Limit\" > 0"));
        tablo.HasOne(b => b.Kategori).WithMany().HasForeignKey(b => b.KategoriId).OnDelete(DeleteBehavior.Cascade);
        tablo.Navigation(b => b.Kategori).AutoInclude();
        tablo.HasIndex(b => new { b.KullaniciId, b.KategoriId, b.Yil, b.Ay }).IsUnique();
    }
}

internal sealed class HedefEslemesi : IEntityTypeConfiguration<Hedef>
{
    public void Configure(EntityTypeBuilder<Hedef> tablo)
    {
        tablo.ToTable("Hedefler");
        tablo.Property(h => h.Ad).HasMaxLength(60);
        tablo.Property(h => h.Renk).HasMaxLength(7);
        tablo.OwnsMany(h => h.Katkilar, katki =>
        {
            katki.ToTable("HedefKatkilari");
            katki.WithOwner().HasForeignKey("HedefId");
            katki.HasKey(k => k.Id);
        });
    }
}

internal sealed class AbonelikEslemesi : IEntityTypeConfiguration<Abonelik>
{
    public void Configure(EntityTypeBuilder<Abonelik> tablo)
    {
        tablo.ToTable("Abonelikler");
        tablo.Property(a => a.Ad).HasMaxLength(60);
        tablo.HasOne<Hesap>().WithMany().HasForeignKey(a => a.HesapId).OnDelete(DeleteBehavior.NoAction);
        tablo.HasOne(a => a.Kategori).WithMany().HasForeignKey(a => a.KategoriId).OnDelete(DeleteBehavior.SetNull);
        tablo.Navigation(a => a.Kategori).AutoInclude();
    }
}

internal sealed class BorcEslemesi : IEntityTypeConfiguration<Borc>
{
    public void Configure(EntityTypeBuilder<Borc> tablo)
    {
        tablo.ToTable("Borclar");
        tablo.Property(b => b.KisiVeyaKurum).HasMaxLength(80);
        tablo.Property(b => b.Aciklama).HasMaxLength(300);
        tablo.OwnsMany(b => b.Taksitler, taksit =>
        {
            taksit.ToTable("Taksitler");
            taksit.WithOwner().HasForeignKey("BorcId");
            taksit.HasKey(t => t.Id);
            taksit.HasIndex("BorcId", nameof(Taksit.Sira)).IsUnique();
        });
    }
}
