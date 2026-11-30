# RigHelper uninstaller (run elevated). Removes the task, the shortcut and C:\Program Files\RigHelper.
# Settings (%APPDATA%\RigHelper) and logs (%LOCALAPPDATA%\RigHelper) are kept.
$ErrorActionPreference = "Continue"
$dest = Join-Path $env:ProgramFiles "RigHelper"
try { $q = [System.Threading.EventWaitHandle]::OpenExisting("Local\RigHelper.Quit"); [void]$q.Set(); $q.Dispose() } catch { }
for ($i = 0; $i -lt 40 -and (Get-Process RigHelper -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
Get-Process RigHelper -ErrorAction SilentlyContinue | Stop-Process -Force
Unregister-ScheduledTask -TaskName "RigHelper" -Confirm:$false -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\RigHelper.lnk") -ErrorAction SilentlyContinue
Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "RigHelper removed (settings kept in $env:APPDATA\RigHelper)."
