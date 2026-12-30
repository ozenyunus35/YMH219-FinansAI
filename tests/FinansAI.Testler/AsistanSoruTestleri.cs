using FinansAI.Core.Servisler;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Asistan;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Testler;

/// <summary>Örnek hesapla, bir kullanıcının gerçekten yazacağı sorular. Yanıtın doğru konuya ve doğru döneme ait olduğuna bakılır.</summary>
public class AsistanSoruTestleri(AsistanSoruTestleri.OrnekHesap ornek) : IClassFixture<AsistanSoruTestleri.OrnekHesap>
{
    /// <summary>Örnek hesap bütün sorular için bir kez kurulur.</summary>
    public sealed class OrnekHesap : IAsyncLifetime
    {
        private readonly Ortam _o = new();
        public YerelAsistan Asistan { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _o.InitializeAsync();
            await _o.Ornek.TanitimiAcAsync();
            var uyarilar = new UyariServisi(_o.Analiz, UyariServisi.TumKurallar(), new KapatilanlarDefteri(new AyarServisi(_o.Fabrika)), _o.Saat);
            Asistan = new(_o.Hesaplar, _o.Islemler, _o.Analiz, _o.Butceler, _o.Hedefler, _o.Abonelikler, _o.Borclar, new(_o.Analiz, _o.Saat), uyarilar,
                new(_o.Hesaplar, _o.Analiz, _o.Abonelikler, _o.Borclar, _o.Saat), _o.Saat);
        }

        public Task DisposeAsync() => _o.DisposeAsync();
    }

    [Theory]
    [InlineData("Bu ay kaç para harcamışım", "Bu ay toplam")]
    [InlineData("harcadığım para", "Bu ay toplam")]
    [InlineData("gecen ay markete ne kadar harcadim", "Geçen ay Market için")]
    [InlineData("yemeğe ne kadar harcadım", "Bu ay Yemek için")]
    [InlineData("faturaya ne kadar verdim", "Faturalar için")]
    [InlineData("benzine ne kadar harcadim", "Akaryakıt için")]
    [InlineData("benzin harcamam", "Akaryakıt için")]
    [InlineData("dışarıda yemeğe ne kadar harcadım", "Restoran ve kafe için")]
    [InlineData("kuaföre ne kadar verdim", "\"kuafore\" ile eşleşen bir kayıt bulamadım")]
    [InlineData("kasımda sağlığa ne kadar harcadım", "Kasım ayında")]
    [InlineData("geçen yıl ne kadar harcadım", "Geçen yıl")]
    [InlineData("son 7 günde ne kadar harcadım", "Son 7 günde toplam")]
    [InlineData("son 30 gün harcamam", "Son 30 günde toplam")]
    [InlineData("2025 kasım ne kadar harcadım", "Kasım 2025 ayında kayıtlı harcaman yok")]
    [InlineData("bu ay geçen aya göre ne kadar fazla harcadım", "Bir önceki dönemin aynı günlerine göre")]
    [InlineData("bu ay geçen aydan fazla mı harcadım", "Bir önceki dönemin aynı günlerine göre")]
    [InlineData("harcamalarım arttı mı", "Bir önceki dönemin aynı günlerine göre")]
    [InlineData("kasım ile aralığı karşılaştır", "Kasım ayında")]
    [InlineData("kredi kartı borcum ne kadar", "kart borcun var")]
    [InlineData("kartımda ne kadar borç var", "kart borcun var")]
    [InlineData("kaç taksitim kaldı", "8 taksit kaldı")]
    [InlineData("toplam varlığım ne kadar", "Net varlığın")]
    [InlineData("net varlığım ne kadar", "Net varlığın")]
    [InlineData("bu ay ne kadar tasarruf ettim", "Gelirinden")]
    [InlineData("bu ay ne kadar para kaldı", "Bu ay gelirin")]
    [InlineData("geçen ay ne kadar biriktirdim", "Geriye")]
    [InlineData("bu ay gelir giderim ne kadar", "Bu ay gelirin")]
    [InlineData("maaşım ne zaman yatıyor", "1 Ocak")]
    [InlineData("en pahalı harcamam hangisi", "TEKNOSA: 24.999,00 TL")]
    [InlineData("geçen ay en büyük harcamam ne", "KIRA ODEMESI")]
    [InlineData("en çok hangi markette harcadım", "en çok harcadığın yerler")]
    [InlineData("geçen ay bütçemi aştım mı", "Kasım ayında")]
    [InlineData("her gün ortalama ne kadar harcıyorum", "günde yaklaşık")]
    [InlineData("ortalama aylık harcamam", "ortalamasına göre ayda")]
    [InlineData("markete ayda ortalama ne kadar veriyorum", "Market için ayda")]
    [InlineData("bu ay kaç işlem var", "işlemin var")]
    [InlineData("geçen ay yemeksepeti kaç kere", "\"yemeksepeti\" ile eşleşen bir kayıt yok")]
    [InlineData("bu ay yemeksepeti kaç kere", "YEMEKSEPETI için")]
    [InlineData("migrosta ne kadar harcadım", "MIGROS için")]
    [InlineData("dün markete gittim mi", "Dün")]
    [InlineData("yaz tatili için ne kadar kaldı", "Yaz tatili: %43 tamam")]
    [InlineData("netflix ne zaman çekilecek", "Netflix için sıradaki ödeme 6 Ocak")]
    [InlineData("bu ay hangi faturalar gelecek", "Önümüzdeki 30 günde")]
    [InlineData("çift çekim olmuş mu", "iki kez çekilmiş olabilir")]
    [InlineData("param ay sonuna yeter mi", "paran yetiyor")]
    [InlineData("ay sonuna ne kadar kalır", "En büyük çıkışlar")]
    [InlineData("nasıl tasarruf edebilirim", "kısması en kolay")]
    [InlineData("hava nasıl olacak", "yanıtlayamıyorum")]
    public async Task Gercek_sorular(string soru, string beklenen) => Assert.Contains(beklenen, (await ornek.Asistan.SorAsync(soru)).Metin);
}
