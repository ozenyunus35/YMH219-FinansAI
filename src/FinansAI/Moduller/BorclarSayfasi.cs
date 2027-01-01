using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;

namespace FinansAI.Moduller;

/// <summary>Borçlar ve alacaklar. Seçilen kaydın taksitleri sağda görünür, tıklanarak ödendi işaretlenir.</summary>
public sealed class BorclarSayfasi : Modul
{
    private readonly BorcServisi _borclar;
    private readonly HesapServisi _hesaplar;
    private readonly TimeProvider _saat;
    private readonly GridControl _izgara;
    private readonly GridView _gorunum;
    private readonly HapDugme _ode;
    private readonly HapDugme _sil;
    private readonly Kart _taksitKarti = new("Taksitler");
    private readonly Liste _taksitler = new() { Dock = DockStyle.Fill, BosMetin = "Taksitlerini görmek için bir kayıt seç." };
    private int? _seciliId;

    public BorclarSayfasi(VeriOlaylari olaylar, BorcServisi borclar, HesapServisi hesaplar, TimeProvider saat) : base(olaylar)
    {
        (_borclar, _hesaplar, _saat) = (borclar, hesaplar, saat);
        _ode = Dugmeler.Yan("Sıradaki taksidi öde", "check", (_, _) => { if (_gorunum!.Secili<Satir>()?.Kayit is { SiradakiTaksit: { } t } b) TaksitOde(b, t); });
        _sil = Dugmeler.Tehlikeli("Sil", "trash-2", (_, _) => Sil());
        Ust.Ekle(_ode, _sil, Dugmeler.Ana("Kayıt ekle", "plus", (_, _) => FormAc("Borç ya da alacak ekle", new BorcFormu(_borclar, _saat.Bugun()), "Kayıt eklendi")));

        (_izgara, _gorunum) = Izgara.Olustur("borclar");
        _gorunum.Sutun(nameof(Satir.Kim), "Kişi ya da kurum", 190);
        _gorunum.Sutun(nameof(Satir.Yon), "Tür", 90, soluk: true);
        _gorunum.Sutun(nameof(Satir.Durum), "Ödenen", 110, soluk: true);
        _gorunum.Sutun(nameof(Satir.Siradaki), "Sıradaki", 190, soluk: true);
        _gorunum.Sutun(nameof(Satir.Kalan), "Kalan", 130, saga: true);
        _gorunum.FocusedRowChanged += (_, _) => TaksitleriGoster();
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (_gorunum.GetRow(e.RowHandle) is not Satir s) return;
            if (s.Kayit.Kapandi) e.Appearance.ForeColor = Tema.Renkler.SilikMetin;
            else if (e.Column.FieldName == nameof(Satir.Siradaki) && s.Gecikti) e.Appearance.ForeColor = Tema.Renkler.Hata;
        };
        var liste = new Kart { Duz = true, IcBosluk = 12 };
        liste.Controls.Add(_izgara);
        _taksitKarti.Controls.Add(_taksitler);

