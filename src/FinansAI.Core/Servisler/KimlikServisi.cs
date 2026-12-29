using FinansAI.Core.Arayuzler;
using FinansAI.Core.Guvenlik;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Core.Servisler;

/// <summary>Kayıt, giriş, parola ve iki adımlı doğrulama işlemleri.</summary>
public sealed class KimlikServisi(
    ICalismaBirimiFabrikasi fabrika,
    IParolaOzetleyici ozetleyici,
    IOturum oturum,
    DenetimServisi denetim,
    TimeProvider saat)
{
    /// <summary>Kullanıcı adı mı yanlış parola mı söylenmez; hesap adlarının tahmin edilmesini kolaylaştırmaz.</summary>
    private const string GenelHata = "Kullanıcı adı veya parola hatalı.";

    private static readonly TimeSpan _ikiAdimSuresi = TimeSpan.FromMinutes(5);

    /// <summary>Olmayan kullanıcıda da özet hesaplanır ki cevap süresi "böyle biri yok" demesin.</summary>
    private readonly Lazy<string> _sahteOzet = new(() => ozetleyici.Ozetle(Guid.NewGuid().ToString()));

    private (int KullaniciId, DateTime Bitis)? _bekleyenGiris;

    private DateTime Simdi => saat.GetUtcNow().UtcDateTime;

    /// <summary>Hiç kullanıcı yoksa uygulama giriş yerine kayıt ekranıyla açılır.</summary>
    public async Task<bool> KullaniciVarMiAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        return await birim.Depo<Kullanici>().VarMiAsync(k => !k.Tanitim, iptal);
    }

    /// <summary>Yeni kullanıcı açar, hazır kategorileri ekler ve oturumu başlatır. İlk kullanıcı yönetici olur.</summary>
    public async Task<OturumBilgisi> KayitOlAsync(string kullaniciAdi, string adSoyad, string parola, CancellationToken iptal = default)
    {
        if (oturum.Aktif is not null)
            throw new YetkiHatasi("Yeni kullanıcı açmak için önce çıkış yapın.");
        var ad = Kullanici.KullaniciAdiniDuzenle(kullaniciAdi);
        ParolaKurallari.Denetle(parola, ad);

        await using var birim = fabrika.Olustur();
        var kullanicilar = birim.Depo<Kullanici>();
        if (ad == OrnekVeriServisi.KullaniciAdi || await kullanicilar.VarMiAsync(k => k.KullaniciAdi == ad, iptal))
            throw new DogrulamaHatasi(nameof(Kullanici.KullaniciAdi), "Bu kullanıcı adı alınmış.");

        var rol = await kullanicilar.VarMiAsync(k => !k.Tanitim, iptal) ? KullaniciRolu.Standart : KullaniciRolu.Yonetici;
        var ozet = await Task.Run(() => ozetleyici.Ozetle(parola), iptal);
        var kullanici = new Kullanici(ad, adSoyad, ozet, rol);
        kullanici.BasariliGirisiKaydet(Simdi);

        await birim.AtomikAsync(async () =>
        {
            kullanicilar.Ekle(kullanici);
            await birim.KaydetAsync(iptal);

            birim.KullaniciyaBagla(kullanici.Id);
            birim.Depo<Hesap>().Ekle(VarsayilanVeriler.IlkHesap());
            foreach (var kategori in VarsayilanVeriler.Kategoriler())
                birim.Depo<Kategori>().Ekle(kategori);
            await birim.KaydetAsync(iptal);
        }, iptal);

        await denetim.YazAsync(DenetimOlayi.KayitOlundu, ad, iptal: iptal);
        return OturumuBaslat(kullanici);
    }

    public async Task<GirisSonucu> GirisYapAsync(string kullaniciAdi, string parola, CancellationToken iptal = default)
    {
        _bekleyenGiris = null;
        string ad;
        try
        {
            ad = Kullanici.KullaniciAdiniDuzenle(kullaniciAdi);
        }
        catch (DogrulamaHatasi)
        {
            return new GirisSonucu.Basarisiz(GenelHata);
        }

        await using var birim = fabrika.Olustur();
        var kullanici = await birim.Depo<Kullanici>().BulAsync(k => k.KullaniciAdi == ad, iptal);
        if (kullanici is null)
        {
            await Task.Run(() => ozetleyici.Dogrula(parola, _sahteOzet.Value), iptal);
            await denetim.YazAsync(DenetimOlayi.GirisBasarisiz, ad, "Kullanıcı yok", iptal);
            return new GirisSonucu.Basarisiz(GenelHata);
        }

        if (kullanici.KalanKilit(Simdi) is { } kalan)
            return new GirisSonucu.Kilitli(kalan);

        var sonuc = await Task.Run(() => ozetleyici.Dogrula(parola, kullanici.ParolaOzeti), iptal);
        if (sonuc == ParolaSonucu.Yanlis)
            return await HataliDenemeAsync(birim, kullanici, "Yanlış parola", GenelHata, iptal);

        if (sonuc == ParolaSonucu.DogruAmaYenilenmeli)
            kullanici.ParolaOzetiniDegistir(await Task.Run(() => ozetleyici.Ozetle(parola), iptal));

        if (kullanici.IkiAdimAcik)
        {
            // Hatalı deneme sayacı burada sıfırlanmaz; yoksa parolayı bilen biri kodu sınırsız deneyebilirdi.
            await birim.KaydetAsync(iptal);
            _bekleyenGiris = (kullanici.Id, Simdi + _ikiAdimSuresi);
            return new GirisSonucu.IkiAdimGerekli();
        }

        return await GirisiTamamlaAsync(birim, kullanici, iptal);
    }

    /// <summary>Telefondaki altı haneli kodu ya da bir kurtarma kodunu doğrular.</summary>
    public async Task<GirisSonucu> IkiAdimiDogrulaAsync(string kod, CancellationToken iptal = default)
    {
        if (_bekleyenGiris is not { } bekleyen || bekleyen.Bitis < Simdi)
        {
            _bekleyenGiris = null;
            return new GirisSonucu.Basarisiz("Süre doldu. Lütfen yeniden giriş yapın.");
        }

        await using var birim = fabrika.Olustur();
        var kullanici = await birim.Depo<Kullanici>().BulAsync(k => k.Id == bekleyen.KullaniciId, iptal);
        if (kullanici?.IkiAdimSirri is not { } sir)
            return new GirisSonucu.Basarisiz(GenelHata);
        if (kullanici.KalanKilit(Simdi) is { } kalan)
            return new GirisSonucu.Kilitli(kalan);

        var temiz = string.Concat(kod.Where(c => !char.IsWhiteSpace(c)));
        var kodDogru = TotpDogrulayici.Dogrula(sir, temiz, saat.GetUtcNow()) is { } adim && kullanici.IkiAdimZamaniniKullan(adim);
        var kurtarma = !kodDogru && kullanici.KurtarmaKodunuKullan(KurtarmaKodlari.Ozetle(temiz));
        if (!kodDogru && !kurtarma)
            return await HataliDenemeAsync(birim, kullanici, "Yanlış doğrulama kodu", "Kod hatalı ya da daha önce kullanılmış.", iptal);

        _bekleyenGiris = null;
        var sonuc = await GirisiTamamlaAsync(birim, kullanici, iptal);
        if (kurtarma)
            await denetim.YazAsync(DenetimOlayi.KurtarmaKoduKullanildi, kullanici.KullaniciAdi,
                $"Kalan kod: {kullanici.KurtarmaKodlari.Count}", iptal);
        return sonuc;
    }

    public async Task CikisYapAsync(CancellationToken iptal = default)
    {
        if (oturum.Aktif is not { } aktif) return;
        oturum.Bitir();
        await denetim.YazAsync(DenetimOlayi.CikisYapildi, aktif.KullaniciAdi, iptal: iptal);
    }

    /// <summary>Ekran kilidini açarken ya da kritik bir işlemden önce parolayı yeniden sorar.</summary>
    public async Task<bool> ParolayiOnaylaAsync(string parola, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var kullanici = await AktifKullaniciAsync(birim, iptal);
        if (kullanici.KalanKilit(Simdi) is not null) return false;
        if (await Task.Run(() => ozetleyici.Dogrula(parola, kullanici.ParolaOzeti), iptal) != ParolaSonucu.Yanlis)
        {
            kullanici.HataliGirisleriSifirla();
            await birim.KaydetAsync(iptal);
            return true;
        }

        await HataliDenemeAsync(birim, kullanici, "Parola onayı başarısız", GenelHata, iptal);
        return false;
    }

    /// <summary>İki adımlı girişin açık olup olmadığı ve kaç kurtarma kodunun kaldığı.</summary>
    public async Task<(bool Acik, int KalanKod)> IkiAdimDurumuAsync(CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var kullanici = await AktifKullaniciAsync(birim, iptal);
        return (kullanici.IkiAdimAcik, kullanici.KurtarmaKodlari.Count);
    }

    public async Task ParolaDegistirAsync(string eskiParola, string yeniParola, CancellationToken iptal = default)
    {
        await ParolayiZorunluKilAsync(eskiParola, iptal);
        await using var birim = fabrika.Olustur();
        var kullanici = await AktifKullaniciAsync(birim, iptal);
        ParolaKurallari.Denetle(yeniParola, kullanici.KullaniciAdi);
        if (yeniParola == eskiParola)
            throw new DogrulamaHatasi("Parola", "Yeni parola eskisinden farklı olmalı.");

        kullanici.ParolaOzetiniDegistir(await Task.Run(() => ozetleyici.Ozetle(yeniParola), iptal));
        await birim.KaydetAsync(iptal);
        await denetim.YazAsync(DenetimOlayi.ParolaDegisti, kullanici.KullaniciAdi, iptal: iptal);
    }

    /// <summary>
    /// İki adımlı doğrulamayı açar. Kullanıcı karekodu gerçekten okuttuğunu geçerli bir kodla kanıtlamalıdır.
    /// Dönen kurtarma kodları yalnızca bir kez gösterilir.
    /// </summary>
    public async Task<string[]> IkiAdimiAcAsync(string base32Sir, string kod, CancellationToken iptal = default)
    {
        await using var birim = fabrika.Olustur();
        var kullanici = await AktifKullaniciAsync(birim, iptal);
        if (kullanici.IkiAdimAcik)
            throw new DogrulamaHatasi("Kod", "İki adımlı doğrulama zaten açık.");
        if (TotpDogrulayici.Dogrula(base32Sir, kod.Trim(), saat.GetUtcNow()) is not { } adim)
            throw new DogrulamaHatasi("Kod", "Kod hatalı. Telefonundaki güncel kodu yaz.");

        var kodlar = KurtarmaKodlari.Uret();
        kullanici.IkiAdimiAc(base32Sir, adim, kodlar.Select(KurtarmaKodlari.Ozetle));
        await birim.KaydetAsync(iptal);
        await denetim.YazAsync(DenetimOlayi.IkiAdimAcildi, kullanici.KullaniciAdi, iptal: iptal);
        return kodlar;
    }

    public async Task IkiAdimiKapatAsync(string parola, CancellationToken iptal = default)
    {
        await ParolayiZorunluKilAsync(parola, iptal);
        await using var birim = fabrika.Olustur();
        var kullanici = await AktifKullaniciAsync(birim, iptal);
        kullanici.IkiAdimiKapat();
        await birim.KaydetAsync(iptal);
        await denetim.YazAsync(DenetimOlayi.IkiAdimKapatildi, kullanici.KullaniciAdi, iptal: iptal);
    }

    private async Task ParolayiZorunluKilAsync(string parola, CancellationToken iptal)
    {
        if (!await ParolayiOnaylaAsync(parola, iptal))
            throw new DogrulamaHatasi("EskiParola", "Mevcut parola hatalı.");
    }

    private async Task<Kullanici> AktifKullaniciAsync(ICalismaBirimi birim, CancellationToken iptal)
    {
        var id = oturum.Zorunlu.KullaniciId;
        return await birim.Depo<Kullanici>().BulAsync(k => k.Id == id, iptal) ?? throw new YetkiHatasi();
    }

    private async Task<GirisSonucu> HataliDenemeAsync(ICalismaBirimi birim, Kullanici kullanici, string neden, string mesaj, CancellationToken iptal)
    {
        kullanici.HataliGirisiKaydet(Simdi);
        await birim.KaydetAsync(iptal);
        await denetim.YazAsync(DenetimOlayi.GirisBasarisiz, kullanici.KullaniciAdi, neden, iptal);
        if (kullanici.KalanKilit(Simdi) is not { } kalan) return new GirisSonucu.Basarisiz(mesaj);

        await denetim.YazAsync(DenetimOlayi.HesapKilitlendi, kullanici.KullaniciAdi, $"{kalan.TotalMinutes:N0} dakika", iptal);
        return new GirisSonucu.Kilitli(kalan);
    }

    private async Task<GirisSonucu> GirisiTamamlaAsync(ICalismaBirimi birim, Kullanici kullanici, CancellationToken iptal)
    {
        kullanici.BasariliGirisiKaydet(Simdi);
        await birim.KaydetAsync(iptal);
        await denetim.YazAsync(DenetimOlayi.GirisYapildi, kullanici.KullaniciAdi, iptal: iptal);
        return new GirisSonucu.Basarili(OturumuBaslat(kullanici));
    }

    private OturumBilgisi OturumuBaslat(Kullanici kullanici)
    {
        var bilgi = new OturumBilgisi(kullanici.Id, kullanici.KullaniciAdi, kullanici.AdSoyad, kullanici.Rol);
        oturum.Baslat(bilgi);
        return bilgi;
    }
}
