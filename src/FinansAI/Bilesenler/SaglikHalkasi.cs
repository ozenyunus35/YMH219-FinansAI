using System.Drawing.Drawing2D;
using FinansAI.Altyapi;
using FinansAI.Core.Servisler;

namespace FinansAI.Bilesenler;

/// <summary>Finansal sağlık puanını halka olarak, ölçütlerini yanında gösterir.</summary>
public sealed class SaglikHalkasi : Kart
{
    private FinansalSaglik? _saglik;

    public SaglikHalkasi() => Baslik = "Finansal sağlık";

    public void Goster(FinansalSaglik? saglik)
    {
        _saglik = saglik;
        AccessibleDescription = saglik is null ? "Yeterli veri yok" : $"100 üzerinden {saglik.Puan}, {saglik.Duzey}";
        Invalidate();
    }

    protected override void IcerigiCiz(Graphics g)
    {
        var k = Olcek;
        using var kucuk = Cizim.Yazi("Segoe UI", 12.5f, k);
        if (_saglik is null)
        {
            TextRenderer.DrawText(g, "En az bir tam aylık kayıt olunca puanın burada görünür.", kucuk,
                new Rectangle((int)(16 * k), (int)(46 * k), Width - (int)(32 * k), Height - (int)(56 * k)), Tema.Renkler.SolukMetin,
                TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var cap = Math.Min(116 * k, Height - 70 * k);
        var halka = new RectangleF(20 * k, 52 * k, cap, cap);
        var renk = _saglik.Puan >= 60 ? Tema.Renkler.Vurgu : _saglik.Puan >= 40 ? Tema.Renkler.Uyari : Tema.Renkler.Hata;
        using (var arka = new Pen(Tema.Renkler.Kenar, 11 * k)) g.DrawArc(arka, halka, 0, 360);
        using (var on = new Pen(renk, 11 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(on, halka, -90, Math.Max(1, 3.6f * _saglik.Puan));
        using (var buyuk = Cizim.Yazi("Segoe UI Semibold", 28, k))
            TextRenderer.DrawText(g, _saglik.Puan.ToString(), buyuk, Rectangle.Round(halka with { Height = halka.Height - 16 * k }), Tema.Renkler.Metin,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _saglik.Duzey, kucuk, Rectangle.Round(halka with { Y = halka.Y + 26 * k }), renk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        var x = (int)(halka.Right + 22 * k);
        var satir = (Height - 60 * k) / _saglik.Olcutler.Count;
        for (var i = 0; i < _saglik.Olcutler.Count; i++)
        {
            var o = _saglik.Olcutler[i];
            var y = (int)(48 * k + i * satir);
            var alan = new Rectangle(x, y, Width - x - (int)(16 * k), (int)(18 * k));
            TextRenderer.DrawText(g, o.Ad, kucuk, alan, Tema.Renkler.Metin, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, $"{o.Puan}/{o.EnCok}", kucuk, alan, Tema.Renkler.SolukMetin, TextFormatFlags.Right | TextFormatFlags.NoPadding);
            var cubuk = new RectangleF(x, y + 21 * k, alan.Width, 5 * k);
            using (var yol = Cizim.YuvarlakKose(cubuk, 2.5f * k))
            using (var dolgu = new SolidBrush(Tema.Renkler.Kenar)) g.FillPath(dolgu, yol);
            if (o.Puan == 0) continue;
            using (var yol = Cizim.YuvarlakKose(cubuk with { Width = Math.Max(5 * k, cubuk.Width * o.Puan / o.EnCok) }, 2.5f * k))
            using (var dolgu = new SolidBrush(renk)) g.FillPath(dolgu, yol);
        }
    }
}
