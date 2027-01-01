using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;
using FinansAI.Veri;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Moduller;

/// <summary>Güvenlik, görünüm, kategoriler, yapay zekâ, kurlar ve yedekleme. Soldaki menüden bölüm seçilir.</summary>
public sealed class AyarlarSayfasi : Modul
{
    private const int Guvenlik = 0, Gorunum = 1, KategoriBolumu = 2, YapayZeka = 3, KurBolumu = 4, Yedekleme = 5, Hakkinda = 6;

    private readonly KimlikServisi _kimlik;
    private readonly DenetimServisi _denetim;
    private readonly AyarServisi _ayarlar;
    private readonly KategoriServisi _kategoriler;
    private readonly KurServisi _kurlar;
    private readonly YedekServisi _yedek;
    private readonly IslemServisi _islemler;
    private readonly IKategoriTahminci _tahminci;
    private readonly KapatilanlarDefteri _kapatilanlar;
    private readonly IOturum _oturum;
    private readonly AyarDosyasi _cihaz;

    private readonly YanMenu _menu = new(("Güvenlik", "shield-check"), ("Görünüm", "sun"), ("Kategoriler", "chart-pie"), ("Yapay zekâ", "sparkles"), ("Döviz kurları", "refresh-cw"), ("Yedekleme", "archive"), ("Hakkında", "info")) { Name = "ayarMenusu" };
    private readonly Yigin _yigin = new();
    private readonly SayfaSatiri _satir;

    private readonly Anahtar _ikiAdim = new("İki adımlı giriş") { Name = "anahtarIkiAdim" };
    private readonly SecimDugmesi<int> _kilit = new("Otomatik kilit süresi", "lock");
    private readonly AyarKarti _guvenlikKarti = new("Güvenlik");
    private readonly Liste _gunluk = new() { Dock = DockStyle.Fill };
    private readonly Kart _gunlukKarti = new("Son güvenlik olayları");
    private readonly HapDugme _parola;

    private readonly Segment _tema = new("Koyu", "Açık") { Name = "temaSecimi", AccessibleName = "Tema" };
    private readonly AyarKarti _gorunumKarti;

    private readonly GridControl _kategoriIzgara;
    private readonly GridView _kategoriGorunum;
    private readonly Kart _kategoriKarti = new() { Duz = true, IcBosluk = 8 };
    private readonly AracSatiri _kategoriAraclari;

    private readonly Anahtar _bulutIzni = new("Claude ile yanıtla");
    private readonly HapDugme _anahtar;
    private readonly AyarKarti _yapayZekaKarti = new("Yapay zekâ");

    private readonly AyarKarti _kurKarti = new("Döviz kurları");
    private readonly Liste _kurListesi = new() { Dock = DockStyle.Fill, BosMetin = "Kur bilgisi yok. İnternete bağlanıp güncelle." };
    private readonly Kart _kurDegerleri = new("1 birimin TL karşılığı");

    private readonly AyarKarti _yedekKarti;
    private readonly AyarKarti _hakkindaKarti;

