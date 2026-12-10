param(
	[Parameter(Mandatory)]
	[ValidatePattern('\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z')]
	[string]$Version,
	[string]$Exe = 'publish\PromptPad.exe',
	[string]$Out = 'artifacts'
)

$ErrorActionPreference = 'Stop'
$packageVersion = [version]"$Version.0"
if ($packageVersion.Major -eq 0 -or ($packageVersion.Major, $packageVersion.Minor, $packageVersion.Build | Where-Object { $_ -gt 65535 })) {
	throw 'MSIX version components must be 0 through 65535, with a nonzero major version.'
}
if (-not (Test-Path -LiteralPath $Exe -PathType Leaf)) {
	throw "Published EXE not found: $Exe. Run dotnet publish first."
}
$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
	Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (-not $makeappx) { throw 'makeappx.exe not found. Install the Windows SDK.' }

$packaging = Join-Path (Split-Path $PSScriptRoot) packaging
$layout = New-Item -ItemType Directory -Path (Join-Path $Out "msix-$([guid]::NewGuid())") -Force
try {
	[xml]$manifest = Get-Content -LiteralPath "$packaging\AppxManifest.xml" -Raw -Encoding utf8
	$manifest.Package.Identity.Version = $packageVersion.ToString()
	$manifest.Save((Join-Path $layout.FullName AppxManifest.xml))
	Copy-Item -LiteralPath $Exe -Destination "$layout\PromptPad.exe"
	Copy-Item -LiteralPath "$packaging\Assets" -Destination $layout.FullName -Recurse
	$package = Join-Path $layout.Parent.FullName "PromptPad-$Version-x64.msix"
	& $makeappx.FullName pack /d $layout.FullName /p $package /o
	if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed (exit code $LASTEXITCODE)." }
}
finally {
	Remove-Item -LiteralPath $layout.FullName -Recurse -Force
}
