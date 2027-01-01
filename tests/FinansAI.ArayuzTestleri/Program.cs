using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;
using FinansAI.Giris;
using FinansAI.Moduller;
using FinansAI.Veri;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Uyarilar;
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
    private static readonly List<string> _hizlar = [];
    private static string _klasor = "";
    private static int _hata;

    [STAThread]
    private static int Main(string[] args)
    {
        _klasor = Directory.CreateDirectory(args.Length > 0 ? args[0] : "ekranlar").FullName;
        Cursor.Position = Point.Empty;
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
        kap.GetRequiredService<KimlikServisi>().CikisYapAsync().GetAwaiter().GetResult();
        kap.GetRequiredService<KimlikServisi>().GirisYapAsync("yunus", Parola).GetAwaiter().GetResult();
        Dene<FrmAna>(kap, YeniKullaniciSenaryosu);
        Dene<FrmGiris>(kap, IkiAdimliGirisSenaryosu);

        File.WriteAllLines(Path.Combine(_klasor, "sonuc.txt"), _sonuclar);
        File.WriteAllLines(Path.Combine(_klasor, "hiz.txt"), _hizlar);
        if (File.Exists(HataGunlugu.Yol)) File.Copy(HataGunlugu.Yol, Path.Combine(_klasor, "hata-gunlugu.txt"), overwrite: true);
        return _hata;
    }

    private static async Task KayitSenaryosu(IServiceProvider kap, FrmGiris form)
    {
        await Bekle(() => Bul(form, "txtAdSoyad") is not null, "İlk açılışta kayıt ekranı gelir");
        Yakala(form, "01-kayit-koyu");
        await BostaDinlensin("Giriş ekranı");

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
        Boyutla(form, 1440, 940);
        await Bekle(() => form.AcikSayfa is OzetSayfasi, "Ana pencere Özet sayfasıyla açılır");
        await Task.Delay(1200);
        Yakala(form, "10-ozet-koyu");
        var hazirlik = Stopwatch.StartNew();
        await Bekle(() => form.SayfalarHazir, "Sayfalar arkada hazırlanır", 60);
        _hizlar.Add($"Arkada hazırlık: {hazirlik.Elapsed.TotalSeconds:N1} sn");
        await GoruntuSenaryosu(form);
        await BostaDinlensin("Özet");
        Tema.Uygula(TemaTuru.Acik);
        await Task.Delay(1200);
        Yakala(form, "11-ozet-acik");
        form.Ac(typeof(IslemlerSayfasi));
        await Task.Delay(1200);
        Yakala(form, "12-islemler-acik");
        form.Ac(typeof(OzetSayfasi));
        Tema.Uygula(TemaTuru.Koyu);

        var sira = 20;
        foreach (var sayfa in Sayfalar.Tumu.Skip(1))
        {
            form.Ac(sayfa.Tur);
            await Task.Delay(1500);
            Kaydet($"{sayfa.Ad} sayfası açılır", form.AcikSayfa?.GetType() == sayfa.Tur && form.AcikSayfa.Visible);
            Yakala(form, $"{sira++}-{sayfa.Tur.Name.Replace("Sayfasi", "").ToLowerInvariant()}");
        }
        await IslemEklemeSenaryosu(kap, form);
        await GeriAlmaSenaryosu(kap, form);
        await FisSenaryosu(kap, form);
        await TakvimSenaryosu(form);
        await NakitAkisiSenaryosu(form);
        await UyariKapatmaSenaryosu(kap, form);
        await EkstreSenaryosu(kap, form);
        await AsistanVeRaporSenaryosu(form);
        await AcilirYuzeySenaryosu(form);
        await KaydirmaSenaryosu(form);
        HizSenaryosu(form);
        await PencereSenaryosu(kap, form);
    }

    /// <summary>Sayfa açılırken önce basılan hazır görüntü, sayfanın çizilince alacağı halle aynı olmalı; yoksa geçişte göz kırpar.</summary>
    private static async Task GoruntuSenaryosu(FrmAna form)
    {
        // İlk tur arkada hazırlanan, ikinci tur sayfadan ayrılırken saklanan görüntüleri sınar.
        // Ekranı pencereden küçük olan makinede görüntü saklanmaz; orada sınanacak bir şey yoktur.
        if (!SystemInformation.VirtualScreen.Contains(form.RectangleToScreen(form.ClientRectangle))) return;
        foreach (var tur in new[] { "arkada hazırlanan", "ayrılırken saklanan" })
        {
            var farklar = new List<(string Ad, double? Fark)>();
            foreach (var sayfa in Sayfalar.Tumu.Skip(1).Append(Sayfalar.Tumu[0]))
            {
                form.Ac(sayfa.Tur);
                await Task.Delay(350);
                farklar.Add((sayfa.Ad, form.AcikSayfa!.GoruntuFarki()));
            }
            _hizlar.Add($"Görüntü farkı, {tur}: {string.Join(", ", farklar.Select(f => $"{f.Ad} {(f.Fark is { } y ? $"%{y * 100:N2}" : "yok")}"))}");
            Kaydet($"Hazır görüntüler gerçeğiyle aynı ({tur})", farklar.All(f => f.Fark < 0.01), $"(en çok %{farklar.Max(f => f.Fark ?? 1) * 100:N2}, {farklar.Count(f => f.Fark is null)} eksik)");
        }
    }

    /// <summary>Kimse dokunmuyorken program kendi kendine çalışıp durmamalı; pili ve işlemciyi boşa harcar.</summary>
    private static async Task BostaDinlensin(string ekran)
    {
        // Açılışın hemen ardından süren ısınma ve kategori eğitimi bitene kadar birkaç kez bakılır.
        var oran = 1d;
        for (var i = 0; i < 6 && oran >= 0.3; i++)
        {
            await Task.Delay(1500);
            using var surec = Process.GetCurrentProcess();
            var (once, sure) = (surec.TotalProcessorTime, Stopwatch.StartNew());
            await Task.Delay(3000);
            surec.Refresh();
            oran = (surec.TotalProcessorTime - once) / sure.Elapsed;
        }
        Kaydet($"{ekran} boştayken işlemciyi yormaz", oran < 0.3, $"(%{oran * 100:N0})");
    }

    /// <summary>Menüler, seçim listeleri, takvim, renkler, ipucu ve sorular: hepsi programın kendi görünümüyle açılır, klavyeyle de kullanılır.</summary>
    private static async Task AcilirYuzeySenaryosu(FrmAna form)
    {
        foreach (var tema in new[] { TemaTuru.Koyu, TemaTuru.Acik })
        {
            Tema.Uygula(tema);
            var ek = tema == TemaTuru.Koyu ? "koyu" : "acik";
            form.Ac(typeof(IslemlerSayfasi), "yeni");
            await Task.Delay(700);
            var sayfa = form.AcikSayfa!;

            Dugme(sayfa, "Fiş oku").PerformClick();
            Gor($"80-fis-menusu-{ek}", "Fiş menüsü açılır");
            Tus(Keys.Escape);
            Kaydet("Esc menüyü kapatır", Katman() is null);

            var donem = Hepsi(sayfa).OfType<HapDugme>().First(d => d.AccessibleName == "Dönem");
            var once = donem.Text;
            donem.PerformClick();
            Gor($"81-donem-menusu-{ek}", "Dönem listesi açılır");
            Tus(Keys.Down);
            Tus(Keys.Enter);
            await Task.Delay(300);
            Kaydet("Ok tuşu ve Enter ile seçilir", Katman() is null && donem.Text != once, $"({once} → {donem.Text})");

            ((IButtonControl)Bul(form, "btnProfil")!).PerformClick();
            Gor($"82-profil-menusu-{ek}", "Profil menüsü açılır");
            SendMessage(form.Handle, 0, IntPtr.Zero, IntPtr.Zero);
            Tikla(form.Handle);
            Kaydet("Dışarı tıklamak menüyü kapatır", Katman() is null);

            var kategori = (PopupBaseEdit)Bul(sayfa, "lstKategori")!;
            kategori.ShowPopup();
            Gor($"83-kategori-listesi-{ek}", "Kategori listesi açılır");
            foreach (var harf in "mar") SendKey(kategori, harf);
            Tus(Keys.Enter);
            Kaydet("Harf yazarak kategori bulunur", kategori.Text.EndsWith("Market"), $"({kategori.Text})");

            var tarih = (DateEdit)Hepsi(sayfa).First(c => c is DateEdit);
            var gun = tarih.DateTime;
            tarih.ShowPopup();
            Gor($"84-takvim-{ek}", "Tarih seçici açılır");
            Tus(Keys.Left);
            Tus(Keys.Enter);
            Kaydet("Tarih klavyeyle seçilir", tarih.DateTime == gun.AddDays(-1), $"({tarih.DateTime:d})");

            MenuAc((TextEdit)Bul(sayfa, "txtAciklama")!);
            Gor($"85-sag-tik-{ek}", "Yazı kutusunun sağ tık menüsü açılır");
            Kaydet("Sağ tık menüsü Türkçedir", Katman()?.AccessibilityObject.GetChild(1)?.Name == "Kes", $"({Katman()?.AccessibilityObject.GetChild(1)?.Name})");
            Tus(Keys.Escape);

            await SoruyuGor(() => Guvenli.Onayla(sayfa, "Formda kaydetmediğin bir işlem var.\nVazgeçip devam etmek istiyor musun?", "Kaydedilmemiş işlem"), $"86-soru-{ek}");
            await SoruyuGor(() => Guvenli.HatayiGoster(form, new FinansAI.Core.Ortak.DogrulamaHatasi("Tutar", "Bu işlem için hesapta yeterli bakiye yok.")), $"87-uyari-{ek}");
            ((IslemlerSayfasi)sayfa).Istek("yeni");

            // Pencerenin bir kısmı ekranın dışındayken de menünün arkasında doğru görüntü durur.
            var yer = form.Location;
            form.Left = Screen.FromControl(form).Bounds.Right - form.Width * 6 / 10;
            Dugme(sayfa, "Fiş oku").PerformClick();
            Gor($"88-ekran-disi-{ek}", "Ekrandan taşan pencerede menü açılır");
            Tus(Keys.Escape);
            form.Location = yer;
        }
        Tema.Uygula(TemaTuru.Koyu);

        HapDugme Dugme(Control kok, string metin) => Hepsi(kok).OfType<HapDugme>().First(d => d.Text == metin);
        Katman? Katman() => form.Controls.OfType<Katman>().FirstOrDefault();

        void Gor(string ad, string denetim)
        {
            Application.DoEvents();
            Kaydet(denetim, Katman() is { Visible: true });
            Yakala(form, ad);
        }

        // İleti süzgeci yalnızca kuyruktan gelen iletileri görür; bu yüzden tuşlar doğrudan değil kuyruğa gönderilir.
        void Tus(Keys tus)
        {
            PostMessage(form.Handle, 0x100, (IntPtr)tus, IntPtr.Zero);
            Application.DoEvents();
        }

        void SendKey(Control kutu, char harf)
        {
            PostMessage(kutu.Handle, 0x102, harf, IntPtr.Zero);
            Application.DoEvents();
        }

        void Tikla(IntPtr pencere)
        {
            PostMessage(pencere, 0x201, 1, (IntPtr)(20 << 16 | 20));
            PostMessage(pencere, 0x202, 0, (IntPtr)(20 << 16 | 20));
            Application.DoEvents();
        }

        void MenuAc(TextEdit kutu)
        {
            kutu.Text = "Market alışverişi";
            kutu.Focus();
            kutu.SelectAll();
            SendMessage(kutu.MaskBox?.Handle ?? kutu.Handle, 0x7B, kutu.Handle, (IntPtr)(-1));
        }

        async Task SoruyuGor(Action sor, string ad)
        {
            // Soru cevaplanana kadar bekletir; görüntüyü zamanlayıcı alır, sonra vazgeçer.
            using var bak = new System.Windows.Forms.Timer { Interval = 400, Enabled = true };
            var goruldu = false;
            bak.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<SoruPenceresi>().FirstOrDefault() is not { } soru) return;
                bak.Stop();
                goruldu = true;
                Yakala(soru, ad);
                soru.DialogResult = DialogResult.Cancel;
            };
            sor();
            await Task.Delay(100);
            Kaydet($"{ad} penceresi açılır ve kapanır", goruldu);
        }
    }

    /// <summary>Kısa pencerede sayfa tekerlekle kayar, dokunmatik yüzeyin küçük adımları kaybolmaz, klavyeyle gelinen kutu görünür.</summary>
    private static async Task KaydirmaSenaryosu(FrmAna form)
    {
        Boyutla(form, form.Width, form.Height * 6 / 10);
        form.Ac(typeof(OzetSayfasi));
        await Task.Delay(600);
        var alan = Hepsi(form.AcikSayfa!).OfType<SayfaAlani>().First();
        var kart = Hepsi(alan).OfType<Kart>().First();
        for (var i = 0; i < 10; i++) Tekerlek(kart, -12);
        Kaydet("Küçük tekerlek adımları birikerek sayfayı kaydırır", alan.Konum > 0, $"({alan.Konum} piksel)");
        for (var i = 0; i < 100; i++) Tekerlek(kart, -120);
        var son = alan.Konum;
        Tekerlek(kart, -120);
        Kaydet("Sayfa sonunda kaydırma durur", son > 0 && alan.Konum == son);
        Yakala(form, "45-kaydirma");
        for (var i = 0; i < 110; i++) Tekerlek(kart, 120);
        Kaydet("Sayfa başına geri döner", alan.Konum == 0);

        form.Ac(typeof(DuzenliOdemelerSayfasi));
        await Task.Delay(600);
        alan = Hepsi(form.AcikSayfa!).OfType<SayfaAlani>().First();
        Tekerlek(Hepsi(alan).OfType<GridControl>().First(), -120);
        Kaydet("Kayacak satırı olmayan tablonun üstünde de sayfa kayar", alan.Konum > 0);

        form.Ac(typeof(IslemlerSayfasi), "yeni");
        await Task.Delay(600);
        alan = Hepsi(form.AcikSayfa!).OfType<SayfaAlani>().First();
        var tarih = (BaseEdit)Hepsi(alan).First(c => c is DateEdit);
        var deger = tarih.EditValue;
        Tekerlek(tarih, -120);
        Kaydet("Tekerlek tarihi değiştirmez", Equals(tarih.EditValue, deger));
        var dugme = Bul(alan, "btnKaydet")!;
        alan.Git(0);
        dugme.Focus();
        alan.OdagiGoster();
        var yer = form.RectangleToClient(dugme.RectangleToScreen(dugme.ClientRectangle));
        Kaydet("Klavyeyle gelinen düğme görünür yere gelir", form.ClientRectangle.Contains(yer), $"({yer})");
        Boyutla(form, form.Width, form.Height * 10 / 6);
        await Task.Delay(300);
    }

    /// <summary>
    /// Aynı ölçüm Windows'ta ve Mac'te çalışır. Sınırlar yavaş bir test makinesine göre geniştir; asıl değerler hiz.txt dosyasındadır.
    /// </summary>
    private static void HizSenaryosu(FrmAna form)
    {
        var sayfalar = Sayfalar.Tumu.Select(s => (s.Ad, Sure: Sure(() =>
        {
            form.Ac(s.Tur);
            while (form.AcikSayfa!.Parent!.Controls.GetChildIndex(form.AcikSayfa) != 0) Application.DoEvents();
        }))).ToList();
        foreach (var (ad, sure) in sayfalar) _hizlar.Add($"{ad}: {sure:N0} ms");
        Sina("Sayfa geçişi", sayfalar.Average(s => s.Sure), 250);

        form.Ac(typeof(OzetSayfasi));
        Application.DoEvents();
        var (en, boy) = (form.Width, form.Height);
        Sina("Pencere boyutlandırma adımı", Enumerable.Range(0, 8).Average(i => Sure(() => Boyutla(form, en - 160 + i * 20, boy))), 250);
        Boyutla(form, en, boy * 6 / 10);
        Application.DoEvents();
        var alan = Hepsi(form.AcikSayfa!).OfType<SayfaAlani>().First();
        Sina("Kaydırma adımı", Enumerable.Range(1, 20).Average(i => Sure(() => alan.Git(i * 20))), 40);
        Boyutla(form, en, boy);
        Sina("Tema değişimi", Enumerable.Range(0, 2).Average(_ => Sure(Tema.Degistir)), 2500);

        double Sure(Action isler)
        {
            var sure = Stopwatch.StartNew();
            isler();
            RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, 0x180);
            return sure.Elapsed.TotalMilliseconds;
        }

        static void Sina(string ad, double sure, double sinir)
        {
            _hizlar.Add($"{ad}: {sure:N0} ms");
            Kaydet($"{ad} hızlıdır", sure < sinir, $"({sure:N0} ms)");
        }
    }

    private static IEnumerable<Control> Hepsi(Control kok) => kok.Controls.Cast<Control>().SelectMany(c => Hepsi(c).Prepend(c));

    private static void Tekerlek(Control kontrol, int hareket) => SendMessage(kontrol.Handle, 0x20A, (IntPtr)((long)hareket << 16), IntPtr.Zero);

    /// <summary>Forma yazarak işlem ekler; kategoriyi yapay zekânın doldurmasını bekler.</summary>
    private static async Task IslemEklemeSenaryosu(IServiceProvider kap, FrmAna form)
    {
        var islemler = kap.GetRequiredService<IslemServisi>();
        var once = (await islemler.ListeleAsync(new IslemFiltresi())).Count;
        form.Ac(typeof(IslemlerSayfasi), "yeni");
        await Task.Delay(500);
        var sayfa = form.AcikSayfa!;
        ((BaseEdit)Bul(sayfa, "txtTutar")!).EditValue = 149.90m;
        Yaz(sayfa, "txtAciklama", "Migros market alışverişi");
        await Bekle(() => ((BaseEdit)Bul(sayfa, "lstKategori")!).EditValue is int, "Açıklama yazılınca kategori önerilir");
        Yakala(form, "40-islem-ekle");
        Tikla(sayfa);
        await Bekle(() => islemler.ListeleAsync(new IslemFiltresi()).GetAwaiter().GetResult().Count == once + 1, "Formdan işlem eklenir");
        await Task.Delay(700);
        Yakala(form, "41-islem-eklendi");
    }

    /// <summary>Kaydı siler ve "Geri al" ile döndürür; ardından bir kategoriyi düzeltip aynı yerin öbür kayıtlarına uygular.</summary>
    private static async Task GeriAlmaSenaryosu(IServiceProvider kap, FrmAna form)
    {
        var islemler = kap.GetRequiredService<IslemServisi>();
        var kayitlar = Listele();
        var tutar = ((GridView)((GridControl)Bul(form, "islemler")!).MainView).Columns[nameof(IslemSatiri.Tutar)];
        Kaydet("Tutar sütunu ekran ölçeğine göre genişler", tutar.Width >= 130 * form.DeviceDpi / 96, $"({tutar.Width} piksel)");
        var silinecek = kayitlar.First(i => i.Aciklama == "Migros market alışverişi");
        form.Ac(typeof(IslemlerSayfasi), $"islem:{silinecek.Id}");
        var sayfa = form.AcikSayfa!;
        await Bekle(() => Bul(sayfa, "btnSil") is { Visible: true }, "Seçilen kayıt formda açılır");
        ((IButtonControl)Bul(sayfa, "btnSil")!).PerformClick();
        await Bekle(() => Listele().Count == kayitlar.Count - 1 && Bul(form, "bildirim") is not null, "Kayıt sorulmadan silinir, geri alma düğmesi çıkar");
        Yakala(form, "49-silindi-geri-al");
        Kaydet("Geri al düğmesi basılabilir", Bildirim.EylemiCalistir(form));
        await Bekle(() => Listele().Count == kayitlar.Count, "Silinen kayıt geri gelir");

        // Aynı yerden en az üç kaydı olan bir gider; kategorisi değiştirilince ötekiler için de önerilir.
        var grup = Listele().Where(i => i.Tur == IslemTuru.Gider && i.Kaynak == IslemKaynagi.Elle && i.KategoriId is not null).GroupBy(i => (i.Aciklama, i.KategoriId)).First(g => g.Count() >= 3);
        await Task.Delay(600);
        form.Ac(typeof(IslemlerSayfasi), $"islem:{grup.First().Id}");
        await Bekle(() => Bul(sayfa, "txtAciklama")!.Text == grup.Key.Aciklama, "Düzeltilecek kayıt açılır");
        var baska = (await kap.GetRequiredService<KategoriServisi>().ListeleAsync(KategoriTuru.Gider)).First(k => k.Id != grup.Key.KategoriId);
        ((BaseEdit)Bul(sayfa, "lstKategori")!).EditValue = baska.Id;
        Tikla(sayfa);
        await Bekle(() => Bul(form, "bildirim")?.Text.Contains("kayıt daha var") == true, "Aynı yerin öbür kayıtları için öneri çıkar");
        Yakala(form, "50-hepsine-uygula");
        Bildirim.EylemiCalistir(form);
        await Bekle(() => Listele().Where(i => i.Aciklama == grup.Key.Aciklama).All(i => i.KategoriId == baska.Id), "Kategori hepsine uygulanır");
        await Bekle(() => Bul(form, "bildirim")?.Text.EndsWith("oldu") == true, "Toplu değişiklik de geri alınabilir");
        Bildirim.EylemiCalistir(form);
        await Bekle(() => Listele().Count(i => i.Aciklama == grup.Key.Aciklama && i.KategoriId == grup.Key.KategoriId) >= grup.Count() - 1, "Toplu değişiklik geri alınır");

        List<IslemSatiri> Listele() => islemler.ListeleAsync(new IslemFiltresi()).GetAwaiter().GetResult();
    }

    /// <summary>Örnek fişin görüntüsünü Windows'un yazı tanımasıyla okur; formun doğru dolmasını bekler.</summary>
    private static async Task FisSenaryosu(IServiceProvider kap, FrmAna form)
    {
        var dun = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
        using (var fis = OrnekFis.Ciz(dun)) File.WriteAllBytes(Path.Combine(_klasor, "ornek-fis.png"), fis.ToArray());
        using (var fis = OrnekFis.Ciz(dun)) File.WriteAllText(Path.Combine(_klasor, "ornek-fis.txt"), await kap.GetRequiredService<FisOkuyucu>().MetniOkuAsync(fis));
        form.Ac(typeof(IslemlerSayfasi), "ornek-fis");
        var sayfa = form.AcikSayfa!;
        await Bekle(() => ((BaseEdit)Bul(sayfa, "txtTutar")!).EditValue is decimal t && t == OrnekFis.Tutar, "Fişin tutarı fotoğraftan okunur");
        Kaydet("Fişin iş yeri ve tarihi okunur", Bul(sayfa, "txtAciklama")!.Text.Contains("MARKET") && ((DateEdit)Bul(sayfa, "tarih")!).DateTime.Date == DateTime.Today.AddDays(-1));
        await Task.Delay(700);
        Yakala(form, "44-fis-okundu");
    }

    private static async Task TakvimSenaryosu(FrmAna form)
    {
        form.Ac(typeof(TakvimSayfasi));
        await Task.Delay(800);
        var takvim = (AyTakvimi)Bul(form.AcikSayfa!, "ayTakvimi")!;
        var once = takvim.Secili;
        TusBas(takvim, Keys.PageDown);
        await Task.Delay(800);
        TusBas(takvim, Keys.Left);
        await Task.Delay(300);
        Kaydet("Takvimde klavyeyle gün ve ay değişir", takvim.Secili == once.AddMonths(1).AddDays(-1));
        Yakala(form, "45-takvim-gelecek-ay");
        TusBas(takvim, Keys.Home);
        await Task.Delay(800);
        Kaydet("Home tuşu bugüne döner", takvim.Secili == once);
    }

    private static async Task NakitAkisiSenaryosu(FrmAna form)
    {
        form.Ac(typeof(NakitAkisiSayfasi));
        await Task.Delay(1000);
        var sayfa = (NakitAkisiSayfasi)form.AcikSayfa!;
        sayfa.Dene(new DenemeHarcama("Yeni telefon", 210_000, DateOnly.FromDateTime(DateTime.Now).AddDays(3), 2));
        await Task.Delay(700);
        Kaydet("Denenen harcama ikinci çizgi olarak çizilir", ((ChartControl)Bul(sayfa, "grafikNakitAkisi")!).Series.Count == 2);
        Yakala(form, "47-nakit-akisi-deneme");
        sayfa.Dene(null);
    }

    private static async Task UyariKapatmaSenaryosu(IServiceProvider kap, FrmAna form)
    {
        var servis = kap.GetRequiredService<UyariServisi>();
        var once = (await servis.BulAsync()).Count;
        form.Ac(typeof(OzetSayfasi));
        await Task.Delay(1200);
        TusBas(Bul(form.AcikSayfa!, "ilgilenListesi")!, Keys.Delete);
        await Bekle(() => servis.BulAsync().GetAwaiter().GetResult().Count == once - 1, "Kapatılan uyarı listeden çıkar");
        await Task.Delay(1000);
        Yakala(form, "46-uyari-kapatildi");
    }

    private static async Task EkstreSenaryosu(IServiceProvider kap, FrmAna form)
    {
        form.Ac(typeof(EkstreSayfasi));
        await Task.Delay(500);
        var sayfa = form.AcikSayfa!;
        ((IButtonControl)Bul(sayfa, "btnOrnekEkstre")!).PerformClick();
        await Bekle(() => Bul(sayfa, "btnEkstreKaydet") is { Visible: true, Enabled: true }, "Örnek ekstre okunur ve önizlenir");
        await Task.Delay(500);
        Yakala(form, "42-ekstre-onizleme");
        var gorunum = (GridView)((GridControl)Bul(sayfa, "ekstre")!).MainView;
        var metin = Bul(sayfa, "btnEkstreKaydet")!.Text;
        gorunum.FocusedRowHandle = 0;
        gorunum.FocusedColumn = gorunum.Columns["Secili"];
        gorunum.ShowEditor();
        if (gorunum.ActiveEditor is { } kutu) kutu.EditValue = false;
        await Bekle(() => Bul(sayfa, "btnEkstreKaydet")!.Text != metin, "İşareti kaldırılan ekstre satırı kaydedilmez");
        ((IButtonControl)Bul(sayfa, "btnEkstreKaydet")!).PerformClick();
        await Bekle(() => Bul(sayfa, "btnEkstreKaydet") is { Visible: false }, "Ekstre satırları kaydedilir");
    }

    private static async Task AsistanVeRaporSenaryosu(FrmAna form)
    {
        form.Ac(typeof(AsistanSayfasi), "Bu ay neden çok harcadım?");
        await Task.Delay(1500);
        form.AcikSayfa!.Istek("Nasıl tasarruf edebilirim?");
        await Task.Delay(1500);
        Yakala(form, "43-asistan-sohbet");

        form.Ac(typeof(RaporlarSayfasi));
        await Task.Delay(1500);
        var rapor = ((RaporlarSayfasi)form.AcikSayfa!).Rapor;
        var (pdf, excel) = (Path.Combine(_klasor, "ornek-rapor.pdf"), Path.Combine(_klasor, "ornek-rapor.xlsx"));
        rapor?.ExportToPdf(pdf);
        rapor?.ExportToXlsx(excel);
        Kaydet("Rapor PDF ve Excel olarak kaydedilir", File.Exists(pdf) && new FileInfo(pdf).Length > 5000 && File.Exists(excel));
    }

    /// <summary>Kayıt pencerelerinin görüntüsü.</summary>
    private static async Task PencereSenaryosu(IServiceProvider kap, FrmAna form)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Now);
        T Al<T>() where T : notnull => kap.GetRequiredService<T>();
        ListeOgesi[] hesaplar = [.. (await Al<HesapServisi>().ListeleAsync()).Select(h => new ListeOgesi(h.Hesap.Id, h.Hesap.Ad))];
        var kategoriler = await Al<KategoriServisi>().ListeleAsync();
        ListeOgesi[] giderler = [.. kategoriler.Where(k => k.Tur == KategoriTuru.Gider).Select(k => new ListeOgesi(k.Id, k.Ad))];
        var butce = (await Al<ButceServisi>().DurumAsync(bugun.Year, bugun.Month))[0];
        var hedef = (await Al<HedefServisi>().ListeleAsync())[0];
        var borc = (await Al<BorcServisi>().ListeleAsync()).First(b => !b.Kapandi);
        (string Ad, string Baslik, Func<KayitFormu> Olustur)[] pencereler =
        [
            ("50-hesap-formu", "Hesap ekle", () => new HesapFormu(Al<HesapServisi>())),
            ("51-hedef-formu", "Hedef ekle", () => new HedefFormu(Al<HedefServisi>())),
            ("52-borc-formu", "Borç ya da alacak ekle", () => new BorcFormu(Al<BorcServisi>(), bugun)),
            ("53-iki-adim-formu", "İki adımlı girişi aç", () => new IkiAdimKurulumFormu(Al<KimlikServisi>(), Al<IOturum>())),
            ("54-butce-formu", "Bütçeyi düzenle", () => new ButceFormu(Al<ButceServisi>(), new DateOnly(bugun.Year, bugun.Month, 1), giderler, butce)),
            ("55-katki-formu", hedef.Ad, () => new KatkiFormu(Al<HedefServisi>(), hedef, hedef.GerekenAylikTutar(bugun))),
            ("56-duzenli-odeme-formu", "Düzenli ödeme ekle", () => new DuzenliOdemeFormu(Al<AbonelikServisi>(), hesaplar, giderler, bugun)),
            ("48-deneme-formu", "Bir harcamayı dene", () => new DenemeFormu(bugun, _ => { })),
            ("57-taksit-formu", $"{borc.KisiVeyaKurum}, sıradaki taksit", () => new TaksitFormu(Al<BorcServisi>(), borc, borc.SiradakiTaksit!, hesaplar)),
            ("58-parola-formu", "Parolayı değiştir", () => new ParolaFormu(Al<KimlikServisi>())),
            ("59-kategori-formu", "Kategori ekle", () => new KategoriFormu(Al<KategoriServisi>(), kategoriler))
        ];
        foreach (var (ad, baslik, olustur) in pencereler)
        {
            using var pencere = new KayitPenceresi(baslik, olustur());
            pencere.Show(form);
            await Task.Delay(500);
            Yakala(pencere, ad);
            Kaydet($"{baslik} penceresi açılır", pencere.Visible);
        }

        using var arama = new HizliArama([.. Sayfalar.Tumu.Select(s => new AramaSonucu(s.Ad, "Sayfa", s.Simge, s.Aranan, () => { }))], _ => Task.FromResult<IReadOnlyList<AramaSonucu>>([]))
        {
            Size = new Size(600, 444)
        };
        arama.Show(form);
        await Task.Delay(500);
        Yakala(arama, "65-hizli-arama");
        await Bekle(() => arama.Visible, "Hızlı arama açılır");
    }

    /// <summary>İki adımlı giriş açık bir hesapla: parola, ardından telefondaki uygulamanın üreteceği gerçek kod.</summary>
    private static async Task IkiAdimliGirisSenaryosu(IServiceProvider kap, FrmGiris form)
    {
        var kimlik = kap.GetRequiredService<KimlikServisi>();
        var sir = TotpDogrulayici.YeniSir();
        await kimlik.IkiAdimiAcAsync(sir, Kod(0));
        await kimlik.CikisYapAsync();
        await Bekle(() => Bul(form, "txtParola") is not null, "İki adımlı hesapta giriş ekranı gelir");
        Yaz(form, "txtParola", Parola);
        Tikla(form);
        await Bekle(() => Bul(form, "txtKod") is not null, "Paroladan sonra kod istenir");
        Yaz(form, "txtKod", "000000");
        Tikla(form);
        await Bekle(() => Bul(form, "lblHata")!.Text.Length > 0, "Yanlış kod kabul edilmez");
        Yakala(form, "06-giris-kod");
        // Kurulumda kullanılan kod ikinci kez geçmez; bu yüzden bir sonraki adımın kodu yazılır.
        Yaz(form, "txtKod", Kod(1));
        Tikla(form);
        await Bekle(() => form.DialogResult == DialogResult.OK, "Doğru kodla girilir");

        string Kod(int ileri) => TotpDogrulayici.KodUret(sir, TotpDogrulayici.ZamanAdimi(DateTimeOffset.UtcNow) + ileri);
    }

    /// <summary>Hiç kaydı olmayan kullanıcı: boş ekranlar ve Ayarlar'ın bölümleri.</summary>
    private static async Task YeniKullaniciSenaryosu(IServiceProvider kap, FrmAna form)
    {
        Boyutla(form, 1440, 940);
        await Task.Delay(1500);
        Yakala(form, "60-bos-ozet");
        form.Ac(typeof(HesaplarSayfasi));
        await Task.Delay(700);
        Yakala(form, "61-bos-hesaplar");
        form.Ac(typeof(AyarlarSayfasi));
        await Task.Delay(900);
        var menu = (YanMenu)Bul(form, "ayarMenusu")!;
        foreach (var (bolum, ad) in new[] { "guvenlik", "gorunum", "kategoriler", "yapay-zeka", "kurlar", "yedekleme", "hakkinda" }.Index())
        {
            menu.SeciliIndeks = bolum;
            await Task.Delay(700);
            Yakala(form, $"70-ayar-{bolum + 1}-{ad}");
        }

        // İki adımlı giriş gerçek bir kodla açılır, sonra parolayla kapatılır.
        var kimlik = kap.GetRequiredService<KimlikServisi>();
        var sir = TotpDogrulayici.YeniSir();
        await kimlik.IkiAdimiAcAsync(sir, TotpDogrulayici.KodUret(sir, TotpDogrulayici.ZamanAdimi(DateTimeOffset.UtcNow)));
        menu.SeciliIndeks = 1;
        menu.SeciliIndeks = 0;
        await Task.Delay(700);
        Kaydet("İki adımlı giriş açılınca anahtar açık görünür", ((Anahtar)Bul(form, "anahtarIkiAdim")!).Acik);
        await kimlik.IkiAdimiKapatAsync(Parola);
    }

    private static void Dene<T>(IServiceProvider kap, Func<IServiceProvider, T, Task> senaryo) where T : Form
    {
        using var kapsam = kap.CreateScope();
        using var form = kapsam.ServiceProvider.GetRequiredService<T>();
        form.Shown += async (_, _) =>
        {
            try
            {
                if (form is FrmAna ana) await ana.Gorundu;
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

    private static void TusBas(Control kontrol, Keys tus) => SendMessage(kontrol.Handle, 0x100, (IntPtr)tus, IntPtr.Zero);

    private static async Task Bekle(Func<bool> kosul, string ad, int saniye = 10)
    {
        var sure = Stopwatch.StartNew();
        while (!kosul() && sure.Elapsed.TotalSeconds < saniye) await Task.Delay(50);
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
        using var resim = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(resim))
        {
            var hedef = g.GetHdc();
            PrintWindow(form.Handle, hedef, 2);
            g.ReleaseHdc(hedef);
        }
        resim.Save(Path.Combine(_klasor, ad + ".png"), ImageFormat.Png);
    }

    /// <summary>Test makinesinin ekranı küçüktür; pencere, Windows'un ekrana sığdırma sınırı atlanarak büyütülür.</summary>
    private static void Boyutla(Form form, int en, int boy)
    {
        const int siralamaDegismesin = 0x4, etkinlestirme = 0x10, sinirSorma = 0x400;
        SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, en, boy, siralamaDegismesin | etkinlestirme | sinirSorma);
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr pencere, IntPtr sonra, int x, int y, int en, int boy, int bayrak);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr pencere, int ileti, IntPtr w, IntPtr l);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr pencere, IntPtr alan, IntPtr bolge, int kip);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr pencere, int ileti, IntPtr w, IntPtr l);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr pencere, IntPtr hedef, int bayrak);

}
