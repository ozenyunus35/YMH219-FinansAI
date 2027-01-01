using FinansAI.Altyapi;
using FinansAI.Bilesenler;

namespace FinansAI.Giris;

/// <summary>Giriş penceresindeki kart: başlık, form, örnek hesap düğmesi ve alttaki bağlantı.</summary>
internal sealed class KimlikKarti : Kart
{
    private const int Yan = 30;
    private const int FormUst = 104;

    private readonly KimlikFormu _form;
    private readonly HapDugme _ornek;
    private readonly BaglantiYazisi? _baglanti;

    public KimlikKarti(KimlikFormu form, Func<Task> ornekAc)
    {
        _form = form;
        _ornek = new HapDugme("Örnek hesapla gez", "play", DugmeTuru.Yan, async (_, _) => await form.CalistirAsync(ornekAc)) { Name = "btnOrnek", Yukseklik = 42, YaziBoyu = 14, TabIndex = 91 };
        Controls.Add(form);
        Controls.Add(_ornek);
        if (form.Baglanti is { } b) Controls.Add(_baglanti = new BaglantiYazisi(b.Soru, b.Eylem, b.Tiklaninca) { TabIndex = 92 });
        AccessibleName = form.Baslik;
    }

    public HapDugme AnaDugme => _form.KaydetDugmesi;

    public void Hazirla() => _form.Hazirla();

    /// <summary>İçeriğine göre gereken boyut.</summary>
    public override Size GetPreferredSize(Size onerilen)
    {
        var k = Olcek;
        return new Size((int)(410 * k), (int)((FormUst + 40 + 42 + (_baglanti is null ? 0 : 38) + 28) * k) + FormBoyu(k));
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_ornek is null) return;
        var k = Olcek;
        var (x, en) = ((int)(Yan * k), Width - (int)(2 * Yan * k));
        _form.Bounds = new Rectangle(x, (int)(FormUst * k), en, FormBoyu(k));
        _ornek.Bounds = new Rectangle(x, _form.Bottom + (int)(40 * k), en, (int)(42 * k));
        if (_baglanti is not null) _baglanti.Bounds = new Rectangle(x, _ornek.Bottom + (int)(14 * k), en, (int)(24 * k));
    }

    protected override void IcerigiCiz(Graphics g, RectangleF alan)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        var en = Width - 2 * Yan * k;
        Cizim.Metin(g, _form.Baslik, YaziTipi.Baslik(26 * k), p.Metin, new RectangleF((Yan - 1) * k, 28 * k, en, 34 * k));
        Cizim.Metin(g, _form.Aciklama, YaziTipi.Metin(14 * k), p.SolukMetin, new RectangleF(Yan * k, 64 * k, en, 22 * k));

        var y = _form.Bottom + 20 * k;
        var yazi = YaziTipi.Metin(12.5f * k);
        var yaziEni = Cizim.Genislik(g, "ya da", yazi);
        var orta = Width / 2f;
        Cizim.Metin(g, "ya da", yazi, p.SilikMetin, new RectangleF(orta - 40 * k, y - 10 * k, 80 * k, 20 * k), StringAlignment.Center);
        Cizim.Cizgi(g, p.Kenar, Yan * k, y, orta - yaziEni / 2 - 12 * k, y);
        Cizim.Cizgi(g, p.Kenar, orta + yaziEni / 2 + 12 * k, y, Width - Yan * k, y);
    }

    private int FormBoyu(float k) => _form.GetPreferredSize(new Size((int)(350 * k), 0)).Height;

    /// <summary>"Hesabın yok mu? Hesap oluştur" gibi, sonu tıklanan satır.</summary>
    private sealed class BaglantiYazisi : CizimKontrolu
    {
        private readonly string _soru;
        private readonly string _eylem;
        private readonly Action _tiklaninca;

        public BaglantiYazisi(string soru, string eylem, Action tiklaninca)
        {
            (_soru, _eylem, _tiklaninca) = (soru, eylem, tiklaninca);
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.Link;
            AccessibleName = $"{soru} {eylem}";
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); _tiklaninca(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode is Keys.Enter or Keys.Space) _tiklaninca();
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var (ince, orta) = (YaziTipi.Metin(13.5f * k), YaziTipi.Orta(13.5f * k));
            var (a, b) = (Cizim.Genislik(g, _soru + " ", ince), Cizim.Genislik(g, _eylem, orta));
            var x = (Width - a - b) / 2;
            Cizim.Metin(g, _soru, ince, p.SolukMetin, new RectangleF(x, 0, a + 4, Height));
            Cizim.Metin(g, _eylem, orta, p.Metin, new RectangleF(x + a, 0, b + 4, Height));
            if (Uzerinde || OdakGorunur) Cizim.Cizgi(g, p.Metin, x + a, Height - 4 * k, x + a + b, Height - 4 * k);
        }
    }
}
