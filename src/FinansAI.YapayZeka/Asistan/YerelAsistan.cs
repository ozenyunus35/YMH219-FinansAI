using System.Globalization;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka.Kategori;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.YapayZeka.Asistan;

/// <summary>
/// İnternetsiz ve ücretsiz çalışan motor. Soruda geçen sözcüklerden ne istendiğini ve hangi dönemin
/// sorulduğunu bulur, yanıtı uygulamanın kendi hesaplarından kurar. Dil modeli değildir; yalnızca
/// tanıdığı konularda yanıt verir ve tanımadığını açıkça söyler.
/// </summary>
public sealed class YerelAsistan : IAsistan
{
    public const string Motor = "Yerel";

    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] _aylar = ["ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik"];

    private readonly HesapServisi _hesaplar;
    private readonly IslemServisi _islemler;
    private readonly AnalizServisi _analiz;
    private readonly ButceServisi _butceler;
    private readonly HedefServisi _hedefler;
    private readonly AbonelikServisi _abonelikler;
    private readonly BorcServisi _borclar;
    private readonly HarcamaTahmincisi _tahminci;
    private readonly UyariServisi _uyarilar;
    private readonly TimeProvider _saat;

    /// <summary>Sırayla denenir; ilk eşleşen konu yanıtlar. Özel konular genel olanlardan öncedir.</summary>
    private readonly (string[] Sozcukler, Func<Soru, CancellationToken, Task<string>> Yanitla)[] _konular;

    public YerelAsistan(HesapServisi hesaplar, IslemServisi islemler, AnalizServisi analiz, ButceServisi butceler, HedefServisi hedefler,
        AbonelikServisi abonelikler, BorcServisi borclar, HarcamaTahmincisi tahminci, UyariServisi uyarilar, TimeProvider saat)
    {
        (_hesaplar, _islemler, _analiz, _butceler, _hedefler) = (hesaplar, islemler, analiz, butceler, hedefler);
        (_abonelikler, _borclar, _tahminci, _uyarilar, _saat) = (abonelikler, borclar, tahminci, uyarilar, saat);
        _konular =
        [
            (["tahmin", "ay sonu", "ay sonunda", "bu gidisle"], TahminAsync),
            (["sira disi", "siradisi", "uyari", "supheli", "anormal", "garip", "iki kez"], UyarilarAsync),
            (["butce", "limitim"], ButcelerAsync),
            (["hedef", "biriktir", "birikim hedef"], HedeflerAsync),
            (["taksit", "borc", "alacak"], BorclarAsync),
            (["abonelik", "yaklasan", "duzenli odeme", "faturalarim ne zaman", "ne zaman odenecek"], YaklasanlarAsync),
            (["tasarruf", "oneri", "nasil azalt", "nereden kis", "ne yapmaliyim"], OneriAsync),
            (["neden", "niye", "nereye", "en cok", "dagilim", "kategori"], NedenAsync),
            (["bakiye", "ne kadar param", "param var", "net varlik", "hesabimda", "hesaplarim"], BakiyeAsync),
            (["kazandim", "gelir", "maas"], GelirAsync),
            (["harcadim", "harcama", "gider", "ne kadar", "kac lira", "odedim"], HarcamaAsync)
        ];
    }

    public async Task<AsistanYaniti> SorAsync(string soru, CancellationToken iptal = default)
    {
        var metin = " " + MetinTemizleyici.Temizle(soru) + " ";
        var sade = " " + string.Join(' ', soru.ToLower(_tr).Select(Sadelestir).Aggregate("", (a, c) => a + c).Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
        foreach (var (sozcukler, yanitla) in _konular)
            if (sozcukler.Any(s => sade.Contains(" " + s, StringComparison.Ordinal)))
                return new AsistanYaniti(await yanitla(new Soru(sade, metin, DonemiBul(sade)), iptal), Motor);
        return new AsistanYaniti("""
            Bu soruyu yerel motorla yanıtlayamıyorum. Şunları sorabilirsin:
            - Bu ay ne kadar harcadım?
            - Kasım ayında markete ne kadar verdim?
            - Bu ay neden çok harcadım?
            - Bütçemde ne kadar kaldı?
            - Ay sonunda ne kadar harcamış olurum?
            - Nasıl tasarruf edebilirim?
            """, Motor);
    }

    public void Sifirla() { }

    private async Task<string> HarcamaAsync(Soru soru, CancellationToken iptal)
    {
        var hareketler = (await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal)).Where(h => !h.Gelir).ToList();
        var (konu, eslesen) = KonuyuBul(soru, hareketler);
        if (konu is null && soru.BelirliKonu)
        {
            // Bu dönemde yok ama daha önce harcanmışsa "sıfır" demek, tanımamaktan doğrudur.
            var eski = (await _analiz.HareketlerAsync(_saat.Bugun().AddYears(-1), _saat.Bugun(), iptal)).Where(h => !h.Gelir).ToList();
            if (KonuyuBul(soru, eski).Konu is { } bilinen) return $"{soru.Donem.Ad} {bilinen} için harcaman yok.";
        }
        if (konu is null) return hareketler.Count == 0
            ? $"{soru.Donem.Ad} kayıtlı harcaman yok."
            : $"{soru.Donem.Ad} toplam {Tl(hareketler.Sum(h => h.Tl))} harcadın ({hareketler.Count} işlem). En büyük pay: {Ilk(AnalizServisi.Dagilim(hareketler), 3)}.";
        return $"{soru.Donem.Ad} {konu} için {Tl(eslesen.Sum(h => h.Tl))} harcadın ({eslesen.Count} işlem). En yükseği {eslesen.MaxBy(h => h.Tl)!.Aciklama}, {Tl(eslesen.Max(h => h.Tl))}.";
    }

    private async Task<string> GelirAsync(Soru soru, CancellationToken iptal)
    {
        var gelirler = (await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal)).Where(h => h.Gelir).ToList();
        return gelirler.Count == 0
            ? $"{soru.Donem.Ad} kayıtlı gelirin yok."
            : $"{soru.Donem.Ad} toplam gelirin {Tl(gelirler.Sum(h => h.Tl))}. " +
              string.Join(", ", gelirler.GroupBy(h => h.Kategori).OrderByDescending(g => g.Sum(h => h.Tl)).Select(g => $"{g.Key} {Tl(g.Sum(h => h.Tl))}")) + ".";
    }

    private async Task<string> NedenAsync(Soru soru, CancellationToken iptal)
    {
        var donem = soru.Donem;
        var simdi = (await _analiz.HareketlerAsync(donem.Bas, donem.Son, iptal)).Where(h => !h.Gelir).ToList();
        if (simdi.Count == 0) return $"{donem.Ad} kayıtlı harcaman yok.";
        var gun = donem.Son.DayNumber - donem.Bas.DayNumber;
        // Ay bitmediyse geçen ayın aynı gününe kadarki kısmıyla karşılaştırılır; yoksa her ayın başı "az harcadın" derdi.
        var onceBas = donem.Bas.Day == 1 ? donem.Bas.AddMonths(-1) : donem.Bas.AddDays(-gun - 1);
        var onceSon = donem.Bas.Day == 1 && donem.Son == donem.Bas.AyinSonGunu() ? onceBas.AyinSonGunu() : donem.Bas.Day == 1 ? donem.Son.AddMonths(-1) : donem.Bas.AddDays(-1);
        var once = (await _analiz.HareketlerAsync(onceBas, onceSon, iptal)).Where(h => !h.Gelir).ToList();

        var dagilim = AnalizServisi.Dagilim(simdi);
        var satirlar = new List<string> { $"{donem.Ad} {Tl(simdi.Sum(h => h.Tl))} harcadın. En çok: {Ilk(dagilim, 3)}." };
        if (once.Count > 0)
        {
            var fark = simdi.Sum(h => h.Tl) - once.Sum(h => h.Tl);
            satirlar.Add($"Bir önceki dönemin aynı günlerine göre {Tl(Math.Abs(fark))} {(fark >= 0 ? "fazla" : "az")}.");
            var onceki = AnalizServisi.Dagilim(once).ToDictionary(d => d.Kategori, d => d.Tutar);
            var artan = dagilim.Select(d => (d.Kategori, Fark: d.Tutar - onceki.GetValueOrDefault(d.Kategori))).Where(a => a.Fark > 0).OrderByDescending(a => a.Fark).Take(3).ToList();
            if (artan.Count > 0) satirlar.Add("En çok artanlar: " + string.Join(", ", artan.Select(a => $"{a.Kategori} (+{Tl(a.Fark)})")) + ".");
        }
        var enBuyuk = simdi.MaxBy(h => h.Tl)!;
        satirlar.Add($"En büyük tek harcaman {enBuyuk.Tarih.ToString("d MMMM", _tr)} günü {enBuyuk.Aciklama}, {Tl(enBuyuk.Tl)}.");
        return string.Join('\n', satirlar);
    }

    private async Task<string> BakiyeAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _hesaplar.ListeleAsync(iptal: iptal);
        var net = HesapServisi.Topla(liste);
        return $"Net varlığın {Tl(net.Net)}.\n" + string.Join('\n', liste.Select(h => $"- {h.Hesap.Ad}: {h.Bakiye.ToString("N2", _tr)} {h.Hesap.ParaBirimi}")) +
               (net.EksikKur ? "\nKuru bilinmeyen hesaplar toplama katılmadı." : "");
    }

    private async Task<string> ButcelerAsync(Soru soru, CancellationToken iptal)
    {
        var bugun = _saat.Bugun();
        var liste = await _butceler.DurumAsync(bugun.Year, bugun.Month, iptal);
        if (liste.Count == 0) return "Bu ay için bütçe tanımlamamışsın. Bütçeler ekranından ekleyebilirsin.";
        return $"Ayın bitmesine {bugun.AyinSonGunu().Day - bugun.Day} gün var.\n" + string.Join('\n', liste.Select(b =>
            b.Kalan >= 0 ? $"- {b.Kategori}: {Tl(b.Kalan)} kaldı (%{b.Yuzde:N0} kullanıldı)" : $"- {b.Kategori}: {Tl(-b.Kalan)} aşıldı"));
    }

    private async Task<string> HedeflerAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _hedefler.ListeleAsync(iptal);
        if (liste.Count == 0) return "Henüz birikim hedefin yok. Hedefler ekranından ekleyebilirsin.";
        return string.Join('\n', liste.Select(h => h.Tamamlandi
            ? $"- {h.Ad}: tamamlandı, {Tl(h.Biriken)} biriktirdin."
            : $"- {h.Ad}: %{h.Yuzde:N0} tamam, {Tl(h.Kalan)} kaldı." + (h.TahminiBitis(_saat.Bugun()) is { } t ? $" Bu hızla {t.ToString("MMMM yyyy", _tr)} gibi biter." : "")));
    }

    private async Task<string> BorclarAsync(Soru soru, CancellationToken iptal)
    {
        var acik = (await _borclar.ListeleAsync(iptal)).Where(b => !b.Kapandi).ToList();
        if (acik.Count == 0) return "Açık borcun ya da alacağın yok.";
        return string.Join('\n', acik.Select(b => $"- {b.KisiVeyaKurum}: {Tl(b.Kalan)} {(b.Yon == BorcYonu.Borcum ? "borcun" : "alacağın")} var." +
            (b.SiradakiTaksit is { } t ? $" Sıradaki {Tl(t.Tutar)}, {t.Vade.ToString("d MMMM", _tr)}." : "")));
    }

    private async Task<string> YaklasanlarAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _abonelikler.YaklasanlarAsync(30, iptal);
        if (liste.Count == 0) return "Önümüzdeki 30 günde bekleyen düzenli ödemen yok.";
        return $"Önümüzdeki 30 günde {Tl(liste.Sum(y => y.Abonelik.Tutar))} ödemen var:\n" +
               string.Join('\n', liste.Take(10).Select(y => $"- {y.Tarih.ToString("d MMMM", _tr)}: {y.Abonelik.Ad}, {Tl(y.Abonelik.Tutar)}"));
    }

    private async Task<string> TahminAsync(Soru soru, CancellationToken iptal) =>
        await _tahminci.TahminEtAsync(iptal) is { } t
            ? $"Bu ay şu ana kadar {Tl(t.SuAnaKadar)} harcadın. Ay sonunda yaklaşık {t.AySonu.ToString("N0", _tr)} TL olmasını bekliyorum ({t.EnAz.ToString("N0", _tr)} - {t.EnCok.ToString("N0", _tr)} TL arası)." +
              (t.GecmisAy < 3 ? " Geçmiş verin az olduğu için tahmin kaba." : "")
            : "Tahmin için yeterli harcama kaydın yok.";

    private async Task<string> UyarilarAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _uyarilar.BulAsync(iptal);
        return liste.Count == 0 ? "Son 30 günde sıra dışı bir şey görmedim." : string.Join('\n', liste.Take(5).Select(u => $"- {u.Aciklama}"));
    }

    private async Task<string> OneriAsync(Soru soru, CancellationToken iptal)
    {
        var bugun = _saat.Bugun();
        var ayBasi = bugun.AyinIlkGunu();
        var giderler = (await _analiz.HareketlerAsync(ayBasi.AddMonths(-3), ayBasi.AddDays(-1), iptal)).Where(h => !h.Gelir).ToList();
        if (giderler.Count == 0) return "Öneri verebilmem için en az bir aylık harcama kaydı gerekiyor.";
        var ayAdedi = giderler.Select(h => h.Tarih.AyinIlkGunu()).Distinct().Count();

        // Kira ve fatura gibi kısılması zor kalemler değil, isteğe bağlı olanlar önerilir.
        string[] esnek = ["Restoran ve kafe", "Eğlence", "Giyim", "Abonelikler", "Teknoloji"];
        var kisilabilir = giderler.Where(h => esnek.Contains(h.Kategori)).GroupBy(h => h.Kategori)
            .Select(g => (Ad: g.Key, Aylik: g.Sum(h => h.Tl) / ayAdedi)).OrderByDescending(g => g.Aylik).Take(3).ToList();
        if (kisilabilir.Count == 0) return "Harcamalarının çoğu zorunlu kalemlerde görünüyor. Bütçe ekleyerek başlayabilirsin.";
        return "Son aylara göre kısması en kolay kalemlerin:\n" +
               string.Join('\n', kisilabilir.Select(k => $"- {k.Ad}: ayda ortalama {Tl(k.Aylik)}. %20 azaltırsan ayda {Tl(k.Aylik * 0.2m)} kalır.")) +
               $"\nÜçünü birden yaparsan yılda yaklaşık {(kisilabilir.Sum(k => k.Aylik) * 0.2m * 12).ToString("N0", _tr)} TL biriktirirsin.";
    }

    /// <summary>Soruda geçen kategori ya da mağaza adını bulur. Türkçe ekler ("markete", "migrosta") için baş kısma bakılır.</summary>
    private static (string? Konu, List<Hareket> Eslesen) KonuyuBul(Soru soru, List<Hareket> hareketler)
    {
        var kelimeler = soru.KonuSozcukleri;
        foreach (var ad in hareketler.SelectMany(h => new[] { h.Kategori, h.AnaKategori }).Distinct())
            if (MetinTemizleyici.Temizle(ad).Split(' ') is var parca && parca.Any(p => p.Length >= 4 && kelimeler.Any(k => k.StartsWith(p, StringComparison.Ordinal))))
                return (ad, [.. hareketler.Where(h => h.Kategori == ad || h.AnaKategori == ad)]);
        foreach (var kelime in kelimeler.Where(k => k.Length >= 4))
        {
            var eslesen = hareketler.Where(h => MetinTemizleyici.Temizle(h.Aciklama).Split(' ').Any(p => p.Length >= 4 && kelime.StartsWith(p, StringComparison.Ordinal))).ToList();
            if (eslesen.Count > 0) return (eslesen[0].Aciklama, eslesen);
        }
        return (null, []);
    }

    private Donem DonemiBul(string soru)
    {
        var bugun = _saat.Bugun();
        var ay = bugun.AyinIlkGunu();
        var haftaBasi = bugun.AddDays(-(((int)bugun.DayOfWeek + 6) % 7));
        if (soru.Contains(" bugun")) return new("Bugün", bugun, bugun);
        if (soru.Contains(" dun ")) return new("Dün", bugun.AddDays(-1), bugun.AddDays(-1));
        if (soru.Contains(" gecen hafta")) return new("Geçen hafta", haftaBasi.AddDays(-7), haftaBasi.AddDays(-1));
        if (soru.Contains(" bu hafta")) return new("Bu hafta", haftaBasi, bugun);
        if (soru.Contains(" gecen ay")) return new("Geçen ay", ay.AddMonths(-1), ay.AddDays(-1));
        if (soru.Contains(" bu yil") || soru.Contains(" bu sene")) return new("Bu yıl", new(bugun.Year, 1, 1), bugun);
        for (var i = 0; i < 12; i++)
        {
            if (!soru.Contains(" " + _aylar[i])) continue;
            var ilk = new DateOnly(i + 1 > bugun.Month ? bugun.Year - 1 : bugun.Year, i + 1, 1);
            return new($"{_tr.TextInfo.ToTitleCase(ilk.ToString("MMMM", _tr))} ayında", ilk, ilk == ay ? bugun : ilk.AyinSonGunu());
        }
        return new("Bu ay", ay, bugun);
    }

    private static char Sadelestir(char c) => c switch
    {
        'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'â' => 'a',
        _ when char.IsLetterOrDigit(c) => c,
        _ => ' '
    };

    private static string Ilk(IEnumerable<KategoriDilimi> dilimler, int adet) =>
        string.Join(", ", dilimler.Take(adet).Select(d => $"{d.Kategori} {Tl(d.Tutar)} (%{d.Yuzde.ToString("N0", _tr)})"));

    private static string Tl(decimal tutar) => tutar.ToString("N2", _tr) + " TL";

    private sealed record Donem(string Ad, DateOnly Bas, DateOnly Son);

    private sealed record Soru(string Sade, string Temiz, Donem Donem)
    {
        private static readonly HashSet<string> _dolgu =
        [
            "ne", "kadar", "bu", "ay", "ayi", "ayda", "ayinda", "gecen", "hafta", "bugun", "dun", "yil", "sene", "harcadim", "harcama", "harcamam", "harcamalarim", "gider", "giderim",
            "icin", "toplam", "kac", "lira", "tl", "para", "verdim", "odedim", "yaptim", "benim", "mi", "ve", "ile", "bana", "soyle", "goster", "nedir", "son"
        ];

        public string[] KonuSozcukleri { get; } =
            [.. Temiz.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(k => !_dolgu.Contains(k) && !_aylar.Any(a => k.StartsWith(a, StringComparison.Ordinal)))];

        public bool BelirliKonu => KonuSozcukleri.Length > 0;
    }
}
