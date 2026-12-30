using FinansAI.Core.Arayuzler;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Kategori;
using FinansAI.YapayZeka.Uyarilar;
using Xunit.Abstractions;

namespace FinansAI.Testler;

public sealed class EgitilmisModel : IAsyncLifetime
{
    public KategoriTahminci Tahminci { get; } = new();
    public Task InitializeAsync() => Tahminci.EgitAsync([]);
    public Task DisposeAsync() => Task.CompletedTask;
}

public class KategoriModeliTestleri(EgitilmisModel model, ITestOutputHelper cikti) : IClassFixture<EgitilmisModel>
{
    /// <summary>Eğitim dosyasında birebir bulunmayan, banka dökümü biçiminde yazılmış açıklamalar.</summary>
    private static readonly (string Aciklama, string Kategori)[] _gorulmemis =
    [
        ("MIGROS TIC. A.S. 0452 ELAZIG", "Market"), ("BİM BİRLEŞİK MAĞ. 3321", "Market"), ("A101 7782 MALATYA TR", "Market"),
        ("ŞOK MARKETLER 9981 ELAZIĞ", "Market"), ("CARREFOURSA HIPER ANKARA", "Market"), ("YILDIZ SÜPERMARKET", "Market"),
        ("STARBUCKS 22145 ISTANBUL", "Restoran ve kafe"), ("Kahve Dünyası Kadıköy", "Restoran ve kafe"), ("PIZZA HUT", "Restoran ve kafe"),
        ("USTA DONER VE KEBAP", "Restoran ve kafe"), ("ÇINAR CAFE & RESTAURANT", "Restoran ve kafe"), ("YEMEKSEPETI ONLINE ODEME", "Restoran ve kafe"),
        ("SHELL 0932 PETROL URUNLERI", "Akaryakıt"), ("OPET 4411 ELAZIG", "Akaryakıt"), ("KARDEŞLER PETROL AKARYAKIT", "Akaryakıt"),
        ("İSTANBULKART MOBIL DOLUM", "Toplu taşıma ve taksi"), ("UBER TRIP", "Toplu taşıma ve taksi"), ("OBILET.COM OTOBUS", "Toplu taşıma ve taksi"),
        ("OCAK AYI KIRA ODEMESI", "Kira ve aidat"), ("SITE YONETIMI AIDAT", "Kira ve aidat"),
        ("FIRAT ELEKTRIK FATURA TAHSILAT", "Faturalar"), ("TURKCELL FATURA ODEMESI 532", "Faturalar"), ("DOGALGAZ FATURA TAHSILATI", "Faturalar"),
        ("NETFLIX.COM AMSTERDAM", "Abonelikler"), ("SPOTIFY P1A2B3 STOCKHOLM", "Abonelikler"), ("GOOGLE YOUTUBEPREMIUM", "Abonelikler"),
        ("LCW LC WAIKIKI 0231", "Giyim"), ("KOTON MAGAZACILIK", "Giyim"), ("ADIDAS SPOR AYAKKABI", "Giyim"),
        ("SAĞLIK ECZANESİ", "Sağlık"), ("OZEL ELAZIG HASTANESI", "Sağlık"), ("GÜLÜŞ DİŞ KLİNİĞİ", "Sağlık"),
        ("UDEMY ONLINE COURSES", "Eğitim"), ("OSYM SINAV UCRETI", "Eğitim"), ("KITAPYURDU.COM", "Eğitim"),
        ("STEAMGAMES.COM 4259522", "Eğlence"), ("BILETIX KONSER", "Eğlence"), ("CINEMAXIMUM ELYSIUM", "Eğlence"),
        ("TEKNOSA IC VE DIS TIC", "Teknoloji"), ("MEDIA MARKT ONLINE", "Teknoloji"),
        ("KART AIDATI TAHSILATI", "Banka masrafları"), ("EFT MASRAFI", "Banka masrafları"),
        ("YURTICI KARGO SERVISI", "Diğer giderler"), ("IKEA MOBILYA", "Ev")
    ];

    [Fact]
    public void Gorulmemis_aciklamalarda_basari_yeterli()
    {
        var (dogru, yanlis, bos) = (0, 0, 0);
        foreach (var (aciklama, kategori) in _gorulmemis)
        {
            var tahmin = model.Tahminci.TahminEt(aciklama, KategoriTuru.Gider);
            if (tahmin is null) { bos++; cikti.WriteLine($"BOS     {aciklama}"); }
            else if (tahmin.KategoriAdi == kategori) dogru++;
            else { yanlis++; cikti.WriteLine($"YANLIS  {aciklama} -> {tahmin.KategoriAdi} ({tahmin.Guven})"); }
        }
        cikti.WriteLine($"Toplam {_gorulmemis.Length}: {dogru} doğru, {yanlis} yanlış, {bos} boş");
        Assert.True(dogru >= _gorulmemis.Length * 0.85, $"{dogru}/{_gorulmemis.Length} doğru");
        Assert.True(yanlis <= _gorulmemis.Length * 0.07, $"{yanlis} yanlış");
    }

