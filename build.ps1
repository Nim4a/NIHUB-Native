$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$out = Join-Path $PSScriptRoot 'target'
New-Item -ItemType Directory -Force -Path $out | Out-Null
New-Item -ItemType Directory -Force -Path "$out\fonts" | Out-Null
Copy-Item "$PSScriptRoot\assets\fonts\*.ttf" "$out\fonts" -Force
Copy-Item "$PSScriptRoot\assets\hub.ico" "$out\hub.ico" -Force
if (Test-Path "$PSScriptRoot\assets\hub.png") {
    Copy-Item "$PSScriptRoot\assets\hub.png" "$out\hub.png" -Force
}
Copy-Item "$PSScriptRoot\lib\*.dll" $out -Force
if (Test-Path "$PSScriptRoot\assets\gadgets") {
    $dstGadgets = Join-Path $out 'assets\gadgets'
    if (!(Test-Path $dstGadgets)) { New-Item -ItemType Directory -Force -Path $dstGadgets | Out-Null }
    Copy-Item "$PSScriptRoot\assets\gadgets\*" $dstGadgets -Recurse -Force
}
$refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { '/reference:' + $framework + '\WPF\' + $_ + '.dll' }
$refs += @(
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Xaml.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Runtime.Serialization.dll',
    '/reference:System.Xml.dll',
    ('/reference:' + $PSScriptRoot + '\lib\LibreHardwareMonitorLib.dll'),
    ('/reference:' + $PSScriptRoot + '\lib\HidSharp.dll')
)
$src = @(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
if (!$src.Count) { throw 'Native source not present in src/' }
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:4 "/win32icon:$PSScriptRoot\assets\hub.ico" "/out:$out\NiHUB.Native.exe" @refs @src
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Get-Item "$out\NiHUB.Native.exe" | Select-Object FullName,Length,LastWriteTime
