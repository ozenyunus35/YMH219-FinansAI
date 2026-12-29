using DevExpress.LookAndFeel;

namespace FinansAI.Altyapi;

public enum TemaTuru
{
    Koyu = 0,
    Acik = 1
}

/// <summary>Uygulamanın renkleri. DevExpress teması ile elle çizilen bölümler aynı paleti kullanır.</summary>
public sealed record Palet
{
    /// <summary>Panellerin arkasındaki alan.</summary>
    public required Color Zemin { get; init; }
    public required Color Yuzey { get; init; }

    /// <summary>Tablo başlığı ve toplam satırı.</summary>
    public required Color BaslikYuzeyi { get; init; }
    public required Color Secili { get; init; }
    public required Color Kenar { get; init; }
    public required Color InceKenar { get; init; }
    public required Color Metin { get; init; }
    public required Color SolukMetin { get; init; }

    /// <summary>Üst çubuk ve ana düğmeler.</summary>
    public required Color UstCubuk { get; init; }
    public required Color AnaDugme { get; init; }
    public required Color Vurgu { get; init; }
    public Color Altin { get; } = Color.FromArgb(0xB9, 0x82, 0x2A);

    /// <summary>Grafiklerde gelir ve gider. Renk körlüğü denetiminden geçirilmiş bir çifttir.</summary>
    public required Color Gelir { get; init; }
    public required Color Gider { get; init; }

    public required Color Iyi { get; init; }
    public required Color Hata { get; init; }
    public required Color Uyari { get; init; }
}

public static class Tema
{
    private static readonly Palet _acik = new()
    {
        Zemin = Kod(0xEEF1F5), Yuzey = Color.White, BaslikYuzeyi = Kod(0xF6F8FA), Secili = Kod(0xE9EFF8),
        Kenar = Kod(0xD5DBE4), InceKenar = Kod(0xE6EAF0), Metin = Kod(0x14202F), SolukMetin = Kod(0x56657A),
        UstCubuk = Kod(0x0E2340), AnaDugme = Kod(0x0E2340), Vurgu = Kod(0x2459A3), Gelir = Kod(0x2459A3), Gider = Kod(0xB9822A),
        Iyi = Kod(0x1B7A4B), Hata = Kod(0xB3261E), Uyari = Kod(0x8F5B00)
    };

    private static readonly Palet _koyu = new()
    {
        Zemin = Kod(0x0C131E), Yuzey = Kod(0x141D2B), BaslikYuzeyi = Kod(0x192434), Secili = Kod(0x1D2B40),
        Kenar = Kod(0x2A374A), InceKenar = Kod(0x1F2A3A), Metin = Kod(0xE6EBF2), SolukMetin = Kod(0x93A1B5),
        UstCubuk = Kod(0x0A1524), AnaDugme = Kod(0x2459A3), Vurgu = Kod(0x7FAEE8), Gelir = Kod(0x4F86CF), Gider = Kod(0xBD8B36),
        Iyi = Kod(0x5CC08D), Hata = Kod(0xF08A80), Uyari = Kod(0xE0B04D)
    };

    public static TemaTuru Aktif { get; private set; } = TemaTuru.Acik;
    public static Palet Renkler => Aktif == TemaTuru.Koyu ? _koyu : _acik;

    /// <summary>Tema değişince elle renklendirilen bölümler kendini yeniler.</summary>
    public static event EventHandler? Degisti;

    public static void Uygula(TemaTuru tema)
    {
        Aktif = tema;
        UserLookAndFeel.Default.SetSkinStyle(tema == TemaTuru.Koyu ? SkinStyle.Office2019Black : SkinStyle.Office2019White);
        Degisti?.Invoke(null, EventArgs.Empty);
    }

    public static void Degistir() => Uygula(Aktif == TemaTuru.Koyu ? TemaTuru.Acik : TemaTuru.Koyu);

    private static Color Kod(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
}
