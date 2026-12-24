#Requires -Version 5.1
<#
.SYNOPSIS
    This repo's run menu: 1) Run  2) Redeploy  3) Exit  (the MindAttic standard, MAT-T279).

.DESCRIPTION
    Copied from MindAttic.Agency\shared\templates\run.ps1 (Write-RunPs1 in deploy-lib.ps1). run.bat beside it
    (Write-RunBat) opens the same menu on a double-click. Everything else lives in deploy-lib.ps1's Invoke-AppRun:
      Redeploy     build the WPF shell (MediaButler.Wpf.exe), the console app (mediabutler.exe) and the Electron app
                   (MediaButler.Electron.exe, its MediaButler.UiHost.exe in resources\backend) in Release and deploy
                   them all to <Release folder>\MediaButler (what /release does)
      Run          (-RunRelease) the deployed MediaButler.Wpf.exe, the default until the Electron app's parity check (MB-T156)
      -RunDebug    not on the menu: build the console app in Debug and run it from bin in this console; extra
                   arguments pass through. Debug is never deployed. (The Electron app from source: npm run dev in
                   src\MediaButler.Electron.)
    Picks combine: 21 is Redeploy, then Run.

    Finding deploy-lib.ps1, first match wins:
      1. $env:MINDATTIC_DEPLOY_LIB, the full path of a deploy-lib.ps1 (a dev copy, or a workspace elsewhere)
      2. walking up from this folder, at each ancestor <dir>:
           <dir>\MindAttic.Agency\shared\deploy-lib.ps1           (the canonical copy, current with main)
           <dir>\mindattic-agent-standard\shared\deploy-lib.ps1   (the workspace-root mirror; lags until
                                                                    sync-workspace-copy.ps1 runs)
      3. the same two under D:\Projects\MindAttic (repos in another workspace root, e.g. D:\Projects\GunGreenEyes)

    .agent\publish.json makes this an electron plan with the WPF shell and the console app beside it; the override
    block below names the exes Run, the shortcut and Run Debug start.

.EXAMPLE
    .\run.ps1                    the menu
    .\run.ps1 -Redeploy -RunDebug --level 3     (a pass-through spelled like a common parameter, e.g. --verbose,
                                                 is taken by PowerShell itself; put it in DebugArgs instead)
    .\run.ps1 -RunRelease                       Run: the installed copy, no build
    .\run.ps1 -Redeploy -RunRelease             Deploy & Run
    .\run.ps1 -Redeploy -DryRun  print what would be built and launched, do nothing
#>
param(
    [switch]$Redeploy,
    [switch]$RunDebug,
    [switch]$RunRelease,
    [switch]$DryRun,
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$AppArgs = @()
)
$ErrorActionPreference = 'Stop'

# The override block: every key is optional; delete what you don't need. See deploy-lib.ps1's header for each key.
$Override = @{
    # The console app (its no-argument interactive menu) is what Run Debug runs. In .agent\publish.json the WPF shell
    # publishes before it: the shell brings along the console's plain apphost, which the console's own publish then
    # replaces with its single-file mediabutler.exe.
    Exe  = 'mediabutler.exe'
    # Run Release and the MindAttic Apps shortcut both open the windowed shell (MAT-T705, MAT-T715); Run Debug keeps
    # the console app.
    ReleaseExe = 'MediaButler.Wpf.exe'
}

function Find-DeployLib {
    if ($env:MINDATTIC_DEPLOY_LIB -and (Test-Path -LiteralPath $env:MINDATTIC_DEPLOY_LIB)) { return $env:MINDATTIC_DEPLOY_LIB }
    $roots = @()
    $d = $PSScriptRoot
    while ($d) { $roots += $d; $d = Split-Path -Parent $d }
    $roots += 'D:\Projects\MindAttic'
    foreach ($r in $roots) {
        foreach ($rel in 'MindAttic.Agency\shared\deploy-lib.ps1', 'mindattic-agent-standard\shared\deploy-lib.ps1') {
            $p = Join-Path $r $rel
            if (Test-Path -LiteralPath $p) { return $p }
        }
    }
    throw 'deploy-lib.ps1 not found: clone MindAttic.Agency beside this repo, or set MINDATTIC_DEPLOY_LIB to its path.'
}

. (Find-DeployLib)
if ($RunDebug) {
    # An electron plan's Run Debug is npm run dev, so the console app's gets a plan of its own.
    if ($Redeploy) { Invoke-AppRun -Repo $PSScriptRoot -Redeploy -DryRun:$DryRun -Override $Override }
    $console = $Override.Clone()
    $console.Plan = @{ Kind = 'dotnet'; Projects = @("$PSScriptRoot\MediaButler\MediaButler.csproj") }
    Invoke-AppRun -Repo $PSScriptRoot -RunDebug -RunRelease:$RunRelease -DryRun:$DryRun -AppArgs $AppArgs -Override $console
} else {
    Invoke-AppRun -Repo $PSScriptRoot -Redeploy:$Redeploy -RunRelease:$RunRelease -DryRun:$DryRun `
        -AppArgs $AppArgs -Override $Override
}
