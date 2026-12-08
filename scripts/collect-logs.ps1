param([string]$OutputDirectory='dist/diagnostics')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=Join-Path $root ('dist/windows/data/'+$env:USERNAME)
if(!(Test-Path -LiteralPath $source)){$source=Join-Path $env:LOCALAPPDATA 'DesktopDeck'}
$destination=Join-Path (Join-Path $root $OutputDirectory) ('DesktopDeck-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $destination -Force | Out-Null
if(Test-Path -LiteralPath (Join-Path $source 'logs')){Copy-Item -LiteralPath (Join-Path $source 'logs') -Destination $destination -Recurse}
if(Test-Path -LiteralPath (Join-Path $source 'connection-status.txt')){Copy-Item -LiteralPath (Join-Path $source 'connection-status.txt') -Destination $destination}
'Logs only. Application targets, arguments, track titles and full configuration are not exported.' | Set-Content -LiteralPath (Join-Path $destination 'README.txt')
Compress-Archive -LiteralPath $destination -DestinationPath ($destination+'.zip')
Write-Output ($destination+'.zip')
