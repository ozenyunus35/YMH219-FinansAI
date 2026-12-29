using DevExpress.XtraEditors;
using FinansAI.Bilesenler;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Formlar;

/// <summary>Banka hesabı, kredi kartı ya da nakit ekleme ve düzenleme. Alanlar hesap türüne göre değişir.</summary>
public sealed class HesapFormu : KayitFormu
{
    private const int Banka = 0, Kart = 1, Nakit = 2;

    private readonly HesapServisi _hesaplar;
    private readonly Hesap? _eski;
    private readonly Segment _tur;
    private readonly TextEdit _ad;
    private readonly ImageComboBoxEdit _birim;
    private readonly TextEdit _bakiye;
    private readonly TextEdit _iban;
    private readonly TextEdit _ekLimit;
    private readonly TextEdit _limit;
    private readonly SpinEdit _kesim;
    private readonly SpinEdit _sonOdeme;

    public HesapFormu(HesapServisi hesaplar, Hesap? eski = null)
    {
        (_hesaplar, _eski) = (hesaplar, eski);
        var kart = eski as KrediKarti;
        var banka = eski as BankaHesabi;
        _tur = SecimCubugu("tur", eski switch { KrediKarti => Kart, NakitHesap => Nakit, _ => Banka }, "Banka hesabı", "Kredi kartı", "Nakit");
        _ad = Metin("txtAd", "Ad", eski?.Ad, "Örneğin maaş hesabı", 60);
        _birim = Secim("birim", "Para birimi", eski?.ParaBirimi ?? ParaBirimi.TRY,
            ("Türk lirası", ParaBirimi.TRY), ("Amerikan doları", ParaBirimi.USD), ("Avro", ParaBirimi.EUR), ("İngiliz sterlini", ParaBirimi.GBP), ("Gram altın", ParaBirimi.XAU));
        _bakiye = Tutar("txtBakiye", "Şu anki bakiye", 0);
        _iban = Metin("txtIban", "IBAN (isteğe bağlı)", banka?.Iban, "TR00 0000 0000 0000 0000 0000 00", 34);
        _ekLimit = Tutar("txtEkLimit", "Ek hesap limiti", banka?.EkHesapLimiti ?? 0);
        _limit = Tutar("txtLimit", "Kart limiti", kart?.Limit);
        _kesim = Sayi("kesim", "Hesap kesim günü", kart?.HesapKesimGunu ?? 1, 1, 31);
        _sonOdeme = Sayi("sonOdeme", "Son ödeme günü", kart?.SonOdemeGunu ?? 10, 1, 31);
        YanYana(_kesim, _sonOdeme);
        Tamamla(eski is null ? "Hesabı ekle" : "Kaydet");

        // Türü, para birimi ve açılış bakiyesi geçmiş kayıtları etkilediği için sonradan değiştirilemez.
        if (eski is not null) foreach (var alan in new Control[] { _tur, _birim, _bakiye }) Goster(alan, false);
        _tur.SecimDegisti += (_, _) => TureGoreDuzenle();
        TureGoreDuzenle();
    }

    protected override Task KaydetAsync()
    {
        var ad = _ad.Text.Trim();
        if (_eski is not null)
            return _hesaplar.GuncelleAsync(_eski.Id, h =>
            {
                h.Duzenle(ad, h.Renk);
                if (h is BankaHesabi b) b.BankaBilgileriniDegistir(_iban.Text, TutarOku(_ekLimit, "Ek hesap limitini"));
                if (h is KrediKarti k) k.KartBilgileriniDegistir(TutarOku(_limit, "Kart limitini"), (int)_kesim.Value, (int)_sonOdeme.Value);
            });

        var birim = (ParaBirimi)_birim.EditValue;
        return _hesaplar.EkleAsync(_tur.SeciliIndeks switch
        {
            Kart => new KrediKarti(ad, TutarOku(_limit, "Kart limitini"), (int)_kesim.Value, (int)_sonOdeme.Value, birim, TutarOku(_bakiye, "Güncel borcu")),
            Nakit => new NakitHesap(ad, birim, TutarOku(_bakiye, "Bakiyeyi")),
            _ => new BankaHesabi(ad, birim, TutarOku(_bakiye, "Bakiyeyi"), _iban.Text, TutarOku(_ekLimit, "Ek hesap limitini"))
        });
    }

    private void TureGoreDuzenle()
    {
        var tur = _tur.SeciliIndeks;
        Goster(_iban, tur == Banka);
        Goster(_ekLimit, tur == Banka);
        foreach (var alan in new Control[] { _limit, _kesim, _sonOdeme }) Goster(alan, tur == Kart);
        EtiketYaz(_bakiye, tur == Kart ? "Güncel borç" : "Şu anki bakiye");
        (FindForm() as KayitPenceresi)?.Boyutla();
    }
}
