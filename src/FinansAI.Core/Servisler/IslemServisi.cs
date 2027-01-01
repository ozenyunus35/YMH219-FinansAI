using System.Globalization;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

public enum IslemTuru
{
    Gider = 0,
    Gelir = 1,
    Transfer = 2
}

/// <summary>İşlem formundan gelen değerler.</summary>
public sealed record IslemGirdisi(
    IslemTuru Tur, int HesapId, decimal Tutar, DateOnly Tarih, string Aciklama,
    int? KategoriId = null, int? KarsiHesapId = null, decimal? KarsiTutar = null,
    string? Not = null, IReadOnlyCollection<string>? Etiketler = null);

public sealed record IslemFiltresi(
    DateOnly? Baslangic = null, DateOnly? Bitis = null, IslemTuru? Tur = null,
    int? HesapId = null, int? KategoriId = null, string? Arama = null);

/// <summary>Listede gösterilen satır.</summary>
/// <param name="Tutar">Giderlerde eksi, gelirlerde artı.</param>
/// <param name="TahminGuveni">Kategori yapay zekâ tahminiyse güveni, değilse null.</param>
public sealed record IslemSatiri(
    int Id, DateOnly Tarih, IslemTuru Tur, string Aciklama, int? KategoriId, string Kategori, string KategoriRengi,
    int HesapId, string Hesap, int? KarsiHesapId, string? KarsiHesap, decimal Tutar, decimal? KarsiTutar, ParaBirimi ParaBirimi,
    string Etiketler, string? Not, double? TahminGuveni, IslemKaynagi Kaynak);

public sealed class IslemServisi(ICalismaBirimiFabrikasi fabrika, TimeProvider saat)
{
    private const string KategorisizRenk = "#94A3B8";

