using FinansAI.Core.Varliklar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinansAI.Veri.Eslemeler;

internal sealed class KurEslemesi : IEntityTypeConfiguration<Kur>
{
    public void Configure(EntityTypeBuilder<Kur> tablo)
    {
        tablo.ToTable("Kurlar");
        tablo.Property(k => k.ParaBirimi).HasConversion<string>().HasMaxLength(3);
        // Kurlar dört ondalıklıdır; kuruşa yuvarlanmasın diye on binde bir birimle saklanır.
        tablo.Property(k => k.TlKarsiligi).HasConversion(d => decimal.ToInt64(d * 10_000m), l => l / 10_000m);
        tablo.HasIndex(k => new { k.ParaBirimi, k.Tarih }).IsUnique();
    }
}
