param([switch]$Elevated)
# Installs the Uncap16.exe next to this file into Program Files, keeps the previous one, and starts it in the tray.
# Refuses while a game is running, before asking for admin rights. A running copy is asked to exit, so it puts everything back first.
# Also replaces A16 Control, the name up to 1.5.1: its start task goes, its program folder stays as a way back.
$new = Join-Path $PSScriptRoot 'Uncap16.exe'; $dir = 'C:\Program Files\Uncap16'; $exe = "$dir\Uncap16.exe"; $note = Join-Path $PSScriptRoot 'install.txt'; $names = 'Uncap16', 'A16Control'
function Test-Task($name) { schtasks.exe /query /tn $name 2>$null | Out-Null; $LASTEXITCODE -eq 0 }
if (-not $Elevated) {
    if (-not (Test-Path $new)) { 'Uncap16.exe is missing. Run build.cmd first.'; return }
    if (Get-Process -Name 'DuneSandbox*', 'BEService*', 'EasyAntiCheat*', 'Darktide*' -ErrorAction SilentlyContinue) { 'A game or its anti-cheat is still running. Close it first. Nothing was changed.'; return }
    if ((Test-Path $exe) -and (Get-FileHash $new).Hash -eq (Get-FileHash $exe).Hash) { 'This version is already installed.'; return }
    Remove-Item $note -Force -ErrorAction SilentlyContinue
    try { Start-Process powershell.exe -Verb RunAs -Wait -WindowStyle Hidden -ErrorAction Stop -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Elevated" } catch { 'The admin prompt was declined. Nothing was changed.'; return }
    if (Test-Path $note) { Get-Content $note } else { 'The installer did not report back.' }; return
}
try {
    foreach ($n in $names) { $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting("Global\${n}Exit", [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
    for ($i = 0; $i -lt 40 -and (Get-Process -Name $names -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
    if (Get-Process -Name $names -ErrorAction SilentlyContinue) { throw 'The app is still running. Right-click it in the tray, choose Exit, wait 20 seconds, then try again' }
    New-Item -ItemType Directory -Force $dir -ErrorAction Stop | Out-Null; $old = "$dir\Uncap16.previous.exe"; $had = Test-Path $exe; if ($had) { Copy-Item $exe $old -Force -ErrorAction Stop }
    try {
        foreach ($f in 'IntelMSR.bin', 'LpcACPIEC.bin') { Copy-Item (Join-Path $PSScriptRoot $f) $dir -Force -ErrorAction Stop }
        Copy-Item $new $exe -Force -ErrorAction Stop; if ((Get-FileHash $new).Hash -ne (Get-FileHash $exe).Hash) { throw 'the copy differs' }
    } catch { if ($had) { Copy-Item $old $exe -Force }; throw }
    # The app makes its own start task and removes the old one
    if (Test-Task 'A16 Control') { $p = Start-Process $exe -ArgumentList '--autostart', 'on' -Wait -PassThru; if ($p.ExitCode -ne 0) { throw 'Start with Windows could not be moved over' } }
    if (Test-Task 'Uncap16') { schtasks.exe /run /tn 'Uncap16' | Out-Null } else { Start-Process $exe }
    Start-Sleep 4; "Installed version $((Get-Item $exe).VersionInfo.FileVersion), running: $([bool](Get-Process -Name Uncap16 -ErrorAction SilentlyContinue))." | Set-Content $note
} catch {
    "Not installed: $($_.Exception.Message)." | Set-Content $note
    # The version from before goes on
    if (-not (Get-Process -Name $names -ErrorAction SilentlyContinue)) { foreach ($n in 'Uncap16', 'A16 Control') { if (Test-Task $n) { schtasks.exe /run /tn $n | Out-Null; break } } }
}
