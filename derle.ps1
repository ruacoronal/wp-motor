# WP MOTOR'u Windows ile gelen C# derleyicisiyle derler; hiçbir şey indirmez.
#   .\derle.ps1         -> WP MOTOR.exe
#   .\derle.ps1 -Klasor <yer> -> programı başka yere derler (paketle.ps1 kullanır)
#   .\derle.ps1 -Paket <zip>  -> cikti\ içine kurulum programı; zip'i içinde taşır (paketle.ps1 kullanır)
#   .\derle.ps1 -Test   -> cikti\testler.exe (test.ps1 çağırır)
param([switch]$Test, [string]$Klasor = $PSScriptRoot, [string]$Paket)
$ErrorActionPreference = 'Stop'

$kok = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$fw\csc.exe")) { throw '.NET Framework 4.8 (64 bit) bulunamadı.' }

$net = @(
  'System.dll', 'System.Core.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'System.Device.dll', 'System.Drawing.dll', 'System.Management.dll'
  'System.Runtime.dll', 'System.Runtime.InteropServices.WindowsRuntime.dll', 'System.Runtime.WindowsRuntime.dll'
  'System.Web.Extensions.dll', 'System.Windows.Forms.dll', 'System.Xaml.dll'
  'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'WPF\WindowsBase.dll'
)
$winrt = 'Devices', 'Foundation', 'Graphics', 'Media', 'Storage'

$secenek = @(
  '/nologo', '/codepage:65001', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+'
  '/nowarn:0649,0169,0414'   # yalnızca Windows'un doldurduğu yapı alanları
  "/win32manifest:$kok\src\app.manifest"
  "/win32icon:$kok\src\wpmotor.ico"
  "/resource:$kok\src\pencere.xaml,pencere.xaml"
  "/resource:$kok\dil\en.json,en.json"
  "/resource:$kok\src\wpmotor.ico,wpmotor.ico"
  "/resource:$kok\docs\yapay-zeka-rehberi.md,rehber.tr.md"
  "/resource:$kok\docs\ai-scene-guide.md,rehber.en.md"
)
$secenek += $net | ForEach-Object { "/reference:$fw\$_" }
$secenek += $winrt | ForEach-Object { "/reference:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$kaynak = @(Get-ChildItem "$kok\src\*.cs" | ForEach-Object { $_.FullName })
$kurulum = @(Get-ChildItem "$kok\kurulum\*.cs" | ForEach-Object { $_.FullName })

if ($Test) {
  New-Item -ItemType Directory -Force "$kok\cikti" | Out-Null
  $cikti = "$kok\cikti\testler.exe"
  $secenek += '/target:exe', '/main:WpMotor.Testler'
  $secenek += "/resource:$kok\kurulum\kurulum.xaml,kurulum.xaml"
  $kaynak += $kurulum + @(Get-ChildItem "$kok\tests\*.cs" | ForEach-Object { $_.FullName })
} elseif ($Paket) {
  # Sürüm tek yerde, src\App.cs içinde durur.
  $surum = [regex]::Match([IO.File]::ReadAllText("$kok\src\App.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)').Groups[1].Value
  $bilgi = "$kok\cikti\Bilgi.cs"
  [IO.File]::WriteAllText($bilgi, "using System.Reflection;`n[assembly: AssemblyTitle(`"WP MOTOR Setup`")]`n[assembly: AssemblyProduct(`"WP MOTOR`")]`n[assembly: AssemblyVersion(`"$surum.0`")]`n[assembly: System.Runtime.Versioning.TargetFramework(`".NETFramework,Version=v4.8`")]`n")
  $cikti = "$kok\cikti\WP-MOTOR-Setup-$surum.exe"
  $secenek += '/target:winexe', '/main:WpMotor.Setup', "/resource:$kok\kurulum\kurulum.xaml,kurulum.xaml", "/resource:$Paket,paket.zip"
  $kaynak = $kurulum + $bilgi + @('Dil', 'Tema', 'Kayit' | ForEach-Object { "$kok\src\$_.cs" })
} else {
  $cikti = "$Klasor\WP MOTOR.exe"
  $secenek += '/target:winexe', '/main:WpMotor.App'
}

& "$fw\csc.exe" @secenek "/out:$cikti" @kaynak
if ($LASTEXITCODE) { throw 'Derleme başarısız.' }
"Hazır: $(Split-Path $cikti -Leaf) ($([math]::Round((Get-Item $cikti).Length / 1KB)) KB)"
