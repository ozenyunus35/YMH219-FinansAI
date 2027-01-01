using DevExpress.Drawing;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using FinansAI.Altyapi;
using FinansAI.Core.Servisler;

namespace FinansAI.Bilesenler;

/// <summary>DevExpress grafiklerini uygulamanın çizgileri ve renkleriyle kurar.</summary>
internal static class Grafikler
{
    public static ChartControl Olustur(string ad)
    {
        var grafik = new ChartControl { Name = ad, Dock = DockStyle.Fill, RuntimeHitTesting = true };
        grafik.BorderOptions.Visibility = DefaultBoolean.False;
        grafik.Legend.Visibility = DefaultBoolean.False;
        grafik.CrosshairEnabled = DefaultBoolean.True;
        grafik.CrosshairOptions.ShowArgumentLine = false;
        grafik.CrosshairOptions.GroupHeaderPattern = "{A:MMMM yyyy}";
        grafik.Padding.All = 0;
        // Çizilen grafik saklanır; fare üstünde gezerken ya da sayfa kayarken baştan hesaplanmaz.
        grafik.CacheToMemory = true;
        grafik.CustomDrawCrosshair += (_, e) =>
        {
            var yazi = new DXFont("FinansAI Metin", 9);
            foreach (var grup in e.CrosshairElementGroups)
            {
                grup.HeaderElement.DXFont = yazi;
                foreach (var oge in grup.CrosshairElements)
                {
                    oge.LabelElement.DXFont = yazi;
                    // Tek serili grafikte renk kutusu bilgi vermez.
                    oge.LabelElement.MarkerVisible = grafik.Series.Count > 1;
                }
            }
        };
        return grafik;
    }

    /// <summary>Aylara göre yan yana gelir ve gider sütunları.</summary>
    public static void GelirGider(ChartControl grafik, IReadOnlyList<AySonucu> aylar)
    {
        var p = Tema.Renkler;
        Series[] seriler = [Seri("Gelir", a => a.Gelir, p.VurguUst, p.VurguAlt), Seri("Gider", a => a.Gider, p.Gri, p.Gri)];
        grafik.Series.Clear();
        grafik.Series.AddRange(seriler);
        ((SideBySideBarSeriesView)seriler[0].View).BarDistanceFixed = 3;
        EksenleriBoya(grafik);

        Series Seri(string ad, Func<AySonucu, decimal> deger, Color ust, Color alt)
        {
            var seri = new Series(ad, ViewType.Bar) { ArgumentScaleType = ScaleType.DateTime, CrosshairLabelPattern = "{S}: {V:N2} TL" };
            foreach (var a in aylar) seri.Points.Add(new SeriesPoint(a.Ay.Zaman(), (double)deger(a)));
            var gorunum = (SideBySideBarSeriesView)seri.View;
            gorunum.Color = ust;
            gorunum.BarWidth = 0.44;
            gorunum.Border.Visibility = DefaultBoolean.False;
            gorunum.FillStyle.FillMode = FillMode.Gradient;
            var gecis = (RectangleGradientFillOptions)gorunum.FillStyle.Options;
            gecis.GradientMode = RectangleGradientMode.TopToBottom;
            gecis.Color2 = alt;
            return seri;
        }
    }

    /// <summary>Tek serili, altı hafif dolgulu eğri (net varlık).</summary>
    public static void Egri(ChartControl grafik, IReadOnlyList<(DateOnly Ay, decimal Net)> noktalar)
    {
        var p = Tema.Renkler;
        var seri = new Series("Net varlık", ViewType.SplineArea) { ArgumentScaleType = ScaleType.DateTime, CrosshairLabelPattern = "{V:N2} TL" };
        foreach (var (ay, net) in noktalar) seri.Points.Add(new SeriesPoint(ay.Zaman(), (double)net));
        var gorunum = (SplineAreaSeriesView)seri.View;
        gorunum.Color = p.VurguUst;
        gorunum.LineTensionPercent = 60;
        gorunum.Transparency = 0;
        gorunum.Border.Visibility = DefaultBoolean.True;
        gorunum.Border.Color = p.Metin;
        gorunum.Border.Thickness = CizgiKalinligi(grafik);
        gorunum.MarkerVisibility = DefaultBoolean.False;
        gorunum.FillStyle.FillMode = FillMode.Gradient;
        var gecis = (PolygonGradientFillOptions)gorunum.FillStyle.Options;
        gecis.GradientMode = PolygonGradientMode.TopToBottom;
        gorunum.Color = Cizim.Seffaf(p.VurguUst, 52);
        gecis.Color2 = Cizim.Seffaf(p.VurguUst, 0);
        grafik.Series.Clear();
        grafik.Series.Add(seri);
        EksenleriBoya(grafik);
        var diyagram = (XYDiagram)grafik.Diagram;
        diyagram.AxisY.Visibility = DefaultBoolean.False;
        diyagram.AxisY.GridLines.Visible = false;
        diyagram.AxisY.WholeRange.AlwaysShowZeroLevel = false;
        diyagram.AxisX.WholeRange.AutoSideMargins = false;
        diyagram.AxisX.WholeRange.SideMarginsValue = 0.15;
    }

