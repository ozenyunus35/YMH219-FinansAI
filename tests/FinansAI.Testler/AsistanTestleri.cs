using System.Net;
using System.Text;
using System.Text.Json;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Asistan;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Testler;

public class AsistanTestleri : OrtamliTest
{
    private const string Anahtar = "test-anahtari-gercek-degil";

    private readonly SahteClaude _sunucu = new();
    private HarcamaTahmincisi Tahminci => new(O.Analiz, O.Saat);
    private UyariServisi Uyarilar => new(O.Analiz, UyariServisi.TumKurallar(), new KapatilanlarDefteri(Ayarlar), O.Saat);
    private NakitAkisiTahmincisi NakitAkisi => new(O.Hesaplar, O.Analiz, O.Abonelikler, O.Borclar, O.Saat);
    private AyarServisi Ayarlar => new(O.Fabrika);

    private YerelAsistan Yerel() => new(O.Hesaplar, O.Islemler, O.Analiz, O.Butceler, O.Hedefler, O.Abonelikler, O.Borclar, Tahminci, Uyarilar, NakitAkisi, O.Saat);

    private FinansAraci[] Araclar() =>
    [
        new HesaplarAraci(O.Hesaplar), new AylikOzetAraci(O.Analiz, O.Saat), new AylikSeriAraci(O.Analiz), new IslemAraAraci(O.Islemler),
        new ButcelerAraci(O.Butceler, O.Saat), new HedefVeBorcAraci(O.Hedefler, O.Borclar, O.Saat), new YaklasanOdemelerAraci(O.Abonelikler), new TahminVeUyariAraci(Tahminci, Uyarilar),
        new NakitAkisiAraci(NakitAkisi)
    ];

    private AsistanServisi Servis() => new(Ayarlar, Yerel(), a => new ClaudeAsistani(a, Araclar(), O.Saat, new HttpClient(_sunucu)), O.Oturum);

    private async Task<AsistanServisi> BulutAcikServis()
    {
        await O.Ornek.TanitimiAcAsync();
        await Ayarlar.YazAsync(AyarAdlari.BulutAsistanIzni, "evet");
        await Ayarlar.YazAsync(AyarAdlari.ClaudeAnahtari, Anahtar);
        return Servis();
    }

    [Fact]
    public async Task Izin_yoksa_disariya_hicbir_sey_gonderilmez()
    {
        await O.Ornek.TanitimiAcAsync();
        await Ayarlar.YazAsync(AyarAdlari.ClaudeAnahtari, Anahtar);
        Assert.Equal("Yerel", (await Servis().SorAsync("Bu ay ne kadar harcadım?")).Motor);
        Assert.Empty(_sunucu.Istekler);
    }

