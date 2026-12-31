using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using FinansAI.Altyapi;
using FinansAI.Core.Servisler;

namespace FinansAI.Raporlar;

/// <summary>
/// Bütün raporların tek şablonu (DevExpress XtraReports). <see cref="RaporVerisi"/> içindeki özet, tablo ve
/// notları A4 sayfaya dizer; uzun tablolar kendiliğinden sonraki sayfaya geçer.
/// </summary>
public sealed class FinansRaporu : XtraReport
{
    /// <summary>Ölçüler milimetrenin onda biri olarak yazılır, rapora inçin yüzde biri olarak verilir.</summary>
    private const float Birim = 100f / 254f;
    private const float Genislik = 1740;

    /// <summary>DevExpress'in deneme sürümü sayfanın üstüne kendi notunu yazar; başlık onun altından başlar.</summary>
    private const float UstBosluk = 270;

    private static readonly Color _metin = Color.FromArgb(0x14, 0x16, 0x1A);
    private static readonly Color _soluk = Color.FromArgb(0x5A, 0x5F, 0x6A);
    private static readonly Color _cizgi = Color.FromArgb(0xDF, 0xE2, 0xE7);

    private readonly DetailBand _govde = new() { HeightF = 0 };
    private float _y;

    public FinansRaporu(RaporVerisi veri, string kisi, DateTime hazirlanma)
    {
        PaperKind = DXPaperKind.A4;
        Margins = new DXMargins(180 * Birim, 180 * Birim, UstBosluk * Birim, 150 * Birim);
        DisplayName = $"{veri.Baslik}, {veri.Donem}";
        ShowPrintMarginsWarning = false;
        Font = Yazi("Metin", 9);
        ForeColor = _metin;

        BasligiKur(veri, kisi);
        OzetiKur(veri.Ozet);
        foreach (var tablo in veri.Tablolar) TabloKur(tablo);
        NotlariKur(veri.Notlar);
        _govde.HeightF = _y * Birim;
        Bands.AddRange([new TopMarginBand { HeightF = UstBosluk * Birim }, _govde, AltBilgi(hazirlanma)]);
    }

    private void BasligiKur(RaporVerisi veri, string kisi)
    {
        using var simge = UygulamaSimgesi.Resim(128);
        _govde.Controls.Add(new XRPictureBox
        {
            ImageSource = new ImageSource(new Bitmap(simge)),
            Sizing = ImageSizeMode.ZoomImage,
            BoundsF = Alan(Genislik - 90, 0, 90, 90)
        });
        Ekle(veri.Baslik, "Baslik", 20, _metin, 0, 0, Genislik - 200, 112);
        Ekle($"{veri.Donem}   ·   {kisi}", "Metin", 10, _soluk, 0, 112, Genislik - 200, 56);
        _y = 190;
    }

    /// <summary>Dört büyük rakam, yan yana.</summary>
    private void OzetiKur(IReadOnlyList<(string Ad, string Deger)> ozet)
    {
        Cizgi(_y);
        var en = Genislik / ozet.Count;
        for (var i = 0; i < ozet.Count; i++)
        {
            Ekle(ozet[i].Ad, "Metin", 8.5f, _soluk, i * en, _y + 20, en - 10, 48);
            Ekle(ozet[i].Deger, "Baslik", 13, _metin, i * en, _y + 68, en - 10, 74);
        }
        _y += 158;
        Cizgi(_y);
        _y += 50;
    }

