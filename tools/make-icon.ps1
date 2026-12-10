param([string]$PreviewDir)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

$root = Split-Path $PSScriptRoot
$dict = [Windows.Markup.XamlReader]::Load([IO.File]::OpenRead("$root\src\PromptPad\Logo.xaml"))
$logo = $dict['Logo']

function Render([int]$size) {
	$visual = [Windows.Media.DrawingVisual]::new()
	$dc = $visual.RenderOpen()
	$dc.DrawImage($logo, [Windows.Rect]::new(0, 0, $size, $size))
	$dc.Close()
	$bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
	$bitmap.Render($visual)
	$encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
	$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
	$stream = [IO.MemoryStream]::new()
	$encoder.Save($stream)
	, $stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) { , (Render $s) }

$out = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
	$dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
	$w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
	$w.Write([uint16]1); $w.Write([uint16]32)
	$w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
	$offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
$w.Flush()
[IO.File]::WriteAllBytes("$root\src\PromptPad\PromptPad.ico", $out.ToArray())

$assets = New-Item -ItemType Directory -Path "$root\packaging\Assets" -Force
[IO.File]::WriteAllBytes("$assets\StoreLogo.png", (Render 50))
[IO.File]::WriteAllBytes("$assets\Square44x44Logo.png", (Render 44))
[IO.File]::WriteAllBytes("$assets\Square150x150Logo.png", (Render 150))

if ($PreviewDir) {
	for ($i = 0; $i -lt $sizes.Count; $i++) { [IO.File]::WriteAllBytes((Join-Path $PreviewDir "icon-$($sizes[$i]).png"), $images[$i]) }
}
