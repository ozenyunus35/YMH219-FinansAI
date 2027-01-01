using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Core.Servisler;

namespace FinansAI.Bilesenler;

/// <summary>
/// Ana pencerede açılan sayfa. Yükleme, yenileme ve hata gösterme burada ortaktır;
/// her sayfa yalnızca kendi içeriğini ve <see cref="YukleAsync"/> işini tanımlar.
/// </summary>
public abstract class Modul : XtraUserControl
{
    private readonly VeriOlaylari _olaylar;
    private bool _bayat = true;
    private bool _yukleniyor;
    private Task _yukleme = Task.CompletedTask;
    private (Task<SayfaGoruntusu> Resim, Size Boyut)? _goruntu;

    protected Modul(VeriOlaylari olaylar)
    {
        _olaylar = olaylar;
        Dock = DockStyle.Fill;
        Controls.Add(Sayfa);
        olaylar.Degisti += VeriDegisti;
        Tema.Degisti += TemaDegisti;
        BackColor = Tema.Renkler.Zemin;
    }

    /// <summary>Kartların dizildiği alan.</summary>
    protected SayfaAlani Sayfa { get; } = new();

    /// <summary>Sayfanın başlığı. Her sayfanın ilk satırı olarak eklenir.</summary>
    protected SayfaBasligi Ust { get; } = new();

    /// <summary>Başka bir sayfayı açar ve ona bir istek iletir (boş olabilir). Ana pencere bağlar.</summary>
    public Action<Type, string> Git { get; set; } = (_, _) => { };

    protected abstract Task YukleAsync();

    /// <summary>Tema değişince DevExpress'in kendiliğinden boyamadığı bölümler için.</summary>
    protected virtual void RenkleriUygula() { }

    /// <summary>
    /// Sayfa öne gelmeden çağrılır; veri değişmediyse bir şey yapmaz. Dönen görev, içerik gösterilmeye hazır olunca biter.
    /// </summary>
    /// <param name="sessiz">Kullanıcı sayfayı açmadan yapılan ön hazırlıkta hata penceresi çıkmaz, iz günlüğe yazılır.</param>
    public Task HazirlaAsync(bool sessiz = false)
    {
        if (_bayat && !_yukleniyor) _yukleme = sessiz ? SessizYukleAsync() : Guvenli.CalistirAsync(this, YukleVeGosterAsync);
        return _yukleme;
    }

    private async Task SessizYukleAsync()
    {
        try
        {
            await YukleVeGosterAsync();
        }
        catch (Exception hata)
        {
            HataGunlugu.Yaz(hata);
        }
    }

    /// <summary>
    /// Arkadaki sayfayı görünmeyen bir resme çizer ve saklar. Yazı, simge ve tablo çizimi ilk seferinde yavaştır; bu yük kullanıcı
    /// sayfayı açmadan önce alınır, açınca da görüntü hazır olur.
    /// </summary>
    public void BirKezCiz()
    {
        if (Width <= 0 || Height <= 0) return;
        var resim = new Bitmap(Width, Height);
        DrawToBitmap(resim, new Rectangle(Point.Empty, Size));
        if (_bayat || _yukleniyor) resim.Dispose();
        else _goruntu = (SayfaGoruntusu.Al(resim), Size);
    }

    /// <summary>Başka sayfaya geçilmeden hemen önce, ekrandaki hali saklanır.</summary>
    public void GoruntuyuSakla() => _goruntu = !_bayat && !_yukleniyor && SayfaGoruntusu.Kopyala(this) is { } resim ? (resim, Size) : null;

    /// <summary>Sayfa bu boyda açılınca verisi de görüntüsü de beklemeden gelir mi.</summary>
    public bool GoruntuHazir(Size boyut) => !_bayat && _goruntu?.Boyut == boyut;

