using System.Runtime.InteropServices;

namespace FinansAI.Bilesenler;

/// <summary>Yuvarlak köşeli bir yüzeyin görünümü.</summary>
/// <param name="Ust">Yukarıdan aşağı geçişin ilk rengi; <paramref name="Alt"/> ile aynıysa yüzey düzdür.</param>
/// <param name="Kenar">Kenar çizgisi; saydamsa çizilmez.</param>
/// <param name="Isik">Üst kenarın hemen altındaki ince ışık; saydamsa çizilmez.</param>
/// <param name="Zemin">Köşelerin arkasındaki renk. Saydamsa yüzey, altındaki görüntünün üstüne biner.</param>
internal readonly record struct YuzeyGorunumu(Color Ust, Color Alt, Color Kenar, float Kalinlik, Color Isik, Color Zemin);

/// <summary>
/// Kart, düğme ve kutuların yuvarlak yüzeyini bir kez hesaplayıp saklar, sonra ekrana yalnızca kopyalar.
/// Yüzeyin ortası yatayda hep aynı olduğundan sol köşe, tek piksellik orta sütun ve sağ köşe saklanır;
/// orta sütun gereken genişliğe yayılır. Böylece büyük kart az yer tutar, pencere genişleyince yeniden hesaplanmaz.
/// Aynı işi GDI+ ile her seferinde yapmak, kartın boyuna göre on ile yüz kat yavaştır. Yalnızca arayüz iş parçacığı kullanır.
/// </summary>
internal static class YuzeyOnbellegi
{
    /// <summary>Saklanan görüntülerin toplam sınırı: 8 milyon piksel, yaklaşık 32 MB.</summary>
    private const long EnCokPiksel = 8_000_000;
    private const int EnCokAdet = 500;

    // Windows'un çizim sabitleri: COLORONCOLOR, SRCCOPY ve piksel başına saydamlık (AC_SRC_OVER, 255, AC_SRC_ALPHA).
    private const int RenkleriKoru = 3;
    private const int OlduguGibi = 0xCC0020;
    private const int SaydamlikPikselde = 0x01FF0000;

    private static readonly Dictionary<Anahtar, LinkedListNode<Parca>> _bul = [];
    private static readonly LinkedList<Parca> _sira = new();
    private static readonly IntPtr _bellekDc = CreateCompatibleDC(IntPtr.Zero);
    private static long _piksel;

    /// <param name="Yer">Yüzeyin, parçanın sol üst köşesine göre yeri.</param>
    private readonly record struct Anahtar(RectangleF Yer, float Yaricap, YuzeyGorunumu Gorunum, bool Capraz);

    private sealed record Parca(Anahtar Anahtar, IntPtr Resim, int En, int Boy);

    public static void Ciz(Graphics g, RectangleF r, float yaricap, YuzeyGorunumu gorunum)
    {
        var pay = gorunum.Kenar.A == 0 ? 0 : gorunum.Kalinlik / 2;
        var kutu = Rectangle.FromLTRB((int)MathF.Floor(r.X - pay), (int)MathF.Floor(r.Y - pay), (int)MathF.Ceiling(r.Right + pay), (int)MathF.Ceiling(r.Bottom + pay));
        if (kutu.Width <= 0 || kutu.Height <= 0) return;
        var kose = (int)MathF.Ceiling(Math.Min(yaricap, r.Height / 2) + pay) + 2;
        var yayilan = Math.Max(0, kutu.Width - (2 * kose + 1));
        var yer = new RectangleF(r.X - kutu.X, r.Y - kutu.Y, r.Width - yayilan, r.Height);
        var parca = Al(new Anahtar(yer, yaricap, gorunum, false), kutu.Width - yayilan, kutu.Height);

        if (yayilan == 0) Bas(g, parca, kutu.Location, gorunum.Zemin.A == 255, new Dilim(0, parca.En, 0, parca.En));
        else Bas(g, parca, kutu.Location, gorunum.Zemin.A == 255,
            new Dilim(0, kose, 0, kose), new Dilim(kose, yayilan + 1, kose, 1), new Dilim(kose + yayilan + 1, kose, kose + 1, kose));
    }

