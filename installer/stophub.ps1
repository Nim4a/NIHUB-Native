# Graceful stop helper invoked by the NSIS installer/uninstaller before replacing files:
# 1) Sends --quit to any running NiHUB.Native instance so positions save and the tray icon cleans up.
# 2) Falls back to Stop-Process -Force, then taskkill, if still running.
# 3) Waits until the exe file handle is completely released before returning.
# Writes a short log to %TEMP%\nihub-stophub.log so a failed update on another machine can be diagnosed.
param([string]$Exe)
$ErrorActionPreference = 'SilentlyContinue'
function Hub { @(Get-Process -Name 'NiHUB.Native' -ErrorAction SilentlyContinue) }
function Log([string]$m) {
  try { Add-Content -LiteralPath (Join-Path $env:TEMP 'nihub-stophub.log') -Value ((Get-Date).ToString('HH:mm:ss') + ' ' + $m) } catch {}
}
Log ("start exe=" + $Exe + " running=" + (Hub).Count)
if ((Hub).Count -gt 0) {
  if ($Exe -and (Test-Path -LiteralPath $Exe)) {
    try { Start-Process -FilePath $Exe -ArgumentList '--quit' -WindowStyle Hidden | Out-Null } catch {}
  }
  for ($i = 0; $i -lt 20 -and (Hub).Count -gt 0; $i++) { Start-Sleep -Milliseconds 400 }
  if ((Hub).Count -gt 0) {
    Log ("still running, Stop-Process: " + (Hub).Count)
    try { Stop-Process -Name 'NiHUB.Native' -Force -ErrorAction SilentlyContinue } catch {}
    for ($i = 0; $i -lt 25 -and (Hub).Count -gt 0; $i++) { Start-Sleep -Milliseconds 250 }
  }
  if ((Hub).Count -gt 0) {
    Log "taskkill fallback"
    try { & taskkill.exe /F /IM NiHUB.Native.exe 2>$null | Out-Null } catch {}
    for ($i = 0; $i -lt 25 -and (Hub).Count -gt 0; $i++) { Start-Sleep -Milliseconds 250 }
  }
}
if ($Exe -and (Test-Path -LiteralPath $Exe)) {
  $ok = $false
  for ($i = 0; $i -lt 40; $i++) {
    try {
      $fs = [System.IO.File]::Open($Exe, 'Open', 'ReadWrite', 'None')
      $fs.Close(); $ok = $true; break
    } catch { Start-Sleep -Milliseconds 250 }
  }
  Log ("exe writable=" + $ok)
}
exit 0
