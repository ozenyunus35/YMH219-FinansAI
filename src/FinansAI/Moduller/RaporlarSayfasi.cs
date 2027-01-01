using DevExpress.XtraCharts;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Preview;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Raporlar;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Moduller;

/// <summary>Aylık rapor, yıllık rapor ve hesap özeti. Sağda çıktının kendisi görünür; PDF ya da Excel olarak kaydedilir.</summary>
public sealed class RaporlarSayfasi : Modul
{
    private const int Aylik = 0, Yillik = 1, HesapOzeti = 2;

    /// <summary>Ayın ilk günlerinde yeni ayın raporu boş olur; sayfa geçen ayla açılır.</summary>
    private const int IlkGunler = 3;

    private readonly RaporServisi _raporlar;
    private readonly AnalizServisi _analiz;
    private readonly HesapServisi _hesaplar;
    private readonly UyariServisi _uyarilar;
    private readonly IOturum _oturum;
    private readonly TimeProvider _saat;

    private readonly Segment _tur = new("Aylık", "Yıllık", "Hesap özeti") { AccessibleName = "Rapor türü" };
    private readonly SecimDugmesi<DateOnly> _ay = new("Ay", "calendar-clock");
    private readonly SecimDugmesi<int> _yil = new("Yıl", "calendar-clock");
    private readonly SecimDugmesi<int> _hesap = new("Hesap", "wallet");
    private readonly AracSatiri _araclar;
    private readonly ChartControl _grafik = Grafikler.Olustur("grafikRapor");
    private readonly GrafikKarti _grafikKarti = new();
    private readonly OranListesi _dagilim = new() { Dock = DockStyle.Fill };
    private readonly Kart _dagilimKarti = new("Kategorilere göre gider");
    private readonly DocumentViewer _onizleme = new() { Name = "raporOnizleme", Dock = DockStyle.Fill, IsMetric = true, ShowPageMargins = false };
    private IReadOnlyList<AySonucu> _seri = [];
    private FinansRaporu? _rapor;

    public RaporlarSayfasi(VeriOlaylari olaylar, RaporServisi raporlar, AnalizServisi analiz, HesapServisi hesaplar, UyariServisi uyarilar, IOturum oturum, TimeProvider saat) : base(olaylar)
    {
        (_raporlar, _analiz, _hesaplar, _uyarilar, _oturum, _saat) = (raporlar, analiz, hesaplar, uyarilar, oturum, saat);
        Ust.Goster("Raporlar", "Raporu seç, sağda çıktısını gör, PDF ya da Excel olarak kaydet.");
        Ust.Ekle(
            Dugmeler.Yan("Yazdır", "receipt-text", (_, _) => Yazdir()),
            Dugmeler.Yan("Excel'e aktar", "file-down", (_, _) => DisaAktar("Excel dosyası|*.xlsx", ".xlsx", (r, yol) => r.ExportToXlsx(yol))),
            Dugmeler.Ana("PDF olarak kaydet", "download", (_, _) => DisaAktar("PDF belgesi|*.pdf", ".pdf", (r, yol) => r.ExportToPdf(yol))));

        var bugun = saat.Bugun();
        var buAy = bugun.AyinIlkGunu();
        _ay.Doldur([.. Enumerable.Range(0, 12).Select(i => buAy.AddMonths(-i)).Select(a => (Bicim.Ay(a), a))], bugun.Day <= IlkGunler ? buAy.AddMonths(-1) : buAy);
        _yil.Doldur([.. Enumerable.Range(0, 5).Select(i => bugun.Year - i).Select(y => (y.ToString(), y))], bugun.Year);
        _araclar = new AracSatiri([_tur, _ay, _yil, _hesap]);
        _tur.SecimDegisti += (_, _) => Yenile();
        _ay.Degisti += (_, _) => Yenile();
        _yil.Degisti += (_, _) => Yenile();
        _hesap.Degisti += (_, _) => Yenile();

        _grafikKarti.Controls.Add(_grafik);
        _dagilimKarti.Controls.Add(_dagilim);
        var onizlemeKarti = new Kart { Duz = true, IcBosluk = 10 };
        onizlemeKarti.Controls.Add(_onizleme);
        _onizleme.Resize += (_, _) => { if (_rapor is not null) _onizleme.ExecCommand(PrintingSystemCommand.ZoomToPageWidth); };

        Sayfa.Satir(62, Ust);
        Sayfa.Satir(38, _araclar);
        Sayfa.DolanSatir(640, (new IkiKat(_grafikKarti, _dagilimKarti, 330), 1.15f), (onizlemeKarti, 1f));
    }