    [Theory]
    [InlineData("XQZT 88213")]
    [InlineData("12345678")]
    [InlineData("")]
    [InlineData("???")]
    public void Anlamsiz_metinde_tahmin_uydurmaz(string metin) => Assert.Null(model.Tahminci.TahminEt(metin, KategoriTuru.Gider));

    [Theory]
    [InlineData("ARALIK MAAŞ ÖDEMESİ", "Maaş")]
    [InlineData("KYK BURS ODEMESI ARALIK", "Burs")]
    [InlineData("ÜRÜN İADE", "Diğer gelirler")]
    public void Gelirler_ayri_modelle_taninir(string metin, string kategori) =>
        Assert.Equal(kategori, model.Tahminci.TahminEt(metin, KategoriTuru.Gelir)?.KategoriAdi);

    [Fact]
    public async Task Kullanicinin_duzeltmesinden_ogrenir()
    {
        var tahminci = new KategoriTahminci();
        Assert.Null(tahminci.TahminEt("MIGROS", KategoriTuru.Gider));
        await tahminci.EgitAsync([]);
        Assert.NotEqual("Evcil hayvan", tahminci.TahminEt("PATI DUNYASI", KategoriTuru.Gider)?.KategoriAdi);
        await tahminci.EgitAsync([.. Enumerable.Repeat(new EgitimOrnegi("PATI DUNYASI", "Evcil hayvan", KategoriTuru.Gider), 3)]);
        Assert.Equal("Evcil hayvan", tahminci.TahminEt("PATİ DÜNYASI 0042", KategoriTuru.Gider)?.KategoriAdi);
        Assert.Equal("Market", tahminci.TahminEt("MIGROS 12", KategoriTuru.Gider)?.KategoriAdi);
    }

    [Fact]
    public void Hazir_orneklerin_kategorileri_uygulamada_var()
    {
        var gecerli = VarsayilanVeriler.Kategoriler().Select(k => (k.Tur, k.Ad)).ToHashSet();
        var ornekler = KategoriTahminci.HazirOrnekler();
        Assert.All(ornekler, o => Assert.Contains((o.Tur, o.KategoriAdi), gecerli));
        Assert.True(ornekler.Count > 250);
    }

    [Theory]
    [InlineData("İŞLEM: ŞOK Marketler No:123 İSTANBUL TR", "sok marketler")]
    [InlineData("A101 5521", "a101")]
    [InlineData("KADIKÖY", "kadikoy")]
    public void Metin_temizleme(string ham, string temiz) => Assert.Equal(temiz, MetinTemizleyici.Temizle(ham));
}

public class HarcamaTahminiTestleri(ITestOutputHelper cikti)
{
    private static Hareket G(DateOnly tarih, decimal tl, string aciklama = "Market", int? kategori = 1, int id = 0) =>
        new(id == 0 ? HashCode.Combine(tarih, tl, aciklama) : id, tarih, false, tl, aciklama, kategori, "Market", "#000000", null, "Yemek", "#000000", IslemKaynagi.Elle);

    [Fact]
    public void Ay_basindaki_kira_ay_sonuna_yayilmaz()
    {
        // Her ay 1'inde 10.000 kira, her gün 100 harcama. Saf hız hesabı 5. günde 60.000'in üstünü söylerdi.
        var giderler = new List<Hareket>();
        for (var gun = new DateOnly(2026, 6, 1); gun <= new DateOnly(2026, 12, 5); gun = gun.AddDays(1))
        {
            if (gun.Day == 1) giderler.Add(G(gun, 10_000, "Kira"));
            giderler.Add(G(gun, 100));
        }
        var tahmin = HarcamaTahmincisi.Hesapla(giderler, new DateOnly(2026, 12, 5))!;
        Assert.Equal((10_500m, 6), (tahmin.SuAnaKadar, tahmin.GecmisAy));
        Assert.InRange(tahmin.AySonu, 13_000, 22_000);
        Assert.InRange(tahmin.AySonu, tahmin.EnAz, tahmin.EnCok);
    }

    [Fact]
    public void Ayin_son_gununde_tahmin_gercege_esittir()
    {
        var tahmin = HarcamaTahmincisi.Hesapla([G(new(2026, 11, 3), 500), G(new(2026, 12, 10), 750)], new DateOnly(2026, 12, 31))!;
        Assert.Equal((750m, 750m, 750m), (tahmin.AySonu, tahmin.EnAz, tahmin.EnCok));
    }

    [Fact]
    public void Veri_yoksa_tahmin_yoktur() => Assert.Null(HarcamaTahmincisi.Hesapla([], new DateOnly(2026, 12, 5)));

