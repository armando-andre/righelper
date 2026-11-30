# RigHelper installer (run elevated). Installs or updates RigHelper in C:\Program Files\RigHelper,
# registers the "RigHelper" logon task (highest privileges, no UAC prompt at sign-in) and a Start menu shortcut.
# Usage: powershell -ExecutionPolicy Bypass -File install.ps1 [-Source <folder with RigHelper.exe>]
#   From a release zip: RigHelper.exe sits next to this script and is used as-is.
#   From the source tree: tools\install.ps1 uses ..\publish (run dotnet publish first, see README).
# Undo:  uninstall.ps1
param([string]$Source = $(if (Test-Path (Join-Path $PSScriptRoot "RigHelper.exe")) { $PSScriptRoot } else { Join-Path $PSScriptRoot "..\publish" }))

$ErrorActionPreference = "Stop"
$dest = Join-Path $env:ProgramFiles "RigHelper"
$logDir = Join-Path $env:LOCALAPPDATA "RigHelper\logs"
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$log = Join-Path $logDir ("install-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".log")
function Log($t) { $s = "$(Get-Date -Format s) $t"; Add-Content -Path $log -Value $s; Write-Host $s }

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { Log "Not elevated - aborting"; exit 1 }
if (-not (Test-Path (Join-Path $Source "RigHelper.exe"))) { Log "No RigHelper.exe in $Source - publish first"; exit 1 }
Log "Installing from $Source to $dest"

# 1. Ask a running copy to quit cleanly (fans back to BIOS, keyboard/mouse back to their own effect).
try {
  $quit = [System.Threading.EventWaitHandle]::OpenExisting("Local\RigHelper.Quit")
  [void]$quit.Set(); $quit.Dispose(); Log "Asked running RigHelper to quit"
} catch { Log "RigHelper was not running" }
for ($i = 0; $i -lt 40 -and (Get-Process RigHelper -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
if (Get-Process RigHelper -ErrorAction SilentlyContinue) {
  Log "Still running after 10 s - stopping it (it retakes the fans when it starts again)"
  Get-Process RigHelper | Stop-Process -Force; Start-Sleep 1
}

# 2. Files (Program Files: only admins can change them, so the elevated task can't be hijacked).
New-Item -ItemType Directory -Path $dest -Force | Out-Null
Get-ChildItem $dest -File | Remove-Item -Force
Copy-Item -Path (Join-Path $Source "*") -Destination $dest -Recurse -Force
Log ("Copied: " + ((Get-ChildItem $dest -File | ForEach-Object { $_.Name }) -join ", "))

# 3. Logon task: this user, highest privileges, no time limit, one instance.
$user = "$env:USERDOMAIN\$env:USERNAME"
$action = New-ScheduledTaskAction -Execute (Join-Path $dest "RigHelper.exe") -Argument "--tray" -WorkingDirectory $dest
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -StartWhenAvailable
Register-ScheduledTask -TaskName "RigHelper" -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description "RigHelper tray app (fans, lighting, cooler screen, updates)" -Force | Out-Null
Log "Scheduled task 'RigHelper' registered for $user (highest privileges, at logon)"

# 4. Start menu shortcut (opens the window; the app hands over to the task for admin rights).
$lnk = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\RigHelper.lnk"
$shell = New-Object -ComObject WScript.Shell
$sc = $shell.CreateShortcut($lnk)
$sc.TargetPath = Join-Path $dest "RigHelper.exe"
$sc.WorkingDirectory = $dest
$sc.Description = "RigHelper"
$sc.Save()
Log "Start menu shortcut: $lnk"

# 5. Start it now.
Start-ScheduledTask -TaskName "RigHelper"
Start-Sleep 3
$p = Get-Process RigHelper -ErrorAction SilentlyContinue
Log ("Running: " + [bool]$p + "  Path: " + ($p | Select-Object -First 1 -ExpandProperty Path))
Log "Done. Log: $log"
