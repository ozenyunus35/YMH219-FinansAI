using System.Security.Cryptography;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>
/// Tanıtım hesabı: altı aylık, gerçekçi ama tamamen uydurma veri içerir. Ayrı bir kullanıcı olduğu için
/// gerçek verilere karışmaz ve her açılışta sıfırdan kurulur.
/// </summary>
public sealed class OrnekVeriServisi(ICalismaBirimiFabrikasi fabrika, IParolaOzetleyici ozetleyici, IOturum oturum, DenetimServisi denetim, TimeProvider saat)
{
    public const string KullaniciAdi = "tanitim";
    private const int Ay = 6;

    public async Task<OturumBilgisi> TanitimiAcAsync(CancellationToken iptal = default)
    {
        if (oturum.Aktif is not null) throw new YetkiHatasi("Tanıtım hesabı için önce çıkış yapın.");
        await SilAsync(iptal);

        // Parola rastgeledir ve hiçbir yerde gösterilmez; bu hesaba yalnızca bu düğmeyle girilir.
        var parola = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var kullanici = new Kullanici(KullaniciAdi, "Deniz Örnek", await Task.Run(() => ozetleyici.Ozetle(parola), iptal));
        kullanici.TanitimYap();
        kullanici.BasariliGirisiKaydet(saat.GetUtcNow().UtcDateTime);

        await using var birim = fabrika.Olustur();
        await birim.AtomikAsync(async () =>
        {
            birim.Depo<Kullanici>().Ekle(kullanici);
            await birim.KaydetAsync(iptal);
            birim.KullaniciyaBagla(kullanici.Id);
            await DoldurAsync(birim, iptal);
        }, iptal);

        await denetim.YazAsync(DenetimOlayi.GirisYapildi, KullaniciAdi, "Tanıtım hesabı", iptal);
        var bilgi = new OturumBilgisi(kullanici.Id, KullaniciAdi, kullanici.AdSoyad, kullanici.Rol, Tanitim: true);
        oturum.Baslat(bilgi);
        return bilgi;
    }

