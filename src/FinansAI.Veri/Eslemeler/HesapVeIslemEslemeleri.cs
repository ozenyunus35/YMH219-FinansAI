using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinansAI.Veri.Eslemeler;

/// <summary>Bütün hesap türleri tek tabloda durur; "Tur" sütunu satırın hangi sınıfa ait olduğunu söyler.</summary>
internal sealed class HesapEslemesi : IEntityTypeConfiguration<Hesap>
{
    public void Configure(EntityTypeBuilder<Hesap> tablo)
    {
        tablo.ToTable("Hesaplar");
        tablo.Property(h => h.Ad).HasMaxLength(50);
        tablo.Property(h => h.Renk).HasMaxLength(7);
        tablo.Property(h => h.ParaBirimi).HasConversion<string>().HasMaxLength(3);
        tablo.HasDiscriminator<string>("Tur")
            .HasValue<NakitHesap>("Nakit")
            .HasValue<BankaHesabi>("Banka")
            .HasValue<KrediKarti>("KrediKarti");
        tablo.Property<string>("Tur").HasMaxLength(20);
        tablo.HasIndex(h => new { h.KullaniciId, h.Ad }).IsUnique();
    }
}

internal sealed class BankaHesabiEslemesi : IEntityTypeConfiguration<BankaHesabi>
{
    public void Configure(EntityTypeBuilder<BankaHesabi> tablo) => tablo.Property(b => b.Iban).HasMaxLength(26);
}

internal sealed class IslemEslemesi : IEntityTypeConfiguration<Islem>
{
    public void Configure(EntityTypeBuilder<Islem> tablo)
    {
        tablo.ToTable("Islemler", t => t.HasCheckConstraint("CK_Islemler_Tutar", "\"Tutar\" > 0"));
        tablo.Property(i => i.Aciklama).HasMaxLength(200);
        tablo.Property(i => i.Not).HasMaxLength(1000);
        tablo.HasDiscriminator<string>("Tur")
            .HasValue<GelirIslemi>("Gelir")
            .HasValue<GiderIslemi>("Gider")
            .HasValue<TransferIslemi>("Transfer");
        tablo.Property<string>("Tur").HasMaxLength(20);

        // İşlemi olan hesap silinemez, arşivlenir. "Restrict" yerine "NoAction": denetim komutun sonunda yapılır,
        // böylece kullanıcı silinirken hesapları ve işlemleri birlikte gidebilir.
        tablo.HasOne<Hesap>().WithMany().HasForeignKey(i => i.HesapId).OnDelete(DeleteBehavior.NoAction);
        tablo.HasMany(i => i.Etiketler).WithMany().UsingEntity("IslemEtiketleri");
        tablo.Navigation(i => i.Etiketler).AutoInclude();
        tablo.HasIndex(i => new { i.KullaniciId, i.Tarih });
    }
}

internal sealed class KategoriliIslemEslemesi : IEntityTypeConfiguration<KategoriliIslem>
{
    public void Configure(EntityTypeBuilder<KategoriliIslem> tablo)
    {
        tablo.HasOne(i => i.Kategori).WithMany().HasForeignKey(i => i.KategoriId).OnDelete(DeleteBehavior.SetNull);
        tablo.Navigation(i => i.Kategori).AutoInclude();
    }
}

internal sealed class TransferEslemesi : IEntityTypeConfiguration<TransferIslemi>
{
    public void Configure(EntityTypeBuilder<TransferIslemi> tablo) =>
        tablo.HasOne<Hesap>().WithMany().HasForeignKey(t => t.KarsiHesapId).OnDelete(DeleteBehavior.NoAction);
}

internal sealed class EtiketEslemesi : IEntityTypeConfiguration<Etiket>
{
    public void Configure(EntityTypeBuilder<Etiket> tablo)
    {
        tablo.ToTable("Etiketler");
        tablo.Property(e => e.Ad).HasMaxLength(30);
        tablo.HasIndex(e => new { e.KullaniciId, e.Ad }).IsUnique();
    }
}

internal sealed class KategoriEslemesi : IEntityTypeConfiguration<Kategori>
{
    public void Configure(EntityTypeBuilder<Kategori> tablo)
    {
        tablo.ToTable("Kategoriler");
        tablo.Property(k => k.Ad).HasMaxLength(40);
        tablo.Property(k => k.Renk).HasMaxLength(7);
        tablo.Property(k => k.Simge).HasMaxLength(40);
        tablo.HasOne(k => k.UstKategori).WithMany().HasForeignKey(k => k.UstKategoriId).OnDelete(DeleteBehavior.NoAction);
        tablo.HasIndex(k => new { k.KullaniciId, k.Tur, k.Ad }).IsUnique();
    }
}
