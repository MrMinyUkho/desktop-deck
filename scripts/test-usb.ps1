param([Parameter(Mandatory=$true)][string]$Serial, [string]$Adb = 'adb.exe', [int]$RoundTrips = 1000, [int]$Connections = 3, [int]$HoldSeconds = 30)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
& "$root\dist\transport-probe\DesktopDeck.TransportProbe.exe" $Adb $Serial $RoundTrips $Connections $HoldSeconds
if ($LASTEXITCODE -ne 0) { throw 'USB test failed' }
