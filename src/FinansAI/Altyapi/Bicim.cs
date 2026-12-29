using System.Globalization;
using FinansAI.Core.Varliklar;

namespace FinansAI.Altyapi;

/// <summary>Para ve tarihlerin ekranda tek tip görünmesini sağlar.</summary>
public static class Bicim
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Tl(decimal tutar) => "₺" + tutar.ToString("N2", Tr);

    /// <summary>Büyük göstergelerde kuruşsuz yazım.</summary>
    public static string TlKisa(decimal tutar) => (tutar < 0 ? "-₺" : "₺") + Math.Abs(tutar).ToString("N0", Tr);

    public static string Para(decimal tutar, ParaBirimi birim) => birim switch
    {
        ParaBirimi.TRY => Tl(tutar),
        ParaBirimi.USD => "$" + tutar.ToString("N2", Tr),
        ParaBirimi.EUR => "€" + tutar.ToString("N2", Tr),
        ParaBirimi.GBP => "£" + tutar.ToString("N2", Tr),
        _ => tutar.ToString("N2", Tr) + " gr altın"
    };

    public static string Tarih(DateOnly tarih) => tarih.ToString("d MMMM yyyy", Tr);
    public static string GunAy(DateOnly tarih) => tarih.ToString("d MMM", Tr);
    public static string Ay(DateOnly tarih) => tarih.ToString("MMMM yyyy", Tr);

    public static DateOnly Gun(this DateTime tarih) => DateOnly.FromDateTime(tarih);
    public static DateTime Zaman(this DateOnly tarih) => tarih.ToDateTime(TimeOnly.MinValue);
}
