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
        using var tekKopya = new Mutex(true, @"Local\FinansAI-YMH219", out var ilk);
        ArayuzuHazirla();
        if (!ilk)
        {
            XtraMessageBox.Show("FinansAI zaten açık.", "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var yollar = UygulamaYollari.Varsayilan();
        HataGunlugu.Kur(yollar);
        Application.ThreadException += (_, e) => HatayiGoster(e.Exception);

        try
        {
            using var kap = UygulamaKabi.Olustur(yollar);
            Tema.Uygula(kap.GetRequiredService<AyarDosyasi>().Ayarlar.Tema);
            VeritabaniKurulumu.HazirlaAsync(kap.GetRequiredService<DbContextOptions<FinansVeritabani>>()).GetAwaiter().GetResult();
            Calistir(kap);
        }
        catch (Exception hata)
        {
            HatayiGoster(hata);
        }
    }

    public static void ArayuzuHazirla()
    {
        ApplicationConfiguration.Initialize();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
    }

    /// <summary>Giriş penceresi, ardından ana pencere. Çıkış yapılınca yeniden girişe dönülür.</summary>
    private static void Calistir(IServiceProvider kap)
    {
        var oturum = kap.GetRequiredService<IOturum>();
        do
        {
            using (var giris = kap.GetRequiredService<FrmGiris>())
                if (giris.ShowDialog() != DialogResult.OK) return;
            using var ana = kap.GetRequiredService<FrmAna>();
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
            $"Beklenmeyen bir hata oluştu. Verileriniz güvende.\n\nTeknik ayrıntı şuraya kaydedildi:\n{HataGunlugu.Yol}",
            "FinansAI", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
