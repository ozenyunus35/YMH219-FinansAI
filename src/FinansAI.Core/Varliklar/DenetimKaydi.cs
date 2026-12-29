namespace FinansAI.Core.Varliklar;

public enum DenetimOlayi
{
    KayitOlundu = 0,
    GirisYapildi = 1,
    GirisBasarisiz = 2,
    HesapKilitlendi = 3,
    CikisYapildi = 4,
    ParolaDegisti = 5,
    IkiAdimAcildi = 6,
    IkiAdimKapatildi = 7,
    KurtarmaKoduKullanildi = 8,
    VeriSilindi = 9,
    YedekAlindi = 10,
    YedektenDonuldu = 11
}

/// <summary>
/// Güvenlik günlüğünün bir satırı. Her satır bir öncekinin özetini içerir; aradan bir satır
/// silinir ya da değiştirilirse zincir kopar ve bu durum denetimde ortaya çıkar.
/// </summary>
public sealed class DenetimKaydi
{
    private DenetimKaydi() { }

    public DenetimKaydi(DateTime zamanUtc, DenetimOlayi olay, string kullaniciAdi, string? ayrinti, string oncekiOzet, Func<string, string> ozetle)
    {
        ZamanUtc = zamanUtc;
        Olay = olay;
        KullaniciAdi = kullaniciAdi;
        Ayrinti = ayrinti;
        OncekiOzet = oncekiOzet;
        Ozet = ozetle(OzetlenecekMetin());
    }

    public int Id { get; private set; }
    public DateTime ZamanUtc { get; private set; }
    public DenetimOlayi Olay { get; private set; }
    public string KullaniciAdi { get; private set; } = "";
    public string? Ayrinti { get; private set; }
    public string OncekiOzet { get; private set; } = "";
    public string Ozet { get; private set; } = "";

    /// <summary>Satır, kendisinden önceki satırla ve kendi içeriğiyle tutarlı mı?</summary>
    public bool Tutarli(string beklenenOncekiOzet, Func<string, string> ozetle) =>
        OncekiOzet == beklenenOncekiOzet && Ozet == ozetle(OzetlenecekMetin());

    private string OzetlenecekMetin() =>
        string.Join('\u001F', ZamanUtc.Ticks, (int)Olay, KullaniciAdi, Ayrinti ?? "", OncekiOzet);
}
