using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Bir sayfanın son görüntüsü. Sayfa yeniden açılınca önce bu basılır, bileşenler altında kendini çizer; kullanıcı sayfanın
/// parça parça dolduğunu görmez. Yan yana aynı renkteki noktalar ve üst üste aynı satırlar bir kez saklandığı için
/// yirmi megabaytlık görüntü bir iki megabayta iner.
/// </summary>
internal sealed class SayfaGoruntusu
{
    /// <summary>Bundan kısa renk tekrarları ayrıca yazılmaz, noktalar olduğu gibi saklanır.</summary>
    private const int EnKisaTekrar = 6;
    private const int TekrarIsareti = int.MinValue;
    private const int Serit = 96;

    private readonly int[] _veri;
    private readonly Size _boyut;

    private SayfaGoruntusu(int[] veri, Size boyut) => (_veri, _boyut) = (veri, boyut);

    /// <summary>Pencerede o an görünen sayfayı kopyalar. Sıkıştırma arkada yapılır; kopyalama iki üç milisaniye sürer.</summary>
    /// <returns>Sayfa bütünüyle ekranda değilse null; Windows ekranın dışında kalan yeri boyamaz.</returns>
    public static Task<SayfaGoruntusu>? Kopyala(Control sayfa)
    {
        var boyut = sayfa.Size;
        if (boyut.Width <= 0 || boyut.Height <= 0 || !SystemInformation.VirtualScreen.Contains(sayfa.RectangleToScreen(sayfa.ClientRectangle))) return null;
        var resim = Gdi.ResimAc(boyut.Width, boyut.Height, out var pikseller);
        var eski = Gdi.SelectObject(Gdi.Bellek, resim);
        var kaynak = Gdi.GetDCEx(sayfa.Handle, IntPtr.Zero, Gdi.AltBilesenlerDahil);
        Gdi.BitBlt(Gdi.Bellek, 0, 0, boyut.Width, boyut.Height, kaynak, 0, 0, Gdi.OlduguGibi);
        Gdi.ReleaseDC(sayfa.Handle, kaynak);
        Gdi.SelectObject(Gdi.Bellek, eski);
        Gdi.GdiFlush();
        return Task.Run(() =>
        {
            try { return Sikistir(pikseller, boyut); }
            finally { Gdi.DeleteObject(resim); }
        });
    }

    /// <summary>Arkada hazırlanırken resme çizilen sayfanın görüntüsü. Resmi işi bitince kendisi siler.</summary>
    public static Task<SayfaGoruntusu> Al(Bitmap resim) => Task.Run(() =>
    {
        using (resim)
        {
            var bilgi = resim.LockBits(new Rectangle(Point.Empty, resim.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { return Sikistir(bilgi.Scan0, resim.Size); }
            finally { resim.UnlockBits(bilgi); }
        }
    });

    /// <summary>Görüntüyü sayfanın üstüne basar. Sayfanın boyu değiştiyse bir şey yapmaz.</summary>
    public bool Bas(Control sayfa)
    {
        if (sayfa.Size != _boyut) return false;
        var resim = Gdi.ResimAc(_boyut.Width, Serit, out var pikseller);
        var eski = Gdi.SelectObject(Gdi.Bellek, resim);
        var hedef = Gdi.GetDCEx(sayfa.Handle, IntPtr.Zero, Gdi.AltBilesenlerDahil);
        var okunan = 0;
        var onceki = Span<int>.Empty;
        for (var ust = 0; ust < _boyut.Height; ust += Serit)
        {
            var boy = Math.Min(Serit, _boyut.Height - ust);
            for (var y = 0; y < boy; y++)
            {
                var satir = Noktalar(pikseller + y * _boyut.Width * 4, _boyut.Width);
                okunan = SatirAc(okunan, satir, onceki);
                onceki = satir;
            }
            Gdi.GdiFlush();
            Gdi.BitBlt(hedef, 0, ust, _boyut.Width, boy, Gdi.Bellek, 0, 0, Gdi.OlduguGibi);
        }
        Gdi.ReleaseDC(sayfa.Handle, hedef);
        Gdi.SelectObject(Gdi.Bellek, eski);
        Gdi.DeleteObject(resim);
        return true;
    }

    /// <summary>İki görüntüde farklı olan noktaların oranı. Testler, saklanan görüntünün sayfanın gerçeğiyle aynı olduğunu bununla denetler.</summary>
    internal double Fark(SayfaGoruntusu diger)
    {
        if (diger._boyut != _boyut) return 1;
        int[] a = new int[_boyut.Width], b = new int[_boyut.Width];
        var (ka, kb, farkli) = (0, 0, 0L);
        for (var y = 0; y < _boyut.Height; y++)
        {
            (ka, kb) = (SatirAc(ka, a, a), diger.SatirAc(kb, b, b));
            for (var x = 0; x < a.Length; x++)
                if (Uzak(a[x] >> 16, b[x] >> 16) || Uzak(a[x] >> 8, b[x] >> 8) || Uzak(a[x], b[x])) farkli++;
        }
        return farkli / (double)((long)_boyut.Width * _boyut.Height);

        static bool Uzak(int a, int b) => Math.Abs((a & 255) - (b & 255)) > 24;
    }

    // Her satır: 0 ise bir öncekinin aynısı. Değilse satır dolana kadar "uzunluk + renk" (tekrar) ya da "uzunluk + noktalar".
    private static SayfaGoruntusu Sikistir(IntPtr pikseller, Size boyut)
    {
        var veri = new List<int>(boyut.Width * 64);
        var onceki = Span<int>.Empty;
        for (var y = 0; y < boyut.Height; y++)
        {
            var satir = Noktalar(pikseller + y * boyut.Width * 4, boyut.Width);
            if (y > 0 && satir.SequenceEqual(onceki)) veri.Add(0);
            else SatirYaz(veri, satir);
            onceki = satir;
        }
        return new SayfaGoruntusu([.. veri], boyut);
    }

    private static void SatirYaz(List<int> veri, ReadOnlySpan<int> satir)
    {
        var (bas, i) = (0, 0);
        while (i < satir.Length)
        {
            var tekrar = satir[i..].IndexOfAnyExcept(satir[i]);
            if (tekrar < 0) tekrar = satir.Length - i;
            if (tekrar >= EnKisaTekrar)
            {
                OlduguGibi(satir[bas..i]);
                veri.Add(tekrar | TekrarIsareti);
                veri.Add(satir[i]);
                bas = i + tekrar;
            }
            i += tekrar;
        }
        OlduguGibi(satir[bas..]);

        void OlduguGibi(ReadOnlySpan<int> noktalar)
        {
            if (noktalar.IsEmpty) return;
            veri.Add(noktalar.Length);
            veri.AddRange(noktalar);
        }
    }

    private int SatirAc(int okunan, Span<int> satir, ReadOnlySpan<int> onceki)
    {
        if (_veri[okunan] == 0)
        {
            onceki.CopyTo(satir);
            return okunan + 1;
        }
        for (var x = 0; x < satir.Length;)
        {
            var uzunluk = _veri[okunan++];
            if (uzunluk < 0)
            {
                uzunluk &= int.MaxValue;
                satir.Slice(x, uzunluk).Fill(_veri[okunan++]);
            }
            else
            {
                _veri.AsSpan(okunan, uzunluk).CopyTo(satir[x..]);
                okunan += uzunluk;
            }
            x += uzunluk;
        }
        return okunan;
    }

    private static unsafe Span<int> Noktalar(IntPtr yer, int adet) => new((void*)yer, adet);
}