    /// <summary>Tanıtım hesabını bütün örnek verisiyle siler.</summary>
    public async Task SilAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        if (await birim.Depo<Kullanici>().BulAsync(k => k.KullaniciAdi == KullaniciAdi && k.Tanitim, iptal) is not { } eski) return;
        birim.Depo<Kullanici>().Sil(eski);
        await birim.KaydetAsync(iptal);
    }

    private async Task DoldurAsync(ICalismaBirimi birim, CancellationToken iptal)
    {
        // Sabit tohum: her açılışta aynı, tekrarlanabilir veri çıkar.
        var rastgele = new Random(219);
        var bugun = saat.Bugun();
        var ilkAy = bugun.AyinIlkGunu().AddMonths(1 - Ay);

        var banka = new BankaHesabi("Maaş hesabı", acilisBakiyesi: 18_450.75m, ekHesapLimiti: 10_000);
        var birikim = new BankaHesabi("Birikim", acilisBakiyesi: 42_000, renk: "#14B8A6");
        var nakit = new NakitHesap("Cüzdan", acilisBakiyesi: 1_200);
        var kart = new KrediKarti("Kredi kartı", 60_000, 20, 30, guncelBorc: 6_320.40m);
        var dolar = new BankaHesabi("Dolar hesabı", ParaBirimi.USD, 850, renk: "#22C55E");
        foreach (var hesap in new Hesap[] { banka, birikim, nakit, kart, dolar }) birim.Depo<Hesap>().Ekle(hesap);
        var kategoriler = VarsayilanVeriler.Kategoriler();
        foreach (var k in kategoriler) birim.Depo<Kategori>().Ekle(k);
        if (!await birim.Depo<Kur>().VarMiAsync(k => k.ParaBirimi == ParaBirimi.USD, iptal))
            birim.Depo<Kur>().Ekle(new Kur(ParaBirimi.USD, bugun.AddYears(-1), 40m));
        await birim.KaydetAsync(iptal);

        for (var ay = 0; ay < Ay; ay++)
        {
            var ilk = ilkAy.AddMonths(ay);
            var zam = 1 + ay * 0.012m;
            Gelir(banka, 48_500, Gun(1), "MAAS ODEMESI", "Maaş");
            if (ay % 2 == 1) Gelir(banka, 6_500, Gun(18), "Web sitesi tasarımı", "Serbest çalışma");
            Gider(banka, 17_500, Gun(3), "KIRA ODEMESI", "Kira ve aidat");
            Gider(banka, Tutar(640, 980) * zam, Gun(9), "ELEKTRIK FATURASI", "Faturalar");
            Gider(banka, Tutar(210, 340) * zam, Gun(12), "SU FATURASI", "Faturalar");
            Gider(banka, 459.90m, Gun(14), "TURKCELL FATURA", "Faturalar");
            Gider(kart, ay < 4 ? 189.99m : 229.99m, Gun(6), "NETFLIX.COM", "Abonelikler");
            Gider(kart, 99.90m, Gun(11), "SPOTIFY", "Abonelikler");
            for (var i = 0; i < 9; i++) Gider(kart, Tutar(180, 1_150) * zam, Gun(rastgele.Next(1, 29)), Sec("MIGROS", "BIM BIRLESIK MAGAZALAR", "A101", "SOK MARKET", "CARREFOURSA"), "Market");
            for (var i = 0; i < 6; i++) Gider(rastgele.Next(2) == 0 ? kart : nakit, Tutar(95, 460), Gun(rastgele.Next(1, 29)), Sec("STARBUCKS", "KOFTECI YUSUF", "YEMEKSEPETI", "KAHVE DUNYASI", "BURGER KING"), "Restoran ve kafe");
            for (var i = 0; i < 3; i++) Gider(kart, Tutar(900, 1_600) * zam, Gun(rastgele.Next(1, 29)), Sec("SHELL PETROL", "OPET", "PETROL OFISI"), "Akaryakıt");
            for (var i = 0; i < 2; i++) Gider(nakit, Tutar(70, 210), Gun(rastgele.Next(1, 29)), Sec("TAKSI", "ISTANBULKART DOLUM"), "Toplu taşıma ve taksi");
            Gider(kart, Tutar(450, 2_100), Gun(rastgele.Next(5, 27)), Sec("LC WAIKIKI", "DEFACTO", "ZARA"), "Giyim");
            if (ay % 2 == 0) Gider(kart, Tutar(180, 620), Gun(16), "ECZANE", "Sağlık");
            Gider(kart, Tutar(160, 420), Gun(rastgele.Next(8, 28)), Sec("CINEMAXIMUM", "BILETIX", "STEAM GAMES"), "Eğlence");
            Transfer(banka, nakit, 2_500, Gun(2), "ATM para çekme");
            Transfer(banka, birikim, 5_000, Gun(4), "Birikime aktarım");
            Transfer(banka, kart, 14_500, Gun(28), "Kredi kartı ödemesi");

            DateOnly Gun(int gun) => new(ilk.Year, ilk.Month, Math.Min(gun, DateTime.DaysInMonth(ilk.Year, ilk.Month)));
        }
        // Yapay zekânın yakalaması beklenen iki sıra dışı kayıt.
        Gider(kart, 24_999, bugun.AddDays(-4), "TEKNOSA", "Teknoloji");
        Gider(kart, 1_284.50m, bugun.AddDays(-2), "MIGROS", "Market");
        Gider(kart, 1_284.50m, bugun.AddDays(-2), "MIGROS", "Market");

        var buAy = bugun.AyinIlkGunu();
        foreach (var (ad, limit) in new[] { ("Yemek", 9_000m), ("Ulaşım", 4_500m), ("Eğlence", 1_000m), ("Giyim", 2_500m), ("Teknoloji", 5_000m) })
            birim.Depo<Butce>().Ekle(new Butce(Kategori(ad), buAy.Year, buAy.Month, limit));

        var tatil = new Hedef("Yaz tatili", 45_000, bugun.AddMonths(6));
        for (var i = 5; i >= 0; i--) tatil.KatkiEkle(3_250, bugun.AddMonths(-i));
        var bilgisayar = new Hedef("Yeni bilgisayar", 60_000, bugun.AddMonths(10), "#6366F1");
        for (var i = 3; i >= 0; i--) bilgisayar.KatkiEkle(4_000, bugun.AddMonths(-i));
        var fon = new Hedef("Acil durum fonu", 30_000, renk: "#10B981");
        fon.KatkiEkle(30_000, bugun.AddMonths(-3));
        foreach (var hedef in new[] { tatil, bilgisayar, fon }) birim.Depo<Hedef>().Ekle(hedef);

        AbonelikEkle("Netflix", 229.99m, 6, kart, "Abonelikler");
        AbonelikEkle("Spotify", 99.90m, 11, kart, "Abonelikler");
        AbonelikEkle("Kira", 17_500, 3, banka, "Kira ve aidat");
        AbonelikEkle("Turkcell", 459.90m, 14, banka, "Faturalar");

        var telefon = new Borc("Teknosa (telefon)", BorcYonu.Borcum, 36_000, 12, bugun.AddMonths(-4), "12 taksit");
        for (var i = 1; i <= 4; i++) telefon.TaksitOde(i, bugun.AddMonths(i - 5));
        birim.Depo<Borc>().Ekle(telefon);
        birim.Depo<Borc>().Ekle(new Borc("Mert", BorcYonu.Alacagim, 3_000, 1, bugun.AddDays(12), "Konser bileti"));
        await birim.KaydetAsync(iptal);

        decimal Tutar(int enAz, int enCok) => rastgele.Next(enAz * 100, enCok * 100) / 100m;
        string Sec(params string[] secenekler) => secenekler[rastgele.Next(secenekler.Length)];
        Kategori Kategori(string ad) => kategoriler.First(k => k.Ad == ad);

        // Bu ayın henüz gelmemiş günleri boş kalır.
        void Gider(Hesap h, decimal tutar, DateOnly tarih, string aciklama, string kategori)
        {
            if (tarih <= bugun) birim.Depo<Islem>().Ekle(new GiderIslemi(h.Id, Math.Round(tutar, 2), tarih, aciklama, Kategori(kategori)));
        }

        void Gelir(Hesap h, decimal tutar, DateOnly tarih, string aciklama, string kategori)
        {
            if (tarih <= bugun) birim.Depo<Islem>().Ekle(new GelirIslemi(h.Id, tutar, tarih, aciklama, Kategori(kategori)));
        }

        void Transfer(Hesap kaynak, Hesap karsi, decimal tutar, DateOnly tarih, string aciklama)
        {
            if (tarih <= bugun) birim.Depo<Islem>().Ekle(new TransferIslemi(kaynak.Id, karsi.Id, tutar, tarih, aciklama));
        }

        void AbonelikEkle(string ad, decimal tutar, int gun, Hesap hesap, string kategori)
        {
            var tarih = buAy.AddDays(gun - 1);
            birim.Depo<Abonelik>().Ekle(new Abonelik(ad, tutar, OdemePeriyodu.Aylik, tarih > bugun ? tarih : tarih.AddMonths(1), hesap.Id, Kategori(kategori)));
        }
    }
}
