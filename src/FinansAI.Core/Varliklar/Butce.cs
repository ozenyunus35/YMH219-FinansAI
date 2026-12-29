using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum ButceDurumu
{
    Normal,
    Yaklasti,
    Asildi
}

/// <summary>Bir kategori için aylık harcama sınırı.</summary>
public sealed class Butce : KullaniciyaAitVarlik
{
    private Butce() { }

    public Butce(Kategori kategori, int yil, int ay, decimal limit, int uyariYuzdesi = 80)
    {
        if (kategori.Tur != KategoriTuru.Gider)
            throw new DogrulamaHatasi(nameof(Kategori), "Bütçe yalnızca gider kategorileri için oluşturulabilir.");
        Kategori = kategori;
        KategoriId = kategori.Id;
        Yil = Dogrula.Aralik(yil, 2000, 2100, nameof(Yil), "Yıl");
        Ay = Dogrula.Aralik(ay, 1, 12, nameof(Ay), "Ay");
        Duzenle(limit, uyariYuzdesi);
    }

    public int KategoriId { get; private set; }
    public Kategori? Kategori { get; private set; }
    public int Yil { get; private set; }
    public int Ay { get; private set; }
    public decimal Limit { get; private set; }

    /// <summary>Harcama limitin bu yüzdesine ulaşınca kullanıcı uyarılır.</summary>
    public int UyariYuzdesi { get; private set; }

    public void Duzenle(decimal limit, int uyariYuzdesi)
    {
        Limit = Dogrula.PozitifTutar(limit, nameof(Limit), "Bütçe limiti");
        UyariYuzdesi = Dogrula.Aralik(uyariYuzdesi, 1, 100, nameof(UyariYuzdesi), "Uyarı yüzdesi");
    }

    public decimal KullanimYuzdesi(decimal harcanan) => Math.Round(harcanan / Limit * 100, 1);

    public ButceDurumu Durum(decimal harcanan) =>
        harcanan > Limit ? ButceDurumu.Asildi
        : harcanan * 100 >= Limit * UyariYuzdesi ? ButceDurumu.Yaklasti
        : ButceDurumu.Normal;
}
