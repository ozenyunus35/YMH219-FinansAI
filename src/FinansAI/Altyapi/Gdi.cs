using System.Runtime.InteropServices;

namespace FinansAI.Altyapi;

/// <summary>Windows'un hızlı resim kopyalama işlevleri. Ekrana hazır görüntü basmak, GDI+ ile yeniden çizmekten kat kat hızlıdır.</summary>
internal static class Gdi
{
    // COLORONCOLOR, SRCCOPY ve piksel başına saydamlık (AC_SRC_OVER, 255, AC_SRC_ALPHA).
    public const int RenkleriKoru = 3;
    public const int OlduguGibi = 0xCC0020;
    public const int SaydamlikPikselde = 0x01FF0000;
    /// <summary>PW_CLIENTONLY ve PW_RENDERFULLCONTENT.</summary>
    public const uint IcAlaninGercegi = 3;
    /// <summary>DCX_CACHE: alt bileşenlerin kapladığı yere de yazılır ve oradan da okunur.</summary>
    public const int AltBilesenlerDahil = 2;

    /// <summary>Resimleri hedefe taşırken seçildikleri ortak çizim yüzeyi. Yalnızca arayüz iş parçacığı kullanır.</summary>
    public static readonly IntPtr Bellek = CreateCompatibleDC(IntPtr.Zero);

    /// <summary>Üstten alta dizili, 32 bitlik boş resim.</summary>
    public static IntPtr ResimAc(int en, int boy, out IntPtr pikseller)
    {
        var bilgi = new BitmapBasligi { Boyut = 40, En = en, Boy = -boy, Duzlem = 1, Bit = 32 };
        var resim = CreateDIBSection(IntPtr.Zero, ref bilgi, 0, out pikseller, IntPtr.Zero, 0);
        return resim != IntPtr.Zero ? resim : throw new InvalidOperationException("Görüntü için bellek ayrılamadı.");
    }

    /// <summary>Graphics nesnesinin kaydırması; GDI bunu bilmez, elle eklenir.</summary>
    public static Point Kayma(Graphics g) => new((int)MathF.Round(g.TransformElements.M31), (int)MathF.Round(g.TransformElements.M32));

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapBasligi
    {
        public int Boyut, En, Boy;
        public short Duzlem, Bit;
        public int Sikistirma, ResimBoyutu, YatayCozunurluk, DikeyCozunurluk, Kullanilan, Onemli;
    }

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapBasligi bilgi, uint tur, out IntPtr bellek, IntPtr dosya, uint konum);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr dc, IntPtr nesne);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr nesne);

    [DllImport("gdi32.dll")]
    public static extern int SetStretchBltMode(IntPtr dc, int kip);

    [DllImport("gdi32.dll")]
    public static extern bool BitBlt(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int islem);

    [DllImport("gdi32.dll")]
    public static extern bool StretchBlt(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int ken, int kboy, int islem);

    [DllImport("gdi32.dll")]
    public static extern bool GdiAlphaBlend(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int ken, int kboy, int karisim);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr pencere, IntPtr dc, uint kip);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr pencere);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDCEx(IntPtr pencere, IntPtr bolge, int kip);

    [DllImport("gdi32.dll")]
    public static extern bool GdiFlush();

    /// <summary>Pencerede ve alt bileşenlerinde bekleyen çizimleri hemen bitirir.</summary>
    public static void BekleyeniCiz(Control pencere) => RedrawWindow(pencere.Handle, IntPtr.Zero, IntPtr.Zero, 0x180);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr pencere, IntPtr alan, IntPtr bolge, uint kip);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr pencere, IntPtr dc);
}
