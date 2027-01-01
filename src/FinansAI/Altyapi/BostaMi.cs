using System.Runtime.InteropServices;

namespace FinansAI.Altyapi;

/// <summary>Kullanıcı bir şeyle uğraşmıyor mu: fareye, klavyeye dokunmuyor ve açık bir soru penceresi yok.</summary>
internal static class BostaMi
{
    public static bool Suredir(TimeSpan sure)
    {
        var bilgi = new SonGirdi { Boyut = 8 };
        if (Control.MouseButtons != MouseButtons.None || Application.OpenForms.Cast<Form>().Any(f => f is { Modal: true, Visible: true } and not Giris.FrmGiris) || !GetLastInputInfo(ref bilgi)) return false;
        return unchecked((uint)Environment.TickCount - bilgi.An) >= sure.TotalMilliseconds;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SonGirdi
    {
        public uint Boyut;
        public uint An;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref SonGirdi bilgi);
}
