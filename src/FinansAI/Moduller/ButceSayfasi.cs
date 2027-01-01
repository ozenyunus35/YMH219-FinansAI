using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;
using FinansAI.YapayZeka;

namespace FinansAI.Moduller;

/// <summary>Kategorilere konan aylık sınırlar, ne kadarının harcandığı ve nereden kısılabileceği.</summary>
public sealed class ButceSayfasi : Modul
{
    private readonly ButceServisi _butceler;
    private readonly KategoriServisi _kategoriler;
    private readonly AnalizServisi _analiz;
    private readonly TasarrufOnericisi _onerici;
    private readonly SecimDugmesi<DateOnly> _ay = new("Ay", "calendar-clock");
    private readonly HapDugme _kopyala;
    private readonly ButceListesi _liste;
    private readonly Kart _listeKarti = new() { IcBosluk = 24 };
    private readonly ToplamKarti _toplam = new();
    private readonly Kart _oneriKarti = new("Nereden kısabilirsin?");
    private readonly Liste _oneriler = new() { Dock = DockStyle.Fill, BosMetin = "Öneri için bir aylık harcama kaydı gerekiyor." };

    public ButceSayfasi(VeriOlaylari olaylar, ButceServisi butceler, KategoriServisi kategoriler, AnalizServisi analiz, TasarrufOnericisi onerici, TimeProvider saat) : base(olaylar)
    {
        (_butceler, _kategoriler, _analiz, _onerici) = (butceler, kategoriler, analiz, onerici);
        var buAy = saat.Bugun().AyinIlkGunu();
        _ay.Doldur([.. new[] { 1, 0, -1, -2, -3 }.Select(i => buAy.AddMonths(i)).Select(a => (Bicim.Ay(a), a))], buAy);
        _ay.Degisti += (_, _) => Yenile();
        _kopyala = Dugmeler.Yan("Geçen aydan kopyala", "copy", (_, _) => Kopyala());
        Ust.Ekle(_ay, _kopyala, Dugmeler.Ana("Bütçe ekle", "plus", (_, _) => Guvenli.Calistir(this, () => FormuAcAsync(null))));

        _liste = new ButceListesi(b => Guvenli.Calistir(this, () => FormuAcAsync(b)), Sil) { Dock = DockStyle.Fill };
        _listeKarti.Controls.Add(_liste);
        _oneriKarti.Controls.Add(_oneriler);

        var sag = new IkiKat(_toplam, _oneriKarti, 176);
        Sayfa.Satir(62, Ust);
        Sayfa.DolanSatir(430, (_listeKarti, 1.9f), (sag, 1f));
    }

    protected override async Task YukleAsync()
    {
        var ay = _ay.Secili;
        var butceler = await _butceler.DurumAsync(ay.Year, ay.Month);
        var (asilan, yakin) = (butceler.Count(b => b.Durum == ButceDurumu.Asildi), butceler.Count(b => b.Durum == ButceDurumu.Yaklasti));
        Ust.Goster($"{Bicim.AyAdi(ay)} bütçesi", butceler.Count == 0 ? "Harcamalarına sınır koy, yaklaşınca haber verelim."
            : butceler.All(b => b.Harcanan == 0) ? $"Henüz harcama yok. {butceler.Count} kategori için toplam sınırın {Bicim.TlKisa(butceler.Sum(b => b.Limit))}."
            : (asilan, yakin) switch
            {
                (0, 0) => $"{butceler.Count} kategorinin hepsi yolunda.",
                (0, _) => $"{butceler.Count} kategoriden {yakin} tanesi sınıra yakın.",
                (_, 0) => $"{butceler.Count} kategoriden {asilan} tanesi aşıldı.",
                _ => $"{butceler.Count} kategoriden {asilan} tanesi aşıldı, {yakin} tanesi sınıra yakın."
            });
        _kopyala.Visible = butceler.Count == 0;
        Ust.PerformLayout();
        _liste.Goster(butceler);
        var enBuyuk = (await _analiz.HareketlerAsync(ay, ay.AyinSonGunu())).Where(h => !h.Gelir && butceler.Any(b => b.KategoriId == h.KategoriId || b.KategoriId == h.UstKategoriId)).MaxBy(h => h.Tl);
        _toplam.Goster(butceler, enBuyuk);
        var oneriler = await _onerici.BulAsync() ?? [];
        _oneriKarti.Not = oneriler.Count == 0 ? "" : $"ayda +{Bicim.TlKisa(oneriler.Sum(o => o.AylikKazanc))}";
        _oneriler.Goster([.. oneriler.Select(o => new ListeSatiri(o.Kategori, $"Ayda {Bicim.TlKisa(o.AylikOrtalama)}, %20 azaltırsan", $"+{Bicim.TlKisa(o.AylikKazanc)}"))]);
    }

