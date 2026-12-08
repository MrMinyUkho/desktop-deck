param([int]$Seconds = 3600)
$ErrorActionPreference='Stop'
if(!(Get-Process DesktopDeck -ErrorAction SilentlyContinue)){throw 'Start Desktop Deck and connect the tablet first.'}
& "$PSScriptRoot/measure-resources.ps1" -Seconds $Seconds -Scenario 'connected-soak' -RequireConnected
