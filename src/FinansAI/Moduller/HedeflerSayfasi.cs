using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;

namespace FinansAI.Moduller;

/// <summary>Birikim hedefleri: ne kadarı birikti ve zamanında yetişmek için ayda ne gerekiyor.</summary>
public sealed class HedeflerSayfasi : Modul
{
    private const float KartBoyu = 402;

    private readonly HedefServisi _hedefler;
    private readonly TimeProvider _saat;
    private readonly KartIzgarasi _kartlar = new(KartBoyu);
    private readonly SayfaSatiri _kartSatiri;

    public HedeflerSayfasi(VeriOlaylari olaylar, HedefServisi hedefler, TimeProvider saat) : base(olaylar)
    {
        (_hedefler, _saat) = (hedefler, saat);
        Ust.Ekle(Dugmeler.Ana("Hedef ekle", "plus", (_, _) => HedefEkle()));
        Sayfa.Satir(62, Ust);
        _kartSatiri = Sayfa.Satir(KartBoyu, _kartlar);
        _kartlar.Resize += (_, _) => YuksekligiAyarla();
    }

    protected override async Task YukleAsync()
    {
        var hedefler = await _hedefler.ListeleAsync();
        Ust.Goster("Hedefler", hedefler.Count == 0 ? "Bir hedef koy, ayda ne kadar ayırman gerektiğini hesaplayalım."
            : $"{hedefler.Count} hedef için toplam {Bicim.TlKisa(hedefler.Sum(h => h.Biriken))} ayırdın.");
        List<Control> kartlar = [.. hedefler.OrderBy(h => h.Tamamlandi).ThenBy(h => h.SonTarih ?? DateOnly.MaxValue).Select(h => new HedefKarti(h, _saat.Bugun(), KatkiEkle, Duzenle, Sil))];
        // Satır doluysa ekleme kartı tek başına yeni satır açmasın; üstteki düğme zaten var.
        if (kartlar.Count % 3 != 0 || kartlar.Count == 0) kartlar.Add(new EkleKarti("Hedef ekle", "Tatil, bilgisayar, acil durum…", HedefEkle));
        _kartlar.Doldur(kartlar);
        YuksekligiAyarla();
    }

    private void HedefEkle() => FormAc("Hedef ekle", new HedefFormu(_hedefler), "Hedef eklendi");
    private void Duzenle(Hedef h) => FormAc("Hedefi düzenle", new HedefFormu(_hedefler, h));
    private void KatkiEkle(Hedef h) => FormAc(h.Ad, new KatkiFormu(_hedefler, h, h.GerekenAylikTutar(_saat.Bugun())), "Birikim güncellendi");

    private void Sil(Hedef h)
    {
        if (Guvenli.Onayla(this, $"\"{h.Ad}\" hedefi silinsin mi?\nHesaplarındaki para değişmez.", "Hedefi sil")) Degistir(() => _hedefler.SilAsync(h.Id), "Hedef silindi");
    }

    private void YuksekligiAyarla()
    {
        if (Math.Abs(_kartSatiri.Yukseklik - _kartlar.GerekenYukseklik) < 0.5f) return;
        _kartSatiri.Yukseklik = _kartlar.GerekenYukseklik;
        Sayfa.Diz();
    }

    private sealed class HedefKarti : Kart
    {
        private readonly Hedef _hedef;
        private readonly string _yorum;
        private readonly HapDugme _ekle;
        private readonly HapDugme _duzenle;
        private readonly HapDugme _sil;

        public HedefKarti(Hedef hedef, DateOnly bugun, Action<Hedef> katki, Action<Hedef> duzenle, Action<Hedef> sil) : base(hedef.Ad)
        {
            _hedef = hedef;
            Not = hedef.Tamamlandi ? "Tamamlandı" : hedef.SonTarih is { } son ? Bicim.Tarih(son) : "Süresiz";
            _yorum = hedef switch
            {
                { Tamamlandi: true } => "Hedefe ulaştın.",
                _ when hedef.GerekenAylikTutar(bugun) is { } ayda => $"Ayda {Bicim.TlKisa(ayda)} ayırırsan zamanında yetişir.",
                _ when hedef.SonTarih < bugun => "Süresi geçti. Tarihi ileri alabilirsin.",
                _ when hedef.TahminiBitis(bugun) is { } bitis => $"Bu hızla {Bicim.Ay(bitis)} gibi biter.",
                _ => "İlk katkını ekleyerek başla."
            };
            _ekle = new HapDugme(hedef.Tamamlandi ? "Para ekle ya da çek" : "Para ekle", "piggy-bank", DugmeTuru.Yan, (_, _) => katki(hedef)) { Yukseklik = 38 };
            _duzenle = new HapDugme($"{hedef.Ad} hedefini düzenle", "pencil", DugmeTuru.Soluk, (_, _) => duzenle(hedef)) { YalnizSimge = true, Yukseklik = 38 };
            _sil = new HapDugme($"{hedef.Ad} hedefini sil", "trash-2", DugmeTuru.Soluk, (_, _) => sil(hedef)) { YalnizSimge = true, Yukseklik = 38 };
            Controls.AddRange([_ekle, _duzenle, _sil]);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (_sil is null) return;
            var k = Olcek;
            var (x, y, boy, ara) = ((int)(20 * k), Height - (int)(58 * k), (int)(38 * k), (int)(8 * k));
            _sil.Bounds = new Rectangle(Width - x - boy, y, boy, boy);
            _duzenle.Bounds = new Rectangle(_sil.Left - ara - boy, y, boy, boy);
            _ekle.Bounds = new Rectangle(x, y, _duzenle.Left - ara - x, boy);
        }

        protected override void IcerigiCiz(Graphics g, RectangleF a)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var cap = 142 * k;
            Halka.Ciz(g, new RectangleF((Width - cap) / 2, a.Y + 4 * k, cap, cap), _hedef.Yuzde, k, _hedef.Tamamlandi ? p.Iyi : null);
            var y = a.Y + 162 * k;
            foreach (var (ad, tutar) in new[] { ("Biriken", _hedef.Biriken), ("Hedef", _hedef.HedefTutar) })
            {
                Cizim.Cizgi(g, p.Kenar, a.X, y, a.Right, y);
                var satir = new RectangleF(a.X, y, a.Width, 40 * k);
                Cizim.Metin(g, ad, YaziTipi.Metin(14 * k), p.SolukMetin, satir);
                Cizim.Metin(g, Bicim.TlKisa(tutar), YaziTipi.Baslik(18 * k), p.Metin, satir, StringAlignment.Far);
                y += 40 * k;
            }
            Cizim.Metin(g, _yorum, YaziTipi.Metin(13 * k), p.SolukMetin, new RectangleF(a.X, y + 2 * k, a.Width, 26 * k));
        }
    }
}
