using System.Globalization;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <param name="Paylar">Sütunların genişlik payları.</param>
/// <param name="SagaYasli">Rakam sütunlarının sıraları.</param>
public sealed record RaporTablosu(string Baslik, IReadOnlyList<string> Sutunlar, IReadOnlyList<float> Paylar, IReadOnlyCollection<int> SagaYasli,
    IReadOnlyList<IReadOnlyList<string>> Satirlar, IReadOnlyList<string>? Toplam = null);

/// <summary>Bir raporun bütün içeriği. Ekranda ve PDF'te aynı veri kullanılır.</summary>
public sealed record RaporVerisi(string Baslik, string Donem, IReadOnlyList<(string Ad, string Deger)> Ozet, IReadOnlyList<RaporTablosu> Tablolar, IReadOnlyList<string> Notlar);

/// <summary>Raporların rakamlarını hazırlar. Görünümle ilgilenmez.</summary>
public sealed class RaporServisi(AnalizServisi analiz, IslemServisi islemler, HesapServisi hesaplar)
{
    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<RaporVerisi> AylikAsync(DateOnly ay, IReadOnlyList<string> notlar, CancellationToken iptal = default)
    {
        var (ilk, son) = (ay.AyinIlkGunu(), ay.AyinSonGunu());
        var hareketler = await analiz.HareketlerAsync(ilk, son, iptal);
        var ozet = await analiz.OzetAsync(ilk, iptal);
        var dagilim = AnalizServisi.Dagilim(hareketler);
        List<RaporTablosu> tablolar =
        [
            KategoriTablosu(dagilim, ozet.BuAy.Gider),
            new("En büyük harcamalar", ["Tarih", "Açıklama", "Kategori", "Tutar"], [1.1f, 2.6f, 1.8f, 1.3f], [3],
                [.. hareketler.Where(h => !h.Gelir).OrderByDescending(h => h.Tl).Take(10).Select(h => (IReadOnlyList<string>)[Gun(h.Tarih), h.Aciklama, h.Kategori, Tl(h.Tl)])])
        ];
        return new RaporVerisi("Aylık finans raporu", ilk.ToString("MMMM yyyy", _tr),
        [
            ("Gelir", Tl(ozet.BuAy.Gelir)), ("Gider", Tl(ozet.BuAy.Gider)), ("Kalan", Tl(ozet.BuAy.Net)),
            ("Geçen aya göre gider", ozet.BuAy.Gider > 0 && ozet.OncekiAyaGore is { } d ? $"{(d >= 0 ? "+" : "−")}%{Math.Abs(d).ToString("N1", _tr)}" : "Kayıt yok")
        ], tablolar, notlar);
    }

    public async Task<RaporVerisi> YillikAsync(int yil, CancellationToken iptal = default)
    {
        var (ilk, son) = (new DateOnly(yil, 1, 1), new DateOnly(yil, 12, 31));
        // Aylık tablo ile kategori dağılımı aynı yılın hareketlerinden çıkar; bir kez okunur.
        var hareketler = await analiz.HareketlerAsync(ilk, son, iptal);
        var aylar = AnalizServisi.AylikSeri(hareketler, ilk, 12).Where(a => a.Gelir != 0 || a.Gider != 0).ToList();
        var (gelir, gider) = (aylar.Sum(a => a.Gelir), aylar.Sum(a => a.Gider));
        List<RaporTablosu> tablolar =
        [
            new("Aylara göre", ["Ay", "Gelir", "Gider", "Kalan"], [1.6f, 1.3f, 1.3f, 1.3f], [1, 2, 3],
                [.. aylar.Select(a => (IReadOnlyList<string>)[a.Ay.ToString("MMMM", _tr), Tl(a.Gelir), Tl(a.Gider), Tl(a.Net)])],
                ["Toplam", Tl(gelir), Tl(gider), Tl(gelir - gider)]),
            KategoriTablosu(AnalizServisi.Dagilim(hareketler), gider)
        ];
        return new RaporVerisi("Yıllık finans raporu", yil.ToString(),
        [
            ("Gelir", Tl(gelir)), ("Gider", Tl(gider)), ("Kalan", Tl(gelir - gider)),
            ("Aylık ortalama gider", aylar.Count == 0 ? Tl(0) : Tl(Math.Round(gider / aylar.Count, 2)))
        ], tablolar, []);
    }

    /// <summary>Tek bir hesabın hareketleri; banka hesap özeti gibi yürüyen bakiyeyle.</summary>
    public async Task<RaporVerisi> HesapOzetiAsync(int hesapId, DateOnly ilk, DateOnly son, CancellationToken iptal = default)
    {
        var hesap = (await hesaplar.ListeleAsync(arsivDahil: true, iptal)).Find(h => h.Hesap.Id == hesapId)?.Hesap ?? throw new KayitBulunamadiHatasi("Hesap bulunamadı.");
        var hepsi = await islemler.ListeleAsync(new IslemFiltresi(Bitis: son, HesapId: hesapId), iptal);
        hepsi.Reverse();
        var bakiye = hesap.AcilisBakiyesi + hepsi.Where(i => i.Tarih < ilk).Sum(Etki);
        var devir = bakiye;
        var satirlar = new List<IReadOnlyList<string>>();
        var (giren, cikan) = (0m, 0m);
        foreach (var i in hepsi.Where(i => i.Tarih >= ilk))
        {
            var etki = Etki(i);
            bakiye += etki;
            if (etki > 0) giren += etki;
            else cikan -= etki;
            satirlar.Add([Gun(i.Tarih), i.Aciklama, Sayi(etki), Sayi(bakiye)]);
        }
        return new RaporVerisi($"{hesap.Ad} hesap özeti", $"{Gun(ilk)} - {Gun(son)}",
            [("Devreden bakiye", Para(devir)), ("Giren", Para(giren)), ("Çıkan", Para(cikan)), ("Son bakiye", Para(bakiye))],
            [new RaporTablosu("Hareketler", ["Tarih", "Açıklama", "Tutar", "Bakiye"], [1.1f, 3.2f, 1.3f, 1.4f], [2, 3], satirlar)], []);

        // Transferin karşı tarafıysa hesaba giren tutar geçerlidir.
        decimal Etki(IslemSatiri i) => i.Tur == IslemTuru.Transfer && i.KarsiHesapId == hesapId ? i.KarsiTutar ?? 0 : i.Tutar;
        string Para(decimal tutar) => $"{Sayi(tutar)} {(hesap.ParaBirimi == ParaBirimi.TRY ? "TL" : hesap.ParaBirimi)}";
    }

    private static RaporTablosu KategoriTablosu(IReadOnlyList<KategoriDilimi> dagilim, decimal toplam) =>
        new("Kategorilere göre gider", ["Kategori", "Pay", "Tutar"], [3, 1, 1.5f], [1, 2],
            [.. dagilim.Select(d => (IReadOnlyList<string>)[d.Kategori, $"%{d.Yuzde.ToString("N1", _tr)}", Tl(d.Tutar)])], ["Toplam", "", Tl(toplam)]);

    private static string Gun(DateOnly tarih) => tarih.ToString("dd.MM.yyyy", _tr);
    private static string Tl(decimal tutar) => Sayi(tutar) + " TL";
    private static string Sayi(decimal tutar) => (tutar < 0 ? "−" : "") + Math.Abs(tutar).ToString("N2", _tr);
}