    /// <summary>Ekranda görünen rapor. Testler çıktıyı buradan alır.</summary>
    public FinansRaporu? Rapor => _rapor;

    protected override async Task YukleAsync()
    {
        var hesaplar = await _hesaplar.ListeleAsync(arsivDahil: true);
        if (hesaplar.Count > 0) _hesap.Doldur([.. hesaplar.Select(h => (h.Hesap.Ad, h.Hesap.Id))], hesaplar.Any(h => h.Hesap.Id == _hesap.Secili) ? _hesap.Secili : hesaplar[0].Hesap.Id);
        var tur = _tur.SeciliIndeks;
        _ay.Visible = tur != Yillik;
        _yil.Visible = tur == Yillik;
        _hesap.Visible = tur == HesapOzeti;
        _araclar.PerformLayout();

        var bugun = _saat.Bugun();
        var (ilk, son) = tur == Yillik ? (new DateOnly(_yil.Secili, 1, 1), new DateOnly(_yil.Secili, 12, 31)) : (_ay.Secili, _ay.Secili.AyinSonGunu());
        var veri = tur switch
        {
            Yillik => await _raporlar.YillikAsync(_yil.Secili),
            HesapOzeti when hesaplar.Count > 0 => await _raporlar.HesapOzetiAsync(_hesap.Secili, ilk, son),
            // Uyarılar yalnızca içinde bulunulan ay için anlamlıdır.
            _ => await _raporlar.AylikAsync(_ay.Secili, _ay.Secili == bugun.AyinIlkGunu() ? [.. (await _uyarilar.BulAsync()).Select(u => u.Aciklama)] : [])
        };

        var eski = _rapor;
        var (sahip, simdi) = (_oturum.Zorunlu.AdSoyad, _saat.GetLocalNow().DateTime);
        // Belge arka planda hazırlanır; bu sırada pencere donmaz.
        _rapor = await Task.Run(() =>
        {
            var rapor = new FinansRaporu(veri, sahip, simdi);
            rapor.CreateDocument();
            return rapor;
        });
        _onizleme.DocumentSource = _rapor;
        _onizleme.ExecCommand(PrintingSystemCommand.ZoomToPageWidth);
        eski?.Dispose();

        _seri = await _analiz.AylikSeriAsync(tur == Yillik ? 12 : 6, son > bugun ? bugun.AyinIlkGunu() : son);
        Grafikler.GelirGider(_grafik, _seri);
        var dagilim = await _analiz.GiderDagilimiAsync(ilk, son);
        _dagilimKarti.Not = tur == Yillik ? _yil.Text : Bicim.AyAdi(_ay.Secili);
        _dagilim.Goster([.. dagilim.Take(12).Select(d => new OranSatiri(d.Kategori, d.Tutar / dagilim[0].Tutar, Bicim.TlKisa(d.Tutar)))]);
    }

    protected override void RenkleriUygula()
    {
        if (_seri.Count > 0) Grafikler.GelirGider(_grafik, _seri);
        _onizleme.BackColor = Kart.DuzRenk;
    }

    private void DisaAktar(string suzgec, string uzanti, Action<FinansRaporu, string> yaz)
    {
        if (_rapor is not { } rapor) return;
        using var kaydet = new SaveFileDialog { Filter = suzgec, FileName = rapor.DisplayName + uzanti };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;
        Guvenli.Calistir(this, () =>
        {
            yaz(rapor, kaydet.FileName);
            Bildirim.Goster(this, "Rapor kaydedildi");
            return Task.CompletedTask;
        });
    }

    private void Yazdir() => Guvenli.Calistir(this, () =>
    {
        if (_rapor is not null) new DevExpress.XtraReports.UI.ReportPrintTool(_rapor).PrintDialog();
        return Task.CompletedTask;
    });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _rapor?.Dispose();
    }

    private sealed class GrafikKarti : Kart
    {
        public GrafikKarti() : base("Gelir ve gider") => Duz = true;

        protected override void IcerigiCiz(Graphics g, RectangleF alan) => OzetSayfasi.LejantCiz(g, Width - 20 * Olcek, 17 * Olcek, Olcek,
            ("Gider", Tema.Renkler.Gri), ("Gelir", Tema.Renkler.VurguUst));
    }
}
