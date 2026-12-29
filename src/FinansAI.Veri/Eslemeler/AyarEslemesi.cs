using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinansAI.Veri.Eslemeler;

internal sealed class AyarEslemesi : IEntityTypeConfiguration<Ayar>
{
    public void Configure(EntityTypeBuilder<Ayar> tablo)
    {
        tablo.ToTable("Ayarlar");
        tablo.Property(a => a.Ad).HasMaxLength(60);
        tablo.Property(a => a.Deger).HasMaxLength(2000);
        tablo.HasIndex(a => new { a.KullaniciId, a.Ad }).IsUnique();
    }
}
