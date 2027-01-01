using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Testler;

public class DurumCumlesiTestleri
{
    private static readonly DateOnly _ay = new(2026, 12, 1);

    private static Hareket Gider(decimal tutar, string ad) =>
        new(1, _ay, false, tutar, ad, null, "Yemek", "#000000", null, "Yemek", "#000000", IslemKaynagi.Elle);

    [Fact]
    public void KayitYokkenBaslamayaDavetEder() =>
        Assert.Contains("henüz kayıt yok", DurumCumlesi.Yaz(new AySonucu(_ay, 0, 0), []));

    [Fact]
    public void FazlaHarcamayiVeSebebiniSoyler() =>
        Assert.Equal("Bu ay gelirinden 3.656 TL fazla harcadın. En büyük harcaman 24.999 TL ile TEKNOSA.",
            DurumCumlesi.Yaz(new AySonucu(_ay, 55000, 58656.46m), [Gider(24999, "TEKNOSA"), Gider(1000, "MIGROS")]));

    [Fact]
    public void KucukHarcamayiSebepGostermez() =>
        Assert.Equal("Bu ay gelirinden geriye 5.000 TL kaldı.", DurumCumlesi.Yaz(new AySonucu(_ay, 10000, 5000), [Gider(900, "MIGROS")]));

    [Fact]
    public void GelirYoksaOranKurmaz() =>
        Assert.Equal("Bu ay 1.200 TL harcadın, henüz gelir kaydı yok.", DurumCumlesi.Yaz(new AySonucu(_ay, 0, 1200), [Gider(1200, "MIGROS")]));

    [Fact]
    public void HarcamaYoksaKalanParadanSozEtmez() =>
        Assert.Equal("Bu ay 48.500 TL gelir girdi, henüz harcama yok.", DurumCumlesi.Yaz(new AySonucu(_ay, 48500, 0), []));

    [Theory]
    [InlineData(4, "İyi geceler")]
    [InlineData(8, "Günaydın")]
    [InlineData(12, "İyi günler")]
    [InlineData(19, "İyi akşamlar")]
    [InlineData(23, "İyi geceler")]
    public void SaateGoreSelamlar(int saat, string beklenen) => Assert.Equal(beklenen, DurumCumlesi.Selam(saat));
}
