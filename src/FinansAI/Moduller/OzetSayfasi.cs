using DevExpress.Utils;
using DevExpress.XtraCharts;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.YapayZeka;
using FinansAI.YapayZeka.Uyarilar;

namespace FinansAI.Moduller;

/// <summary>Açılış sayfası: ayın nasıl gittiği, ilgilenilmesi gerekenler ve yaklaşan ödemeler tek bakışta.</summary>
public sealed class OzetSayfasi : Modul
{
    private const int YaklasanGun = 30;

    private readonly IOturum _oturum;
    private readonly HesapServisi _hesaplar;
    private readonly AnalizServisi _analiz;
    private readonly ButceServisi _butceler;
    private readonly AbonelikServisi _abonelikler;
    private readonly BorcServisi _borclar;
    private readonly HarcamaTahmincisi _tahminci;
    private readonly UyariServisi _uyarilar;
    private readonly NakitAkisiTahmincisi _nakitAkisi;
    private readonly TimeProvider _saat;

    private readonly NetVarlikKarti _net = new();
    private readonly AyKarti _ay = new();
    private readonly ChartControl _gelirGider = Grafikler.Olustur("grafikGelirGider");
    private readonly Liste _ilgilen = new() { Dock = DockStyle.Fill, Name = "ilgilenListesi", BosMetin = "Her şey yolunda.\nİlgilenmen gereken bir şey yok.", KapatIpucu = "Gördüm, bir daha gösterme" };
    private readonly OranListesi _dagilim = new() { Dock = DockStyle.Fill };
    private readonly OranListesi _butce = new() { Dock = DockStyle.Fill, BosMetin = "Bu ay için bütçe koymadın." };
    private readonly Liste _yaklasan = new() { Dock = DockStyle.Fill, BosMetin = "30 gün içinde ödeme görünmüyor." };
    private readonly Kart _ilgilenKarti = new("İlgilenmen gerekenler");
    private readonly Kart _dagilimKarti = new("Harcama dağılımı");
    private readonly Kart _butceKarti = new("Bütçe");
    private readonly Kart _yaklasanKarti = new("Yaklaşan ödemeler");
    private readonly SayfaSatiri _baslangicSatiri;
    private readonly SayfaSatiri[] _doluSatirlar;
    private IReadOnlyList<AySonucu> _aylar = [];

    public OzetSayfasi(VeriOlaylari olaylar, IOturum oturum, HesapServisi hesaplar, AnalizServisi analiz, ButceServisi butceler,
        AbonelikServisi abonelikler, BorcServisi borclar, HarcamaTahmincisi tahminci, UyariServisi uyarilar, NakitAkisiTahmincisi nakitAkisi, TimeProvider saat) : base(olaylar)
    {
        (_oturum, _hesaplar, _analiz, _butceler, _abonelikler) = (oturum, hesaplar, analiz, butceler, abonelikler);
        (_borclar, _tahminci, _uyarilar, _nakitAkisi, _saat) = (borclar, tahminci, uyarilar, nakitAkisi, saat);

        var soru = new SoruKutusu("Paran hakkında bir şey sor", 400);
        soru.Soruldu += (_, metin) => Git(typeof(AsistanSayfasi), metin);
        var ekle = new HapDugme("İşlem ekle", "plus", DugmeTuru.Ana, (_, _) => Git(typeof(IslemlerSayfasi), "yeni")) { Yukseklik = 42 };
        Ust.Ekle(soru, ekle);

        var gelirGiderKarti = new GelirGiderKarti();
        gelirGiderKarti.Controls.Add(_gelirGider);
        _ilgilenKarti.Controls.Add(_ilgilen);
        _dagilimKarti.Controls.Add(_dagilim);
        _butceKarti.Controls.Add(_butce);
        _yaklasanKarti.Controls.Add(_yaklasan);
        _net.AyAdediDegisti += (_, _) => Guvenli.Calistir(this, NetVarligiYukleAsync);

        Sayfa.Satir(62, Ust);
        _baslangicSatiri = Sayfa.Satir(196,
            Adim(1, "Hesaplarını ekle", "Banka, kart ve nakit bakiyeni gir.", "landmark", typeof(HesaplarSayfasi)),
            Adim(2, "Ekstreni yükle", "Bankanın Excel dosyası yeter, kategorileri biz ayıralım.", "file-up", typeof(EkstreSayfasi)),
            Adim(3, "İşlem yaz", "Elle eklemek istersen açıklama ve tutar yeterli.", "plus", typeof(IslemlerSayfasi), "yeni"),
            Adim(4, "Bütçe koy", "Bir sınır belirle, yaklaşınca haber verelim.", "chart-pie", typeof(ButceSayfasi)));
        _doluSatirlar =
        [
            Sayfa.Satir(300, (_net, 1.9f), (_ay, 1f)),
            Sayfa.Satir(340, (gelirGiderKarti, 1.9f), (_ilgilenKarti, 1f)),
            Sayfa.Satir(296, _dagilimKarti, _butceKarti, _yaklasanKarti)
        ];
        _baslangicSatiri.Gorunur = false;
    }

