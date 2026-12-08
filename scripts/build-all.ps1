$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\build-android.ps1"
& "$PSScriptRoot\build-windows.ps1"
& "$PSScriptRoot\test.ps1"
