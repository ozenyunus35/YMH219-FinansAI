using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;
using FinansAI.YapayZeka;

namespace FinansAI.Moduller;

/// <summary>Kira, fatura ve abonelikler. Günü gelen ödemeler uygulama açılınca kendiliğinden işlenir.</summary>
public sealed class DuzenliOdemelerSayfasi : Modul
{
    private readonly AbonelikServisi _abonelikler;
    private readonly HesapServisi _hesaplar;
    private readonly KategoriServisi _kategoriler;
    private readonly TimeProvider _saat;
    private readonly GridControl _izgara;
    private readonly GridView _gorunum;
    private readonly HapDugme _durdur;
    private readonly HapDugme _duzenle;
    private readonly HapDugme _sil;
    private readonly Liste _yaklasan = new() { Dock = DockStyle.Fill, BosMetin = "30 gün içinde ödeme görünmüyor." };
    private readonly Kart _yaklasanKarti = new("Önümüzdeki 30 gün");
    private readonly TekrarBulucu _tekrarlar;
    private readonly Liste _oneri = new() { Dock = DockStyle.Fill, BosMetin = "Kayıtlarında eklenmemiş düzenli bir ödeme görünmüyor.", KapatIpucu = "Bunu bir daha önerme" };
    private readonly Kart _oneriKarti = new("Bunları da ekle");

    public DuzenliOdemelerSayfasi(VeriOlaylari olaylar, AbonelikServisi abonelikler, HesapServisi hesaplar, KategoriServisi kategoriler, TekrarBulucu tekrarlar, TimeProvider saat) : base(olaylar)
    {
        (_abonelikler, _hesaplar, _kategoriler, _tekrarlar, _saat) = (abonelikler, hesaplar, kategoriler, tekrarlar, saat);
        _durdur = Dugmeler.Yan("Durdur", "repeat", (_, _) => DurdurSurdur());
        _duzenle = Dugmeler.Yan("Düzenle", "pencil", (_, _) => FormuAc(_gorunum!.Secili<Satir>()?.Kayit));
        _sil = Dugmeler.Tehlikeli("Sil", "trash-2", (_, _) => Sil());
        Ust.Ekle(_duzenle, _durdur, _sil, Dugmeler.Ana("Ödeme ekle", "plus", (_, _) => FormuAc(null)));

        (_izgara, _gorunum) = Izgara.Olustur("duzenliOdemeler");
        _gorunum.Sutun(nameof(Satir.Ad), "Ad", 190);
        _gorunum.Sutun(nameof(Satir.Siklik), "Sıklık", 110, soluk: true);
        _gorunum.Sutun(nameof(Satir.Sonraki), "Sıradaki ödeme", 150, soluk: true);
        _gorunum.Sutun(nameof(Satir.Hesap), "Hesap", 150, soluk: true);
        _gorunum.Sutun(nameof(Satir.Tutar), "Tutar", 130, saga: true);
        _gorunum.CiftTiklaninca<Satir>(s => FormuAc(s.Kayit));
        _gorunum.FocusedRowChanged += (_, _) => DugmeleriAyarla();
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (_gorunum.GetRow(e.RowHandle) is Satir { Kayit.Aktif: false }) e.Appearance.ForeColor = Tema.Renkler.SilikMetin;
        };
        var liste = new Kart { Duz = true, IcBosluk = 8 };
        liste.Controls.Add(_izgara);
        _yaklasanKarti.Controls.Add(_yaklasan);
        _oneriKarti.Controls.Add(_oneri);