    public AyarlarSayfasi(VeriOlaylari olaylar, KimlikServisi kimlik, DenetimServisi denetim, AyarServisi ayarlar, KategoriServisi kategoriler, KurServisi kurlar,
        YedekServisi yedek, IslemServisi islemler, IKategoriTahminci tahminci, KapatilanlarDefteri kapatilanlar, IOturum oturum, AyarDosyasi cihaz) : base(olaylar)
    {
        (_kimlik, _denetim, _ayarlar, _kategoriler, _kurlar) = (kimlik, denetim, ayarlar, kategoriler, kurlar);
        (_yedek, _islemler, _tahminci, _kapatilanlar, _oturum, _cihaz) = (yedek, islemler, tahminci, kapatilanlar, oturum, cihaz);

        _parola = Dugmeler.Yan("Değiştir", "key-round", (_, _) => { if (FormAc("Parolayı değiştir", new ParolaFormu(_kimlik), "Parola değişti")) Yenile(); });
        _ikiAdim.Basildi += (_, _) => IkiAdimiDegistir();
        _kilit.Doldur([("1 dakika", 1), ("5 dakika", 5), ("15 dakika", 15), ("30 dakika", 30), ("Kapalı", 0)], OtomatikKilit.VarsayilanDakika);
        _kilit.Degisti += (_, _) => KilitSuresiniKaydet();
        _gunlukKarti.Controls.Add(_gunluk);

        _tema.SecimDegisti += (_, _) =>
        {
            Tema.Uygula(_tema.SeciliIndeks == 0 ? TemaTuru.Koyu : TemaTuru.Acik);
            _cihaz.Kaydet(_cihaz.Ayarlar with { Tema = Tema.Aktif });
        };
        _gorunumKarti = new AyarKarti("Görünüm",
            new AyarSatiri("Tema", "Projeksiyonda ve gün ışığında açık tema daha rahat okunur.", _tema),
            new AyarSatiri("Kısayollar", "Ctrl+K ara, Ctrl+N yeni işlem, Ctrl+1…5 bölümler, Ctrl+Z geri al, Ctrl+L oturumu kapat."));

        (_kategoriIzgara, _kategoriGorunum) = Izgara.Olustur("kategoriler");
        _kategoriGorunum.Sutun(nameof(KategoriSatiri.Ad), "Kategori", 260).EtiketYap(nameof(KategoriSatiri.Renk));
        _kategoriGorunum.Sutun(nameof(KategoriSatiri.Ust), "Bağlı olduğu", 200, soluk: true);
        _kategoriGorunum.Sutun(nameof(KategoriSatiri.Tur), "Tür", 120, soluk: true);
        _kategoriGorunum.CiftTiklaninca<KategoriSatiri>(s => KategoriFormuAc(s.Kayit));
        _kategoriKarti.Controls.Add(_kategoriIzgara);
        _kategoriAraclari = new AracSatiri([
            Dugmeler.Ana("Kategori ekle", "plus", (_, _) => KategoriFormuAc(null)),
            Dugmeler.Yan("Düzenle", "pencil", (_, _) => KategoriFormuAc(_kategoriGorunum.Secili<KategoriSatiri>()?.Kayit)),
            Dugmeler.Tehlikeli("Sil", "trash-2", (_, _) => KategoriSil())]);

        _anahtar = Dugmeler.Yan("Anahtar ekle", "key-round", (_, _) => AnahtarDegistir());
        _bulutIzni.Basildi += (_, _) => BulutIzniniDegistir();
        _kurDegerleri.Controls.Add(_kurListesi);
        _yedekKarti = new AyarKarti("Yedekleme",
            new AyarSatiri("Yedek al", "Bütün kayıtların, belirlediğin bir parolayla şifrelenip tek dosyaya yazılır.", Dugmeler.Yan("Yedek al", "download", (_, _) => YedekAl())),
            new AyarSatiri("Yedekten dön", "Şu anki kayıtların yerine yedektekiler gelir. Uygulama yeniden açılır.", Dugmeler.Tehlikeli("Yedek seç", "upload", (_, _) => YedektenDon())));
        _hakkindaKarti = new AyarKarti("Hakkında",
            new AyarSatiri($"FinansAI {Application.ProductVersion.Split('+')[0]}", "YMH219 Nesne Tabanlı Programlama dönem projesi, Fırat Üniversitesi, Aralık 2026."),
            new AyarSatiri("Veriler nerede?", "Yalnızca bu bilgisayarda, ChaCha20 ile şifreli bir dosyada. Anahtarı Windows hesabın korur."),
            new AyarSatiri("Açık kaynak bileşenler", "Inter yazı tipi (OFL), Lucide simgeleri (ISC), ML.NET ve SQLite3 Multiple Ciphers (MIT)."));

        Ust.Goster("Ayarlar");
        _menu.SecimDegisti += (_, _) => BolumuAc();
        Sayfa.Satir(44, Ust);
        _satir = Sayfa.Satir(600, new Hucre(_menu, Genislik: 220), _yigin);
    }