    private static readonly CompareInfo _turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public async Task<List<IslemSatiri>> ListeleAsync(IslemFiltresi filtre, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hesaplar = (await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.Ad, h.ParaBirimi }), iptal)).ToDictionary(h => h.Id);
        var (bas, son, hesap) = (filtre.Baslangic ?? DateOnly.MinValue, filtre.Bitis ?? DateOnly.MaxValue, filtre.HesapId);
        var (tur, kategori) = (filtre.Tur, filtre.KategoriId);
        // Yalnızca listede görünen sütunlar çekilir; işlem nesneleri, kategori ve etiket kayıtları bellekte kurulmaz.
        var islemler = await birim.Depo<Islem>().SecAsync(s => s
            .Where(i => i.Tarih >= bas && i.Tarih <= son)
            .Where(i => hesap == null || i.HesapId == hesap || (i is TransferIslemi && ((TransferIslemi)i).KarsiHesapId == hesap))
            .Where(i => tur == null || (tur == IslemTuru.Gelir ? i is GelirIslemi : tur == IslemTuru.Transfer ? i is TransferIslemi : i is GiderIslemi))
            .Where(i => kategori == null || (i is KategoriliIslem && ((KategoriliIslem)i).KategoriId == kategori))
            .OrderByDescending(i => i.Tarih).ThenByDescending(i => i.Id)
            .Select(i => new
            {
                i.Id, i.Tarih, i.Aciklama, i.HesapId, i.Tutar, i.Not, i.Kaynak,
                Gelir = i is GelirIslemi,
                Transfer = i is TransferIslemi,
                KategoriId = i is KategoriliIslem ? ((KategoriliIslem)i).KategoriId : null,
                KategoriAdi = i is KategoriliIslem ? ((KategoriliIslem)i).Kategori!.Ad : null,
                KategoriRengi = i is KategoriliIslem ? ((KategoriliIslem)i).Kategori!.Renk : null,
                TahminGuveni = i is KategoriliIslem ? ((KategoriliIslem)i).TahminGuveni : null,
                KarsiHesapId = i is TransferIslemi ? ((TransferIslemi)i).KarsiHesapId : (int?)null,
                KarsiTutar = i is TransferIslemi ? ((TransferIslemi)i).KarsiTutar : (decimal?)null
            }), iptal);
        // Etiketler satırın içine koleksiyon olarak çekilince sorgu birkaç kat yavaşlıyor; tek düz sorguyla ayrıca alınır.
        // Yalnızca tarihle süzülür: diğer koşullar bu sorguyu yavaşlatıyor, fazla gelen satırlar aşağıda zaten eşleşmez.
        var etiketler = (islemler.Count == 0 ? [] : await birim.Depo<Islem>().SecAsync(s => s
            .Where(i => i.Tarih >= bas && i.Tarih <= son).SelectMany(i => i.Etiketler, (i, e) => new { i.Id, e.Ad }), iptal)).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(e => e.Ad)));

        var satirlar = islemler.Select(i =>
        {
            var hesapAdi = hesaplar[i.HesapId];
            return new IslemSatiri(i.Id, i.Tarih, i.Gelir ? IslemTuru.Gelir : i.Transfer ? IslemTuru.Transfer : IslemTuru.Gider, i.Aciklama, i.KategoriId,
                i.Transfer ? "Transfer" : i.KategoriAdi ?? "Kategorisiz", i.KategoriRengi ?? KategorisizRenk,
                i.HesapId, hesapAdi.Ad, i.KarsiHesapId, i.KarsiHesapId is { } karsi ? hesaplar[karsi].Ad : null,
                i.Gelir ? i.Tutar : -i.Tutar, i.KarsiTutar, hesapAdi.ParaBirimi,
                etiketler.GetValueOrDefault(i.Id, ""), i.Not, i.TahminGuveni, i.Kaynak);
        });
        if (string.IsNullOrWhiteSpace(filtre.Arama)) return [.. satirlar];

        // Türkçe büyük/küçük harf (I-ı, İ-i) SQLite'ta doğru çalışmadığı için arama burada yapılır.
        var aranan = filtre.Arama.Trim();
        return [.. satirlar.Where(s => Iceriyor(s.Aciklama) || Iceriyor(s.Kategori) || Iceriyor(s.Etiketler) || Iceriyor(s.Not))];

        bool Iceriyor(string? metin) =>
            metin is not null && _turkce.IndexOf(metin, aranan, CompareOptions.IgnoreCase) >= 0;
    }

    public async Task<int> EkleAsync(IslemGirdisi girdi, IslemKaynagi kaynak = IslemKaynagi.Elle, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var islem = await OlusturAsync(birim, girdi, kaynak, iptal);
        await ArsivdeyseEngelleAsync(birim, islem, null, iptal);
        await BakiyeleriDenetleAsync(birim, null, islem, saat.Bugun(), iptal);
        birim.Depo<Islem>().Ekle(islem);
        await birim.KaydetAsync(iptal);
        return islem.Id;
    }

    public async Task GuncelleAsync(int id, IslemGirdisi girdi, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var eski = await BulAsync(birim, id, iptal);
        TaksitIseEngelle(eski);
        // Tür değişebildiği için (gider -> transfer gibi) satır yenisiyle değiştirilir.
        var yeni = await OlusturAsync(birim, girdi, eski.Kaynak, iptal);
        await ArsivdeyseEngelleAsync(birim, yeni, eski, iptal);
        await BakiyeleriDenetleAsync(birim, eski, yeni, saat.Bugun(), iptal);
        await birim.AtomikAsync(async () =>
        {
            birim.Depo<Islem>().Sil(eski);
            birim.Depo<Islem>().Ekle(yeni);
            await birim.KaydetAsync(iptal);
        }, iptal);
    }

    public async Task<GeriAlma> SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var islem = await BulAsync(birim, id, iptal);
        TaksitIseEngelle(islem);
        await BakiyeleriDenetleAsync(birim, islem, null, saat.Bugun(), iptal);
        var geriAl = SilmeyiGeriAl(islem);
        birim.Depo<Islem>().Sil(islem);
        await birim.KaydetAsync(iptal);
        return geriAl;
    }

    private GeriAlma SilmeyiGeriAl(Islem silinen)
    {
        var (transfer, kategorili) = (silinen as TransferIslemi, silinen as KategoriliIslem);
        var girdi = new IslemGirdisi(TurOf(silinen), silinen.HesapId, silinen.Tutar, silinen.Tarih, silinen.Aciklama,
            KarsiHesapId: transfer?.KarsiHesapId, KarsiTutar: transfer?.KarsiTutar, Not: silinen.Not, Etiketler: [.. silinen.Etiketler.Select(e => e.Ad)]);
        var (kaynak, kategoriId, guven) = (silinen.Kaynak, kategorili?.KategoriId, kategorili?.TahminGuveni);
        return new GeriAlma(fabrika, async (birim, iptal) =>
        {
            var islem = await OlusturAsync(birim, girdi, kaynak, iptal);
            // Kategori bu arada silindiyse işlem kategorisiz döner.
            if (islem is KategoriliIslem k && await birim.Depo<Kategori>().BulAsync(x => x.Id == kategoriId, iptal) is { } kategori)
            {
                if (guven is { } g) k.TahminiUygula(kategori, g);
                else k.KategoriyiDegistir(kategori);
            }
            await BakiyeleriDenetleAsync(birim, null, islem, saat.Bugun(), iptal);
            birim.Depo<Islem>().Ekle(islem);
        });
    }

    /// <summary>Verilen işlemlerin hepsine aynı kategoriyi yazar. Transferler ve türü uymayanlar atlanır.</summary>
    public async Task<GeriAlma> TopluKategoriAsync(IReadOnlyCollection<int> idler, int kategoriId, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var kategori = await KategoriServisi.BulAsync(birim, kategoriId, iptal);
        var tur = kategori.Tur == KategoriTuru.Gelir ? IslemTuru.Gelir : IslemTuru.Gider;
        var islemler = (await birim.Depo<KategoriliIslem>().ListeleAsync(i => idler.Contains(i.Id), iptal)).Where(i => TurOf(i) == tur).ToList();
        var eskiler = islemler.ToDictionary(i => i.Id, i => (i.KategoriId, i.TahminGuveni));
        islemler.ForEach(i => i.KategoriyiDegistir(kategori));
        await birim.KaydetAsync(iptal);

        return new GeriAlma(fabrika, async (yeniBirim, yeniIptal) =>
        {
            var kategoriler = (await yeniBirim.Depo<Kategori>().ListeleAsync(iptal: yeniIptal)).ToDictionary(k => k.Id);
            foreach (var i in await yeniBirim.Depo<KategoriliIslem>().ListeleAsync(i => eskiler.Keys.Contains(i.Id), yeniIptal))
            {
                var (eskiId, guven) = eskiler[i.Id];
                var eski = eskiId is { } id ? kategoriler.GetValueOrDefault(id) : null;
                if (eski is not null && guven is { } g) i.TahminiUygula(eski, g);
                else i.KategoriyiDegistir(eski);
            }
        });
    }

    /// <summary>Yalnızca kategoriyi değiştirir ve kullanıcının onayladığı olarak işaretler.</summary>
    public async Task KategoriyiDegistirAsync(int id, int? kategoriId, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        if (await BulAsync(birim, id, iptal) is not KategoriliIslem islem)
            throw new DogrulamaHatasi("Kategori", "Transferlerin kategorisi olmaz.");
        islem.KategoriyiDegistir(kategoriId is { } k ? await KategoriServisi.BulAsync(birim, k, iptal) : null);
        await birim.KaydetAsync(iptal);
    }

    /// <summary>Kullanıcının kendi seçtiği kategoriler; yapay zekâ modeli bunlarla eğitilir.</summary>
    public async Task<List<EgitimOrnegi>> EgitimOrnekleriAsync(int enFazla = 3000, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return await birim.Depo<KategoriliIslem>().SecAsync(s => s
            .Where(i => i.Kategori != null && i.TahminGuveni == null)
            .OrderByDescending(i => i.Id).Take(enFazla)
            .Select(i => new EgitimOrnegi(i.Aciklama, i.Kategori!.Ad, i.Kategori.Tur)), iptal);
    }

    internal static async Task<Islem> OlusturAsync(ICalismaBirimi birim, IslemGirdisi g, IslemKaynagi kaynak, CancellationToken iptal)
    {
        var hesap = await HesapServisi.BulAsync(birim, g.HesapId, iptal);
        var kategori = g.KategoriId is { } id && g.Tur != IslemTuru.Transfer ? await KategoriServisi.BulAsync(birim, id, iptal) : null;
        Islem islem = g.Tur switch
        {
            IslemTuru.Gelir => new GelirIslemi(hesap.Id, g.Tutar, g.Tarih, g.Aciklama, kategori, kaynak),
            IslemTuru.Gider => new GiderIslemi(hesap.Id, g.Tutar, g.Tarih, g.Aciklama, kategori, kaynak),
            _ => await TransferOlusturAsync(birim, g, hesap, iptal)
        };
        islem.NotuDegistir(g.Not);
        if (g.Etiketler is { Count: > 0 })
            islem.EtiketleriDegistir(await EtiketleriBulAsync(birim, g.Etiketler, iptal));
        return islem;
    }

    private static async Task<TransferIslemi> TransferOlusturAsync(ICalismaBirimi birim, IslemGirdisi g, Hesap kaynakHesap, CancellationToken iptal)
    {
        if (g.KarsiHesapId is not { } karsiId)
            throw new DogrulamaHatasi("KarsiHesapId", "Paranın gideceği hesabı seç.");
        var karsi = await HesapServisi.BulAsync(birim, karsiId, iptal);
        if (karsi.ParaBirimi != kaynakHesap.ParaBirimi && g.KarsiTutar is null)
            throw new DogrulamaHatasi("KarsiTutar", "Hesapların para birimi farklı. Karşı hesaba geçen tutarı da yaz.");
        return new TransferIslemi(kaynakHesap.Id, karsi.Id, g.Tutar, g.Tarih, g.Aciklama,
            karsi.ParaBirimi == kaynakHesap.ParaBirimi ? g.Tutar : g.KarsiTutar);
    }

    private static async Task<List<Etiket>> EtiketleriBulAsync(ICalismaBirimi birim, IEnumerable<string> adlar, CancellationToken iptal)
    {
        var mevcut = await birim.Depo<Etiket>().ListeleAsync(iptal: iptal);
        var sonuc = new List<Etiket>();
        foreach (var ad in adlar.Select(a => a.Trim()).Where(a => a.Length > 0))
        {
            var etiket = mevcut.Find(e => _turkce.Compare(e.Ad, ad, CompareOptions.IgnoreCase) == 0);
            if (etiket is null) mevcut.Add(etiket = new Etiket(ad));
            sonuc.Add(etiket);
        }
        return sonuc;
    }

    /// <summary>
    /// Değişiklikten sonra etkilenen hesapların sınırı aşılıyorsa hata verir. Bakiye zaten sınırın
    /// altındaysa durumu iyileştiren değişikliklere izin verilir. Yarının geliriyle bugün harcama yapılamaz;
    /// ileri tarihli bir gider de bugünkü harcamayı engellemez, kendi günündeki bakiyeye göre denetlenir.
    /// </summary>
    internal static async Task BakiyeleriDenetleAsync(ICalismaBirimi birim, Islem? eski, Islem? yeni, DateOnly bugun, CancellationToken iptal)
    {
        var gun = yeni is not null && yeni.Tarih > bugun ? yeni.Tarih : bugun;
        var bakiyeler = await Bakiyeler.HesaplaAsync(birim, gun, iptal);
        foreach (var id in new[] { eski?.HesapId, (eski as TransferIslemi)?.KarsiHesapId, yeni?.HesapId, (yeni as TransferIslemi)?.KarsiHesapId }
                     .OfType<int>().Distinct())
        {
            var fark = Etki(yeni, id) - Etki(eski, id);
            if (fark < 0) (await HesapServisi.BulAsync(birim, id, iptal)).BakiyeyiDenetle(bakiyeler[id] + fark);
        }

        decimal Etki(Islem? islem, int hesapId) => islem is null || islem.Tarih > gun ? 0 : islem.HesapEtkisi(hesapId);
    }

    /// <summary>Arşivlenmiş hesaba yeni kayıt girilmez; hesabın eski kaydı düzenlenebilir.</summary>
    private static async Task ArsivdeyseEngelleAsync(ICalismaBirimi birim, Islem yeni, Islem? eski, CancellationToken iptal)
    {
        foreach (var id in new[] { yeni.HesapId, (yeni as TransferIslemi)?.KarsiHesapId }.OfType<int>())
            if (id != eski?.HesapId && id != (eski as TransferIslemi)?.KarsiHesapId && await HesapServisi.BulAsync(birim, id, iptal) is { Arsivlendi: true } hesap)
                throw new DogrulamaHatasi("Hesap", $"\"{hesap.Ad}\" arşivde. Önce arşivden çıkar ya da başka bir hesap seç.");
    }

    private static void TaksitIseEngelle(Islem islem)
    {
        if (islem.Kaynak == IslemKaynagi.Taksit)
            throw new DogrulamaHatasi("Islem", "Bu işlem bir taksit ödemesi. Borç ve alacak sayfasından geri alabilirsin.");
    }

    private static async Task<Islem> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Islem>().BulAsync(i => i.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("İşlem bulunamadı.");

    private static IslemTuru TurOf(Islem i) => i switch
    {
        GelirIslemi => IslemTuru.Gelir,
        TransferIslemi => IslemTuru.Transfer,
        _ => IslemTuru.Gider
    };
}
