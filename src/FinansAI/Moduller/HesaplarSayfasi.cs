using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;
using FinansAI.Formlar;

namespace FinansAI.Moduller;

/// <summary>Banka hesapları, kartlar ve nakit. Bir karta tıklanınca altta o hesabın son hareketleri görünür.</summary>
public sealed class HesaplarSayfasi : Modul
{
    private const float KartBoyu = 172;

    private readonly HesapServisi _hesaplar;
    private readonly IslemServisi _islemler;
    private readonly TimeProvider _saat;
    private readonly KartIzgarasi _kartlar = new(KartBoyu);
    private readonly SayfaSatiri _kartSatiri;
    private readonly Liste _hareketler = new() { Dock = DockStyle.Fill, BosMetin = "Bu hesapta henüz hareket yok." };
    private readonly Kart _hareketKarti = new("Son hareketler");
    private readonly AracSatiri _araclar;
    private int? _secili;

    public HesaplarSayfasi(VeriOlaylari olaylar, HesapServisi hesaplar, IslemServisi islemler, TimeProvider saat) : base(olaylar)
    {
        (_hesaplar, _islemler, _saat) = (hesaplar, islemler, saat);
        Ust.Goster("Hesaplar");
        Ust.Ekle(
            Dugmeler.Yan("Hesaplar arası aktar", "arrow-left-right", (_, _) => Git(typeof(IslemlerSayfasi), "transfer")),
            Dugmeler.Ana("Hesap ekle", "plus", (_, _) => HesapEkle()));
        _hareketKarti.Controls.Add(_hareketler);
        _araclar = new AracSatiri([
            Dugmeler.Yan("Bütün hareketleri", "arrow-left-right", (_, _) => Git(typeof(IslemlerSayfasi), $"hesap:{_secili}")),
            Dugmeler.Yan("Düzenle", "pencil", (_, _) => Duzenle()),
            Dugmeler.Tehlikeli("Kaldır", "trash-2", (_, _) => Kaldir())]);

        Sayfa.Satir(62, Ust);
        _kartSatiri = Sayfa.Satir(KartBoyu * 2 + SayfaAlani.Ara, _kartlar);
        Sayfa.Satir(40, _araclar);
        Sayfa.DolanSatir(330, _hareketKarti);
        _kartlar.Resize += (_, _) => YuksekligiAyarla();
    }

    protected override async Task YukleAsync()
    {
        var hesaplar = await _hesaplar.ListeleAsync();
        if (hesaplar.All(h => h.Hesap.Id != _secili)) _secili = hesaplar.FirstOrDefault()?.Hesap.Id;
        var net = HesapServisi.Topla(hesaplar);
        Ust.Goster("Hesaplar", hesaplar.Count == 0 ? "Başlamak için bir hesap ekle."
            : $"Varlıkların {Bicim.TlKisa(net.Varliklar)}{(net.Borclar > 0 ? $", kart borcun {Bicim.TlKisa(net.Borclar)}" : "")}. Net {Bicim.TlKisa(net.Net)}.");

        _kartlar.Doldur([
            .. hesaplar.Select(h =>
            {
                var kart = new HesapKarti(h, _saat.Bugun()) { Secili = h.Hesap.Id == _secili };
                kart.Secildi += (_, _) => Sec(h.Hesap.Id);
                return kart;
            }),
            new EkleKarti("Hesap ekle", "Banka, kart ya da nakit", HesapEkle)]);
        YuksekligiAyarla();
        await HareketleriYukleAsync();
    }

    private async Task HareketleriYukleAsync()
    {
        _araclar.Enabled = _secili is not null;
        if (_secili is not { } id)
        {
            _hareketler.Goster([]);
            return;
        }
        var ad = _kartlar.Controls.OfType<HesapKarti>().First(k => k.Hesap.Id == id).Hesap.Ad;
        var satirlar = await _islemler.ListeleAsync(new IslemFiltresi(HesapId: id));
        _hareketKarti.Baslik = $"{ad}, son hareketler";
        _hareketKarti.Not = $"{satirlar.Count} kayıt";
        _hareketler.Goster([.. satirlar.Take(8).Select(s =>
        {
            // Transferin karşı tarafıysa hesaba giren tutar gösterilir.
            var tutar = s.Tur == IslemTuru.Transfer && s.KarsiHesapId == id ? s.KarsiTutar ?? 0 : s.Tutar;
            return new ListeSatiri(s.Aciklama, $"{Bicim.GunAy(s.Tarih)} · {s.Kategori}", Bicim.Para(tutar, s.ParaBirimi),
                tutar > 0 ? Tema.Renkler.Iyi : null, SagRenk: tutar > 0 ? Tema.Renkler.Iyi : Tema.Renkler.Metin);
        })]);
    }

