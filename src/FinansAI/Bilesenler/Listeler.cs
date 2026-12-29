using FinansAI.Altyapi;

namespace FinansAI.Bilesenler;

/// <param name="Nokta">Satır başındaki durum noktası; null ise gri.</param>
/// <param name="Tiklaninca">Verilirse satır tıklanabilir olur ve sağında ok görünür.</param>
public sealed record ListeSatiri(string Baslik, string Alt, string Sag = "", Color? Nokta = null, Action? Tiklaninca = null, Color? SagRenk = null);

/// <summary>Durum noktalı, iki satırlı kayıt listesi. Sığmayan satırlar gösterilmez.</summary>
public sealed class Liste : CizimKontrolu
{
    private const float SatirBoyu = 53;

    private IReadOnlyList<ListeSatiri> _satirlar = [];
    private int _uzerindeki = -1;
    private int _odak;

    /// <summary>Kayıt yokken ortada görünen yazı.</summary>
    public string BosMetin { get; set; } = "Kayıt yok";

    public int GerekenYukseklik => (int)(_satirlar.Count * SatirBoyu);

    public void Goster(IReadOnlyList<ListeSatiri> satirlar)
    {
        _satirlar = satirlar;
        _odak = 0;
        var tiklanir = satirlar.Any(s => s.Tiklaninca is not null);
        SetStyle(ControlStyles.Selectable, tiklanir);
        TabStop = tiklanir;
        AccessibleRole = AccessibleRole.List;
        AccessibleDescription = string.Join(". ", satirlar.Select(s => $"{s.Baslik}, {s.Alt} {s.Sag}".TrimEnd()));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = Bul(e.Y);
        if (i == _uzerindeki) return;
        _uzerindeki = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _uzerindeki = -1; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (Bul(e.Y) is var i and >= 0) _satirlar[i].Tiklaninca!();
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_satirlar.Count == 0) return;
        if (e.KeyCode is Keys.Up or Keys.Down)
        {
            _odak = Math.Clamp(_odak + (e.KeyCode == Keys.Up ? -1 : 1), 0, _satirlar.Count - 1);
            Invalidate();
        }
        else if (e.KeyCode is Keys.Enter or Keys.Space) _satirlar[_odak].Tiklaninca?.Invoke();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        if (_satirlar.Count == 0)
        {
            Cizim.Metin(g, BosMetin, YaziTipi.Metin(13.5f * k), p.SolukMetin, ClientRectangle, StringAlignment.Center, cokSatir: true);
            return;
        }
        for (var i = 0; i < _satirlar.Count; i++)
        {
            var s = _satirlar[i];
            var y = i * SatirBoyu * k;
            if (y + SatirBoyu * k > Height + 6 * k) break;
            if (i > 0) Cizim.Cizgi(g, p.Kenar, 0, y, Width, y);
            if (i == _uzerindeki || (Focused && ShowFocusCues && i == _odak))
                Cizim.Dolgu(g, new RectangleF(0, y + 3 * k, Width, (SatirBoyu - 6) * k), 10 * k, p.SatirSecili);
            var ic = s.Tiklaninca is not null && i == _uzerindeki ? 8 * k : 0;
            Cizim.Nokta(g, s.Nokta ?? p.SilikMetin, ic, y + SatirBoyu * k / 2 - 4 * k, 8 * k);
            var sagEn = s.Sag.Length > 0 ? Cizim.Genislik(g, s.Sag, YaziTipi.Metin(13 * k)) + 10 * k : 18 * k;
            var alan = new RectangleF(21 * k + ic, y + 8 * k, Width - 21 * k - ic - sagEn, 20 * k);
            Cizim.Metin(g, s.Baslik, YaziTipi.Orta(14 * k), p.Metin, alan);
            Cizim.Metin(g, s.Alt, YaziTipi.Metin(12.5f * k), p.SolukMetin, alan with { Y = y + 27 * k, Height = 18 * k });
            if (s.Sag.Length > 0)
                Cizim.Metin(g, s.Sag, YaziTipi.Metin(13 * k), s.SagRenk ?? p.SolukMetin, new RectangleF(0, y, Width - ic, SatirBoyu * k), StringAlignment.Far);
            else if (s.Tiklaninca is not null)
                Cizim.Metin(g, "›", YaziTipi.Orta(15 * k), p.SilikMetin, new RectangleF(0, y, Width - 2 * k - ic, SatirBoyu * k), StringAlignment.Far);
        }
    }

    private int Bul(int y)
    {
        var i = (int)(y / (SatirBoyu * Olcek));
        return i >= 0 && i < _satirlar.Count && _satirlar[i].Tiklaninca is not null ? i : -1;
    }
}

