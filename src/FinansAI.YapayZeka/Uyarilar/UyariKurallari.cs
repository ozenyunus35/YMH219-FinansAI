using System.Globalization;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka.Kategori;

namespace FinansAI.YapayZeka.Uyarilar;

public enum UyariOnemi
{
    Bilgi = 0,
    Dikkat = 1,
    Onemli = 2
}

/// <param name="Kisa">Listelerde tek satıra sığan özet.</param>
public sealed record Uyari(UyariOnemi Onem, string Baslik, string Aciklama, int? IslemId = null, string Kisa = "")
{
    /// <summary>Kapatılan uyarının yeniden çıkmaması için kimliği. İşleme bağlı değilse başlık kullanılır.</summary>
    public string Anahtar(DateOnly bugun) => IslemId is { } id ? $"i{id}-{Baslik[..3]}" : $"{bugun:yyyyMM}-{Baslik.Replace('|', ' ')}";
}

/// <summary>
/// Harcamalarda sıra dışı bir durumu arayan kural. Yeni bir uyarı türü eklemek için bu sınıftan
/// türetmek yeterlidir; diğer kurallara dokunulmaz.
/// </summary>
public abstract class UyariKurali
{
    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="giderler">Son altı ayın giderleri, eskiden yeniye.</param>
    /// <param name="bugun">Bugünün tarihi.</param>
    public abstract IEnumerable<Uyari> Bul(IReadOnlyList<Hareket> giderler, DateOnly bugun);

    /// <summary>Yalnızca son 30 günün kayıtları için uyarı verilir; eski olaylar tekrar tekrar gösterilmez.</summary>
    protected static bool Yeni(Hareket h, DateOnly bugun) => h.Tarih > bugun.AddDays(-30);

    protected static string Tl(decimal tutar) => tutar.ToString("N2", _tr) + " TL";
    protected static string Gun(DateOnly tarih) => tarih.ToString("d MMMM", _tr);
}

/// <summary>Kategorinin alışılmış tutarlarının çok üstündeki harcamalar.</summary>
public sealed class SiraDisiTutarKurali : UyariKurali
{
    private const int EnAzGecmis = 8;
    private const decimal EnAzTutar = 250;

    public override IEnumerable<Uyari> Bul(IReadOnlyList<Hareket> giderler, DateOnly bugun)
    {
        foreach (var h in giderler.Where(g => Yeni(g, bugun) && g.Tl >= EnAzTutar && g.Kaynak is not (IslemKaynagi.Abonelik or IslemKaynagi.Taksit)))
        {
            // Her ay ödenen kira gibi, daha önce de benzer tutarla görülen bir ödeme alışılmadık değildir.
            var ad = MetinTemizleyici.Temizle(h.Aciklama);
            if (giderler.Count(g => g.Id != h.Id && g.Tarih < h.Tarih && g.Tl >= h.Tl * 0.7m && MetinTemizleyici.Temizle(g.Aciklama) == ad) >= 2) continue;

            var ayniKategori = giderler.Where(g => g.Id != h.Id && g.KategoriId == h.KategoriId).Select(g => (double)g.Tl).ToList();
            var yeterli = ayniKategori.Count >= EnAzGecmis;
            var olcu = yeterli ? ayniKategori : [.. giderler.Where(g => g.Id != h.Id).Select(g => (double)g.Tl)];
            if (olcu.Count < EnAzGecmis) continue;

            // Ortalama yerine ortanca: birkaç büyük harcama "normal"in tanımını bozmaz.
            var ortanca = HarcamaTahmincisi.Ortanca(olcu);
            var sapma = 1.4826 * HarcamaTahmincisi.Ortanca(olcu.Select(t => Math.Abs(t - ortanca)));
            var (kat, esik) = yeterli ? (2.5, 5.0) : (10.0, 10.0);
            if ((double)h.Tl <= ortanca * kat || (double)h.Tl <= ortanca + esik * sapma) continue;

            yield return new Uyari(UyariOnemi.Onemli, "Alışılmadık harcama", yeterli
                ? $"{Gun(h.Tarih)} tarihli {h.Aciklama} harcaman {Tl(h.Tl)}. {h.Kategori} için alıştığın tutar {Tl((decimal)ortanca)} civarı."
                : $"{Gun(h.Tarih)} tarihli {h.Aciklama} harcaman {Tl(h.Tl)}. Genelde yaptığın harcamaların çok üstünde.", h.Id, $"{h.Aciklama} · {Gun(h.Tarih)} · {Tl(h.Tl)}");
        }
    }
}

/// <summary>Aynı gün, aynı yer ve aynı tutarla birden fazla kayıt.</summary>
public sealed class CiftKayitKurali : UyariKurali
{
    public override IEnumerable<Uyari> Bul(IReadOnlyList<Hareket> giderler, DateOnly bugun) =>
        giderler.Where(g => Yeni(g, bugun))
            .GroupBy(g => (g.Tarih, g.Aciklama, g.Tl)).Where(g => g.Count() > 1)
            .Select(g => new Uyari(UyariOnemi.Dikkat, "Aynı işlem iki kez olabilir",
                $"{Gun(g.Key.Tarih)} günü {g.Key.Aciklama} için {Tl(g.Key.Tl)} tutarında {g.Count()} kayıt var. Kartından iki kez çekilmiş olabilir.", g.Last().Id,
                $"{g.Key.Aciklama} · {Gun(g.Key.Tarih)} · {Tl(g.Key.Tl)}"));
}

