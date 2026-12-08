param([Parameter(Mandatory=$true)][string]$Csv, [double]$StartSeconds = 0, [double]$EndSeconds = [double]::PositiveInfinity)
$ErrorActionPreference='Stop'
$rows=@(Import-Csv -LiteralPath $Csv)
if($rows.Count -eq 0 -or !($rows[0].PSObject.Properties.Name -contains 'MsBetweenPresents')){throw 'Expected nonempty PresentMon v1 CSV with MsBetweenPresents.'}
$culture=[Globalization.CultureInfo]::InvariantCulture
$valid=[System.Collections.Generic.List[object]]::new()
foreach($row in $rows){
    $ms=0.0;$time=0.0
    if(![double]::TryParse($row.MsBetweenPresents,[Globalization.NumberStyles]::Float,$culture,[ref]$ms) -or $ms -le 0 -or ![double]::IsFinite($ms)){continue}
    if(![double]::TryParse($row.TimeInSeconds,[Globalization.NumberStyles]::Float,$culture,[ref]$time)){throw 'CSV lacks valid TimeInSeconds.'}
    if($time -lt $StartSeconds -or $time -gt $EndSeconds){continue}
    $valid.Add([pscustomobject]@{key=($row.ProcessID+':'+$row.SwapChainAddress);ms=$ms;time=$time})
}
$groups=@($valid | Group-Object key | Sort-Object Count -Descending)
if($groups.Count -eq 0){throw 'No valid frames in selected interval.'}
$primary=$groups[0]
if($primary.Count -lt 120){throw 'Fewer than 120 frames: insufficient sample for this report.'}
$times=@($primary.Group.ms | Sort-Object)
$slowCount=[math]::Max(1,[math]::Ceiling($times.Count*.01))
$slow=@($times | Select-Object -Last $slowCount)
$mean=($times | Measure-Object -Average).Average
$slowMean=($slow | Measure-Object -Average).Average
$p99=$times[[math]::Min($times.Count-1,[math]::Ceiling(.99*$times.Count)-1)]
$report=[ordered]@{source=[IO.Path]::GetFullPath($Csv);processAndSwapChain=$primary.Name;frames=$times.Count;firstFrameSeconds=($primary.Group.time | Measure-Object -Minimum).Minimum;lastFrameSeconds=($primary.Group.time | Measure-Object -Maximum).Maximum;averagePresentFps=[math]::Round(1000/$mean,2);onePercentLowFps=[math]::Round(1000/$slowMean,2);p99FrameTimeMs=[math]::Round($p99,3);maxFrameTimeMs=[math]::Round($times[-1],3);framesAbove50ms=@($times | Where-Object {$_ -gt 50}).Count;definition='Present rate on busiest swapchain; 1% low = 1000 / mean of slowest ceil(1% of frame intervals). Includes presented frames even if not displayed; excludes nonpositive/invalid intervals.';limitation='Different battles/maps/settings or lobby frames do not constitute a controlled A/B comparison.'}
$output=[IO.Path]::ChangeExtension([IO.Path]::GetFullPath($Csv),'.summary.json')
$report | ConvertTo-Json | Set-Content -LiteralPath $output -Encoding utf8
$report | ConvertTo-Json
