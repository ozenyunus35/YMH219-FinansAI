; FinansAI kurulum dosyası. GitHub Actions'taki "Kurulum" işi derler.
; Elle derlemek için: ISCC.exe /DKaynak=..\yayin /DMimari=x64 FinansAI.iss

#ifndef Kaynak
  #define Kaynak "..\yayin"
#endif
#ifndef Mimari
  #define Mimari "x64"
#endif
#define Surum GetVersionNumbersString(Kaynak + "\FinansAI.exe")

[Setup]
AppId={{6E1B7C55-3B0B-4F0A-9C0B-219215542001}
AppName=FinansAI
AppVersion={#Surum}
AppPublisher=Yunus Emre Özen
AppPublisherURL=https://github.com/ozenyunus35/YMH219-FinansAI
DefaultDirName={autopf}\FinansAI
DefaultGroupName=FinansAI
DisableProgramGroupPage=yes
; Yönetici izni gerekmez; uygulama yalnızca kuran kullanıcı için kurulur.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=cikti
OutputBaseFilename=FinansAI-Kurulum-{#Mimari}
SetupIconFile=..\src\FinansAI\Gorseller\finansai.ico
UninstallDisplayIcon={app}\FinansAI.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
#if Mimari == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.17763

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol koy"

[Files]
Source: "{#Kaynak}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\FinansAI"; Filename: "{app}\FinansAI.exe"
Name: "{autodesktop}\FinansAI"; Filename: "{app}\FinansAI.exe"; Tasks: masaustu

[Run]
Filename: "{app}\FinansAI.exe"; Description: "FinansAI'ı aç"; Flags: nowait postinstall skipifsilent
; Kullanıcının verileri kaldırma sırasında bilerek silinmez; %LOCALAPPDATA%\FinansAI klasöründe kalır.
