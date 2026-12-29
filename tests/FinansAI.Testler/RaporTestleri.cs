using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.Testler;

public sealed class RaporTestleri : IAsyncLifetime
{
    private readonly Ortam O = new();
    private RaporServisi Rapor => new(O.Analiz, O.Islemler, O.Hesaplar);

    public async Task InitializeAsync()
    {
        await O.InitializeAsync();
        await O.Ornek.TanitimiAcAsync();
    }

    public Task DisposeAsync() => O.DisposeAsync();

    [Fact]
    public async Task Aylik_raporun_kategori_toplami_giderle_aynidir()
    {
        var ozet = await O.Analiz.OzetAsync(O.Bugun);
        var rapor = await Rapor.AylikAsync(O.Bugun, ["not"]);
        Assert.Equal(rapor.Ozet.Single(o => o.Ad == "Gider").Deger, rapor.Tablolar[0].Toplam![^1]);
        Assert.Equal(ozet.BuAy.Gider, rapor.Tablolar[0].Satirlar.Sum(s => Oku(s[^1])));
        Assert.Equal(["not"], rapor.Notlar);
    }

    [Fact]
    public async Task Yillik_raporun_aylari_toplama_esittir()
    {
        var aylar = (await Rapor.YillikAsync(O.Bugun.Year)).Tablolar[0];
        for (var sutun = 1; sutun <= 3; sutun++)
            Assert.Equal(Oku(aylar.Toplam![sutun]), aylar.Satirlar.Sum(s => Oku(s[sutun])));
    }

    [Fact]
    public async Task Hesap_ozetinin_son_bakiyesi_hesabin_bakiyesidir()
    {
        foreach (var hesap in await O.Hesaplar.ListeleAsync())
        {
            var rapor = await Rapor.HesapOzetiAsync(hesap.Hesap.Id, O.Bugun.AyinIlkGunu(), O.Bugun);
            Assert.Equal(hesap.Bakiye, Oku(rapor.Ozet[^1].Deger));
        }
    }

    private static decimal Oku(string metin) =>
        decimal.Parse(metin.Split(' ')[0].Replace('−', '-'), System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
}
