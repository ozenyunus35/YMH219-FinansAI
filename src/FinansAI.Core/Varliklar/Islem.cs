using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

/// <summary>İşlemin uygulamaya nereden girdiği.</summary>
public enum IslemKaynagi
{
    Elle = 0,
    Ekstre = 1,
    Abonelik = 2,
    Taksit = 3
}

/// <summary>
/// Para hareketi. Tutar her zaman artı saklanır; hesaba artı mı eksi mi yansıyacağına
/// türetilen sınıf <see cref="HesapEtkisi"/> ile karar verir.
/// </summary>
public abstract class Islem : KullaniciyaAitVarlik
{
    private readonly List<Etiket> _etiketler = [];

    protected Islem() { }

    protected Islem(int hesapId, decimal tutar, DateOnly tarih, string aciklama, IslemKaynagi kaynak)
    {
        HesapId = hesapId;
        Kaynak = kaynak;
        Duzenle(tutar, tarih, aciklama);
    }

    public int HesapId { get; private set; }
    public decimal Tutar { get; private set; }
    public DateOnly Tarih { get; private set; }
    public string Aciklama { get; private set; } = "";
    public string? Not { get; private set; }
    public IslemKaynagi Kaynak { get; private set; }

    /// <summary>Bağlı olduğu borç silinince işlem, elle girilmiş gibi düzenlenebilir olur.</summary>
    public void BagimsizYap() => Kaynak = IslemKaynagi.Elle;

    /// <summary>Silinen borç geri getirilince işlem yeniden onun taksit ödemesi olur.</summary>
    internal void TaksiteBagla() => Kaynak = IslemKaynagi.Taksit;

    public IReadOnlyCollection<Etiket> Etiketler => _etiketler;

    /// <summary>Arayüzde gösterilen tür adı.</summary>
    public abstract string TurAdi { get; }

    /// <summary>İşlemin verilen hesabın bakiyesini ne kadar değiştirdiği.</summary>
    public abstract decimal HesapEtkisi(int hesapId);

    public void Duzenle(decimal tutar, DateOnly tarih, string aciklama)
    {
        Tutar = Dogrula.PozitifTutar(tutar, nameof(Tutar), "Tutar");
        if (tarih.Year is < 2000 or > 2100)
            throw new DogrulamaHatasi(nameof(Tarih), "Tarih 2000 ile 2100 yılları arasında olmalı.");
        Tarih = tarih;
        Aciklama = Dogrula.Metin(aciklama, nameof(Aciklama), "Açıklama", 200);
    }

    public void NotuDegistir(string? not) =>
        Not = Dogrula.SecimlikMetin(not, nameof(Not), "Not", 1000);

    public void EtiketleriDegistir(IEnumerable<Etiket> etiketler)
    {
        _etiketler.Clear();
        _etiketler.AddRange(etiketler.Distinct());
    }

    protected void HesabiDegistir(int hesapId) => HesapId = hesapId;
}

/// <summary>Kategorisi olan işlemlerin (gelir ve gider) ortak davranışı.</summary>
public abstract class KategoriliIslem : Islem
{
    protected KategoriliIslem() { }

    protected KategoriliIslem(int hesapId, decimal tutar, DateOnly tarih, string aciklama, Kategori? kategori, IslemKaynagi kaynak)
        : base(hesapId, tutar, tarih, aciklama, kaynak) => KategoriyiDegistir(kategori);

    public int? KategoriId { get; private set; }
    public Kategori? Kategori { get; private set; }

    /// <summary>Kategoriyi yapay zekâ seçtiyse 0-1 arası güveni. Kullanıcı seçtiyse ya da onayladıysa null.</summary>
    public double? TahminGuveni { get; private set; }

    protected abstract KategoriTuru BeklenenKategoriTuru { get; }

    /// <summary>Kullanıcının kendi seçimi. Yapay zekâ bu seçimlerden öğrenir.</summary>
    public void KategoriyiDegistir(Kategori? kategori)
    {
        KategoriyiAta(kategori);
        TahminGuveni = null;
    }

