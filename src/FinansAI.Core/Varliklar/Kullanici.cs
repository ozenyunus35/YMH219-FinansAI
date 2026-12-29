using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum KullaniciRolu
{
    Standart = 0,
    Yonetici = 1
}

/// <summary>Uygulamaya giriş yapan kişi. Parolanın kendisi hiçbir zaman saklanmaz.</summary>
public sealed class Kullanici : TemelVarlik
{
    /// <summary>Hesap bu kadar hatalı denemeden sonra geçici olarak kilitlenir.</summary>
    public const int KilitEsigi = 5;

    private static readonly TimeSpan _enUzunKilit = TimeSpan.FromHours(1);

    private readonly List<KurtarmaKodu> _kurtarmaKodlari = [];

    private Kullanici() { }

    public Kullanici(string kullaniciAdi, string adSoyad, string parolaOzeti, KullaniciRolu rol = KullaniciRolu.Standart)
    {
        KullaniciAdi = KullaniciAdiniDuzenle(kullaniciAdi);
        AdSoyad = Dogrula.Metin(adSoyad, nameof(AdSoyad), "Ad soyad", 80, 2);
        ParolaOzeti = parolaOzeti;
        Rol = rol;
    }

    public string KullaniciAdi { get; private set; } = "";
    public string AdSoyad { get; private set; } = "";
    public string ParolaOzeti { get; private set; } = "";
    public KullaniciRolu Rol { get; private set; }

    public int HataliGirisSayisi { get; private set; }
    public DateTime? KilitBitisUtc { get; private set; }
    public DateTime? SonGirisUtc { get; private set; }

    /// <summary>İki adımlı doğrulamanın gizli anahtarı (Base32). Kapalıysa null.</summary>
    public string? IkiAdimSirri { get; private set; }

    /// <summary>Son kabul edilen kodun zaman adımı. Aynı kodun ikinci kez kullanılmasını engeller.</summary>
    public long SonIkiAdimZamani { get; private set; }

    /// <summary>Tanıtım hesabı. Örnek veri içerir ve her açılışta sıfırdan kurulur.</summary>
    public bool Tanitim { get; private set; }

    public bool IkiAdimAcik => IkiAdimSirri is not null;

    public IReadOnlyCollection<KurtarmaKodu> KurtarmaKodlari => _kurtarmaKodlari;

    /// <summary>
    /// Kullanıcı adını denetleyip küçük harfe çevirir. Yalnızca İngilizce harflere izin verilir;
    /// böylece "I/ı/İ/i" karışıklığı yüzünden iki farklı hesap oluşmaz.
    /// </summary>
    public static string KullaniciAdiniDuzenle(string? kullaniciAdi)
    {
        var temiz = Dogrula.Metin(kullaniciAdi, nameof(KullaniciAdi), "Kullanıcı adı", 30, 3);
        foreach (var c in temiz)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-'))
                throw new DogrulamaHatasi(nameof(KullaniciAdi),
                    "Kullanıcı adında yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi olabilir.");
        return temiz.ToLowerInvariant();
    }

    public void TanitimYap() => Tanitim = true;

    public void AdSoyadDegistir(string adSoyad) =>
        AdSoyad = Dogrula.Metin(adSoyad, nameof(AdSoyad), "Ad soyad", 80, 2);

    public void ParolaOzetiniDegistir(string yeniOzet) => ParolaOzeti = yeniOzet;

    /// <summary>Hesap kilitliyse kalan süreyi, değilse null döndürür.</summary>
    public TimeSpan? KalanKilit(DateTime simdiUtc) =>
        KilitBitisUtc is { } bitis && bitis > simdiUtc ? bitis - simdiUtc : null;

    /// <summary>
    /// Hatalı denemeyi sayar. Eşik aşılınca hesabı 1 dakika kilitler; her yeni hatada süre ikiye katlanır.
    /// </summary>
    public void HataliGirisiKaydet(DateTime simdiUtc)
    {
        HataliGirisSayisi++;
        if (HataliGirisSayisi < KilitEsigi) return;

        var katlanma = Math.Min(HataliGirisSayisi - KilitEsigi, 10);
        var sure = TimeSpan.FromMinutes(1 << katlanma);
        KilitBitisUtc = simdiUtc + (sure < _enUzunKilit ? sure : _enUzunKilit);
    }

    public void BasariliGirisiKaydet(DateTime simdiUtc)
    {
        HataliGirisleriSifirla();
        SonGirisUtc = simdiUtc;
    }

    public void HataliGirisleriSifirla()
    {
        HataliGirisSayisi = 0;
        KilitBitisUtc = null;
    }

    public void IkiAdimiAc(string base32Sir, long zamanAdimi, IEnumerable<string> kurtarmaKoduOzetleri)
    {
        IkiAdimSirri = base32Sir;
        SonIkiAdimZamani = zamanAdimi;
        _kurtarmaKodlari.Clear();
        _kurtarmaKodlari.AddRange(kurtarmaKoduOzetleri.Select(o => new KurtarmaKodu(o)));
    }

    public void IkiAdimiKapat()
    {
        IkiAdimSirri = null;
        SonIkiAdimZamani = 0;
        _kurtarmaKodlari.Clear();
    }

    /// <summary>Kod daha önce kullanıldıysa false döner ve durumu değiştirmez.</summary>
    public bool IkiAdimZamaniniKullan(long zamanAdimi)
    {
        if (zamanAdimi <= SonIkiAdimZamani) return false;
        SonIkiAdimZamani = zamanAdimi;
        return true;
    }

    /// <summary>Kurtarma kodunu tüketir. Her kod yalnızca bir kez geçerlidir.</summary>
    public bool KurtarmaKodunuKullan(string ozet)
    {
        var kod = _kurtarmaKodlari.Find(k => k.Ozet == ozet);
        return kod is not null && _kurtarmaKodlari.Remove(kod);
    }
}

/// <summary>Telefon kaybolduğunda kullanılan tek seferlik kodun özeti.</summary>
public sealed class KurtarmaKodu
{
    private KurtarmaKodu() { }

    internal KurtarmaKodu(string ozet) => Ozet = ozet;

    public int Id { get; private set; }
    public string Ozet { get; private set; } = "";
}
