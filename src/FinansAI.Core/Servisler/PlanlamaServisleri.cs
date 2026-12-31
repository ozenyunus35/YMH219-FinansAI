using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

public sealed record ButceSatiri(int Id, int KategoriId, string Kategori, string Renk, decimal Limit, int UyariYuzdesi, decimal Harcanan, decimal Yuzde, ButceDurumu Durum)
{
    public decimal Kalan => Limit - Harcanan;
}

/// <summary>Aylık kategori bütçeleri. Üst kategorinin bütçesi alt kategorilerdeki harcamayı da sayar.</summary>
public sealed class ButceServisi(ICalismaBirimiFabrikasi fabrika, AnalizServisi analiz)
{
    public async Task<List<ButceSatiri>> DurumAsync(int yil, int ay, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var butceler = await birim.Depo<Butce>().ListeleAsync(b => b.Yil == yil && b.Ay == ay, iptal);
        if (butceler.Count == 0) return [];

        var ilk = new DateOnly(yil, ay, 1);
        var harcamalar = await analiz.HareketlerAsync(ilk, ilk.AyinSonGunu(), iptal);
        return [.. butceler.Select(b =>
        {
            var harcanan = harcamalar.Where(h => !h.Gelir && (h.KategoriId == b.KategoriId || h.UstKategoriId == b.KategoriId)).Sum(h => h.Tl);
            return new ButceSatiri(b.Id, b.KategoriId, b.Kategori!.Ad, b.Kategori.Renk, b.Limit, b.UyariYuzdesi,
                harcanan, b.KullanimYuzdesi(harcanan), b.Durum(harcanan));
        }).OrderByDescending(b => b.Yuzde)];
    }

    /// <summary>Kategori için o ayın bütçesini oluşturur ya da günceller.</summary>
    public async Task KaydetAsync(int kategoriId, int yil, int ay, decimal limit, int uyariYuzdesi = 80, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var depo = birim.Depo<Butce>();
        if (await depo.BulAsync(b => b.KategoriId == kategoriId && b.Yil == yil && b.Ay == ay, iptal) is { } mevcut)
            mevcut.Duzenle(limit, uyariYuzdesi);
        else
            depo.Ekle(new Butce(await KategoriServisi.BulAsync(birim, kategoriId, iptal), yil, ay, limit, uyariYuzdesi));
        await birim.KaydetAsync(iptal);
    }

    /// <summary>Önceki ayın bütçelerini bu aya taşır; bu ayda zaten olanlara dokunmaz. Eklenen sayısını döndürür.</summary>
    public async Task<int> OncekiAydanKopyalaAsync(int yil, int ay, CancellationToken iptal = default)
    {
        var onceki = new DateOnly(yil, ay, 1).AddMonths(-1);
        await using var birim = fabrika.Olustur();
        var depo = birim.Depo<Butce>();
        var zatenVar = (await depo.ListeleAsync(b => b.Yil == yil && b.Ay == ay, iptal)).Select(b => b.KategoriId).ToHashSet();
        var eklenecek = (await depo.ListeleAsync(b => b.Yil == onceki.Year && b.Ay == onceki.Month, iptal)).Where(b => !zatenVar.Contains(b.KategoriId)).ToList();
        foreach (var b in eklenecek)
            depo.Ekle(new Butce(b.Kategori!, yil, ay, b.Limit, b.UyariYuzdesi));
        await birim.KaydetAsync(iptal);
        return eklenecek.Count;
    }

    public async Task<GeriAlma> SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var silinen = await birim.Depo<Butce>().BulAsync(b => b.Id == id, iptal) ?? throw new KayitBulunamadiHatasi();
        birim.Depo<Butce>().Sil(silinen);
        await birim.KaydetAsync(iptal);
        return new GeriAlma(fabrika, async (yeni, i) => yeni.Depo<Butce>().Ekle(
            new Butce(await KategoriServisi.BulAsync(yeni, silinen.KategoriId, i), silinen.Yil, silinen.Ay, silinen.Limit, silinen.UyariYuzdesi)));
    }
}