    public override void Istek(string ad)
    {
        if (ad == "guvenlik") _menu.SeciliIndeks = Guvenlik;
    }

    protected override Task YukleAsync() => BolumuYukleAsync();

    protected override void RenkleriUygula()
    {
        _tema.SeciliIndeks = Tema.Aktif == TemaTuru.Koyu ? 0 : 1;
        Yenile();
    }

    private void BolumuAc() => Yenile();

    private async Task BolumuYukleAsync()
    {
        switch (_menu.SeciliIndeks)
        {
            case Guvenlik: await GuvenligiYukleAsync(); break;
            case Gorunum:
                _tema.SeciliIndeks = Tema.Aktif == TemaTuru.Koyu ? 0 : 1;
                Diz((_gorunumKarti, _gorunumKarti.GerekenYukseklik));
                break;
            case KategoriBolumu: await KategorileriYukleAsync(); break;
            case YapayZeka: await YapayZekayiYukleAsync(); break;
            case KurBolumu: await KurlariYukleAsync(); break;
            case Yedekleme: Diz((_yedekKarti, _yedekKarti.GerekenYukseklik)); break;
            case Hakkinda: Diz((_hakkindaKarti, _hakkindaKarti.GerekenYukseklik)); break;
        }
    }

    private void Diz(params (Control, float)[] kartlar)
    {
        _yigin.Goster(kartlar);
        _satir.Yukseklik = Math.Max(320, _yigin.GerekenYukseklik);
        Sayfa.Diz();
    }

    // ---------- Güvenlik ----------

    private async Task GuvenligiYukleAsync()
    {
        var (acik, kalanKod) = await _kimlik.IkiAdimDurumuAsync();
        _ikiAdim.Acik = acik;
        // Tanıtım hesabının parolası yoktur; güvenlik ayarları orada anlamsızdır.
        var tanitim = _oturum.Zorunlu.Tanitim;
        _ikiAdim.Enabled = _parola.Enabled = _kilit.Enabled = !tanitim;
        _kilit.Ayarla(int.TryParse(await _ayarlar.OkuAsync(AyarAdlari.OtomatikKilitDakikasi), out var dakika) ? dakika : OtomatikKilit.VarsayilanDakika);
        _guvenlikKarti.Not = tanitim ? "Örnek hesapta değiştirilemez" : _oturum.Zorunlu.KullaniciAdi;
        _guvenlikKarti.Goster(
            new AyarSatiri("İki adımlı giriş", acik ? $"Açık. {kalanKod} kurtarma kodun kaldı." : "Paroladan sonra telefonundaki uygulamadan altı haneli kod istenir.", _ikiAdim),
            new AyarSatiri("Otomatik kilit", "Bilgisayarın başından kalkınca uygulama kendini kilitler.", _kilit),
            new AyarSatiri("Parola", "Parolanın kendisi hiçbir yerde saklanmaz, yalnızca geri çevrilemeyen özeti tutulur.", _parola));

        var kayitlar = await _denetim.SonKayitlarAsync(_oturum.Zorunlu.KullaniciAdi, 40);
        var bozuk = await _denetim.IlkBozukSatirAsync();
        _gunlukKarti.Not = bozuk is null ? "Kayıtlar eksiksiz" : $"{bozuk}. satırdan sonra değiştirilmiş!";
        _gunluk.Goster([.. kayitlar.Take(12).Select(k => new ListeSatiri(OlayAdi(k.Olay), k.ZamanUtc.ToLocalTime().ToString("d MMMM yyyy HH:mm", Bicim.Tr), k.Ayrinti ?? "",
            k.Olay is DenetimOlayi.GirisBasarisiz or DenetimOlayi.HesapKilitlendi ? Tema.Renkler.Hata : Tema.Renkler.Iyi))]);
        Diz((_guvenlikKarti, _guvenlikKarti.GerekenYukseklik), (_gunlukKarti, 70 + Math.Clamp(kayitlar.Count, 1, 12) * 53));
    }

