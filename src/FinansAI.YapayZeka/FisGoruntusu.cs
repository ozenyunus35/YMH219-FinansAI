namespace FinansAI.YapayZeka;

/// <summary>
/// Fiş fotoğrafını yazı tanımaya hazırlar. Yazarkasalar tutarın önüne yıldız koyar (*284,75) ve yazı tanıma
/// bu yüzden tutarı ya atlar ya yanlış okur. Burada yıldızlar bulunup kâğıdın rengine boyanır.
/// </summary>
public static class FisGoruntusu
{
    private readonly record struct Leke(int Sol, int Ust, int Sag, int Alt, int Alan)
    {
        public int En => Sag - Sol + 1;
        public int Boy => Alt - Ust + 1;
        public double Orta => (Ust + Alt) / 2.0;
    }

    /// <param name="gri">Satır satır gri tonlar (0 siyah, 255 beyaz). Yıldızlar yerinde silinir.</param>
    /// <returns>Silinen yıldız sayısı.</returns>
    public static int YildizlariSil(byte[] gri, int en, int boy)
    {
        var koyu = KoyuNoktalar(gri, en, boy);
        var lekeler = LekeleriBul(koyu, en, boy);
        var harfBoylari = lekeler.Where(l => l.Boy is >= 10 and <= 120 && l.En < l.Boy * 2 && l.Boy < l.En * 9).Select(l => (double)l.Boy).ToList();
        if (harfBoylari.Count < 10) return 0;
        var harfler = lekeler.Where(l => l.Boy >= 8 && l.Boy <= 200).ToList();
        var olcu = HarcamaTahmincisi.Ortanca(harfBoylari);

        var silinen = 0;
        foreach (var y in lekeler.Where(l => l.Boy >= olcu * 0.2 && l.Boy <= olcu * 0.92 && l.En >= olcu * 0.2 && l.En <= olcu * 0.95))
        {
            // Hemen sağında aynı hizada, ondan uzun bir rakam olmalı ve yıldız rakamın orta çizgisinin üstüne çıkmalı (virgül çıkmaz).
            var rakam = harfler.Where(h => h.Boy >= y.Boy * 1.08 && h.Boy >= olcu * 0.7 && h.Boy <= olcu * 1.6 && h.Sol > y.Sag - 2 && h.Sol - y.Sag < olcu * 1.1
                && y.Ust < h.Orta - h.Boy * 0.05 && y.Alt <= h.Alt + 2 && y.Ust > h.Ust - h.Boy * 0.4).OrderBy(h => h.Sol).FirstOrDefault();
            if (rakam.Alan == 0) continue;
            // Yıldız yalnızca tutarın önündedir; tutarın da kuruş virgülü vardır.
            if (!lekeler.Any(v => v.Boy <= olcu * 0.6 && v.Sol > rakam.Sag - 2 && v.Sol < y.Sag + olcu * 9 && v.Alt - rakam.Orta > 0 && v.Alt - rakam.Alt < olcu * 0.9)) continue;
            // Ü ve İ gibi harflerin noktası da küçük ve yukarıdadır; altında harf varsa dokunulmaz.
            if (harfler.Any(h => h != y && h.Boy > y.Boy && h.Sol <= (y.Sol + y.Sag) / 2 && h.Sag >= (y.Sol + y.Sag) / 2 && h.Ust - y.Alt < olcu && h.Alt > y.Alt)) continue;
            // Solunda bitişik bir harf varsa (tire, tırnak, sözcük içi parça) bu bir yıldız değildir.
            if (harfler.Any(h => h != y && h.Boy >= olcu * 0.6 && h.Sag < y.Sol && y.Sol - h.Sag < olcu * 0.45 && h.Ust <= y.Alt && h.Alt >= y.Ust)) continue;
            Boya(gri, en, boy, y);
            silinen++;
        }
        return silinen;
    }

    private static void Boya(byte[] gri, int en, int boy, Leke l)
    {
        var (sol, ust, sag, alt) = (Math.Max(0, l.Sol - 2), Math.Max(0, l.Ust - 2), Math.Min(en - 1, l.Sag + 2), Math.Min(boy - 1, l.Alt + 2));
        byte kagit = 0;
        for (var y = ust; y <= alt; y++) kagit = Math.Max(kagit, Math.Max(gri[y * en + sol], gri[y * en + sag]));
        for (var y = ust; y <= alt; y++) gri.AsSpan(y * en + sol, sag - sol + 1).Fill(kagit);
    }

    /// <summary>Çevresinden belirgin koyu olan noktalar. Gölgeli fotoğrafta tek bir eşik işe yaramadığı için her noktanın çevresine bakılır.</summary>
    private static bool[] KoyuNoktalar(byte[] gri, int en, int boy)
    {
        var toplam = new long[(en + 1) * (boy + 1)];
        for (var y = 0; y < boy; y++)
        {
            long satir = 0;
            for (var x = 0; x < en; x++)
            {
                satir += gri[y * en + x];
                toplam[(y + 1) * (en + 1) + x + 1] = toplam[y * (en + 1) + x + 1] + satir;
            }
        }
        var koyu = new bool[en * boy];
        var pencere = Math.Max(12, Math.Max(en, boy) / 40);
        for (var y = 0; y < boy; y++)
            for (var x = 0; x < en; x++)
            {
                var (x1, y1, x2, y2) = (Math.Max(0, x - pencere), Math.Max(0, y - pencere), Math.Min(en, x + pencere + 1), Math.Min(boy, y + pencere + 1));
                var ortalama = (toplam[y2 * (en + 1) + x2] - toplam[y1 * (en + 1) + x2] - toplam[y2 * (en + 1) + x1] + toplam[y1 * (en + 1) + x1]) / ((x2 - x1) * (y2 - y1));
                koyu[y * en + x] = gri[y * en + x] < ortalama * 0.8;
            }
        return koyu;
    }

    /// <summary>Birbirine değen koyu noktaları tek leke olarak toplar.</summary>
    private static List<Leke> LekeleriBul(bool[] koyu, int en, int boy)
    {
        var lekeler = new List<Leke>();
        var yigin = new Stack<int>();
        for (var bas = 0; bas < koyu.Length; bas++)
        {
            if (!koyu[bas]) continue;
            var (sol, ust, sag, alt, alan) = (en, boy, 0, 0, 0);
            koyu[bas] = false;
            yigin.Push(bas);
            while (yigin.TryPop(out var i))
            {
                var (x, y) = (i % en, i / en);
                (sol, ust, sag, alt, alan) = (Math.Min(sol, x), Math.Min(ust, y), Math.Max(sag, x), Math.Max(alt, y), alan + 1);
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var (nx, ny) = (x + dx, y + dy);
                        if (nx < 0 || ny < 0 || nx >= en || ny >= boy || !koyu[ny * en + nx]) continue;
                        koyu[ny * en + nx] = false;
                        yigin.Push(ny * en + nx);
                    }
            }
            if (alan >= 6) lekeler.Add(new Leke(sol, ust, sag, alt, alan));
        }
        return lekeler;
    }
}
