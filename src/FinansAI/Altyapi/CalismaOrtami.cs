using System.Runtime.InteropServices;

namespace FinansAI.Altyapi;

/// <summary>Programın gerçek Windows'ta mı, yoksa Mac'te Wine üzerinde mi çalıştığı.</summary>
public static class CalismaOrtami
{
    /// <summary>Wine kendini ntdll içindeki bu işlevle belli eder; Windows'ta böyle bir işlev yoktur.</summary>
    public static bool Wine { get; } = NativeLibrary.TryLoad("ntdll.dll", out var ntdll) && NativeLibrary.TryGetExport(ntdll, "wine_get_version", out _);
}
