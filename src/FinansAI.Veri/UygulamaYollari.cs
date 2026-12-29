namespace FinansAI.Veri;

/// <summary>Uygulamanın dosyalarının bilgisayardaki yeri.</summary>
public sealed class UygulamaYollari
{
    public UygulamaYollari(string klasor)
    {
        Klasor = klasor;
        Directory.CreateDirectory(klasor);
    }

    public string Klasor { get; }
    public string Veritabani => Path.Combine(Klasor, "finansai.db");
    public string Anahtar => Path.Combine(Klasor, "finansai.anahtar");

    /// <summary>Windows'ta %LOCALAPPDATA%\FinansAI.</summary>
    public static UygulamaYollari Varsayilan() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinansAI"));
}
