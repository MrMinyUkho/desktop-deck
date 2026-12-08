param([Parameter(Mandatory=$true)][string]$Serial, [string]$Adb = 'adb.exe', [switch]$Probe)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
& $Adb -s $Serial install -r "$root\dist\DesktopDeck.apk"
if ($LASTEXITCODE -ne 0) { throw 'APK installation failed' }
$activity = if($Probe){'ProbeActivity'}else{'DeckActivity'}
& $Adb -s $Serial shell am start -n "local.desktopdeck.probe/.$activity"
if ($LASTEXITCODE -ne 0) { throw 'Android launch failed' }