    private async Task FormuAcAsync(ButceSatiri? eski)
    {
        var kategoriler = (await _kategoriler.ListeleAsync(KategoriTuru.Gider)).Select(k => new ListeOgesi(k.Id, k.Ad)).OrderBy(k => k.Ad, StringComparer.Create(Bicim.Tr, true)).ToList();
        FormAc(eski is null ? "Bütçe ekle" : $"{eski.Kategori} bütçesi", new ButceFormu(_butceler, _ay.Secili, kategoriler, eski));
    }

    private void Sil(ButceSatiri b)
    {
        Degistir(() => _butceler.SilAsync(b.Id), $"{b.Kategori} bütçesi kaldırıldı", $"{b.Kategori} bütçesi geri geldi");
    }

    private void Kopyala()
    {
        var adet = 0;
        Degistir(async () =>
        {
            adet = await _butceler.OncekiAydanKopyalaAsync(_ay.Secili.Year, _ay.Secili.Month);
            Bildirim.Goster(this, adet == 0 ? "Geçen ayda bütçe yok" : $"{adet} bütçe kopyalandı");
        });
    }

    /// <summary>Koyulan sınırların ve harcananın toplamı.</summary>
    private sealed class ToplamKarti() : Kart("Toplam")
    {
        private decimal _harcanan, _limit;
        private string _yorum = "";

        public void Goster(IReadOnlyCollection<ButceSatiri> butceler, Hareket? enBuyuk)
        {
            (_harcanan, _limit) = (butceler.Sum(b => b.Harcanan), butceler.Sum(b => b.Limit));
            _yorum = _limit == 0 ? "Henüz sınır koymadın."
                : _harcanan <= _limit ? $"Sınıra {Bicim.TlKisa(_limit - _harcanan)} var."
                : enBuyuk is not null && _harcanan - enBuyuk.Tl <= _limit ? $"{enBuyuk.Aciklama} harcaması olmasaydı {Bicim.TlKisa(_harcanan - enBuyuk.Tl)} ile sınırın içinde kalırdın."
                : $"Sınır {Bicim.TlKisa(_harcanan - _limit)} aşıldı.";
            AccessibleDescription = $"{Bicim.TlKisa(_harcanan)} harcandı, sınır {Bicim.TlKisa(_limit)}. {_yorum}";
            Invalidate();
        }