    private void TabloKur(RaporTablosu tablo)
    {
        Ekle(tablo.Baslik, "Orta", 11, _metin, 0, _y, Genislik, 62);
        _y += 66;
        var xr = new XRTable { LocationF = new PointF(0, _y * Birim), WidthF = Genislik * Birim };
        xr.BeginInit();
        Satir(tablo.Sutunlar, "Orta", 8.5f, _soluk, 1.4f);
        foreach (var satir in tablo.Satirlar) Satir(satir, "Metin", 9, _metin, 0.6f);
        if (tablo.Satirlar.Count == 0) Satir([.. tablo.Sutunlar.Select((_, i) => i == 0 ? "Kayıt yok" : "")], "Metin", 9, _soluk, 0.6f);
        if (tablo.Toplam is { } toplam) Satir(toplam, "Orta", 9, _metin, 0);
        xr.HeightF = xr.Rows.Count * 54 * Birim;
        xr.EndInit();
        _govde.Controls.Add(xr);
        _y += xr.Rows.Count * 54 + 70;

        void Satir(IReadOnlyList<string> hucreler, string aile, float punto, Color renk, float cizgi)
        {
            var satir = new XRTableRow { HeightF = 54 * Birim };
            for (var i = 0; i < hucreler.Count; i++)
                satir.Cells.Add(new XRTableCell
                {
                    Text = hucreler[i],
                    Weight = tablo.Paylar[i],
                    Font = Yazi(aile, punto),
                    ForeColor = renk,
                    TextAlignment = tablo.SagaYasli.Contains(i) ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft,
                    Borders = cizgi > 0 ? BorderSide.Bottom : BorderSide.None,
                    BorderWidth = cizgi,
                    BorderColor = cizgi > 1 ? _metin : _cizgi,
                    WordWrap = false,
                    CanGrow = false,
                    Padding = new PaddingInfo(i == 0 ? 0 : 10, tablo.SagaYasli.Contains(i) ? 0 : 10, 0, 0, 254f)
                });
            xr.Rows.Add(satir);
        }
    }

    private void NotlariKur(IReadOnlyList<string> notlar)
    {
        if (notlar.Count == 0) return;
        Ekle("Dikkat çekenler", "Orta", 11, _metin, 0, _y, Genislik, 62);
        _y += 66;
        foreach (var not in notlar)
        {
            var etiket = Ekle("•  " + not, "Metin", 9, _metin, 0, _y, Genislik, 48);
            etiket.Multiline = etiket.WordWrap = etiket.CanGrow = true;
            _y += 54 + 38 * (not.Length / 120);
        }
    }

    private static BottomMarginBand AltBilgi(DateTime hazirlanma)
    {
        var bant = new BottomMarginBand { HeightF = 150 * Birim };
        bant.Controls.Add(new XRLabel
        {
            Text = $"FinansAI ile {hazirlanma.ToString("d MMMM yyyy HH.mm", Bicim.Tr)} tarihinde hazırlandı.",
            Font = Yazi("Metin", 8),
            ForeColor = _soluk,
            BoundsF = Alan(0, 30, Genislik - 250, 44)
        });
        bant.Controls.Add(new XRPageInfo
        {
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "{0} / {1}",
            Font = Yazi("Metin", 8),
            ForeColor = _soluk,
            TextAlignment = TextAlignment.TopRight,
            BoundsF = Alan(Genislik - 250, 30, 250, 44)
        });
        return bant;
    }

    /// <summary>Tek satırlık yazı. Kutu, yazının boyundan belirgin biçimde yüksek olmalıdır; dar kutuda satır hiç çizilmeyebilir.</summary>
    private XRLabel Ekle(string metin, string aile, float punto, Color renk, float x, float y, float en, float boy)
    {
        var etiket = new XRLabel
        {
            Text = metin,
            Font = Yazi(aile, punto),
            ForeColor = renk,
            BoundsF = Alan(x, y, en, boy),
            TextAlignment = TextAlignment.MiddleLeft,
            Padding = new PaddingInfo(0, 0, 0, 0, 254f),
            CanGrow = false
        };
        _govde.Controls.Add(etiket);
        return etiket;
    }

    private void Cizgi(float y) => _govde.Controls.Add(new XRLine { BoundsF = Alan(0, y, Genislik, 6), LineWidth = 1, ForeColor = _cizgi });

    private static RectangleF Alan(float x, float y, float en, float boy) => new(x * Birim, y * Birim, en * Birim, boy * Birim);

    private static DXFont Yazi(string aile, float punto) => new("FinansAI " + aile, punto);
}
