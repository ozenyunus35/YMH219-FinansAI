using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.YapayZeka.Asistan;

/// <summary>
/// Asistanın kullanabildiği, yalnızca okuyan bir araç. Dil modeli rakamları tahmin etmez; gerçek sayıyı
/// bu araçlardan ister. Hiçbir araç kayıt ekleyemez, değiştiremez ya da silemez.
/// </summary>
public abstract class FinansAraci
{
    private static readonly JsonSerializerOptions _json = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    public abstract string Ad { get; }
    public abstract string Aciklama { get; }

    /// <summary>JSON Schema biçiminde parametreler. Anahtar: parametre adı.</summary>
    public virtual IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object>();

    public async Task<string> CalistirAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal) =>
        JsonSerializer.Serialize(await HesaplaAsync(girdi, iptal), _json);

    protected abstract Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal);

    protected static string? Metin(IReadOnlyDictionary<string, JsonElement> g, string ad) =>
        g.TryGetValue(ad, out var d) && d.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(d.GetString()) ? d.GetString() : null;

    protected static int Sayi(IReadOnlyDictionary<string, JsonElement> g, string ad, int varsayilan, int enAz, int enCok) =>
        g.TryGetValue(ad, out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetInt32(out var s) ? Math.Clamp(s, enAz, enCok) : varsayilan;

    protected static DateOnly? Tarih(IReadOnlyDictionary<string, JsonElement> g, string ad)
    {
        if (Metin(g, ad) is not { } metin) return null;
        return DateOnly.TryParseExact(metin.Length == 7 ? metin + "-01" : metin, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t : throw new DogrulamaHatasi(ad, $"\"{metin}\" geçerli bir tarih değil. yyyy-MM-dd ya da yyyy-MM kullan.");
    }

    protected static object Alan(string tur, string aciklama) => new { type = tur, description = aciklama };
}

public sealed class HesaplarAraci(HesapServisi hesaplar) : FinansAraci
{
    public override string Ad => "hesaplar";
    public override string Aciklama => "Kullanıcının hesaplarını, güncel bakiyelerini, kart borçlarını ve toplam net varlığını TL olarak verir.";

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var liste = await hesaplar.ListeleAsync(iptal: iptal);
        var net = HesapServisi.Topla(liste);
        return new
        {
            hesaplar = liste.Select(h => new { ad = h.Hesap.Ad, tur = h.Hesap.TurAdi, bakiye = h.Bakiye, para_birimi = h.Hesap.ParaBirimi.ToString(), tl_karsiligi = h.TlKarsiligi }),
            toplam_varlik_tl = net.Varliklar, toplam_borc_tl = net.Borclar, net_varlik_tl = net.Net, kuru_bilinmeyen_hesap_var = net.EksikKur
        };
    }
}

public sealed class AylikOzetAraci(AnalizServisi analiz, TimeProvider saat) : FinansAraci
{
    public override string Ad => "aylik_ozet";
    public override string Aciklama => "Bir ayın toplam gelirini, giderini, tasarruf oranını ve giderlerin kategorilere dağılımını, bir önceki ayla karşılaştırmalı verir. Belirli bir ayda nereye harcandığını ya da neden arttığını anlamak için kullan.";
    public override IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object>
    {
        ["ay"] = Alan("string", "yyyy-MM biçiminde ay. Verilmezse içinde bulunulan ay.")
    };

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var ay = (Tarih(girdi, "ay") ?? saat.Bugun()).AyinIlkGunu();
        var ozet = await analiz.OzetAsync(ay, iptal);
        var once = (await analiz.GiderDagilimiAsync(ay.AddMonths(-1), ay.AddDays(-1), iptal)).ToDictionary(d => d.Kategori, d => d.Tutar);
        return new
        {
            ay = ay.ToString("yyyy-MM"), ay_tamamlandi = ay.AyinSonGunu() < saat.Bugun(),
            gelir = ozet.BuAy.Gelir, gider = ozet.BuAy.Gider, net = ozet.BuAy.Net, tasarruf_orani_yuzde = ozet.BuAy.TasarrufOrani,
            onceki_ay = new { gelir = ozet.GecenAy.Gelir, gider = ozet.GecenAy.Gider }, gider_degisimi_yuzde = ozet.OncekiAyaGore,
            kategoriler = (await analiz.GiderDagilimiAsync(ay, ay.AyinSonGunu(), iptal))
                .Select(d => new { kategori = d.Kategori, tutar = d.Tutar, yuzde = d.Yuzde, onceki_ay = once.GetValueOrDefault(d.Kategori) })
        };
    }
}

