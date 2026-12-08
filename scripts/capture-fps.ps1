param([int]$GameProcessId = 0, [int]$Seconds = 180, [string]$Label = 'deck-game-mode-battle')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location $root
if($Seconds -lt 10 -or $Seconds -gt 3600){throw 'Capture duration: 10–3600 seconds'}
if($GameProcessId -eq 0){$games=@(Get-Process WorldOfTanks -ErrorAction SilentlyContinue);if($games.Count -ne 1){throw 'Specify -GameProcessId explicitly.'};$GameProcessId=$games[0].Id}
$exe=Join-Path $root '.tools/PresentMon/PresentMon.exe'
if(!(Test-Path $exe)){throw 'Standalone PresentMon is not prepared; see docs/GAME-BENCHMARK.md.'}
$expected='809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a'
if((Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected){throw 'PresentMon checksum mismatch'}
$safeLabel=$Label -replace '[^a-zA-Z0-9_-]','_'
$directory=Join-Path $root 'docs/measurements/fps'
New-Item -ItemType Directory -Force $directory | Out-Null
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$output=Join-Path $directory ($safeLabel+'-'+$stamp+'.csv')
$metadata=[ordered]@{label=$Label;gameProcessId=$GameProcessId;startUtc=[DateTimeOffset]::UtcNow.ToString('O');seconds=$Seconds;csv=$output;tool='PresentMon standalone 2.6.1';toolSha256=$expected;inputTracking=$false;gpuTimingTracking=$false;overlay=$false;status='starting'}
$metaPath=[System.IO.Path]::ChangeExtension($output,'.metadata.json')
$metadata | ConvertTo-Json | Set-Content $metaPath -Encoding utf8
# No auto-elevation, global hotkeys, scroll-lock indicator, service, injection or overlay.
& $exe --process_id $GameProcessId --output_file $output --timed $Seconds --terminate_after_timed --terminate_on_proc_exit --no_console_stats --no_track_input --no_track_gpu --v1_metrics --session_name ('DesktopDeck_FPS_'+$stamp)
$code=$LASTEXITCODE
$metadata['endUtc']=[DateTimeOffset]::UtcNow.ToString('O')
$metadata['exitCode']=$code
$metadata['status']=if($code -eq 0){'completed'}else{'failed'}
$metadata | ConvertTo-Json | Set-Content $metaPath -Encoding utf8
if($code -ne 0){throw 'FPS capture failed. ETW needs appropriate OS privileges; do not request elevation during gameplay.'}
Write-Host "Capture saved: $output"
