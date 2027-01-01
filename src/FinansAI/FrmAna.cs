using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Moduller;
using FinansAI.YapayZeka.Kategori;
using Microsoft.Extensions.DependencyInjection;

namespace FinansAI;

/// <summary>Ana pencere: üst menü, alt sekmeler ve açık sayfa. Sayfalar ilk açıldıklarında oluşturulur, sonra bellekte kalır.</summary>
public sealed class FrmAna : XtraForm
{
    /// <summary>Yeni sayfanın verisi bundan uzun sürerse sayfa beklenmeden gösterilir (milisaniye).</summary>
    private const int EnUzunBekleme = 400;

    private static readonly TimeSpan BosSayilanSure = TimeSpan.FromMilliseconds(250);

    private readonly IServiceProvider _kap;
    private readonly IOturum _oturum;
    private readonly AyarDosyasi _cihaz;
    private readonly VeriOlaylari _olaylar;
    private readonly UstCubuk _ust;
    private readonly SekmeSatiri _sekmeler = new();
    private readonly IcerikAlani _icerik;
    private readonly Dictionary<Type, Modul> _sayfalar = [];
    private readonly OtomatikKilit _kilit;
    private SayfaTanimi _acik = Sayfalar.Tumu[0];
    private Modul? _onde, _cizilmis;
    private readonly TaskCompletionSource _gorundu = new();
    private int _gecis;
    private bool _hazirlikBasladi, _hazirlaniyor, _hazirlikGerek;

    public FrmAna(IServiceProvider kap, IOturum oturum, AyarDosyasi cihaz, VeriOlaylari olaylar, TimeProvider saat)
    {
        (_kap, _oturum, _cihaz, _olaylar) = (kap, oturum, cihaz, olaylar);
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Text = "FinansAI";
        // İlk sayfa yüklenip çizilene kadar görünmez; parça parça dolan bir pencere yerine hazır olanı açılır.
        Opacity = 0;
        IconOptions.Icon = UygulamaSimgesi.Al();

        _ust = new UstCubuk(Sayfalar.Bolumler, oturum.Zorunlu.AdSoyad);
        _ust.Menu.SecimDegisti += (_, _) => BolumAc(Sayfalar.Bolumler[_ust.Menu.SeciliIndeks]);
        _ust.AraBasildi += (_, _) => Ara();
        _ust.TemaBasildi += (_, _) => TemaDegistir();
        _ust.ProfileEkle("Ayarlar", "settings", () => Ac(typeof(AyarlarSayfasi)), ayrac: true);
        _ust.ProfileEkle("Güvenlik günlüğü", "shield-check", () => Ac(typeof(AyarlarSayfasi), "guvenlik"));
        _ust.ProfileEkle("Oturumu kapat", "lock", OturumuKapat, ayrac: true);
        _sekmeler.Secildi += (_, tur) => Ac(tur);

        _icerik = new IcerikAlani(_sekmeler) { Dock = DockStyle.Fill };
        Controls.Add(_icerik);
        Controls.Add(_ust);
        _kilit = new OtomatikKilit(saat, OturumuKapat);
        Tema.Degisti += TemaDegisti;
        Application.Idle += CizimBitti;
        Tema.Degisti += GoruntulerEskidi;
        olaylar.Degisti += GoruntulerEskidi;
        TemaDegisti(null, EventArgs.Empty);
    }

    /// <summary>Bütün sayfalar arkada hazırlanıp bitti mi.</summary>
    public bool SayfalarHazir { get; private set; }

    /// <summary>İlk sayfası çizilip pencere görünür olunca biter.</summary>
    public Task Gorundu => _gorundu.Task;

    /// <summary>Açık olan ya da açılmak üzere olan sayfa.</summary>
    public Modul? AcikSayfa => _sayfalar.GetValueOrDefault(_acik.Tur);

    public void Ac(Type tur, string istek = "")
    {
        _acik = Sayfalar.Bul(tur);
        _ust.Menu.SeciliIndeks = Array.IndexOf(Sayfalar.Bolumler, _acik.Bolum);
        var sayfa = Olustur(tur);
        ArkadaGoster(sayfa);
        var gecis = ++_gecis;
        var hazirlik = sayfa.HazirlaAsync();
        if (hazirlik.IsCompleted) OneGetir(sayfa, istek);
        else Guvenli.Calistir(this, async () =>
        {
            _ust.Update();
            // Sayfa boş gelip sonra dolmasın diye önce verisi yüklenir; uzun sürerse beklenmeden gösterilir.
            // İlk sayfada pencere henüz görünmez; orada yüklemenin bitmesi beklenir.
            await (_gorundu.Task.IsCompleted ? Task.WhenAny(hazirlik, Task.Delay(EnUzunBekleme)) : hazirlik);
            if (gecis == _gecis && !IsDisposed) OneGetir(sayfa, istek);
        });
    }

