using System.Text;
using FinansAI.Core.Ekstre;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Testler;

public class FisOrnekleriTestleri
{
    /// <summary>Türkiye'deki yaygın fiş ve slip düzenleri. Satırlar " / " ile ayrılmıştır.</summary>
    [Theory]
    [InlineData("BIM BIRLESIK MAGAZALAR A.S. / ELAZIG MERKEZ SUBESI / TARIH:28.12.2026 SAAT:17:21 / FIS NO:0214 / EKMEK %1 *10,00 / TOPLAM *86,95 / TOPKDV *2,10 / KREDI KARTI *86,95", "BIM BIRLESIK MAGAZALAR A.S.", "2026-12-28", 86.95)]
    [InlineData("A101 / YENI MAGAZACILIK A.S. / TARIH 27/12/2026 19:05 / TOPLAM KDV *7,32 / TOPLAM *214,40 / NAKIT *250,00 / PARA USTU *35,60", "A101", "2026-12-27", 214.40)]
    [InlineData("KOFTECI YUSUF / LEZZET SK. NO:5 ELAZIG / TARIH: 26.12.2026 / TOPLAM *420,00 / ODENEN NAKIT *500,00 / PARA USTU *80,00", "KOFTECI YUSUF", "2026-12-26", 420)]
    [InlineData("PETROL OFISI A.S. / ELAZIG YOLU SUBESI / 28.12.2026 08:41 / MIKTAR 28,45 LT / BIRIM FIYAT 43,93 / TUTAR 1.250,00 TL / KREDI KARTI 1.250,00", "PETROL OFISI A.S.", "2026-12-28", 1250)]
    [InlineData("SHELL & TURCAS PETROL A.S. / TARIH: 20.12.2026 SAAT: 12:11 / LT FIYATI: 44,10 / TUTAR: 1.375,92 / KDV %20 TUTARI: 229,32", "SHELL & TURCAS PETROL A.S.", "2026-12-20", 1375.92)]
    [InlineData("AKBANK / UYE ISYERI: MIGROS TICARET A.S. / TERMINAL NO: 12345678 / TARIH: 28/12/2026 SAAT: 14:32 / KART NO: 5412 **** **** 1234 / TUTAR: 1.250,00 TL / ONAY KODU: 123456", "MIGROS TICARET A.S.", "2026-12-28", 1250)]
    [InlineData("GARANTI BBVA / ISYERI: ARCELIK A.S. / TARIH 10.12.2026 / 3 TAKSIT / TAKSIT TUTARI 1.000,00 / TOPLAM TUTAR 3.000,00", "ARCELIK A.S.", "2026-12-10", 3000)]
    [InlineData("GRAND OTEL ELAZIG / TARIH: 18.12.2026 / KONAKLAMA 1 GECE *2.400,00 / TOPLAM *2.400,00", "GRAND OTEL ELAZIG", "2026-12-18", 2400)]
    [InlineData("CIFTLIK KASAP / TARIH: 19.12.2026 / KIYMA 1KG *520,00 / TOPLAM *520,00", "CIFTLIK KASAP", "2026-12-19", 520)]
    [InlineData("TURK TELEKOM A.S. / TARIH 10.12.2026 / ODENECEK TUTAR 589,90", "TURK TELEKOM A.S.", "2026-12-10", 589.90)]
    [InlineData("OFIS KIRTASIYE / TARIH 10.12.2026 / TOPLAM 120,00", "OFIS KIRTASIYE", "2026-12-10", 120)]
    [InlineData("YEMEKSEPETI / SIPARIS TARIHI 2026-12-27 20:11 / SIPARIS TUTARI 312,50 TL / TOPLAM 312,50 TL", "YEMEKSEPETI", "2026-12-27", 312.50)]
    [InlineData("KIRTASIYE UMIT / TARIH 16.12.2026 / DEFTER *45,00 / TOPLAM (KDV DAHIL) *45,00", "KIRTASIYE UMIT", "2026-12-16", 45)]
    [InlineData("ENERJISA ELEKTRIK / DONEM 01.11.2026 - 30.11.2026 / FATURA TARIHI 05.12.2026 / ODENECEK TUTAR 745,60", "ENERJISA ELEKTRIK", "2026-12-05", 745.60)]
    [InlineData("ELAZIG BELEDIYESI / SU FATURASI / SON ODEME TARIHI 28.12.2026 / FATURA TARIHI 20.12.2026 / ODENECEK TUTAR 312,40", "ELAZIG BELEDIYESI", "2026-12-20", 312.40)]
    [InlineData("e-Arşiv Fatura / ETTN: 7f3a9c12-55e1-4b9a / Teknoloji Dünyası Bilişim Ltd. Şti. / Fatura Tarihi: 25-12-2026 / Hesaplanan KDV(%20) 200,00 / Vergiler Dahil Toplam Tutar 1.200,00 / Ödenecek Tutar 1.200,00", "Teknoloji Dünyası Bilişim Ltd. Şti.", "2026-12-25", 1200)]
    [InlineData("CARREFOURSA / TARIH 23.12.2026 / TOPLAM *1.234.50 / KREDI KARTI *1.234.50", "CARREFOURSA", "2026-12-23", 1234.50)]
    [InlineData("MIGROS TICARET A.S. / 17.12.2026 18:20 / URUNLER TOPLAMI *312,40 / INDIRIM -*30,00 / ODENECEK *282,40", "MIGROS TICARET A.S.", "2026-12-17", 282.40)]
    [InlineData("HAKMAR / TARIH 13.12.2026 / TOPLAM KALEM: 4 / TOPLAM *156,75 / NAKIT *156,75", "HAKMAR", "2026-12-13", 156.75)]
    [InlineData("BAKKAL HALIL / TARIH 20.12.2026 / SUT 45,00 / NAKIT 100,00 / PARA USTU 55,00", "BAKKAL HALIL", "2026-12-20", 45)]
    public void Yaygin_fisler_okunur(string fis, string isyeri, string tarih, double tutar) =>
        Assert.Equal(new FisBilgisi(isyeri, DateOnly.Parse(tarih), (decimal)tutar), FisCozucu.Coz(fis.Replace(" / ", "\n"), new(2026, 12, 30)));
}