    private void Sec(int id)
    {
        _secili = id;
        foreach (var kart in _kartlar.Controls.OfType<HesapKarti>()) kart.Secili = kart.Hesap.Id == id;
        Guvenli.Calistir(this, HareketleriYukleAsync);
    }

    private void HesapEkle() => FormAc("Hesap ekle", new HesapFormu(_hesaplar), "Hesap eklendi");

    private void Duzenle()
    {
        if (_kartlar.Controls.OfType<HesapKarti>().FirstOrDefault(k => k.Secili) is { } kart) FormAc("Hesabı düzenle", new HesapFormu(_hesaplar, kart.Hesap));
    }

    private void Kaldir()
    {
        if (_kartlar.Controls.OfType<HesapKarti>().FirstOrDefault(k => k.Secili) is not { Hesap: var hesap }) return;
        if (!Guvenli.Onayla(this, $"\"{hesap.Ad}\" kaldırılsın mı?\nHareketi olan hesap silinmez, arşive alınır; geçmiş kayıtların korunur.", "Hesabı kaldır")) return;
        Degistir(() => _hesaplar.KaldirAsync(hesap.Id), "Hesap kaldırıldı");
    }

    private void YuksekligiAyarla()
    {
        if (Math.Abs(_kartSatiri.Yukseklik - _kartlar.GerekenYukseklik) < 0.5f) return;
        _kartSatiri.Yukseklik = _kartlar.GerekenYukseklik;
        Sayfa.Diz();
    }

    private sealed class HesapKarti : SecilenKart
    {
        private readonly HesapOzeti _ozet;
        private readonly string _altMetin;

        public HesapKarti(HesapOzeti ozet, DateOnly bugun)
        {
            _ozet = ozet;
            _altMetin = ozet.Hesap switch
            {
                KrediKarti k => $"{Bicim.Para(ozet.Kullanilabilir, k.ParaBirimi)} limit kaldı, kesim {Bicim.GunAy(k.SonrakiHesapKesimi(bugun))}",
                { ParaBirimi: not ParaBirimi.TRY } => ozet.TlKarsiligi is { } tl ? $"{Bicim.TlKisa(tl)} karşılığı" : "Kur bilgisi yok",
                BankaHesabi { Iban: { } iban } => $"TR… {iban[^4..]}",
                _ => "Kullanılabilir"
            };
            AccessibleName = $"{ozet.Hesap.Ad}, {ozet.Hesap.TurAdi}, {Bicim.Para(ozet.Bakiye, ozet.Hesap.ParaBirimi)}";
        }

        public Hesap Hesap => _ozet.Hesap;

        protected override void IcerigiCiz(Graphics g, RectangleF alan)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            var (x, en) = (22 * k, Width - 44 * k);
            // Banka kartlarındaki gibi çapraz bir ışık.
            using (var yol = Cizim.YuvarlakKose(new RectangleF(1, 1, Width - 2, Height - 2), 18 * k))
            using (var isik = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(Width * 0.3f, 0, Width * 0.35f, Height), Color.Transparent, Color.Transparent, 25f))
            {
                isik.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                {
                    Colors = [Color.FromArgb(0, p.Metin), Color.FromArgb(11, p.Metin), Color.FromArgb(0, p.Metin)],
                    Positions = [0, 0.5f, 1]
                };
                isik.WrapMode = System.Drawing.Drawing2D.WrapMode.TileFlipXY;
                g.SetClip(new RectangleF(Width * 0.3f, 1, Width * 0.35f, Height - 2));
                g.FillPath(isik, yol);
                g.ResetClip();
            }
            Cizim.Metin(g, Hesap.TurAdi, YaziTipi.Metin(13 * k), p.SolukMetin, new RectangleF(x, 18 * k, en - 30 * k, 20 * k));
            Cizim.Simge(g, Hesap switch { KrediKarti => "credit-card", NakitHesap => "wallet", _ => "landmark" }, p.SolukMetin, Width - 40 * k, 20 * k, 17 * k);
            Cizim.Metin(g, Hesap.Ad, YaziTipi.Baslik(17 * k), p.Metin, new RectangleF(x, 39 * k, en, 26 * k));
            Cizim.Metin(g, Bicim.Para(_ozet.Bakiye, Hesap.ParaBirimi), YaziTipi.Baslik(29 * k), p.Metin, new RectangleF(x - 1 * k, Height - 78 * k, en, 38 * k));
            Cizim.Metin(g, _altMetin, YaziTipi.Metin(12.5f * k), p.SolukMetin, new RectangleF(x, Height - 39 * k, en, 20 * k));
        }
    }
}
