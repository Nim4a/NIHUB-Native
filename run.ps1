$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'target\NiHUB.Native.exe'
if (!(Test-Path $exe)) {
    & "$PSScriptRoot\build.ps1"
}
Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe)
