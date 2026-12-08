$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
New-Item -ItemType Directory -Force .tools | Out-Null
$lock = Get-Content "$PSScriptRoot/tools.lock.json" -Raw | ConvertFrom-Json
function FetchExpand($entry, [string]$name, [string]$destination) {
    $archive = "$root/.tools/$name.zip"
    if (!(Test-Path $archive)) { Invoke-WebRequest $entry.url -OutFile $archive }
    if ((Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.sha256.ToLowerInvariant()) { throw "Checksum mismatch: $name" }
    Expand-Archive $archive $destination -Force
}
if (!(Test-Path '.tools/dotnet/dotnet.exe')) {
    Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile '.tools/dotnet-install.ps1'
    & '.\.tools\dotnet-install.ps1' -Version $lock.dotnetVersion -InstallDir "$root/.tools/dotnet" -NoPath
    if ($LASTEXITCODE -ne 0) { throw '.NET installation failed' }
}
if (!(Test-Path '.tools/java')) { FetchExpand $lock.jdk 'jdk' "$root/.tools/java" }
if (!(Test-Path '.tools/android-sdk/platforms')) { FetchExpand $lock.platform 'platform' "$root/.tools/android-sdk/platforms" }
if (!(Test-Path '.tools/android-sdk/build-tools')) { FetchExpand $lock.buildTools 'build-tools' "$root/.tools/android-sdk/build-tools" }
Write-Host 'Isolated build tools ready. ADB is supplied separately; see docs/BUILD.md.'
