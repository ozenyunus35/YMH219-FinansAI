// Mac'te dosya açma ve kaydetme penceresini gösterir, seçilen yolu sonuç dosyasına yazar. Vazgeçilirse dosya boş kalır.
// kullanım: mac-dosya <sonuç dosyası> ac|kaydet <başlık> <önerilen ad> <uzantı>...   ya da   mac-dosya goster <pdf>
import AppKit
import UniformTypeIdentifiers

let girdi = CommandLine.arguments
if girdi.count == 3, girdi[1] == "goster" {
    NSWorkspace.shared.open(URL(fileURLWithPath: girdi[2]))
    RunLoop.main.run(until: Date(timeIntervalSinceNow: 1))
    exit(0)
}
guard girdi.count >= 6 else { exit(2) }
let (sonuc, islem, baslik, ad) = (girdi[1], girdi[2], girdi[3], girdi[4])
let turler = girdi.dropFirst(5).compactMap { UTType(filenameExtension: $0) }

let program = NSApplication.shared
program.setActivationPolicy(.accessory)
let pencere: NSSavePanel = islem == "ac" ? NSOpenPanel() : NSSavePanel()
pencere.message = baslik
pencere.allowedContentTypes = turler
pencere.level = .modalPanel
if islem == "kaydet" { pencere.nameFieldStringValue = ad }
program.activate(ignoringOtherApps: true)
let secildi = pencere.runModal() == .OK
// Program dosyanın belirmesini bekler; yarım yazılmış hali görünmesin diye tek seferde yerine konur.
try? (secildi ? pencere.url?.path ?? "" : "").write(toFile: sonuc, atomically: true, encoding: .utf8)