    private void IkiAdimiDegistir()
    {
        if (_ikiAdim.Acik)
        {
            if (FormAc("İki adımlı girişi kapat", new ParolaOnayFormu("Onaylamak için parolanı yaz", "Kapat", p => _kimlik.IkiAdimiKapatAsync(p)), "İki adımlı giriş kapandı")) Yenile();
            return;
        }
        var kurulum = new IkiAdimKurulumFormu(_kimlik, _oturum);
        if (!FormAc("İki adımlı girişi aç", kurulum, "İki adımlı giriş açıldı")) return;
        FormAc("Kurtarma kodların", new KurtarmaKodlariFormu(kurulum.KurtarmaKodlari), "Kodlar kopyalandı, güvenli bir yere yapıştır");
    }

    private void KilitSuresiniKaydet() => Guvenli.Calistir(this, async () =>
    {
        await _ayarlar.YazAsync(AyarAdlari.OtomatikKilitDakikasi, _kilit.Secili.ToString());
        (FindForm() as FrmAna)?.KilitSuresiniDegistir(_kilit.Secili);
        Bildirim.Goster(this, "Kaydedildi");
    });

    private static string OlayAdi(DenetimOlayi olay) => olay switch
    {
        DenetimOlayi.KayitOlundu => "Hesap açıldı",
        DenetimOlayi.GirisYapildi => "Giriş yapıldı",
        DenetimOlayi.GirisBasarisiz => "Hatalı giriş denemesi",
        DenetimOlayi.HesapKilitlendi => "Hesap geçici olarak kilitlendi",
        DenetimOlayi.CikisYapildi => "Çıkış yapıldı",
        DenetimOlayi.ParolaDegisti => "Parola değişti",
        DenetimOlayi.IkiAdimAcildi => "İki adımlı giriş açıldı",
        DenetimOlayi.IkiAdimKapatildi => "İki adımlı giriş kapatıldı",
        DenetimOlayi.KurtarmaKoduKullanildi => "Kurtarma koduyla girildi",
        DenetimOlayi.VeriSilindi => "Veri silindi",
        DenetimOlayi.YedekAlindi => "Yedek alındı",
        _ => "Yedekten dönüldü"
    };

    // ---------- Kategoriler ----------

    private async Task KategorileriYukleAsync()
    {
        var satirlar = (await _kategoriler.ListeleAsync()).Select(k => new KategoriSatiri(k)).ToList();
        _kategoriGorunum.VeriyiYenile(satirlar, s => s.Kayit.Id);
        // Liste kendi içinde kaymaz, bütün kategoriler sayfayla birlikte görünür.
        Diz((_kategoriAraclari, 40), (_kategoriKarti, 62 + satirlar.Count * 43));
    }

    private void KategoriFormuAc(Kategori? eski) => Guvenli.Calistir(this, async () =>
        FormAc(eski is null ? "Kategori ekle" : "Kategoriyi düzenle", new KategoriFormu(_kategoriler, await _kategoriler.ListeleAsync(), eski)));

    private void KategoriSil()
    {
        if (_kategoriGorunum.Secili<KategoriSatiri>()?.Kayit is not { } k) return;
        if (Guvenli.Onayla(this, $"\"{k.Ad}\" silinsin mi?\nBu kategorideki işlemler silinmez, kategorisiz kalır.", "Kategoriyi sil"))
            Degistir(() => _kategoriler.SilAsync(k.Id), "Kategori silindi");
    }

    private sealed class KategoriSatiri(Kategori kayit)
    {
        public Kategori Kayit { get; } = kayit;
        public string Ad => Kayit.Ad;
        public string Renk => Kayit.Renk;
        public string Ust => Kayit.UstKategori?.Ad ?? "";
        public string Tur => Kayit.Tur == KategoriTuru.Gelir ? "Gelir" : "Gider";
    }

