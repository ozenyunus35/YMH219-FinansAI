using System.Globalization;
using System.Text.RegularExpressions;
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
public sealed partial class YerelAsistan : IAsistan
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
    private readonly NakitAkisiTahmincisi _nakitAkisi;
    private readonly TasarrufOnericisi _onerici;
    private readonly TimeProvider _saat;

    /// <summary>Sırayla denenir; ilk eşleşen konu yanıtlar. Özel konular genel olanlardan öncedir.</summary>
    private readonly (Func<Soru, bool> Uyar, Func<Soru, CancellationToken, Task<string>> Yanitla)[] _konular;

    public YerelAsistan(HesapServisi hesaplar, IslemServisi islemler, AnalizServisi analiz, ButceServisi butceler, HedefServisi hedefler,
        AbonelikServisi abonelikler, BorcServisi borclar, HarcamaTahmincisi tahminci, UyariServisi uyarilar, NakitAkisiTahmincisi nakitAkisi, TimeProvider saat)
    {
        (_hesaplar, _islemler, _analiz, _butceler, _hedefler) = (hesaplar, islemler, analiz, butceler, hedefler);
        (_abonelikler, _borclar, _tahminci, _uyarilar, _nakitAkisi, _saat) = (abonelikler, borclar, tahminci, uyarilar, nakitAkisi, saat);
        _onerici = new TasarrufOnericisi(analiz, saat);
        _konular =
        [
            (Gecer("param yet", "para yet", "yeter mi", "ay sonunu cikar", "eksiye dus", "ne zaman biter", "param bite", "sonuna ne kadar kal", "sonunda ne kadar kal"), NakitAkisiAsync),
            (Gecer("tahmin", "ay sonu", "bu gidisle"), TahminAsync),
            (Gecer("sira disi", "siradisi", "uyari", "supheli", "anormal", "garip", "iki kez", "cift cek", "normal mi"), UyarilarAsync),
            (Gecer("tasarruf ettim", "tasarruf etmis", "para kaldi", "param kaldi", "biriktirdim", "biriktirmis", "elimde kal", "gelir gider"), KalanAsync),
            (Gecer("butce", "limitim"), ButcelerAsync),
            (Gecer("hedef", "biriktir"), HedeflerAsync),
            (Gecer("taksit", "borc", "alacak"), BorclarAsync),
            (s => s.Gecer("maas", "gelir") && s.Gecer("ne zaman"), GelirGunuAsync),
            (Gecer("abonelik", "yaklasan", "duzenli odeme", "sabit gider", "hangi fatura", "faturalarim ne zaman", "ne zaman od", "ne zaman cek"), YaklasanlarAsync),
            (s => s.Gecer("karsilastir", "artti mi", "azaldi mi", "artmis mi", "azalmis mi") || (s.Gecer("gecen ay") && s.Gecer("bu ay", "gore", "fazla")), KarsilastirAsync),
            (Gecer("ortalama", "gunluk", "her gun"), OrtalamaAsync),
            (Gecer("en pahali", "en buyuk", "en yuksek"), EnBuyukAsync),
            (s => s.Gecer("en cok") && s.Gecer("hangi market", "hangi magaza", "hangi yer", "nerede", "nerde"), EnCokGidilenAsync),
            (Gecer("kac islem", "kac tane", "kac kere", "kac kez", "kac defa", "gittim mi", "yaptim mi", "aldim mi"), SayiAsync),
            (Gecer("tasarruf", "oneri", "nasil azalt", "nereden kis", "ne yapmaliyim"), OneriAsync),
            (Gecer("neden", "niye", "nereye", "en cok", "dagilim", "kategori"), NedenAsync),
            (Gecer("bakiye", "ne kadar param", "param var", "param ne kadar", "varlig", "varlik", "hesabimda", "hesaplarim"), BakiyeAsync),
            (Gecer("kazan", "gelir", "maas"), GelirAsync),
            (Gecer("harc", "gider", "ne kadar", "kac lira", "kac para", "odedim", "verdim"), HarcamaAsync)
        ];

        static Func<Soru, bool> Gecer(params string[] sozcukler) => s => s.Gecer(sozcukler);
    }

    public async Task<AsistanYaniti> SorAsync(string soru, CancellationToken iptal = default)
    {
        var sade = $" {string.Join(' ', string.Concat(soru.ToLower(_tr).Select(Sadelestir)).Split(' ', StringSplitOptions.RemoveEmptyEntries))} ";
        var cozulen = new Soru(sade, MetinTemizleyici.Temizle(soru), DonemiBul(sade));
        if (await AdiyleBulAsync(cozulen, iptal) is { } dogrudan) return new AsistanYaniti(dogrudan, Motor);
        foreach (var (uyar, yanitla) in _konular)
            if (uyar(cozulen)) return new AsistanYaniti(await yanitla(cozulen, iptal), Motor);
        return new AsistanYaniti("""
            Bu soruyu yerel motorla yanıtlayamıyorum. Şunları sorabilirsin:
            - Bu ay ne kadar harcadım?
            - Kasım ayında markete ne kadar verdim?
            - Bu ay geçen aya göre fazla mı harcadım?
            - Param ay sonuna yeter mi?
            - Kart borcum ne kadar?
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
            : (soru.TaninmayanKonu is { } ad ? $"\"{ad}\" ile eşleşen bir kayıt bulamadım. " : "") + $"{soru.Donem.Ad} toplam {Tl(hareketler.Sum(h => h.Tl))} harcadın ({hareketler.Count} işlem). En büyük pay: {Ilk(AnalizServisi.Dagilim(hareketler), 3)}.";
        return $"{soru.Donem.Ad} {konu} için {Tl(eslesen.Sum(h => h.Tl))} harcadın ({eslesen.Count} işlem). En yükseği {eslesen.MaxBy(h => h.Tl)!.Aciklama}, {Tl(eslesen.Max(h => h.Tl))}.";
    }

    /// <summary>Soruda bir hedefin ya da düzenli ödemenin adı geçiyorsa yalnızca onu yanıtlar ("yaz tatili için ne kadar kaldı").</summary>
    private async Task<string?> AdiyleBulAsync(Soru soru, CancellationToken iptal)
    {
        if (soru.Gecer("ne kadar kaldi", "ne kadar kald", "ne zaman bit", "biriktirdim", "tamamlan") && (await _hedefler.ListeleAsync(iptal)).Find(h => soru.AdiGecer(h.Ad)) is { } hedef)
            return HedefYaz(hedef);
        if (soru.Gecer("ne zaman") && (await _abonelikler.YaklasanlarAsync(400, iptal)).Find(y => soru.AdiGecer(y.Abonelik.Ad)) is { } odeme)
            return $"{odeme.Abonelik.Ad} için sıradaki ödeme {Gun(odeme.Tarih)} günü, {OdemeTutari(odeme)}.";
        return null;
    }

    private async Task<string> NakitAkisiAsync(Soru soru, CancellationToken iptal)
    {
        var bugun = _saat.Bugun();
        // "Ay sonuna yeter mi?" sorusu ayın son günlerinde sorulursa gelecek ayın sonu anlaşılır.
        var kalan = bugun.AyinSonGunu().DayNumber - bugun.DayNumber;
        var akis = await _nakitAkisi.HesaplaAsync(kalan < 5 ? bugun.AddMonths(1).AyinSonGunu().DayNumber - bugun.DayNumber : kalan, iptal);
        var buyukler = akis.Olaylar.Where(o => o.Tl < 0).OrderBy(o => o.Tl).Take(3).ToList();
        return akis.Yorum() + (buyukler.Count == 0 ? "" : "\nEn büyük çıkışlar: " + string.Join(", ", buyukler.Select(o => $"{o.Ad} {Tl(-o.Tl)} ({Gun(o.Tarih)})")) + ".");
    }

    private async Task<string> KalanAsync(Soru soru, CancellationToken iptal)
    {
        var hareketler = await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal);
        var (gelir, gider) = (hareketler.Where(h => h.Gelir).Sum(h => h.Tl), hareketler.Where(h => !h.Gelir).Sum(h => h.Tl));
        return $"{soru.Donem.Ad} gelirin {Tl(gelir)}, giderin {Tl(gider)}. " + (gelir >= gider ? $"Geriye {Tl(gelir - gider)} kaldı." : $"Gelirinden {Tl(gider - gelir)} fazla harcadın.");
    }

    private async Task<string> KarsilastirAsync(Soru soru, CancellationToken iptal)
    {
        var aylar = AylariBul(soru.Sade).Distinct().Order().ToList();
        if (aylar.Count < 2) return await NedenAsync(soru with { Donem = aylar.Count == 1 ? AyDonemi(aylar[0]) : BuAy }, iptal);
        var (once, sonra) = (await GiderAsync(aylar[0]), await GiderAsync(aylar[1]));
        var fark = sonra - once;
        return $"{AyDonemi(aylar[0]).Ad} {Tl(once)}, {AyDonemi(aylar[1]).Ad.ToLower(_tr)} {Tl(sonra)} harcadın. İkincisi {Tl(Math.Abs(fark))} {(fark >= 0 ? "fazla" : "az")}.";

        async Task<decimal> GiderAsync(DateOnly ay) => (await _analiz.HareketlerAsync(ay, ay.AyinSonGunu(), iptal)).Where(h => !h.Gelir).Sum(h => h.Tl);
    }

    private async Task<string> OrtalamaAsync(Soru soru, CancellationToken iptal)
    {
        var buAy = _saat.Bugun().AyinIlkGunu();
        var giderler = (await _analiz.HareketlerAsync(buAy.AddMonths(-3), buAy.AddDays(-1), iptal)).Where(h => !h.Gelir).ToList();
        var ayAdedi = giderler.Select(h => h.Tarih.AyinIlkGunu()).Distinct().Count();
        if (ayAdedi == 0) return "Ortalama verebilmem için en az bir aylık harcama kaydı gerekiyor.";
        var (konu, eslesen) = KonuyuBul(soru, giderler);
        var aylik = (konu is null ? giderler : eslesen).Sum(h => h.Tl) / ayAdedi;
        return $"Son {ayAdedi} ayın ortalamasına göre {(konu is null ? "" : konu + " için ")}ayda {Tl(aylik)}, günde yaklaşık {Tl(aylik * 12 / 365)} harcıyorsun.";
    }

    private async Task<string> EnBuyukAsync(Soru soru, CancellationToken iptal)
    {
        var giderler = (await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal)).Where(h => !h.Gelir).ToList();
        if (KonuyuBul(soru, giderler) is { Konu: not null } k) giderler = k.Eslesen;
        if (giderler.Count == 0) return $"{soru.Donem.Ad} kayıtlı harcaman yok.";
        return $"{soru.Donem.Ad} en büyük harcamaların:\n" + string.Join('\n', giderler.OrderByDescending(h => h.Tl).Take(3).Select(h => $"- {h.Aciklama}: {Tl(h.Tl)}, {Gun(h.Tarih)}"));
    }

    private async Task<string> EnCokGidilenAsync(Soru soru, CancellationToken iptal)
    {
        var giderler = (await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal)).Where(h => !h.Gelir).ToList();
        if (KonuyuBul(soru, giderler) is { Konu: not null } k) giderler = k.Eslesen;
        if (giderler.Count == 0) return $"{soru.Donem.Ad} kayıtlı harcaman yok.";
        return $"{soru.Donem.Ad} en çok harcadığın yerler:\n" + string.Join('\n', giderler.GroupBy(h => h.Aciklama).OrderByDescending(g => g.Sum(h => h.Tl)).Take(5)
            .Select(g => $"- {g.Key}: {Tl(g.Sum(h => h.Tl))} ({g.Count()} işlem)"));
    }

    private async Task<string> SayiAsync(Soru soru, CancellationToken iptal)
    {
        var hareketler = await _analiz.HareketlerAsync(soru.Donem.Bas, soru.Donem.Son, iptal);
        var (konu, eslesen) = KonuyuBul(soru, hareketler);
        if (konu is not null) return $"{soru.Donem.Ad} {konu} için {eslesen.Count} kayıt var, toplam {Tl(eslesen.Sum(h => h.Tl))}.";
        if (soru.BelirliKonu) return $"{soru.Donem.Ad} \"{soru.IlkKonu}\" ile eşleşen bir kayıt yok.";
        var tumu = await _islemler.ListeleAsync(new IslemFiltresi(soru.Donem.Bas, soru.Donem.Son), iptal);
        return $"{soru.Donem.Ad} {tumu.Count} işlemin var: {tumu.Count(i => i.Tur == IslemTuru.Gider)} gider, {tumu.Count(i => i.Tur == IslemTuru.Gelir)} gelir, {tumu.Count(i => i.Tur == IslemTuru.Transfer)} transfer.";
    }

    private async Task<string> GelirGunuAsync(Soru soru, CancellationToken iptal)
    {
        var bugun = _saat.Bugun();
        var gelirler = TekrarBulucu.Bul(await _analiz.HareketlerAsync(bugun.AddMonths(-6), bugun, iptal), bugun).Where(t => t.Gelir).ToList();
        return gelirler.Count == 0 ? "Her ay düzenli gelen bir gelir göremedim."
            : string.Join('\n', gelirler.Select(t => $"{t.Ad} her ay {t.SonTarih.Day}. gün civarında geliyor. Sıradakini {Gun(t.Siradaki(bugun))} günü bekliyorum, yaklaşık {Tl(t.Tutar)}."));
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
        var (bugun, ay) = (_saat.Bugun(), soru.Donem.Bas);
        var liste = await _butceler.DurumAsync(ay.Year, ay.Month, iptal);
        if (liste.Count == 0) return $"{AyDonemi(ay).Ad} için bütçe tanımlamamışsın. Planlama bölümündeki Bütçe sayfasından ekleyebilirsin.";
        return (ay.AyinIlkGunu() == bugun.AyinIlkGunu() ? $"Ayın bitmesine {bugun.AyinSonGunu().Day - bugun.Day} gün var." : $"{AyDonemi(ay).Ad} bütçelerin:") + "\n" + string.Join('\n', liste.Select(b =>
            b.Kalan >= 0 ? $"- {b.Kategori}: {Tl(b.Kalan)} kaldı (%{b.Yuzde:N0} kullanıldı)" : $"- {b.Kategori}: {Tl(-b.Kalan)} aşıldı"));
    }

    private async Task<string> HedeflerAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _hedefler.ListeleAsync(iptal);
        if (liste.Count == 0) return "Henüz birikim hedefin yok. Planlama bölümündeki Hedefler sayfasından ekleyebilirsin.";
        return string.Join('\n', liste.Select(h => "- " + HedefYaz(h)));
    }

    private string HedefYaz(Hedef h) => h.Tamamlandi
        ? $"{h.Ad}: tamamlandı, {Tl(h.Biriken)} biriktirdin."
        : $"{h.Ad}: %{h.Yuzde:N0} tamam, {Tl(h.Kalan)} kaldı." + (h.TahminiBitis(_saat.Bugun()) is { } t ? $" Bu hızla {t.ToString("MMMM yyyy", _tr)} gibi biter." : "");

    private async Task<string> BorclarAsync(Soru soru, CancellationToken iptal)
    {
        var acik = (await _borclar.ListeleAsync(iptal)).Where(b => !b.Kapandi).ToList();
        // Kart borcu ayrı bir borç kaydı değil, kartın eksi bakiyesidir.
        var kartlar = (await _hesaplar.ListeleAsync(iptal: iptal)).Where(h => h.Hesap is KrediKarti && h.Bakiye < 0).ToList();
        if (acik.Count == 0 && kartlar.Count == 0) return "Açık borcun ya da alacağın yok, kart borcun da görünmüyor.";
        return string.Join('\n', kartlar.Select(k => $"- {k.Hesap.Ad}: {(-k.Bakiye).ToString("N2", _tr)} {(k.Hesap.ParaBirimi == ParaBirimi.TRY ? "TL" : k.Hesap.ParaBirimi)} kart borcun var, {k.Kullanilabilir.ToString("N0", _tr)} limitin boş.")
            .Concat(acik.Select(b => $"- {b.KisiVeyaKurum}: {Tl(b.Kalan)} {(b.Yon == BorcYonu.Borcum ? "borcun" : "alacağın")} var, {b.Taksitler.Count(t => !t.Odendi)} taksit kaldı." +
                (b.SiradakiTaksit is { } t ? $" Sıradaki {Tl(t.Tutar)}, {Gun(t.Vade)}." : ""))));
    }

    private async Task<string> YaklasanlarAsync(Soru soru, CancellationToken iptal)
    {
        var liste = await _abonelikler.YaklasanlarAsync(30, iptal);
        if (liste.Count == 0) return "Önümüzdeki 30 günde bekleyen düzenli ödemen yok.";
        return $"Önümüzdeki 30 günde {Tl(liste.Sum(y => y.Tl ?? 0))} ödemen var:\n" +
               string.Join('\n', liste.Take(10).Select(y => $"- {Gun(y.Tarih)}: {y.Abonelik.Ad}, {OdemeTutari(y)}"));
    }

    private static string OdemeTutari(YaklasanOdeme y) => y.Birim == ParaBirimi.TRY ? Tl(y.Abonelik.Tutar) : $"{y.Abonelik.Tutar.ToString("N2", _tr)} {y.Birim}";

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
        if (await _onerici.BulAsync(iptal) is not { } oneriler) return "Öneri verebilmem için en az bir aylık harcama kaydı gerekiyor.";
        if (oneriler.Count == 0) return "Harcamalarının çoğu zorunlu kalemlerde görünüyor. Bütçe ekleyerek başlayabilirsin.";
        return "Son aylara göre kısması en kolay kalemlerin:\n" +
               string.Join('\n', oneriler.Select(o => $"- {o.Kategori}: ayda ortalama {Tl(o.AylikOrtalama)}. %{TasarrufOnericisi.AzaltmaOrani * 100:N0} azaltırsan ayda {Tl(o.AylikKazanc)} kalır.")) +
               $"\nHepsini birden yaparsan yılda yaklaşık {(oneriler.Sum(o => o.AylikKazanc) * 12).ToString("N0", _tr)} TL biriktirirsin.";
    }

    /// <summary>Soruda geçen kategori ya da mağaza adını bulur. Türkçe ekler ("markete", "migrosta", "yemeğe") için baş kısma bakılır.</summary>
    private static (string? Konu, List<Hareket> Eslesen) KonuyuBul(Soru soru, List<Hareket> hareketler)
    {
        // En uzun eşleşme kazanır: "yemeksepeti" sorusu Yemek kategorisine değil, o adı taşıyan yere aittir.
        var kategori = hareketler.SelectMany(h => new[] { h.Kategori, h.AnaKategori }).Distinct()
            .Select(ad => (Ad: ad, Uzunluk: Uzunluk(MetinTemizleyici.Temizle(ad).Split(' ').Select(Kok)))).OrderByDescending(k => k.Uzunluk).FirstOrDefault();
        var yer = hareketler.Select(h => h.Aciklama).Distinct()
            .Select(ad => (Ad: ad, Uzunluk: Uzunluk(MetinTemizleyici.Temizle(ad).Split(' ').Select(Sertlestir)))).OrderByDescending(y => y.Uzunluk).FirstOrDefault();
        if (yer.Uzunluk > kategori.Uzunluk)
        {
            var kelime = MetinTemizleyici.Temizle(yer.Ad).Split(' ').Select(Sertlestir).First(p => p.Length == yer.Uzunluk && soru.KonuKokleri.Any(k => EkAlmisi(k, p)));
            return (yer.Ad, [.. hareketler.Where(h => MetinTemizleyici.Temizle(h.Aciklama).Split(' ').Select(Sertlestir).Contains(kelime))]);
        }
        return kategori.Uzunluk == 0 ? (null, []) : (kategori.Ad, [.. hareketler.Where(h => h.Kategori == kategori.Ad || h.AnaKategori == kategori.Ad)]);

        int Uzunluk(IEnumerable<string> parcalar) => parcalar.Where(p => p.Length >= 4 && soru.KonuKokleri.Any(k => EkAlmisi(k, p))).Select(p => p.Length).DefaultIfEmpty(0).Max();
    }

    /// <summary>Sözcük, adın kendisi ya da çekim eki almış hali mi? "yemeğe" evet, "yemeksepeti" hayır.</summary>
    private static bool EkAlmisi(string sozcuk, string ad) => sozcuk.StartsWith(ad, StringComparison.Ordinal) && EkKalibi().IsMatch(sozcuk[ad.Length..]);

    /// <summary>Çoğul, iyelik ve hal ekleri; ünsüzler <see cref="Sertlestir"/> sonrası halleriyle yazılır.</summary>
    [GeneratedRegex("^(l[ae]r)?(s?[iu])?(m|n|k|m[iu]z|n[iu]z)?[ny]?([aeiu]|t[ae]n?|l[ae]|[iu]n)?$")]
    private static partial Regex EkKalibi();

    /// <summary>"yemek" ile "yemeğe", "sağlık" ile "sağlığa" aynı sayılsın diye yumuşayan harfleri sertleştirir.</summary>
    private static string Sertlestir(string s) => s.Replace('g', 'k').Replace('b', 'p').Replace('d', 't');

    /// <summary>"Faturalar" kategorisi "faturaya" sorusunu karşılasın diye çoğul eki atılır.</summary>
    private static string Kok(string s) => Sertlestir(s.Length > 6 && (s.EndsWith("lar") || s.EndsWith("ler")) ? s[..^3] : s);

    private Donem BuAy => new("Bu ay", _saat.Bugun().AyinIlkGunu(), _saat.Bugun());

    private Donem AyDonemi(DateOnly ay)
    {
        var (bugun, ilk) = (_saat.Bugun(), ay.AyinIlkGunu());
        var ad = _tr.TextInfo.ToTitleCase(ilk.ToString("MMMM", _tr)) + (ilk.Year == bugun.Year || ilk > bugun.AddYears(-1) ? "" : " " + ilk.Year);
        return new($"{ad} ayında", ilk, ilk == bugun.AyinIlkGunu() ? bugun : ilk.AyinSonGunu());
    }

    /// <summary>"kasımda", "aralığı" gibi ek almış ay adlarını da tanır.</summary>
    private static bool AyAdiMi(string sozcuk, int ay) => sozcuk.StartsWith(_aylar[ay], StringComparison.Ordinal) || (_aylar[ay][^1] == 'k' && sozcuk.StartsWith(_aylar[ay][..^1] + "g", StringComparison.Ordinal));
    private static bool AyAdiMi(string sozcuk) => Enumerable.Range(0, 12).Any(ay => AyAdiMi(sozcuk, ay));

    /// <summary>Soruda adı geçen aylar. Yıl yazılmadıysa en yakın geçmişteki ay anlaşılır.</summary>
    private IEnumerable<DateOnly> AylariBul(string soru)
    {
        var bugun = _saat.Bugun();
        var yil = YilKalibi().Match(soru) is { Success: true } m ? int.Parse(m.Value) : (int?)null;
        for (var i = 0; i < 12; i++)
            if (soru.Split(' ').Any(k => AyAdiMi(k, i)))
                yield return new DateOnly(yil ?? (i + 1 > bugun.Month ? bugun.Year - 1 : bugun.Year), i + 1, 1);
    }

    private Donem DonemiBul(string soru)
    {
        var bugun = _saat.Bugun();
        var ay = bugun.AyinIlkGunu();
        var haftaBasi = bugun.AddDays(-(((int)bugun.DayOfWeek + 6) % 7));
        if (SonKalibi().Match(soru) is { Success: true } son && int.Parse(son.Groups[1].Value) is > 0 and < 1000 and var adet)
            return new($"Son {adet} {(son.Groups[2].Value switch { "gun" => "günde", "hafta" => "haftada", _ => "ayda" })}",
                (son.Groups[2].Value switch { "gun" => bugun.AddDays(-adet), "hafta" => bugun.AddDays(-7 * adet), _ => bugun.AddMonths(-adet) }).AddDays(1), bugun);
        if (soru.Contains(" bugun")) return new("Bugün", bugun, bugun);
        if (soru.Contains(" dun ")) return new("Dün", bugun.AddDays(-1), bugun.AddDays(-1));
        if (soru.Contains(" gecen hafta")) return new("Geçen hafta", haftaBasi.AddDays(-7), haftaBasi.AddDays(-1));
        if (soru.Contains(" bu hafta")) return new("Bu hafta", haftaBasi, bugun);
        if (soru.Contains(" gecen ay")) return new("Geçen ay", ay.AddMonths(-1), ay.AddDays(-1));
        if (soru.Contains(" gecen yil") || soru.Contains(" gecen sene")) return new("Geçen yıl", new(bugun.Year - 1, 1, 1), new(bugun.Year - 1, 12, 31));
        if (soru.Contains(" bu yil") || soru.Contains(" bu sene")) return new("Bu yıl", new(bugun.Year, 1, 1), bugun);
        if (AylariBul(soru).ToList() is { Count: > 0 } aylar) return AyDonemi(aylar[0]);
        if (YilKalibi().Match(soru) is { Success: true } m && int.Parse(m.Value) is var yil && yil <= bugun.Year)
            return new($"{yil} yılında", new(yil, 1, 1), yil == bugun.Year ? bugun : new(yil, 12, 31));
        return BuAy;
    }

    [GeneratedRegex(@"\b20\d\d\b")]
    private static partial Regex YilKalibi();

    [GeneratedRegex(@" son (\d{1,3}) (gun|hafta|ay)")]
    private static partial Regex SonKalibi();

    private static string Gun(DateOnly tarih) => tarih.ToString("d MMMM", _tr);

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

    /// <param name="Sade">Harfleri sadeleştirilmiş soru; başında ve sonunda boşluk vardır.</param>
    /// <param name="Temiz">Anlam taşımayan sözcükleri atılmış soru.</param>
    private sealed record Soru(string Sade, string Temiz, Donem Donem)
    {
        private static readonly HashSet<string> _dolgu =
        [
            "ne", "kadar", "bu", "ay", "ayi", "ayda", "ayinda", "aya", "aydan", "gecen", "hafta", "haftada", "bugun", "dun", "yil", "sene", "gun", "gunde", "gunluk", "aylik", "her",
            "gider", "giderim", "giderlerim", "icin", "toplam", "kac", "lira", "tl", "para", "param", "verdim", "odedim", "yaptim", "gittim", "aldim", "benim", "mi", "mu", "ve", "ile", "bana",
            "soyle", "goster", "nedir", "son", "gore", "fazla", "daha", "az", "cok", "en", "hangi", "hangisi", "hangisinde", "tane", "kere", "kez", "defa", "ortalama", "simdiye", "su", "ana", "var",
            "pahali", "buyuk", "yuksek", "acaba", "peki", "zaman", "oldu", "olmus", "nerede", "nereye", "yerde", "arasinda", "kayit", "kaydim"
        ];

        /// <summary>Günlük dilde kategoriyi başka adla anan sözcükler.</summary>
        private static readonly Dictionary<string, string> _esAnlam = new()
        {
            ["benzin"] = "akaryakit", ["mazot"] = "akaryakit", ["yakit"] = "akaryakit", ["kiyafet"] = "giyim", ["elbise"] = "giyim", ["ayakkabi"] = "giyim",
            ["ilac"] = "saglik", ["doktor"] = "saglik", ["disarida"] = "restoran", ["lokanta"] = "restoran", ["kahve"] = "kafe", ["otobus"] = "tasima", ["sinema"] = "eglence"
        };

        private string[] Sozcukler { get; } =
            [.. Temiz.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(k => !_dolgu.Contains(k) && !k.StartsWith("harc") && !AyAdiMi(k))];

        public string[] KonuKokleri => [.. Sozcukler.Select(k => Sertlestir(_esAnlam.FirstOrDefault(e => k.StartsWith(e.Key, StringComparison.Ordinal)).Value ?? k))];

        public bool BelirliKonu => Sozcukler.Length > 0;
        public string IlkKonu => Sozcukler[0];

        /// <summary>"kuaföre", "kitaba" gibi yönelme ekli bir sözcük; harcamanın ne için olduğu sorulmuştur ama kayıtlarda karşılığı yoktur.</summary>
        public string? TaninmayanKonu => Sozcukler.FirstOrDefault(k => k.Length > 4 && k[^1] is 'e' or 'a');

        public bool Gecer(params string[] sozcukler) => sozcukler.Any(s => Sade.Contains(" " + s, StringComparison.Ordinal));

        public bool AdiGecer(string ad) => MetinTemizleyici.Temizle(ad).Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } parca && parca.All(p => Gecer(p));
    }
}
