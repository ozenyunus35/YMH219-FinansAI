using FinansAI.Bilesenler;
using FinansAI.Core.Servisler;

namespace FinansAI.Altyapi;

/// <summary>
/// Kullanıcı giriş ekranına bakarken, ana pencerenin ağır bileşenlerini (grafik ve tablo) küçük ve görünmez olarak bir kez çizer.
/// Kitaplıkların ilk kullanımdaki yavaşlığı burada geçer; girişten sonra Özet beklemeden açılır.
/// </summary>
internal static class Isinma
{
    private static readonly TimeSpan _bosSayilanSure = TimeSpan.FromMilliseconds(700);
    private static bool _yapildi;

    public static async Task BaslatAsync(Form pencere)
    {
        if (_yapildi) return;
        _yapildi = true;
        // Önce giriş ekranı bütünüyle çizilsin.
        await Task.Delay(500);
        var ay = new DateOnly(2026, 1, 1);
        Func<Control>[] bilesenler =
        [
            () =>
            {
                var grafik = Grafikler.Olustur("isinmaEgri");
                Grafikler.Egri(grafik, [(ay, 1), (ay.AddMonths(1), 2)]);
                return grafik;
            },
            () =>
            {
                var grafik = Grafikler.Olustur("isinmaSutun");
                Grafikler.GelirGider(grafik, [new AySonucu(ay, 2, 1), new AySonucu(ay.AddMonths(1), 1, 2)]);
                return grafik;
            },
            () =>
            {
                var (izgara, gorunum) = Izgara.Olustur("isinmaTablo");
                gorunum.Sutun("Key", "Ad", 80);
                izgara.DataSource = new List<KeyValuePair<string, int>> { new("Deneme", 1) };
                return izgara;
            }
        ];
        foreach (var kur in bilesenler)
        {
            while (!pencere.IsDisposed && !BostaMi.Suredir(_bosSayilanSure)) await Task.Delay(150);
            if (pencere.IsDisposed) return;
            try
            {
                Ciz(kur);
            }
            catch (Exception hata)
            {
                // Isınma yalnızca hız içindir; olmazsa bileşen ilk kullanımda yüklenir.
                HataGunlugu.Yaz(hata);
                return;
            }
        }
    }

    private static void Ciz(Func<Control> kur)
    {
        using var bilesen = kur();
        bilesen.Dock = DockStyle.None;
        bilesen.Size = new Size(320, 200);
        bilesen.CreateControl();
        using var resim = new Bitmap(320, 200);
        bilesen.DrawToBitmap(resim, new Rectangle(0, 0, 320, 200));
    }
}
