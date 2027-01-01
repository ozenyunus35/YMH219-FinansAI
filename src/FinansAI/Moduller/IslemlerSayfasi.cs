using System.Globalization;
using DevExpress.LookAndFeel;
using DevExpress.Utils.Menu;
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
using FinansAI.YapayZeka.Kategori;

namespace FinansAI.Moduller;

/// <summary>Bütün gelir, gider ve transferler: solda süzülebilen liste, sağda ekleme ve düzenleme formu.</summary>
public sealed class IslemlerSayfasi : Modul
{
    private readonly IslemServisi _islemler;
    private readonly HesapServisi _hesaplar;
    private readonly KategoriServisi _kategoriler;
    private readonly TimeProvider _saat;
    private readonly GridControl _izgara;
    private readonly GridView _gorunum;
    private readonly Segment _tur = new("Tümü", "Gider", "Gelir", "Transfer") { AccessibleName = "İşlem türü" };
    private readonly SecimDugmesi<Donem> _donem = new("Dönem", "calendar-clock");
    private readonly SecimDugmesi<int?> _hesap = new("Hesap", "wallet");
    private readonly AramaKutusu _ara = new("Kayıtlarda ara");
    private readonly Kart _formKarti = new("Yeni işlem");
    private readonly IslemFormu _form;
    private readonly FisOkuyucu _fisOkuyucu;
    private readonly BenzerIslemler _benzerler;
    private readonly HapDugme _fis;
    private int? _acilacak;

    public IslemlerSayfasi(VeriOlaylari olaylar, IslemServisi islemler, HesapServisi hesaplar, KategoriServisi kategoriler, IKategoriTahminci tahminci, FisOkuyucu fisOkuyucu, BenzerIslemler benzerler, TimeProvider saat) : base(olaylar)
    {
        (_islemler, _hesaplar, _kategoriler, _saat) = (islemler, hesaplar, kategoriler, saat);
        (_fisOkuyucu, _benzerler) = (fisOkuyucu, benzerler);
        _fis = new HapDugme("Fiş oku", "scan-text", tiklaninca: (_, _) => FisMenusunuAc()) { OkGoster = true };

        Ust.Goster("İşlemler");
        Ust.Ekle(
            Dugmeler.Yan("Ekstre yükle", "file-up", (_, _) => Git(typeof(EkstreSayfasi), "")),
            _fis,
            Dugmeler.Yan("Excel'e aktar", "file-down", (_, _) => ExceleAktar()),
            Dugmeler.Ana("İşlem ekle", "plus", (_, _) => { if (FormBirakilabilir()) YeniIslem(); }));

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
            if (_form.KategoriSecimi is { } secim) BenzerlereSor(secim);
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

        AllowDrop = true;
        Sayfa.Satir(62, Ust);
        Sayfa.Satir(38, new AracSatiri([_tur, _donem, _hesap], [_ara]));
        Sayfa.DolanSatir(580, liste, new Hucre(_formKarti, Genislik: 352));
    }

    public override void Istek(string ad)
    {
        if (ad == "yeni") YeniIslem();
        else if (ad == "ornek-fis") FisiOku(() => OrnekFis.Ciz(_saat.Bugun().AddDays(-1)));
        else if (ad.StartsWith("yeni:") && DateOnly.TryParse(ad[5..], CultureInfo.InvariantCulture, out var yeniGun))
        {
            YeniIslem();
            _form.TarihiYaz(yeniGun);
        }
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
        // İstek yükleme sürerken gelirse bu tur ona dokunmaz; hemen ardından dönen tur yeni süzgeçle açar.
        var acilacak = _acilacak;
        var hesaplar = (await _hesaplar.ListeleAsync(arsivDahil: true)).Select(h => h.Hesap).ToList();
        _hesap.Doldur([("Bütün hesaplar", null), .. hesaplar.Select(h => (h.Ad, (int?)h.Id))], _hesap.Secili);
        _form.ListeleriVer(hesaplar, await _kategoriler.ListeleAsync());

        var satirlar = await _islemler.ListeleAsync(new IslemFiltresi(_donem.Secili.Baslangic, _donem.Secili.Bitis,
            _tur.SeciliIndeks switch { 1 => IslemTuru.Gider, 2 => IslemTuru.Gelir, 3 => IslemTuru.Transfer, _ => null }, _hesap.Secili, null, _ara.Metin));
        var secili = acilacak ?? _form.DuzenlenenId;
        _gorunum.FocusedRowChanged -= SatirDegisti;
        _izgara.DataSource = satirlar;
        _gorunum.FocusedRowHandle = secili is { } id && satirlar.FindIndex(s => s.Id == id) is var i and >= 0 ? _gorunum.GetRowHandle(i) : GridControl.InvalidRowHandle;
        _gorunum.FocusedRowChanged += SatirDegisti;
        _gorunum.SeciliyiVurgula(_form.DuzenlenenId is not null);
        Ust.Goster("İşlemler", satirlar.Count == 0 ? "Bu süzgeçle eşleşen işlem yok." : $"{satirlar.Count} işlem");
        if (acilacak is null || acilacak != _acilacak) return;
        _acilacak = null;
        SeciliyiDuzenle();
        _gorunum.MakeRowVisible(_gorunum.FocusedRowHandle);
    }

