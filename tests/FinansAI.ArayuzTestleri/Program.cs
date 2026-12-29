using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FinansAI;
using FinansAI.Altyapi;
using FinansAI.Core.Arayuzler;
using FinansAI.Giris;
using FinansAI.Moduller;
using FinansAI.Veri;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Giriş akışını gerçek pencerelerle baştan sona dener. Ekran görüntülerini ve sonuçları
/// verilen klasöre yazar; bir denetim başarısızsa sıfırdan farklı kodla çıkar.
/// </summary>
internal static class ArayuzTesti
{
    private const string Parola = "Mavi-Kedi-42-Bulut";

    private static readonly List<string> _sonuclar = [];
    private static string _klasor = "";
    private static int _hata;

    [STAThread]
    private static int Main(string[] args)
    {
        _klasor = Directory.CreateDirectory(args.Length > 0 ? args[0] : "ekranlar").FullName;
        EkraniBuyut(1920, 1200);
        FinansAI.Program.ArayuzuHazirla();
        Application.ThreadException += (_, e) => Kaydet("Beklenmeyen hata olmadı", false, e.Exception.ToString());

        var yollar = new UygulamaYollari(Path.Combine(Path.GetTempPath(), "finansai-arayuz-" + Guid.NewGuid().ToString("N")));
        HataGunlugu.Kur(yollar);
        using var kap = UygulamaKabi.Olustur(yollar);
        VeritabaniKurulumu.HazirlaAsync(kap.GetRequiredService<DbContextOptions<FinansVeritabani>>()).GetAwaiter().GetResult();

        // Deneme sürümü açılışta kendi tanıtım penceresini gösterir; test de kullanıcı gibi onu kapatıp devam eder.
        using var kapatici = new System.Windows.Forms.Timer { Interval = 200, Enabled = true };
        kapatici.Tick += (_, _) => Application.OpenForms.Cast<Form>().Where(f => f.GetType().Namespace?.StartsWith("DevExpress") == true && f.Modal).ToList().ForEach(f => f.Close());

        Tema.Uygula(TemaTuru.Koyu);
        Dene<FrmGiris>(kap, KayitSenaryosu);
        Dene<FrmGiris>(kap, GirisSenaryosu);
        kap.GetRequiredService<IOturum>().Bitir();
        Dene<FrmGiris>(kap, OrnekHesapSenaryosu);
        Dene<FrmAna>(kap, SayfalarSenaryosu);

        File.WriteAllLines(Path.Combine(_klasor, "sonuc.txt"), _sonuclar);
        if (File.Exists(HataGunlugu.Yol)) File.Copy(HataGunlugu.Yol, Path.Combine(_klasor, "hata-gunlugu.txt"), overwrite: true);
        return _hata;
    }

    private static async Task KayitSenaryosu(IServiceProvider kap, FrmGiris form)
    {
        await Bekle(() => Bul(form, "txtAdSoyad") is not null, "İlk açılışta kayıt ekranı gelir");
        Yakala(form, "01-kayit-koyu");

        Yaz(form, "txtAdSoyad", "Yunus Emre Özen");
        Yaz(form, "txtYeniKullanici", "yunus");
        Yaz(form, "txtYeniParola", "123");
        Yaz(form, "txtParolaTekrar", "123");
        Tikla(form);
        await Bekle(() => Bul(form, "lblHata")!.Text.Length > 0, "Kısa parola uyarı verir");
        Yakala(form, "02-kayit-uyari");

        Yaz(form, "txtYeniParola", Parola);
        Yaz(form, "txtParolaTekrar", Parola);
        Tikla(form);
        await Bekle(() => form.DialogResult == DialogResult.OK, "Geçerli bilgilerle hesap açılır");
        Kaydet("Oturum başladı", kap.GetRequiredService<IOturum>().Aktif?.KullaniciAdi == "yunus");
        await kap.GetRequiredService<FinansAI.Core.Servisler.KimlikServisi>().CikisYapAsync();
    }

    private static async Task GirisSenaryosu(IServiceProvider kap, FrmGiris form)
    {
        await Bekle(() => Bul(form, "txtParola") is not null, "Kullanıcı varken giriş ekranı gelir");
        Kaydet("Son kullanıcı hatırlanır", Bul(form, "txtKullaniciAdi")!.Text == "yunus");
        Yakala(form, "03-giris-koyu");
        Tema.Uygula(TemaTuru.Acik);
        Yakala(form, "04-giris-acik");
        Tema.Uygula(TemaTuru.Koyu);

        Yaz(form, "txtParola", "yanlis-parola");
        Tikla(form);
        await Bekle(() => Bul(form, "lblHata")!.Text.Length > 0, "Yanlış parola uyarı verir");
        Yakala(form, "05-giris-hatali");

        Yaz(form, "txtParola", Parola);
        Tikla(form);
        await Bekle(() => form.DialogResult == DialogResult.OK, "Doğru parolayla girilir");
    }