    /// <summary>Öne gelen sayfanın saklanan görüntüsünü hemen ekrana basar. Veri, tema ya da boyut değiştiyse görüntü eskimiştir, basılmaz.</summary>
    public bool GoruntuyuBas() => _goruntu is { Resim: { IsCompletedSuccessfully: true } resim } && resim.Result.Bas(this);

    /// <summary>Saklanan görüntü ile ekrandaki hal arasındaki fark (0 ile 1 arası); görüntü yoksa null. Testler içindir.</summary>
    public double? GoruntuFarki()
    {
        if (_goruntu?.Resim.GetAwaiter().GetResult() is not { } saklanan || SayfaGoruntusu.Kopyala(this)?.GetAwaiter().GetResult() is not { } simdiki) return null;
        return saklanan.Fark(simdiki);
    }

    /// <summary>Sayfa öne gelince: imleci bir kutuya koymak gibi, yalnızca görünen sayfada yapılacak işler.</summary>
    public virtual void OneGeldi() { }

    /// <summary>Klavyeyle gezerken odaktaki bileşeni görünür yere getirir.</summary>
    public void OdagiGoster() => Sayfa.OdagiGoster();

    /// <summary>Üst menüdeki aramadan ya da başka bir sayfadan gelen istek (örneğin "yeni işlem").</summary>
    public virtual void Istek(string ad) { }

    /// <summary>Veriyi yeniden yükler. Sayfa arkadaysa iş, öne geleceği zamana kalır.</summary>
    protected void Yenile()
    {
        // Süzgeç yükleme sürerken değiştiyse istek kaybolmaz; süren yükleme bitince bir tur daha döner.
        _bayat = true;
        _goruntu = null;
        if (Visible) HazirlaAsync();
    }

    private async Task YukleVeGosterAsync()
    {
        _yukleniyor = true;
        try
        {
            while (_bayat && !IsDisposed)
            {
                _bayat = false;
                await YukleAsync();
            }
        }
        catch
        {
            // Sayfaya yeniden gelince bir daha denensin.
            _bayat = true;
            throw;
        }
        finally
        {
            _yukleniyor = false;
        }
    }

    /// <summary>Bir işi yapar, bütün sayfalara verinin değiştiğini bildirir ve kısa bir onay gösterir.</summary>
    protected void Degistir(Func<Task> isler, string bildirim = "") => Guvenli.Calistir(this, async () =>
    {
        await isler();
        _olaylar.Bildir();
        if (bildirim.Length > 0) Bildirim.Goster(this, bildirim);
    });

    /// <summary>Geri alınabilen bir işi yapar. Onay yazısının yanındaki "Geri al" düğmesi ya da Ctrl+Z eski hali getirir.</summary>
    protected void Degistir(Func<Task<GeriAlma>> isler, string bildirim, string geriAlindi = "Geri alındı") => Guvenli.Calistir(this, async () =>
    {
        var geriAl = await isler();
        _olaylar.Bildir();
        Bildirim.Goster(this, bildirim, "Geri al", () => Degistir(() => geriAl.UygulaAsync(), geriAlindi));
    });

    /// <summary>Kayıt formunu pencere içinde açar; kaydedildiyse sayfaları yeniler.</summary>
    protected bool FormAc(string baslik, KayitFormu form, string bildirim = "Kaydedildi")
    {
        using var pencere = new KayitPenceresi(baslik, form);
        if (pencere.ShowDialog(FindForm()) != DialogResult.OK) return false;
        _olaylar.Bildir();
        Bildirim.Goster(this, bildirim);
        return true;
    }

    private void VeriDegisti(object? gonderen, EventArgs e)
    {
        Yenile();
    }

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
        _goruntu = null;
        BackColor = Tema.Renkler.Zemin;
        Sayfa.Boya();
        RenkleriUygula();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _olaylar.Degisti -= VeriDegisti;
            Tema.Degisti -= TemaDegisti;
        }
        base.Dispose(disposing);
    }
}
