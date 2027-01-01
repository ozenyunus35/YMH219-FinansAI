using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.YapayZeka.Asistan;

namespace FinansAI.Moduller;

/// <summary>Finans asistanıyla sohbet. Yanıtlar kullanıcının kendi kayıtlarından hesaplanır.</summary>
public sealed class AsistanSayfasi : Modul
{
    private static readonly string[] _sorular =
    [
        "Bu ay neden çok harcadım?", "Nasıl tasarruf edebilirim?", "Ay sonunda ne kadar harcarım?", "Yemeğe ne kadar gitti?",
        "Bütçelerim ne durumda?", "Yaklaşan ödemelerim neler?", "Kart borcum ne kadar?", "Param ay sonuna yeter mi?"
    ];

    private readonly AsistanServisi _asistan;
    private readonly SohbetAlani _sohbet = new() { Dock = DockStyle.Fill };
    private readonly SoruKutusu _soru = new("Sorunu yaz", yukseklik: 48);
    private readonly Kart _sohbetKarti = new("Finans asistanı") { Duz = true };
    private bool _mesgul;

    public AsistanSayfasi(VeriOlaylari olaylar, AsistanServisi asistan) : base(olaylar)
    {
        _asistan = asistan;
        _soru.Soruldu += (_, metin) => Sor(metin);
        _sohbetKarti.Controls.Add(_sohbet);

        var sorular = new Kart("Sorabileceklerin");
        var liste = new SoruListesi(_sorular, Sor) { Dock = DockStyle.Fill };
        var yeni = new HapDugme("Yeni sohbet", "plus", DugmeTuru.Yan, (_, _) => YeniSohbet()) { Dock = DockStyle.Bottom, Yukseklik = 40, Height = 40 };
        sorular.Controls.Add(liste);
        sorular.Controls.Add(yeni);

        Sayfa.DolanSatir(480, new Hucre(sorular, Genislik: 268), _sohbetKarti);
        Sayfa.Satir(48, new Hucre(new Bosluk(), Genislik: 268), _soru);
    }

    /// <summary>Başka bir sayfadan gelen istek, sorulacak sorunun kendisidir.</summary>
    public override void Istek(string ad) => Sor(ad);

    protected override async Task YukleAsync()
    {
        _sohbetKarti.Not = await _asistan.BulutAcikMiAsync() ? "Claude ile yanıtlıyor" : "Veriler bu bilgisayarda kalıyor";
        if (_sohbet.IletiSayisi == 0)
            _sohbet.Ekle("Merhaba. Harcamaların, bütçelerin ve hedeflerin hakkında soru sorabilirsin. Yanıtlarımı senin kayıtlarından hesaplarım.", false);
    }

    public override void OneGeldi() => _soru.Odaklan();

    private void Sor(string soru) => Guvenli.Calistir(this, async () =>
    {
        if (_mesgul)
        {
            // Önceki yanıt sürerken gelen soru kaybolmasın, kutuda beklesin.
            _soru.Metin = soru;
            return;
        }
        _mesgul = _soru.Mesgul = true;
        _sohbet.Ekle(soru, true);
        var bekleyen = _sohbet.Bekliyor();
        try
        {
            var yanit = await _asistan.SorAsync(soru);
            bekleyen.Dispose();
            _sohbet.Ekle(yanit.Metin, false, yanit.Not ?? "");
        }
        catch (FinansHatasi hata)
        {
            bekleyen.Dispose();
            _sohbet.Ekle(hata.Message, false);
        }
        finally
        {
            bekleyen.Dispose();
            _mesgul = false;
            if (!IsDisposed) _soru.Mesgul = false;
        }
    });

    private void YeniSohbet()
    {
        _asistan.Sifirla();
        _sohbet.Temizle();
        Yenile();
    }

    private sealed class Bosluk : CizimKontrolu
    {
        public Bosluk() => SetStyle(ControlStyles.Selectable, false);
        protected override void Ciz(Graphics g) { }
    }

    /// <summary>Tıklanınca sorulan hazır sorular.</summary>
    private sealed class SoruListesi : CizimKontrolu
    {
        private const float SatirBoyu = 42;

        private readonly string[] _sorular;
        private readonly Action<string> _sor;
        private int _secili = -1;

        public SoruListesi(string[] sorular, Action<string> sor)
        {
            (_sorular, _sor) = (sorular, sor);
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Hazır sorular";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var i = (int)(e.Y / (SatirBoyu * Olcek));
            i = i < _sorular.Length ? i : -1;
            if (i == _secili) return;
            _secili = i;
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { _secili = -1; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (_secili >= 0) _sor(_sorular[_secili]); }
        protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode is Keys.Up or Keys.Down)
            {
                _secili = Math.Clamp(_secili + (e.KeyCode == Keys.Up ? -1 : 1), 0, _sorular.Length - 1);
                Invalidate();
            }
            else if (e.KeyCode is Keys.Enter && _secili >= 0) _sor(_sorular[_secili]);
        }

        protected override void Ciz(Graphics g)
        {
            var (k, p) = (Olcek, Tema.Renkler);
            for (var i = 0; i < _sorular.Length; i++)
            {
                var r = new RectangleF(0, i * SatirBoyu * k, Width, (SatirBoyu - 3) * k);
                if (i == _secili) Cizim.Dolgu(g, r, 11 * k, p.SatirSecili);
                var ic = i == _secili ? 12 * k : 0;
                Cizim.Metin(g, _sorular[i], YaziTipi.Metin(14 * k), i == _secili ? p.Metin : p.SolukMetin, new RectangleF(ic, r.Y, Width - ic, r.Height));
            }
        }
    }
}
