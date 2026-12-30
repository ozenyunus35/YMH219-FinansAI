using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <param name="Aranan">Eşleşme aranan bütün metin.</param>
public sealed record AramaSonucu(string Ad, string Tur, string Simge, string Aranan, Action Ac);

/// <summary>Ctrl+K ile açılan arama: sayfalar, sık yapılan işler ve kayıtlı işlemler.</summary>
public sealed class HizliArama : XtraForm
{
    private const int SatirBoyu = 46;
    private const int EnCok = 8;

    private readonly IReadOnlyList<AramaSonucu> _sabitler;
    private readonly Func<string, Task<IReadOnlyList<AramaSonucu>>> _kayitAra;
    private readonly TextEdit _kutu = new() { Name = "txtArama", BorderStyle = BorderStyles.NoBorder, AccessibleName = "Ara" };
    private readonly SonucListesi _liste;
    private readonly System.Windows.Forms.Timer _bekleme = new() { Interval = 220 };
    private AramaSonucu? _secilen;

    public HizliArama(IReadOnlyList<AramaSonucu> sabitler, Func<string, Task<IReadOnlyList<AramaSonucu>>> kayitAra)
    {
        (_sabitler, _kayitAra) = (sabitler, kayitAra);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Text = "Ara";
        _kutu.Properties.AutoHeight = false;
        _kutu.Properties.NullValuePrompt = "Sayfa, iş ya da işlem ara";
        _liste = new SonucListesi(Sec);
        Controls.Add(_kutu);
        Controls.Add(_liste);
        _kutu.EditValueChanged += (_, _) =>
        {
            _liste.Goster(Suz(_kutu.Text));
            _bekleme.Stop();
            if (_kutu.Text.Trim().Length >= 2) _bekleme.Start();
        };
        _bekleme.Tick += (_, _) =>
        {
            _bekleme.Stop();
            Guvenli.Calistir(this, async () =>
            {
                var aranan = _kutu.Text;
                var kayitlar = await _kayitAra(aranan.Trim());
                if (!IsDisposed && _kutu.Text == aranan) _liste.Goster([.. Suz(aranan).Concat(kayitlar).Take(EnCok)]);
            });
        };
        Deactivate += (_, _) => { if (_secilen is null) Close(); };
        BackColor = Kart.DuzRenk;
        _kutu.BackColor = Kart.DuzRenk;
        _kutu.Properties.Appearance.Font = YaziTipi.Punto("Metin", 12.5f);
    }

