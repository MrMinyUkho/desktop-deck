$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$env:DOTNET_CLI_HOME = "$root\.tools\dotnet-home"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
& "$root\.tools\dotnet\dotnet.exe" restore tests/ProtocolTests --configfile "$root\NuGet.Config" -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Protocol test restore failed' }
& "$root\.tools\dotnet\dotnet.exe" run --project tests/ProtocolTests -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Protocol tests failed' }
& "$root\.tools\dotnet\dotnet.exe" restore tests/CoreTests --configfile "$root\NuGet.Config" -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Core test restore failed' }
& "$root\.tools\dotnet\dotnet.exe" run --project tests/CoreTests -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed' }
$jdkBin = (Get-ChildItem "$root\.tools\java" -Directory | Select-Object -First 1).FullName + '\bin'
$androidTests = "$root\android\build\tests"
New-Item -ItemType Directory -Force $androidTests | Out-Null
& "$jdkBin\javac.exe" -d $androidTests android/src/local/desktopdeck/probe/AccentColor.java android/src/local/desktopdeck/probe/MixerLayout.java android/test/local/desktopdeck/probe/MixerTests.java
if ($LASTEXITCODE -ne 0) { throw 'Android test compile failed' }
& "$jdkBin\java.exe" -cp $androidTests local.desktopdeck.probe.MixerTests
if ($LASTEXITCODE -ne 0) { throw 'Android tests failed' }
