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
        _oneriKarti.Not = oneriler.Count == 0 ? "" : $"yılda +{Bicim.TlKisa(oneriler.Sum(o => o.AylikKazanc) * 12)}";
        _oneriler.Goster([.. oneriler.Select(o => new ListeSatiri(o.Kategori, $"Ayda {Bicim.TlKisa(o.AylikOrtalama)}, %20 azaltırsan", $"+{Bicim.TlKisa(o.AylikKazanc)}"))]);
    }

    private async Task FormuAcAsync(ButceSatiri? eski)
    {
        var kategoriler = (await _kategoriler.ListeleAsync(KategoriTuru.Gider)).Select(k => new ListeOgesi(k.Id, k.Ad)).OrderBy(k => k.Ad, StringComparer.Create(Bicim.Tr, true)).ToList();
        FormAc(eski is null ? "Bütçe ekle" : $"{eski.Kategori} bütçesi", new ButceFormu(_butceler, _ay.Secili, kategoriler, eski));
    }

    private void Sil(ButceSatiri b)
    {
        if (Guvenli.Onayla(this, $"{b.Kategori} bütçesi kaldırılsın mı?\nHarcamaların silinmez.", "Bütçeyi kaldır")) Degistir(() => _butceler.SilAsync(b.Id), "Bütçe kaldırıldı");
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
    private sealed class ButceListesi : CizimKontrolu
    {
        private const float SatirBoyu = 70;

        private readonly Action<ButceSatiri> _duzenle;
        private readonly Action<ButceSatiri> _sil;
        private IReadOnlyList<ButceSatiri> _satirlar = [];
        private int _uzerindeki = -1;
        private bool _silUstunde;
        private int _odak;

        public ButceListesi(Action<ButceSatiri> duzenle, Action<ButceSatiri> sil)
        {
            (_duzenle, _sil) = (duzenle, sil);
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Bütçeler";
        }

        /// <summary>Farenin altındaki, fare yoksa klavyeyle seçilen satır.</summary>
        private int Vurgulu => _uzerindeki >= 0 ? _uzerindeki : Focused && ShowFocusCues && _satirlar.Count > 0 ? _odak : -1;

        public void Goster(IReadOnlyList<ButceSatiri> satirlar)
        {
            _satirlar = satirlar;
            _odak = Math.Clamp(_odak, 0, Math.Max(0, satirlar.Count - 1));
            _uzerindeki = -1;
            AccessibleDescription = string.Join(". ", satirlar.Select(b => $"{b.Kategori} yüzde {b.Yuzde:N0}"));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var i = (int)(e.Y / (SatirBoyu * Olcek));
            var (yeni, sil) = (i < _satirlar.Count ? i : -1, e.X > Width - 30 * Olcek);
            if (yeni == _uzerindeki && sil == _silUstunde) return;
            (_uzerindeki, _silUstunde) = (yeni, sil);
            Cursor = yeni >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { _uzerindeki = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (_uzerindeki < 0) return;
            (_silUstunde ? _sil : _duzenle)(_satirlar[_uzerindeki]);
        }

        protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_satirlar.Count == 0) return;
            switch (e.KeyCode)
            {
                case Keys.Up or Keys.Down:
                    _odak = Math.Clamp(_odak + (e.KeyCode == Keys.Up ? -1 : 1), 0, _satirlar.Count - 1);
                    Invalidate();
                    break;
                case Keys.Enter or Keys.Space: _duzenle(_satirlar[_odak]); break;
                case Keys.Delete: _sil(_satirlar[_odak]); break;
            }
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            if (_satirlar.Count == 0)
            {
                Cizim.Metin(g, "Bu ay için bütçe yok.\nYemek ya da ulaşım gibi bir kategoriyle başlayabilirsin.", YaziTipi.Metin(14 * k), p.SolukMetin, ClientRectangle, StringAlignment.Center, cokSatir: true);
                return;
            }
            var sagEn = 132 * k;
            var tutarEn = 178 * k;
            var adEn = Math.Max(120 * k, Width * 0.18f);
            for (var i = 0; i < _satirlar.Count; i++)
            {
                var b = _satirlar[i];
                var y = i * SatirBoyu * k;
                var sag = Width - (i == Vurgulu ? 32 * k : 0);
                if (i > 0) Cizim.Cizgi(g, p.Kenar, 0, y, Width, y);
                Cizim.Metin(g, b.Kategori, YaziTipi.Orta(14.5f * k), p.Metin, new RectangleF(0, y + 14 * k, adEn, 22 * k));
                Cizim.Metin(g, b.Durum switch { ButceDurumu.Asildi => "Aşıldı", ButceDurumu.Yaklasti => "Sınıra yakın", _ => "Yolunda" }, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(0, y + 36 * k, adEn, 18 * k));
                Cizim.Cubuk(g, new RectangleF(adEn + 16 * k, y + SatirBoyu * k / 2 - 4 * k, sag - adEn - sagEn - tutarEn - 32 * k, 8 * k), b.Yuzde / 100, OzetSayfasi.DurumRengi(b.Durum));
                var limit = $" / {Bicim.TlKisa(b.Limit)}";
                var limitEn = Cizim.Genislik(g, limit, YaziTipi.Metin(13.5f * k));
                var satir = new RectangleF(sag - sagEn - tutarEn, y, tutarEn, SatirBoyu * k);
                Cizim.Metin(g, limit, YaziTipi.Metin(13.5f * k), p.SolukMetin, satir, StringAlignment.Far);
                Cizim.Metin(g, Bicim.Sayi(b.Harcanan, 0), YaziTipi.Orta(13.5f * k), p.Metin, satir with { Width = tutarEn - limitEn }, StringAlignment.Far);
                Cizim.Metin(g, b.Kalan < 0 ? $"{Bicim.TlKisa(-b.Kalan)} fazla" : $"{Bicim.TlKisa(b.Kalan)} kaldı", YaziTipi.Metin(13.5f * k), b.Kalan < 0 ? p.Hata : p.Metin,
                    new RectangleF(sag - sagEn, y, sagEn, SatirBoyu * k), StringAlignment.Far);
                if (i == Vurgulu) Cizim.Simge(g, "trash-2", _silUstunde && i == _uzerindeki ? p.Hata : p.SilikMetin, Width - 18 * k, y + SatirBoyu * k / 2 - 8 * k, 16 * k);
            }
        }
    }
}
