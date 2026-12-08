param([string]$OutputDirectory='dist/windows')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$env:DOTNET_CLI_HOME = "$root\.tools\dotnet-home"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
& "$root\.tools\dotnet\dotnet.exe" publish windows/TransportProbe/TransportProbe.csproj -c Release -o dist/transport-probe -p:NuGetAudit=false --configfile "$root\NuGet.Config"
if ($LASTEXITCODE -ne 0) { throw 'Windows build failed' }
& "$root\.tools\dotnet\dotnet.exe" publish windows/DesktopDeck/DesktopDeck.csproj -c Release -o $OutputDirectory -p:NuGetAudit=false --configfile "$root\NuGet.Config"
if ($LASTEXITCODE -ne 0) { throw 'Desktop Deck build failed' }