    /// <summary>Pencerenin üst ortasında açar; seçim yapılırsa çalıştırır.</summary>
    public static void Ac(Form sahip, IReadOnlyList<AramaSonucu> sabitler, Func<string, Task<IReadOnlyList<AramaSonucu>>> kayitAra)
    {
        using var arama = new HizliArama(sabitler, kayitAra);
        var k = sahip.DeviceDpi / 96f;
        arama.Size = new Size((int)(600 * k), (int)((64 + EnCok * SatirBoyu + 12) * k));
        var alan = sahip.RectangleToScreen(sahip.ClientRectangle);
        arama.Location = new Point(alan.X + (alan.Width - arama.Width) / 2, alan.Y + (int)(90 * k));
        arama.ShowDialog(sahip);
        arama._secilen?.Ac();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var k = DeviceDpi / 96f;
        _kutu.Bounds = Rectangle.Round(new RectangleF(20 * k, 16 * k, Width - 40 * k, 34 * k));
        _liste.Bounds = Rectangle.Round(new RectangleF(8 * k, 64 * k, Width - 16 * k, Height - 72 * k));
        _liste.Goster(Suz(""));
        _kutu.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var (k, p) = (DeviceDpi / 96f, Tema.Renkler);
        Cizim.Cizgi(e.Graphics, p.Kenar, 0, 60 * k, Width, 60 * k);
        using var kalem = new Pen(p.GucluKenar);
        e.Graphics.DrawRectangle(kalem, 0, 0, Width - 1, Height - 1);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys tus)
    {
        switch (tus)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Down: _liste.Tasi(1); return true;
            case Keys.Up: _liste.Tasi(-1); return true;
            case Keys.Enter: _liste.SeciliyiAc(); return true;
            default: return base.ProcessCmdKey(ref msg, tus);
        }
    }

    private IReadOnlyList<AramaSonucu> Suz(string metin)
    {
        var sozcukler = Sadelestir(metin).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. _sabitler.Where(s => sozcukler.All(Sadelestir($"{s.Ad} {s.Aranan}").Contains)).Take(EnCok)];
    }

    /// <summary>"Bütçe" ile "butce" aynı sayılsın diye harfleri sadeleştirir.</summary>
    internal static string Sadelestir(string metin)
    {
        var s = metin.ToLower(Bicim.Tr);
        foreach (var (a, b) in new[] { ('ı', 'i'), ('ğ', 'g'), ('ü', 'u'), ('ş', 's'), ('ö', 'o'), ('ç', 'c'), ('â', 'a') }) s = s.Replace(a, b);
        return s;
    }

    private void Sec(AramaSonucu sonuc)
    {
        _secilen = sonuc;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _bekleme.Dispose();
        base.Dispose(disposing);
    }

    private sealed class SonucListesi : CizimKontrolu
    {
        private readonly Action<AramaSonucu> _sec;
        private IReadOnlyList<AramaSonucu> _sonuclar = [];
        private int _secili;

        public SonucListesi(Action<AramaSonucu> sec)
        {
            _sec = sec;
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.List;
        }

        public void Goster(IReadOnlyList<AramaSonucu> sonuclar)
        {
            // Kayıt sonuçları sonradan gelir; kullanıcının indiği satır korunur.
            var secili = _secili > 0 && _secili < _sonuclar.Count ? _sonuclar[_secili].Ad : null;
            _sonuclar = sonuclar;
            _secili = secili is null ? 0 : Math.Max(0, sonuclar.ToList().FindIndex(s => s.Ad == secili));
            Invalidate();
        }

        public void Tasi(int yon)
        {
            if (_sonuclar.Count == 0) return;
            _secili = (_secili + yon + _sonuclar.Count) % _sonuclar.Count;
            Invalidate();
        }

        public void SeciliyiAc()
        {
            if (_secili < _sonuclar.Count) _sec(_sonuclar[_secili]);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var i = (int)(e.Y / (SatirBoyu * Olcek));
            if (i >= _sonuclar.Count || i == _secili) return;
            _secili = i;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Y / (SatirBoyu * Olcek) < _sonuclar.Count) SeciliyiAc();
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            if (_sonuclar.Count == 0)
            {
                Cizim.Metin(g, "Sonuç yok", YaziTipi.Metin(14 * k), p.SolukMetin, new RectangleF(0, 0, Width, 80 * k), StringAlignment.Center);
                return;
            }
            for (var i = 0; i < _sonuclar.Count; i++)
            {
                var s = _sonuclar[i];
                var r = new RectangleF(0, i * SatirBoyu * k, Width, (SatirBoyu - 2) * k);
                if (i == _secili) Cizim.Dolgu(g, r, 11 * k, p.SatirSecili);
                Cizim.Simge(g, s.Simge, p.SolukMetin, r.X + 14 * k, r.Y + r.Height / 2 - 8 * k, 16 * k);
                var turEni = Cizim.Genislik(g, s.Tur, YaziTipi.Metin(13 * k));
                Cizim.Metin(g, s.Ad, YaziTipi.Orta(14 * k), p.Metin, new RectangleF(r.X + 44 * k, r.Y, r.Width - turEni - 76 * k, r.Height));
                Cizim.Metin(g, s.Tur, YaziTipi.Metin(13 * k), p.SolukMetin, new RectangleF(r.X, r.Y, r.Width - 14 * k, r.Height), StringAlignment.Far);
            }
        }
    }
}
