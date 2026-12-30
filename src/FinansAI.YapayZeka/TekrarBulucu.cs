using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka.Kategori;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.YapayZeka;

/// <summary>Kayıtlarda her ay tekrarladığı görülen bir gelir ya da gider.</summary>
/// <param name="Tutar">Son üç tekrarın ortancası, TL.</param>
/// <param name="SonTarih">En son görüldüğü gün.</param>
/// <param name="Adet">Kaç kez görüldüğü.</param>
public sealed record Tekrar(string Ad, bool Gelir, decimal Tutar, DateOnly SonTarih, int Adet, int HesapId, int? KategoriId)
{
    /// <summary>Bugünden sonra beklenen ilk gün. Gecikmişse yarın beklenir.</summary>
    public DateOnly Siradaki(DateOnly bugun)
    {
        var tarih = SonTarih.AddMonths(1);
        return tarih > bugun ? tarih : bugun.AddDays(1);
    }
}

/// <summary>
/// Maaş, fatura ve abonelik gibi ayda bir tekrarlayan hareketleri bulur. Kullanıcının düzenli ödeme olarak
/// kaydetmeyi unuttuklarını önermek ve nakit akışını tahmin etmek için kullanılır.
/// </summary>
public sealed class TekrarBulucu(AnalizServisi analiz, AbonelikServisi abonelikler, KapatilanlarDefteri kapatilanlar, TimeProvider saat)
{
    private const int EnAzTekrar = 3;
    private const decimal TutarPayi = 0.35m;

    /// <summary>Her ay görülen ama düzenli ödemelere eklenmemiş giderler, tutarı büyük olan önce.</summary>
    public async Task<List<Tekrar>> KayitsizOdemelerAsync(CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var kayitli = await abonelikler.ListeleAsync(iptal);
        var gizli = await kapatilanlar.OkuAsync(iptal);
        var tekrarlar = Bul(await analiz.HareketlerAsync(bugun.AddMonths(-6), bugun, iptal), bugun);
        return [.. tekrarlar.Where(t => !t.Gelir && !kayitli.Any(a => AyniOdeme(a, t.Ad)) && !gizli.Contains(Anahtar(t))).OrderByDescending(t => t.Tutar)];
    }

    /// <summary>Bu öneriyi bir daha göstermez.</summary>
    public Task KapatAsync(Tekrar oneri, CancellationToken iptal = default) => kapatilanlar.EkleAsync(Anahtar(oneri), iptal);

    private static string Anahtar(Tekrar t) => "t-" + MetinTemizleyici.Temizle(t.Ad);

    public static List<Tekrar> Bul(IEnumerable<Hareket> hareketler, DateOnly bugun)
    {
        var sonuc = new List<Tekrar>();
        foreach (var grup in hareketler.Where(h => h.Kaynak is not (IslemKaynagi.Abonelik or IslemKaynagi.Taksit))
                     .GroupBy(h => (h.Gelir, Ad: MetinTemizleyici.Temizle(h.Aciklama))).Where(g => g.Key.Ad.Length > 2 && g.Count() >= EnAzTekrar))
        {
            var sirali = grup.OrderBy(h => h.Tarih).ToList();
            // Yeni başlayan ya da ara verilen ödemelerde yalnızca sondaki kesintisiz ay dizisine bakılır.
            var bas = sirali.Count - 1;
            while (bas > 0 && sirali[bas].Tarih.DayNumber - sirali[bas - 1].Tarih.DayNumber is >= 24 and <= 38) bas--;
            var dizi = sirali[bas..];
            if (dizi.Count < EnAzTekrar || bugun.DayNumber - dizi[^1].Tarih.DayNumber > 40) continue;
            // Diziden hemen önce sık aralıklı kayıt varsa bu, ayda bir ödenen bir şey değil uğranan bir yerdir.
            if (bas > 0 && dizi[0].Tarih.DayNumber - sirali[bas - 1].Tarih.DayNumber < 24) continue;
            var tutar = (decimal)HarcamaTahmincisi.Ortanca(dizi.TakeLast(3).Select(h => (double)h.Tl));
            if (dizi.Any(h => Math.Abs(h.Tl - tutar) > tutar * TutarPayi)) continue;
            var son = dizi[^1];
            sonuc.Add(new Tekrar(son.Aciklama, son.Gelir, Math.Round(tutar, 2), son.Tarih, dizi.Count, son.HesapId, son.KategoriId));
        }
        return sonuc;
    }

    /// <summary>"Kira" adlı düzenli ödeme ile dökümdeki "KIRA ODEMESI" aynı şeydir; adların ilk sözcüğüne bakılır.</summary>
    public static bool AyniOdeme(Abonelik kayitli, string aciklama)
    {
        var ad = MetinTemizleyici.Temizle(kayitli.Ad).Split(' ')[0];
        return ad.Length > 2 && MetinTemizleyici.Temizle(aciklama).Split(' ').Any(k => k.StartsWith(ad) || (k.Length > 3 && ad.StartsWith(k)));
    }
}
