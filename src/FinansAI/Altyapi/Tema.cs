using DevExpress.LookAndFeel;
using DevExpress.Skins;

namespace FinansAI.Altyapi;

public enum TemaTuru
{
    Koyu = 0,
    Acik = 1
}

/// <summary>Uygulamanın renkleri. DevExpress teması ile elle çizilen bölümler aynı paleti kullanır.</summary>
public sealed record Palet(Color Zemin, Color Yuzey, Color Kenar, Color Metin, Color SolukMetin, Color Vurgu, Color Hata, Color Uyari);

public static class Tema
{
    private static readonly Palet _koyu = new(
        Zemin: Color.FromArgb(15, 20, 28), Yuzey: Color.FromArgb(24, 31, 42), Kenar: Color.FromArgb(44, 54, 70),
        Metin: Color.FromArgb(236, 240, 246), SolukMetin: Color.FromArgb(148, 160, 178), Vurgu: Color.FromArgb(16, 185, 129),
        Hata: Color.FromArgb(248, 113, 113), Uyari: Color.FromArgb(251, 191, 36));

    private static readonly Palet _acik = new(
        Zemin: Color.FromArgb(248, 250, 252), Yuzey: Color.White, Kenar: Color.FromArgb(222, 228, 236),
        Metin: Color.FromArgb(17, 24, 39), SolukMetin: Color.FromArgb(91, 102, 120), Vurgu: Color.FromArgb(5, 150, 105),
        Hata: Color.FromArgb(200, 38, 38), Uyari: Color.FromArgb(180, 83, 9));

    public static TemaTuru Aktif { get; private set; }
    public static Palet Renkler => Aktif == TemaTuru.Koyu ? _koyu : _acik;

    /// <summary>Tema değişince elle renklendirilen bölümler kendini yeniler.</summary>
    public static event EventHandler? Degisti;

    public static void Uygula(TemaTuru tema)
    {
        Aktif = tema;
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI,
            tema == TemaTuru.Koyu ? SkinSvgPalette.WXI.Darkness : SkinSvgPalette.WXI.Default);
        Degisti?.Invoke(null, EventArgs.Empty);
    }

    public static void Degistir() => Uygula(Aktif == TemaTuru.Koyu ? TemaTuru.Acik : TemaTuru.Koyu);
}
