using DevExpress.XtraEditors;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;

namespace FinansAI.Formlar;

/// <summary>Bir kategoriye aylık sınır koyma. Aynı kategoride sınır varsa üzerine yazar.</summary>
public sealed class ButceFormu : KayitFormu
{
    private readonly ButceServisi _butceler;
    private readonly DateOnly _ay;
    private readonly LookUpEdit _kategori;
    private readonly TextEdit _limit;
    private readonly SpinEdit _uyari;

    public ButceFormu(ButceServisi butceler, DateOnly ay, IReadOnlyCollection<ListeOgesi> kategoriler, ButceSatiri? eski = null)
    {
        (_butceler, _ay) = (butceler, ay);
        _kategori = Liste("lstKategori", "Kategori", kategoriler, eski?.KategoriId);
        _kategori.Enabled = eski is null;
        _limit = Tutar("txtLimit", "Aylık sınır (TL)", eski?.Limit);
        _uyari = Sayi("uyari", "Sınırın yüzde kaçında uyarılsın? (%)", eski?.UyariYuzdesi ?? 80, 1, 100);
        Tamamla(eski is null ? "Bütçeyi ekle" : "Kaydet");
    }

    protected override Task KaydetAsync() =>
        _butceler.KaydetAsync(NumaraOku(_kategori, "Kategori seç."), _ay.Year, _ay.Month, TutarOku(_limit, "Sınırı"), (int)_uyari.Value);
}

/// <summary>Birikim hedefi ekleme ve düzenleme.</summary>
public sealed class HedefFormu : KayitFormu
{
    private readonly HedefServisi _hedefler;
    private readonly Hedef? _eski;
    private readonly TextEdit _ad;
    private readonly TextEdit _tutar;
    private readonly DateEdit _tarih;

    public HedefFormu(HedefServisi hedefler, Hedef? eski = null)
    {
        (_hedefler, _eski) = (hedefler, eski);
        _ad = Metin("txtAd", "Ne için biriktiriyorsun?", eski?.Ad, "Örneğin yaz tatili", 60);
        _tutar = Tutar("txtTutar", "Hedef tutar (TL)", eski?.HedefTutar);
        _tarih = Tarih("tarih", "Ne zamana kadar? (isteğe bağlı)", eski?.SonTarih, bosOlabilir: true);
        Tamamla(eski is null ? "Hedefi ekle" : "Kaydet");
    }

    protected override Task KaydetAsync()
    {
        var son = _tarih.EditValue is null ? (DateOnly?)null : TarihOku(_tarih);
        var tutar = TutarOku(_tutar, "Hedef tutarı");
        return _eski is null
            ? _hedefler.EkleAsync(_ad.Text.Trim(), tutar, son, "#F59E0B")
            : _hedefler.GuncelleAsync(_eski.Id, _ad.Text.Trim(), tutar, son, _eski.Renk);
    }
}

/// <summary>Hedefe para ekleme ya da hedeften çekme.</summary>
public sealed class KatkiFormu : KayitFormu
{
    private readonly HedefServisi _hedefler;
    private readonly Hedef _hedef;
    private readonly Segment _yon;
    private readonly TextEdit _tutar;

    public KatkiFormu(HedefServisi hedefler, Hedef hedef, decimal? oneri)
    {
        (_hedefler, _hedef) = (hedefler, hedef);
        _yon = SecimCubugu("yon", 0, "Ekle", "Çek");
        _tutar = Tutar("txtTutar", "Tutar (TL)", oneri);
        Tamamla("Onayla");
    }

    protected override Task KaydetAsync()
    {
        var tutar = TutarOku(_tutar, "Tutarı");
        return _hedefler.KatkiEkleAsync(_hedef.Id, _yon.SeciliIndeks == 0 ? tutar : -tutar);
    }
}

/// <summary>Alınması düşünülen bir şeyin nakit akışına etkisini denemek için. Hiçbir şey kaydetmez.</summary>
public sealed class DenemeFormu : KayitFormu
{
    private readonly Action<DenemeHarcama> _dene;
    private readonly TextEdit _ad;
    private readonly TextEdit _tutar;
    private readonly SpinEdit _taksit;
    private readonly DateEdit _tarih;

    public DenemeFormu(DateOnly bugun, Action<DenemeHarcama> dene)
    {
        _dene = dene;
        _ad = Metin("txtAd", "Ne almayı düşünüyorsun?", ipucu: "Örneğin telefon", enFazla: 40);
        _tutar = Tutar("txtTutar", "Tutar (TL)");
        _taksit = Sayi("taksit", "Kaç taksit?", 1, 1, 36);
        _tarih = Tarih("tarih", "İlk ödeme günü", bugun);
        YanYana(_taksit, _tarih);
        Tamamla("Etkisini göster");
    }

    protected override Task KaydetAsync()
    {
        var ad = _ad.Text.Trim();
        var tutar = TutarOku(_tutar, "Tutarı");
        if (tutar <= 0) throw new DogrulamaHatasi("Tutar", "Tutar sıfırdan büyük olmalı.");
        _dene(new DenemeHarcama(ad.Length == 0 ? "Denenen harcama" : ad, tutar, TarihOku(_tarih), (int)_taksit.Value));
        return Task.CompletedTask;
    }
}

/// <summary>Formu önceden doldurmak için, kayıtlardan bulunan bir ödeme.</summary>
public sealed record OdemeTaslagi(string Ad, decimal Tutar, DateOnly Tarih, int HesapId, int? KategoriId);

