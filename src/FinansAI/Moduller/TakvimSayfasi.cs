using FinansAI.Altyapi;
using FinansAI.Bilesenler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Servisler;

namespace FinansAI.Moduller;

/// <summary>Hangi gün ne harcandığını ve hangi gün ne ödeneceğini gösteren ay takvimi.</summary>
public sealed class TakvimSayfasi : Modul
{
    private readonly TakvimServisi _servis;
    private readonly TimeProvider _saat;
    private readonly AyTakvimi _takvim = new() { Dock = DockStyle.Fill, Name = "ayTakvimi" };
    private readonly Kart _takvimKarti = new("Takvim");
    private readonly Liste _gun = new() { Dock = DockStyle.Fill, BosMetin = "Bu günde kayıt ya da bekleyen ödeme yok." };
    private readonly Kart _gunKarti = new("Gün");
    private IReadOnlyList<TakvimGunu> _gunler = [];
    private DateOnly _secili;

    public TakvimSayfasi(VeriOlaylari olaylar, TakvimServisi servis, TimeProvider saat) : base(olaylar)
    {
        (_servis, _saat) = (servis, saat);
        _secili = saat.Bugun();
        Ust.Ekle(
            Dugmeler.SimgeDugmesi("Önceki ay", "chevron-left", (_, _) => GuneGit(_secili.AyinIlkGunu().AddMonths(-1))),
            Dugmeler.Yan("Bugün", "calendar-days", (_, _) => GuneGit(_saat.Bugun())),
            Dugmeler.SimgeDugmesi("Sonraki ay", "chevron-right", (_, _) => GuneGit(_secili.AyinIlkGunu().AddMonths(1))),
            Dugmeler.Ana("Bu güne işlem ekle", "plus", (_, _) => Git(typeof(IslemlerSayfasi), $"yeni:{_secili:yyyy-MM-dd}")));
        _takvim.SecimDegisti += (_, _) => GuneGit(_takvim.Secili);
        _takvimKarti.Controls.Add(_takvim);
        _gunKarti.Controls.Add(_gun);

        Sayfa.Satir(62, Ust);
        Sayfa.DolanSatir(560, (_takvimKarti, 2.3f), (_gunKarti, 1f));
    }

    protected override async Task YukleAsync()
    {
        var (secili, bugun) = (_secili, _saat.Bugun());
        _gunler = await _servis.AyAsync(secili);
        var bekleyen = _gunler.SelectMany(g => g.Odemeler).Count(o => o.Tur != OdemeTuru.Alacak);
        var bosGun = _gunler.Count(g => g.Tarih < bugun && g.Gider == 0);
        var tutar = Bicim.TlKisa(_gunler.Sum(g => g.BekleyenGider));
        Ust.Goster("Takvim", secili.AyinIlkGunu() > bugun
            ? bekleyen == 0 ? "Bu ay için bekleyen ödeme yok." : $"Bu ay {bekleyen} ödeme seni bekliyor, toplam {tutar}."
            : (bosGun, bekleyen) switch
            {
                (0, 0) => "Bekleyen ödeme yok.",
                (0, _) => $"{bekleyen} ödeme bekliyor, toplam {tutar}.",
                (_, 0) => $"{bosGun} gün hiç harcama yapmadın.",
                _ => $"{bosGun} gün hiç harcama yapmadın, {bekleyen} ödeme bekliyor ({tutar})."
            });
        _takvimKarti.Baslik = Bicim.Ay(secili);
        var (gelir, gider) = (_gunler.Sum(g => g.Gelir), _gunler.Sum(g => g.Gider));
        _takvimKarti.Not = gelir + gider == 0 ? "" : $"Gelir {Bicim.TlKisa(gelir)}, gider {Bicim.TlKisa(gider)}";
        _takvim.Goster(_gunler, secili, bugun);
        GunuGoster();
    }

    protected override void RenkleriUygula() => GunuGoster();

    private void GuneGit(DateOnly gun)
    {
        _secili = gun;
        // Aynı ayın içindeyken veri zaten elde; yeniden sorgulamaya gerek yok.
        if (_gunler.Count == 0 || gun.AyinIlkGunu() != _gunler[0].Tarih)
        {
            Yenile();
            return;
        }
        _takvim.Goster(_gunler, gun, _saat.Bugun());
        GunuGoster();
    }

    private void GunuGoster()
    {
        if (_gunler.FirstOrDefault(g => g.Tarih == _secili) is not { } gun) return;
        var p = Tema.Renkler;
        var bugun = _saat.Bugun();
        _gunKarti.Baslik = gun.Tarih.ToString("d MMMM dddd", Bicim.Tr);
        _gunKarti.Not = gun.Gider > 0 ? Bicim.TlKisa(gun.Gider) : "";
        var satirlar = gun.Odemeler.Select(o => new ListeSatiri(o.Ad,
                o.Tur switch { OdemeTuru.Alacak => "Alacağın", OdemeTuru.Borc => "Taksit", _ => "Düzenli ödeme" } + (o.Tarih < bugun ? $", {Bicim.GunAy(o.Tarih)} günüydü" : ", bekliyor"),
                Bicim.Para(o.Tutar, o.Birim), o.Tur == OdemeTuru.Alacak ? p.Iyi : o.Tarih < bugun ? p.Hata : p.Uyari,
                () => Git(o.Tur == OdemeTuru.Duzenli ? typeof(DuzenliOdemelerSayfasi) : typeof(BorclarSayfasi), "")))
            .Concat(gun.Hareketler.OrderByDescending(h => h.Tl).Select(h => new ListeSatiri(h.Aciklama, h.Kategori,
                (h.Gelir ? "+" : "") + Bicim.Tl(h.Tl), h.Gelir ? p.Iyi : null, () => Git(typeof(IslemlerSayfasi), $"islem:{h.Id}"), h.Gelir ? p.Iyi : p.Metin)))
            .ToList();
        _gun.Goster(satirlar);
    }
}