        Sayfa.Satir(62, Ust);
        Sayfa.DolanSatir(480, (liste, 1.7f), (_taksitKarti, 1f));
    }

    protected override async Task YukleAsync()
    {
        var kayitlar = await _borclar.ListeleAsync();
        var (borc, alacak) = (kayitlar.Where(b => b.Yon == BorcYonu.Borcum).Sum(b => b.Kalan), kayitlar.Where(b => b.Yon == BorcYonu.Alacagim).Sum(b => b.Kalan));
        Ust.Goster("Borç ve alacak", kayitlar.Count == 0 ? "Taksitlerini ve verdiğin borçları ekle, vadesi gelince hatırlatalım."
            : $"{Bicim.TlKisa(borc)} borcun, {Bicim.TlKisa(alacak)} alacağın var.");
        var satirlar = kayitlar.OrderBy(b => b.Kapandi).ThenBy(b => b.SiradakiTaksit?.Vade).Select(b => new Satir(b, _saat.Bugun())).ToList();
        var secili = _seciliId;
        _izgara.DataSource = satirlar;
        if (satirlar.FindIndex(s => s.Kayit.Id == secili) is var i and >= 0) _gorunum.FocusedRowHandle = _gorunum.GetRowHandle(i);
        TaksitleriGoster();
    }

    private void TaksitleriGoster()
    {
        var b = _gorunum.Secili<Satir>()?.Kayit;
        _seciliId = b?.Id;
        _ode.Enabled = b is { Kapandi: false };
        _sil.Enabled = b is not null;
        _ode.Text = b?.Yon == BorcYonu.Alacagim ? "Sıradaki ödemeyi aldım" : "Sıradaki taksidi öde";
        Ust.PerformLayout();
        _taksitKarti.Baslik = b?.KisiVeyaKurum ?? "Taksitler";
        _taksitKarti.Not = b is null ? "" : $"Toplam {Bicim.TlKisa(b.Toplam)}";
        if (b is null)
        {
            _taksitler.Goster([]);
            return;
        }
        var (p, bugun) = (Tema.Renkler, _saat.Bugun());
        // Ödenmemişler önce, en son ödenen de geri alınabilsin diye listede kalır.
        var goster = b.Taksitler.OrderBy(t => t.Sira).ToList();
        var ilk = Math.Max(0, goster.FindIndex(t => !t.Odendi) - 1);
        _taksitler.Goster([.. goster.Skip(b.Kapandi ? Math.Max(0, goster.Count - 8) : ilk).Select(t => new ListeSatiri($"{t.Sira}. {(goster.Count == 1 ? "ödeme" : "taksit")}",
            t.Odendi ? $"{Bicim.Tarih(t.OdemeTarihi!.Value)} günü ödendi" : t.Gecikti(bugun) ? $"{Bicim.Tarih(t.Vade)}, gecikti" : Bicim.Tarih(t.Vade),
            Bicim.ParaSade(t.Tutar), t.Odendi ? p.Iyi : t.Gecikti(bugun) ? p.Hata : null, () => TaksitTiklandi(b, t)))]);
    }

    private void TaksitTiklandi(Borc b, Taksit t)
    {
        if (!t.Odendi)
        {
            TaksitOde(b, t);
            return;
        }
        if (Guvenli.Onayla(this, $"{t.Sira}. taksidin ödemesi geri alınsın mı?\nBu ödeme için açılan işlem de silinir.", "Ödemeyi geri al", "Geri al"))
            Degistir(() => _borclar.OdemeyiGeriAlAsync(b.Id, t.Sira), "Ödeme geri alındı");
    }

    private void TaksitOde(Borc b, Taksit t) => Guvenli.Calistir(this, async () =>
    {
        var hesaplar = (await _hesaplar.ListeleAsync()).Where(h => h.Hesap.ParaBirimi == ParaBirimi.TRY).Select(h => new ListeOgesi(h.Hesap.Id, h.Hesap.Ad)).ToList();
        FormAc($"{b.KisiVeyaKurum}, {t.Sira}. taksit ({Bicim.Tl(t.Tutar)})", new TaksitFormu(_borclar, b, t, hesaplar), "Ödeme işlendi");
    });

    private void Sil()
    {
        if (_gorunum.Secili<Satir>()?.Kayit is not { } b) return;
        if (Guvenli.Onayla(this, $"\"{b.KisiVeyaKurum}\" kaydı ve taksitleri silinsin mi?", "Kaydı sil", "Sil")) Degistir(() => _borclar.SilAsync(b.Id), "Kayıt silindi", "Kayıt geri geldi");
    }

    private sealed class Satir(Borc kayit, DateOnly bugun)
    {
        public Borc Kayit { get; } = kayit;
        public bool Gecikti => Kayit.SiradakiTaksit?.Gecikti(bugun) == true;
        public string Kim => Kayit.KisiVeyaKurum;
        public string Yon => Kayit.Yon == BorcYonu.Borcum ? "Borç" : "Alacak";
        public string Durum => $"{Kayit.Taksitler.Count(t => t.Odendi)} / {Kayit.Taksitler.Count}";
        public string Siradaki => Kayit.SiradakiTaksit is { } t ? $"{Bicim.GunAy(t.Vade)}, {Bicim.TlKisa(t.Tutar)}" : "Kapandı";
        public string Kalan => Bicim.ParaSade(Kayit.Kalan);
    }
}