/// <param name="Oran">0 ile 1 arası; 1'den büyükse çubuk dolu görünür.</param>
/// <param name="Renk">Null ise krom geçiş.</param>
public sealed record OranSatiri(string Ad, decimal Oran, string Deger, Color? Renk = null);

/// <summary>Ad, yatay çubuk ve değerden oluşan karşılaştırma listesi.</summary>
public sealed class OranListesi : CizimKontrolu
{
    public const float SatirBoyu = 34;

    private IReadOnlyList<OranSatiri> _satirlar = [];

    public string BosMetin { get; set; } = "Bu dönemde kayıt yok";

    public void Goster(IReadOnlyList<OranSatiri> satirlar)
    {
        _satirlar = satirlar;
        AccessibleDescription = string.Join(". ", satirlar.Select(s => $"{s.Ad} {s.Deger}"));
        Invalidate();
    }

    protected override void Ciz(Graphics g)
    {
        var (k, p) = (Olcek, Tema.Renkler);
        if (_satirlar.Count == 0)
        {
            Cizim.Metin(g, BosMetin, YaziTipi.Metin(13.5f * k), p.SolukMetin, ClientRectangle, StringAlignment.Center, cokSatir: true);
            return;
        }
        var adEni = Math.Min(Width * 0.36f, _satirlar.Max(s => Cizim.Genislik(g, s.Ad, YaziTipi.Metin(13.5f * k))) + 18 * k);
        var degerEni = _satirlar.Max(s => Cizim.Genislik(g, s.Deger, YaziTipi.Orta(13.5f * k))) + 18 * k;
        for (var i = 0; i < _satirlar.Count; i++)
        {
            var s = _satirlar[i];
            var y = i * SatirBoyu * k;
            if (y + SatirBoyu * k > Height + 8 * k) break;
            var satir = new RectangleF(0, y, Width, SatirBoyu * k);
            Cizim.Metin(g, s.Ad, YaziTipi.Metin(13.5f * k), p.SolukMetin, satir with { Width = adEni - 8 * k });
            Cizim.Cubuk(g, new RectangleF(adEni, y + (SatirBoyu / 2 - 3.5f) * k, Width - adEni - degerEni, 7 * k), s.Oran, s.Renk);
            Cizim.Metin(g, s.Deger, YaziTipi.Orta(13.5f * k), p.Metin, satir, StringAlignment.Far);
        }
    }
}

/// <summary>Yuvarlak ilerleme göstergesi.</summary>
public static class Halka
{
    public static void Ciz(Graphics g, RectangleF r, decimal yuzde, float k, Color? renk = null)
    {
        var p = Tema.Renkler;
        var kalinlik = 9 * k;
        var ic = RectangleF.Inflate(r, -kalinlik / 2, -kalinlik / 2);
        using (var iz = new Pen(p.Iz, kalinlik)) g.DrawEllipse(iz, ic);
        var aci = 360 * (float)Math.Clamp(yuzde, 0, 100) / 100;
        if (aci > 0)
        {
            using Brush firca = renk is { } duz ? new SolidBrush(duz) : new System.Drawing.Drawing2D.LinearGradientBrush(r, p.Gri, p.VurguUst, 315f);
            using var kalem = new Pen(firca, kalinlik) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            if (aci >= 359.9f) g.DrawEllipse(kalem, ic);
            else g.DrawArc(kalem, ic, -90, aci);
        }
        Cizim.Metin(g, "%" + yuzde.ToString("N0"), YaziTipi.Baslik(28 * k), p.Metin, r, StringAlignment.Center);
    }
}
