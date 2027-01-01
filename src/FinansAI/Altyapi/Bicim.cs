using System.Globalization;
using FinansAI.Core.Varliklar;

namespace FinansAI.Altyapi;

/// <summary>Para ve tarihlerin ekranda tek tip görünmesini sağlar.</summary>
public static class Bicim
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Tl(decimal tutar) => Sayi(tutar, 2) + " TL";

    /// <summary>Büyük göstergelerde kuruşsuz yazım.</summary>
    public static string TlKisa(decimal tutar) => Sayi(tutar, 0) + " TL";

    /// <summary>Listelerde: kuruş yoksa yazılmaz, varsa saklanmaz.</summary>
    public static string ParaSade(decimal tutar, ParaBirimi birim = ParaBirimi.TRY) => birim == ParaBirimi.TRY && tutar == Math.Truncate(tutar) ? TlKisa(tutar) : Para(tutar, birim);

    /// <summary>Eksi işareti rakamla aynı genişlikte durur; satırlar hizalı kalır.</summary>
    public static string Sayi(decimal tutar, int hane) => (tutar < 0 ? "−" : "") + Math.Abs(tutar).ToString("N" + hane, Tr);

    public static string Para(decimal tutar, ParaBirimi birim) => birim switch
    {
        ParaBirimi.TRY => Tl(tutar),
        ParaBirimi.USD => Sayi(tutar, 2) + " $",
        ParaBirimi.EUR => Sayi(tutar, 2) + " €",
        ParaBirimi.GBP => Sayi(tutar, 2) + " £",
        _ => Sayi(tutar, 2) + " gr altın"
    };

    public static string Tarih(DateOnly tarih) => tarih.ToString("d MMMM yyyy", Tr);
    public static string GunAy(DateOnly tarih) => tarih.ToString("d MMMM", Tr);
    public static string AyAdi(DateOnly tarih) => tarih.ToString("MMMM", Tr);
    public static string Ay(DateOnly tarih) => tarih.ToString("MMMM yyyy", Tr);

    public static DateOnly Gun(this DateTime tarih) => DateOnly.FromDateTime(tarih);
    public static DateTime Zaman(this DateOnly tarih) => tarih.ToDateTime(TimeOnly.MinValue);
}
