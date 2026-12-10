<#
.SYNOPSIS
Opens Windows Sandbox with a release package folder mapped read-only, for the clean-install check
in docs/development/MAINTENANCE.md.

.DESCRIPTION
Windows Sandbox is a fresh Windows with nothing from this computer: no .NET, no earlier XIVChat
configuration, no game. The package folder appears on the sandbox desktop as "package". Everything
in the sandbox is discarded when it closes.

Needs Windows 11 Pro or later with the optional feature "Windows Sandbox" turned on
(Settings > System > Optional features > More Windows features), which needs administrator rights
and a restart.

.EXAMPLE
./tests/CleanInstall/Start-CleanInstallSandbox.ps1 -Package artifacts/release-1.6.2
#>
param(
    [Parameter(Mandatory)][string]$Package,
    [switch]$NoNetwork
)
$ErrorActionPreference = 'Stop'
$sandbox = Join-Path $env:WINDIR 'System32\WindowsSandbox.exe'
if (-not (Test-Path -LiteralPath $sandbox)) {
    throw 'Windows Sandbox is not turned on. Enable the "Windows Sandbox" optional feature (administrator, restart), then run this again.'
}
$folder = (Resolve-Path -LiteralPath $Package).Path
if (-not (Get-ChildItem -LiteralPath $folder -Recurse -Filter 'XIVChatNext-win-Setup.exe' -ErrorAction SilentlyContinue)) {
    Write-Warning "No XIVChatNext-win-Setup.exe under $folder; only the portable ZIP can be checked."
}
$networking = if ($NoNetwork) { 'Disable' } else { 'Default' }
$config = @"
<Configuration>
  <Networking>$networking</Networking>
  <ClipboardRedirection>Enable</ClipboardRedirection>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$([System.Security.SecurityElement]::Escape($folder))</HostFolder>
      <SandboxFolder>C:\Users\WDAGUtilityAccount\Desktop\package</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>explorer.exe C:\Users\WDAGUtilityAccount\Desktop\package</Command>
  </LogonCommand>
</Configuration>
"@
$wsb = Join-Path ([IO.Path]::GetTempPath()) ("xivchat-clean-install-{0}.wsb" -f [guid]::NewGuid().ToString('N').Substring(0, 8))
Set-Content -LiteralPath $wsb -Value $config -Encoding utf8
Write-Host "Starting Windows Sandbox with $folder (read-only). Configuration: $wsb"
Start-Process -FilePath $sandbox -ArgumentList "`"$wsb`""