    private Modul Olustur(Type tur)
    {
        if (_sayfalar.TryGetValue(tur, out var sayfa)) return sayfa;
        sayfa = (Modul)_kap.GetRequiredService(tur);
        sayfa.Git = Ac;
        sayfa.Visible = false;
        sayfa.Dock = DockStyle.None;
        _sayfalar[tur] = sayfa;
        _icerik.Controls.Add(sayfa);
        return sayfa;
    }

    /// <summary>Sayfayı açık sayfanın arkasında görünür yapar; yerleşimi orada hazırlanır.</summary>
    private static void ArkadaGoster(Modul sayfa)
    {
        if (sayfa.Visible) return;
        sayfa.SendToBack();
        sayfa.Visible = true;
    }

    private void OneGetir(Modul sayfa, string istek)
    {
        // Yarım çizilmiş sayfanın kopyası alınmaz; önceki görüntüsü geçerliliğini korur.
        if (_onde != sayfa && _onde == _cizilmis) _onde?.GoruntuyuSakla();
        _sekmeler.Goster(Sayfalar.BolumSayfalari(_acik.Bolum), _acik.Tur);
        sayfa.BringToFront();
        if (_onde != sayfa) sayfa.GoruntuyuBas();
        (_onde, _cizilmis) = (sayfa, null);
        foreach (var diger in _sayfalar.Values)
            if (diger != sayfa) diger.Visible = false;
        _ust.Update();
        _sekmeler.Ciz();
        sayfa.OneGeldi();
        if (istek.Length > 0) sayfa.Istek(istek);
    }

    /// <summary>Bekleyen bütün iletiler bitti; öndeki sayfa ekrana bütünüyle çizilmiş demektir.</summary>
    private void CizimBitti(object? gonderen, EventArgs e)
    {
        _cizilmis = _onde;
        if (_onde is null || _gorundu.Task.IsCompleted) return;
        Opacity = 1;
        AllowTransparency = false;
        _gorundu.SetResult();
    }

    /// <summary>
    /// Kullanıcı bir şeye dokunmuyorken diğer sayfaları sırayla arkada hazırlar; böylece açılışları anında olur. Kayıt, tema ya da
    /// pencere boyu değişince görüntüsü eskiyen sayfalar için yeniden çalışır. Kullanıcı fareyi ya da klavyeyi kullanırken bekler.
    /// </summary>
    private async Task SayfalariHazirlaAsync()
    {
        _hazirlikGerek = true;
        if (_hazirlaniyor) return;
        (_hazirlaniyor, SayfalarHazir) = (true, false);
        while (_hazirlikGerek)
        {
            _hazirlikGerek = false;
            foreach (var tanim in Sayfalar.Tumu)
            {
                await BosAniBekleAsync();
                if (IsDisposed) return;
                if (tanim == _acik || _sayfalar.GetValueOrDefault(tanim.Tur)?.GoruntuHazir(_icerik.Yer(tanim.Tur).Size) == true) continue;
                try
                {
                    var sayfa = Olustur(tanim.Tur);
                    ArkadaYap(sayfa, () => { });
                    await sayfa.HazirlaAsync(sessiz: true);
                    await BosAniBekleAsync();
                    if (IsDisposed) return;
                    ArkadaYap(sayfa, sayfa.BirKezCiz);
                }
                catch (Exception hata)
                {
                    // Bu yalnızca bir ön hazırlıktır; olmazsa sayfa, kullanıcı açınca sıfırdan hazırlanır.
                    HataGunlugu.Yaz(hata);
                }
            }
        }
        (_hazirlaniyor, SayfalarHazir) = (false, true);
    }

    private void GoruntulerEskidi(object? gonderen, EventArgs e)
    {
        if (_hazirlikBasladi) Guvenli.Calistir(this, SayfalariHazirlaAsync);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (WindowState != FormWindowState.Minimized) GoruntulerEskidi(this, e);
    }

    /// <summary>
    /// Kullanıcının açmadığı sayfayı yalnızca iş süresince görünür kılar. Arada beklenmediği için klavye odağı o sayfaya geçemez.
    /// </summary>
    private void ArkadaYap(Modul sayfa, Action isler)
    {
        if (sayfa == AcikSayfa) return;
        ArkadaGoster(sayfa);
        isler();
        sayfa.Visible = false;
    }

