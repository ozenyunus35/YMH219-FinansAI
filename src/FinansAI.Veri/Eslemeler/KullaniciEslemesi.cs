using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinansAI.Veri.Eslemeler;

internal sealed class KullaniciEslemesi : IEntityTypeConfiguration<Kullanici>
{
    public void Configure(EntityTypeBuilder<Kullanici> tablo)
    {
        tablo.ToTable("Kullanicilar");
        tablo.Property(k => k.KullaniciAdi).HasMaxLength(30);
        tablo.HasIndex(k => k.KullaniciAdi).IsUnique();
        tablo.Property(k => k.AdSoyad).HasMaxLength(80);
        tablo.Property(k => k.ParolaOzeti).HasMaxLength(200);
        tablo.Property(k => k.IkiAdimSirri).HasMaxLength(64);
        tablo.Ignore(k => k.IkiAdimAcik);
        tablo.OwnsMany(k => k.KurtarmaKodlari, kod =>
        {
            kod.ToTable("KurtarmaKodlari");
            kod.WithOwner().HasForeignKey("KullaniciId");
            kod.HasKey(k => k.Id);
            kod.Property(k => k.Ozet).HasMaxLength(64);
        });
    }
}

internal sealed class DenetimEslemesi : IEntityTypeConfiguration<DenetimKaydi>
{
    public void Configure(EntityTypeBuilder<DenetimKaydi> tablo)
    {
        tablo.ToTable("DenetimKayitlari");
        tablo.Property(d => d.KullaniciAdi).HasMaxLength(30);
        tablo.Property(d => d.Ayrinti).HasMaxLength(300);
        tablo.Property(d => d.Ozet).HasMaxLength(64);
        tablo.Property(d => d.OncekiOzet).HasMaxLength(64);
        tablo.HasIndex(d => new { d.KullaniciAdi, d.Id });
    }
}
