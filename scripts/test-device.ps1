param([Parameter(Mandatory=$true)][string]$Serial, [string]$Adb = 'adb.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if(Get-Process DesktopDeck -ErrorAction SilentlyContinue){throw 'Quit Desktop Deck from tray before isolated device integration test.'}
$env:DOTNET_CLI_HOME = "$root/.tools/dotnet-home"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
& "$root/.tools/dotnet/dotnet.exe" build tests/CoreTests -c Release --no-restore
if($LASTEXITCODE -ne 0){throw 'Integration test build failed'}
& "$root/.tools/dotnet/dotnet.exe" tests/CoreTests/bin/Release/net10.0-windows10.0.19041.0/CoreTests.dll --device-integration $Adb $Serial "$root/.tools/device-integration"
if($LASTEXITCODE -ne 0){throw 'Device integration failed'}
