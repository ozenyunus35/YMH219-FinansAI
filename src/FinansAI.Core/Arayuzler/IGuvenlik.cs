namespace FinansAI.Core.Arayuzler;

public interface IParolaOzetleyici
{
    string Ozetle(string parola);

    /// <summary>Parola doğru mu; doğruysa özet güncel ayarlarla yenilenmeli mi?</summary>
    ParolaSonucu Dogrula(string parola, string ozet);
}

public enum ParolaSonucu
{
    Yanlis,
    Dogru,
    DogruAmaYenilenmeli
}

/// <summary>Bu bilgisayara özel ana anahtarı saklar. Veritabanı şifresi bundan türetilir.</summary>
public interface IAnahtarDeposu
{
    /// <summary>Anahtarı okur; yoksa rastgele üretip saklar.</summary>
    byte[] AnaAnahtar();
}

/// <summary>Güvenlik günlüğü satırlarını imzalar.</summary>
public interface IImzalayici
{
    string Imzala(string metin);
}
