using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;

namespace FinansAI.Formlar;

/// <summary>Kullanıcının bir işlem için elle seçtiği kategori.</summary>
public sealed record KategoriSecimi(string Aciklama, IslemTuru Tur, int KategoriId, string Kategori);

/// <summary>
/// İşlem ekleme ve düzenleme. Açıklama yazılırken yapay zekâ kategoriyi önerir;
/// kullanıcı kendisi bir kategori seçtiyse öneri onun seçimini değiştirmez.
/// </summary>
public sealed class IslemFormu : KayitFormu
{
    private static readonly IslemTuru[] _turler = [IslemTuru.Gider, IslemTuru.Gelir, IslemTuru.Transfer];

    private readonly IslemServisi _islemler;
    private readonly IKategoriTahminci _tahminci;
    private readonly DateOnly _bugun;
    private readonly Segment _tur;
    private readonly TextEdit _tutar;
    private readonly TextEdit _aciklama;
    private readonly LookUpEdit _kategori;
    private readonly LookUpEdit _hesap;
    private readonly LookUpEdit _karsi;
    private readonly TextEdit _karsiTutar;
    private readonly DateEdit _tarih;
    private readonly TextEdit _etiketler;
    private readonly HapDugme _sil;
    private readonly System.Windows.Forms.Timer _bekleme = new() { Interval = 350 };

    private IReadOnlyList<Hesap> _hesaplar = [];
    private IReadOnlyList<Kategori> _kategoriler = [];
    private IslemSatiri? _duzenlenen;
    private bool _dolduruluyor;
    private bool _kategoriElle;

    public IslemFormu(IslemServisi islemler, IKategoriTahminci tahminci, DateOnly bugun)
    {
        (_islemler, _tahminci, _bugun) = (islemler, tahminci, bugun);
        _tur = SecimCubugu("tur", 0, "Gider", "Gelir", "Transfer");
        _tutar = Tutar("txtTutar", "Tutar");
        _tarih = Tarih("tarih", "Tarih", bugun);
        _aciklama = Metin("txtAciklama", "Açıklama", ipucu: "Örneğin market alışverişi", enFazla: 200);
        _kategori = Liste("lstKategori", "Kategori", [], null, "Kategorisiz");
        _hesap = Liste("lstHesap", "Hesap", [], null);
        _karsi = Liste("lstKarsiHesap", "Gideceği hesap", [], null);
        _karsiTutar = Tutar("txtKarsiTutar", "Hesaba geçen tutar");
        _etiketler = Metin("txtEtiketler", "Etiketler", ipucu: "Virgülle ayır", enFazla: 200);
        _sil = Dugmeler.SimgeDugmesi("Bu işlemi sil", "trash-2", (_, _) => SilIstendi?.Invoke(this, EventArgs.Empty), DugmeTuru.Tehlikeli);
        _sil.Name = "btnSil";
        YanYana(_tutar, _tarih);
        YanYana(_karsi, _karsiTutar);
        Tamamla("Kaydet", _sil);

        _tur.SecimDegisti += (_, _) => TureGoreDuzenle();
        _hesap.EditValueChanged += (_, _) => KarsiTutariDuzenle();
        _karsi.EditValueChanged += (_, _) => KarsiTutariDuzenle();
        _kategori.EditValueChanged += (_, _) => { if (!_dolduruluyor) _kategoriElle = true; };
        _aciklama.EditValueChanged += (_, _) => { _bekleme.Stop(); if (!_dolduruluyor) _bekleme.Start(); };
        _bekleme.Tick += (_, _) => { _bekleme.Stop(); KategoriOner(); };
    }

    /// <summary>Formdaki kaydı silme düğmesine basılınca. Onayı sayfa ister.</summary>
    public event EventHandler? SilIstendi;

    /// <summary>Son kayıtta kullanıcının kendi seçtiği kategori; seçmediyse null.</summary>
    public KategoriSecimi? KategoriSecimi { get; private set; }

    public int? DuzenlenenId => _duzenlenen?.Id;

