using DevExpress.XtraCharts;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Formlar;
using FinansAI.YapayZeka;

namespace FinansAI.Moduller;

/// <summary>Paranın önümüzdeki haftalarda yetip yetmeyeceği ve düşünülen bir harcamanın buna etkisi.</summary>
public sealed class NakitAkisiSayfasi : Modul
{
    private static readonly int[] _gunler = [30, 60, 90];

    private readonly NakitAkisiTahmincisi _tahminci;
    private readonly TimeProvider _saat;
    private readonly Segment _sure = new("30 gün", "60 gün", "90 gün") { SeciliIndeks = 1, AccessibleName = "Kaç gün ileriye bakılsın?" };
    private readonly HapDugme _dene;
    private readonly OlcuKarti _elde = new("Şu an elinde");
    private readonly OlcuKarti _dar = new("En dar günün");
    private readonly OlcuKarti _gunluk = new("Günlük harcaman");
    private readonly OlcuKarti _son = new("Dönem sonunda");
    private readonly ChartControl _grafik = Grafikler.Olustur("grafikNakitAkisi");
    private readonly GrafikKarti _grafikKarti = new();
    private readonly Liste _olaylar = new() { Dock = DockStyle.Fill, BosMetin = "Bu sürede bekleyen bir ödeme ya da gelir yok." };
    private readonly Kart _olayKarti = new("Beklenen hareketler");
    private NakitAkisi? _akis;
    private DenemeHarcama? _deneme;

    public NakitAkisiSayfasi(VeriOlaylari olaylar, NakitAkisiTahmincisi tahminci, TimeProvider saat) : base(olaylar)
    {
        (_tahminci, _saat) = (tahminci, saat);
        _dene = new HapDugme("Bir harcamayı dene", "wallet", DugmeTuru.Ana, (_, _) => DeneyiAcKapat()) { Name = "btnDene" };
        Ust.Ekle(_sure, _dene);
        _sure.SecimDegisti += (_, _) => Yenile();
        _grafikKarti.Controls.Add(_grafik);
        _grafik.CrosshairOptions.GroupHeaderPattern = "{A:d MMMM dddd}";
        _olayKarti.Controls.Add(_olaylar);

        Sayfa.Satir(62, Ust);
        Sayfa.Satir(OlcuKarti.Boy, _elde, _dar, _gunluk, _son);
        Sayfa.DolanSatir(440, (_grafikKarti, 2.1f), (_olayKarti, 1f));
    }

    protected override async Task YukleAsync()
    {
        _akis = await _tahminci.HesaplaAsync(_gunler[_sure.SeciliIndeks]);
        Goster();
    }

    protected override void RenkleriUygula() => Goster();

    /// <summary>Düşünülen harcamayı akışa ekleyip gösterir. Hiçbir kayıt oluşturmaz.</summary>
    public void Dene(DenemeHarcama? deneme)
    {
        _deneme = deneme;
        Goster();
    }

    private void DeneyiAcKapat()
    {
        if (_deneme is not null)
        {
            Dene(null);
            return;
        }
        using var pencere = new KayitPenceresi("Bir harcamayı dene", new DenemeFormu(_saat.Bugun(), Dene));
        pencere.ShowDialog(FindForm());
    }

    private void Goster()
    {
        if (_akis is not { } asil) return;
        var p = Tema.Renkler;
        var akis = _deneme is null ? asil : asil.Dene(_deneme);
        var gun = akis.Gunler.Count - 1;
        Ust.Goster("Nakit akışı", akis.Yorum(_deneme is not null));
        _dene.Text = _deneme is null ? "Bir harcamayı dene" : "Denemeyi kaldır";
        _dene.Simge = _deneme is null ? "wallet" : "x";
        Ust.PerformLayout();

        _elde.Goster(Bicim.TlKisa(akis.Baslangic), "TL hesapların, kart borcun düşülmüş");
        _dar.Goster(Bicim.TlKisa(akis.EnDarGun.Bakiye), Bicim.Tarih(akis.EnDarGun.Tarih), akis.EnDarGun.Bakiye < 0 ? p.Hata : null);
        _gunluk.Goster(Bicim.TlKisa(akis.GunlukHarcama), "faturalar ve kira dışında, ortalama");
        _son.Goster(Bicim.TlKisa(akis.Son), $"{gun} gün sonra, {Bicim.GunAy(akis.Gunler[^1].Tarih)}", akis.Son < 0 ? p.Hata : null);

        _grafikKarti.Deneme = _deneme?.Ad;
        Grafikler.Akis(_grafik, Noktalar(asil), _deneme is null ? null : Noktalar(akis));
        _olayKarti.Not = akis.Olaylar.Count == 0 ? "" : $"{akis.Olaylar.Count} hareket";
        _olaylar.Goster([.. akis.Olaylar.Select(o => new ListeSatiri(o.Ad, Bicim.GunAy(o.Tarih) + (o.Tahmin ? ", geçmişe göre" : o.Ad == _deneme?.Ad ? ", deneme" : ""),
            (o.Tl > 0 ? "+" : "") + Bicim.TlKisa(o.Tl), o.Tl > 0 ? p.Iyi : o.Ad == _deneme?.Ad ? p.Uyari : null, SagRenk: o.Tl > 0 ? p.Iyi : p.Metin))]);

        static List<(DateOnly, decimal)> Noktalar(NakitAkisi a) => [.. a.Gunler.Select(g => (g.Tarih, g.Bakiye))];
    }

    /// <summary>Deneme varken iki çizginin ne olduğunu başlığın karşısına yazar.</summary>
    private sealed class GrafikKarti : Kart
    {
        private string? _deneme;

        public GrafikKarti() : base("Gün gün kalacak para") => Duz = true;

        public string? Deneme
        {
            get => _deneme;
            set { _deneme = value; Invalidate(); }
        }

        protected override void IcerigiCiz(Graphics g, RectangleF alan)
        {
            if (_deneme is not null)
                OzetSayfasi.LejantCiz(g, Width - 20 * Olcek, 17 * Olcek, Olcek, (_deneme.Length > 24 ? _deneme[..23] + "…" : _deneme, Tema.Renkler.Uyari), ("Şimdiki gidiş", Tema.Renkler.VurguUst));
        }
    }
}
