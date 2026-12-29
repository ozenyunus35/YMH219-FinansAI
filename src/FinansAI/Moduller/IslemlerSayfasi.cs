using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;

namespace FinansAI.Moduller;

/// <summary>Bütün gelir, gider ve transferler: solda süzülebilen liste, sağda ekleme ve düzenleme formu.</summary>
public sealed class IslemlerSayfasi : Modul
{
    private readonly IslemServisi _islemler;
    private readonly HesapServisi _hesaplar;
    private readonly KategoriServisi _kategoriler;
    private readonly GridControl _izgara;
    private readonly GridView _gorunum;
    private readonly Segment _tur = new("Tümü", "Gider", "Gelir", "Transfer") { AccessibleName = "İşlem türü" };
    private readonly SecimDugmesi<Donem> _donem = new("Dönem", "calendar-clock");
    private readonly SecimDugmesi<int?> _hesap = new("Hesap", "wallet");
    private readonly AramaKutusu _ara = new("Açıklama, kategori, etiket ara");
    private readonly Kart _formKarti = new("Yeni işlem");
    private readonly IslemFormu _form;
    private int? _acilacak;

    public IslemlerSayfasi(VeriOlaylari olaylar, IslemServisi islemler, HesapServisi hesaplar, KategoriServisi kategoriler, IKategoriTahminci tahminci, TimeProvider saat) : base(olaylar)
    {
        (_islemler, _hesaplar, _kategoriler) = (islemler, hesaplar, kategoriler);

        Ust.Goster("İşlemler");
        Ust.Ekle(
            Dugmeler.Yan("Ekstre yükle", "file-up", (_, _) => Git(typeof(EkstreSayfasi), "")),
            Dugmeler.Yan("Excel", "file-down", (_, _) => ExceleAktar()),
            Dugmeler.Ana("İşlem ekle", "plus", (_, _) => YeniIslem()));

        (_izgara, _gorunum) = Izgara.Olustur("islemler");
        _gorunum.Sutun(nameof(IslemSatiri.Tarih), "Tarih", 96, "dd.MM.yyyy", sabit: true, soluk: true);
        _gorunum.Sutun(nameof(IslemSatiri.Aciklama), "Açıklama", 230);
        _gorunum.Sutun(nameof(IslemSatiri.Kategori), "Kategori", 190).EtiketYap(nameof(IslemSatiri.KategoriRengi));
        _gorunum.Sutun(nameof(IslemSatiri.Hesap), "Hesap", 170, soluk: true);
        var tutar = _gorunum.Sutun(nameof(IslemSatiri.Tutar), "Tutar", 136, saga: true, sabit: true);
        _gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.ListSourceRowIndex < 0 || _gorunum.GetRow(_gorunum.GetRowHandle(e.ListSourceRowIndex)) is not IslemSatiri s) return;
            if (e.Column == tutar) e.DisplayText = Bicim.Para(s.Tutar, s.ParaBirimi);
            else if (e.Column.FieldName == nameof(IslemSatiri.Hesap) && s.KarsiHesap is not null) e.DisplayText = $"{s.Hesap} › {s.KarsiHesap}";
        };
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (e.Column == tutar && _gorunum.GetRow(e.RowHandle) is IslemSatiri { Tur: IslemTuru.Gelir }) e.Appearance.ForeColor = Tema.Renkler.Iyi;
        };
        _gorunum.RowClick += (_, _) => SeciliyiDuzenle();
        _gorunum.FocusedRowChanged += SatirDegisti;
        _izgara.ProcessGridKey += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && _gorunum.Secili<IslemSatiri>() is { } s) Sil(s);
        };

        _form = new IslemFormu(islemler, tahminci, saat.Bugun()) { Dock = DockStyle.Fill };
        _form.Kaydedildi += (_, _) =>
        {
            var yeni = _form.DuzenlenenId is null;
            Degistir(() => Task.CompletedTask, yeni ? "İşlem eklendi" : "İşlem güncellendi");
            YeniIslem();
        };
        _form.SilIstendi += (_, _) => { if (_gorunum.Secili<IslemSatiri>() is { } s) Sil(s); };
        _formKarti.Controls.Add(_form);

        var liste = new Kart { Duz = true, IcBosluk = 8 };
        liste.Controls.Add(_izgara);

        _donem.Doldur(Donem.Secenekler(saat.Bugun()), Donem.Secenekler(saat.Bugun())[0].Deger);
        _hesap.Doldur([("Bütün hesaplar", null)], null);
        _tur.SecimDegisti += (_, _) => Yenile();
        _donem.Degisti += (_, _) => Yenile();
        _hesap.Degisti += (_, _) => Yenile();
        _ara.Aranan += (_, _) => Yenile();

        Sayfa.Satir(62, Ust);
        Sayfa.Satir(38, new AracSatiri([_tur, _donem, _hesap], [_ara]));
        Sayfa.DolanSatir(610, liste, new Hucre(_formKarti, Genislik: 352));
    }

    public override void Istek(string ad)
    {
        if (ad == "yeni") YeniIslem();
        else if (ad == "transfer")
        {
            YeniIslem();
            _form.TransferSec();
        }
        else if (ad.StartsWith("islem:") && int.TryParse(ad[6..], out var id))
        {
            // Aranan kayıt başka bir dönemde olabilir; bu yüzden süzgeçler açılır.
            _acilacak = id;
            _tur.SeciliIndeks = 0;
            _hesap.Ayarla(null);
            _ara.Metin = "";
            _donem.Ayarla(new Donem("Bütün zamanlar", null, null));
            Yenile();
        }
        else if (ad.StartsWith("hesap:") && int.TryParse(ad[6..], out var hesap))
        {
            _hesap.Ayarla(hesap);
            Yenile();
        }
    }

    protected override async Task YukleAsync()
    {
        var hesaplar = (await _hesaplar.ListeleAsync(arsivDahil: true)).Select(h => h.Hesap).ToList();
        _hesap.Doldur([("Bütün hesaplar", null), .. hesaplar.Select(h => (h.Ad, (int?)h.Id))], _hesap.Secili);
        _form.ListeleriVer([.. hesaplar.Where(h => !h.Arsivlendi)], await _kategoriler.ListeleAsync());

        var satirlar = await _islemler.ListeleAsync(new IslemFiltresi(_donem.Secili.Baslangic, _donem.Secili.Bitis,
            _tur.SeciliIndeks switch { 1 => IslemTuru.Gider, 2 => IslemTuru.Gelir, 3 => IslemTuru.Transfer, _ => null }, _hesap.Secili, null, _ara.Metin));
        var secili = _acilacak ?? _form.DuzenlenenId;
        _gorunum.FocusedRowChanged -= SatirDegisti;
        _izgara.DataSource = satirlar;
        _gorunum.FocusedRowHandle = secili is { } id && satirlar.FindIndex(s => s.Id == id) is var i and >= 0 ? _gorunum.GetRowHandle(i) : GridControl.InvalidRowHandle;
        _gorunum.FocusedRowChanged += SatirDegisti;
        _gorunum.SeciliyiVurgula(_form.DuzenlenenId is not null);
        Ust.Goster("İşlemler", satirlar.Count == 0 ? "Bu süzgeçle eşleşen kayıt yok." : $"{satirlar.Count} kayıt");
        if (_acilacak is null) return;
        _acilacak = null;
        SeciliyiDuzenle();
        _gorunum.MakeRowVisible(_gorunum.FocusedRowHandle);
    }

    private void SatirDegisti(object? gonderen, FocusedRowChangedEventArgs e) => SeciliyiDuzenle();

    private void SeciliyiDuzenle()
    {
        if (_gorunum.Secili<IslemSatiri>() is not { } satir || satir.Id == _form.DuzenlenenId) return;
        _gorunum.SeciliyiVurgula(true);
        _form.Duzenle(satir);
        _formKarti.Baslik = "İşlemi düzenle";
        _formKarti.Not = satir.Kaynak switch { IslemKaynagi.Ekstre => "Ekstreden", IslemKaynagi.Abonelik => "Düzenli ödeme", IslemKaynagi.Taksit => "Taksit", _ => "" };
    }

    private void YeniIslem()
    {
        _gorunum.SeciliyiVurgula(false);
        _gorunum.FocusedRowHandle = GridControl.InvalidRowHandle;
        _formKarti.Baslik = "Yeni işlem";
        _formKarti.Not = "";
        _form.Yeni();
    }

    private void Sil(IslemSatiri satir)
    {
        if (!Guvenli.Onayla(this, $"{Bicim.Tarih(satir.Tarih)} tarihli {satir.Aciklama} ({Bicim.Para(satir.Tutar, satir.ParaBirimi)}) silinsin mi?\nBu işlem geri alınamaz.", "İşlemi sil")) return;
        YeniIslem();
        Degistir(() => _islemler.SilAsync(satir.Id), "İşlem silindi");
    }

    private void ExceleAktar()
    {
        using var kaydet = new SaveFileDialog { Filter = "Excel dosyası|*.xlsx", FileName = $"FinansAI işlemler, {_donem.Text}.xlsx" };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;
        Guvenli.Calistir(this, () =>
        {
            _gorunum.ExportToXlsx(kaydet.FileName);
            Bildirim.Goster(this, "Excel dosyası kaydedildi");
            return Task.CompletedTask;
        });
    }
}
