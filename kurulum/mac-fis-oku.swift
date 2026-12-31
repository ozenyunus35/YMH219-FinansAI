// Fiş fotoğrafındaki yazıyı macOS'un kendi yazı tanımasıyla (Vision) okur. İnternet gerekmez.
// kullanım: fis-oku <fotoğraf> <sonuç dosyası>
// Sonuç: her satırda bir sözcük, "satır no, x, y, en, boy, yazı" sekmeyle ayrılmış.
import Foundation
import ImageIO
import Vision

guard CommandLine.arguments.count == 3 else { exit(1) }

/// Program sonucu dosyanın çıkmasından anlar; bu yüzden okunamayan fotoğrafta da boş bir dosya yazılır.
func bitir(_ satirlar: [String]) -> Never {
    try? satirlar.joined(separator: "\n").write(toFile: CommandLine.arguments[2], atomically: true, encoding: .utf8)
    exit(satirlar.isEmpty ? 2 : 0)
}

guard let kaynak = CGImageSourceCreateWithURL(URL(fileURLWithPath: CommandLine.arguments[1]) as CFURL, nil),
      let resim = CGImageSourceCreateImageAtIndex(kaynak, 0, nil) else { bitir([]) }

// Telefon fotoğrafı yan kaydedip yönünü ayrıca yazar.
let bilgi = CGImageSourceCopyPropertiesAtIndex(kaynak, 0, nil) as? [CFString: Any]
let yon = CGImagePropertyOrientation(rawValue: bilgi?[kCGImagePropertyOrientation] as? UInt32 ?? 1) ?? .up
let yan = [.left, .right, .leftMirrored, .rightMirrored].contains(yon)
let (en, boy) = yan ? (resim.height, resim.width) : (resim.width, resim.height)

let istek = VNRecognizeTextRequest()
istek.recognitionLevel = .accurate
istek.usesLanguageCorrection = false
if let diller = try? istek.supportedRecognitionLanguages(), diller.contains("tr-TR") { istek.recognitionLanguages = ["tr-TR", "en-US"] }
do { try VNImageRequestHandler(cgImage: resim, orientation: yon).perform([istek]) } catch { bitir([]) }

var satirlar: [String] = []
for (no, gozlem) in (istek.results ?? []).enumerated() {
    guard let aday = gozlem.topCandidates(1).first else { continue }
    let metin = aday.string
    var bas = metin.startIndex
    for parca in metin.split(separator: " ") {
        guard let aralik = metin.range(of: parca, range: bas..<metin.endIndex) else { continue }
        bas = aralik.upperBound
        let kutu = (try? aday.boundingBox(for: aralik))??.boundingBox ?? gozlem.boundingBox
        let (x, y) = (kutu.minX * Double(en), (1 - kutu.maxY) * Double(boy))
        satirlar.append([String(no), String(x), String(y), String(kutu.width * Double(en)), String(kutu.height * Double(boy)), String(parca)].joined(separator: "\t"))
    }
}
bitir(satirlar)
