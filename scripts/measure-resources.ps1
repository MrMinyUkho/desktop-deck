param([int]$Seconds = 60, [string]$Scenario = 'connected-tray', [string]$OutputDirectory = 'docs/measurements', [switch]$RequireConnected)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if($Seconds -lt 10 -or $Seconds -gt 86400){throw 'Measurement duration: 10–86400 seconds'}
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
$records = [System.Collections.Generic.List[object]]::new()
$previous = @{}
$watch = [System.Diagnostics.Stopwatch]::StartNew()
$cores = [Environment]::ProcessorCount
$disconnects=[System.Collections.Generic.List[string]]::new()
while($watch.Elapsed.TotalSeconds -lt $Seconds){
    $connection=''
    if($RequireConnected){try{$connection=[System.IO.File]::ReadAllText((Join-Path $env:LOCALAPPDATA 'DesktopDeck/connection-status.txt'))}catch{}}
    foreach($name in @('DesktopDeck','adb')){
        $processes = @(Get-Process -Name $name -ErrorAction SilentlyContinue)
        if($processes.Count -eq 0){$records.Add([pscustomobject]@{seconds=[math]::Round($watch.Elapsed.TotalSeconds,2);process=$name;pid=0;cpuPercent=0;workingSetMiB=0;privateMiB=0});if($RequireConnected -and $name -eq 'DesktopDeck' -and $watch.Elapsed.TotalSeconds -gt 15){$disconnects.Add('Process absent at '+$watch.Elapsed.TotalSeconds)};continue}
        foreach($p in $processes){
            $p.Refresh();$now=$watch.Elapsed.TotalSeconds;$cpu=$p.TotalProcessorTime.TotalSeconds;$percent=$null
            if($previous.ContainsKey($p.Id)){$last=$previous[$p.Id];$percent=100*($cpu-$last.cpu)/($now-$last.time)/$cores}
            $previous[$p.Id]=@{cpu=$cpu;time=$now}
            $records.Add([pscustomobject]@{seconds=[math]::Round($now,2);process=$name;pid=$p.Id;cpuPercent=if($null -eq $percent){$null}else{[math]::Round($percent,4)};workingSetMiB=[math]::Round($p.WorkingSet64/1MB,2);privateMiB=[math]::Round($p.PrivateMemorySize64/1MB,2)})
            $p.Dispose()
        }
    }
    if($RequireConnected -and $watch.Elapsed.TotalSeconds -gt 15 -and $connection -and $connection -notmatch 'USB Connected'){$disconnects.Add($connection.Trim())}
    Start-Sleep -Seconds 2
}
$safeName=$Scenario -replace '[^a-zA-Z0-9_-]','_'
$path=Join-Path $OutputDirectory ($safeName+'.csv')
$records | Export-Csv -LiteralPath $path -Encoding utf8
$summary=foreach($group in ($records | Group-Object process)){
    [pscustomobject]@{scenario=$Scenario;process=$group.Name;durationSeconds=[math]::Round($watch.Elapsed.TotalSeconds,1);samples=$group.Count;meanCpuPercent=[math]::Round(($group.Group | Where-Object {$null -ne $_.cpuPercent} | Measure-Object cpuPercent -Average).Average,4);meanWorkingSetMiB=[math]::Round(($group.Group | Measure-Object workingSetMiB -Average).Average,2);maxWorkingSetMiB=($group.Group | Measure-Object workingSetMiB -Maximum).Maximum;meanPrivateMiB=[math]::Round(($group.Group | Measure-Object privateMiB -Average).Average,2)}
}
$summary | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory ($safeName+'.json')) -Encoding utf8
$summary | Format-Table -AutoSize
if($RequireConnected){$disconnects | Set-Content (Join-Path $OutputDirectory ($safeName+'-disconnects.txt')) -Encoding utf8;if($disconnects.Count -gt 0){throw "Observed $($disconnects.Count) disconnected samples; inspect measurement files."}Write-Host "PASS: $Seconds seconds observed without disconnected samples (2s sampling)."}
