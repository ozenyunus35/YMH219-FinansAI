namespace FinansAI.Altyapi;

/// <summary>Pencerelerin sol üstünde ve görev çubuğunda görünen simge.</summary>
internal static class UygulamaSimgesi
{
    private static Icon? _simge;

    public static Icon Al()
    {
        if (_simge is not null) return _simge;
        using var akis = Akis();
        return _simge = new Icon(akis);
    }

    /// <summary>İstenen boyuta en yakın sürümün resmi.</summary>
    public static Bitmap Resim(int boyut)
    {
        using var akis = Akis();
        using var simge = new Icon(akis, 256, 256);
        using var resim = simge.ToBitmap();
        return new Bitmap(resim, new Size(boyut, boyut));
    }

    private static Stream Akis() => typeof(UygulamaSimgesi).Assembly.GetManifestResourceStream("gorsel.ikon")!;
}
