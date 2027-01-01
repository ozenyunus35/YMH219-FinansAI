using System.Diagnostics;
using FinansAI.Bilesenler;

namespace FinansAI.Altyapi;

/// <summary>
/// Dosya açma ve kaydetme penceresi. Windows'ta Windows'un, Mac'te macOS'un kendi penceresi açılır; ikincisini paketteki
/// küçük yardımcı yapar (kurulum/mac-dosya.swift), çünkü Wine'ın hazır penceresi eski ve Mac klasörlerini göstermez.
/// </summary>
internal static class DosyaSecici
{
    private static readonly string? _yardimci = Environment.GetEnvironmentVariable("FINANSAI_DOSYA"), _gecici = Environment.GetEnvironmentVariable("FINANSAI_GECICI");

    private static bool Mac => CalismaOrtami.Wine && _yardimci is not null && _gecici is not null && File.Exists(MacYolu.Wine(_yardimci));

    /// <returns>Seçilen dosya; vazgeçildiyse null.</returns>
    public static string? Ac(Form? sahip, string baslik, string tur, IEnumerable<string> uzantilar)
    {
        if (Mac) return MacPenceresi(sahip, baslik, ["ac", baslik, "", .. uzantilar.Select(u => u.TrimStart('.'))]);
        using var sec = new OpenFileDialog { Title = baslik, Filter = $"{tur}|{string.Join(";", uzantilar.Select(u => "*" + u))}" };
        return sec.ShowDialog(sahip) == DialogResult.OK ? sec.FileName : null;
    }

    public static string? Kaydet(Form? sahip, string baslik, string tur, string uzanti, string onerilenAd)
    {
        if (Mac) return MacPenceresi(sahip, baslik, ["kaydet", baslik, onerilenAd, uzanti.TrimStart('.')]);
        using var kaydet = new SaveFileDialog { Title = baslik, Filter = $"{tur}|*{uzanti}", FileName = onerilenAd };
        return kaydet.ShowDialog(sahip) == DialogResult.OK ? kaydet.FileName : null;
    }

    /// <summary>Mac'te belgeyi Önizleme'de açar; yazdırma oradan yapılır. Başka sistemde false döner.</summary>
    public static bool OnizlemedeAc(Action<string> yaz)
    {
        if (!Mac) return false;
        var yol = $"{_gecici!.TrimEnd('/')}/FinansAI-{Guid.NewGuid():N}.pdf";
        yaz(MacYolu.Wine(yol));
        Process.Start(new ProcessStartInfo(MacYolu.Wine(_yardimci!), ["goster", yol]) { UseShellExecute = false })?.Dispose();
        return true;
    }

    private static string? MacPenceresi(Form? sahip, string baslik, string[] istek)
    {
        var sonuc = $"{_gecici!.TrimEnd('/')}/finansai-dosya-{Guid.NewGuid():N}";
        Process.Start(new ProcessStartInfo(MacYolu.Wine(_yardimci!), [sonuc, .. istek]) { UseShellExecute = false })?.Dispose();
        using var bekleme = new DosyaBekleme(baslik, MacYolu.Wine(sonuc));
        return bekleme.ShowDialog(sahip) == DialogResult.OK && bekleme.Yol.Length > 0 ? MacYolu.Wine(bekleme.Yol) : null;
    }

    /// <summary>macOS penceresi açıkken programın arkası karanlık durur. Sonuç dosyası yazılınca kendiliğinden kapanır.</summary>
    private sealed class DosyaBekleme : Kaplama
    {
        private readonly System.Windows.Forms.Timer _bak = new() { Interval = 80, Enabled = true };

        public DosyaBekleme(string baslik, string sonuc) : base(baslik) => _bak.Tick += (_, _) =>
        {
            if (!File.Exists(sonuc)) return;
            _bak.Stop();
            Yol = File.ReadAllText(sonuc).Trim();
            File.Delete(sonuc);
            DialogResult = DialogResult.OK;
        };

        public string Yol { get; private set; } = "";

        protected override Size IcerikBoyutu() => new((int)(300 * Olcek), (int)(24 * Olcek));
        protected override void IcerigiYerlestir(Rectangle alan) { }
        protected override void IcerigiCiz(Graphics g) => Cizim.Metin(g, "Dosya penceresinde seçimini yap.", YaziTipi.Metin(14 * Olcek), Tema.Renkler.SolukMetin, IcerikAlani);

        protected override void Dispose(bool disposing)
        {
            if (disposing) _bak.Dispose();
            base.Dispose(disposing);
        }
    }
}

/// <summary>Mac dosya yolunun Wine içindeki karşılığı: Mac'in dosya sistemi orada Z: sürücüsüdür.</summary>
internal static class MacYolu
{
    public static string Wine(string macYolu) => "Z:" + macYolu.Replace('/', '\\');
}
