using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

/// <summary>Bir para biriminin belirli bir gündeki TL karşılığı. Bütün kullanıcılar için ortaktır.</summary>
public sealed class Kur : TemelVarlik
{
    private Kur() { }

    public Kur(ParaBirimi paraBirimi, DateOnly tarih, decimal tlKarsiligi)
    {
        if (paraBirimi == ParaBirimi.TRY)
            throw new DogrulamaHatasi(nameof(ParaBirimi), "TL için kur girilmez.");
        ParaBirimi = paraBirimi;
        Tarih = tarih;
        Guncelle(tlKarsiligi);
    }

    public ParaBirimi ParaBirimi { get; private set; }
    public DateOnly Tarih { get; private set; }
    public decimal TlKarsiligi { get; private set; }

    public void Guncelle(decimal tlKarsiligi)
    {
        if (tlKarsiligi is <= 0 or > 1_000_000)
            throw new DogrulamaHatasi(nameof(TlKarsiligi), "Kur sıfırdan büyük olmalı.");
        TlKarsiligi = Math.Round(tlKarsiligi, 4);
    }
}