    /// <summary>Banka kartlarındaki gibi, yüzeyin ortasından geçen soluk çapraz ışık.</summary>
    public static void CaprazIsik(Graphics g, Rectangle r, float yaricap, Color renk)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var parca = Al(new Anahtar(new RectangleF(0, 0, r.Width, r.Height), yaricap, new YuzeyGorunumu(renk, renk, default, 0, default, default), true), r.Width, r.Height);
        Bas(g, parca, r.Location, false, new Dilim(0, r.Width, 0, r.Width));
    }

    /// <summary>Parçanın bir sütun aralığı ve ekranda yayılacağı yer.</summary>
    private readonly record struct Dilim(int X, int En, int KaynakX, int KaynakEn);

    private static void Bas(Graphics g, Parca parca, Point yer, bool opak, params ReadOnlySpan<Dilim> dilimler)
    {
        // Saydam bileşenler arkadaki kartı kaydırılmış olarak çizdirir; GDI bu kaydırmayı bilmediği için elle eklenir.
        var donusum = g.TransformElements;
        var (dx, dy) = ((int)MathF.Round(donusum.M31), (int)MathF.Round(donusum.M32));
        // Kaydırırken çoğu zaman yalnızca ince bir şerit yenilenir; gerisi kopyalanmaz.
        var kirpma = Rectangle.Intersect(Rectangle.Ceiling(RectangleF.Inflate(g.VisibleClipBounds, 1, 1)), new Rectangle(yer.X, yer.Y, int.MaxValue / 4, parca.Boy));
        if (kirpma.Height <= 0) return;
        var (y, ky, boy) = (kirpma.Y + dy, kirpma.Y - yer.Y, kirpma.Height);
        var hedef = g.GetHdc();
        var eski = SelectObject(_bellekDc, parca.Resim);
        try
        {
            SetStretchBltMode(hedef, RenkleriKoru);
            foreach (var d in dilimler)
            {
                var sol = Math.Max(yer.X + d.X, kirpma.X);
                var en = Math.Min(yer.X + d.X + d.En, kirpma.Right) - sol;
                if (en <= 0) continue;
                var yayilir = d.En != d.KaynakEn;
                var (kx, ken) = yayilir ? (d.KaynakX, d.KaynakEn) : (d.KaynakX + sol - yer.X - d.X, en);
                if (!opak) GdiAlphaBlend(hedef, sol + dx, y, en, boy, _bellekDc, kx, ky, ken, boy, SaydamlikPikselde);
                else if (yayilir) StretchBlt(hedef, sol + dx, y, en, boy, _bellekDc, kx, ky, ken, boy, OlduguGibi);
                else BitBlt(hedef, sol + dx, y, en, boy, _bellekDc, kx, ky, OlduguGibi);
            }
        }
        finally
        {
            SelectObject(_bellekDc, eski);
            g.ReleaseHdc(hedef);
        }
    }

    private static Parca Al(Anahtar anahtar, int en, int boy)
    {
        if (_bul.TryGetValue(anahtar, out var dugum))
        {
            _sira.Remove(dugum);
            _sira.AddFirst(dugum);
            return dugum.Value;
        }
        var parca = new Parca(anahtar, Hesapla(anahtar, en, boy), en, boy);
        _bul[anahtar] = _sira.AddFirst(parca);
        _piksel += (long)en * boy;
        // En uzun süredir kullanılmayanlar atılır.
        while ((_piksel > EnCokPiksel || _sira.Count > EnCokAdet) && _sira.Count > 1)
        {
            var atilan = _sira.Last!.Value;
            _sira.RemoveLast();
            _bul.Remove(atilan.Anahtar);
            _piksel -= (long)atilan.En * atilan.Boy;
            DeleteObject(atilan.Resim);
        }
        return parca;
    }

    private static IntPtr Hesapla(Anahtar a, int en, int boy)
    {
        var bilgi = new BitmapBasligi { Boyut = 40, En = en, Boy = -boy, Duzlem = 1, Bit = 32 };
        var resim = CreateDIBSection(IntPtr.Zero, ref bilgi, 0, out var bellek, IntPtr.Zero, 0);
        if (resim == IntPtr.Zero) throw new InvalidOperationException("Yüzey için bellek ayrılamadı.");
        var satir = new int[en];
        for (var y = 0; y < boy; y++)
        {
            if (a.Capraz) CaprazSatir(a, y, satir);
            else YuzeySatiri(a, y, satir);
            Marshal.Copy(satir, 0, bellek + y * en * 4, en);
        }
        return resim;
    }

    private static void YuzeySatiri(Anahtar a, int y, int[] satir)
    {
        var (r, v) = (a.Yer, a.Gorunum);
        var oran = Math.Clamp((y + 0.5f - r.Y + 1) / (r.Height + 2), 0, 1);
        var dolgu = new Renk(v.Ust).Arasi(new Renk(v.Alt), oran);
        var (kenar, isik, zemin) = (new Renk(v.Kenar), new Renk(v.Isik), new Renk(v.Zemin));
        var yaricap = Math.Min(a.Yaricap, Math.Min(r.Width, r.Height) / 2);
        var isikOrani = r.Width <= a.Yaricap * 2 ? 0 : Math.Max(0, 1 - Math.Abs(y + 0.5f - (r.Y + 1)));
        for (var x = 0; x < satir.Length; x++)
        {
            var d = Uzaklik(r, yaricap, x + 0.5f, y + 0.5f);
            var renk = zemin;
            renk = renk.Ustune(dolgu, Math.Clamp(0.5f - d, 0, 1));
            if (kenar.A > 0) renk = renk.Ustune(kenar, Math.Clamp(0.5f + v.Kalinlik / 2 - Math.Abs(d), 0, 1));
            if (isikOrani > 0 && x + 0.5f >= r.X + yaricap && x + 0.5f <= r.Right - yaricap) renk = renk.Ustune(isik, isikOrani);
            satir[x] = renk.Kod();
        }
    }

    private static void CaprazSatir(Anahtar a, int y, int[] satir)
    {
        var (r, isik) = (a.Yer, new Renk(a.Gorunum.Ust));
        var (sin, cos) = MathF.SinCos(22 * MathF.PI / 180);
        var boy = r.Width * cos + r.Height * sin;
        for (var x = 0; x < satir.Length; x++)
        {
            var yakinlik = 1 - Math.Abs(((x + 0.5f) * cos + (y + 0.5f) * sin) / boy - 0.5f) / 0.16f;
            satir[x] = yakinlik <= 0 ? 0 : default(Renk).Ustune(isik, yakinlik * Math.Clamp(0.5f - Uzaklik(r, a.Yaricap, x + 0.5f, y + 0.5f), 0, 1)).Kod();
        }
    }

    /// <summary>Noktanın yuvarlak köşeli dikdörtgenin kenarına uzaklığı; içerideyse eksi.</summary>
    private static float Uzaklik(RectangleF r, float yaricap, float x, float y)
    {
        var qx = Math.Abs(x - r.X - r.Width / 2) - r.Width / 2 + yaricap;
        var qy = Math.Abs(y - r.Y - r.Height / 2) - r.Height / 2 + yaricap;
        if (qx <= 0 || qy <= 0) return Math.Max(qx, qy) - yaricap;
        return MathF.Sqrt(qx * qx + qy * qy) - yaricap;
    }

    /// <summary>Saydamlığıyla çarpılmış renk; üst üste bindirme tek çarpmayla yapılır.</summary>
    private readonly record struct Renk(float A, float R, float G, float B)
    {
        public Renk(Color c) : this(c.A / 255f, c.R * c.A / 65025f, c.G * c.A / 65025f, c.B * c.A / 65025f) { }

        public Renk Arasi(Renk o, float t) => new(A + (o.A - A) * t, R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t);

        public Renk Ustune(Renk ust, float oran)
        {
            var kalan = 1 - ust.A * oran;
            return new(ust.A * oran + A * kalan, ust.R * oran + R * kalan, ust.G * oran + G * kalan, ust.B * oran + B * kalan);
        }

        public int Kod() => (int)(A * 255 + 0.5f) << 24 | (int)(R * 255 + 0.5f) << 16 | (int)(G * 255 + 0.5f) << 8 | (int)(B * 255 + 0.5f);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapBasligi
    {
        public int Boyut, En, Boy;
        public short Duzlem, Bit;
        public int Sikistirma, ResimBoyutu, YatayCozunurluk, DikeyCozunurluk, Kullanilan, Onemli;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapBasligi bilgi, uint tur, out IntPtr bellek, IntPtr dosya, uint konum);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr nesne);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr nesne);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(IntPtr dc, int kip);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int islem);

    [DllImport("gdi32.dll")]
    private static extern bool StretchBlt(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int ken, int kboy, int islem);

    [DllImport("gdi32.dll")]
    private static extern bool GdiAlphaBlend(IntPtr hedef, int x, int y, int en, int boy, IntPtr kaynak, int kx, int ky, int ken, int kboy, int karisim);
}
