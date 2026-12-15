# Check the Windows player without recording personal times. All network traffic is loopback.
param(
    [string]$Exe,
    [int[]]$Courses=(1..11),
    [int[]]$PairCourses=@(9,11),
    [int]$Port=19371,
    [ValidateRange(1,4)][int]$Parallel=2,
    [switch]$RescueTrial,
    [switch]$FallsOff
)
$ErrorActionPreference="Stop"
$project=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (!$Exe) { $Exe=Join-Path $project 'Builds/CartGame/CartGame.exe' }
if (!(Test-Path -LiteralPath $Exe -PathType Leaf)) { throw "GameBuild.Build is required first. Missing $Exe" }
$run=Join-Path $project ('Builds/Races/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run | Out-Null
Write-Output "Player logs $run"

function Start-CourseRace([int]$Number,[string]$Role,[int]$NetPort) {
    $tag='{0}{1:00}' -f $Role,$Number
    $entry='course{0:00}' -f $Number
    $log=Join-Path $run "$tag.log"
    $report=Join-Path $run "$tag.json"
    $options=@('-batchmode','-nographics','-kart-bot','-kart-trace','-kart-name',$tag,'-kart-course',$entry,
        '-kart-laps','1','-kart-quit','-kart-port',"$NetPort",'-kart-results',('"{0}"' -f $report),'-logFile',('"{0}"' -f $log))
    if ($RescueTrial) {
        # The client starts with the opposite preference to exercise host authority.
        $rule=if (($Role -eq 'Client') -xor $FallsOff.IsPresent) { 'off' } else { 'on' }
        $options+=@('-kart-rescue-trial','-kart-falls',$rule)
    }
    switch ($Role) {
        'Solo'   { $options+=@('-kart-solo','-kart-driver',($Number%4),'-kart-vehicle',($Number%8)) }
        'Host'   { $options+=@('-kart-lan-host','-kart-autostart','2','-kart-driver','0','-kart-vehicle','0') }
        'Client' { $options+=@('-kart-lan-join','127.0.0.1','-kart-driver','2','-kart-vehicle','5') }
    }
    $p=Start-Process -FilePath $Exe -ArgumentList $options -WindowStyle Hidden -PassThru
    [pscustomobject]@{Process=$p;Log=$log;Report=$report;Tag=$tag;Course=$entry;Number=$Number;Role=$Role}
}
function Read-CourseRace($Job) {
    if (!$Job.Process.WaitForExit(160000)) {
        $Job.Process.Kill()
        throw "Race timed out. See $($Job.Log)"
    }
    if ($Job.Process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $Job.Report)) { throw "No result for $($Job.Tag). See $($Job.Log)" }
    $res=Get-Content -LiteralPath $Job.Report -Raw -Encoding UTF8 | ConvertFrom-Json
    # The race ends when every player has finished. Trailing CPU drivers can still be on the road.
    $mine=@($res.standings | Where-Object { $_.slot -eq $res.localSlot -and $_.finished -and $_.time -gt 0 })
    if ($res.course -ne $Job.Course -or $res.laps -ne 1 -or $res.standings.Count -lt 2 -or
        $mine.Count -ne 1) { throw "Incomplete player result for $($Job.Tag)" }
    if ($RescueTrial -and $Job.Number -ge 5) {
        $phases=Select-String -LiteralPath $Job.Log -Pattern '\[Rescue trial\] (\w+)' |
            ForEach-Object { $_.Matches[0].Groups[1].Value }
        $sequence=if ($FallsOff) { 'Guarded' } else { 'Falling,Grab,CarryLoop,Drop,Driving' }
        $expected=if ($FallsOff) { 0 } else { 1 }
        if ($res.fallsEnabled -ne $expected -or $res.falls -ne $expected -or ($phases -join ',') -ne $sequence) {
            throw "Unexpected rescue sequence for $($Job.Tag). See $($Job.Log)"
        }
    }
    if ($RescueTrial -and !$FallsOff -and $Job.Number -ge 5 -and
        !(Select-String -LiteralPath $Job.Log -SimpleMatch '[Rescue rig] attached' -Quiet)) {
        throw "Passenger was not attached for $($Job.Tag)"
    }
    if (($res.diveSeconds -gt .5) -ne ($Job.Number -in @(2,4,11))) { throw "Incorrect dive time for $($Job.Tag)" }
    if ($Job.Number -in @(8,11) -and $res.glideSeconds -lt .5) { throw "No flight on $($Job.Tag)" }
    if ($Job.Number -notin @(6,8,9,11) -and $res.glideSeconds -gt 0) { throw "Unexpected flight on $($Job.Tag)" }
    if (Select-String -LiteralPath $Job.Log -Pattern 'Exception:|Shader error|is not supported on this GPU|Script is missing|Incomplete propeller rig|Non-Legacy animations cannot be sampled' -Quiet) {
        throw "Player error on $($Job.Tag). See $($Job.Log)"
    }
    Write-Host "$($Job.Tag) time=$($mine[0].time) wet=$($res.diveSeconds) air=$($res.glideSeconds) rewards=$($res.rewards)"
    $res
}

for ($i=0;$i -lt $Courses.Count;$i+=$Parallel) {
    $batch=for ($j=$i;$j -lt [Math]::Min($Courses.Count,$i+$Parallel);$j++) {
        Start-CourseRace $Courses[$j] Solo ($Port+$j)
    }
    foreach ($peer in $batch) { $null=Read-CourseRace $peer }
}
foreach ($n in $PairCourses) {
    $pairPort=$Port+100+$n
    $server=Start-CourseRace $n Host $pairPort
    if ($server.Process.WaitForExit(4000)) { throw "Host closed early. See $($server.Log)" }
    $client=Start-CourseRace $n Client $pairPort
    $a=Read-CourseRace $server
    $b=Read-CourseRace $client
    if ($a.role -ne 'host' -or $b.role -ne 'client' -or $a.localSlot -eq $b.localSlot -or
        ($a.standings.slot -join ',') -ne ($b.standings.slot -join ',')) { throw "Different LAN standings for course $n" }
    foreach ($pair in @(@($a,$b),@($b,$a))) {
        $remote=$pair[0].remotes | Where-Object { $_.slot -eq $pair[1].localSlot }
        if (!$remote -or $remote.received -lt 50 -or ($remote.dive -gt 0) -ne ($pair[1].diveSeconds -gt 0) -or
            ($remote.glide -gt 0) -ne ($pair[1].glideSeconds -gt 0)) { throw "Remote equipment mismatch for course $n" }
        if ($RescueTrial -and $n -ge 5 -and (($remote.rescue -gt 0) -eq $FallsOff.IsPresent)) {
            throw "Remote rescue mismatch on $n"
        }
        Write-Output "LAN course $n remote P$($remote.slot) samples=$($remote.received) rescue=$($remote.rescue) wet=$($remote.dive) air=$($remote.glide)"
    }
}
Write-Output "PLAYER PASS solo=$($Courses.Count) loopback=$($PairCourses.Count)"
