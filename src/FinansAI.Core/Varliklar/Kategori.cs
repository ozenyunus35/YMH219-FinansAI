using FinansAI.Core.Ortak;

namespace FinansAI.Core.Varliklar;

public enum KategoriTuru
{
    Gider = 0,
    Gelir = 1
}

/// <summary>İşlemlerin gruplandığı başlık. En fazla iki düzey olur: "Ulaşım" ve altında "Akaryakıt" gibi.</summary>
public sealed class Kategori : KullaniciyaAitVarlik
{
    private Kategori() { }

    public Kategori(string ad, KategoriTuru tur, string renk, string simge, Kategori? ustKategori = null)
    {
        Tur = tur;
        Duzenle(ad, renk, simge);
        UstKategoriyiDegistir(ustKategori);
    }

    public string Ad { get; private set; } = "";
    public KategoriTuru Tur { get; private set; }
    public string Renk { get; private set; } = "#64748B";

    /// <summary>Arayüzdeki simgenin adı.</summary>
    public string Simge { get; private set; } = "";

    public int? UstKategoriId { get; private set; }
    public Kategori? UstKategori { get; private set; }

    public void Duzenle(string ad, string renk, string simge)
    {
        Ad = Dogrula.Metin(ad, nameof(Ad), "Kategori adı", 40);
        Renk = Dogrula.Renk(renk, nameof(Renk));
        Simge = Dogrula.Metin(simge, nameof(Simge), "Simge", 40);
    }

    public void UstKategoriyiDegistir(Kategori? ust)
    {
        if (ust is not null)
        {
            if (ReferenceEquals(ust, this) || (Id != 0 && ust.Id == Id))
                throw new DogrulamaHatasi(nameof(UstKategori), "Bir kategori kendisinin altına konamaz.");
            if (ust.Tur != Tur)
                throw new DogrulamaHatasi(nameof(UstKategori), "Alt ve üst kategorinin türü aynı olmalı.");
            if (ust.UstKategoriId is not null || ust.UstKategori is not null)
                throw new DogrulamaHatasi(nameof(UstKategori), "Kategoriler en fazla iki düzey olabilir.");
        }
        UstKategori = ust;
        UstKategoriId = ust is null || ust.Id == 0 ? null : ust.Id;
    }

    public override string ToString() => Ad;
}
