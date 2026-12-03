<#
    RigHelper's WinUtil runner. RigHelper writes this file next to the WinUtil script it downloaded and starts it in
    an elevated console, so every step is visible.

      1. WinUtil's own headless mode runs the selections in -Config (tweaks, apps to install or upgrade, AppX packages
         to remove). Same as:  & ([ScriptBlock]::Create((irm "https://christitus.com/win"))) -Config file.json
      2. -UpdatesRecommended: WinUtil's "Recommended" Windows Update profile (Updates tab > Apply Recommended).
      3. -ToggleOn / -ToggleOff: switches toggles on (WinUtil's apply) or off (WinUtil's undo; headless mode can only
         switch them on). Done here so Explorer restarts once, at the end, after everything else.

    Steps 2 and 3 call WinUtil's own functions, loaded from the same script without starting it.
    -Check loads everything and prints the plan without changing anything.
#>
param(
    [Parameter(Mandatory)][string]$Script,
    [string]$Config,
    [string]$ToggleOn = "",
    [string]$ToggleOff = "",
    [switch]$UpdatesRecommended,
    [string]$Title = "WinUtil",
    [string]$LogDir,
    [switch]$Check,
    [switch]$NoPause
)

$ErrorActionPreference = "Continue"
try { $Host.UI.RawUI.WindowTitle = "RigHelper - $Title" } catch { }
if ($LogDir) {
    New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
    $log = Join-Path $LogDir ("winutil-{0}-{1}.log" -f ($Title -replace '\W', ''), (Get-Date -Format yyyyMMdd-HHmmss))
    Start-Transcript -Path $log | Out-Null
}

function Write-Step([string]$text) { Write-Host ""; Write-Host "== $text" -ForegroundColor Cyan }

# The taskbar window, not just an explorer.exe process: after being stopped, Explorer can come back for a moment and
# quit again, so it only counts once the taskbar has stayed up for a few seconds.
Add-Type -Namespace RigHelper -Name Shell -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);'
function Test-Taskbar { [RigHelper.Shell]::FindWindow("Shell_TrayWnd", $null) -ne [IntPtr]::Zero }
function Test-Explorer([int]$seconds) {
    $stable = 0
    for ($i = 0; $i -lt $seconds * 2; $i++) {
        if (Test-Taskbar) { $stable++; if ($stable -ge 8) { return $true } } else { $stable = 0 }
        Start-Sleep -Milliseconds 500
    }
    $false
}

# Windows doesn't always start Explorer again after it's stopped (WinUtil's OneDrive removal stops it too), which
# leaves no taskbar, Start menu or wallpaper. Started from this admin console Explorer would run as admin, so a
# one-off scheduled task starts it as the signed-in user without admin rights.
function Start-ExplorerAsUser {
    $name = "RigHelper-StartExplorer"
    $action = New-ScheduledTaskAction -Execute (Join-Path $env:WINDIR "explorer.exe")
    $principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited
    Register-ScheduledTask -TaskName $name -Action $action -Principal $principal -Force | Out-Null
    Start-ScheduledTask -TaskName $name
    Start-Sleep -Seconds 2
    Unregister-ScheduledTask -TaskName $name -Confirm:$false
}

$problems = 0
$text = [IO.File]::ReadAllText($Script)
$version = if ($text -match '(?m)^\$sync\.version = "([^"]+)"') { $Matches[1] } else { "unknown" }
Write-Host "RigHelper - $Title" -ForegroundColor Cyan
Write-Host "WinUtil $version  ($Script)"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $Check) { Write-Host "This needs to run as administrator." -ForegroundColor Red; $problems++ }

# ---------------------------------------------------------------- WinUtil's functions, for steps 2 and 3
function Split-Keys([string]$list) { @($list -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
$togglesOn = Split-Keys $ToggleOn
$toggles = Split-Keys $ToggleOff
if ($UpdatesRecommended -or $toggles.Count -gt 0 -or $togglesOn.Count -gt 0) {
    $tokens = $null; $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($text, [ref]$tokens, [ref]$parseErrors)
    # Only the function definitions are taken; nothing in the script runs.
    foreach ($fn in @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] })) {
        . ([ScriptBlock]::Create($fn.Extent.Text))
    }
    $sync = [Hashtable]::Synchronized(@{ configs = @{} })
    $m = [regex]::Match($text, "\`$sync\.configs\.tweaks = @'\r?\n(.*?)\r?\n'@", 'Singleline')
    $sync.configs.tweaks = $m.Groups[1].Value | ConvertFrom-Json

    # WinUtil's logger writes to its window and log file, which don't exist here: print warnings and errors only.
    function Write-WinUtilLog {
        param([Parameter(Mandatory)][string]$Message, [string]$Level = "INFO", [string]$Component = "WinUtil", [switch]$Detail, [switch]$FileOnly)
        if ($Level -eq "ERROR" -and -not $Detail) { $global:WinUtilJobErrorCount++ }
        if ($Level -in "WARN", "ERROR" -and -not $Detail) { Write-Host "[$Level] $Message" -ForegroundColor Yellow }
    }
    # Explorer is restarted once at the end instead of after each toggle.
    $script:restartExplorer = $false
    function Invoke-WinUtilExplorerUpdate { param([string]$action = "refresh") $script:restartExplorer = $true }

    foreach ($name in "Invoke-WinUtilTweaks", "Set-WinUtilRegistry", "Invoke-WinUtilScript", "Invoke-WPFUpdatessecurity") {
        if (-not (Get-Command $name -CommandType Function -ErrorAction SilentlyContinue)) {
            Write-Host "WinUtil $version has no $name; its format changed. Steps that need it are skipped." -ForegroundColor Red
            $problems++
        }
    }
}