    // ---------- Yapay zekâ ----------

    private async Task YapayZekayiYukleAsync()
    {
        var anahtarVar = await _ayarlar.OkuAsync(AyarAdlari.ClaudeAnahtari) is { Length: > 0 };
        _bulutIzni.Acik = anahtarVar && await _ayarlar.OkuAsync(AyarAdlari.BulutAsistanIzni) == "evet";
        _bulutIzni.Enabled = anahtarVar;
        _anahtar.Text = anahtarVar ? "Anahtarı sil" : "Anahtar ekle";
        var ornek = (await _islemler.EgitimOrnekleriAsync()).Count;
        var kapatilan = (await _kapatilanlar.OkuAsync()).Count;
        var geriGetir = Dugmeler.Yan("Geri getir", "eye", (_, _) => Degistir(() => _kapatilanlar.TemizleAsync(), "Uyarılar geri geldi"));
        geriGetir.Enabled = kapatilan > 0;
        _yapayZekaKarti.Goster(
            new AyarSatiri("Kategori tahmini", $"Bu bilgisayarda çalışır. {(ornek == 0 ? "Henüz senden öğrenmedi" : $"Senin {ornek} seçiminden öğrendi")}, kategori düzelttikçe iyileşir.", Dugmeler.Yan("Yeniden öğren", "refresh-cw", (_, _) => YenidenOgren())),
            new AyarSatiri("Kapattığın uyarılar", kapatilan == 0 ? "Çarpıya bastığın uyarı ve öneriler bir daha gösterilmez. Şu an kapatılmış olan yok." : $"{kapatilan} uyarı ya da öneriyi kapattın, bir daha gösterilmiyor.", geriGetir),
            new AyarSatiri("Claude API anahtarı", anahtarVar ? "Kayıtlı. Şifreli veritabanında duruyor, bir daha gösterilmez." : "Eklemezsen asistan internetsiz, ücretsiz motorla çalışır.", _anahtar),
            new AyarSatiri("Claude ile yanıtla", !anahtarVar ? "Önce yukarıdan anahtar ekle. Kapalıyken hiçbir veri çıkmaz." : "Açıkken sorun ve gereken özet rakamlar Claude'a gönderilir. Kapalıyken hiçbir veri çıkmaz.", _bulutIzni));
        Diz((_yapayZekaKarti, _yapayZekaKarti.GerekenYukseklik));
    }

    private void YenidenOgren() => Guvenli.Calistir(this, async () =>
    {
        var ornekler = await _islemler.EgitimOrnekleriAsync();
        await Task.Run(() => _tahminci.EgitAsync(ornekler));
        Bildirim.Goster(this, $"{ornekler.Count} seçiminden yeniden öğrendi");
    });

    private void AnahtarDegistir() => Guvenli.Calistir(this, async () =>
    {
        if (_bulutIzni.Enabled)
        {
            if (!Guvenli.Onayla(this, "Claude anahtarı silinsin mi?\nAsistan internetsiz motorla çalışmaya devam eder.", "Anahtarı sil")) return;
            await _ayarlar.YazAsync(AyarAdlari.ClaudeAnahtari, null);
            await _ayarlar.YazAsync(AyarAdlari.BulutAsistanIzni, null);
        }
        else if (!FormAc("Claude anahtarı ekle", new AnahtarFormu(_ayarlar), "Anahtar kaydedildi")) return;
        await YapayZekayiYukleAsync();
    });

    private void BulutIzniniDegistir() => Guvenli.Calistir(this, async () =>
    {
        if (!_bulutIzni.Acik && !Guvenli.Onayla(this,
                "Sorduğun sorular ve yanıt için gereken özet rakamlar Anthropic'in Claude servisine gönderilecek.\nParolan ve kart bilgin gönderilmez. İstediğin an kapatabilirsin.\n\nİzin veriyor musun?", "Claude ile yanıtla")) return;
        await _ayarlar.YazAsync(AyarAdlari.BulutAsistanIzni, _bulutIzni.Acik ? null : "evet");
        await YapayZekayiYukleAsync();
    });

