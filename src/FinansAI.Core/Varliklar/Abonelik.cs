using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum OdemePeriyodu
{
    Haftalik = 0,
    Aylik = 1,
    UcAylik = 2,
    Yillik = 3
}

/// <summary>Düzenli tekrarlayan ödeme: abonelik, kira, fatura.</summary>
public sealed class Abonelik : KullaniciyaAitVarlik
{
    private Abonelik() { }

    public Abonelik(string ad, decimal tutar, OdemePeriyodu periyot, DateOnly ilkOdeme, int hesapId, Kategori? kategori = null)
    {
        Periyot = periyot;
        IlkOdeme = ilkOdeme;
        Duzenle(ad, tutar, hesapId, kategori);
    }

    public string Ad { get; private set; } = "";
    public decimal Tutar { get; private set; }
    public OdemePeriyodu Periyot { get; private set; }
    public DateOnly IlkOdeme { get; private set; }

    /// <summary>Şimdiye kadar işlenen ödeme sayısı. Sıradaki tarih bundan hesaplanır.</summary>
    public int OdenenSayisi { get; private set; }

    public int HesapId { get; private set; }
    public int? KategoriId { get; private set; }
    public Kategori? Kategori { get; private set; }
    public bool Aktif { get; private set; } = true;

    public DateOnly SonrakiOdeme => OdemeTarihi(OdenenSayisi);

    /// <summary>Farklı periyotları karşılaştırabilmek için aylık karşılığı.</summary>
    public decimal AylikKarsilik => Math.Round(Periyot switch
    {
        OdemePeriyodu.Haftalik => Tutar * 52 / 12,
        OdemePeriyodu.UcAylik => Tutar / 3,
        OdemePeriyodu.Yillik => Tutar / 12,
        _ => Tutar
    }, 2);

    public void Duzenle(string ad, decimal tutar, int hesapId, Kategori? kategori)
    {
        Ad = Dogrula.Metin(ad, nameof(Ad), "Abonelik adı", 60);
        Tutar = Dogrula.PozitifTutar(tutar, nameof(Tutar), "Tutar");
        HesapId = hesapId;
        if (kategori is { Tur: not KategoriTuru.Gider })
            throw new DogrulamaHatasi(nameof(Kategori), "Abonelik için gider kategorisi seç.");
        Kategori = kategori;
        KategoriId = kategori is null || kategori.Id == 0 ? null : kategori.Id;
    }

    public void OdemeyiIsle() => OdenenSayisi++;
    public void Durdur() => Aktif = false;

    /// <summary>Ödemeyi yeniden başlatır. Durdurulduğu sürede geçen günler ödenmiş gibi atlanır, geriye dönük gider yazılmaz.</summary>
    public void Surdur(DateOnly bugun)
    {
        if (Aktif) return;
        while (SonrakiOdeme < bugun) OdenenSayisi++;
        Aktif = true;
    }

    /// <summary>Kaldığı yerden sürecek, henüz kaydedilmemiş bir kopyası. Silineni geri getirmek için kullanılır.</summary>
    internal Abonelik Kopyala(Kategori? kategori) =>
        new(Ad, Tutar, Periyot, IlkOdeme, HesapId, kategori) { OdenenSayisi = OdenenSayisi, Aktif = Aktif };

    /// <summary>
    /// n. ödemenin tarihi. Hep ilk tarihten sayılır; böylece 31 Ocak'ta başlayan bir ödeme
    /// şubatta 28'ine kaysa bile martta yeniden 31'ine döner.
    /// </summary>
    public DateOnly OdemeTarihi(int sira) => Periyot switch
    {
        OdemePeriyodu.Haftalik => IlkOdeme.AddDays(7 * sira),
        OdemePeriyodu.UcAylik => IlkOdeme.AddMonths(3 * sira),
        OdemePeriyodu.Yillik => IlkOdeme.AddYears(sira),
        _ => IlkOdeme.AddMonths(sira)
    };
}