public sealed class HedefServisi(ICalismaBirimiFabrikasi fabrika, TimeProvider saat)
{
    public async Task<List<Hedef>> ListeleAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return [.. (await birim.Depo<Hedef>().ListeleAsync(iptal: iptal)).OrderBy(h => h.Tamamlandi).ThenBy(h => h.SonTarih ?? DateOnly.MaxValue)];
    }

    public async Task<int> EkleAsync(string ad, decimal hedefTutar, DateOnly? sonTarih, string renk, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hedef = new Hedef(ad, hedefTutar, sonTarih, renk);
        birim.Depo<Hedef>().Ekle(hedef);
        await birim.KaydetAsync(iptal);
        return hedef.Id;
    }

    public Task GuncelleAsync(int id, string ad, decimal hedefTutar, DateOnly? sonTarih, string renk, CancellationToken iptal = default) =>
        DegistirAsync(id, h => h.Duzenle(ad, hedefTutar, sonTarih, renk), iptal);

    /// <summary>Hedefe para ayırır; eksi tutar hedeften çeker.</summary>
    public Task KatkiEkleAsync(int id, decimal tutar, CancellationToken iptal = default) =>
        DegistirAsync(id, h => h.KatkiEkle(tutar, saat.Bugun()), iptal);

    public async Task<GeriAlma> SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var silinen = await BulAsync(birim, id, iptal);
        var kopya = silinen.Kopyala();
        birim.Depo<Hedef>().Sil(silinen);
        await birim.KaydetAsync(iptal);
        return new GeriAlma(fabrika, (yeni, _) =>
        {
            yeni.Depo<Hedef>().Ekle(kopya.Kopyala());
            return Task.CompletedTask;
        });
    }

    private async Task DegistirAsync(int id, Action<Hedef> degisiklik, CancellationToken iptal)
    {
        await using var birim = fabrika.Olustur();
        degisiklik(await BulAsync(birim, id, iptal));
        await birim.KaydetAsync(iptal);
    }

    private static async Task<Hedef> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Hedef>().BulAsync(h => h.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("Hedef bulunamadı.");
}

/// <param name="Islenen">Hesaba gider olarak yazılan ödeme sayısı.</param>
/// <param name="Uyarilar">Bakiye yetmediği için işlenemeyen ödemeler.</param>
public sealed record AbonelikSonucu(int Islenen, IReadOnlyList<string> Uyarilar);

/// <summary>Henüz ödenmemiş bir düzenli ödeme.</summary>
/// <param name="Birim">Ödemenin çıkacağı hesabın para birimi.</param>
/// <param name="Tl">TL karşılığı. Kur bilinmiyorsa null'dur ve toplamlara katılmaz.</param>
public sealed record YaklasanOdeme(Abonelik Abonelik, DateOnly Tarih, ParaBirimi Birim, decimal? Tl);

public sealed class AbonelikServisi(ICalismaBirimiFabrikasi fabrika, KurServisi kurlar, TimeProvider saat)
{
    /// <summary>Uygulama uzun süre açılmadıysa tek seferde en çok bu kadar geçmiş ödeme işlenir.</summary>
    private const int EnCokGecmisOdeme = 60;

