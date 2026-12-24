$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$exe = Join-Path $PSScriptRoot 'target\NiHUB.Native.exe'
if (!(Test-Path $exe)) { throw 'RED: native executable not built' }
$run = Join-Path $PSScriptRoot 'target\qa-latest'
# Clear the previous run's files instead of deleting the directory itself: a file viewer holding
# qa-latest can lock the directory handle, which made this script fail before the self-test started.
if (Test-Path -LiteralPath $run) { Get-ChildItem -LiteralPath $run -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $run | Out-Null
$p = Start-Process -FilePath $exe -ArgumentList @('--self-test', ('"' + $run + '"')) -WorkingDirectory $PSScriptRoot -PassThru
if (!$p.WaitForExit(75000)) {
    $trace = Join-Path $run 'trace.txt'
    if (Test-Path $trace) { Get-Content $trace -Encoding UTF8 }
    if (!$p.HasExited) { $p.Kill(); $p.WaitForExit() }
    throw "Self-test timeout; isolated test process stopped, PID $($p.Id)"
}
$failure = Join-Path $run 'failure.txt'
if (Test-Path $failure) { Get-Content $failure -Encoding UTF8 }
$report = Join-Path $run 'report.txt'
if (Test-Path $report) { Get-Content $report -Encoding UTF8 }
if ($p.ExitCode -ne 0 -or !(Test-Path $report)) { throw "Native self-test failed: $($p.ExitCode)" }
$checks = Get-Content $report -Encoding UTF8
$required = @(
    'isolated-storage','notes-roundtrip','notes-navigation','backup-recovery',
    'clock','calendar','system-memory','all-cpu-cores','core-audio',
    'clipboard-persist','shell-icons','catalog-time','default-layout',
    'cyberclock-themes','flipclock-flap','topfive-modes','window-lifecycle',
    'manager-native','scale-persistence','no-webview'
)
foreach ($name in $required) {
    if ($checks -notcontains ('PASS ' + $name)) { throw "Missing: $name" }
}
$webviewProcs = @(Get-CimInstance Win32_Process -Filter "ParentProcessId = $($p.Id)" -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'msedgewebview2' })
if ($webviewProcs.Count -gt 0) { throw 'WebView2 child process detected!' }
Write-Output "Verified: $run"