# ---------------------------------------------------------------- plan
$selected = @()
if ($Config) { $parsed = Get-Content -Raw $Config | ConvertFrom-Json; $selected = @($parsed) }  # two steps: PS 5.1 keeps a JSON array as one item inside @()
Write-Step "Plan"
if ($selected.Count) { Write-Host "WinUtil headless run: $($selected.Count) selection(s)"; $selected | ForEach-Object { "   $_" } | Write-Host }
if ($UpdatesRecommended) { Write-Host "Windows Update profile: Recommended" }
if ($togglesOn.Count) { Write-Host "Toggles to switch on: $($togglesOn -join ', ')" }
if ($toggles.Count) { Write-Host "Toggles to switch off: $($toggles -join ', ')" }

if ($Check) {
    foreach ($pair in @($togglesOn | ForEach-Object { ,@($_, 'Value', 'on') }) + @($toggles | ForEach-Object { ,@($_, 'OriginalValue', 'off') })) {
        $k = $pair[0]; $entry = $sync.configs.tweaks.$k
        if (-not $entry) { Write-Host "   unknown toggle $k" -ForegroundColor Red; $problems++; continue }
        foreach ($r in $entry.registry) {
            $now = (Get-ItemProperty -Path $r.Path -Name $r.Name -ErrorAction SilentlyContinue).($r.Name)
            Write-Host ("   {0}: {1}\{2} is [{3}], {4} = [{5}]" -f $k, $r.Path, $r.Name, $now, $pair[2], $r.($pair[1]))
        }
    }
    Write-Step "Check only: nothing was changed ($problems problem(s))"
    if ($LogDir) { Stop-Transcript | Out-Null }
    exit $problems
}

# ---------------------------------------------------------------- 1. WinUtil headless run
$headless = 0
if ($selected.Count -and $isAdmin) {
    Write-Step "WinUtil (headless)"
    # WinUtil returns its exit code as output; it's read from LASTEXITCODE instead of printed.
    & ([ScriptBlock]::Create($text)) -Config $Config | Where-Object { $_ -isnot [int] } | Out-Host
    $headless = [int]$global:LASTEXITCODE
    if ($headless -ne 0) { $problems++ }
}

# ---------------------------------------------------------------- 2. Windows Update: Recommended
if ($UpdatesRecommended -and $isAdmin -and (Get-Command Invoke-WPFUpdatessecurity -ErrorAction SilentlyContinue)) {
    Write-Step "Windows Update profile: Recommended"
    try { Invoke-WPFUpdatessecurity; Write-Host "Recommended profile applied." -ForegroundColor Green }
    catch { Write-Host "Could not apply it: $($_.Exception.Message)" -ForegroundColor Red; $problems++ }
}

# ---------------------------------------------------------------- 3. toggles
if (($togglesOn.Count -or $toggles.Count) -and $isAdmin -and (Get-Command Invoke-WinUtilTweaks -ErrorAction SilentlyContinue)) {
    Write-Step "Toggles"
    foreach ($pair in @($togglesOn | ForEach-Object { ,@($_, $false, 'on') }) + @($toggles | ForEach-Object { ,@($_, $true, 'off') })) {
        $k = $pair[0]
        if (-not $sync.configs.tweaks.$k) { Write-Host "WinUtil $version has no $k; skipped." -ForegroundColor Yellow; continue }
        $before = [int]$global:WinUtilJobErrorCount
        Invoke-WinUtilTweaks -CheckBox $k -undo $pair[1] | Out-Host
        if ([int]$global:WinUtilJobErrorCount -gt $before) { $problems++ }
        Write-Host "$($sync.configs.tweaks.$k.Content): $($pair[2])"
    }
    if ($script:restartExplorer) {
        Write-Host "Restarting Explorer..."
        Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    }
}
# Make sure the taskbar is back before saying "Done".
if (-not $Check -and -not (Test-Explorer 10)) {
    Write-Host "Explorer didn't restart by itself; starting it..."
    try { Start-ExplorerAsUser } catch { Write-Host "Could not start it: $($_.Exception.Message)" -ForegroundColor Red }
    if (Test-Explorer 20) { Write-Host "Explorer is back." -ForegroundColor Green }
    else { Write-Host "Explorer is not running: press Ctrl+Shift+Esc > Run new task > explorer.exe" -ForegroundColor Red; $problems++ }
}

# ---------------------------------------------------------------- summary
if ($problems -eq 0) { Write-Step "Done" } else { Write-Step "Done with $problems problem(s): see above" }
if ($LogDir) { Write-Host "Log: $log"; Stop-Transcript | Out-Null }
Write-Host "Some changes take effect after a restart."
if (-not $NoPause) { Write-Host ""; Read-Host "Press Enter to close" | Out-Null }
exit $(if ($problems -eq 0) { 0 } else { 1 })
