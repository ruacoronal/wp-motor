# Etiket (v1.2.3) ile src/App.cs içindeki sürüm aynı değilse hata verir. Yayın iş akışı bunu derlemeden önce çalıştırır.
param([Parameter(Mandatory)][string]$Etiket)
$ErrorActionPreference = 'Stop'
$kaynak = Get-Content "$PSScriptRoot\..\src\App.cs" -Raw -Encoding UTF8
if ($kaynak -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)\.\d+"\)') { throw 'src/App.cs içinde AssemblyVersion bulunamadı.' }
$surum = $Matches[1]
if ($Etiket -cne "v$surum") { throw "Etiket $Etiket, programın sürümü ise $surum. İkisini eşitle." }
"Etiket ve sürüm aynı: $surum"