    // ---------- Kurlar ----------

    private async Task KurlariYukleAsync()
    {
        var kurlar = await _kurlar.SonKurlarAsync();
        var son = await _kurlar.SonGuncellemeAsync();
        _kurKarti.Goster(
            new AyarSatiri("Merkez Bankası'ndan al", son is { } t ? $"En son {Bicim.Tarih(t)} günü güncellendi. Uygulama her gün kendisi yeniler." : "Henüz güncellenmedi.", Dugmeler.Yan("Şimdi güncelle", "refresh-cw", (_, _) => KurlariGuncelle())),
            new AyarSatiri("Elle gir", "İnternet yoksa ya da farklı bir kurla hesaplamak istiyorsan.", Dugmeler.Yan("Kur gir", "pencil", (_, _) => FormAc("Kur gir", new KurFormu(_kurlar)))));
        (string Ad, ParaBirimi Birim)[] birimler = [("Amerikan doları", ParaBirimi.USD), ("Avro", ParaBirimi.EUR), ("İngiliz sterlini", ParaBirimi.GBP), ("Gram altın", ParaBirimi.XAU)];
        _kurListesi.Goster([.. birimler.Select(b => (b, Kur: kurlar.Deger(b.Birim))).Where(b => b.Kur is not null)
            .Select(b => new ListeSatiri(b.b.Ad, b.b.Birim == ParaBirimi.XAU ? "XAU, gram" : b.b.Birim.ToString(), $"{b.Kur!.Value.ToString("N4", Bicim.Tr)} TL", SagRenk: Tema.Renkler.Metin))]);
        Diz((_kurKarti, _kurKarti.GerekenYukseklik), (_kurDegerleri, 70 + Math.Max(1, _kurListesi.GerekenYukseklik)));
    }

    private void KurlariGuncelle() => Degistir(() => _kurlar.GuncelleAsync(), "Kurlar güncellendi");

    // ---------- Yedekleme ----------

    private void YedekAl()
    {
        using var kaydet = new SaveFileDialog { Filter = $"FinansAI yedeği|*{YedekServisi.Uzanti}", FileName = _yedek.OnerilenDosyaAdi };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;
        var yol = kaydet.FileName;
        FormAc("Yedek parolası", new ParolaOnayFormu("Yedeği açacak parola (unutursan yedek açılamaz)", "Yedeği oluştur", p => _yedek.YedekleAsync(yol, p), yeniParola: true), "Yedek alındı");
    }

    private void YedektenDon()
    {
        using var ac = new OpenFileDialog { Filter = $"FinansAI yedeği|*{YedekServisi.Uzanti}" };
        if (ac.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (!Guvenli.Onayla(this, "Şu anki bütün kayıtların yerine yedektekiler gelecek.\nDevam edilsin mi?", "Yedekten dön")) return;
        var yol = ac.FileName;
        using var pencere = new KayitPenceresi("Yedek parolası", new ParolaOnayFormu("Yedeği alırken belirlediğin parola", "Yedekten dön", p => _yedek.GeriYukleAsync(yol, p)));
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return;
        Guvenli.Bilgi(this, "Yedek geri yüklendi. Uygulama şimdi yeniden açılacak.");
        Application.Restart();
    }

    protected override void Dispose(bool disposing)
    {
        // Açık olmayan bölümlerin kartları ekranda değildir; onları da burada bırakmak gerekir.
        if (disposing)
            foreach (var kart in new Control[] { _guvenlikKarti, _gunlukKarti, _gorunumKarti, _kategoriAraclari, _kategoriKarti, _yapayZekaKarti, _kurKarti, _kurDegerleri, _yedekKarti, _hakkindaKarti }) kart.Dispose();
        base.Dispose(disposing);
    }
}
