using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using FinansAI.Core.Arayuzler;
using FinansAI.Core.Ortak;
using FinansAI.Core.Varliklar;

namespace FinansAI.Veri;

/// <summary>Türkiye Cumhuriyet Merkez Bankası'nın herkese açık günlük kurları. Kullanıcı bilgisi gönderilmez.</summary>
public sealed class TcmbKurSaglayici(HttpClient istemci) : IKurSaglayici
{
    private static readonly Uri _adres = new("https://www.tcmb.gov.tr/kurlar/today.xml");

    public async Task<IReadOnlyDictionary<ParaBirimi, decimal>> GetirAsync(CancellationToken iptal = default)
    {
        try
        {
            await using var akis = await istemci.GetStreamAsync(_adres, iptal);
            return await CozAsync(akis, iptal);
        }
        catch (Exception hata) when (hata is HttpRequestException or XmlException or TaskCanceledException && !iptal.IsCancellationRequested)
        {
            throw new DepolamaHatasi("Merkez Bankası'na ulaşılamadı. Son bilinen kurlar kullanılıyor.", hata);
        }
    }

    public static async Task<IReadOnlyDictionary<ParaBirimi, decimal>> CozAsync(Stream akis, CancellationToken iptal = default)
    {
        using var okuyucu = XmlReader.Create(akis, new XmlReaderSettings { Async = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var belge = await XDocument.LoadAsync(okuyucu, LoadOptions.None, iptal);
        var sonuc = new Dictionary<ParaBirimi, decimal>();
        foreach (var kayit in belge.Descendants("Currency"))
            if (Enum.TryParse<ParaBirimi>((string?)kayit.Attribute("CurrencyCode"), out var birim) && birim != ParaBirimi.TRY &&
                Sayi(kayit.Element("ForexBuying")) is { } alis and > 0 && Sayi(kayit.Element("Unit")) is { } adet and > 0)
                sonuc[birim] = alis / adet;
        return sonuc;
    }

    private static decimal? Sayi(XElement? e) =>
        decimal.TryParse(e?.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
}