    /// <summary>Örnek verinin her ayının 10'unda ve 20'sinde tahmin yapıp gerçek ay sonuyla ve saf hız hesabıyla karşılaştırır.</summary>
    [Fact]
    public async Task Geriye_donuk_sinamada_saf_hizdan_daha_isabetli()
    {
        var o = new Ortam();
        await o.InitializeAsync();
        try
        {
            await o.Ornek.TanitimiAcAsync();
            var hepsi = (await o.Analiz.HareketlerAsync(new(2026, 7, 1), new(2026, 12, 30))).Where(h => !h.Gelir).ToList();
            var (hata, safHata) = (new List<double>(), new List<double>());
            foreach (var ay in new[] { 9, 10, 11 })
                foreach (var gun in new[] { 10, 20 })
                {
                    var bugun = new DateOnly(2026, ay, gun);
                    var gercek = (double)hepsi.Where(h => h.Tarih.Month == ay).Sum(h => h.Tl);
                    var t = HarcamaTahmincisi.Hesapla([.. hepsi.Where(h => h.Tarih <= bugun)], bugun)!;
                    var saf = (double)t.SuAnaKadar / gun * DateTime.DaysInMonth(2026, ay);
                    hata.Add(Math.Abs((double)t.AySonu - gercek) / gercek);
                    safHata.Add(Math.Abs(saf - gercek) / gercek);
                }
            cikti.WriteLine($"Ortalama hata %{hata.Average() * 100:N1}, saf hız hesabı %{safHata.Average() * 100:N1}");
            Assert.True(hata.Average() < safHata.Average());
            Assert.True(hata.Average() < 0.15, $"%{hata.Average() * 100:N1}");
        }
        finally
        {
            await o.DisposeAsync();
        }
    }
}

public class UyariTestleri : OrtamliTest
{
    private static readonly DateOnly _bugun = new(2026, 12, 30);

    private static Hareket G(int id, DateOnly tarih, decimal tl, string aciklama, int kategori = 1) =>
        new(id, tarih, false, tl, aciklama, kategori, "Kategori", "#000000", null, "Ana", "#000000", IslemKaynagi.Elle);

    private static List<Hareket> Olagan() =>
        [.. Enumerable.Range(1, 20).Select(i => G(i, _bugun.AddDays(-5 * i), 300 + i % 5 * 40, "MIGROS " + i))];

    [Fact]
    public void Sira_disi_tutar_yakalanir_olagan_tutar_yakalanmaz()
    {
        var giderler = Olagan();
        Assert.Empty(new SiraDisiTutarKurali().Bul(giderler, _bugun));
        giderler.Add(G(99, _bugun, 4500, "MIGROS"));
        Assert.Equal(99, Assert.Single(new SiraDisiTutarKurali().Bul(giderler, _bugun)).IslemId);
    }

    [Fact]
    public void Her_ay_odenen_kira_alisilmadik_sayilmaz()
    {
        var giderler = Olagan();
        for (var i = 3; i >= 0; i--) giderler.Add(G(200 + i, _bugun.AddMonths(-i), 17_500, "KIRA ODEMESI", 7));
        Assert.Empty(new SiraDisiTutarKurali().Bul(giderler, _bugun));
    }

    [Fact]
    public void Cift_kayit_yalnizca_birebir_ayniysa_uyarir()
    {
        var kural = new CiftKayitKurali();
        Assert.Empty(kural.Bul([G(1, _bugun, 50, "KAHVE"), G(2, _bugun, 51, "KAHVE"), G(3, _bugun.AddDays(-1), 50, "KAHVE")], _bugun));
        Assert.Single(kural.Bul([G(1, _bugun, 50, "KAHVE"), G(2, _bugun, 50, "KAHVE")], _bugun));
    }

    [Fact]
    public void Zam_duzenli_odemede_yakalanir_markette_aranmaz()
    {
        Hareket Ay(int i, decimal tl) => G(i, _bugun.AddMonths(i - 4), tl, "NETFLIX.COM " + i);
        Assert.Contains("%21", Assert.Single(new ZamKurali().Bul([Ay(1, 189.99m), Ay(2, 189.99m), Ay(3, 189.99m), Ay(4, 229.99m)], _bugun)).Aciklama);
        Assert.Empty(new ZamKurali().Bul([Ay(1, 189.99m), Ay(2, 189.99m), Ay(3, 189.99m), Ay(4, 189.99m)], _bugun));
        Assert.Empty(new ZamKurali().Bul(Olagan(), _bugun));
    }

    [Fact]
    public async Task Tanitim_hesabindaki_iki_tuzak_da_bulunur()
    {
        await O.Ornek.TanitimiAcAsync();
        var uyarilar = await new UyariServisi(O.Analiz, UyariServisi.TumKurallar(), new KapatilanlarDefteri(new AyarServisi(O.Fabrika)), O.Saat).BulAsync();
        Assert.Contains(uyarilar, u => u.Baslik == "Alışılmadık harcama" && u.Aciklama.Contains("TEKNOSA"));
        Assert.Contains(uyarilar, u => u.Baslik.StartsWith("Aynı işlem") && u.Aciklama.Contains("MIGROS"));
        Assert.DoesNotContain(uyarilar, u => u.Aciklama.Contains("KIRA"));
        Assert.True(uyarilar.Count <= 8, string.Join('\n', uyarilar.Select(u => u.Baslik + ": " + u.Aciklama)));
        Assert.Equal(uyarilar.OrderByDescending(u => u.Onem).Select(u => u.Onem), uyarilar.Select(u => u.Onem));
    }
}
