using System.Runtime.InteropServices;

namespace FinansAI.Altyapi;

/// <summary>
/// İçindeki işler sürerken pencerenin çizimini bekletir, sonunda hepsini bir kerede çizer.
/// Sayfa değişirken kartların tek tek belirmesini önler.
/// </summary>
internal sealed class TekSeferdeCiz : IDisposable
{
    private const int CizimiAcKapa = 0x000B;
    private const uint GecersizKil = 0x1, Sil = 0x4, Altlariyla = 0x80, Hemen = 0x100;

    private readonly Control? _kontrol;

    public TekSeferdeCiz(Control kontrol)
    {
        if (!kontrol.IsHandleCreated || !kontrol.Visible) return;
        _kontrol = kontrol;
        SendMessage(kontrol.Handle, CizimiAcKapa, 0, 0);
    }

    public void Dispose()
    {
        if (_kontrol is null || _kontrol.IsDisposed) return;
        SendMessage(_kontrol.Handle, CizimiAcKapa, 1, 0);
        RedrawWindow(_kontrol.Handle, 0, 0, GecersizKil | Sil | Altlariyla | Hemen);
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint pencere, int ileti, nint w, nint l);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(nint pencere, nint alan, nint bolge, uint bayraklar);
}
