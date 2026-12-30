namespace FinansAI.Moduller;

/// <param name="Bolum">Üst menüdeki bölüm. Boşsa sayfa yalnızca profil menüsünden açılır.</param>
/// <param name="Aranan">Hızlı aramada adından başka eşleşen sözcükler.</param>
public sealed record SayfaTanimi(string Bolum, string Ad, Type Tur, string Simge, string Aranan = "");

/// <summary>Uygulamadaki bütün sayfalar. Üst menü, alt sekmeler ve hızlı arama bu listeden kurulur.</summary>
public static class Sayfalar
{
    public static readonly IReadOnlyList<SayfaTanimi> Tumu =
    [
        new("Özet", "Özet", typeof(OzetSayfasi), "layout-dashboard", "ana sayfa net varlık finansal durum sağlık"),
        new("Hareketler", "İşlemler", typeof(IslemlerSayfasi), "arrow-left-right", "gelir gider transfer harcama kayıt"),
        new("Hareketler", "Hesaplar", typeof(HesaplarSayfasi), "landmark", "banka kart nakit bakiye"),
        new("Hareketler", "Ekstre yükle", typeof(EkstreSayfasi), "file-up", "excel csv banka dosyası içe aktar"),
        new("Planlama", "Bütçe", typeof(ButceSayfasi), "chart-pie", "limit sınır"),
        new("Planlama", "Hedefler", typeof(HedeflerSayfasi), "target", "birikim tasarruf"),
        new("Planlama", "Düzenli ödemeler", typeof(DuzenliOdemelerSayfasi), "repeat", "abonelik kira fatura"),
        new("Planlama", "Borç ve alacak", typeof(BorclarSayfasi), "hand-coins", "taksit kredi"),
        new("Planlama", "Takvim", typeof(TakvimSayfasi), "calendar-days", "gün ay ödeme günü harcama vade"),
        new("Planlama", "Nakit akışı", typeof(NakitAkisiSayfasi), "wallet", "param yeter mi bakiye tahmini gelecek harcama dene"),
        new("Raporlar", "Raporlar", typeof(RaporlarSayfasi), "chart-column", "pdf excel çıktı grafik"),
        new("Asistan", "Asistan", typeof(AsistanSayfasi), "sparkles", "yapay zeka soru sohbet"),
        new("", "Ayarlar", typeof(AyarlarSayfasi), "settings", "parola güvenlik yedek kur kategori tema")
    ];

    public static readonly string[] Bolumler = [.. Tumu.Select(s => s.Bolum).Where(b => b.Length > 0).Distinct()];

    public static SayfaTanimi Bul(Type tur) => Tumu.First(s => s.Tur == tur);

    public static SayfaTanimi[] BolumSayfalari(string bolum) => [.. Tumu.Where(s => s.Bolum == bolum && bolum.Length > 0)];
}
