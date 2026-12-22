# Birim testlerini derleyip çalıştırır.
# -Sahneler: ayrıca her sahneyi WP MOTOR.exe ile ekran kartında çizer (önce derle.ps1; OpenGL 3.3 ister).
param([switch]$Sahneler)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\derle.ps1" -Test
& "$PSScriptRoot\cikti\testler.exe" $PSScriptRoot
if ($LASTEXITCODE) { throw 'Testler kaldı' }
if (-not $Sahneler) { return }
$kalan = 0
foreach ($s in Get-ChildItem "$PSScriptRoot\sahneler\*.glsl") {
  $o = & "$PSScriptRoot\WP MOTOR.exe" --shot $s.BaseName "$PSScriptRoot\cikti\$($s.BaseName).png" 640 360 2 20 | Out-String
  if ($LASTEXITCODE) { $kalan++; "KALDI   $($s.BaseName): $o" } else { "geçti   $($s.BaseName)" }
}
if ($kalan) { throw "$kalan sahne derlenmedi" }