    /// <summary>En az bir nefeslik ara verir; bekleyen tıklama ve çizimler araya girer. Kullanıcı bir şey yapıyorsa bitmesini bekler.</summary>
    private async Task BosAniBekleAsync()
    {
        do await Task.Delay(60);
        while (!IsDisposed && !BostaMi.Suredir(BosSayilanSure));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var k = DeviceDpi / 96f;
        var ekran = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size((int)Math.Min(1440 * k, ekran.Width * 0.96f), (int)Math.Min(900 * k, ekran.Height * 0.92f));
        MinimumSize = new Size((int)Math.Min(1080 * k, ekran.Width), (int)Math.Min(640 * k, ekran.Height));
        Location = new Point(ekran.X + (ekran.Width - Width) / 2, ekran.Y + (ekran.Height - Height) / 2);
        _ust.Boyutla();
        _sekmeler.Boyutla();
        Ac(typeof(OzetSayfasi));
        Guvenli.Calistir(this, AcilisIsleriAsync);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        _ust.Boyutla();
        _sekmeler.Boyutla();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys tus)
    {
        switch (tus)
        {
            case Keys.Control | Keys.K: Ara(); return true;
            case Keys.Control | Keys.N: Ac(typeof(IslemlerSayfasi), "yeni"); return true;
            case Keys.Control | Keys.L: OturumuKapat(); return true;
            // Yazı kutusunda Ctrl+Z kutunun kendi geri almasıdır; ona dokunulmaz.
            case Keys.Control | Keys.Z when FromHandle(msg.HWnd) is not TextBoxBase && Bildirim.EylemiCalistir(this): return true;
        }
        var sira = (int)(tus & Keys.KeyCode) - (int)Keys.D1;
        if ((tus & Keys.Modifiers) == Keys.Control && sira >= 0 && sira < Sayfalar.Bolumler.Length)
        {
            BolumAc(Sayfalar.Bolumler[sira]);
            return true;
        }
        return base.ProcessCmdKey(ref msg, tus);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Tab) AcikSayfa?.OdagiGoster();
    }

    private void BolumAc(string bolum) => Ac(Sayfalar.BolumSayfalari(bolum)[0].Tur);

    /// <summary>
    /// Pencere açıldıktan sonra arkada yapılanlar: günü gelen düzenli ödemeler işlenir, kategori modeli
    /// kullanıcının kendi kayıtlarıyla eğitilir, döviz kurları günde bir kez yenilenir.
    /// </summary>
    private async Task AcilisIsleriAsync()
    {
        _kilit.Dakika = _oturum.Zorunlu.Tanitim ? 0
            : int.TryParse(await _kap.GetRequiredService<AyarServisi>().OkuAsync(AyarAdlari.OtomatikKilitDakikasi), out var dakika) ? dakika : OtomatikKilit.VarsayilanDakika;

        var islenen = await _kap.GetRequiredService<AbonelikServisi>().VadesiGelenleriIsleAsync();
        if (islenen.Islenen > 0)
        {
            _olaylar.Bildir();
        }
        string[] iletiler = [.. islenen.Islenen > 0 ? [$"{islenen.Islenen} düzenli ödeme işlendi"] : Array.Empty<string>(), .. islenen.Uyarilar.Take(1)];
        if (iletiler.Length > 0) Bildirim.Goster(this, string.Join(". ", iletiler));

        if (IsDisposed) return;
        _hazirlikBasladi = true;
        GoruntulerEskidi(this, EventArgs.Empty);
        var ornekler = await _kap.GetRequiredService<IslemServisi>().EgitimOrnekleriAsync();
        var tahminci = _kap.GetRequiredService<IKategoriTahminci>();
        await Task.Run(() => tahminci.EgitAsync(ornekler));
        if (IsDisposed) return;

        var kurlar = _kap.GetRequiredService<KurServisi>();
        if (await kurlar.SonGuncellemeAsync() is { } son && son >= _kap.GetRequiredService<TimeProvider>().Bugun()) return;
        try
        {
            await kurlar.GuncelleAsync();
            if (!IsDisposed) _olaylar.Bildir();
        }
        catch (FinansHatasi)
        {
            // İnternet yoksa eldeki son kurlar kullanılmaya devam eder; kullanıcı Ayarlar'dan elle yenileyebilir.
        }
    }

    /// <summary>Otomatik kilit süresi Ayarlar sayfasından değişince.</summary>
    public void KilitSuresiniDegistir(int dakika) => _kilit.Dakika = dakika;

    private void Ara()
    {
        List<AramaSonucu> sabitler =
        [
            new("Yeni işlem ekle", "İş", "plus", "gelir gider harcama kaydet", () => Ac(typeof(IslemlerSayfasi), "yeni")),
            .. Sayfalar.Tumu.Select(s => new AramaSonucu(s.Ad, "Sayfa", s.Simge, $"{s.Bolum} {s.Aranan}", () => Ac(s.Tur))),
            new("Temayı değiştir", "İş", "sun", "koyu açık görünüm", TemaDegistir),
            new("Kilitle", "İş", "lock", "çıkış oturum", OturumuKapat)
        ];
        HizliArama.Ac(this, sabitler, async metin =>
        {
            var satirlar = await _kap.GetRequiredService<IslemServisi>().ListeleAsync(new IslemFiltresi(Arama: metin));
            return [.. satirlar.Take(6).Select(i => new AramaSonucu($"{i.Aciklama}, {Bicim.Para(i.Tutar, i.ParaBirimi)}", Bicim.Tarih(i.Tarih), "receipt-text", "",
                () => Ac(typeof(IslemlerSayfasi), $"islem:{i.Id}")))];
        });
    }

    private void TemaDegistir()
    {
        Tema.Degistir();
        _cihaz.Kaydet(_cihaz.Ayarlar with { Tema = Tema.Aktif });
    }

    private void OturumuKapat() => Guvenli.Calistir(this, async () =>
    {
        await _kap.GetRequiredService<KimlikServisi>().CikisYapAsync();
        MetinTemizleyici.Unut();
        Close();
    });

    private void TemaDegisti(object? gonderen, EventArgs e) => BackColor = _icerik.BackColor = Tema.Renkler.Zemin;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kilit.Dispose();
            Tema.Degisti -= TemaDegisti;
            Application.Idle -= CizimBitti;
            Tema.Degisti -= GoruntulerEskidi;
            _olaylar.Degisti -= GoruntulerEskidi;
        }
        base.Dispose(disposing);
    }

    /// <summary>
    /// Sayfaların durduğu alan. Alt sekmesi olan sayfaların yeri baştan bellidir; sekmeler görünüp kaybolurken sayfalar yeniden dizilmez.
    /// </summary>
    private sealed class IcerikAlani : Panel
    {
        private readonly SekmeSatiri _sekmeler;

        public IcerikAlani(SekmeSatiri sekmeler)
        {
            Controls.Add(_sekmeler = sekmeler);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            _sekmeler.Bounds = new Rectangle(0, 0, Width, _sekmeler.Height);
            foreach (var sayfa in Controls.OfType<Modul>().Where(s => s.Visible)) sayfa.Bounds = Yer(sayfa.GetType());
        }

        public Rectangle Yer(Type sayfa)
        {
            var ust = Sayfalar.BolumSayfalari(Sayfalar.Bul(sayfa).Bolum).Length > 1 ? _sekmeler.Height : 0;
            return new Rectangle(0, ust, Width, Height - ust);
        }
    }

    /// <summary>Bölümün alt sayfaları. Tek sayfalı bölümlerde görünmez.</summary>
    private sealed class SekmeSatiri : Panel
    {
        private readonly AltSekmeler _serit = new() { Name = "altSekmeler" };
        private SayfaTanimi[] _sayfalar = [];

        public SekmeSatiri()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Visible = false;
            Controls.Add(_serit);
            _serit.SecimDegisti += (_, _) => Secildi?.Invoke(this, _sayfalar[_serit.SeciliIndeks].Tur);
        }

        public event EventHandler<Type>? Secildi;

        public void Goster(SayfaTanimi[] sayfalar, Type acik)
        {
            _sayfalar = sayfalar;
            Visible = sayfalar.Length > 1;
            _serit.SecenekleriDegistir([.. sayfalar.Select(s => s.Ad)], Array.FindIndex(sayfalar, s => s.Tur == acik));
        }

        public void Boyutla() => Height = (int)(56 * DeviceDpi / 96f);

        /// <summary>Sekmeler, altındaki sayfayı beklemeden çizilir.</summary>
        public void Ciz()
        {
            Update();
            _serit.Update();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var k = DeviceDpi / 96f;
            var en = (int)Math.Min(Width - 2 * SayfaAlani.Kenar * k, 1400 * k);
            _serit.Bounds = new Rectangle((Width - en) / 2, Height - (int)(46 * k), en, (int)(46 * k));
        }
    }
}