        Sayfa.Satir(62, Ust);
        Sayfa.DolanSatir(560, (liste, 1.9f), (new IkiKat(_yaklasanKarti, _oneriKarti, 330), 1f));
    }

    protected override async Task YukleAsync()
    {
        var kayitlar = await _abonelikler.ListeleAsync();
        var hesaplar = (await _hesaplar.ListeleAsync(arsivDahil: true)).ToDictionary(h => h.Hesap.Id, h => h.Hesap);
        Ust.Goster("Düzenli ödemeler", kayitlar.Count == 0 ? "Kiranı, faturalarını ve aboneliklerini ekle, günü gelince kendiliğinden işlensin."
            : $"{kayitlar.Count(a => a.Aktif)} ödeme ayda yaklaşık {Bicim.TlKisa(await _abonelikler.AylikToplamAsync())} tutuyor.");
        _gorunum.VeriyiYenile(kayitlar.OrderByDescending(a => a.Aktif).ThenBy(a => a.SonrakiOdeme).Select(a => new Satir(a, hesaplar.GetValueOrDefault(a.HesapId))).ToList(), s => s.Kayit.Id);
        DugmeleriAyarla();

        var yaklasan = await _abonelikler.YaklasanlarAsync(30);
        _yaklasanKarti.Not = yaklasan.Count == 0 ? "" : Bicim.TlKisa(yaklasan.Sum(y => y.Tl ?? 0));
        var bugun = _saat.Bugun();
        _yaklasan.Goster([.. yaklasan.Select(y => new ListeSatiri(y.Abonelik.Ad,
            (y.Tarih.DayNumber - bugun.DayNumber) switch { 0 => "Bugün", 1 => "Yarın", var gun => $"{Bicim.GunAy(y.Tarih)}, {gun} gün sonra" },
            Bicim.Para(y.Abonelik.Tutar, y.Birim), y.Tarih.DayNumber - bugun.DayNumber <= 3 ? Tema.Renkler.Uyari : null))]);
        await OnerileriYukleAsync(bugun);
    }

    /// <summary>Her ay tekrarladığı kayıtlardan anlaşılan ama düzenli ödeme olarak eklenmemiş giderler.</summary>
    private async Task OnerileriYukleAsync(DateOnly bugun)
    {
        var oneriler = await _tekrarlar.KayitsizOdemelerAsync();
        _oneriKarti.Not = oneriler.Count == 0 ? "" : "Her ay ödüyorsun";
        _oneri.Goster([.. oneriler.Select(t => new ListeSatiri(t.Ad, $"{t.Adet} aydır, ayda yaklaşık {Bicim.TlKisa(t.Tutar)}",
            Tiklaninca: () => FormuAc(null, new OdemeTaslagi(t.Ad, t.Tutar, t.Siradaki(bugun), t.HesapId, t.KategoriId)),
            Kapat: () => Degistir(() => _tekrarlar.KapatAsync(t), "Öneri kapatıldı")))]);
    }

    private void DugmeleriAyarla()
    {
        var secili = _gorunum.Secili<Satir>()?.Kayit;
        foreach (var d in new[] { _durdur, _duzenle, _sil }) d.Enabled = secili is not null;
        _durdur.Text = secili?.Aktif == false ? "Sürdür" : "Durdur";
        Ust.PerformLayout();
    }

    private void FormuAc(Abonelik? eski, OdemeTaslagi? taslak = null) => Guvenli.Calistir(this, async () =>
    {
        var hesaplar = (await _hesaplar.ListeleAsync()).Select(h => new ListeOgesi(h.Hesap.Id, h.Hesap.Ad)).ToList();
        if (hesaplar.Count == 0) throw new DogrulamaHatasi("Hesap", "Önce Hesaplar sayfasından bir hesap ekle.");
        var kategoriler = (await _kategoriler.ListeleAsync(KategoriTuru.Gider)).Select(k => new ListeOgesi(k.Id, k.Ad)).OrderBy(k => k.Ad, StringComparer.Create(Bicim.Tr, true)).ToList();
        FormAc(eski is null ? "Düzenli ödeme ekle" : "Düzenli ödemeyi düzenle", new DuzenliOdemeFormu(_abonelikler, hesaplar, kategoriler, _saat.Bugun(), eski, taslak));
    });

    private void DurdurSurdur()
    {
        if (_gorunum.Secili<Satir>()?.Kayit is not { } a) return;
        Degistir(() => _abonelikler.GuncelleAsync(a.Id, a.Ad, a.Tutar, a.HesapId, a.KategoriId, !a.Aktif), a.Aktif ? $"{a.Ad} durduruldu" : $"{a.Ad} yeniden başladı");
    }

    private void Sil()
    {
        if (_gorunum.Secili<Satir>()?.Kayit is not { } a) return;
        if (Guvenli.Onayla(this, $"\"{a.Ad}\" silinsin mi?\nDaha önce işlenen ödemeler kayıtlarında kalır.", "Düzenli ödemeyi sil")) Degistir(() => _abonelikler.SilAsync(a.Id), "Ödeme silindi");
    }

    private sealed class Satir(Abonelik kayit, Hesap? hesap)
    {
        public Abonelik Kayit { get; } = kayit;
        public string Ad => Kayit.Ad;
        public string Siklik => Kayit.Periyot switch { OdemePeriyodu.Haftalik => "Her hafta", OdemePeriyodu.Aylik => "Her ay", OdemePeriyodu.UcAylik => "Üç ayda bir", _ => "Her yıl" };
        public string Sonraki => Kayit.Aktif ? Bicim.Tarih(Kayit.SonrakiOdeme) : "Durduruldu";
        public string Hesap { get; } = hesap?.Ad ?? "";
        public string Tutar => Bicim.Para(Kayit.Tutar, hesap?.ParaBirimi ?? ParaBirimi.TRY);
    }
}
