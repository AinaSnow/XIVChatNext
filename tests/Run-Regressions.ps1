<#
.SYNOPSIS
Runs the console regression suites in one go and prints a summary.

.DESCRIPTION
Always runs the suites that need neither the game nor a desktop session (the same ones CI runs):
PrivacyRegression, UpdateRegression, PluginNetworkRegression, ProtocolRegression and AiRegression.

-Game adds what needs the local CN install: building the plugin against the installed Dalamud and
PluginChatRegression against game/sqpack. Use it after every game patch or Dalamud update
(see docs/development/MAINTENANCE.md).

-Only runs a subset by suite name. Nothing here connects to the game, a real AI service or GitHub.

.EXAMPLE
./tests/Run-Regressions.ps1
./tests/Run-Regressions.ps1 -Game
./tests/Run-Regressions.ps1 -Game -GamePath 'D:\FINAL FANTASY XIV' -DalamudPath "$env:APPDATA\XIVLauncherCN\addon\Hooks\dev"
#>
param(
    [switch]$Game,
    [string]$GamePath,
    [string]$DalamudPath,
    [string[]]$Only,
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$results = [System.Collections.Generic.List[object]]::new()

function Resolve-DalamudPath {
    if ($DalamudPath) { return $DalamudPath }
    if ($env:DALAMUD_HOME) { return $env:DALAMUD_HOME }
    foreach ($candidate in @("$env:APPDATA\XIVLauncherCN\addon\Hooks\dev", "$env:APPDATA\XIVLauncher\addon\Hooks\dev")) {
        if (Test-Path -LiteralPath (Join-Path $candidate 'Dalamud.dll')) { return $candidate }
    }
    throw 'Dalamud.dll not found. Pass -DalamudPath or set DALAMUD_HOME.'
}

function Resolve-SqpackPath {
    $path = $GamePath
    if (-not $path) {
        $config = "$env:APPDATA\XIVLauncherCN\launcherConfigV3.json"
        if (Test-Path -LiteralPath $config) { $path = (Get-Content -LiteralPath $config -Raw | ConvertFrom-Json).GamePath }
    }
    if (-not $path) { throw 'CN game folder not found. Pass -GamePath <folder containing game\sqpack>.' }
    foreach ($candidate in @((Join-Path $path 'game\sqpack'), (Join-Path $path 'sqpack'), $path)) {
        if (Test-Path -LiteralPath (Join-Path $candidate 'ffxiv')) { return $candidate }
    }
    throw "No sqpack folder under '$path'."
}

function Invoke-Step([string]$Name, [scriptblock]$Command) {
    if ($Only -and $Name -notin $Only) { return }
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $status = 'PASS'
    try {
        & $Command
        if ($LASTEXITCODE -ne 0) { $status = "FAIL (exit $LASTEXITCODE)" }
    } catch {
        $status = "FAIL ($($_.Exception.Message))"
    }
    $results.Add([pscustomobject]@{ Suite = $Name; Result = $status; Seconds = [int]$watch.Elapsed.TotalSeconds })
}

Push-Location -LiteralPath $root
try {
    foreach ($suite in 'PrivacyRegression','UpdateRegression','PluginNetworkRegression','ProtocolRegression','AiRegression') {
        Invoke-Step $suite { dotnet run --project "tests/$suite/$suite.csproj" -c $Configuration }
    }
    if ($Game) {
        $dalamud = Resolve-DalamudPath
        Write-Host "Dalamud: $dalamud"
        $version = (Get-Item -LiteralPath (Join-Path $dalamud 'Dalamud.dll')).VersionInfo.FileVersion
        Write-Host "Dalamud.dll version: $version"
        Invoke-Step 'PluginBuild' { dotnet build XIVChatPlugin/XIVChatPlugin.csproj -c $Configuration "-p:DalamudLibPath=$($dalamud.TrimEnd('\'))\" }
        $sqpack = Resolve-SqpackPath
        Write-Host "sqpack: $sqpack"
        Invoke-Step 'PluginChatRegression' {
            dotnet run --project tests/PluginChatRegression/PluginChatRegression.csproj -c $Configuration "-p:DalamudLibPath=$($dalamud.TrimEnd('\'))\" -- $sqpack $dalamud
        }
    }
} finally { Pop-Location }

Write-Host "`n=== Summary ===" -ForegroundColor Cyan
$results | Format-Table -AutoSize | Out-String | Write-Host
if ($results | Where-Object Result -ne 'PASS') { exit 1 }
Write-Host 'All selected suites passed.' -ForegroundColor Green
Write-Host 'Still manual: the WinUI suite (tests/README.md) and live checks in docs/development/MAINTENANCE.md.'