    public async Task<List<Abonelik>> ListeleAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return [.. (await birim.Depo<Abonelik>().ListeleAsync(iptal: iptal)).OrderByDescending(a => a.Aktif).ThenBy(a => a.SonrakiOdeme)];
    }

    /// <summary>Bugünden sonraki verilen gün içinde ödenecekler; günü geçip işlenememiş olanlar da listededir.</summary>
    public Task<List<YaklasanOdeme>> YaklasanlarAsync(int gun, CancellationToken iptal = default) =>
        AraliktakilerAsync(DateOnly.MinValue, saat.Bugun().AddDays(gun), iptal);

    /// <summary>İki tarih arasına düşen, henüz işlenmemiş ödemeler; tarihe göre sıralı.</summary>
    public async Task<List<YaklasanOdeme>> AraliktakilerAsync(DateOnly ilk, DateOnly son, CancellationToken iptal = default)
    {
        var (kur, birimler) = (await kurlar.SonKurlarAsync(iptal), await BirimlerAsync(iptal));
        var sonuc = new List<YaklasanOdeme>();
        foreach (var a in (await ListeleAsync(iptal)).Where(a => a.Aktif))
            for (var i = a.OdenenSayisi; a.OdemeTarihi(i) <= son; i++)
                if (a.OdemeTarihi(i) >= ilk) sonuc.Add(new YaklasanOdeme(a, a.OdemeTarihi(i), birimler[a.HesapId], kur.TlyeCevir(a.Tutar, birimler[a.HesapId])));
        return [.. sonuc.OrderBy(s => s.Tarih)];
    }

    /// <summary>Süren bütün düzenli ödemelerin aylık TL karşılığı.</summary>
    public async Task<decimal> AylikToplamAsync(CancellationToken iptal = default)
    {
        var (kur, birimler) = (await kurlar.SonKurlarAsync(iptal), await BirimlerAsync(iptal));
        return (await ListeleAsync(iptal)).Where(a => a.Aktif).Sum(a => kur.TlyeCevir(a.AylikKarsilik, birimler[a.HesapId]) ?? 0);
    }

    private async Task<Dictionary<int, ParaBirimi>> BirimlerAsync(CancellationToken iptal)
    {
        await using var birim = fabrika.Olustur();
        return (await birim.Depo<Hesap>().SecAsync(s => s.Select(h => new { h.Id, h.ParaBirimi }), iptal)).ToDictionary(h => h.Id, h => h.ParaBirimi);
    }

    public async Task<int> EkleAsync(string ad, decimal tutar, OdemePeriyodu periyot, DateOnly ilkOdeme, int hesapId, int? kategoriId, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hesap = await HesapServisi.BulAsync(birim, hesapId, iptal);
        var kategori = kategoriId is { } k ? await KategoriServisi.BulAsync(birim, k, iptal) : null;
        var abonelik = new Abonelik(ad, tutar, periyot, ilkOdeme, hesap.Id, kategori);
        birim.Depo<Abonelik>().Ekle(abonelik);
        await birim.KaydetAsync(iptal);
        return abonelik.Id;
    }

    public async Task GuncelleAsync(int id, string ad, decimal tutar, int hesapId, int? kategoriId, bool aktif, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var abonelik = await BulAsync(birim, id, iptal);
        var hesap = await HesapServisi.BulAsync(birim, hesapId, iptal);
        abonelik.Duzenle(ad, tutar, hesap.Id, kategoriId is { } k ? await KategoriServisi.BulAsync(birim, k, iptal) : null);
        if (aktif) abonelik.Surdur(saat.Bugun());
        else abonelik.Durdur();
        await birim.KaydetAsync(iptal);
    }

    public async Task<GeriAlma> SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var silinen = await BulAsync(birim, id, iptal);
        var kategoriId = silinen.KategoriId;
        birim.Depo<Abonelik>().Sil(silinen);
        await birim.KaydetAsync(iptal);
        return new GeriAlma(fabrika, async (yeni, i) =>
            yeni.Depo<Abonelik>().Ekle(silinen.Kopyala(await yeni.Depo<Kategori>().BulAsync(k => k.Id == kategoriId, i))));
    }

    /// <summary>Günü gelen ödemeleri gider olarak yazar. Uygulama her açıldığında çağrılır.</summary>
    public async Task<AbonelikSonucu> VadesiGelenleriIsleAsync(CancellationToken iptal = default)
    {
        var bugun = saat.Bugun();
        var uyarilar = new List<string>();
        var islenen = 0;
        foreach (var id in (await ListeleAsync(iptal)).Where(a => a.Aktif && a.SonrakiOdeme <= bugun).Select(a => a.Id))
        {
            await using var birim = fabrika.Olustur();
            var a = await BulAsync(birim, id, iptal);
            for (var i = 0; i < EnCokGecmisOdeme && a.SonrakiOdeme <= bugun; i++)
            {
                var odeme = new GiderIslemi(a.HesapId, a.Tutar, a.SonrakiOdeme, a.Ad, a.Kategori, IslemKaynagi.Abonelik);
                try
                {
                    await IslemServisi.BakiyeleriDenetleAsync(birim, null, odeme, bugun, iptal);
                }
                catch (DogrulamaHatasi hata)
                {
                    uyarilar.Add($"{a.Ad} ({a.SonrakiOdeme:d MMMM}): {hata.Message}");
                    break;
                }
                // İşlem ve sıradaki tarih aynı anda kaydedilir; yarıda kalırsa ödeme iki kez yazılmaz.
                birim.Depo<Islem>().Ekle(odeme);
                a.OdemeyiIsle();
                await birim.KaydetAsync(iptal);
                islenen++;
            }
        }
        return new AbonelikSonucu(islenen, uyarilar);
    }

    private static async Task<Abonelik> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Abonelik>().BulAsync(a => a.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("Abonelik bulunamadı.");
}