public sealed class AylikSeriAraci(AnalizServisi analiz) : FinansAraci
{
    public override string Ad => "aylik_seri";
    public override string Aciklama => "Son ayların gelir ve gider toplamlarını sırayla verir. Eğilim ya da ortalama sorulduğunda kullan.";
    public override IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object> { ["ay_adedi"] = Alan("integer", "Kaç ay (1-24). Varsayılan 6.") };

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal) =>
        (await analiz.AylikSeriAsync(Sayi(girdi, "ay_adedi", 6, 1, 24), iptal: iptal)).Select(a => new { ay = a.Ay.ToString("yyyy-MM"), gelir = a.Gelir, gider = a.Gider, net = a.Net });
}

public sealed class IslemAraAraci(IslemServisi islemler) : FinansAraci
{
    public override string Ad => "islem_ara";
    public override string Aciklama => "İşlemleri metin, tarih aralığı ve türe göre arar; eşleşenlerin toplamını, adedini ve ilk satırlarını verir. Belirli bir mağaza, kategori ya da en büyük harcamalar sorulduğunda kullan.";
    public override IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object>
    {
        ["metin"] = Alan("string", "Açıklama, kategori ya da etikette aranacak sözcük, örneğin \"migros\"."),
        ["baslangic"] = Alan("string", "yyyy-MM-dd. Dahil."),
        ["bitis"] = Alan("string", "yyyy-MM-dd. Dahil."),
        ["tur"] = new { type = "string", @enum = new[] { "gider", "gelir", "transfer" } },
        ["siralama"] = new { type = "string", @enum = new[] { "tarih", "tutar" }, description = "Varsayılan tarih (yeniden eskiye)." },
        ["en_fazla"] = Alan("integer", "Dönecek satır sayısı (1-50). Varsayılan 15.")
    };

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        IslemTuru? tur = Metin(girdi, "tur") switch { "gider" => IslemTuru.Gider, "gelir" => IslemTuru.Gelir, "transfer" => IslemTuru.Transfer, _ => null };
        var satirlar = await islemler.ListeleAsync(new IslemFiltresi(Tarih(girdi, "baslangic"), Tarih(girdi, "bitis"), tur, Arama: Metin(girdi, "metin")), iptal);
        var sirali = Metin(girdi, "siralama") == "tutar" ? satirlar.OrderByDescending(s => Math.Abs(s.Tutar)) : satirlar.AsEnumerable();
        return new
        {
            adet = satirlar.Count,
            toplamlar = satirlar.GroupBy(s => (s.Tur, s.ParaBirimi)).Select(g => new { tur = g.Key.Tur.ToString().ToLowerInvariant(), para_birimi = g.Key.ParaBirimi.ToString(), tutar = Math.Abs(g.Sum(s => s.Tutar)) }),
            satirlar = sirali.Take(Sayi(girdi, "en_fazla", 15, 1, 50)).Select(s => new { tarih = s.Tarih.ToString("yyyy-MM-dd"), aciklama = s.Aciklama, kategori = s.Kategori, tutar = s.Tutar, para_birimi = s.ParaBirimi.ToString(), hesap = s.Hesap })
        };
    }
}

public sealed class ButcelerAraci(ButceServisi butceler, TimeProvider saat) : FinansAraci
{
    public override string Ad => "butceler";
    public override string Aciklama => "Bu ayın kategori bütçelerini, harcanan ve kalan tutarları verir.";

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var bugun = saat.Bugun();
        return new
        {
            ayin_kalan_gunu = bugun.AyinSonGunu().Day - bugun.Day,
            butceler = (await butceler.DurumAsync(bugun.Year, bugun.Month, iptal))
                .Select(b => new { kategori = b.Kategori, limit = b.Limit, harcanan = b.Harcanan, kalan = b.Kalan, yuzde = b.Yuzde, durum = b.Durum.ToString() })
        };
    }
}

