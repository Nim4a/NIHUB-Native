param(
    [string]$Version = "1.1.3"
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $PSScriptRoot 'stage'
$outDir = Join-Path $PSScriptRoot 'out'
$nsis = 'C:\Program Files (x86)\NSIS\makensis.exe'

if (-not (Test-Path -LiteralPath $nsis)) {
    throw "NSIS makensis.exe not found at $nsis"
}

Write-Host "==> Building fresh NiHUB.Native.exe..."
& (Join-Path $root 'build.ps1')

$exe = Join-Path $root 'target\NiHUB.Native.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Built exe missing at $exe"
}

Write-Host "==> Preparing clean staging directory (zero personal data)..."
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Copy-Item -LiteralPath $exe -Destination (Join-Path $stage 'NiHUB.Native.exe') -Force
Copy-Item -Path (Join-Path $root 'lib\*.dll') -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $root 'assets\hub.ico') -Destination (Join-Path $stage 'hub.ico') -Force
Copy-Item -LiteralPath (Join-Path $root 'assets\hub.png') -Destination (Join-Path $stage 'hub.png') -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $stage 'LICENSE') -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination (Join-Path $stage 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $root 'assets\fonts') -Destination (Join-Path $stage 'fonts') -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'assets') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'assets\gadgets') -Destination (Join-Path $stage 'assets\gadgets') -Recurse -Force

# Sanity guard: ensure zero personal data or QA screenshots leaked into stage
foreach ($forbidden in @('data', 'qa-latest')) {
    if (Test-Path -LiteralPath (Join-Path $stage $forbidden)) {
        throw "Forbidden directory present in stage: $forbidden"
    }
}

$setupPath = Join-Path $outDir ("NIHUB-Native-Setup-$Version.exe")
$zipPath   = Join-Path $outDir ("NIHUB-Native-Portable-$Version.zip")
if (Test-Path -LiteralPath $setupPath) { Remove-Item -LiteralPath $setupPath -Force }
if (Test-Path -LiteralPath $zipPath)   { Remove-Item -LiteralPath $zipPath -Force }

Write-Host "==> Compiling NSIS installer: $setupPath"
$nsiPath = Join-Path $PSScriptRoot 'NIHUB-Native.nsi'
& $nsis /V1 "/DVERSION=$Version" "/DSTAGE=$stage" "/DOUTDIR=$outDir" $nsiPath
if ($LASTEXITCODE -ne 0) {
    throw "makensis failed with exit code $LASTEXITCODE"
}

Write-Host "==> Packaging Portable ZIP: $zipPath"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$portableWrap = Join-Path $PSScriptRoot 'stage-portable'
if (Test-Path -LiteralPath $portableWrap) { Remove-Item -LiteralPath $portableWrap -Recurse -Force }
New-Item -ItemType Directory -Force -Path $portableWrap | Out-Null
$innerDir = Join-Path $portableWrap "NIHUB-Native-$Version"
Copy-Item -LiteralPath $stage -Destination $innerDir -Recurse -Force
[System.IO.Compression.ZipFile]::CreateFromDirectory($portableWrap, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item -LiteralPath $portableWrap -Recurse -Force

foreach ($artifact in @($setupPath, $zipPath)) {
    $fi = Get-Item -LiteralPath $artifact
    $hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("ARTIFACT: {0} | size={1} | sha256={2}" -f $fi.Name, $fi.Length, $hash)
}
