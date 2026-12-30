using System.Globalization;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.YapayZeka;

/// <summary>İleride beklenen para giriş ya da çıkışı.</summary>
/// <param name="Tl">Giriş artı, çıkış eksi.</param>
/// <param name="Tahmin">Kullanıcının kaydettiği bir ödeme değil, geçmişten çıkarılan bir beklentiyse true.</param>
public sealed record AkisOlayi(DateOnly Tarih, string Ad, decimal Tl, bool Tahmin);

public sealed record AkisGunu(DateOnly Tarih, decimal Bakiye);

/// <summary>Kullanıcının "bunu alırsam ne olur?" diye denediği harcama. Hiçbir yere kaydedilmez.</summary>
public sealed record DenemeHarcama(string Ad, decimal Tutar, DateOnly Tarih, int Taksit = 1)
{
    public IEnumerable<AkisOlayi> Olaylar() => Enumerable.Range(0, Taksit).Select(i => new AkisOlayi(Tarih.AddMonths(i), Ad, -Math.Round(Tutar / Taksit, 2), Tahmin: false));
}

/// <param name="Baslangic">Bugün elde olan para; kart borcu düşülmüştür.</param>
/// <param name="GunlukHarcama">Düzenli ödemeler dışında günde ortalama harcanan.</param>
/// <param name="Gunler">Bugünden başlayarak her günün sonunda kalması beklenen para.</param>
public sealed record NakitAkisi(decimal Baslangic, decimal GunlukHarcama, IReadOnlyList<AkisGunu> Gunler, IReadOnlyList<AkisOlayi> Olaylar)
{
    public AkisGunu EnDarGun => Gunler.MinBy(g => g.Bakiye)!;
    public AkisGunu? EksiyeDustuguGun => Gunler.FirstOrDefault(g => g.Bakiye < 0);
    public decimal Son => Gunler[^1].Bakiye;

    /// <summary>Akışın kullanıcıya söylediği tek cümle.</summary>
    /// <param name="deneme">Bir harcama deneniyorsa true; cümle ona göre başlar.</param>
    public string Yorum(bool deneme = false)
    {
        var bas = deneme ? "Bunu alırsan" : "Bu gidişle";
        if (EksiyeDustuguGun is { } eksi) return $"{bas} {Gun(eksi.Tarih)} günü paran eksiye düşüyor. En kötü gün {Gun(EnDarGun.Tarih)}: {Tl(EnDarGun.Bakiye)}.";
        return EnDarGun == Gunler[0]
            ? $"{bas} paran azalmıyor, {Gunler.Count - 1} gün sonra elinde {Tl(Son)} olur."
            : $"{bas} {Gunler.Count - 1} gün boyunca paran yetiyor. En dar günün {Gun(EnDarGun.Tarih)}, elinde {Tl(EnDarGun.Bakiye)} kalıyor.";
    }

    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");
    private static string Gun(DateOnly tarih) => tarih.ToString("d MMMM", _tr);
    private static string Tl(decimal tutar) => (tutar < 0 ? "−" : "") + Math.Abs(tutar).ToString("N0", _tr) + " TL";

    /// <summary>Aynı akışı, denenen harcama eklenmiş olarak yeniden kurar.</summary>
    public NakitAkisi Dene(DenemeHarcama deneme) =>
        NakitAkisiTahmincisi.Kur(Baslangic, GunlukHarcama, [.. Olaylar, .. deneme.Olaylar()], Gunler[0].Tarih, Gunler.Count - 1);
}

/// <summary>
/// Paranın önümüzdeki haftalarda nasıl azalıp artacağını hesaplar: kayıtlı ödemeler ve taksitler kendi gününde,
/// maaş ve faturalar geçmişte tekrarladığı günde, geri kalan harcama her güne eşit dağıtılarak düşülür.
/// </summary>
public sealed class NakitAkisiTahmincisi(HesapServisi hesaplar, AnalizServisi analiz, AbonelikServisi abonelikler, BorcServisi borclar, TimeProvider saat)
{
    private const int OlcumGunu = 90;
    private const int Dilim = 30;

