using System.Text;

namespace FinansAI.Core.Ekstre;

/// <summary>Virgül, noktalı virgül ya da sekmeyle ayrılmış metin dosyaları.</summary>
public sealed class CsvOkuyucu : EkstreOkuyucu
{
    static CsvOkuyucu() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public override IReadOnlyCollection<string> Uzantilar { get; } = [".csv", ".txt"];

    protected override IEnumerable<string[]> HucreleriOku(Stream dosya)
    {
        var metin = MetneCevir(dosya);
        return Ayristir(metin, AyracBul(metin));
    }

    /// <summary>Dosya UTF-8 değilse eski Türkçe Windows kodlaması (1254) varsayılır.</summary>
    private static string MetneCevir(Stream dosya)
    {
        using var bellek = new MemoryStream();
        dosya.CopyTo(bellek);
        var baytlar = bellek.ToArray();
        // Excel'in "Unicode metin" çıktısı UTF-16'dır ve başında bunu söyleyen iki bayt taşır.
        if (baytlar is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(baytlar, 2, baytlar.Length - 2);
        if (baytlar is [0xFE, 0xFF, ..]) return Encoding.BigEndianUnicode.GetString(baytlar, 2, baytlar.Length - 2);
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(baytlar).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1254).GetString(baytlar);
        }
    }

    private static char AyracBul(string metin)
    {
        var ilkSatirlar = string.Join('\n', metin.Split('\n').Take(15));
        return new[] { ';', '\t', ',', '|' }.MaxBy(a => ilkSatirlar.Count(c => c == a) * (a == ',' ? 0.5 : 1));
    }

    /// <summary>Tırnak içindeki ayraç ve satır sonlarını metnin parçası sayar (RFC 4180).</summary>
    private static IEnumerable<string[]> Ayristir(string metin, char ayrac)
    {
        var satir = new List<string>();
        var hucre = new StringBuilder();
        var tirnakta = false;
        for (var i = 0; i < metin.Length; i++)
        {
            var c = metin[i];
            if (tirnakta)
            {
                if (c != '"') hucre.Append(c);
                else if (i + 1 < metin.Length && metin[i + 1] == '"') { hucre.Append('"'); i++; }
                else tirnakta = false;
            }
            else if (c == '"') tirnakta = true;
            else if (c == ayrac) HucreyiBitir();
            else if (c == '\n')
            {
                HucreyiBitir();
                yield return [.. satir];
                satir.Clear();
            }
            else if (c != '\r') hucre.Append(c);
        }
        if (hucre.Length == 0 && satir.Count == 0) yield break;
        HucreyiBitir();
        yield return [.. satir];

        void HucreyiBitir()
        {
            satir.Add(hucre.ToString());
            hucre.Clear();
        }
    }
}
