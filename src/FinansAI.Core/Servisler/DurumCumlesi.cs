using System.Globalization;

namespace FinansAI.Core.Servisler;

/// <summary>Özet sayfasının en üstündeki cümle: rakamlara bakmadan ayın nasıl gittiğini anlatır.</summary>
public static class DurumCumlesi
{
    private static readonly CultureInfo _tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Yaz(AySonucu buAy, IEnumerable<Hareket> buAyinHareketleri)
    {
        if (buAy is { Gelir: 0, Gider: 0 }) return "Bu ay henüz kayıt yok. İlk işlemini ekleyerek başla.";
        if (buAy.Gider == 0) return $"Bu ay {Tl(buAy.Gelir)} gelir girdi, henüz harcama yok.";
        if (buAy.Gelir == 0) return $"Bu ay {Tl(buAy.Gider)} harcadın, henüz gelir kaydı yok.";

        var cumle = buAy.Net switch
        {
            < 0 => $"Bu ay gelirinden {Tl(-buAy.Net)} fazla harcadın.",
            0 => "Bu ay gelirin kadar harcadın.",
            _ => $"Bu ay gelirinden geriye {Tl(buAy.Net)} kaldı."
        };
        // Tek bir harcama toplamın dörtte birini geçiyorsa ayın sonucunu o belirlemiştir.
        var enBuyuk = buAyinHareketleri.Where(h => !h.Gelir).MaxBy(h => h.Tl);
        return enBuyuk is not null && enBuyuk.Tl >= buAy.Gider / 4
            ? $"{cumle} En büyük harcaman {Tl(enBuyuk.Tl)} ile {enBuyuk.Aciklama}."
            : cumle;
    }

    /// <summary>Günün saatine göre selam.</summary>
    public static string Selam(int saat) => saat switch
    {
        >= 5 and < 11 => "Günaydın",
        >= 11 and < 17 => "İyi günler",
        >= 17 and < 22 => "İyi akşamlar",
        _ => "İyi geceler"
    };

    private static string Tl(decimal tutar) => tutar.ToString("N0", _tr) + " TL";
}
