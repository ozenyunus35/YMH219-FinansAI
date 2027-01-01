using FinansAI.Bilesenler;
using FinansAI.Core.Servisler;
using FinansAI.Moduller;
using Microsoft.Extensions.DependencyInjection;

namespace FinansAI.Altyapi;

/// <summary>
/// Kullanıcı giriş ekranına bakarken grafiği, tabloyu ve bütün sayfaları görünmez olarak bir kez kurup çizer, sonra siler.
/// Kitaplıkların ilk kullanımdaki yavaşlığı burada geçer; girişten sonra hem Özet hem öbür sayfalar beklemeden açılır.
/// Sayfalara veri yüklenmez, oturum gerekmez.
/// </summary>
internal static class Isinma
{
    private static readonly TimeSpan _bosSayilanSure = TimeSpan.FromMilliseconds(400);
    private static bool _yapildi;

    public static async Task BaslatAsync(Form pencere, IServiceProvider kap)
    {
        if (_yapildi) return;
        _yapildi = true;
        // Önce giriş ekranı bütünüyle çizilsin.
        await Task.Delay(200);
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
            },
            // En sık açılanlar ve ilk seferi en ağır olanlar önce.
            .. new[] { typeof(OzetSayfasi), typeof(IslemlerSayfasi), typeof(NakitAkisiSayfasi), typeof(RaporlarSayfasi) }.Concat(Sayfalar.Tumu.Select(s => s.Tur)).Distinct()
                .Select(tur => (Func<Control>)(() => (Control)ActivatorUtilities.CreateInstance(kap, tur)))
        ];
        foreach (var kur in bilesenler)
        {
            do await Task.Delay(40);
            while (!pencere.IsDisposed && !BostaMi.Suredir(_bosSayilanSure));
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
        var boyut = bilesen is Modul ? new Size(1100, 700) : new Size(320, 200);
        bilesen.Size = boyut;
        bilesen.CreateControl();
        using var resim = new Bitmap(boyut.Width, boyut.Height);
        bilesen.DrawToBitmap(resim, new Rectangle(Point.Empty, boyut));
    }
}
