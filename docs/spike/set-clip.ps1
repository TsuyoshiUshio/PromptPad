param([string]$Scenario)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$dir = Join-Path $PSScriptRoot 'payload'
New-Item -ItemType Directory -Force $dir | Out-Null
function New-Png($path, $color) {
  $b = New-Object System.Drawing.Bitmap 64, 48
  $g = [System.Drawing.Graphics]::FromImage($b); $g.Clear($color); $g.Dispose()
  $b.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
}
New-Png "$dir\shot1.png" ([System.Drawing.Color]::Red)
New-Png "$dir\shot2.png" ([System.Drawing.Color]::Blue)
Set-Content "$dir\notes.txt" "hello" -Encoding utf8
[IO.File]::WriteAllBytes("$dir\data.bin", [byte[]](1..200))

$text = "1行目: 日本語のプロンプト`r`n2行目: テスト"
$do = New-Object System.Windows.Forms.DataObject
function Add-Text { $do.SetData([System.Windows.Forms.DataFormats]::UnicodeText, $text) }
function Add-Image {
  $img = [System.Drawing.Image]::FromFile("$dir\shot1.png")
  $do.SetImage($img)
  $do.SetData('PNG', (New-Object IO.MemoryStream (,[IO.File]::ReadAllBytes("$dir\shot1.png"))))
}
function Add-Files([string[]]$names) {
  $sc = New-Object System.Collections.Specialized.StringCollection
  foreach ($n in $names) { [void]$sc.Add("$dir\$n") }
  $do.SetFileDropList($sc)
}
function Add-Privacy {
  $zero = New-Object IO.MemoryStream (,[byte[]](0,0,0,0))
  $do.SetData('ExcludeClipboardContentFromMonitorProcessing', (New-Object IO.MemoryStream (,[byte[]](0,0,0,0))))
  $do.SetData('CanIncludeInClipboardHistory', $zero)
  $do.SetData('CanUploadToCloudClipboard', (New-Object IO.MemoryStream (,[byte[]](0,0,0,0))))
}
switch ($Scenario) {
  'text'          { Add-Text }
  'image'         { Add-Image }
  'images'        { Add-Files @('shot1.png','shot2.png') }
  'files'         { Add-Files @('notes.txt','data.bin') }
  'text+image'    { Add-Text; Add-Image }
  'text+files'    { Add-Text; Add-Files @('shot1.png','notes.txt','data.bin') }
  'text+image+files' { Add-Text; Add-Image; Add-Files @('shot1.png','shot2.png','notes.txt') }
  'text+files+privacy' { Add-Text; Add-Files @('shot1.png','notes.txt'); Add-Privacy }
}
[System.Windows.Forms.Clipboard]::SetDataObject($do, $true)
