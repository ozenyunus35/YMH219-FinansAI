using System.Collections.Concurrent;
using System.Text;

namespace FinansAI.YapayZeka.Kategori;

/// <summary>Banka açıklamalarını modelin karşılaştırabileceği sade biçime getirir.</summary>
public static class MetinTemizleyici
{
    /// <summary>Kategori hakkında bilgi vermeyen, neredeyse her satırda geçen sözcükler.</summary>
    private static readonly HashSet<string> _gurultu =
    [
        "pos", "sanal", "harcama", "harcamasi", "alisveris", "islem", "islemi", "tr", "tur", "ltd", "sti", "san", "tic", "as", "ve", "no", "ref",
        "istanbul", "ankara", "izmir", "elazig", "malatya", "bursa", "antalya", "kadikoy", "besiktas", "sisli", "merkez", "subesi", "sube", "avm", "magaza"
    ];

    /// <summary>Küçük harfe çevirir ve Türkçe harfleri sadeleştirir; rakam ve noktalama yerinde kalır.</summary>
    public static string HarfleriSadelestir(string metin) => string.Concat(metin.Select(c => c switch
    {
        'ı' or 'I' or 'İ' => 'i',
        'ş' or 'Ş' => 's',
        'ğ' or 'Ğ' => 'g',
        'ü' or 'Ü' => 'u',
        'ö' or 'Ö' => 'o',
        'ç' or 'Ç' => 'c',
        'â' or 'Â' => 'a',
        _ => char.ToLowerInvariant(c)
    }));

    /// <summary>Aynı açıklama binlerce kez temizleniyor (uyarı kuralları, tekrar bulma); sonuç saklanır. Şişmesin diye sınırlıdır.</summary>
    private static readonly ConcurrentDictionary<string, string> _onbellek = new();
    private const int EnCokOnbellek = 20_000;

    public static string Temizle(string metin)
    {
        if (_onbellek.TryGetValue(metin, out var bulunan)) return bulunan;
        var sonuc = TemizleHesapla(metin);
        if (_onbellek.Count >= EnCokOnbellek) _onbellek.Clear();
        _onbellek[metin] = sonuc;
        return sonuc;
    }

    /// <summary>Oturum kapanınca bellekte kullanıcının açıklamaları kalmasın diye çağrılır.</summary>
    public static void Unut() => _onbellek.Clear();

    private static string TemizleHesapla(string metin)
    {
        var sade = new StringBuilder(metin.Length);
        foreach (var c in metin)
            sade.Append(c switch
            {
                'ı' or 'I' or 'İ' => 'i',
                'ş' or 'Ş' => 's',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                'â' or 'Â' => 'a',
                _ when char.IsAsciiLetter(c) => char.ToLowerInvariant(c),
                // "a101" gibi adlar için rakam harfe bitişikse korunur; tek başına sayılar atılır.
                _ when char.IsAsciiDigit(c) && sade.Length > 0 && sade[^1] != ' ' => c,
                _ => ' '
            });

        var kelimeler = sade.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var anlamli = kelimeler.Where(k => k.Length > 1 && !_gurultu.Contains(k)).ToArray();
        return string.Join(' ', anlamli.Length > 0 ? anlamli : kelimeler);
    }
}
