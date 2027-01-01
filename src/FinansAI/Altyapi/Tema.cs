using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils.Svg;

namespace FinansAI.Altyapi;

public enum TemaTuru
{
    Koyu = 0,
    Acik = 1
}

/// <summary>
/// Uygulamanın renkleri: siyah-beyaz zemin, krom düğmeler. Yeşil, sarı ve kırmızı yalnızca durum
/// anlatmak için kullanılır. DevExpress teması ile elle çizilen bölümler aynı paleti paylaşır.
/// </summary>
public sealed record Palet
{
    /// <summary>Kartların arkasındaki alan.</summary>
    public required Color Zemin { get; init; }

    /// <summary>Kart yüzeyi yukarıdan aşağı bu iki renk arasında geçer.</summary>
    public required Color KartUst { get; init; }
    public required Color KartAlt { get; init; }

    /// <summary>Kartların üst kenarındaki ince ışık.</summary>
    public required Color KenarIsigi { get; init; }

    /// <summary>İnce ayraçlar ve kart kenarı.</summary>
    public required Color Kenar { get; init; }

    /// <summary>Düğme ve giriş kutusu kenarı.</summary>
    public required Color GucluKenar { get; init; }
    public required Color Girdi { get; init; }

    public required Color Metin { get; init; }
    public required Color SolukMetin { get; init; }
    public required Color SilikMetin { get; init; }

    /// <summary>Menüde ve seçim çubuklarında açık olan bölüm.</summary>
    public required Color SeciliUst { get; init; }
    public required Color SeciliAlt { get; init; }
    public Color SeciliMetin { get; } = Color.White;

    /// <summary>Üzerine gelinen ya da seçilen satır.</summary>
    public required Color SatirSecili { get; init; }

    /// <summary>Ana (krom) düğme.</summary>
    public required Color AnaUst { get; init; }
    public required Color AnaAlt { get; init; }
    public required Color AnaMetin { get; init; }

    /// <summary>Grafiklerde öne çıkan seri ve ona eşlik eden gri.</summary>
    public required Color VurguUst { get; init; }
    public required Color VurguAlt { get; init; }
    public required Color Gri { get; init; }

    /// <summary>İlerleme çubuklarının boş kısmı.</summary>
    public required Color Iz { get; init; }

    public required Color Iyi { get; init; }
    public required Color Uyari { get; init; }
    public required Color Hata { get; init; }
}

public static class Tema
{
    private static readonly Palet _koyu = new()
    {
        Zemin = Kod(0x050506), KartUst = Kod(0x121317), KartAlt = Kod(0x0A0B0D), KenarIsigi = Kod(0xFFFFFF, 14),
        Kenar = Kod(0xFFFFFF, 20), GucluKenar = Kod(0x2C2F37), Girdi = Kod(0x0C0D10),
        Metin = Kod(0xF3F4F6), SolukMetin = Kod(0xA0A4AE), SilikMetin = Kod(0x80858F),
        SeciliUst = Kod(0x2B2E36), SeciliAlt = Kod(0x1A1C21), SatirSecili = Kod(0xFFFFFF, 16),
        AnaUst = Kod(0xFFFFFF), AnaAlt = Kod(0xD5D8DE), AnaMetin = Kod(0x08090B),
        VurguUst = Kod(0xFFFFFF), VurguAlt = Kod(0xB9BEC8), Gri = Kod(0x676E7C), Iz = Kod(0x1D1F25),
        Iyi = Kod(0x6FCF97), Uyari = Kod(0xF2C94C), Hata = Kod(0xFF7B7B)
    };

    private static readonly Palet _acik = new()
    {
        Zemin = Kod(0xF3F4F6), KartUst = Kod(0xFFFFFF), KartAlt = Kod(0xFCFCFD), KenarIsigi = Kod(0xFFFFFF),
        Kenar = Kod(0x0B0C0E, 22), GucluKenar = Kod(0xB4B9C2), Girdi = Kod(0xFFFFFF),
        Metin = Kod(0x0D0E11), SolukMetin = Kod(0x5A5F6A), SilikMetin = Kod(0x6A6F7A),
        SeciliUst = Kod(0x2B2E36), SeciliAlt = Kod(0x0E0F12), SatirSecili = Kod(0x0B0C0E, 13),
        AnaUst = Kod(0x2F323A), AnaAlt = Kod(0x0B0C0E), AnaMetin = Kod(0xFFFFFF),
        VurguUst = Kod(0x2B2E36), VurguAlt = Kod(0x0B0C0E), Gri = Kod(0x959BA7), Iz = Kod(0xE6E8EC),
        Iyi = Kod(0x157A43), Uyari = Kod(0x8A6100), Hata = Kod(0xC22F2F)
    };

