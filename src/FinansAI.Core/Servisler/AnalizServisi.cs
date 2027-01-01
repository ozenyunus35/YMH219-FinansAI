using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Analizlerde kullanılan sade hareket: transferler hariç, tutar TL.</summary>
public sealed record Hareket(int Id, DateOnly Tarih, bool Gelir, decimal Tl, string Aciklama,
    int? KategoriId, string Kategori, string Renk, int? UstKategoriId, string AnaKategori, string AnaRenk, IslemKaynagi Kaynak, int HesapId = 0);

public sealed record AySonucu(DateOnly Ay, decimal Gelir, decimal Gider)
{
    public decimal Net => Gelir - Gider;
    public decimal? TasarrufOrani => Gelir > 0 ? Math.Round(Net / Gelir * 100, 1) : null;
}

public sealed record KategoriDilimi(string Kategori, string Renk, decimal Tutar, decimal Yuzde);

/// <param name="OncekiAyaGore">Geçen aya göre yüzde değişim; geçen ay gider yoksa null.</param>
public sealed record DonemOzeti(AySonucu BuAy, AySonucu GecenAy, decimal? OncekiAyaGore);

public sealed record SaglikOlcutu(string Ad, int Puan, int EnCok, string Aciklama);

public sealed record FinansalSaglik(int Puan, string Duzey, IReadOnlyList<SaglikOlcutu> Olcutler);

/// <summary>Grafiklerin ve raporların sayıları. Bütün tutarlar TL'ye çevrilmiştir.</summary>
public sealed class AnalizServisi(ICalismaBirimiFabrikasi fabrika, KurServisi kurlar, TimeProvider saat)
{
    private const string Kategorisiz = "Kategorisiz";
    private const string KategorisizRenk = "#94A3B8";

