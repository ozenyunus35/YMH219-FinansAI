using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Testler;

/// <summary>İncelemede bulunan hataların geri gelmemesi için.</summary>
public class SaglamlikTestleri : OrtamliTest
{
    private int _nakit;

    private async Task GirisAsync()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        _nakit = (await O.Hesaplar.ListeleAsync()).Single().Hesap.Id;
    }

    private async Task<decimal> Bakiye(int hesap) => (await O.Hesaplar.ListeleAsync(arsivDahil: true)).Single(h => h.Hesap.Id == hesap).Bakiye;
    private Task Gelir(decimal tutar, DateOnly tarih) => O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gelir, _nakit, tutar, tarih, "Gelir"));
    private Task Gider(decimal tutar, DateOnly tarih) => O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, _nakit, tutar, tarih, "Gider"));

    [Fact]
    public async Task Yarinin_parasi_bugun_harcanamaz()
    {
        await GirisAsync();
        await Gelir(5_000, O.Bugun.AddDays(30));
        Assert.Equal(0, await Bakiye(_nakit));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Gider(100, O.Bugun));
        await Gider(4_000, O.Bugun.AddDays(31));
        O.Saat.Advance(TimeSpan.FromDays(31));
        Assert.Equal(1_000, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Ileri_tarihli_gider_bugunku_harcamayi_engellemez()
    {
        await GirisAsync();
        await Gelir(1_000, O.Bugun);
        await Gider(1_000, O.Bugun.AddDays(20));
        await Gider(600, O.Bugun);
        Assert.Equal(400, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Harcanmis_alacak_tahsilati_geri_alinamaz()
    {
        await GirisAsync();
        var borc = await O.Borclar.EkleAsync(new Borc("Mert", BorcYonu.Alacagim, 750, 1, O.Bugun));
        await O.Borclar.TaksitOdeAsync(borc, 1, _nakit);
        await Gider(700, O.Bugun);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Borclar.OdemeyiGeriAlAsync(borc, 1));
        Assert.Equal(50, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Borc_silinince_odemesi_siradan_islem_olur()
    {
        await GirisAsync();
        await Gelir(1_000, O.Bugun);
        var borc = await O.Borclar.EkleAsync(new Borc("Banka", BorcYonu.Borcum, 400, 1, O.Bugun));
        await O.Borclar.TaksitOdeAsync(borc, 1, _nakit);
        var odeme = (await O.Islemler.ListeleAsync(new IslemFiltresi())).Single(i => i.Kaynak == IslemKaynagi.Taksit).Id;
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Islemler.SilAsync(odeme));
        await O.Borclar.SilAsync(borc);
        await O.Islemler.SilAsync(odeme);
        Assert.Equal(1_000, await Bakiye(_nakit));
    }

    [Fact]
    public async Task Tl_borcu_dolar_hesabindan_dolar_olarak_dusulmez()
    {
        await GirisAsync();
        var dolar = await O.Hesaplar.EkleAsync(new BankaHesabi("Dolar", ParaBirimi.USD, 1_000));
        var borc = await O.Borclar.EkleAsync(new Borc("Banka", BorcYonu.Borcum, 600, 1, O.Bugun));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => O.Borclar.TaksitOdeAsync(borc, 1, dolar));
        Assert.Equal(1_000, await Bakiye(dolar));
    }

    [Fact]
    public async Task Durdurulup_surdurulen_odeme_aradaki_aylari_yazmaz()
    {
        await GirisAsync();
        await Gelir(10_000, O.Bugun);
        var id = await O.Abonelikler.EkleAsync("Dergi", 50, OdemePeriyodu.Aylik, O.Bugun.AddDays(1), _nakit, null);
        await O.Abonelikler.GuncelleAsync(id, "Dergi", 50, _nakit, null, aktif: false);
        O.Saat.Advance(TimeSpan.FromDays(170));
        await O.Abonelikler.GuncelleAsync(id, "Dergi", 50, _nakit, null, aktif: true);
        Assert.Equal(0, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
        Assert.InRange((await O.Abonelikler.ListeleAsync()).Single().SonrakiOdeme.DayNumber - O.Bugun.DayNumber, 0, 31);
    }

    [Fact]
    public async Task Arsivlenen_hesabin_odemesi_durur_ve_yeni_kayit_girilemez()
    {
        await GirisAsync();
        await Gelir(1_000, O.Bugun);
        await O.Abonelikler.EkleAsync("Dergi", 50, OdemePeriyodu.Aylik, O.Bugun.AddDays(1), _nakit, null);
        Assert.False(await O.Hesaplar.KaldirAsync(_nakit));
        O.Saat.Advance(TimeSpan.FromDays(40));
        Assert.Equal(0, (await O.Abonelikler.VadesiGelenleriIsleAsync()).Islenen);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Gider(10, O.Bugun));

        // Eski kaydın açıklaması yine düzeltilebilir.
        var eski = (await O.Islemler.ListeleAsync(new IslemFiltresi())).Single();
        await O.Islemler.GuncelleAsync(eski.Id, new IslemGirdisi(IslemTuru.Gelir, _nakit, 1_000, eski.Tarih, "Düzeltildi"));
        Assert.Equal("Düzeltildi", (await O.Islemler.ListeleAsync(new IslemFiltresi())).Single().Aciklama);
    }
}
