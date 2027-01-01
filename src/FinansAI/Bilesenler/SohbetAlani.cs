using DevExpress.XtraEditors;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <summary>Karşılıklı konuşma balonları. Yeni ileti gelince en alta kayar.</summary>
public sealed class SohbetAlani : XtraScrollableControl
{
    private const int Ara = 14;

    private readonly Tekerlek _tekerlek = new();
    private bool _diziyor;

    public SohbetAlani()
    {
        AutoScroll = true;
        AlwaysScrollActiveControlIntoView = false;
        AccessibleName = "Sohbet";
        Tema.Degisti += Boya;
        Boya(null, EventArgs.Empty);
    }

    public int IletiSayisi => Controls.Count;

    public void Ekle(string metin, bool kullanicidan, string altYazi = "")
    {
        var balon = new Balon(metin, kullanicidan, altYazi);
        Controls.Add(balon);
        Diz();
        ScrollControlIntoView(balon);
    }

    /// <summary>Yanıt beklenirken görünen balon; dönen nesne silinince kaybolur.</summary>
    public IDisposable Bekliyor()
    {
        var balon = new Balon("Bakıyorum…", false, "");
        Controls.Add(balon);
        Diz();
        ScrollControlIntoView(balon);
        return balon;
    }

    public void Temizle()
    {
        foreach (var c in Controls.Cast<Control>().ToList()) c.Dispose();
        Diz();
    }

    protected override void OnMouseWheelCore(MouseEventArgs e)
    {
        if (DisplayRectangle.Height <= ClientSize.Height) return;
        if (e is HandledMouseEventArgs islenen) islenen.Handled = true;
        if (_tekerlek.Kaydir(e.Delta, DeviceDpi / 96f) is var piksel && piksel != 0)
            AutoScrollPosition = new Point(0, Math.Clamp(piksel - AutoScrollPosition.Y, 0, DisplayRectangle.Height - ClientSize.Height));
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Diz(); }
    protected override void OnControlRemoved(ControlEventArgs e) { base.OnControlRemoved(e); Diz(); }

    private void Diz()
    {
        if (_diziyor || Width == 0) return;
        _diziyor = true;
        var k = DeviceDpi / 96f;
        var y = AutoScrollPosition.Y + (int)(4 * k);
        var genislik = ClientSize.Width - (int)(12 * k);
        foreach (var balon in Controls.OfType<Balon>())
        {
            balon.Size = balon.Olc((int)Math.Min(genislik * 0.82f, 680 * k));
            balon.Location = new Point(balon.Kullanicidan ? genislik - balon.Width : 0, y);
            y = balon.Bottom + (int)(Ara * k);
        }
        _diziyor = false;
    }

    private void Boya(object? gonderen, EventArgs e) => BackColor = Kart.DuzRenk;

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= Boya;
        base.Dispose(disposing);
    }

    private sealed class Balon : CizimKontrolu
    {
        private readonly string _altYazi;

        public Balon(string metin, bool kullanicidan, string altYazi)
        {
            SetStyle(ControlStyles.Selectable, false);
            // Yanıtlardaki kalın yazı işaretleri balonda gösterilmez.
            Text = metin.Replace("**", "").Replace("\r", "").Trim();
            (Kullanicidan, _altYazi) = (kullanicidan, altYazi);
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = $"{(kullanicidan ? "Sen" : "Asistan")}: {Text}";
        }

        public bool Kullanicidan { get; }

        public Size Olc(int enCok)
        {
            var k = Olcek;
            using var g = CreateGraphics();
            Cizim.Hazirla(g);
            var font = YaziTipi.Metin(14 * k);
            var ic = enCok - 34 * k;
            var en = Math.Min(ic, Text.Split('\n').Max(s => Cizim.Genislik(g, s, font)) + 3 * k);
            if (_altYazi.Length > 0) en = Math.Min(ic, Math.Max(en, Cizim.Genislik(g, _altYazi, YaziTipi.Metin(12 * k)) + 3 * k));
            return new Size((int)Math.Ceiling(en + 34 * k), (int)Math.Ceiling(Cizim.Yukseklik(g, Text, font, en) + 26 * k + (_altYazi.Length > 0 ? 22 * k : 0)));
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            if (Kullanicidan) Cizim.Yuzey(g, r, 17 * k, p.AnaUst, p.AnaAlt);
            else Cizim.Yuzey(g, r, 17 * k, p.Girdi, p.Girdi, p.GucluKenar);
            var alan = RectangleF.FromLTRB(17 * k, 13 * k, Width - 16 * k, Height);
            Cizim.Metin(g, Text, YaziTipi.Metin(14 * k), Kullanicidan ? p.AnaMetin : p.Metin, alan, dikey: StringAlignment.Near, cokSatir: true);
            if (_altYazi.Length > 0) Cizim.Metin(g, _altYazi, YaziTipi.Metin(12 * k), p.SilikMetin, new RectangleF(17 * k, Height - 30 * k, Width - 32 * k, 20 * k));
        }
    }
}
