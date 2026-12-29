using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Servisler;
using FinansAI.Giris;
using FinansAI.Veri;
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
        servisler.AddSingleton<IAnahtarDeposu, DpapiAnahtarDeposu>();
        servisler.AddSingleton<IImzalayici, HmacImzalayici>();
        servisler.AddSingleton<IParolaOzetleyici, ParolaOzetleyici>();
        servisler.AddSingleton<IOturum, Oturum>();
        servisler.AddSingleton(s => VeritabaniKurulumu.Secenekler(yollar, s.GetRequiredService<IAnahtarDeposu>()));
        servisler.AddSingleton<ICalismaBirimiFabrikasi, CalismaBirimiFabrikasi>();
        servisler.AddSingleton<DenetimServisi>();
        servisler.AddSingleton<KimlikServisi>();
        servisler.AddSingleton<AyarDosyasi>();

        servisler.AddTransient<FrmGiris>();
        servisler.AddTransient<FrmAna>();

        return servisler.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
