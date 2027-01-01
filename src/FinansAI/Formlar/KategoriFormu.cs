using DevExpress.XtraEditors;
using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Servisler;
using FinansAI.Core.Varliklar;

namespace FinansAI.Formlar;

/// <summary>Kategori ekleme ve düzenleme.</summary>
public sealed class KategoriFormu : KayitFormu
{
    private readonly KategoriServisi _kategoriler;
    private readonly Kategori? _eski;
    private readonly Segment _tur;
    private readonly TextEdit _ad;
    private readonly LookUpEdit _ust;
    private readonly ColorPickEdit _renk;

    public KategoriFormu(KategoriServisi kategoriler, IReadOnlyList<Kategori> hepsi, Kategori? eski = null)
    {
        (_kategoriler, _eski) = (kategoriler, eski);
        _tur = SecimCubugu("tur", eski?.Tur == KategoriTuru.Gelir ? 1 : 0, "Gider", "Gelir");
        _ad = Metin("txtAd", "Ad", eski?.Ad, "Örneğin evcil hayvan", 50);
        _ust = Liste("lstUst", "Hangi kategorinin altında? (isteğe bağlı)", [], null, "Ana kategori olsun");
        _renk = Alan("renk", "Renk", new ColorPickEdit());
        _renk.Color = Cizim.Renk(eski?.Renk ?? "#6366F1");
        _renk.CustomDisplayText += (_, e) => e.DisplayText = "Değiştirmek için tıkla";
        Tamamla(eski is null ? "Kategoriyi ekle" : "Kaydet");
        if (eski is not null) foreach (var alan in new Control[] { _tur, _ust }) Goster(alan, false);
        _tur.SecimDegisti += (_, _) => UstleriDoldur();
        UstleriDoldur();

        void UstleriDoldur() => ListeyiDoldur(_ust, [.. hepsi.Where(k => k.UstKategoriId is null && (int)k.Tur == _tur.SeciliIndeks).Select(k => new ListeOgesi(k.Id, k.Ad))], null);
    }

    protected override Task KaydetAsync()
    {
        var renk = ColorTranslator.ToHtml(Color.FromArgb(_renk.Color.R, _renk.Color.G, _renk.Color.B));
        return _eski is null
            ? _kategoriler.EkleAsync(_ad.Text.Trim(), (KategoriTuru)_tur.SeciliIndeks, renk, "wallet", _ust.EditValue as int?)
            : _kategoriler.GuncelleAsync(_eski.Id, _ad.Text.Trim(), renk, _eski.Simge);
    }
}

/// <summary>Kuru elle girme (internet yokken ya da farklı bir kurla hesaplamak için).</summary>
public sealed class KurFormu : KayitFormu
{
    private readonly KurServisi _kurlar;
    private readonly ImageComboBoxEdit _birim;
    private readonly TextEdit _kur;

    public KurFormu(KurServisi kurlar)
    {
        _kurlar = kurlar;
        _birim = Secim("birim", "Para birimi", ParaBirimi.USD, ("Amerikan doları", ParaBirimi.USD), ("Avro", ParaBirimi.EUR), ("İngiliz sterlini", ParaBirimi.GBP), ("Gram altın", ParaBirimi.XAU));
        _kur = Tutar("txtKur", "Bir birimi kaç TL?");
        Tamamla("Kuru kaydet");
    }

    protected override Task KaydetAsync() => _kurlar.KaydetAsync((ParaBirimi)_birim.EditValue, TutarOku(_kur, "Kuru"));
}
