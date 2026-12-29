# Kurulum sihirbazını gerçek pencerelerle baştan sona yürütür ve her adımın görüntüsünü alır (proje raporu için).
param([string]$Kurulum, [string]$Klasor = "kurulum-adimlari")

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Pencere {
  [StructLayout(LayoutKind.Sequential)] public struct Alan { public int Sol, Ust, Sag, Alt; }
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr p, int o, out Alan a, int b);
}
"@
New-Item -ItemType Directory -Force $Klasor | Out-Null

function Yakala([string]$ad) {
  $a = New-Object Pencere+Alan
  [Pencere]::DwmGetWindowAttribute([Pencere]::GetForegroundWindow(), 9, [ref]$a, 16) | Out-Null
  $resim = New-Object System.Drawing.Bitmap ($a.Sag - $a.Sol), ($a.Alt - $a.Ust)
  $g = [System.Drawing.Graphics]::FromImage($resim)
  $g.CopyFromScreen($a.Sol, $a.Ust, 0, 0, $resim.Size)
  $resim.Save((Join-Path (Resolve-Path $Klasor) "$ad.png"))
  $g.Dispose(); $resim.Dispose()
}
function Ilerle([int]$bekle = 2) { [System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep $bekle }

Start-Process $Kurulum -ArgumentList "/CURRENTUSER"
Start-Sleep 6
Yakala "1-klasor";  Ilerle
Yakala "2-kisayol"; Ilerle
Yakala "3-hazir";   Ilerle 3
Yakala "4-kuruluyor"
Start-Sleep 45
Yakala "5-bitti"
Get-Process | Where-Object { $_.MainWindowTitle -like "*FinansAI*" } | Stop-Process -Force -ErrorAction SilentlyContinue
