# Graceful stop helper invoked by the NSIS installer/uninstaller before replacing files:
# 1) Sends --quit to any running NiHUB.Native instance so positions save and the tray icon cleans up.
# 2) Falls back to Stop-Process -Force if still running after 6 seconds.
# 3) Waits until the exe file handle is completely released before returning.
param([string]$Exe)
$ErrorActionPreference = 'SilentlyContinue'
function Hub { @(Get-Process -Name 'NiHUB.Native' -ErrorAction SilentlyContinue) }

if ((Hub).Count -gt 0) {
  if ($Exe -and (Test-Path -LiteralPath $Exe)) {
    try { Start-Process -FilePath $Exe -ArgumentList '--quit' -WindowStyle Hidden | Out-Null } catch {}
  }
  for ($i = 0; $i -lt 15 -and (Hub).Count -gt 0; $i++) { Start-Sleep -Milliseconds 400 }
  if ((Hub).Count -gt 0) {
    try { Stop-Process -Name 'NiHUB.Native' -Force -ErrorAction SilentlyContinue } catch {}
    for ($i = 0; $i -lt 25 -and (Hub).Count -gt 0; $i++) { Start-Sleep -Milliseconds 250 }
  }
}

if ($Exe -and (Test-Path -LiteralPath $Exe)) {
  for ($i = 0; $i -lt 30; $i++) {
    try {
      $fs = [System.IO.File]::Open($Exe, 'Open', 'ReadWrite', 'None')
      $fs.Close()
      break
    } catch { Start-Sleep -Milliseconds 250 }
  }
}
exit 0