    /// <summary>Yapay zekânın önerisi. Kullanıcı onaylayana kadar tahmin olarak işaretli kalır.</summary>
    public void TahminiUygula(Kategori kategori, double guven)
    {
        KategoriyiAta(kategori);
        TahminGuveni = Math.Clamp(guven, 0, 1);
    }

    private void KategoriyiAta(Kategori? kategori)
    {
        if (kategori is not null && kategori.Tur != BeklenenKategoriTuru)
            throw new DogrulamaHatasi(nameof(Kategori), $"\"{kategori.Ad}\" kategorisi bu işlem türü için uygun değil.");
        Kategori = kategori;
        KategoriId = kategori is null || kategori.Id == 0 ? null : kategori.Id;
    }
}

public sealed class GelirIslemi : KategoriliIslem
{
    private GelirIslemi() { }

    public GelirIslemi(int hesapId, decimal tutar, DateOnly tarih, string aciklama, Kategori? kategori = null, IslemKaynagi kaynak = IslemKaynagi.Elle)
        : base(hesapId, tutar, tarih, aciklama, kategori, kaynak) { }

    public override string TurAdi => "Gelir";
    protected override KategoriTuru BeklenenKategoriTuru => KategoriTuru.Gelir;
    public override decimal HesapEtkisi(int hesapId) => hesapId == HesapId ? Tutar : 0;
}

public sealed class GiderIslemi : KategoriliIslem
{
    private GiderIslemi() { }

    public GiderIslemi(int hesapId, decimal tutar, DateOnly tarih, string aciklama, Kategori? kategori = null, IslemKaynagi kaynak = IslemKaynagi.Elle)
        : base(hesapId, tutar, tarih, aciklama, kategori, kaynak) { }

    public override string TurAdi => "Gider";
    protected override KategoriTuru BeklenenKategoriTuru => KategoriTuru.Gider;
    public override decimal HesapEtkisi(int hesapId) => hesapId == HesapId ? -Tutar : 0;
}

/// <summary>
/// İki hesap arasındaki para hareketi. Gelir ya da gider sayılmaz.
/// Para birimleri farklıysa karşı hesaba geçen tutar ayrıca belirtilir.
/// </summary>
public sealed class TransferIslemi : Islem
{
    private TransferIslemi() { }

    public TransferIslemi(int kaynakHesapId, int karsiHesapId, decimal tutar, DateOnly tarih, string aciklama, decimal? karsiTutar = null)
        : base(kaynakHesapId, tutar, tarih, aciklama, IslemKaynagi.Elle) =>
        HesaplariDegistir(kaynakHesapId, karsiHesapId, karsiTutar ?? tutar);

    public int KarsiHesapId { get; private set; }
    public decimal KarsiTutar { get; private set; }

    public override string TurAdi => "Transfer";

    public override decimal HesapEtkisi(int hesapId) =>
        hesapId == HesapId ? -Tutar : hesapId == KarsiHesapId ? KarsiTutar : 0;

    public void HesaplariDegistir(int kaynakHesapId, int karsiHesapId, decimal karsiTutar)
    {
        if (kaynakHesapId == karsiHesapId)
            throw new DogrulamaHatasi(nameof(KarsiHesapId), "Aynı hesaba transfer yapılamaz.");
        KarsiTutar = Dogrula.PozitifTutar(karsiTutar, nameof(KarsiTutar), "Karşı hesaba geçen tutar");
        HesabiDegistir(kaynakHesapId);
        KarsiHesapId = karsiHesapId;
    }
}

/// <summary>İşlemlere serbestçe eklenen etiket: "tatil", "iş", "ev" gibi.</summary>
public sealed class Etiket : KullaniciyaAitVarlik
{
    private Etiket() { }

    public Etiket(string ad) => Ad = Dogrula.Metin(ad, nameof(Ad), "Etiket", 30);

    public string Ad { get; private set; } = "";

    public override string ToString() => Ad;
}
