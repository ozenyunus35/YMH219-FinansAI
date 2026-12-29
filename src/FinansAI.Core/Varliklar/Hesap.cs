using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum ParaBirimi
{
    TRY = 0,
    USD = 1,
    EUR = 2,
    GBP = 3,
    /// <summary>Gram altın.</summary>
    XAU = 4
}

/// <summary>
/// Paranın durduğu yer. Her hesap türü bakiyeyi farklı yorumlar: nakit eksiye düşemez,
/// banka hesabının ek limiti olabilir, kredi kartında eksi bakiye borç demektir.
/// Bu farklar alt sınıflarda ezilen üyelerle ifade edilir (çok biçimlilik).
/// </summary>
public abstract class Hesap : KullaniciyaAitVarlik
{
    protected Hesap() { }

    protected Hesap(string ad, ParaBirimi paraBirimi, decimal acilisBakiyesi, string renk)
    {
        Ad = AdiDenetle(ad);
        ParaBirimi = paraBirimi;
        AcilisBakiyesi = Dogrula.Tutar(acilisBakiyesi, nameof(AcilisBakiyesi), "Açılış bakiyesi");
        Renk = Dogrula.Renk(renk, nameof(Renk));
    }

    public string Ad { get; private set; } = "";
    public ParaBirimi ParaBirimi { get; private set; }
    public decimal AcilisBakiyesi { get; private set; }
    public string Renk { get; private set; } = "#10B981";

    /// <summary>Arşivlenen hesap listelerde görünmez ama geçmiş işlemleri korunur.</summary>
    public bool Arsivlendi { get; private set; }

    /// <summary>Arayüzde gösterilen tür adı.</summary>
    public abstract string TurAdi { get; }

    /// <summary>Bakiyenin inebileceği en düşük değer.</summary>
    public abstract decimal EnDusukBakiye { get; }

    /// <summary>Verilen bakiyeyle şu an harcanabilecek en yüksek tutar.</summary>
    public decimal KullanilabilirTutar(decimal bakiye) => Math.Max(0, bakiye - EnDusukBakiye);

    /// <summary>Yeni bakiye bu hesap türünün sınırlarını aşıyorsa anlaşılır bir hata fırlatır.</summary>
    public void BakiyeyiDenetle(decimal yeniBakiye)
    {
        if (yeniBakiye < EnDusukBakiye)
            throw new DogrulamaHatasi("Tutar", YetersizBakiyeMesaji(EnDusukBakiye - yeniBakiye));
    }

    protected abstract string YetersizBakiyeMesaji(decimal eksik);

    public void Duzenle(string ad, string renk)
    {
        Ad = AdiDenetle(ad);
        Renk = Dogrula.Renk(renk, nameof(Renk));
    }

    public void Arsivle() => Arsivlendi = true;
    public void ArsivdenCikar() => Arsivlendi = false;

    public override string ToString() => $"{Ad} ({TurAdi})";

    private static string AdiDenetle(string ad) => Dogrula.Metin(ad, nameof(Ad), "Hesap adı", 50);
}

/// <summary>Cüzdandaki para. Olmayan nakit harcanamaz.</summary>
public sealed class NakitHesap : Hesap
{
    private NakitHesap() { }

    public NakitHesap(string ad, ParaBirimi paraBirimi = ParaBirimi.TRY, decimal acilisBakiyesi = 0, string renk = "#10B981")
        : base(ad, paraBirimi, acilisBakiyesi, renk) => BakiyeyiDenetle(acilisBakiyesi);

    public override string TurAdi => "Nakit";
    public override decimal EnDusukBakiye => 0;

    protected override string YetersizBakiyeMesaji(decimal eksik) =>
        $"\"{Ad}\" hesabında yeterli nakit yok. {eksik:N2} {ParaBirimi} eksik.";
}

/// <summary>Vadesiz banka hesabı. İsteğe bağlı ek hesap (KMH) limiti kadar eksiye düşebilir.</summary>
public sealed class BankaHesabi : Hesap
{
    private BankaHesabi() { }