    /// <summary>Gün gün kalması beklenen para. Bir harcama deneniyorsa onunla oluşacak durum ikinci çizgidir.</summary>
    public static void Akis(ChartControl grafik, IReadOnlyList<(DateOnly Gun, decimal Bakiye)> asil, IReadOnlyList<(DateOnly Gun, decimal Bakiye)>? deneme)
    {
        var p = Tema.Renkler;
        var seri = Seri("Şimdiki gidiş", ViewType.Area, asil);
        var alan = (AreaSeriesView)seri.View;
        alan.Color = Cizim.Seffaf(p.VurguUst, 44);
        alan.Transparency = 0;
        alan.Border.Visibility = DefaultBoolean.True;
        alan.Border.Color = p.Metin;
        alan.Border.Thickness = CizgiKalinligi(grafik);
        alan.MarkerVisibility = DefaultBoolean.False;
        alan.FillStyle.FillMode = FillMode.Gradient;
        var gecis = (PolygonGradientFillOptions)alan.FillStyle.Options;
        gecis.GradientMode = PolygonGradientMode.TopToBottom;
        gecis.Color2 = Cizim.Seffaf(p.VurguUst, 0);
        grafik.Series.Clear();
        grafik.Series.Add(seri);
        if (deneme is not null)
        {
            var ikinci = Seri("Bunu alırsan", ViewType.Line, deneme);
            var cizgi = (LineSeriesView)ikinci.View;
            cizgi.Color = p.Uyari;
            cizgi.LineStyle.Thickness = CizgiKalinligi(grafik);
            cizgi.MarkerVisibility = DefaultBoolean.False;
            grafik.Series.Add(ikinci);
        }
        EksenleriBoya(grafik);
        var d = (XYDiagram)grafik.Diagram;
        d.AxisX.DateTimeScaleOptions.MeasureUnit = DateTimeMeasureUnit.Day;
        d.AxisX.DateTimeScaleOptions.GridAlignment = DateTimeGridAlignment.Day;
        d.AxisX.DateTimeScaleOptions.AutoGrid = false;
        d.AxisX.DateTimeScaleOptions.GridSpacing = Math.Max(1, asil.Count / 6);
        d.AxisX.Label.TextPattern = "{A:d MMMM}";
        d.AxisX.WholeRange.AutoSideMargins = false;
        d.AxisX.WholeRange.SideMarginsValue = 0.5;
        d.AxisY.ConstantLines.Clear();
        if (asil.Concat(deneme ?? []).Any(g => g.Bakiye < 0))
        {
            var sifir = new ConstantLine("Sıfır", 0) { Color = p.Hata, ShowInLegend = false };
            sifir.Title.Visible = false;
            d.AxisY.ConstantLines.Add(sifir);
        }

        static Series Seri(string ad, ViewType tur, IReadOnlyList<(DateOnly Gun, decimal Bakiye)> noktalar)
        {
            var seri = new Series(ad, tur) { ArgumentScaleType = ScaleType.DateTime, CrosshairLabelPattern = "{S}: {V:N0} TL" };
            foreach (var (gun, bakiye) in noktalar) seri.Points.Add(new SeriesPoint(gun.Zaman(), (double)bakiye));
            return seri;
        }
    }

    /// <summary>Çizgi, yüksek çözünürlüklü ekranda da aynı kalınlıkta görünsün.</summary>
    private static int CizgiKalinligi(ChartControl grafik) => (int)MathF.Round(2 * grafik.DeviceDpi / 96f);

    private static void EksenleriBoya(ChartControl grafik)
    {
        var p = Tema.Renkler;
        var zemin = Kart.DuzRenk;
        grafik.BackColor = zemin;
        grafik.CrosshairOptions.CrosshairLabelBackColor = p.Girdi;
        if (grafik.Diagram is not XYDiagram d) return;
        d.DefaultPane.BackColor = Color.Transparent;
        d.DefaultPane.BorderVisible = false;
        d.DefaultPane.FillStyle.FillMode = FillMode.Empty;
        d.Margins.All = 0;
        d.AxisX.DateTimeScaleOptions.MeasureUnit = DateTimeMeasureUnit.Month;
        d.AxisX.DateTimeScaleOptions.GridAlignment = DateTimeGridAlignment.Month;
        d.AxisX.Label.TextPattern = "{A:MMMM}";
        d.AxisX.Label.TextColor = p.SolukMetin;
        d.AxisX.Label.DXFont = d.AxisY.Label.DXFont = new DXFont("FinansAI Metin", 9);
        d.AxisX.Color = Cizim.Karistir(p.Kenar, zemin);
        d.AxisX.Tickmarks.Visible = d.AxisX.Tickmarks.MinorVisible = false;
        d.AxisY.Label.TextPattern = "{V:N0}";
        d.AxisY.Label.TextColor = p.SilikMetin;
        d.AxisY.Color = Color.Transparent;
        d.AxisY.Tickmarks.Visible = d.AxisY.Tickmarks.MinorVisible = false;
        d.AxisY.GridLines.Color = Cizim.Karistir(p.Kenar, zemin);
        d.AxisY.Interlaced = false;
        d.AxisX.GridLines.Visible = false;
    }
}
