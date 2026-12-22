# Logoyu çizer: src\wpmotor.ico, docs\logo.png ve docs\yazi.png. Yalnızca logo değişince çalıştırılır.
# Fikir: kalın, köşeleri kesik blok harflerle WP MOTOR.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$kok = Split-Path $PSScriptRoot

function New-Color([int]$a, [string]$hex) { [Drawing.Color]::FromArgb($a, [Drawing.ColorTranslator]::FromHtml($hex)) }
function New-Point([float]$x, [float]$y) { [Drawing.PointF]::new($x, $y) }

function New-Gradient($p1, $p2, [string]$c1, [string]$c2) {
  $f = New-Object Drawing.Drawing2D.LinearGradientBrush $p1, $p2, (New-Color 255 $c1), (New-Color 255 $c2)
  $f.WrapMode = 'TileFlipXY'
  $f
}

# Köşeleri kesintisiz yuvarlanan kare (süper elips)
function New-Tile {
  $nokta = foreach ($i in 0..359) {
    $c = [Math]::Cos($i * [Math]::PI / 180); $s = [Math]::Sin($i * [Math]::PI / 180)
    New-Point (128 + 126 * [Math]::Sign($c) * [Math]::Pow([Math]::Abs($c), 0.42)) (128 + 126 * [Math]::Sign($s) * [Math]::Pow([Math]::Abs($s), 0.42))
  }
  $yol = New-Object Drawing.Drawing2D.GraphicsPath
  $yol.AddPolygon([Drawing.PointF[]]$nokta)
  $yol
}

# Harfler font değil, elde çizilmiş bloklardır: 100 birim yüksek, gövdeleri 32 birim kalın, köşeleri kesik.
# Her harf: genişlik, dış hat ve varsa iç boşluk.
$harfler = @{
  W = @(130, '0,0 33,0 42,54 53,12 77,12 88,54 97,0 130,0 112,100 76,100 65,60 54,100 18,100')
  P = @(84, '0,0 68,0 84,16 84,52 68,68 32,68 32,100 0,100', '32,26 47,26 52,31 52,38 47,43 32,43')
  M = @(114, '0,0 35,0 57,38 79,0 114,0 114,100 82,100 82,54 66,80 48,80 32,54 32,100 0,100')
  O = @(86, '16,0 70,0 86,16 86,84 70,100 16,100 0,84 0,16', '37,27 49,27 54,32 54,68 49,73 37,73 32,68 32,32')
  T = @(80, '0,0 80,0 80,30 56,30 56,100 24,100 24,30 0,30')
  R = @(88, '0,0 70,0 86,16 86,48 75,60 90,100 56,100 44,70 32,70 32,100 0,100', '32,26 48,26 53,31 53,39 48,44 32,44')
}

# Yazıyı verilen kutuya oturtur; hafif sağa yatık.
function New-Word([string]$yazi, [float]$x, [float]$y, [float]$en, [float]$boy, [float]$ara) {
  $yol = New-Object Drawing.Drawing2D.GraphicsPath
  $sol = 0
  foreach ($h in $yazi.ToCharArray()) {
    $harf = $harfler["$h"]
    foreach ($hat in $harf[1..($harf.Count - 1)]) {
      $yol.AddPolygon([Drawing.PointF[]]@(foreach ($n in $hat.Split(' ')) { $a = $n.Split(','); New-Point ($sol + [float]$a[0]) ([float]$a[1]) }))
    }
    $sol += $harf[0] + $ara
  }
  $yatik = New-Object Drawing.Drawing2D.Matrix 1, 0, -0.1, 1, 0, 0
  $yol.Transform($yatik)
  $k = $yol.GetBounds()
  $m = New-Object Drawing.Drawing2D.Matrix
  $m.Translate($x, $y); $m.Scale($en / $k.Width, $boy / $k.Height); $m.Translate(-$k.X, -$k.Y)
  $yol.Transform($m)
  $yol
}

# Harfin altındaki koyu kalınlık gövdeyi dolgun gösterir.
function Add-Word($g, $yol, [float]$derin, [string]$ust, [string]$alt, [string]$yan) {
  $k = $yol.GetBounds()
  if ($derin) {
    $firca = New-Object Drawing.SolidBrush (New-Color 255 $yan)
    foreach ($i in 1..([int]($derin * 2))) {
      $golge = $yol.Clone(); $m = New-Object Drawing.Drawing2D.Matrix; $m.Translate(0, $i / 2); $golge.Transform($m)
      $g.FillPath($firca, $golge)
    }
  }
  $g.FillPath((New-Gradient (New-Point 0 $k.Top) (New-Point 0 $k.Bottom) $ust $alt), $yol)
}