    public BankaHesabi(string ad, ParaBirimi paraBirimi = ParaBirimi.TRY, decimal acilisBakiyesi = 0,
        string? iban = null, decimal ekHesapLimiti = 0, string renk = "#3B82F6")
        : base(ad, paraBirimi, acilisBakiyesi, renk)
    {
        BankaBilgileriniDegistir(iban, ekHesapLimiti);
        BakiyeyiDenetle(acilisBakiyesi);
    }

    public string? Iban { get; private set; }
    public decimal EkHesapLimiti { get; private set; }

    public override string TurAdi => "Banka hesabı";
    public override decimal EnDusukBakiye => -EkHesapLimiti;

    public void BankaBilgileriniDegistir(string? iban, decimal ekHesapLimiti)
    {
        if (ekHesapLimiti < 0)
            throw new DogrulamaHatasi(nameof(EkHesapLimiti), "Ek hesap limiti eksi olamaz.");
        Iban = string.IsNullOrWhiteSpace(iban) ? null : IbanDenetleyici.Duzenle(iban);
        EkHesapLimiti = Dogrula.Tutar(ekHesapLimiti, nameof(EkHesapLimiti), "Ek hesap limiti");
    }

    protected override string YetersizBakiyeMesaji(decimal eksik) =>
        $"\"{Ad}\" hesabının bakiyesi yetersiz. {eksik:N2} {ParaBirimi} eksik.";
}

/// <summary>Kredi kartı. Bakiye genellikle eksidir ve güncel borcu gösterir.</summary>
public sealed class KrediKarti : Hesap
{
    private KrediKarti() { }

    public KrediKarti(string ad, decimal limit, int hesapKesimGunu, int sonOdemeGunu,
        ParaBirimi paraBirimi = ParaBirimi.TRY, decimal guncelBorc = 0, string renk = "#8B5CF6")
        : base(ad, paraBirimi, -guncelBorc, renk)
    {
        KartBilgileriniDegistir(limit, hesapKesimGunu, sonOdemeGunu);
        BakiyeyiDenetle(-guncelBorc);
    }

    public decimal Limit { get; private set; }
    public int HesapKesimGunu { get; private set; }
    public int SonOdemeGunu { get; private set; }

    public override string TurAdi => "Kredi kartı";
    public override decimal EnDusukBakiye => -Limit;

    public static decimal GuncelBorc(decimal bakiye) => Math.Max(0, -bakiye);

    public void KartBilgileriniDegistir(decimal limit, int hesapKesimGunu, int sonOdemeGunu)
    {
        Limit = Dogrula.PozitifTutar(limit, nameof(Limit), "Kart limiti");
        HesapKesimGunu = Dogrula.Aralik(hesapKesimGunu, 1, 31, nameof(HesapKesimGunu), "Hesap kesim günü");
        SonOdemeGunu = Dogrula.Aralik(sonOdemeGunu, 1, 31, nameof(SonOdemeGunu), "Son ödeme günü");
    }

    /// <summary>Verilen günden sonraki (o gün dahil) ilk hesap kesim tarihi. Kısa aylarda ayın son gününe kayar.</summary>
    public DateOnly SonrakiHesapKesimi(DateOnly bugun)
    {
        var buAy = AyinGunu(bugun.Year, bugun.Month, HesapKesimGunu);
        if (buAy >= bugun) return buAy;
        var gelecek = new DateOnly(bugun.Year, bugun.Month, 1).AddMonths(1);
        return AyinGunu(gelecek.Year, gelecek.Month, HesapKesimGunu);
    }

    protected override string YetersizBakiyeMesaji(decimal eksik) =>
        $"\"{Ad}\" kartının limiti {eksik:N2} {ParaBirimi} aşılıyor.";

    private static DateOnly AyinGunu(int yil, int ay, int gun) =>
        new(yil, ay, Math.Min(gun, DateTime.DaysInMonth(yil, ay)));
}