    /// <summary>Formda kaydedilmemiş bir şey yazılı mı?</summary>
    public bool Kirli => _duzenlenen is { } d
        ? _tutar.EditValue is not decimal tutar || tutar != Math.Abs(d.Tutar) || _aciklama.Text.Trim() != d.Aciklama || _hesap.EditValue as int? != d.HesapId
            || (d.Tur != IslemTuru.Transfer && _kategori.EditValue as int? != d.KategoriId) || _etiketler.Text.Trim() != d.Etiketler || TarihOku(_tarih) != d.Tarih
        : _tutar.EditValue is decimal and > 0 || _aciklama.Text.Trim().Length > 0;

    /// <summary>Hesap ve kategori listelerini yeniler; formdaki seçimler korunur. Arşivlenmiş hesap yalnızca düzenlenen kayıt ona aitse listelenir.</summary>
    public void ListeleriVer(IReadOnlyList<Hesap> hesaplar, IReadOnlyList<Kategori> kategoriler)
    {
        (_hesaplar, _kategoriler) = (hesaplar, kategoriler);
        Dolduruluyorken(() =>
        {
            HesaplariDoldur(_hesap.EditValue as int?, _karsi.EditValue as int?);
            KategorileriDoldur(_kategori.EditValue as int?);
        });
        TureGoreDuzenle();
    }

    /// <summary>Formu boşaltır. Hesap ve tarih, art arda kayıt girmek kolay olsun diye korunur.</summary>
    public void Yeni()
    {
        _duzenlenen = null;
        _kategoriElle = false;
        Dolduruluyorken(() =>
        {
            HesaplariDoldur(_hesap.EditValue as int?, null);
            _tutar.EditValue = _karsiTutar.EditValue = null;
            _aciklama.Text = _etiketler.Text = "";
            _kategori.EditValue = null;
            if (_tarih.EditValue is null) _tarih.EditValue = _bugun.Zaman();
        });
        TureGoreDuzenle();
        _tutar.Select();
    }

    /// <summary>Fişten okunanları yeni bir gider olarak yazar. Okunamayan alan boş kalır, kaydetmek kullanıcıya kalır.</summary>
    public void FisiYaz(FisBilgisi fis)
    {
        Yeni();
        _tur.Sec(Array.IndexOf(_turler, IslemTuru.Gider));
        _tutar.EditValue = fis.Tutar;
        if (fis.Tarih is { } tarih) TarihiYaz(tarih);
        // Açıklama en son yazılır; kategori önerisi bu yazıyla başlar.
        _aciklama.Text = fis.Isyeri ?? "";
    }

    public void TarihiYaz(DateOnly tarih) => _tarih.EditValue = tarih.Zaman();

    /// <summary>Formu hesaplar arası aktarıma çevirir.</summary>
    public void TransferSec() => _tur.Sec(Array.IndexOf(_turler, IslemTuru.Transfer));

    public void Duzenle(IslemSatiri satir)
    {
        _duzenlenen = satir;
        _kategoriElle = true;
        Dolduruluyorken(() =>
        {
            _tur.SeciliIndeks = Array.IndexOf(_turler, satir.Tur);
            KategorileriDoldur(satir.KategoriId);
            _tutar.EditValue = Math.Abs(satir.Tutar);
            _aciklama.Text = satir.Aciklama;
            HesaplariDoldur(satir.HesapId, satir.KarsiHesapId);
            _karsiTutar.EditValue = satir.KarsiTutar;
            _tarih.EditValue = satir.Tarih.Zaman();
            _etiketler.Text = satir.Etiketler;
        });
        TureGoreDuzenle();
    }

