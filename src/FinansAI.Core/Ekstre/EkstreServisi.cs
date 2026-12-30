using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Ekstre;

/// <summary>Kaydedilmeden önce kullanıcıya gösterilen satır. Seçim ve kategori değiştirilebilir.</summary>
public sealed class EkstreOnizleme(EkstreSatiri satir, bool zatenVar)
{
    public DateOnly Tarih => satir.Tarih;
    public string Aciklama => satir.Aciklama;
    public decimal Tutar => satir.Tutar;
    public KategoriTuru Tur => satir.Tutar > 0 ? KategoriTuru.Gelir : KategoriTuru.Gider;

    /// <summary>Aynı tarih, tutar ve açıklamayla bir kayıt varsa satır baştan seçili gelmez.</summary>
    public bool ZatenVar { get; } = zatenVar;
    public bool Secili { get; set; } = !zatenVar;

    public int? KategoriId { get; set; }
    public double? Guven { get; internal set; }

    /// <summary>Yapay zekânın önerdiği kategori. Kullanıcı değiştirirse artık tahmin sayılmaz.</summary>
    internal int? OnerilenKategoriId { get; set; }
}

public sealed record EkstreOnizlemeSonucu(IReadOnlyList<EkstreOnizleme> Satirlar, int Atlanan);

/// <summary>Banka dökümünü okur, kategorileri önerir ve onaylanan satırları kaydeder.</summary>
public sealed class EkstreServisi(ICalismaBirimiFabrikasi fabrika, IEnumerable<EkstreOkuyucu> okuyucular, IKategoriTahminci tahminci)
{
    private const long EnBuyukDosya = 20_000_000;

    private readonly EkstreOkuyucu[] _okuyucular = [.. okuyucular];

    public IEnumerable<string> DesteklenenUzantilar => _okuyucular.SelectMany(o => o.Uzantilar);

    public async Task<EkstreOnizlemeSonucu> OnizleAsync(string dosyaYolu, int hesapId, CancellationToken iptal = default)
    {
        var uzanti = Path.GetExtension(dosyaYolu).ToLowerInvariant();
        var okuyucu = Array.Find(_okuyucular, o => o.Uzantilar.Contains(uzanti))
            ?? throw new DogrulamaHatasi("Dosya", $"\"{uzanti}\" dosyaları desteklenmiyor. Şunlardan birini seç: {string.Join(", ", DesteklenenUzantilar)}");

        EkstreSonucu ekstre;
        try
        {
            await using var dosya = File.OpenRead(dosyaYolu);
            if (dosya.Length > EnBuyukDosya) throw new DogrulamaHatasi("Dosya", "Dosya çok büyük. En fazla 20 MB olabilir.");
            ekstre = await Task.Run(() => okuyucu.Oku(dosya), iptal);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DogrulamaHatasi("Dosya", "Dosya açılamadı. Başka bir programda açıksa kapatıp yeniden dene.");
        }

        await using var birim = fabrika.Olustur();
        // Bankalar kart ekstresinde harcamayı artı, kart ödemesini eksi yazar; hesap dökümünün tersi.
        if (await birim.Depo<KrediKarti>().VarMiAsync(k => k.Id == hesapId, iptal) && ekstre.Satirlar.Count(s => s.Tutar > 0) > ekstre.Satirlar.Count(s => s.Tutar < 0))
            ekstre = ekstre with { Satirlar = [.. ekstre.Satirlar.Select(s => s with { Tutar = -s.Tutar })] };
        var (ilk, son) = (ekstre.Satirlar.Min(s => s.Tarih), ekstre.Satirlar.Max(s => s.Tarih));
        // Aynı gün iki kez alınan aynı kahve de gerçek olabilir; bu yüzden varlık değil, adet karşılaştırılır.
        var mevcut = (await birim.Depo<Islem>().SecAsync(s => s
                .Where(i => i.HesapId == hesapId && i.Tarih >= ilk && i.Tarih <= son)
                .Select(i => new { i.Tarih, i.Aciklama, i.Tutar, Gelir = i is GelirIslemi }), iptal))
            .GroupBy(i => (i.Tarih, i.Aciklama, i.Gelir ? i.Tutar : -i.Tutar)).ToDictionary(g => g.Key, g => g.Count());
        var kategoriler = (await birim.Depo<Kategori>().ListeleAsync(iptal: iptal)).ToDictionary(k => (k.Tur, k.Ad), k => k.Id);

        var sonuc = new List<EkstreOnizleme>();
        foreach (var satir in ekstre.Satirlar)
        {
            var anahtar = (satir.Tarih, satir.Aciklama, satir.Tutar);
            var zatenVar = mevcut.TryGetValue(anahtar, out var adet) && adet > 0;
            if (zatenVar) mevcut[anahtar] = adet - 1;

            var onizleme = new EkstreOnizleme(satir, zatenVar);
            if (tahminci.TahminEt(satir.Aciklama, onizleme.Tur) is { } tahmin && kategoriler.TryGetValue((onizleme.Tur, tahmin.KategoriAdi), out var kategoriId))
            {
                onizleme.KategoriId = onizleme.OnerilenKategoriId = kategoriId;
                onizleme.Guven = tahmin.Guven;
            }
            sonuc.Add(onizleme);
        }
        return new EkstreOnizlemeSonucu(sonuc, ekstre.Atlanan);
    }

    /// <summary>
    /// Seçili satırları kaydeder. Banka dökümü gerçekleşmiş hareketler olduğu için bakiye sınırı denetlenmez.
    /// </summary>
    public async Task<int> KaydetAsync(int hesapId, IEnumerable<EkstreOnizleme> satirlar, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var hesap = await birim.Depo<Hesap>().BulAsync(h => h.Id == hesapId, iptal) ?? throw new KayitBulunamadiHatasi("Hesap bulunamadı.");
        var kategoriler = (await birim.Depo<Kategori>().ListeleAsync(iptal: iptal)).ToDictionary(k => k.Id);
        var adet = 0;
        foreach (var s in satirlar.Where(s => s.Secili))
        {
            KategoriliIslem islem = s.Tur == KategoriTuru.Gelir
                ? new GelirIslemi(hesap.Id, s.Tutar, s.Tarih, s.Aciklama, kaynak: IslemKaynagi.Ekstre)
                : new GiderIslemi(hesap.Id, -s.Tutar, s.Tarih, s.Aciklama, kaynak: IslemKaynagi.Ekstre);
            if (s.KategoriId is { } id)
            {
                if (id == s.OnerilenKategoriId && s.Guven is { } guven) islem.TahminiUygula(kategoriler[id], guven);
                else islem.KategoriyiDegistir(kategoriler[id]);
            }
            birim.Depo<Islem>().Ekle(islem);
            adet++;
        }
        await birim.KaydetAsync(iptal);
        return adet;
    }
}