    private static async Task OrnekHesapSenaryosu(IServiceProvider kap, FrmGiris form)
    {
        await Bekle(() => Bul(form, "btnOrnek") is not null, "Giriş ekranında örnek hesap düğmesi var");
        ((IButtonControl)Bul(form, "btnOrnek")!).PerformClick();
        await Bekle(() => form.DialogResult == DialogResult.OK, "Örnek hesap açılır");
        Kaydet("Örnek hesap oturumu tanıtım olarak işaretli", kap.GetRequiredService<IOturum>().Aktif?.Tanitim == true);
        Kaydet("Son kullanıcı adı örnek hesapla değişmez", kap.GetRequiredService<AyarDosyasi>().Ayarlar.SonKullanici == "yunus");
    }

    private static async Task SayfalarSenaryosu(IServiceProvider kap, FrmAna form)
    {
        await Task.Delay(2500);
        form.ClientSize = new Size(1440, 1090);
        form.Location = Point.Empty;
        await Bekle(() => form.AcikSayfa is OzetSayfasi, "Ana pencere Özet sayfasıyla açılır");
        await Task.Delay(1200);
        Yakala(form, "10-ozet-koyu");
        Tema.Uygula(TemaTuru.Acik);
        await Task.Delay(1200);
        Yakala(form, "11-ozet-acik");
        Tema.Uygula(TemaTuru.Koyu);

        var sira = 20;
        foreach (var sayfa in Sayfalar.Tumu.Skip(1))
        {
            form.Ac(sayfa.Tur);
            await Task.Delay(1500);
            Kaydet($"{sayfa.Ad} sayfası açılır", form.AcikSayfa?.GetType() == sayfa.Tur && form.AcikSayfa.Visible);
            Yakala(form, $"{sira++}-{sayfa.Tur.Name.Replace("Sayfasi", "").ToLowerInvariant()}");
        }
    }

    private static void Dene<T>(IServiceProvider kap, Func<IServiceProvider, T, Task> senaryo) where T : Form
    {
        using var kapsam = kap.CreateScope();
        using var form = kapsam.ServiceProvider.GetRequiredService<T>();
        form.Shown += async (_, _) =>
        {
            try
            {
                await senaryo(kapsam.ServiceProvider, form);
            }
            catch (Exception hata)
            {
                Kaydet(senaryo.Method.Name, false, hata.ToString());
            }
            finally
            {
                form.Close();
            }
        };
        Application.Run(form);
    }

    private static Control? Bul(Control kok, string ad) => kok.Controls.Find(ad, searchAllChildren: true).FirstOrDefault();
    private static void Yaz(Control kok, string ad, string metin) => Bul(kok, ad)!.Text = metin;
    private static void Tikla(Control kok) => ((IButtonControl)Bul(kok, "btnKaydet")!).PerformClick();

    private static async Task Bekle(Func<bool> kosul, string ad)
    {
        var sure = Stopwatch.StartNew();
        while (!kosul() && sure.Elapsed.TotalSeconds < 10) await Task.Delay(50);
        Kaydet(ad, kosul());
    }

    private static void Kaydet(string ad, bool basarili, string ayrinti = "")
    {
        _sonuclar.Add($"{(basarili ? "GECTI" : "KALDI")}  {ad} {ayrinti}".TrimEnd());
        if (!basarili) _hata++;
    }

    private static void Yakala(Form form, string ad)
    {
        form.Activate();
        form.Refresh();
        for (var i = 0; i < 8; i++)
        {
            Application.DoEvents();
            Thread.Sleep(40);
        }
        var alan = DwmGetWindowAttribute(form.Handle, 9, out var r, Marshal.SizeOf<Dikdortgen>()) == 0
            ? Rectangle.FromLTRB(r.Sol, r.Ust, r.Sag, r.Alt)
            : form.Bounds;
        using var resim = new Bitmap(alan.Width, alan.Height);
        using (var g = Graphics.FromImage(resim)) g.CopyFromScreen(alan.Location, Point.Empty, alan.Size);
        resim.Save(Path.Combine(_klasor, ad + ".png"), ImageFormat.Png);
    }

    /// <summary>Test makinesinin ekranı küçük başlar; sayfaların tamamı görünsün diye çözünürlük artırılır.</summary>
    private static void EkraniBuyut(int en, int boy)
    {
        var mod = new EkranModu { Boyut = (short)Marshal.SizeOf<EkranModu>() };
        if (!EnumDisplaySettings(null, -1, ref mod)) return;
        (mod.En, mod.Boy, mod.Alanlar) = (en, boy, 0x80000 | 0x100000);
        _sonuclar.Add($"BILGI  Ekran {en}x{boy}: {(ChangeDisplaySettings(ref mod, 0) == 0 ? "ayarlandı" : "ayarlanamadı")}");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct EkranModu
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Aygit;
        public short Surum, SurucuSurumu, Boyut, EkBoyut;
        public int Alanlar, X, Y, Yon, SabitCikis;
        public short Renk, CiftYon, YCozunurluk, TtSecenek, Harmanla;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormAdi;
        public short MantiksalPiksel;
        public int BitDerinligi, En, Boy, Bayraklar, Tazeleme, A, B, C, D, E, F, G, H;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? aygit, int mod, ref EkranModu deger);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettings(ref EkranModu deger, int bayrak);

    [StructLayout(LayoutKind.Sequential)]
    private struct Dikdortgen
    {
        public int Sol, Ust, Sag, Alt;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr pencere, int ozellik, out Dikdortgen deger, int boyut);
}
