namespace FinansAI.Core.Ortak;

public static class Zaman
{
    /// <summary>Bilgisayarın saat dilimine göre bugünün tarihi.</summary>
    public static DateOnly Bugun(this TimeProvider saat) => DateOnly.FromDateTime(saat.GetLocalNow().DateTime);

    public static DateOnly AyinIlkGunu(this DateOnly tarih) => new(tarih.Year, tarih.Month, 1);
    public static DateOnly AyinSonGunu(this DateOnly tarih) => new(tarih.Year, tarih.Month, DateTime.DaysInMonth(tarih.Year, tarih.Month));
}