    public async Task<NakitAkisi> HesaplaAsync(int gun, CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var son = bugun.AddDays(gun);
        // Döviz ve altın birikim sayılır; günlük ödemeler TL hesaplarından yapılır.
        var baslangic = (await hesaplar.ListeleAsync(iptal: iptal)).Where(h => h.Hesap.ParaBirimi == ParaBirimi.TRY).Sum(h => h.Bakiye);
        var hareketler = await analiz.HareketlerAsync(bugun.AddMonths(-6), bugun, iptal);
        var kayitli = await abonelikler.ListeleAsync(iptal);
        var tekrarlar = TekrarBulucu.Bul(hareketler, bugun);

        var olaylar = (await abonelikler.AraliktakilerAsync(DateOnly.MinValue, son, iptal)).Where(y => y.Tl is not null)
            .Select(y => new AkisOlayi(y.Tarih, y.Abonelik.Ad, -y.Tl!.Value, Tahmin: false)).ToList();
        olaylar.AddRange((await analiz.HareketlerAsync(bugun.AddDays(1), son, iptal)).Select(h => new AkisOlayi(h.Tarih, h.Aciklama, h.Gelir ? h.Tl : -h.Tl, Tahmin: false)));
        foreach (var b in await borclar.ListeleAsync(iptal))
            olaylar.AddRange(b.Taksitler.Where(t => !t.Odendi && t.Vade <= son)
                .Select(t => new AkisOlayi(t.Vade, b.KisiVeyaKurum, b.Yon == BorcYonu.Borcum ? -t.Tutar : t.Tutar, Tahmin: false)));
        foreach (var t in tekrarlar.Where(t => t.Gelir || !kayitli.Any(a => TekrarBulucu.AyniOdeme(a, t.Ad))))
            for (var (i, ilk) = (0, t.Siradaki(bugun)); ilk.AddMonths(i) <= son; i++)
                olaylar.Add(new AkisOlayi(ilk.AddMonths(i), t.Ad, t.Gelir ? t.Tutar : -t.Tutar, Tahmin: true));

        var duzenliAdlar = tekrarlar.Where(t => !t.Gelir).Select(t => t.Ad).ToHashSet();
        var serbest = hareketler.Where(h => !h.Gelir && h.Kaynak is not (IslemKaynagi.Abonelik or IslemKaynagi.Taksit) && !duzenliAdlar.Contains(h.Aciklama)
            && !kayitli.Any(a => TekrarBulucu.AyniOdeme(a, h.Aciklama))).ToList();
        return Kur(baslangic, GunlukOrtalama(serbest, hareketler.Count == 0 ? bugun : hareketler[0].Tarih, bugun), olaylar, bugun, gun);
    }

    /// <summary>
    /// Son 90 günü otuzar günlük dilimlere böler ve ortancasını alır; bir kez alınan pahalı bir telefon
    /// her ay alınacakmış gibi hesaplanmaz.
    /// </summary>
    public static decimal GunlukOrtalama(IReadOnlyCollection<Hareket> giderler, DateOnly ilkKayit, DateOnly bugun)
    {
        var gecen = Math.Min(OlcumGunu, bugun.DayNumber - ilkKayit.DayNumber + 1);
        if (gecen < Dilim) return gecen < 7 ? 0 : Math.Round(giderler.Sum(g => g.Tl) / gecen, 2);
        var dilimler = Enumerable.Range(0, gecen / Dilim).Select(i => (double)giderler
            .Where(g => bugun.DayNumber - g.Tarih.DayNumber is var once && once >= i * Dilim && once < (i + 1) * Dilim).Sum(g => g.Tl));
        return Math.Round((decimal)HarcamaTahmincisi.Ortanca(dilimler) / Dilim, 2);
    }

    internal static NakitAkisi Kur(decimal baslangic, decimal gunluk, IReadOnlyCollection<AkisOlayi> olaylar, DateOnly bugun, int gun)
    {
        // Günü geçmiş ama ödenmemiş olanlar bugünün borcudur.
        var sirali = olaylar.Select(o => o.Tarih < bugun ? o with { Tarih = bugun } : o).Where(o => o.Tarih <= bugun.AddDays(gun))
            .OrderBy(o => o.Tarih).ThenBy(o => o.Tl).ToList();
        var gunluk_ = sirali.ToLookup(o => o.Tarih);
        var bakiye = baslangic;
        var gunler = new List<AkisGunu>(gun + 1);
        for (var i = 0; i <= gun; i++)
        {
            var tarih = bugun.AddDays(i);
            bakiye += gunluk_[tarih].Sum(o => o.Tl) - (i == 0 ? 0 : gunluk);
            gunler.Add(new AkisGunu(tarih, bakiye));
        }
        return new NakitAkisi(baslangic, gunluk, gunler, sirali);
    }
}
