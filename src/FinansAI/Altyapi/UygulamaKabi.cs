using System.Net.Http;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ekstre;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Servisler;
using FinansAI.Giris;
using FinansAI.Moduller;
using FinansAI.Veri;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Asistan;
using FinansAI.YapayZeka.Kategori;
using FinansAI.YapayZeka.Uyarilar;
using Microsoft.Extensions.DependencyInjection;

namespace FinansAI.Altyapi;

/// <summary>Hangi arayüzün (interface) hangi sınıfla karşılanacağı yalnızca burada belirlenir.</summary>
public static class UygulamaKabi
{
    public static ServiceProvider Olustur(UygulamaYollari yollar)
    {
        var servisler = new ServiceCollection();

        servisler.AddSingleton(yollar);
        servisler.AddSingleton(TimeProvider.System);
        servisler.AddSingleton<DosyadaAnahtarDeposu, DpapiAnahtarDeposu>();
        servisler.AddSingleton<IAnahtarDeposu>(s => s.GetRequiredService<DosyadaAnahtarDeposu>());
        servisler.AddSingleton<IImzalayici, HmacImzalayici>();
        servisler.AddSingleton<IParolaOzetleyici, ParolaOzetleyici>();
        servisler.AddSingleton<IOturum, Oturum>();
        servisler.AddSingleton(s => VeritabaniKurulumu.Secenekler(yollar, s.GetRequiredService<IAnahtarDeposu>()));
        servisler.AddSingleton<ICalismaBirimiFabrikasi, CalismaBirimiFabrikasi>();
        servisler.AddSingleton<DenetimServisi>();
        servisler.AddSingleton<KimlikServisi>();
        servisler.AddSingleton<OrnekVeriServisi>();
        servisler.AddSingleton<AyarServisi>();
        servisler.AddSingleton<YedekServisi>();
        servisler.AddSingleton<AyarDosyasi>();
        servisler.AddSingleton<VeriOlaylari>();

        servisler.AddSingleton<IKurSaglayici>(_ => new TcmbKurSaglayici(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));
        servisler.AddSingleton<KurServisi>();
        servisler.AddSingleton<HesapServisi>();
        servisler.AddSingleton<KategoriServisi>();
        servisler.AddSingleton<IslemServisi>();
        servisler.AddSingleton<AnalizServisi>();
        servisler.AddSingleton<ButceServisi>();
        servisler.AddSingleton<HedefServisi>();
        servisler.AddSingleton<AbonelikServisi>();
        servisler.AddSingleton<BorcServisi>();
        servisler.AddSingleton<RaporServisi>();
        servisler.AddSingleton<TakvimServisi>();

        servisler.AddSingleton<EkstreOkuyucu, CsvOkuyucu>();
        servisler.AddSingleton<EkstreOkuyucu, ExcelOkuyucu>();
        servisler.AddSingleton<EkstreServisi>();

        servisler.AddSingleton<IKategoriTahminci, KategoriTahminci>();
        servisler.AddSingleton<HarcamaTahmincisi>();
        servisler.AddSingleton<TasarrufOnericisi>();
        foreach (var kural in UyariServisi.TumKurallar()) servisler.AddSingleton(kural);
        servisler.AddSingleton<KapatilanlarDefteri>();
        servisler.AddSingleton<UyariServisi>();
        servisler.AddSingleton<TekrarBulucu>();
        servisler.AddSingleton<BenzerIslemler>();
        servisler.AddSingleton<NakitAkisiTahmincisi>();
        servisler.AddSingleton<IYaziTanima>(_ => MacYaziTanima.Kullanilabilir ? new MacYaziTanima() : new WindowsYaziTanima());
        servisler.AddSingleton<FisOkuyucu>();

        servisler.AddSingleton<FinansAraci, HesaplarAraci>();
        servisler.AddSingleton<FinansAraci, AylikOzetAraci>();
        servisler.AddSingleton<FinansAraci, AylikSeriAraci>();
        servisler.AddSingleton<FinansAraci, IslemAraAraci>();
        servisler.AddSingleton<FinansAraci, ButcelerAraci>();
        servisler.AddSingleton<FinansAraci, HedefVeBorcAraci>();
        servisler.AddSingleton<FinansAraci, YaklasanOdemelerAraci>();
        servisler.AddSingleton<FinansAraci, TahminVeUyariAraci>();
        servisler.AddSingleton<FinansAraci, NakitAkisiAraci>();
        servisler.AddSingleton<YerelAsistan>();
        servisler.AddSingleton<Func<string, IAsistan>>(s => anahtar =>
            new ClaudeAsistani(anahtar, s.GetServices<FinansAraci>(), s.GetRequiredService<TimeProvider>()));
        servisler.AddSingleton<AsistanServisi>();

        servisler.AddTransient<FrmGiris>();
        servisler.AddTransient<FrmAna>();
        foreach (var sayfa in Sayfalar.Tumu) servisler.AddTransient(sayfa.Tur);

        return servisler.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
