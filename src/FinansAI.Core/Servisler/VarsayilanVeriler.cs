using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Yeni kullanıcının boş bir ekranla karşılaşmaması için hazır gelen kategoriler ve ilk hesap.</summary>
public static class VarsayilanVeriler
{
    public static NakitHesap IlkHesap() => new("Cüzdan");

    public static List<Kategori> Kategoriler()
    {
        var liste = new List<Kategori>();

        var yemek = Gider("Yemek", "#F97316", "yemek");
        Gider("Market", "#F59E0B", "market", yemek);
        Gider("Restoran ve kafe", "#FB923C", "restoran", yemek);

        var ulasim = Gider("Ulaşım", "#3B82F6", "ulasim");
        Gider("Akaryakıt", "#2563EB", "akaryakit", ulasim);
        Gider("Toplu taşıma ve taksi", "#60A5FA", "otobus", ulasim);

        var ev = Gider("Ev", "#8B5CF6", "ev");
        Gider("Kira ve aidat", "#7C3AED", "kira", ev);
        Gider("Faturalar", "#A78BFA", "fatura", ev);

        Gider("Abonelikler", "#EC4899", "abonelik");
        Gider("Giyim", "#D946EF", "giyim");
        Gider("Sağlık", "#EF4444", "saglik");
        Gider("Eğitim", "#0EA5E9", "egitim");
        Gider("Eğlence", "#14B8A6", "eglence");
        Gider("Teknoloji", "#6366F1", "teknoloji");
        Gider("Banka masrafları", "#78716C", "banka");
        Gider("Diğer giderler", "#64748B", "diger");

        Gelir("Maaş", "#10B981", "maas");
        Gelir("Burs", "#22C55E", "burs");
        Gelir("Serbest çalışma", "#84CC16", "serbest");
        Gelir("Yatırım", "#059669", "yatirim");
        Gelir("Diğer gelirler", "#4ADE80", "diger");
        return liste;

        Kategori Gider(string ad, string renk, string simge, Kategori? ust = null) => Ekle(ad, KategoriTuru.Gider, renk, simge, ust);
        Kategori Gelir(string ad, string renk, string simge) => Ekle(ad, KategoriTuru.Gelir, renk, simge, null);

        Kategori Ekle(string ad, KategoriTuru tur, string renk, string simge, Kategori? ust)
        {
            var kategori = new Kategori(ad, tur, renk, simge, ust);
            liste.Add(kategori);
            return kategori;
        }
    }
}