    protected override async Task YukleAsync()
    {
        var bugun = _saat.Bugun();
        var ayBasi = bugun.AyinIlkGunu();
        var hesaplar = await _hesaplar.ListeleAsync(arsivDahil: true);
        var net = HesapServisi.Topla(hesaplar);
        var hareketler = await _analiz.HareketlerAsync(ayBasi, bugun);
        _aylar = await _analiz.AylikSeriAsync(6);
        var (buAy, gecenAy) = (_aylar[^1], _aylar[^2]);
        var butceler = await _butceler.DurumAsync(bugun.Year, bugun.Month);
        var borclar = await _borclar.ListeleAsync();
        var kalanBorc = borclar.Where(b => b.Yon == BorcYonu.Borcum).Sum(b => b.Kalan);

        Ust.Goster($"{DurumCumlesi.Selam(_saat.GetLocalNow().Hour)}, {_oturum.Zorunlu.AdSoyad.Split(' ')[0]}", DurumCumlesi.Yaz(buAy, hareketler));
        // Hiç kaydı olmayan kullanıcıya boş grafikler yerine nereden başlayacağı gösterilir.
        var bos = net is { Varliklar: 0, Borclar: 0 } && _aylar.All(a => a is { Gelir: 0, Gider: 0 });
        if (_baslangicSatiri.Gorunur != bos)
        {
            _baslangicSatiri.Gorunur = bos;
            foreach (var satir in _doluSatirlar) satir.Gorunur = !bos;
            Sayfa.Diz();
        }
        if (bos)
        {
            Ust.Goster(Ust.Text, "FinansAI'a hoş geldin. Şu adımlardan biriyle başla.");
            return;
        }
        await NetVarligiYukleAsync();
        _ay.Goster(Bicim.AyAdi(bugun), DateTime.DaysInMonth(bugun.Year, bugun.Month) - bugun.Day, buAy, gecenAy,
            await _tahminci.TahminEtAsync(), await _analiz.SaglikAsync(net, kalanBorc, butceler));
        Grafikler.GelirGider(_gelirGider, _aylar);

        var ilgilen = IlgilenilecekleriTopla(await _uyarilar.BulAsync(), butceler, borclar, bugun);
        if ((await _nakitAkisi.HesaplaAsync(YaklasanGun)).EksiyeDustuguGun is { } eksi)
            ilgilen.Insert(0, new($"Paran {Bicim.GunAy(eksi.Tarih)} günü bitiyor", "Nakit akışına bak", Nokta: Tema.Renkler.Hata, Tiklaninca: () => Git(typeof(NakitAkisiSayfasi), "")));
        _ilgilenKarti.Sayac = ilgilen.Count;
        _ilgilen.Goster(ilgilen);

        var dagilim = AnalizServisi.Dagilim(hareketler);
        _dagilimKarti.Not = Bicim.AyAdi(bugun);
        if (dagilim.Count == 0)
        {
            // Ayın ilk günlerinde boş kart yerine geçen ayın dağılımı işe yarar.
            dagilim = AnalizServisi.Dagilim(await _analiz.HareketlerAsync(ayBasi.AddMonths(-1), ayBasi.AddDays(-1)));
            if (dagilim.Count > 0) _dagilimKarti.Not = $"Geçen ay, {Bicim.AyAdi(ayBasi.AddMonths(-1))}";
        }
        _dagilim.Goster([.. dagilim.Take(7).Select(d => new OranSatiri(d.Kategori, d.Tutar / dagilim[0].Tutar, Bicim.TlKisa(d.Tutar)))]);
        _butceKarti.Not = butceler.Count == 0 ? "" : $"{butceler.Count} kategori";
        _butce.Goster([.. butceler.Take(7).Select(b => new OranSatiri(b.Kategori, b.Yuzde / 100, $"%{b.Yuzde:N0}", DurumRengi(b.Durum)))]);

        // Düzenli ödemeler ile borç taksitleri aynı cepten çıkar; ikisi tek listede ve tek toplamda görünür.
        var yaklasan = (await _abonelikler.YaklasanlarAsync(YaklasanGun)).Select(y => (y.Tarih, y.Abonelik.Ad, y.Abonelik.Tutar, y.Birim, y.Tl, Sayfa: typeof(DuzenliOdemelerSayfasi)))
            .Concat(borclar.Where(b => b.Yon == BorcYonu.Borcum).SelectMany(b => b.Taksitler.Where(t => !t.Odendi && t.Vade <= bugun.AddDays(YaklasanGun))
                .Select(t => (Tarih: t.Vade, Ad: b.KisiVeyaKurum, t.Tutar, Birim: ParaBirimi.TRY, Tl: (decimal?)t.Tutar, Sayfa: typeof(BorclarSayfasi)))))
            .OrderBy(y => y.Tarih).ToList();
        _yaklasanKarti.Not = yaklasan.Count == 0 ? "" : $"{yaklasan.Count} ödeme, {Bicim.TlKisa(yaklasan.Sum(y => y.Tl ?? 0))}";
        _yaklasan.Goster([.. yaklasan.Take(4).Select(y => new ListeSatiri(y.Ad, y.Tarih < bugun ? $"{Bicim.GunAy(y.Tarih)}, gecikti" : Bicim.GunAy(y.Tarih), Bicim.ParaSade(y.Tutar, y.Birim),
            y.Tarih < bugun ? Tema.Renkler.Hata : null, () => Git(y.Sayfa, "")))]);
    }