public sealed class BorcServisi(ICalismaBirimiFabrikasi fabrika, TimeProvider saat)
{
    public async Task<List<Borc>> ListeleAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return [.. (await birim.Depo<Borc>().ListeleAsync(iptal: iptal)).OrderBy(b => b.Kapandi).ThenBy(b => b.SiradakiTaksit?.Vade ?? DateOnly.MaxValue)];
    }

    public async Task<int> EkleAsync(Borc borc, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        birim.Depo<Borc>().Ekle(borc);
        await birim.KaydetAsync(iptal);
        return borc.Id;
    }

    /// <summary>Taksiti öder ve tutarı seçilen hesaba yansıtır. İkisi birlikte yazılır ya da hiç yazılmaz.</summary>
    public async Task TaksitOdeAsync(int borcId, int sira, int hesapId, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var borc = await BulAsync(birim, borcId, iptal);
        var taksit = borc.Taksitler.FirstOrDefault(t => t.Sira == sira) ?? throw new KayitBulunamadiHatasi("Taksit bulunamadı.");
        var hesap = await HesapServisi.BulAsync(birim, hesapId, iptal);
        if (hesap.ParaBirimi != ParaBirimi.TRY) throw new DogrulamaHatasi("Hesap", "Borç ve alacak TL olarak tutulur. TL hesaplarından birini seç.");
        var bugun = saat.Bugun();
        var aciklama = $"{borc.KisiVeyaKurum} - {sira}. taksit";
        Islem islem = borc.Yon == BorcYonu.Borcum
            ? new GiderIslemi(hesap.Id, taksit.Tutar, bugun, aciklama, kaynak: IslemKaynagi.Taksit)
            : new GelirIslemi(hesap.Id, taksit.Tutar, bugun, aciklama, kaynak: IslemKaynagi.Taksit);
        await IslemServisi.BakiyeleriDenetleAsync(birim, null, islem, bugun, iptal);

        await birim.AtomikAsync(async () =>
        {
            birim.Depo<Islem>().Ekle(islem);
            await birim.KaydetAsync(iptal);
            borc.TaksitOde(sira, bugun, islem.Id);
            await birim.KaydetAsync(iptal);
        }, iptal);
    }

    public async Task OdemeyiGeriAlAsync(int borcId, int sira, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var borc = await BulAsync(birim, borcId, iptal);
        if (borc.OdemeyiGeriAl(sira) is { } islemId && await birim.Depo<Islem>().BulAsync(i => i.Id == islemId, iptal) is { } islem)
        {
            // Tahsil edilen para harcandıysa geri almak hesabı eksiye düşürür.
            await IslemServisi.BakiyeleriDenetleAsync(birim, islem, null, saat.Bugun(), iptal);
            birim.Depo<Islem>().Sil(islem);
        }
        await birim.KaydetAsync(iptal);
    }

    /// <summary>Borcu siler. Yapılmış ödemeler hesap hareketlerinde sıradan işlem olarak kalır, istenirse silinebilir.</summary>
    public async Task<GeriAlma> SilAsync(int id, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var borc = await BulAsync(birim, id, iptal);
        var kopya = borc.Kopyala();
        foreach (var islemId in borc.Taksitler.Select(t => t.IslemId).OfType<int>().ToList())
            (await birim.Depo<Islem>().BulAsync(i => i.Id == islemId, iptal))?.BagimsizYap();
        birim.Depo<Borc>().Sil(borc);
        await birim.KaydetAsync(iptal);
        return new GeriAlma(fabrika, async (yeni, i) =>
        {
            var eski = kopya.Kopyala();
            // Ödemelerin hesap hareketleri duruyorsa taksitlere yeniden bağlanır.
            foreach (var t in eski.Taksitler.Where(t => t.IslemId is not null))
            {
                if (await yeni.Depo<Islem>().BulAsync(x => x.Id == t.IslemId, i) is { } islem) islem.TaksiteBagla();
                else t.IslemBaginiKopar();
            }
            yeni.Depo<Borc>().Ekle(eski);
        });
    }

    private static async Task<Borc> BulAsync(ICalismaBirimi birim, int id, CancellationToken iptal) =>
        await birim.Depo<Borc>().BulAsync(b => b.Id == id, iptal) ?? throw new KayitBulunamadiHatasi("Borç bulunamadı.");
}
