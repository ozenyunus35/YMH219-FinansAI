#!/bin/bash
# FinansAI.app açılınca çalışır. İlk açılışta programın Mac'teki klasörünü bir kez hazırlar, sonra programı açar.
kaynak=$(cd "$(dirname "$0")/../Resources" && pwd)
wine="$kaynak/wine/bin/wine"
veri="$HOME/Library/Application Support/FinansAI"
export WINELOADER="$kaynak/wine/bin/FinansAI" WINEPREFIX="$veri/windows" WINEDEBUG=-all LANG=tr_TR.UTF-8 WINEDLLOVERRIDES="mshtml="
mkdir -p "$veri"

if [ ! -f "$veri/hazir-1" ]; then
    osascript -e 'display notification "İlk açılış hazırlanıyor, bir dakika kadar sürebilir." with title "FinansAI"' 2>/dev/null
    WINEDLLOVERRIDES="mscoree,mshtml=" "$wine" wineboot -i
    "$wine" winecfg -v win11
    # Retina ekranda yazılar net dursun.
    "$wine" reg add 'HKCU\Software\Wine\Mac Driver' /v RetinaMode /d Y /f
    "$wine" reg add 'HKCU\Control Panel\Desktop' /v LogPixels /t REG_DWORD /d 192 /f
    # Wine bu Windows parçasını yarım sunar; hiç yokmuş gibi davranınca veritabanı bileşeni sorunsuz açılır.
    "$wine" reg delete 'HKLM\Software\Microsoft\WindowsRuntime\ActivatableClassId\Windows.Storage.ApplicationData' /f
    cp "$kaynak"/yazilar/*.ttf "$WINEPREFIX/drive_c/windows/Fonts/"
    "$wine" reg add 'HKCU\Software\Wine\WineDbg' /v ShowCrashDialog /t REG_DWORD /d 0 /f
    [ -f "$WINEPREFIX/system.reg" ] && touch "$veri/hazir-1"
fi >"$veri/hazirlik.log" 2>&1

# Mac'in belleği doluyken de hızlı kalsın: önceden derlenmiş kod yeniden derlenmez, boşalan çizim belleği hemen geri verilir
# ve pencere arkadayken macOS programı uyutmaz. İlk ikisi bellek kullanımını üçte bir azaltır.
export DOTNET_TieredCompilation=0 MallocSpaceEfficient=1
defaults write tr.finansai.mac NSAppSleepDisabled -bool YES

# Fiş fotoğrafındaki yazıyı macOS'un kendi yazı tanıması okur; dosya seçme penceresi de macOS'unkidir.
export FINANSAI_FIS_OKU="$kaynak/fis-oku" FINANSAI_DOSYA="$kaynak/dosya-sec" FINANSAI_GECICI="${TMPDIR:-/tmp}"
# Ekrana her karede yalnızca değişen parçayı verir, başlık çubuğunu programın rengine boyar (bkz. mac-ekran.m).
export DYLD_INSERT_LIBRARIES="$kaynak/mac-yukle.dylib"
exec -a wine "$WINELOADER" "$kaynak/program/FinansAI.exe" >"$veri/son-calisma.log" 2>&1
