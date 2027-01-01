using System.Runtime.InteropServices;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>
/// Pencerenin o anki görüntüsünün kopyası. Menü ve soru pencereleri bunu arkalarına basar; böylece köşeleri yumuşak,
/// gölgeleri gerçek olur. WinForms'ta üst üste duran bileşenler birbirini saydam gösteremez.
/// </summary>
internal sealed class PencereGoruntusu : IDisposable
{
    private readonly IntPtr _resim;
    private readonly Size _boyut;

    /// <param name="alan">Pencerenin iç alanına göre kopyalanacak yer.</param>
    /// <param name="karartma">0 ile 255 arası; üstünde açılan soru öne çıksın diye.</param>
    public PencereGoruntusu(Form pencere, Rectangle alan, byte karartma = 0)
    {
        _boyut = alan.Size;
        _resim = Gdi.ResimAc(alan.Width, alan.Height, out _);
        var eski = Gdi.SelectObject(Gdi.Bellek, _resim);
        if (SystemInformation.VirtualScreen.Contains(pencere.RectangleToScreen(pencere.ClientRectangle)))
        {
            var kaynak = Gdi.GetDC(pencere.Handle);
            Gdi.BitBlt(Gdi.Bellek, 0, 0, alan.Width, alan.Height, kaynak, alan.X, alan.Y, Gdi.OlduguGibi);
            Gdi.ReleaseDC(pencere.Handle, kaynak);
        }
        else
        {
            // Ekranın dışına taşan yer bu yolla boş gelir. Windows'tan pencerenin kendi tuttuğu görüntüsü bütünüyle istenir, sonra kesilir.
            var tam = Gdi.ResimAc(pencere.ClientSize.Width, pencere.ClientSize.Height, out _);
            var yardimci = Gdi.CreateCompatibleDC(IntPtr.Zero);
            var eskiTam = Gdi.SelectObject(yardimci, tam);
            Gdi.PrintWindow(pencere.Handle, yardimci, Gdi.IcAlaninGercegi);
            Gdi.BitBlt(Gdi.Bellek, 0, 0, alan.Width, alan.Height, yardimci, alan.X, alan.Y, Gdi.OlduguGibi);
            Gdi.SelectObject(yardimci, eskiTam);
            Gdi.DeleteDC(yardimci);
            Gdi.DeleteObject(tam);
        }
        Gdi.SelectObject(Gdi.Bellek, eski);
        if (karartma > 0) Karart(karartma);
    }

    public void Bas(Graphics g, Rectangle kirpma)
    {
        var yer = Rectangle.Intersect(kirpma, new Rectangle(Point.Empty, _boyut));
        if (yer.Width <= 0 || yer.Height <= 0) return;
        var kayma = Gdi.Kayma(g);
        var hedef = g.GetHdc();
        var eski = Gdi.SelectObject(Gdi.Bellek, _resim);
        Gdi.BitBlt(hedef, yer.X + kayma.X, yer.Y + kayma.Y, yer.Width, yer.Height, Gdi.Bellek, yer.X, yer.Y, Gdi.OlduguGibi);
        Gdi.SelectObject(Gdi.Bellek, eski);
        g.ReleaseHdc(hedef);
    }

    /// <summary>Kopyayı alındığı yere, bileşenlerin üstünden geri basar; kapanan menünün altı bir anda eski haline döner.</summary>
    public void GeriBas(Form pencere, Point yer)
    {
        var hedef = Gdi.GetDCEx(pencere.Handle, IntPtr.Zero, Gdi.AltBilesenlerDahil);
        var eski = Gdi.SelectObject(Gdi.Bellek, _resim);
        Gdi.BitBlt(hedef, yer.X, yer.Y, _boyut.Width, _boyut.Height, Gdi.Bellek, 0, 0, Gdi.OlduguGibi);
        Gdi.SelectObject(Gdi.Bellek, eski);
        Gdi.ReleaseDC(pencere.Handle, hedef);
    }

    private void Karart(byte oran)
    {
        // Tek siyah piksel bütün alana yayılarak istenen oranda bindirilir.
        var siyah = Gdi.ResimAc(1, 1, out var piksel);
        Marshal.WriteInt32(piksel, unchecked((int)0xFF000000));
        var yardimci = Gdi.CreateCompatibleDC(IntPtr.Zero);
        var (eskiHedef, eskiSiyah) = (Gdi.SelectObject(Gdi.Bellek, _resim), Gdi.SelectObject(yardimci, siyah));
        Gdi.GdiAlphaBlend(Gdi.Bellek, 0, 0, _boyut.Width, _boyut.Height, yardimci, 0, 0, 1, 1, oran << 16);
        Gdi.SelectObject(Gdi.Bellek, eskiHedef);
        Gdi.SelectObject(yardimci, eskiSiyah);
        Gdi.DeleteDC(yardimci);
        Gdi.DeleteObject(siyah);
    }

    public void Dispose() => Gdi.DeleteObject(_resim);
}