public class EkstreDuzenTestleri : OrtamliTest
{
    private static EkstreSonucu Csv(byte[] dosya) => new CsvOkuyucu().Oku(new MemoryStream(dosya));

    [Theory]
    [InlineData("28 Aralık 2026")]
    [InlineData("28.Ara.2026")]
    [InlineData("28 Ara 2026 14:05")]
    public void Ay_adiyla_yazilan_tarih(string tarih) => Assert.Equal(new DateOnly(2026, 12, 28), EkstreOkuyucu.TarihCoz(tarih));

    [Fact]
    public void Yonu_harfle_verilen_dokum()
    {
        var sonuc = Csv(Encoding.UTF8.GetBytes("Tarih;Açıklama;Tutar;Borç/Alacak\n01.12.2026;KIRA;5.000,00;B\n02.12.2026;MAAŞ;48.500,00;A\n"));
        Assert.Equal([-5_000m, 48_500m], sonuc.Satirlar.Select(s => s.Tutar));
    }

    [Fact]
    public void Excelin_unicode_metin_dosyasi()
    {
        var sonuc = Csv([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("Tarih\tAçıklama\tTutar\n01.12.2026\tŞOK MARKET\t-150,25\n")]);
        Assert.Equal(new EkstreSatiri(new(2026, 12, 1), "ŞOK MARKET", -150.25m), Assert.Single(sonuc.Satirlar));
    }

    [Fact]
    public async Task Kart_ekstresindeki_harcama_gider_odeme_gelir_sayilir()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var kart = await O.Hesaplar.EkleAsync(new KrediKarti("Kart", 10_000, 20, 30));
        var dosya = Path.Combine(O.Yollar.Klasor, "kart.csv");
        await File.WriteAllTextAsync(dosya, "Tarih;Açıklama;Tutar;Bonus\n28.12.2026;TRENDYOL;350,00;3,50\n28.12.2026;MIGROS;90,00;0,90\n29.12.2026;ODEME - TESEKKUR EDERIZ;-1.000,00;0,00\n");
        var servis = new EkstreServisi(O.Fabrika, [new CsvOkuyucu()], new FinansAI.YapayZeka.Kategori.KategoriTahminci());
        Assert.Equal([-350m, -90m, 1_000m], (await servis.OnizleAsync(dosya, kart)).Satirlar.Select(s => s.Tutar));
    }
}

public class HesapDogrulukTestleri : OrtamliTest
{
    [Fact]
    public async Task Finans_sagligi_kaydi_olmayan_aylari_ortalamaya_katmaz()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus Emre", Ortam.Parola);
        var banka = await O.Hesaplar.EkleAsync(new BankaHesabi("Banka", acilisBakiyesi: 30_000));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gelir, banka, 3_000, new(2026, 11, 1), "Burs"));
        await O.Islemler.EkleAsync(new IslemGirdisi(IslemTuru.Gider, banka, 5_000, new(2026, 11, 12), "Kira"));
        var saglik = await O.Analiz.SaglikAsync(await O.Hesaplar.NetVarlikAsync(), 0, []);
        Assert.Contains(saglik!.Olcutler, o => o.Aciklama.Contains("5,6 ay") || o.Aciklama.Contains("5.6 ay"));
    }

    [Fact]
    public void Kira_erken_odenince_harcama_artti_denmez()
    {
        var bugun = new DateOnly(2026, 12, 3);
        List<Hareket> giderler = [];
        for (var i = 1; i <= 3; i++) giderler.Add(H(new DateOnly(2026, 12, 5).AddMonths(-i), "KIRA", 5_000));
        for (var i = 1; i <= 3; i++) giderler.Add(H(new DateOnly(2026, 12, 2).AddMonths(-i), "TAMIRCI " + (char)('A' + i), 300));
        giderler.Add(H(new(2026, 12, 2), "KIRA", 5_000));
        Assert.Empty(new KategoriArtisiKurali().Bul([.. giderler.OrderBy(g => g.Tarih)], bugun));

        static Hareket H(DateOnly t, string ad, decimal tl) => new(t.DayNumber, t, false, tl, ad, null, "Ev", "#000000", null, "Ev", "#000000", IslemKaynagi.Elle);
    }
}
