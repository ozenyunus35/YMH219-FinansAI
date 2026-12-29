namespace FinansAI.Core.Varliklar;

/// <summary>
/// Veritabanındaki her satırın ortak bilgileri. Zaman damgalarını veri katmanı doldurur,
/// bu yüzden dışarıdan değiştirilemezler.
/// </summary>
public abstract class TemelVarlik
{
    public int Id { get; private set; }
    public DateTime OlusturulmaUtc { get; private set; }
    public DateTime? GuncellenmeUtc { get; private set; }
}

/// <summary>
/// Bir kullanıcıya ait olan kayıtların atası. Veri katmanı bu sınıftan türeyen her tabloya
/// "yalnızca oturumdaki kullanıcının satırları" filtresini otomatik ekler.
/// </summary>
public abstract class KullaniciyaAitVarlik : TemelVarlik
{
    public int KullaniciId { get; private set; }
}