    [Fact]
    public async Task Claude_arac_ister_gercek_rakami_alir_ve_yanitlar()
    {
        var servis = await BulutAcikServis();
        _sunucu.Yanitla(SahteClaude.Arac("aylik_ozet", "{\"ay\":\"2026-11\"}"));
        _sunucu.Yanitla(SahteClaude.Metin("Kasımda şu kadar harcadın."));
        var yanit = await servis.SorAsync("Kasımda ne kadar harcadım?");
        Assert.Equal(("Kasımda şu kadar harcadın.", "Claude", null), (yanit.Metin, yanit.Motor, yanit.Not));

        var ilk = _sunucu.Istekler[0];
        Assert.Equal("claude-opus-5-6", ilk.GetProperty("model").GetString());
        Assert.Equal(9, ilk.GetProperty("tools").GetArrayLength());
        Assert.Equal("default", ilk.GetProperty("fallbacks").GetString());
        Assert.DoesNotContain(Anahtar, ilk.GetRawText());

        // İkinci istekte aracın sonucu, uygulamanın kendi hesabıyla birebir aynı olmalı.
        var son = _sunucu.Istekler[1].GetProperty("messages").EnumerateArray().Last().GetProperty("content")[0];
        Assert.Equal("tool_result", son.GetProperty("type").GetString());
        var icerik = son.GetProperty("content");
        var sonuc = JsonDocument.Parse(icerik.ValueKind == JsonValueKind.String ? icerik.GetString()! : icerik[0].GetProperty("text").GetString()!).RootElement;
        Assert.Equal((await O.Analiz.OzetAsync(new(2026, 11, 1))).BuAy.Gider, sonuc.GetProperty("gider").GetDecimal());

        // Konuşma sürer: üçüncü istek öncekilerin hepsini içerir.
        _sunucu.Yanitla(SahteClaude.Metin("Tamam."));
        await servis.SorAsync("Ya ekimde?");
        Assert.Equal(5, _sunucu.Istekler[2].GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task Claude_bir_harcamanin_nakit_akisina_etkisini_sorabilir()
    {
        var servis = await BulutAcikServis();
        _sunucu.Yanitla(SahteClaude.Arac("nakit_akisi", "{\"gun\":45,\"denenen_tutar\":90000,\"taksit\":3}"));
        _sunucu.Yanitla(SahteClaude.Metin("Alabilirsin."));
        await servis.SorAsync("90 bine telefon alsam?");
        var icerik = _sunucu.Istekler[1].GetProperty("messages").EnumerateArray().Last().GetProperty("content")[0].GetProperty("content");
        var sonuc = JsonDocument.Parse(icerik.ValueKind == JsonValueKind.String ? icerik.GetString()! : icerik[0].GetProperty("text").GetString()!).RootElement;
        Assert.Equal(2, sonuc.GetProperty("hareketler").EnumerateArray().Count(h => h.GetProperty("ad").GetString() == "Denenen harcama" && h.GetProperty("tl").GetDecimal() == -30_000));
        Assert.Equal((await NakitAkisi.HesaplaAsync(45)).Baslangic, sonuc.GetProperty("elde").GetDecimal());
    }

    [Fact]
    public async Task Hatali_arac_cagrisi_konusmayi_bozmaz()
    {
        var servis = await BulutAcikServis();
        _sunucu.Yanitla(SahteClaude.Arac("aylik_ozet", "{\"ay\":\"geçen ay\"}"));
        _sunucu.Yanitla(SahteClaude.Arac("islem_sil", "{}"));
        _sunucu.Yanitla(SahteClaude.Metin("Olmadı."));
        Assert.Equal("Olmadı.", (await servis.SorAsync("x?")).Metin);
        Assert.True(_sunucu.Istekler[1].GetProperty("messages").EnumerateArray().Last().GetProperty("content")[0].GetProperty("is_error").GetBoolean());
        Assert.Contains("islem_sil", _sunucu.Istekler[2].GetProperty("messages").EnumerateArray().Last().GetRawText());
    }

    [Theory]
    [InlineData(401, "{\"type\":\"error\",\"error\":{\"type\":\"authentication_error\",\"message\":\"invalid x-api-key\"}}", "anahtarı geçersiz")]
    [InlineData(400, "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"Your credit balance is too low\"}}", "kredin bitmiş")]
    [InlineData(429, "{\"type\":\"error\",\"error\":{\"type\":\"rate_limit_error\",\"message\":\"slow down\"}}", "çok sık")]
    [InlineData(529, "{\"type\":\"error\",\"error\":{\"type\":\"overloaded_error\",\"message\":\"busy\"}}", "yoğun")]
    public async Task Claude_hata_verirse_yerel_motor_yanitlar(int kod, string govde, string beklenen)
    {
        var servis = await BulutAcikServis();
        _sunucu.Yanitla(govde, kod);
        var yanit = await servis.SorAsync("Bu ay ne kadar harcadım?");
        Assert.Equal("Yerel", yanit.Motor);
        Assert.Contains(beklenen, yanit.Not);
        Assert.Contains("harcadın", yanit.Metin);

        // Hatadan sonraki soru temiz bir geçmişle başlar.
        _sunucu.Yanitla(SahteClaude.Metin("Düzeldi."));
        Assert.Equal("Düzeldi.", (await servis.SorAsync("Tekrar?")).Metin);
        Assert.Equal(1, _sunucu.Istekler[^1].GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task Internet_yoksa_ya_da_ret_gelirse_yerel_motor_yanitlar()
    {
        var servis = await BulutAcikServis();
        _sunucu.BaglantiyiKopar = true;
        Assert.Contains("bağlanılamadı", (await servis.SorAsync("Bu ay ne kadar harcadım?")).Not);
        _sunucu.BaglantiyiKopar = false;
        _sunucu.Yanitla(SahteClaude.Mesaj("[]", "refusal"));
        Assert.Contains("yanıtlayamadı", (await servis.SorAsync("Bu ay ne kadar harcadım?")).Not);
    }

    [Fact]
    public async Task Sonsuz_arac_dongusu_durdurulur()
    {
        var servis = await BulutAcikServis();
        for (var i = 0; i < 20; i++) _sunucu.Yanitla(SahteClaude.Arac("hesaplar", "{}"));
        Assert.Equal("Yerel", (await servis.SorAsync("Bu ay ne kadar harcadım?")).Motor);
        Assert.Equal(8, _sunucu.Istekler.Count);
    }

    [Fact]
    public async Task Konusma_sonraki_kullaniciya_tasinmaz()
    {
        var servis = await BulutAcikServis();
        _sunucu.Yanitla(SahteClaude.Metin("Bir."));
        await servis.SorAsync("Gizli sorum");
        await O.Kimlik.CikisYapAsync();
        await O.Kimlik.KayitOlAsync("ayse", "Ayşe Fatma", Ortam.Parola);
        Assert.False(await servis.BulutAcikMiAsync());
        await Ayarlar.YazAsync(AyarAdlari.BulutAsistanIzni, "evet");
        await Ayarlar.YazAsync(AyarAdlari.ClaudeAnahtari, Anahtar);
        _sunucu.Yanitla(SahteClaude.Metin("İki."));
        await servis.SorAsync("Merhaba");
        Assert.DoesNotContain("Gizli", _sunucu.Istekler[^1].GetRawText());
    }

    [Theory]
    [InlineData("Bu ay ne kadar harcadım?", "Bu ay toplam")]
    [InlineData("bu ay neden çok harcadım", "En çok artanlar")]
    [InlineData("Bütçemde ne kadar kaldı?", "Ayın bitmesine 1 gün var")]
    [InlineData("Ay sonunda ne kadar harcamış olurum?", "Ay sonunda yaklaşık")]
    [InlineData("Ne kadar param var?", "Net varlığın")]
    [InlineData("Hedeflerim ne durumda?", "Yaz tatili")]
    [InlineData("Teknosa borcum ne kadar?", "Teknosa (telefon)")]
    [InlineData("Yaklaşan ödemelerim neler?", "Önümüzdeki 30 günde")]
    [InlineData("Şüpheli bir harcama var mı?", "TEKNOSA")]
    [InlineData("Nasıl tasarruf edebilirim?", "%20 azaltırsan")]
    [InlineData("Bu ay ne kadar kazandım?", "toplam gelirin")]
    [InlineData("Kasım ayında markete ne kadar verdim?", "Kasım ayında Market için")]
    [InlineData("geçen ay migrosta ne kadar harcadım", "Geçen ay MIGROS için")]
    [InlineData("Bugün markete ne kadar harcadım?", "Bugün Market için harcaman yok")]
    [InlineData("Hava nasıl olacak?", "yanıtlayamıyorum")]
    public async Task Yerel_motor_sorulari_tanir(string soru, string beklenen)
    {
        await O.Ornek.TanitimiAcAsync();
        Assert.Contains(beklenen, (await Yerel().SorAsync(soru)).Metin);
    }

    [Fact]
    public async Task Yerel_motorun_rakamlari_servislerle_aynidir()
    {
        await O.Ornek.TanitimiAcAsync();
        var kasim = (await O.Analiz.HareketlerAsync(new(2026, 11, 1), new(2026, 11, 30))).Where(h => h.Kategori == "Market").Sum(h => h.Tl);
        Assert.Contains(kasim.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")), (await Yerel().SorAsync("kasımda markete ne kadar harcadım")).Metin);
    }

    [Fact]
    public async Task Bos_ve_cok_uzun_soru_reddedilir()
    {
        await O.Ornek.TanitimiAcAsync();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis().SorAsync("  "));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis().SorAsync(new string('a', 1001)));
    }

    [Fact]
    public async Task Bos_hesapta_hicbir_soru_cokmez()
    {
        await O.Kimlik.KayitOlAsync("yunus", "Yunus", Ortam.Parola);
        foreach (var soru in new[] { "ne kadar harcadım", "neden", "bütçe", "tahmin", "bakiye", "hedef", "borç", "abonelik", "uyarı", "tasarruf", "gelir" })
            Assert.NotEmpty((await Yerel().SorAsync(soru)).Metin);
        foreach (var arac in Araclar())
            Assert.NotEmpty(await arac.CalistirAsync(new Dictionary<string, JsonElement>(), default));
    }

    /// <summary>İnternete çıkmadan Claude API'nin yanıtlarını taklit eder ve gelen istekleri saklar.</summary>
    private sealed class SahteClaude : HttpMessageHandler
    {
        private readonly Queue<(int Kod, string Govde)> _yanitlar = new();

        public List<JsonElement> Istekler { get; } = [];
        public bool BaglantiyiKopar { get; set; }

        public void Yanitla(string govde, int kod = 200) => _yanitlar.Enqueue((kod, govde));

        public static string Metin(string metin) => Mesaj($"[{{\"type\":\"text\",\"text\":{JsonSerializer.Serialize(metin)},\"citations\":null}}]", "end_turn");
        public static string Arac(string ad, string girdi) => Mesaj($"[{{\"type\":\"tool_use\",\"id\":\"toolu_{Guid.NewGuid():N}\",\"name\":\"{ad}\",\"input\":{girdi}}}]", "tool_use");

        public static string Mesaj(string icerik, string durum) =>
            $"{{\"id\":\"msg_1\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"claude-opus-5-6\",\"content\":{icerik},\"stop_reason\":\"{durum}\",\"stop_sequence\":null,\"usage\":{{\"input_tokens\":1,\"output_tokens\":1}}}}";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
        {
            if (BaglantiyiKopar) throw new HttpRequestException("bağlantı yok");
            Istekler.Add(JsonDocument.Parse(await istek.Content!.ReadAsStringAsync(iptal)).RootElement.Clone());
            var (kod, govde) = _yanitlar.Dequeue();
            return new HttpResponseMessage((HttpStatusCode)kod) { Content = new StringContent(govde, Encoding.UTF8, "application/json"), RequestMessage = istek };
        }
    }
}
