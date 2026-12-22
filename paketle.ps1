# Yayın dosyalarını hazırlar: cikti\WP-MOTOR-Setup-<sürüm>.exe ve kurulumsuz cikti\WP-MOTOR-<sürüm>.zip
$ErrorActionPreference = 'Stop'
$kok = $PSScriptRoot
$klasor = "$kok\cikti\WP MOTOR"
if (Test-Path $klasor) { Remove-Item $klasor -Recurse -Force }
New-Item -ItemType Directory -Force "$klasor\docs" | Out-Null

# Doğrudan pakete derlenir: program açıkken kendi klasöründeki dosya kilitlidir.
& "$kok\derle.ps1" -Klasor $klasor
$surum = [Reflection.AssemblyName]::GetAssemblyName("$klasor\WP MOTOR.exe").Version.ToString(3)
$zip = "$kok\cikti\WP-MOTOR-$surum.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }

foreach ($d in 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'PRIVACY.md', 'README.md', 'README.tr.md', 'CONTRIBUTING.md') {
  Copy-Item "$kok\$d" $klasor
}
Copy-Item "$kok\docs\*" "$klasor\docs"
# Yalnızca depodaki sahneler girer; kullanıcının kendi sahneleri ve ayarları girmez.
New-Item -ItemType Directory -Force "$klasor\sahneler" | Out-Null
Copy-Item "$kok\sahneler\*.glsl" "$klasor\sahneler"
Compress-Archive $klasor $zip

# Kurulum programı belgelerin resimlerini taşımaz.
$paket = "$kok\cikti\paket.zip"
Compress-Archive "$klasor\WP MOTOR.exe", "$klasor\sahneler", "$klasor\LICENSE", "$klasor\THIRD-PARTY-NOTICES.md", "$klasor\PRIVACY.md" $paket -Force
& "$kok\derle.ps1" -Paket $paket
"Hazır: $(Split-Path $zip -Leaf) ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"