    protected override async Task KaydetAsync()
    {
        var tur = _turler[_tur.SeciliIndeks];
        var girdi = new IslemGirdisi(tur, NumaraOku(_hesap, "Hesap seç."), TutarOku(_tutar, "Tutarı"), TarihOku(_tarih), _aciklama.Text.Trim(),
            tur == IslemTuru.Transfer ? null : _kategori.EditValue as int?,
            tur == IslemTuru.Transfer ? NumaraOku(_karsi, "Paranın gideceği hesabı seç.") : null,
            Gorunur(_karsiTutar) ? TutarOku(_karsiTutar, "Karşı hesaba geçen tutarı") : null,
            _duzenlenen?.Not, _etiketler.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (_duzenlenen is { } eski) await _islemler.GuncelleAsync(eski.Id, girdi);
        else await _islemler.EkleAsync(girdi);
        var secildi = _duzenlenen is { } onceki ? onceki.KategoriId != girdi.KategoriId : _kategoriElle;
        KategoriSecimi = secildi && girdi.KategoriId is { } id ? new KategoriSecimi(girdi.Aciklama, tur, id, _kategoriler.First(k => k.Id == id).Ad) : null;
    }

    private void TureGoreDuzenle()
    {
        var transfer = _turler[_tur.SeciliIndeks] == IslemTuru.Transfer;
        Goster(_kategori, !transfer);
        Goster(_karsi, transfer);
        EtiketYaz(_hesap, transfer ? "Paranın çıkacağı hesap" : "Hesap");
        if (!_dolduruluyor && !transfer) Dolduruluyorken(() => KategorileriDoldur(_kategori.EditValue as int?));
        KarsiTutariDuzenle();
        _sil.Visible = _duzenlenen is not null;
        PerformLayout();
    }

    /// <summary>Karşı tutar yalnızca iki hesabın para birimi farklıysa sorulur.</summary>
    private void KarsiTutariDuzenle()
    {
        var transfer = _turler[_tur.SeciliIndeks] == IslemTuru.Transfer;
        Goster(_karsiTutar, transfer && Birim(_hesap) is { } a && Birim(_karsi) is { } b && a != b);

        ParaBirimi? Birim(LookUpEdit kutu) => _hesaplar.FirstOrDefault(h => h.Id == kutu.EditValue as int?)?.ParaBirimi;
    }

    private void HesaplariDoldur(int? hesap, int? karsi)
    {
        ListeOgesi[] ogeler = [.. _hesaplar.Where(h => !h.Arsivlendi || h.Id == _duzenlenen?.HesapId || h.Id == _duzenlenen?.KarsiHesapId).Select(h => new ListeOgesi(h.Id, h.Arsivlendi ? $"{h.Ad} (arşivde)" : h.Ad))];
        ListeyiDoldur(_hesap, ogeler, ogeler.Any(o => o.Id == hesap) ? hesap : ogeler.FirstOrDefault()?.Id);
        ListeyiDoldur(_karsi, ogeler, ogeler.Any(o => o.Id == karsi) ? karsi : null);
    }

    private void KategorileriDoldur(int? secili)
    {
        var tur = _turler[_tur.SeciliIndeks] == IslemTuru.Gelir ? KategoriTuru.Gelir : KategoriTuru.Gider;
        ListeOgesi[] ogeler = [.. _kategoriler.Where(k => k.Tur == tur).Select(k => new ListeOgesi(k.Id, k.UstKategori is { } ust ? $"{ust.Ad} › {k.Ad}" : k.Ad)).OrderBy(o => o.Ad, StringComparer.Create(Bicim.Tr, true))];
        ListeyiDoldur(_kategori, ogeler, ogeler.Any(o => o.Id == secili) ? secili : null);
    }

    private void KategoriOner()
    {
        var tur = _turler[_tur.SeciliIndeks];
        if (_kategoriElle || tur == IslemTuru.Transfer || _aciklama.Text.Trim().Length < 3) return;
        var kategoriTuru = tur == IslemTuru.Gelir ? KategoriTuru.Gelir : KategoriTuru.Gider;
        var tahmin = _tahminci.TahminEt(_aciklama.Text, kategoriTuru);
        var kategori = tahmin is null ? null : _kategoriler.FirstOrDefault(k => k.Tur == kategoriTuru && k.Ad == tahmin.KategoriAdi);
        Dolduruluyorken(() => _kategori.EditValue = kategori?.Id);
        EtiketYaz(_kategori, kategori is null ? "Kategori" : $"Kategori (yapay zekâ önerdi, %{tahmin!.Guven * 100:N0} emin)");
    }

    private void Dolduruluyorken(Action isler)
    {
        _dolduruluyor = true;
        try { isler(); }
        finally { _dolduruluyor = false; }
        if (_kategoriElle || _aciklama.Text.Length == 0) EtiketYaz(_kategori, "Kategori");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _bekleme.Dispose();
        base.Dispose(disposing);
    }
}