        protected override void IcerigiCiz(Graphics g, RectangleF a)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var buyuk = YaziTipi.Baslik(34 * k);
            var sayi = Bicim.Sayi(_harcanan, 0);
            Cizim.Metin(g, sayi, buyuk, p.Metin, new RectangleF(a.X - 1 * k, a.Y - 4 * k, a.Width, 42 * k));
            Cizim.Metin(g, $"TL / {Bicim.TlKisa(_limit)}", YaziTipi.Metin(14 * k), p.SolukMetin, new RectangleF(a.X + Cizim.Genislik(g, sayi, buyuk) + 7 * k, a.Y + 8 * k, a.Width, 26 * k));
            var oran = _limit == 0 ? 0 : _harcanan / _limit;
            Cizim.Cubuk(g, new RectangleF(a.X, a.Y + 48 * k, a.Width, 8 * k), oran, oran > 1 ? p.Hata : null);
            Cizim.Metin(g, _yorum, YaziTipi.Metin(13 * k), p.SolukMetin, new RectangleF(a.X, a.Y + 66 * k, a.Width, 40 * k), dikey: StringAlignment.Near, cokSatir: true);
        }
    }

    /// <summary>Bütçe satırları. Tıklanınca (ya da Enter ile) düzenlenir, sağ ucundaki düğmeyle (ya da Delete ile) kaldırılır.</summary>
    private sealed class ButceListesi : SatirListesi
    {
        private readonly Action<ButceSatiri> _duzenle;
        private readonly Action<ButceSatiri> _sil;
        private IReadOnlyList<ButceSatiri> _satirlar = [];
        private bool _silUstunde;

        public ButceListesi(Action<ButceSatiri> duzenle, Action<ButceSatiri> sil)
        {
            (_duzenle, _sil) = (duzenle, sil);
            AccessibleName = "Bütçeler";
            BosMetin = "Bu ay için bütçe yok.\nYemek ya da ulaşım gibi bir kategoriyle başlayabilirsin.";
        }

        protected override float SatirBoyu => 70;
        protected override int SatirAdedi => _satirlar.Count;

        public void Goster(IReadOnlyList<ButceSatiri> satirlar)
        {
            _satirlar = satirlar;
            SatirlarDegisti(secilebilir: satirlar.Count > 0);
        }

        protected override string SatirAdi(int sira) => _satirlar[sira] is var b ? $"{b.Kategori}, {Bicim.TlKisa(b.Limit)} sınırın yüzde {b.Yuzde:N0} kadarı harcandı" : "";
        protected override void Sec(int sira, int x) => (SilmeYeri(x) ? _sil : _duzenle)(_satirlar[sira]);
        protected override void Kaldir(int sira) => _sil(_satirlar[sira]);

        protected override void Gez(int sira, int x)
        {
            var sil = sira >= 0 && SilmeYeri(x);
            if (sil == _silUstunde) return;
            _silUstunde = sil;
            Invalidate();
        }

        protected override void SatirCiz(Graphics g, int sira, RectangleF alan)
        {
            var (k, p, b) = (Olcek, Tema.Renkler, _satirlar[sira]);
            var (y, vurgulu) = (alan.Y, sira == Vurgulu);
            var sagEn = 132 * k;
            var tutarEn = 178 * k;
            var adEn = Math.Max(120 * k, alan.Width * 0.18f);
            var sag = alan.Right - (vurgulu ? 32 * k : 0);
            Cizim.Metin(g, b.Kategori, YaziTipi.Orta(14.5f * k), p.Metin, new RectangleF(0, y + 14 * k, adEn, 22 * k));
            Cizim.Metin(g, b.Durum switch { ButceDurumu.Asildi => "Aşıldı", ButceDurumu.Yaklasti => "Sınıra yakın", _ => "Yolunda" }, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(0, y + 36 * k, adEn, 18 * k));
            Cizim.Cubuk(g, new RectangleF(adEn + 16 * k, y + alan.Height / 2 - 4 * k, sag - adEn - sagEn - tutarEn - 32 * k, 8 * k), b.Yuzde / 100, OzetSayfasi.DurumRengi(b.Durum));
            var limit = $" / {Bicim.TlKisa(b.Limit)}";
            var limitEn = Cizim.Genislik(g, limit, YaziTipi.Metin(13.5f * k));
            var satir = new RectangleF(sag - sagEn - tutarEn, y, tutarEn, alan.Height);
            Cizim.Metin(g, limit, YaziTipi.Metin(13.5f * k), p.SolukMetin, satir, StringAlignment.Far);
            Cizim.Metin(g, Bicim.Sayi(b.Harcanan, 0), YaziTipi.Orta(13.5f * k), p.Metin, satir with { Width = tutarEn - limitEn }, StringAlignment.Far);
            Cizim.Metin(g, b.Kalan < 0 ? $"{Bicim.TlKisa(-b.Kalan)} fazla" : $"{Bicim.TlKisa(b.Kalan)} kaldı", YaziTipi.Metin(13.5f * k), b.Kalan < 0 ? p.Hata : p.Metin,
                new RectangleF(sag - sagEn, y, sagEn, alan.Height), StringAlignment.Far);
            if (vurgulu) Cizim.Simge(g, "trash-2", _silUstunde && sira == Uzerindeki ? p.Hata : p.SilikMetin, alan.Right - 18 * k, y + alan.Height / 2 - 8 * k, 16 * k);
        }

        private bool SilmeYeri(int x) => x > Width - 42 * Olcek;
    }
}
