using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using FinansAI.Core.Ortak;

namespace FinansAI.Core.Ekstre;

/// <summary>Excel (.xlsx) dosyasının ilk sayfası. Dosya aslında zip içinde XML'dir; Excel kurulu olması gerekmez.</summary>
public sealed class ExcelOkuyucu : EkstreOkuyucu
{
    /// <summary>Küçük bir zip'in açılınca belleği doldurmasını (zip bombası) engeller.</summary>
    private const long EnBuyukParca = 50_000_000;

    private static readonly XNamespace _x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public override IReadOnlyCollection<string> Uzantilar { get; } = [".xlsx"];

    protected override IEnumerable<string[]> HucreleriOku(Stream dosya)
    {
        try
        {
            using var zip = new ZipArchive(dosya, ZipArchiveMode.Read, leaveOpen: true);
            var sayfa = zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName, StringComparer.Ordinal).FirstOrDefault()
                ?? throw new DogrulamaHatasi("Dosya", "Excel dosyasında sayfa bulunamadı.");
            var metinler = zip.GetEntry("xl/sharedStrings.xml") is { } ortak
                ? XmlAc(ortak).Descendants(_x + "si").Select(si => string.Concat(si.Descendants(_x + "t").Select(t => t.Value))).ToArray()
                : [];
            var tarihBicimleri = TarihBicimleri(zip);
            return [.. XmlAc(sayfa).Descendants(_x + "row").Select(satir => SatiriOku(satir, metinler, tarihBicimleri))];
        }
        catch (Exception hata) when (hata is InvalidDataException or XmlException)
        {
            throw new DogrulamaHatasi("Dosya", "Excel dosyası açılamadı. Dosya bozuk ya da parola korumalı olabilir.");
        }
    }

    private static string[] SatiriOku(XElement satir, string[] metinler, HashSet<int> tarihBicimleri)
    {
        var hucreler = new List<string>();
        foreach (var c in satir.Elements(_x + "c"))
        {
            var sutun = SutunNo((string?)c.Attribute("r")) ?? hucreler.Count;
            if (sutun > 200) break;
            while (hucreler.Count < sutun) hucreler.Add("");
            hucreler.Add(Deger(c, metinler, tarihBicimleri));
        }
        return [.. hucreler];
    }

    private static string Deger(XElement c, string[] metinler, HashSet<int> tarihBicimleri)
    {
        var ham = (string?)c.Element(_x + "v") ?? "";
        switch ((string?)c.Attribute("t"))
        {
            case "s":
                return int.TryParse(ham, out var i) && i >= 0 && i < metinler.Length ? metinler[i] : "";
            case "inlineStr":
                return string.Concat(c.Descendants(_x + "t").Select(t => t.Value));
            case "str" or "b" or "e":
                return ham;
        }
        if (!double.TryParse(ham, NumberStyles.Float, CultureInfo.InvariantCulture, out var sayi)) return ham;
        // Excel tarihleri 1899'dan beri geçen gün sayısı olarak tutar; tarih olduğunu ancak hücre biçimi söyler.
        return tarihBicimleri.Contains((int?)c.Attribute("s") ?? 0) && sayi is > 36_000 and < 80_000
            ? DateTime.FromOADate(sayi).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            : sayi.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static HashSet<int> TarihBicimleri(ZipArchive zip)
    {
        if (zip.GetEntry("xl/styles.xml") is not { } dosya) return [];
        var stiller = XmlAc(dosya);
        var ozel = stiller.Descendants(_x + "numFmt")
            .Where(n => ((string?)n.Attribute("formatCode") ?? "").Contains("yy", StringComparison.OrdinalIgnoreCase))
            .Select(n => (int?)n.Attribute("numFmtId") ?? -1).ToHashSet();
        return stiller.Descendants(_x + "cellXfs").Elements(_x + "xf")
            .Select((xf, i) => (Bicim: (int?)xf.Attribute("numFmtId") ?? 0, i))
            .Where(b => b.Bicim is >= 14 and <= 22 || ozel.Contains(b.Bicim)).Select(b => b.i).ToHashSet();
    }

    private static int? SutunNo(string? adres)
    {
        if (string.IsNullOrEmpty(adres)) return null;
        var no = 0;
        foreach (var c in adres.TakeWhile(char.IsAsciiLetterUpper)) no = no * 26 + (c - 'A' + 1);
        return no == 0 ? null : no - 1;
    }

    private static XDocument XmlAc(ZipArchiveEntry parca)
    {
        if (parca.Length > EnBuyukParca) throw new DogrulamaHatasi("Dosya", "Excel dosyası çok büyük.");
        using var akis = parca.Open();
        // Dış varlık çözümü kapalı: dosya, bilgisayardaki başka dosyaları ya da interneti okutamaz (XXE).
        using var okuyucu = XmlReader.Create(akis, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(okuyucu);
    }
}
