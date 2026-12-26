param([switch]$Elevated)
# Installs the A16Control.exe next to this file over the one in Program Files, keeps the previous one, and starts it in the tray.
# Refuses while a game is running, before asking for admin rights. A running A16 Control (1.2 or newer) is asked to exit, so it puts everything back first.
$new = Join-Path $PSScriptRoot 'A16Control.exe'; $dir = 'C:\Program Files\A16 Control'; $exe = "$dir\A16Control.exe"; $note = Join-Path $PSScriptRoot 'install.txt'
if (-not $Elevated) {
    if (Get-Process -Name 'DuneSandbox*', 'BEService*', 'EasyAntiCheat*', 'Darktide*' -ErrorAction SilentlyContinue) { 'A game or its anti-cheat is still running. Close it first. Nothing was changed.'; return }
    if ((Get-FileHash $new).Hash -eq (Get-FileHash $exe).Hash) { 'This version is already installed.'; return }
    Remove-Item $note -Force -ErrorAction SilentlyContinue
    try { Start-Process powershell.exe -Verb RunAs -Wait -WindowStyle Hidden -ErrorAction Stop -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Elevated" } catch { 'The admin prompt was declined. Nothing was changed.'; return }
    if (Test-Path $note) { Get-Content $note } else { 'The installer did not report back.' }; return
}
try {
    $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('Global\A16ControlExit', [ref]$e)) { [void]$e.Set(); $e.Dispose() }
    for ($i = 0; $i -lt 40 -and (Get-Process -Name A16Control -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
    if (Get-Process -Name A16Control -ErrorAction SilentlyContinue) { throw 'A16 Control is still running. Right-click it in the tray, choose Exit, wait 20 seconds, then try again' }
    $old = "$dir\A16Control.previous.exe"; Copy-Item $exe $old -Force -ErrorAction Stop
    try { Copy-Item $new $exe -Force -ErrorAction Stop; if ((Get-FileHash $new).Hash -ne (Get-FileHash $exe).Hash) { throw 'the copy differs' } } catch { Copy-Item $old $exe -Force; throw }
    schtasks.exe /run /tn 'A16 Control' | Out-Null; if ($LASTEXITCODE -ne 0) { Start-Process $exe }
    Start-Sleep 4; "Installed version $((Get-Item $exe).VersionInfo.FileVersion), running: $([bool](Get-Process -Name A16Control -ErrorAction SilentlyContinue)). The previous one is kept as A16Control.previous.exe." | Set-Content $note
} catch { "Not installed: $($_.Exception.Message). The previous version is in place." | Set-Content $note }
