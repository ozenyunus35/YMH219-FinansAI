using System.IO.Compression;
using System.Text;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ekstre;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Veri;

namespace FinansAI.Testler;

public class EkstreTestleri : OrtamliTest
{
    private static EkstreSonucu Csv(string metin, Encoding? kodlama = null) =>
        new CsvOkuyucu().Oku(new MemoryStream((kodlama ?? Encoding.UTF8).GetBytes(metin)));

    [Theory]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("-250,00 TL", -250.0)]
    [InlineData("250,00-", -250.0)]
    [InlineData("(99.90)", -99.90)]
    [InlineData("1.234", 1234.0)]
    [InlineData("1.234.567", 1234567.0)]
    [InlineData("12,5", 12.5)]
    [InlineData("₺ 45", 45.0)]
    [InlineData("", null)]
    [InlineData("TL", null)]
    public void Tutar_bicimleri(string metin, double? beklenen) => Assert.Equal((decimal?)beklenen, EkstreOkuyucu.TutarCoz(metin));

    [Fact]
    public void Ust_bilgili_turkce_dokum_okunur()
    {
        var sonuc = Csv("""
            Müşteri;Yunus
            ;;;
            İşlem Tarihi;Açıklama;İşlem Tutarı;Bakiye
            28.12.2026;MIGROS   KADIKOY;-1.234,56;8.765,44
            29.12.2026 14:05;"MAAS; ARALIK";48.500,00;57.265,44
            toplam;;x;
            """);
        Assert.Equal(1, sonuc.Atlanan);
        Assert.Equal([new(new(2026, 12, 28), "MIGROS KADIKOY", -1234.56m), new(new(2026, 12, 29), "MAAS; ARALIK", 48_500m)], sonuc.Satirlar);
    }

    [Fact]
    public void Borc_alacak_sutunlu_ve_windows1254_dosya_okunur()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var sonuc = Csv("Tarih,Açıklama,Borç,Alacak\n01/12/2026,ŞOK MARKET,\"150,25\",\n02/12/2026,İADE,,\"20,00\"\n", Encoding.GetEncoding(1254));
        Assert.Equal([-150.25m, 20m], sonuc.Satirlar.Select(s => s.Tutar));
        Assert.Equal("ŞOK MARKET", sonuc.Satirlar[0].Aciklama);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ad;soyad\nyunus;özen")]
    [InlineData("tarih;açıklama;tutar\n")]
    public void Anlamsiz_dosya_anlasilir_hata_verir(string metin) => Assert.Throws<DogrulamaHatasi>(() => Csv(metin));

    [Fact]
    public void Excel_dosyasi_okunur_tarih_ve_ortak_metinler_cozulur()
    {
        using var bellek = new MemoryStream();
        using (var zip = new ZipArchive(bellek, ZipArchiveMode.Create, leaveOpen: true))
        {
            const string x = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
            Yaz(zip, "xl/sharedStrings.xml", $"<sst {x}><si><t>Tarih</t></si><si><t>Açıklama</t></si><si><t>Tutar</t></si><si><r><t>BIM </t></r><r><t>MARKET</t></r></si></sst>");
            Yaz(zip, "xl/styles.xml", $"<styleSheet {x}><cellXfs><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/></cellXfs></styleSheet>");
            Yaz(zip, "xl/worksheets/sheet1.xml", $"<worksheet {x}><sheetData>" +
                "<row><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"D1\" t=\"s\"><v>2</v></c></row>" +
                "<row><c r=\"A2\" s=\"1\"><v>46385</v></c><c r=\"B2\" t=\"s\"><v>3</v></c><c r=\"D2\"><v>-1234.5</v></c></row></sheetData></worksheet>");
        }
        bellek.Position = 0;
        var satir = Assert.Single(new ExcelOkuyucu().Oku(bellek).Satirlar);
        Assert.Equal(new EkstreSatiri(DateOnly.FromDateTime(DateTime.FromOADate(46385)), "BIM MARKET", -1234.5m), satir);

        static void Yaz(ZipArchive zip, string ad, string icerik)
        {
            using var y = new StreamWriter(zip.CreateEntry(ad).Open());
            y.Write(icerik);
        }
    }

    [Fact]
    public void Bozuk_excel_cokmez() =>
        Assert.Throws<DogrulamaHatasi>(() => new ExcelOkuyucu().Oku(new MemoryStream("bu bir zip değil"u8.ToArray())));

    [Fact]
    public async Task Ice_aktarma_kategori_onerir_ve_ikinci_kez_eklemez()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus", Ortam.Parola);
        var hesap = await O.Hesaplar.EkleAsync(new BankaHesabi("Banka"));
        var servis = new EkstreServisi(O.Fabrika, [new CsvOkuyucu(), new ExcelOkuyucu()], new SahteTahminci());
        var yol = Path.Combine(O.Yollar.Klasor, "ekstre.csv");
        await File.WriteAllTextAsync(yol, "Tarih;Açıklama;Tutar\n28.12.2026;MIGROS;-100,00\n28.12.2026;MIGROS;-100,00\n29.12.2026;BILINMEYEN;-50,00\n");

        var onizleme = (await servis.OnizleAsync(yol, hesap)).Satirlar;
        Assert.All(onizleme, s => Assert.True(s.Secili));
        Assert.Equal(0.9, onizleme[0].Guven);
        Assert.Null(onizleme[2].KategoriId);
        Assert.Equal(3, await servis.KaydetAsync(hesap, onizleme));

        var satirlar = await O.Islemler.ListeleAsync(new IslemFiltresi());
        Assert.Equal(["Kategorisiz", "Market", "Market"], satirlar.Select(s => s.Kategori));
        Assert.Equal(0.9, satirlar[1].TahminGuveni);
        Assert.Equal(-250, (await O.Hesaplar.ListeleAsync()).Single(h => h.Hesap.Id == hesap).Bakiye);

        // Aynı dosya yeniden yüklenince hiçbir satır seçili gelmez.
        var tekrar = (await servis.OnizleAsync(yol, hesap)).Satirlar;
        Assert.All(tekrar, s => Assert.True(s.ZatenVar && !s.Secili));
        Assert.Equal(0, await servis.KaydetAsync(hesap, tekrar));

        // Yalnızca kullanıcının onayladıkları eğitime girer.
        Assert.Empty(await O.Islemler.EgitimOrnekleriAsync());
        await O.Islemler.KategoriyiDegistirAsync(satirlar[1].Id, satirlar[1].KategoriId);
        Assert.Equal("Market", Assert.Single(await O.Islemler.EgitimOrnekleriAsync()).KategoriAdi);
    }

    [Fact]
    public async Task Tcmb_xml_cozulur()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?><Tarih_Date>
            <Currency CurrencyCode="USD"><Unit>1</Unit><ForexBuying>42.1234</ForexBuying></Currency>
            <Currency CurrencyCode="EUR"><Unit>10</Unit><ForexBuying>490</ForexBuying></Currency>
            <Currency CurrencyCode="JPY"><Unit>100</Unit><ForexBuying>27</ForexBuying></Currency>
            <Currency CurrencyCode="GBP"><Unit>1</Unit><ForexBuying></ForexBuying></Currency></Tarih_Date>
            """;
        var kurlar = await TcmbKurSaglayici.CozAsync(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
        Assert.Equal(new Dictionary<ParaBirimi, decimal> { [ParaBirimi.USD] = 42.1234m, [ParaBirimi.EUR] = 49m }, kurlar);
    }

    private sealed class SahteTahminci : IKategoriTahminci
    {
        public Task EgitAsync(IReadOnlyCollection<EgitimOrnegi> ornekler, CancellationToken iptal = default) => Task.CompletedTask;
        public KategoriTahmini? TahminEt(string aciklama, KategoriTuru tur) => aciklama == "MIGROS" ? new("Market", 0.9) : null;
    }
}
