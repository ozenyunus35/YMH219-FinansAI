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

    /// <summary>Sayfa öne gelince çağrılır; veri değişmediyse yeniden yüklemez.</summary>
    public void OneGel()
    {
        if (_bayat) Yenile();
    }

    /// <summary>Üst menüdeki aramadan ya da başka bir sayfadan gelen istek (örneğin "yeni işlem").</summary>
    public virtual void Istek(string ad) { }

    protected void Yenile() => Guvenli.Calistir(this, async () =>
    {
        if (_yukleniyor)
        {
            // Süzgeç yükleme sürerken değiştiyse istek kaybolmasın; biten yükleme yenisini başlatır.
            _bayat = true;
            return;
        }
        _yukleniyor = true;
        _bayat = false;
        try
        {
            await YukleAsync();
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
        // Yükleme sürerken yeni bir değişiklik geldiyse bir kez daha yüklenir.
        if (_bayat && Visible && !IsDisposed) Yenile();
    });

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
        _bayat = true;
        if (Visible && IsHandleCreated) Yenile();
    }

    private void TemaDegisti(object? gonderen, EventArgs e)
    {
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
