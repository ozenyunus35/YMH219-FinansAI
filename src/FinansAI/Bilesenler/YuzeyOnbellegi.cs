using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FinansAI.Bilesenler;

/// <summary>
/// Renk geçişli yuvarlak yüzeyleri bir kez çizip saklar. Kartların üstündeki her yazı ve düğme değiştikçe
/// arkadaki yüzey de yeniden istenir; saklanan görüntüyü basmak, geçişi yeniden hesaplamaktan elli kat hızlıdır.
/// </summary>
internal static class YuzeyOnbellegi
{
    /// <summary>Saklanan görüntülerin toplam sınırı: 12 milyon piksel, yaklaşık 48 MB.</summary>
    private const long EnCokPiksel = 12_000_000;

    private static readonly Dictionary<Anahtar, LinkedListNode<(Anahtar Anahtar, Bitmap Resim)>> _bul = [];
    private static readonly LinkedList<(Anahtar Anahtar, Bitmap Resim)> _sira = new();
    private static long _piksel;

    private readonly record struct Anahtar(RectangleF Yer, float Yaricap, int Ust, int Alt);

    public static void Doldur(Graphics g, RectangleF r, float yaricap, Color ust, Color alt)
    {
        var (x, y) = ((int)MathF.Floor(r.X), (int)MathF.Floor(r.Y));
        var resim = Al(new Anahtar(r with { X = r.X - x, Y = r.Y - y }, yaricap, ust.ToArgb(), alt.ToArgb()));
        var durum = (g.InterpolationMode, g.PixelOffsetMode);
        (g.InterpolationMode, g.PixelOffsetMode) = (InterpolationMode.NearestNeighbor, PixelOffsetMode.Half);
        g.DrawImage(resim, new Rectangle(x, y, resim.Width, resim.Height), 0, 0, resim.Width, resim.Height, GraphicsUnit.Pixel);
        (g.InterpolationMode, g.PixelOffsetMode) = durum;
    }

    private static Bitmap Al(Anahtar anahtar)
    {
        if (_bul.TryGetValue(anahtar, out var dugum))
        {
            _sira.Remove(dugum);
            _sira.AddFirst(dugum);
            return dugum.Value.Resim;
        }
        var resim = Ciz(anahtar);
        _bul[anahtar] = _sira.AddFirst((anahtar, resim));
        _piksel += (long)resim.Width * resim.Height;
        // En uzun süredir kullanılmayanlar atılır; az önce eklenen kendi başına sınırı aşsa da çizim bitene kadar durur.
        while (_piksel > EnCokPiksel && _sira.Count > 1)
        {
            var (eski, atilan) = _sira.Last!.Value;
            _sira.RemoveLast();
            _bul.Remove(eski);
            _piksel -= (long)atilan.Width * atilan.Height;
            atilan.Dispose();
        }
        return resim;
    }

    private static Bitmap Ciz(Anahtar a)
    {
        var resim = new Bitmap((int)MathF.Ceiling(a.Yer.Right), (int)MathF.Ceiling(a.Yer.Bottom), PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(resim);
        Cizim.Hazirla(g);
        using var yol = Cizim.YuvarlakKose(a.Yer, a.Yaricap);
        using var dolgu = new LinearGradientBrush(RectangleF.Inflate(a.Yer, 1, 1), Color.FromArgb(a.Ust), Color.FromArgb(a.Alt), LinearGradientMode.Vertical);
        g.FillPath(dolgu, yol);
        return resim;
    }
}
