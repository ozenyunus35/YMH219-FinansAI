namespace FinansAI.Core.Ortak;

/// <summary>
/// Uygulamanın bilerek fırlattığı bütün hataların atası.
/// Mesajı kullanıcıya olduğu gibi gösterilebilir; teknik ayrıntı içermez.
/// </summary>
public abstract class FinansHatasi : Exception
{
    protected FinansHatasi(string mesaj, Exception? icHata = null) : base(mesaj, icHata) { }
}

/// <summary>Kullanıcının girdiği bir değer kurallara uymadığında fırlatılır.</summary>
public sealed class DogrulamaHatasi : FinansHatasi
{
    public DogrulamaHatasi(string alan, string mesaj) : base(mesaj) => Alan = alan;

    /// <summary>Hatalı alanın adı. Arayüz, uyarıyı doğru kutunun yanında göstermek için kullanır.</summary>
    public string Alan { get; }
}

/// <summary>İstenen kayıt yoksa ya da başka bir kullanıcıya aitse fırlatılır.</summary>
public sealed class KayitBulunamadiHatasi : FinansHatasi
{
    public KayitBulunamadiHatasi(string mesaj = "Kayıt bulunamadı. Silinmiş olabilir.") : base(mesaj) { }
}

/// <summary>Oturum olmadan ya da başkasının verisi üzerinde işlem yapılmak istendiğinde fırlatılır.</summary>
public sealed class YetkiHatasi : FinansHatasi
{
    public YetkiHatasi(string mesaj = "Bu işlem için yetkin yok.") : base(mesaj) { }
}

/// <summary>Veritabanı açılamadığında ya da şifreleme anahtarı okunamadığında fırlatılır.</summary>
public sealed class DepolamaHatasi : FinansHatasi
{
    public DepolamaHatasi(string mesaj, Exception? icHata = null) : base(mesaj, icHata) { }
}

/// <summary>Fiş fotoğrafı açılamadığında ya da bilgisayarda yazı tanıma bulunmadığında fırlatılır.</summary>
public sealed class FisOkumaHatasi : FinansHatasi
{
    public FisOkumaHatasi(string mesaj, Exception? icHata = null) : base(mesaj, icHata) { }
}