    /// <summary>DevExpress bileşenlerinin iki tema için hazırlanmış renkleri ve bunların takıldığı ana palet.</summary>
    private static readonly Dictionary<TemaTuru, SvgPalette> _paletler = [];
    private static SvgPalette? _kok;

    public static TemaTuru Aktif { get; private set; } = TemaTuru.Koyu;
    public static Palet Renkler => Aktif == TemaTuru.Koyu ? _koyu : _acik;

    /// <summary>Tema değişince elle renklendirilen bölümler kendini yeniler.</summary>
    public static event EventHandler? Degisti;

    public static void Uygula(TemaTuru tema)
    {
        if (_paletler.Count == 0)
        {
            // Açık pencere yokken iki temanın paleti de hazırlanır; sonradan tema değişince DevExpress bileşenleri bir kez yenilenir.
            PaletiKur(tema == TemaTuru.Koyu ? TemaTuru.Acik : TemaTuru.Koyu);
            PaletiKur(tema);
        }
        else if (tema != Aktif)
        {
            Aktif = tema;
            _kok!.CustomPalette = _paletler[tema];
        }
        LookAndFeelHelper.ForceDefaultLookAndFeelChanged();
        Degisti?.Invoke(null, EventArgs.Empty);
    }

    public static void Degistir() => Uygula(Aktif == TemaTuru.Koyu ? TemaTuru.Acik : TemaTuru.Koyu);

    /// <summary>Hazır temanın mavi ve gri tonlarını uygulamanın siyah-krom tonlarına çevirir.</summary>
    private static void PaletiKur(TemaTuru tema)
    {
        Aktif = tema;
        UserLookAndFeel.Default.SetSkinStyle(tema == TemaTuru.Koyu ? SkinSvgPalette.WXI.Darkness : SkinSvgPalette.WXI.Default);
        _kok = CommonSkins.GetSkin(UserLookAndFeel.Default).SvgPalettes[Skin.DefaultSkinPaletteName];
        var ozel = new SvgPalette();
        foreach (var renk in _kok.Colors) ozel.Colors.Add(new SvgColor(renk.Name, Cevir(renk.Name, renk.Value)));
        _kok.CustomPalette = _paletler[tema] = ozel;
    }

    private static Color Cevir(string ad, Color renk)
    {
        var p = Renkler;
        switch (ad)
        {
            case "Red": return p.Hata;
            case "Green": return p.Iyi;
            case "Yellow": return p.Uyari;
        }
        if (renk.GetSaturation() > 0.3f && renk.GetBrightness() is > 0.15f and < 0.92f) return p.SolukMetin;

        // Gri tonlar aynı açıklıkta kalır, yalnızca koyu temada zemin bizim siyahımıza yaklaştırılır.
        var isik = renk.GetBrightness();
        if (Aktif == TemaTuru.Koyu) isik = Aradeger(isik, [(0, 0.02f), (0.13f, 0.045f), (0.2f, 0.07f), (0.3f, 0.16f), (0.55f, 0.5f), (1, 0.96f)]);
        var ton = (int)Math.Round(isik * 255);
        return Color.FromArgb(renk.A, ton, ton, Math.Min(255, ton + (Aktif == TemaTuru.Koyu ? 3 : 1)));
    }

    private static float Aradeger(float x, (float X, float Y)[] noktalar)
    {
        for (var i = 1; i < noktalar.Length; i++)
        {
            var (a, b) = (noktalar[i - 1], noktalar[i]);
            if (x <= b.X) return a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
        }
        return noktalar[^1].Y;
    }

    private static Color Kod(int rgb, int saydamlik = 255) => Color.FromArgb(saydamlik, Color.FromArgb(rgb));
}