    protected override void RenkleriUygula()
    {
        if (_aylar.Count > 0) Grafikler.GelirGider(_gelirGider, _aylar);
        _net.GrafigiBoya();
        Yenile();
    }

    private Hucre Adim(int sira, string baslik, string aciklama, string simge, Type sayfa, string istek = "")
    {
        var kart = new BaslangicKarti(sira, baslik, aciklama, simge);
        kart.Secildi += (_, _) => Git(sayfa, istek);
        return kart;
    }

    /// <summary>Yeni kullanıcıya gösterilen, tıklanan adım.</summary>
    private sealed class BaslangicKarti : SecilenKart
    {
        private readonly int _sira;
        private readonly string _baslik;
        private readonly string _aciklama;
        private readonly string _simge;

        public BaslangicKarti(int sira, string baslik, string aciklama, string simge)
        {
            (_sira, _baslik, _aciklama, _simge) = (sira, baslik, aciklama, simge);
            AccessibleName = $"{sira}. {baslik}";
            AccessibleDescription = aciklama;
        }

        protected override void IcerigiCiz(Graphics g, RectangleF alan)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var x = 22 * k;
            Cizim.Simge(g, _simge, p.Metin, x, 24 * k, 24 * k);
            Cizim.Metin(g, _sira.ToString(), YaziTipi.Orta(13 * k), p.SilikMetin, new RectangleF(x, 22 * k, Width - 2 * x, 24 * k), StringAlignment.Far);
            Cizim.Metin(g, _baslik, YaziTipi.Baslik(19 * k), p.Metin, new RectangleF(x, 78 * k, Width - 2 * x, 28 * k));
            Cizim.Metin(g, _aciklama, YaziTipi.Metin(13.5f * k), p.SolukMetin, new RectangleF(x, 110 * k, Width - 2 * x, 60 * k), dikey: StringAlignment.Near, cokSatir: true);
        }
    }

    internal static Color? DurumRengi(ButceDurumu durum) => durum switch
    {
        ButceDurumu.Asildi => Tema.Renkler.Hata,
        ButceDurumu.Yaklasti => Tema.Renkler.Uyari,
        _ => null
    };

    private async Task NetVarligiYukleAsync() => _net.Goster(await _analiz.NetVarlikSerisiAsync(_net.AyAdedi));

    /// <summary>Uyarılar, aşılan bütçeler ve günü gelen taksitler; en önemlisi üstte.</summary>
    private List<ListeSatiri> IlgilenilecekleriTopla(IEnumerable<Uyari> uyarilar, IEnumerable<ButceSatiri> butceler, IEnumerable<Borc> borclar, DateOnly bugun)
    {
        var p = Tema.Renkler;
        var liste = new List<ListeSatiri>();
        foreach (var u in uyarilar)
            liste.Add(new(u.Baslik, u.Kisa, Nokta: u.Onem == UyariOnemi.Onemli ? p.Hata : u.Onem == UyariOnemi.Dikkat ? p.Uyari : null,
                Tiklaninca: () => Git(typeof(IslemlerSayfasi), u.IslemId is { } id ? $"islem:{id}" : ""),
                Kapat: () => Degistir(() => _uyarilar.KapatAsync(u), "Uyarı kapatıldı")));
        foreach (var b in butceler.Where(b => b.Durum == ButceDurumu.Asildi))
            liste.Add(new($"{b.Kategori} bütçesi aşıldı", $"{Bicim.TlKisa(-b.Kalan)} fazla harcandı", Nokta: p.Hata, Tiklaninca: () => Git(typeof(ButceSayfasi), "")));
        foreach (var b in borclar)
            if (b.SiradakiTaksit is { } t && t.Vade <= bugun.AddDays(3))
                liste.Add(new($"{b.KisiVeyaKurum} {(b.Yon == BorcYonu.Borcum ? "ödemesi" : "alacağı")}", $"{Bicim.GunAy(t.Vade)} · {Bicim.TlKisa(t.Tutar)}",
                    Nokta: t.Vade < bugun ? p.Hata : null, Tiklaninca: () => Git(typeof(BorclarSayfasi), "")));
        return liste;
    }

    /// <summary>Net varlığın büyük sayısı, geçen aya göre değişimi ve eğrisi.</summary>
    private sealed class NetVarlikKarti : Kart
    {
        private static readonly int[] _aylar = [6, 12, 24];

        private readonly Segment _donem = new("6 ay", "1 yıl", "2 yıl");
        private readonly ChartControl _grafik = Grafikler.Olustur("grafikNetVarlik");
        private IReadOnlyList<(DateOnly Ay, decimal Net)> _seri = [];

        public NetVarlikKarti()
        {
            Duz = true;
            _grafik.Dock = DockStyle.None;
            _donem.SecimDegisti += (_, _) => AyAdediDegisti?.Invoke(this, EventArgs.Empty);
            Controls.Add(_donem);
            Controls.Add(_grafik);
            AccessibleName = "Net varlık";
        }

        public event EventHandler? AyAdediDegisti;

        public int AyAdedi => _aylar[_donem.SeciliIndeks];

        public void Goster(IReadOnlyList<(DateOnly Ay, decimal Net)> seri)
        {
            _seri = seri;
            AccessibleDescription = Bicim.Tl(seri[^1].Net);
            GrafigiBoya();
            Invalidate();
        }

        public void GrafigiBoya()
        {
            if (_seri.Count > 0) Grafikler.Egri(_grafik, _seri);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (_grafik is null) return;
            var k = Olcek;
            var d = _donem.GetPreferredSize(Size.Empty);
            _donem.Bounds = new Rectangle(Width - d.Width - (int)(20 * k), (int)(16 * k), d.Width, d.Height);
            _grafik.Bounds = Rectangle.Round(new RectangleF(14 * k, 116 * k, Width - 28 * k, Height - 126 * k));
        }

        protected override void IcerigiCiz(Graphics g, RectangleF alan)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var x = 22 * k;
            Cizim.Metin(g, "Net varlık", YaziTipi.Orta(14 * k), p.SolukMetin, new RectangleF(x, 20 * k, 200 * k, 24 * k));
            if (_seri.Count == 0) return;
            var buyuk = YaziTipi.Baslik(46 * k);
            var (son, metin) = (_seri[^1].Net, Bicim.Sayi(_seri[^1].Net, 2));
            var en = Cizim.Genislik(g, metin, buyuk);
            Cizim.Metin(g, metin, buyuk, p.Metin, new RectangleF(x - 2 * k, 46 * k, Width - 2 * x, 58 * k));
            Cizim.Metin(g, "TL", YaziTipi.Metin(16 * k), p.SolukMetin, new RectangleF(x + en + 6 * k, 64 * k, 40 * k, 30 * k));
            if (_seri.Count < 2 || _seri[^2].Net == 0) return;
            var degisim = (son - _seri[^2].Net) / Math.Abs(_seri[^2].Net) * 100;
            DegisimCiz(g, degisim, degisim >= 0, "geçen aya göre", x + en + 40 * k, 64 * k, k);
        }
    }

    /// <summary>Üçgen, yüzde ve açıklama.</summary>
    private static void DegisimCiz(Graphics g, decimal yuzde, bool iyi, string aciklama, float x, float y, float k)
    {
        var p = Tema.Renkler;
        var renk = iyi ? p.Iyi : p.Hata;
        Cizim.Ucgen(g, yuzde >= 0, renk, x, y + 11 * k, 9 * k);
        var metin = $"%{Math.Abs(yuzde).ToString("N1", Bicim.Tr)}";
        Cizim.Metin(g, metin, YaziTipi.Orta(13.5f * k), renk, new RectangleF(x + 14 * k, y, 90 * k, 30 * k));
        Cizim.Metin(g, aciklama, YaziTipi.Metin(13.5f * k), p.SolukMetin, new RectangleF(x + 19 * k + Cizim.Genislik(g, metin, YaziTipi.Orta(13.5f * k)), y, 160 * k, 30 * k));
    }

    /// <summary>Ayın gelir, gider, kalan ve tahmin satırları ile finans sağlığı.</summary>
    private sealed class AyKarti : Kart
    {
        private List<(string Ad, string Deger, Color? Renk)> _satirlar = [];
        private FinansalSaglik? _saglik;
        private RectangleF _saglikKutusu;
        private bool _saglikUstunde;

        public void Goster(string ay, int kalanGun, AySonucu buAy, AySonucu gecenAy, AySonuTahmini? tahmin, FinansalSaglik? saglik)
        {
            Baslik = ay;
            Not = kalanGun == 0 ? "Ayın son günü" : $"{kalanGun} gün kaldı";
            _saglik = saglik;
            _satirlar =
            [
                ("Gelir", Bicim.TlKisa(buAy.Gelir), null),
                ("Gider", Bicim.TlKisa(buAy.Gider), null),
                ("Kalan", Bicim.TlKisa(buAy.Net), buAy.Net < 0 ? Tema.Renkler.Hata : null),
                tahmin is null ? ("Geçen ay gider", Bicim.TlKisa(gecenAy.Gider), null) : ("Ay sonu gider tahmini", Bicim.TlKisa(tahmin.AySonu), null)
            ];
            AccessibleDescription = string.Join(". ", _satirlar.Select(s => $"{s.Ad} {s.Deger}"));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var ustunde = _saglik is not null && _saglikKutusu.Contains(e.Location);
            if (ustunde == _saglikUstunde) return;
            _saglikUstunde = ustunde;
            if (ustunde) Ipucu.Iste(this, Rectangle.Round(_saglikKutusu), "Finans sağlığı nasıl hesaplanıyor?", [.. _saglik!.Olcutler.Select(o => ($"{o.Ad}: {o.Puan} / {o.EnCok}", o.Aciklama))]);
            else Ipucu.Gizle();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_saglikUstunde) Ipucu.Gizle();
            _saglikUstunde = false;
        }

        protected override void IcerigiCiz(Graphics g, RectangleF alan)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var y = alan.Y;
            foreach (var (ad, deger, renk) in _satirlar)
            {
                if (y > alan.Y) Cizim.Cizgi(g, p.Kenar, alan.X, y, alan.Right, y);
                var satir = new RectangleF(alan.X, y, alan.Width, 42 * k);
                Cizim.Metin(g, ad, YaziTipi.Metin(14 * k), p.SolukMetin, satir);
                Cizim.Metin(g, deger, YaziTipi.Baslik(19 * k), renk ?? p.Metin, satir, StringAlignment.Far);
                y += 42 * k;
            }
            if (_saglik is null) return;
            var kutu = _saglikKutusu = new RectangleF(alan.X + 0.5f, y + 8 * k, alan.Width - 1, 50 * k);
            Cizim.Yuzey(g, kutu, 14 * k, p.Girdi, p.Girdi, p.Kenar);
            Cizim.Simge(g, "info", p.SilikMetin, kutu.Right - 30 * k, kutu.Y + 17 * k, 16 * k);
            var renk2 = _saglik.Puan >= 60 ? p.Iyi : _saglik.Puan >= 40 ? p.Uyari : p.Hata;
            Cizim.Nokta(g, Cizim.Seffaf(renk2, 40), kutu.X + 13 * k, kutu.Y + 16 * k, 18 * k);
            Cizim.Nokta(g, renk2, kutu.X + 17.5f * k, kutu.Y + 20.5f * k, 9 * k);
            var metin = new RectangleF(kutu.X + 42 * k, kutu.Y + 6 * k, kutu.Width - 54 * k, 20 * k);
            Cizim.Metin(g, $"Finans sağlığı {_saglik.Puan} / 100", YaziTipi.Orta(14 * k), p.Metin, metin);
            Cizim.Metin(g, _saglik.Duzey, YaziTipi.Metin(12.5f * k), p.SolukMetin, metin with { Y = metin.Y + 19 * k });
        }
    }

    /// <summary>Başlığının karşısında renk açıklaması olan grafik kartı.</summary>
    private sealed class GelirGiderKarti : Kart
    {
        public GelirGiderKarti() : base("Gelir ve gider") => Duz = true;

        protected override void IcerigiCiz(Graphics g, RectangleF alan) =>
            LejantCiz(g, Width - 20 * Olcek, 17 * Olcek, Olcek, ("Gider", Tema.Renkler.Gri), ("Gelir", Tema.Renkler.VurguUst));
    }

    /// <param name="ogeler">Sağdan sola doğru adlar ve renkleri.</param>
    internal static void LejantCiz(Graphics g, float sag, float y, float k, params (string Ad, Color Renk)[] ogeler)
    {
        var p = Tema.Renkler;
        var font = YaziTipi.Orta(13 * k);
        foreach (var (ad, renk) in ogeler)
        {
            var en = Cizim.Genislik(g, ad, font);
            Cizim.Metin(g, ad, font, p.SolukMetin, new RectangleF(sag - en, y, en + 4 * k, 26 * k));
            Cizim.Dolgu(g, new RectangleF(sag - en - 16 * k, y + 8.5f * k, 9 * k, 9 * k), 3 * k, renk);
            sag -= en + 32 * k;
        }
    }
}
