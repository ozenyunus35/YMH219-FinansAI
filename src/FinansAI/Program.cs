using System.Globalization;
using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Giris;
using FinansAI.Veri;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinansAI;

public static class Program
{
    [STAThread]
    private static void Main()
    {
        using var tekKopya = new Mutex(false, @"Local\FinansAI-YMH219");
        var ilk = KilidiAl(tekKopya);
        KulturuAyarla();
        var yollar = UygulamaYollari.Varsayilan();
        HataGunlugu.Kur(yollar);
        // Veritabanı, pencere kitaplığı yüklenirken arkada açılır; giriş ekranı ikisinin toplamı kadar değil, uzun süreni kadar bekler.
        var hazirlik = ilk ? Task.Run(() => HazirlaAsync(yollar)) : null;
        ArayuzuHazirla();
        if (hazirlik is null)
        {
            XtraMessageBox.Show("FinansAI zaten açık.", "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.ThreadException += (_, e) => HatayiGoster(e.Exception);

        try
        {
            Tema.Uygula(new AyarDosyasi(yollar).Ayarlar.Tema);
            using var kap = hazirlik.GetAwaiter().GetResult();
            Calistir(kap);
        }
        catch (Exception hata)
        {
            HatayiGoster(hata);
        }
    }

    /// <summary>Uygulamanın tek kopyası çalışır. Yeniden başlatmada eski kopyanın kapanması için kısa süre beklenir.</summary>
    private static bool KilidiAl(Mutex kilit)
    {
        try
        {
            return kilit.WaitOne(TimeSpan.FromSeconds(4));
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private static async Task<ServiceProvider> HazirlaAsync(UygulamaYollari yollar)
    {
        var kap = UygulamaKabi.Olustur(yollar);
        await VeritabaniKurulumu.HazirlaAsync(kap.GetRequiredService<DbContextOptions<FinansVeritabani>>());
        return kap;
    }

    private static void KulturuAyarla()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
    }

    public static void ArayuzuHazirla()
    {
        ApplicationConfiguration.Initialize();
        KulturuAyarla();
        YaziTipi.Yukle();
        WindowsFormsSettings.DefaultFont = YaziTipi.Punto("Metin", 9.75f);
        WindowsFormsSettings.ScrollUIMode = ScrollUIMode.Fluent;
        // Tekerlek iletisi zaten farenin altındaki bileşene gelir; işlemeyen bileşen onu sayfaya bırakır.
        WindowsFormsSettings.SmartMouseWheelProcessing = false;
        // Wine'da DevExpress'in çizdiği pencere çerçevesi ve gölgesi her boyutlandırmada yarım saniye sürer; Mac'in kendi çerçevesi kullanılır.
        if (CalismaOrtami.Wine) DevExpress.Skins.SkinManager.DisableFormSkins();
        SakinImlec.Baslat();
        // Titremesiz çizimin ara belleği her seferinde yeniden ayrılmasın; en büyük ekran kadarı bir kez ayrılıp kullanılır.
        BufferedGraphicsManager.Current.MaximumBuffer = new Size(Screen.AllScreens.Max(e => e.Bounds.Width) + 1, Screen.AllScreens.Max(e => e.Bounds.Height) + 1);
    }

    /// <summary>Giriş penceresi, ardından ana pencere. Çıkış yapılınca yeniden girişe dönülür.</summary>
    private static void Calistir(IServiceProvider kap)
    {
        var oturum = kap.GetRequiredService<IOturum>();
        do
        {
            // Her oturumun pencere ve sayfaları kendi kapsamında yaşar; çıkışta hepsi bellekten silinir.
            using var kapsam = kap.CreateScope();
            using (var giris = kapsam.ServiceProvider.GetRequiredService<FrmGiris>())
                if (giris.ShowDialog() != DialogResult.OK) return;
            using var ana = kapsam.ServiceProvider.GetRequiredService<FrmAna>();
            Application.Run(ana);
        } while (oturum.Aktif is null);
    }

    private static void HatayiGoster(Exception hata)
    {
        if (hata is FinansHatasi)
        {
            XtraMessageBox.Show(hata.Message, "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        HataGunlugu.Yaz(hata);
        XtraMessageBox.Show(
            $"Beklenmeyen bir hata oluştu. Verilerin güvende.\n\nTeknik ayrıntı şuraya kaydedildi:\n{HataGunlugu.Yol}",
            "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