    public async Task<List<Hareket>> HareketlerAsync(DateOnly baslangic, DateOnly bitis, CancellationToken iptal = default)
    {
        var kur = await kurlar.SonKurlarAsync(iptal);
        await using var birim = fabrika.Olustur();
        var birimler = (await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.ParaBirimi }), iptal)).ToDictionary(h => h.Id, h => h.ParaBirimi);
        var kategoriler = (await birim.Depo<Kategori>().SecAsync(s => s.Select(k => new { k.Id, k.Ad, k.Renk, k.UstKategoriId }), iptal)).ToDictionary(k => k.Id);
        var satirlar = await birim.Depo<KategoriliIslem>().SecAsync(s => s
            .Where(i => i.Tarih >= baslangic && i.Tarih <= bitis)
            .OrderBy(i => i.Tarih).ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.Tarih, Gelir = i is GelirIslemi, i.Tutar, i.HesapId, i.Aciklama, i.KategoriId, i.Kaynak }), iptal);

        var sonuc = new List<Hareket>(satirlar.Count);
        foreach (var s in satirlar)
        {
            if (kur.TlyeCevir(s.Tutar, birimler[s.HesapId]) is not { } tl) continue;
            var kategori = s.KategoriId is { } id ? kategoriler[id] : null;
            var ana = kategori?.UstKategoriId is { } ust ? kategoriler[ust] : kategori;
            sonuc.Add(new Hareket(s.Id, s.Tarih, s.Gelir, tl, s.Aciklama, s.KategoriId, kategori?.Ad ?? Kategorisiz, kategori?.Renk ?? KategorisizRenk,
                kategori?.UstKategoriId, ana?.Ad ?? Kategorisiz, ana?.Renk ?? KategorisizRenk, s.Kaynak, s.HesapId));
        }
        return sonuc;
    }

    public async Task<DonemOzeti> OzetAsync(DateOnly ay, CancellationToken iptal = default)
    {
        var seri = await AylikSeriAsync(2, ay, iptal);
        var (gecen, bu) = (seri[0], seri[1]);
        return new DonemOzeti(bu, gecen, gecen.Gider > 0 ? Math.Round((bu.Gider - gecen.Gider) / gecen.Gider * 100, 1) : null);
    }

    /// <summary>Verilen ayla biten son n ayın gelir ve gideri. Hareketsiz aylar sıfırla yer alır.</summary>
    public async Task<List<AySonucu>> AylikSeriAsync(int ayAdedi, DateOnly? sonAy = null, CancellationToken iptal = default)
    {
        var son = (sonAy ?? saat.Bugun()).AyinIlkGunu();
        var ilk = son.AddMonths(1 - ayAdedi);
        return AylikSeri(await HareketlerAsync(ilk, son.AyinSonGunu(), iptal), ilk, ayAdedi);
    }

    /// <summary>Hareketleri aylara böler; raporlar aynı hareketleri ayrıca okumasın diye ayrı bir adımdır.</summary>
    public static List<AySonucu> AylikSeri(IEnumerable<Hareket> hareketler, DateOnly ilkAy, int ayAdedi)
    {
        var aylar = hareketler.ToLookup(h => h.Tarih.AyinIlkGunu());
        return [.. Enumerable.Range(0, ayAdedi).Select(ilkAy.AddMonths).Select(ay =>
            new AySonucu(ay, aylar[ay].Where(h => h.Gelir).Sum(h => h.Tl), aylar[ay].Where(h => !h.Gelir).Sum(h => h.Tl)))];
    }

    /// <summary>Giderlerin ana kategorilere dağılımı, büyükten küçüğe.</summary>
    public async Task<List<KategoriDilimi>> GiderDagilimiAsync(DateOnly baslangic, DateOnly bitis, CancellationToken iptal = default) =>
        Dagilim(await HareketlerAsync(baslangic, bitis, iptal));

    public static List<KategoriDilimi> Dagilim(IEnumerable<Hareket> hareketler)
    {
        var giderler = hareketler.Where(h => !h.Gelir).ToList();
        var toplam = giderler.Sum(h => h.Tl);
        return [.. giderler.GroupBy(h => (h.AnaKategori, h.AnaRenk))
            .Select(g => new KategoriDilimi(g.Key.AnaKategori, g.Key.AnaRenk, g.Sum(h => h.Tl), Math.Round(g.Sum(h => h.Tl) / toplam * 100, 1)))
            .OrderByDescending(d => d.Tutar)];
    }

    /// <summary>Son n ayın sonundaki net varlık. Geçmiş aylar da bugünkü kurla çevrilir.</summary>
    public async Task<List<(DateOnly Ay, decimal Net)>> NetVarlikSerisiAsync(int ayAdedi, CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var kur = await kurlar.SonKurlarAsync(iptal);
        await using var birim = fabrika.Olustur();
        var birimler = (await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.ParaBirimi }), iptal)).ToDictionary(h => h.Id, h => h.ParaBirimi);
        var ilk = bugun.AyinIlkGunu().AddMonths(1 - ayAdedi);
        // Her ay için ayrı sorgu yerine tek sorguda aylık toplamlar alınır.
        return [.. (await Bakiyeler.AySonlariAsync(birim, ilk, bugun, iptal)).Select(a => (a.Ay, a.Bakiyeler.Sum(b => kur.TlyeCevir(b.Value, birimler[b.Key]) ?? 0)))];
    }

    /// <summary>
    /// Son üç tam ayın kaydı olanlarına bakarak 100 üzerinden puan verir. Her ölçütün nasıl hesaplandığı kullanıcıya açıkça yazılır.
    /// </summary>
    public async Task<FinansalSaglik?> SaglikAsync(NetVarlik netVarlik, decimal kalanBorc, IReadOnlyCollection<ButceSatiri> butceler, CancellationToken iptal = default)
    {
        // Kaydı olmayan ay sıfır harcanmış ay değildir; yeni başlayan kullanıcının ortalamasını düşürmesin.
        var aylar = (await AylikSeriAsync(3, saat.Bugun().AyinIlkGunu().AddMonths(-1), iptal)).Where(a => a is not { Gelir: 0, Gider: 0 }).ToList();
        if (aylar.Count == 0) return null;
        var (gelir, gider) = (aylar.Average(a => a.Gelir), aylar.Average(a => a.Gider));

        var tasarruf = gelir > 0 ? (gelir - gider) / gelir * 100 : 0;
        var ayDayanir = gider > 0 ? netVarlik.Varliklar / gider : 6;
        var borcOrani = gelir > 0 ? (netVarlik.Borclar + kalanBorc) / (gelir * 12) * 100 : netVarlik.Borclar + kalanBorc > 0 ? 100 : 0;
        var asilan = butceler.Count(b => b.Durum == ButceDurumu.Asildi);

        List<SaglikOlcutu> olcutler =
        [
            new("Tasarruf", Oranla(tasarruf, 20, 30), 30, gelir > 0
                ? $"Gelirinin %{tasarruf:N0} kadarını biriktiriyorsun. Hedef %20."
                : "Son üç ayda gelir kaydı yok."),
            new("Acil durum payı", Oranla(ayDayanir, 3, 30), 30, $"Eldeki para giderlerini yaklaşık {ayDayanir:N1} ay karşılar. Hedef 3 ay."),
            new("Borç yükü", 20 - Oranla(borcOrani, 40, 20), 20, $"Borçların yıllık gelirinin %{borcOrani:N0} kadarı. %40 ve üstü risklidir."),
            new("Bütçe uyumu", butceler.Count == 0 ? 10 : 20 * (butceler.Count - asilan) / butceler.Count, 20,
                butceler.Count == 0 ? "Bu ay bütçe tanımlı değil. Bütçe eklersen puanın netleşir." : $"{butceler.Count} bütçeden {asilan} tanesi aşıldı.")
        ];
        var puan = olcutler.Sum(o => o.Puan);
        return new FinansalSaglik(puan, puan switch { >= 80 => "Çok iyi", >= 60 => "İyi", >= 40 => "Orta", _ => "Dikkat" }, olcutler);
    }

    private static int Oranla(decimal deger, decimal hedef, int enCok) =>
        (int)Math.Round(Math.Clamp(deger / hedef, 0, 1) * enCok);
}
