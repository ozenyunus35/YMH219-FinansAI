#!/bin/bash
# FinansAI'ı Windows kurmadan Mac'te açan FinansAI.app paketini hazırlar.
# Program değişmez: Windows için derlenen dosyalar, Wine adlı açık kaynak uyumluluk katmanıyla çalışır.
#
# kullanım: kurulum/mac-paketle.sh <wine arşivi (.tar.xz)> <çıktı klasörü>
# Gereken: Apple Silicon ya da Intel Mac, Rosetta, Xcode komut satırı araçları, .NET 10 SDK, DevExpress lisansı.
set -euo pipefail

WINE_OZETI=b50dc50ec7f41d58b115a6b685d4d1315ba3c797bd3aa0f49213f2703cb82388   # wine-stable-11.0_1-macos-x64.tar.xz
arsiv=$1
cikti=$2
kok=$(cd "$(dirname "$0")/.." && pwd)
app="$cikti/FinansAI.app"
kaynak="$app/Contents/Resources"

[ "$(shasum -a 256 "$arsiv" | cut -d' ' -f1)" = "$WINE_OZETI" ] || { echo "Wine arşivi beklenen dosya değil."; exit 1; }
[ ! -e "$app" ] || { echo "$app zaten var. Önce onu taşı."; exit 1; }

mkdir -p "$app/Contents/MacOS" "$kaynak"
# ReadyToRun: kod önceden derlenir, program çevirmenle çalıştığı Mac'te daha çabuk açılır.
dotnet publish "$kok/src/FinansAI" -c Release -r win-x64 --self-contained -p:DebugType=none -p:PublishReadyToRun=true -o "$kaynak/program"
tar -xf "$arsiv" -C "$kaynak" --strip-components 3 "Wine Stable.app/Contents/Resources/wine"

cp "$kaynak/wine/bin/wine" "$kaynak/wine/bin/FinansAI"   # Dock'ta ve menü çubuğunda programın kendi adı görünsün
cp -R "$kok/src/FinansAI/Yazilar" "$kaynak/yazilar"
swiftc -O "$kok/kurulum/mac-fis-oku.swift" -o "$kaynak/fis-oku"
swiftc -O "$kok/kurulum/mac-dosya.swift" -o "$kaynak/dosya-sec"
# Görüntü parçası Wine gibi x86_64'tür. Yükleyicisi, programın açtığı Mac yardımcılarına (fis-oku, dosya-sec) da girdiği için iki işlemciye de derlenir.
clang -arch x86_64 -O2 -fno-objc-arc -dynamiclib -mmacosx-version-min=12.0 -framework AppKit -framework IOSurface -framework QuartzCore -o "$kaynak/mac-ekran.dylib" "$kok/kurulum/mac-ekran.m"
clang -arch x86_64 -arch arm64 -O2 -dynamiclib -mmacosx-version-min=12.0 -o "$kaynak/mac-yukle.dylib" "$kok/kurulum/mac-yukle.c"

simge=$(mktemp -d)/FinansAI.iconset
mkdir "$simge"
for boy in 16 32 128 256; do
    sips -s format png -z $boy $boy "$kok/src/FinansAI/Gorseller/finansai.ico" --out "$simge/icon_${boy}x${boy}.png" >/dev/null
done
iconutil -c icns "$simge" -o "$kaynak/FinansAI.icns"

surum=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$kok/Directory.Build.props")
cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
    <key>CFBundleName</key><string>FinansAI</string>
    <key>CFBundleIdentifier</key><string>tr.finansai.mac</string>
    <key>CFBundleExecutable</key><string>FinansAI</string>
    <key>CFBundleIconFile</key><string>FinansAI</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>$surum</string>
    <key>LSMinimumSystemVersion</key><string>12.0</string>
    <key>LSUIElement</key><true/>
</dict></plist>
PLIST

cp "$kok/kurulum/mac-ac.sh" "$app/Contents/MacOS/FinansAI"
chmod +x "$app/Contents/MacOS/FinansAI"
echo "Hazır: $app"