/// <summary>Her ay aynı tutarda gelen bir ödemenin zamlanması.</summary>
public sealed class ZamKurali : UyariKurali
{
    public override IEnumerable<Uyari> Bul(IReadOnlyList<Hareket> giderler, DateOnly bugun)
    {
        foreach (var grup in giderler.GroupBy(g => MetinTemizleyici.Temizle(g.Aciklama)))
        {
            var odemeler = grup.OrderBy(g => g.Tarih).ToList();
            // Ayda bir kezden sık olan yerler (market gibi) düzenli ödeme değildir.
            if (odemeler.Count < 3 || odemeler.GroupBy(o => o.Tarih.AyinIlkGunu()).Any(a => a.Count() > 1)) continue;
            var son = odemeler[^1];
            var once = odemeler[^2];
            if (!Yeni(son, bugun) || once.Tl != odemeler[^3].Tl || son.Tl <= once.Tl * 1.03m) continue;
            yield return new Uyari(UyariOnemi.Dikkat, "Düzenli ödemene zam gelmiş",
                $"{son.Aciklama} {Tl(once.Tl)} iken {Tl(son.Tl)} oldu (%{(son.Tl / once.Tl - 1) * 100:N0} artış).", son.Id, $"{son.Aciklama} · {Tl(once.Tl)} yerine {Tl(son.Tl)}");
        }
    }
}

/// <summary>Bir ana kategorideki harcamanın, önceki ayların aynı gününe göre belirgin artması.</summary>
public sealed class KategoriArtisiKurali : UyariKurali
{
    private const decimal EnAzFark = 500;

    public override IEnumerable<Uyari> Bul(IReadOnlyList<Hareket> giderler, DateOnly bugun)
    {
        var buAy = bugun.AyinIlkGunu();
        var oncekiAylar = Enumerable.Range(1, 3).Select(i => buAy.AddMonths(-i)).Where(ay => giderler.Any(g => g.Tarih.AyinIlkGunu() == ay)).ToList();
        if (oncekiAylar.Count < 2) yield break;
        foreach (var grup in giderler.GroupBy(g => g.AnaKategori))
        {
            var simdi = grup.Where(g => g.Tarih >= buAy).Sum(g => g.Tl);
            var once = oncekiAylar.Average(ay => grup.Where(g => g.Tarih.AyinIlkGunu() == ay && g.Tarih.Day <= bugun.Day).Sum(g => g.Tl));
            if (once <= 0 || simdi - once < EnAzFark || simdi < once * 1.5m) continue;
            yield return new Uyari(UyariOnemi.Bilgi, $"{grup.Key} harcaman arttı",
                $"Bu ay {Tl(simdi)}. Önceki ayların bu gününde ortalama {Tl(once)} idi (%{(simdi / once - 1) * 100:N0} artış).",
                Kisa: $"Önceki aylardan %{(simdi / once - 1) * 100:N0} fazla");
        }
    }
}

/// <summary>Bütün kuralları çalıştırıp önem sırasına dizer; kullanıcının "gördüm" dediği uyarıları çıkarır.</summary>
public sealed class UyariServisi(AnalizServisi analiz, IEnumerable<UyariKurali> kurallar, AyarServisi ayarlar, TimeProvider saat)
{
    private const char Ayrac = '|';
    private const int EnUzunKayit = 1900;

    private readonly UyariKurali[] _kurallar = [.. kurallar];

    public static UyariKurali[] TumKurallar() => [new SiraDisiTutarKurali(), new CiftKayitKurali(), new ZamKurali(), new KategoriArtisiKurali()];

    public async Task<List<Uyari>> BulAsync(CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var giderler = (await analiz.HareketlerAsync(bugun.AyinIlkGunu().AddMonths(-6), bugun, iptal)).Where(h => !h.Gelir).ToList();
        var gizli = (await GizlilerAsync(iptal)).ToHashSet();
        return [.. _kurallar.SelectMany(k => k.Bul(giderler, bugun)).Where(u => !gizli.Contains(u.Anahtar(bugun))).OrderByDescending(u => u.Onem)];
    }

    /// <summary>Uyarıyı bir daha göstermez. İşlemin kendisi değişmez.</summary>
    public async Task KapatAsync(Uyari uyari, CancellationToken iptal = default)
    {
        var gizliler = await GizlilerAsync(iptal);
        var anahtar = uyari.Anahtar(saat.Bugun());
        if (gizliler.Contains(anahtar)) return;
        // Uyarılar yalnızca son 30 gün için verilir; bu yüzden en eski kapatmaları unutmak sorun olmaz.
        var yeni = gizliler.Append(anahtar).ToList();
        while (yeni.Sum(a => a.Length + 1) > EnUzunKayit) yeni.RemoveAt(0);
        await ayarlar.YazAsync(AyarAdlari.KapatilanUyarilar, string.Join(Ayrac, yeni), iptal);
    }

    public async Task<int> KapatilanSayisiAsync(CancellationToken iptal = default) => (await GizlilerAsync(iptal)).Length;

    /// <summary>Kapatılmış uyarıların hepsini yeniden gösterir.</summary>
    public Task GeriGetirAsync(CancellationToken iptal = default) => ayarlar.YazAsync(AyarAdlari.KapatilanUyarilar, null, iptal);

    private async Task<string[]> GizlilerAsync(CancellationToken iptal) =>
        (await ayarlar.OkuAsync(AyarAdlari.KapatilanUyarilar, iptal))?.Split(Ayrac, StringSplitOptions.RemoveEmptyEntries) ?? [];
}