    /// <summary>Ok tuşlarıyla gezerken yarım form varsa ona dokunulmaz; soru yalnızca satıra tıklanınca sorulur.</summary>
    private void SatirDegisti(object? gonderen, FocusedRowChangedEventArgs e)
    {
        if (!_form.Kirli) SeciliyiDuzenle();
    }

    private void SeciliyiDuzenle()
    {
        if (_gorunum.Secili<IslemSatiri>() is not { } satir || satir.Id == _form.DuzenlenenId || !FormBirakilabilir()) return;
        _gorunum.SeciliyiVurgula(true);
        _form.Duzenle(satir);
        _formKarti.Baslik = "İşlemi düzenle";
        _formKarti.Not = satir.Kaynak switch { IslemKaynagi.Ekstre => "Ekstreden", IslemKaynagi.Abonelik => "Düzenli ödeme", IslemKaynagi.Taksit => "Taksit", _ => "" };
    }

    /// <summary>Yarım yazılmış bir işlem varsa üzerine yazmadan önce sorar.</summary>
    private bool FormBirakilabilir() =>
        !_form.Kirli || Guvenli.Onayla(this, "Formda kaydetmediğin bir işlem var.\nVazgeçip devam etmek istiyor musun?", "Kaydedilmemiş işlem");

    private void YeniIslem()
    {
        _gorunum.SeciliyiVurgula(false);
        _gorunum.FocusedRowHandle = GridControl.InvalidRowHandle;
        _formKarti.Baslik = "Yeni işlem";
        _formKarti.Not = "";
        _form.Yeni();
    }

    private void FisMenusunuAc()
    {
        var menu = new DXPopupMenu();
        menu.Items.Add(new DXMenuItem("Fotoğraf seç", (_, _) => FotografSec()));
        menu.Items.Add(new DXMenuItem("Panodaki görüntüyü oku", (_, _) => PanoyuOku()) { Enabled = Clipboard.ContainsImage() });
        menu.Items.Add(new DXMenuItem("Örnek fişle dene", (_, _) => Istek("ornek-fis")) { BeginGroup = true });
        MenuManagerHelper.ShowMenu(menu, UserLookAndFeel.Default, null, _fis, new Point(0, _fis.Height + 4));
    }

    private void FotografSec()
    {
        using var sec = new OpenFileDialog { Filter = $"Fiş fotoğrafı|{string.Join(";", FisOkuyucu.Uzantilar.Select(u => "*" + u))}", Title = "Fişin fotoğrafını seç" };
        if (sec.ShowDialog(FindForm()) == DialogResult.OK) FisiOku(() => File.OpenRead(sec.FileName));
    }

    private void PanoyuOku() => FisiOku(() =>
    {
        using var resim = Clipboard.GetImage() ?? throw new FisOkumaHatasi("Panoda bir görüntü yok.");
        var akis = new MemoryStream();
        resim.Save(akis, System.Drawing.Imaging.ImageFormat.Png);
        akis.Position = 0;
        return akis;
    });

    private void FisiOku(Func<Stream> ac) => Guvenli.Calistir(this, async () =>
    {
        if (!FormBirakilabilir()) return;
        _fis.Enabled = false;
        _formKarti.Not = "Fiş okunuyor...";
        try
        {
            using var fotograf = ac();
            var fis = await _fisOkuyucu.OkuAsync(fotograf);
            if (fis.Bos) throw new FisOkumaHatasi("Fişteki yazılar okunamadı.\nFişi düz bir yere koyup ışığı iyi bir yerde, yakından çekmeyi dene.");
            YeniIslem();
            _form.FisiYaz(fis);
            _formKarti.Not = "Fişten okundu";
            Bildirim.Goster(this, fis.Tutar is null ? "Tutar okunamadı, onu sen yaz" : "Fiş okundu, kontrol edip kaydet");
        }
        finally
        {
            _fis.Enabled = true;
            if (_formKarti.Not == "Fiş okunuyor...") _formKarti.Not = "";
        }
    });

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        if (BirakilanFotograf(e) is not null) e.Effect = DragDropEffects.Copy;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (BirakilanFotograf(e) is { } yol) FisiOku(() => File.OpenRead(yol));
    }

    private static string? BirakilanFotograf(DragEventArgs e) =>
        (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(y => FisOkuyucu.Uzantilar.Contains(Path.GetExtension(y).ToLowerInvariant()));

    private void Sil(IslemSatiri satir)
    {
        YeniIslem();
        Degistir(() => _islemler.SilAsync(satir.Id), $"{satir.Aciklama} silindi", $"{satir.Aciklama} geri geldi");
    }

    /// <summary>Kategori elle değiştiyse aynı yerin başka kategorideki kayıtları için de uygulanması önerilir.</summary>
    private void BenzerlereSor(KategoriSecimi secim) => Guvenli.Calistir(this, async () =>
    {
        var benzerler = await _benzerler.BulAsync(secim.Aciklama, secim.Tur, secim.KategoriId);
        if (benzerler.Count == 0 || IsDisposed) return;
        Bildirim.Goster(this, $"{secim.Aciklama} için {benzerler.Count} kayıt daha var", $"Hepsini {secim.Kategori} yap",
            () => Degistir(() => _islemler.TopluKategoriAsync(benzerler, secim.KategoriId), $"{benzerler.Count} kayıt {secim.Kategori} oldu"));
    });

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