function New-Logo([int]$n) {
  # Büyük çizilip küçültülür: kenarlar küçük boylarda da yumuşak kalır.
  $kat = if ($n -gt 256) { 4 } else { 8 }
  $buyuk = New-Object Drawing.Bitmap ($n * $kat), ($n * $kat)
  $g = [Drawing.Graphics]::FromImage($buyuk)
  $g.SmoothingMode = 'AntiAlias'
  $g.ScaleTransform($n * $kat / 256, $n * $kat / 256)
  $g.FillPath((New-Gradient (New-Point 0 0) (New-Point 0 256) '#2A2D42' '#0C0D15'), (New-Tile))

  # Küçük boyda sığan kadarı yazılır: önce W, sonra WP, sonra adın tamamı.
  if ($n -le 24) { Add-Word $g (New-Word 'W' 22 52 212 152 0) 0 '#FFC24A' '#FF4D5E' '' }
  elseif ($n -lt 64) { Add-Word $g (New-Word 'WP' 20 66 216 122 7) 0 '#FFC24A' '#FF4D5E' '' }
  else {
    Add-Word $g (New-Word 'WP' 26 52 204 98 7) 7 '#FFC24A' '#FF4D5E' '#8E1D38'
    Add-Word $g (New-Word 'MOTOR' 26 169 204 40 7) 4 '#FFFFFF' '#D5DAEA' '#5A6078'
  }
  $g.Dispose()

  $b = New-Object Drawing.Bitmap $n, $n
  $g = [Drawing.Graphics]::FromImage($b)
  $g.InterpolationMode = 'HighQualityBicubic'
  $g.PixelOffsetMode = 'HighQuality'
  $g.DrawImage($buyuk, 0, 0, $n, $n)
  $g.Dispose()
  $buyuk.Dispose()
  $b
}

# Eski simge okuyucular küçük boylarda PNG açamaz; onlar sıkıştırılmamış yazılır.
function Write-Dib($b, $akis) {
  $n = $b.Width
  $y = New-Object IO.BinaryWriter $akis
  $y.Write([int]40); $y.Write([int]$n); $y.Write([int](2 * $n)); $y.Write([int16]1); $y.Write([int16]32)
  foreach ($i in 1..6) { $y.Write([int]0) }
  for ($s = $n - 1; $s -ge 0; $s--) { for ($x = 0; $x -lt $n; $x++) { $y.Write([int]$b.GetPixel($x, $s).ToArgb()) } }
  $maske = [int][Math]::Ceiling($n / 32) * 4 * $n
  $y.Write((New-Object byte[] $maske))
  $y.Flush()
}

New-Item -ItemType Directory -Force "$kok\docs" | Out-Null
$resimler = foreach ($n in 16, 20, 24, 32, 40, 48, 64, 256) {
  $b = New-Logo $n
  $m = New-Object IO.MemoryStream
  if ($n -ge 256) { $b.Save($m, [Drawing.Imaging.ImageFormat]::Png) } else { Write-Dib $b $m }
  , @($n, $m.ToArray())
}
(New-Logo 512).Save("$kok\docs\logo.png", [Drawing.Imaging.ImageFormat]::Png)

# README'nin başındaki yatay yazı; açık ve koyu sayfada okunur.
$b = New-Object Drawing.Bitmap 1500, 270
$g = [Drawing.Graphics]::FromImage($b)
$g.SmoothingMode = 'AntiAlias'
Add-Word $g (New-Word 'WP' 20 20 454 212 7) 16 '#FFC24A' '#FF4D5E' '#8E1D38'
Add-Word $g (New-Word 'MOTOR' 536 20 944 212 7) 16 '#FFC24A' '#FF4D5E' '#8E1D38'
$g.Dispose()
$b.Save("$kok\docs\yazi.png", [Drawing.Imaging.ImageFormat]::Png)

$o = New-Object IO.BinaryWriter ([IO.File]::Create("$kok\src\wpmotor.ico"))
$o.Write([int16]0); $o.Write([int16]1); $o.Write([int16]$resimler.Count)
$konum = 6 + 16 * $resimler.Count
foreach ($r in $resimler) {
  $o.Write([byte]($r[0] % 256)); $o.Write([byte]($r[0] % 256)); $o.Write([int16]0)
  $o.Write([int16]1); $o.Write([int16]32); $o.Write([int]$r[1].Length); $o.Write([int]$konum)
  $konum += $r[1].Length
}
foreach ($r in $resimler) { $o.Write([byte[]]$r[1]) }
$o.Close()
'Hazır: src\wpmotor.ico, docs\logo.png, docs\yazi.png'