public sealed class HedefVeBorcAraci(HedefServisi hedefler, BorcServisi borclar, TimeProvider saat) : FinansAraci
{
    public override string Ad => "hedefler_ve_borclar";
    public override string Aciklama => "Birikim hedeflerinin ilerlemesini, tahmini bitiş tarihlerini ve borç/alacakların kalan taksitlerini verir.";

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var bugun = saat.Bugun();
        return new
        {
            hedefler = (await hedefler.ListeleAsync(iptal)).Select(h => new
            {
                ad = h.Ad, hedef = h.HedefTutar, biriken = h.Biriken, yuzde = h.Yuzde, son_tarih = h.SonTarih?.ToString("yyyy-MM-dd"),
                tahmini_bitis = h.TahminiBitis(bugun)?.ToString("yyyy-MM-dd"), gereken_aylik = h.GerekenAylikTutar(bugun)
            }),
            borclar = (await borclar.ListeleAsync(iptal)).Where(b => !b.Kapandi).Select(b => new
            {
                kisi_veya_kurum = b.KisiVeyaKurum, yon = b.Yon == BorcYonu.Borcum ? "borcum" : "alacagim", kalan = b.Kalan,
                kalan_taksit = b.Taksitler.Count(t => !t.Odendi), siradaki_vade = b.SiradakiTaksit?.Vade.ToString("yyyy-MM-dd"), siradaki_tutar = b.SiradakiTaksit?.Tutar
            })
        };
    }
}

public sealed class YaklasanOdemelerAraci(AbonelikServisi abonelikler) : FinansAraci
{
    public override string Ad => "yaklasan_odemeler";
    public override string Aciklama => "Önümüzdeki günlerde ödenecek abonelik ve düzenli faturaları verir.";
    public override IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object> { ["gun"] = Alan("integer", "Kaç gün ileriye bakılacağı (1-365). Varsayılan 30.") };

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var liste = await abonelikler.YaklasanlarAsync(Sayi(girdi, "gun", 30, 1, 365), iptal);
        return new { toplam_tl = liste.Sum(y => y.Tl ?? 0), odemeler = liste.Select(y => new { ad = y.Abonelik.Ad, tutar = y.Abonelik.Tutar, para_birimi = y.Birim.ToString(), tarih = y.Tarih.ToString("yyyy-MM-dd") }) };
    }
}

public sealed class NakitAkisiAraci(NakitAkisiTahmincisi tahminci) : FinansAraci
{
    public override string Ad => "nakit_akisi";
    public override string Aciklama => "Kullanıcının parasının önümüzdeki günlerde yetip yetmeyeceğini, en dar günü ve beklenen giriş çıkışları verir. İstenirse düşünülen bir harcamanın etkisini de hesaplar.";
    public override IReadOnlyDictionary<string, object> Parametreler => new Dictionary<string, object>
    {
        ["gun"] = Alan("integer", "Kaç gün ileriye bakılacağı (1-180). Varsayılan 30."),
        ["denenen_tutar"] = Alan("integer", "Alınması düşünülen şeyin TL fiyatı. Yalnızca kullanıcı bir harcamanın etkisini sorarsa ver."),
        ["taksit"] = Alan("integer", "Denenen harcamanın taksit sayısı (1-36). Varsayılan 1.")
    };

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var akis = await tahminci.HesaplaAsync(Sayi(girdi, "gun", 30, 1, 180), iptal);
        var tutar = Sayi(girdi, "denenen_tutar", 0, 0, 100_000_000);
        if (tutar > 0) akis = akis.Dene(new DenemeHarcama("Denenen harcama", tutar, akis.Gunler[0].Tarih, Sayi(girdi, "taksit", 1, 1, 36)));
        return new
        {
            elde = akis.Baslangic,
            gunluk_ortalama_harcama = akis.GunlukHarcama,
            en_dar_gun = new { tarih = akis.EnDarGun.Tarih.ToString("yyyy-MM-dd"), kalan = akis.EnDarGun.Bakiye },
            donem_sonunda = akis.Son,
            hareketler = akis.Olaylar.Take(40).Select(o => new { tarih = o.Tarih.ToString("yyyy-MM-dd"), ad = o.Ad, tl = o.Tl, tahmin = o.Tahmin })
        };
    }
}

public sealed class TahminVeUyariAraci(HarcamaTahmincisi tahminci, UyariServisi uyarilar) : FinansAraci
{
    public override string Ad => "tahmin_ve_uyarilar";
    public override string Aciklama => "Ay sonu harcama tahminini ve uygulamanın fark ettiği sıra dışı durumları (alışılmadık tutar, çift kayıt, zam) verir.";

    protected override async Task<object> HesaplaAsync(IReadOnlyDictionary<string, JsonElement> girdi, CancellationToken iptal)
    {
        var t = await tahminci.TahminEtAsync(iptal);
        return new
        {
            ay_sonu_tahmini = t is null ? null : new { su_ana_kadar = t.SuAnaKadar, beklenen = t.AySonu, en_az = t.EnAz, en_cok = t.EnCok, kullanilan_gecmis_ay = t.GecmisAy },
            uyarilar = (await uyarilar.BulAsync(iptal)).Select(u => new { onem = u.Onem.ToString(), baslik = u.Baslik, aciklama = u.Aciklama })
        };
    }
}