/// <summary>Kira, abonelik ve fatura gibi tekrarlayan ödemeler.</summary>
public sealed class DuzenliOdemeFormu : KayitFormu
{
    private readonly AbonelikServisi _abonelikler;
    private readonly Abonelik? _eski;
    private readonly TextEdit _ad;
    private readonly TextEdit _tutar;
    private readonly ImageComboBoxEdit _periyot;
    private readonly DateEdit _ilk;
    private readonly LookUpEdit _hesap;
    private readonly LookUpEdit _kategori;

    public DuzenliOdemeFormu(AbonelikServisi abonelikler, IReadOnlyCollection<ListeOgesi> hesaplar, IReadOnlyCollection<ListeOgesi> kategoriler, DateOnly bugun, Abonelik? eski = null, OdemeTaslagi? taslak = null)
    {
        (_abonelikler, _eski) = (abonelikler, eski);
        _ad = Metin("txtAd", "Ad", eski?.Ad ?? taslak?.Ad, "Örneğin kira", 60);
        _tutar = Tutar("txtTutar", "Tutar", eski?.Tutar ?? taslak?.Tutar);
        _periyot = Secim("periyot", "Ne sıklıkla?", eski?.Periyot ?? OdemePeriyodu.Aylik,
            ("Her hafta", OdemePeriyodu.Haftalik), ("Her ay", OdemePeriyodu.Aylik), ("Üç ayda bir", OdemePeriyodu.UcAylik), ("Her yıl", OdemePeriyodu.Yillik));
        _ilk = Tarih("tarih", "Sıradaki ödeme günü", eski?.SonrakiOdeme ?? taslak?.Tarih ?? bugun);
        _hesap = Liste("lstHesap", "Hangi hesaptan?", hesaplar, eski?.HesapId ?? taslak?.HesapId ?? hesaplar.FirstOrDefault()?.Id);
        _kategori = Liste("lstKategori", "Kategori", kategoriler, eski?.KategoriId ?? taslak?.KategoriId, "Kategorisiz");
        Tamamla(eski is null ? "Ödemeyi ekle" : "Kaydet");
        // Ödeme düzeni değişirse geçmişte işlenen ödemeler yanlış olur; yeni düzen için yeni kayıt açılır.
        if (eski is not null) foreach (var alan in new Control[] { _periyot, _ilk }) Goster(alan, false);
    }

    protected override Task KaydetAsync()
    {
        var (ad, tutar, hesap, kategori) = (_ad.Text.Trim(), TutarOku(_tutar, "Tutarı"), NumaraOku(_hesap, "Hesap seç."), _kategori.EditValue as int?);
        return _eski is null
            ? _abonelikler.EkleAsync(ad, tutar, (OdemePeriyodu)_periyot.EditValue, TarihOku(_ilk), hesap, kategori)
            : _abonelikler.GuncelleAsync(_eski.Id, ad, tutar, hesap, kategori, _eski.Aktif);
    }
}

/// <summary>Borç ya da alacak ekleme. Taksitler eşit bölünür.</summary>
public sealed class BorcFormu : KayitFormu
{
    private readonly BorcServisi _borclar;
    private readonly Segment _yon;
    private readonly TextEdit _kim;
    private readonly TextEdit _toplam;
    private readonly SpinEdit _taksit;
    private readonly DateEdit _vade;
    private readonly TextEdit _aciklama;

    public BorcFormu(BorcServisi borclar, DateOnly bugun)
    {
        _borclar = borclar;
        _yon = SecimCubugu("yon", 0, "Borcum var", "Alacağım var");
        _kim = Metin("txtKim", "Kime?", ipucu: "Kişi ya da kurum", enFazla: 100);
        _toplam = Tutar("txtToplam", "Toplam tutar (TL)");
        _taksit = Sayi("taksit", "Kaç taksit?", 1, 1, 120);
        _vade = Tarih("vade", "İlk ödeme günü", bugun.AddMonths(1));
        _aciklama = Metin("txtAciklama", "Not (isteğe bağlı)", enFazla: 200);
        YanYana(_taksit, _vade);
        Tamamla("Kaydı ekle");
        _yon.SecimDegisti += (_, _) => EtiketYaz(_kim, _yon.SeciliIndeks == 0 ? "Kime?" : "Kimden?");
    }

    protected override Task KaydetAsync() => _borclar.EkleAsync(new Borc(_kim.Text.Trim(), _yon.SeciliIndeks == 0 ? BorcYonu.Borcum : BorcYonu.Alacagim,
        TutarOku(_toplam, "Toplam tutarı"), (int)_taksit.Value, TarihOku(_vade), string.IsNullOrWhiteSpace(_aciklama.Text) ? null : _aciklama.Text.Trim()));
}

/// <summary>Sıradaki taksidin hangi hesaptan ödeneceği.</summary>
public sealed class TaksitFormu : KayitFormu
{
    private readonly BorcServisi _borclar;
    private readonly Borc _borc;
    private readonly Taksit _taksit;
    private readonly LookUpEdit _hesap;

    public TaksitFormu(BorcServisi borclar, Borc borc, Taksit taksit, IReadOnlyCollection<ListeOgesi> hesaplar)
    {
        (_borclar, _borc, _taksit) = (borclar, borc, taksit);
        _hesap = Liste("lstHesap", borc.Yon == BorcYonu.Borcum ? "Hangi hesaptan ödendi?" : "Hangi hesaba geldi?", hesaplar, hesaplar.FirstOrDefault()?.Id);
        Tamamla(borc.Yon == BorcYonu.Borcum ? "Ödendi olarak işaretle" : "Alındı olarak işaretle");
    }

    protected override Task KaydetAsync() => _borclar.TaksitOdeAsync(_borc.Id, _taksit.Sira, NumaraOku(_hesap, "Hesap seç."));
}
