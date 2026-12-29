using System.Text;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;
using FinansAI.Veri;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FinansAI.Testler;

public class VeritabaniTestleri : OrtamliTest
{
    private static readonly DateOnly _bugun = new(2026, 12, 30);

    [Fact]
    public async Task Diskteki_dosyada_okunabilir_veri_yoktur()
    {
        await O.Kimlik.KayitOlAsync("yunus", "GizliAdSoyadDenemesi", Ortam.Parola);
        SqliteConnection.ClearAllPools();
        foreach (var dosya in Directory.GetFiles(O.Yollar.Klasor, "finansai.db*"))
        {
            var icerik = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(dosya));
            Assert.DoesNotContain("SQLite format 3", icerik);
            Assert.DoesNotContain("GizliAdSoyadDenemesi", icerik);
            Assert.DoesNotContain("Kullanicilar", icerik);
        }
    }

    [Fact]
    public async Task Yanlis_anahtarla_veritabani_acilmaz()
    {
        SqliteConnection.ClearAllPools();
        await File.WriteAllBytesAsync(O.Yollar.Anahtar, new byte[32]);
        var yanlis = VeritabaniKurulumu.Secenekler(O.Yollar, new KorumasizAnahtarDeposu(O.Yollar));
        await Assert.ThrowsAsync<DepolamaHatasi>(() => VeritabaniKurulumu.HazirlaAsync(yanlis));
    }

    [Fact]
    public void Anahtar_kayipsa_yenisi_uretilip_veri_yok_edilmez()
    {
        File.Delete(O.Yollar.Anahtar);
        Assert.Throws<DepolamaHatasi>(() => new KorumasizAnahtarDeposu(O.Yollar).AnaAnahtar());
        Assert.False(File.Exists(O.Yollar.Anahtar));
    }

    [Fact]
    public async Task Sema_modelle_birebir_aynidir()
    {
        await using var vt = O.Baglam();
        Assert.False(vt.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Kullanicilar_birbirinin_verisini_goremez_ve_degistiremez()
    {
        var ali = await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        await O.Kimlik.CikisYapAsync();
        var ayse = await O.Kimlik.KayitOlAsync("ayse", "Ayşe Fatma", Ortam.Parola);

        await using (var vt = O.Baglam(ali.KullaniciId))
        {
            var hesap = await vt.Hesaplar.SingleAsync();
            vt.Islemler.Add(new GelirIslemi(hesap.Id, 500, _bugun, "Ali'nin geliri"));
            await vt.SaveChangesAsync();
        }

        await using var ayseVt = O.Baglam(ayse.KullaniciId);
        Assert.Empty(await ayseVt.Islemler.ToListAsync());
        Assert.Single(await ayseVt.Hesaplar.ToListAsync());

        // Filtre bilerek atlatılsa bile yazma aşamasında engellenir.
        var aliIslemi = await ayseVt.Islemler.IgnoreQueryFilters().SingleAsync();
        aliIslemi.NotuDegistir("değiştirdim");
        await Assert.ThrowsAsync<YetkiHatasi>(() => ayseVt.SaveChangesAsync());
    }

    [Fact]
    public async Task Oturum_yokken_kullanici_verisi_okunamaz_ve_yazilamaz()
    {
        await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        await using var vt = O.Baglam();
        Assert.Empty(await vt.Hesaplar.ToListAsync());
        vt.Hesaplar.Add(new NakitHesap("Sahipsiz"));
        await Assert.ThrowsAsync<YetkiHatasi>(() => vt.SaveChangesAsync());
    }

    [Fact]
    public async Task Butun_turler_yazilip_ayni_sekilde_okunur()
    {
        var kimlik = await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        await using (var vt = O.Baglam(kimlik.KullaniciId))
        {
            var market = await vt.Kategoriler.SingleAsync(k => k.Ad == "Market");
            var banka = new BankaHesabi("Ziraat", acilisBakiyesi: 1234.56m, iban: "TR33 0006 1005 1978 6457 8413 26", ekHesapLimiti: 1000);
            vt.Hesaplar.AddRange(banka, new KrediKarti("Bonus", 20_000, 15, 25, guncelBorc: 750.25m));
            await vt.SaveChangesAsync();

            var cuzdan = await vt.Hesaplar.OfType<NakitHesap>().SingleAsync();
            var gider = new GiderIslemi(banka.Id, 99.90m, _bugun, "Migros", market);
            gider.EtiketleriDegistir([new Etiket("ev"), new Etiket("haftalık")]);
            vt.Islemler.AddRange(gider, new TransferIslemi(banka.Id, cuzdan.Id, 200, _bugun, "ATM"));
            vt.Butceler.Add(new Butce(market, 2026, 12, 4000));
            var hedef = new Hedef("Tatil", 30_000);
            hedef.KatkiEkle(1500, _bugun);
            vt.Hedefler.Add(hedef);
            vt.Abonelikler.Add(new Abonelik("Netflix", 229.99m, OdemePeriyodu.Aylik, _bugun, banka.Id));
            vt.Borclar.Add(new Borc("Teknosa", BorcYonu.Borcum, 1000, 3, _bugun));
            await vt.SaveChangesAsync();
        }

        await using (var vt = O.Baglam(kimlik.KullaniciId))
        {
            var banka = await vt.Hesaplar.OfType<BankaHesabi>().SingleAsync();
            Assert.Equal((1234.56m, "TR330006100519786457841326"), (banka.AcilisBakiyesi, banka.Iban));
            Assert.Equal(-750.25m, (await vt.Hesaplar.OfType<KrediKarti>().SingleAsync()).AcilisBakiyesi);

            var gider = await vt.Islemler.OfType<GiderIslemi>().SingleAsync();
            Assert.Equal((99.90m, _bugun, "Market"), (gider.Tutar, gider.Tarih, gider.Kategori!.Ad));
            Assert.Equal(["ev", "haftalık"], gider.Etiketler.Select(e => e.Ad).Order());
            Assert.Equal(DateTimeKind.Utc, gider.OlusturulmaUtc.Kind);
            Assert.Equal(O.Saat.GetUtcNow().UtcDateTime, gider.OlusturulmaUtc);

            Assert.Equal(1500, (await vt.Hedefler.SingleAsync()).Biriken);
            Assert.Equal(3, (await vt.Borclar.SingleAsync()).Taksitler.Count);
            Assert.Equal("Market", (await vt.Butceler.SingleAsync()).Kategori!.Ad);
            Assert.Equal(229.99m, (await vt.Abonelikler.SingleAsync()).Tutar);
        }
    }

    [Fact]
    public async Task Ayni_adli_ikinci_hesap_anlasilir_hata_verir()
    {
        await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        await using var birim = O.Fabrika.Olustur();
        birim.Depo<Hesap>().Ekle(new NakitHesap("Cüzdan"));
        var hata = await Assert.ThrowsAsync<DogrulamaHatasi>(() => birim.KaydetAsync());
        Assert.Contains("zaten var", hata.Message);
    }

    [Fact]
    public async Task Islemi_olan_hesap_silinemez()
    {
        var kimlik = await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        int hesapId;
        await using (var vt = O.Baglam(kimlik.KullaniciId))
        {
            hesapId = (await vt.Hesaplar.SingleAsync()).Id;
            vt.Islemler.Add(new GelirIslemi(hesapId, 10, _bugun, "x"));
            await vt.SaveChangesAsync();
        }
        await using var birim = O.Fabrika.Olustur();
        birim.Depo<Hesap>().Sil((await birim.Depo<Hesap>().BulAsync(h => h.Id == hesapId))!);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => birim.KaydetAsync());
    }

    [Fact]
    public async Task Atomik_islerde_hata_olursa_hicbir_sey_yazilmaz()
    {
        var kimlik = await O.Kimlik.KayitOlAsync("ali", "Ali Veli", Ortam.Parola);
        await using (var birim = O.Fabrika.Olustur())
            await Assert.ThrowsAsync<InvalidOperationException>(() => birim.AtomikAsync(async () =>
            {
                birim.Depo<Hesap>().Ekle(new NakitHesap("Yarım kalan"));
                await birim.KaydetAsync();
                throw new InvalidOperationException();
            }));
        await using var vt = O.Baglam(kimlik.KullaniciId);
        Assert.False(await vt.Hesaplar.AnyAsync(h => h.Ad == "Yarım kalan"));
    }
}
