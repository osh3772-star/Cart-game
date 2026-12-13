# One PC, two separate Unity profiles. The guest never receives a course via the invite.
param(
    [string]$Exe = "$PSScriptRoot/../../Builds/CartGame/CartGame.exe",
    [string]$HostCourse = 'course03',
    [string]$GuestCourse = 'course01',
    [string]$LobbyCourse = 'course08',
    [string]$OutputDir = (Join-Path ([IO.Path]::GetTempPath()) ("kart-room-" + [guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
$dir = (New-Item -ItemType Directory -Path $OutputDir).FullName
$profile = 'room' + [guid]::NewGuid().ToString('N').Substring(0,8)
$code = Join-Path $dir 'room.txt'
$target = if ($LobbyCourse) { $LobbyCourse } else { $HostCourse }
function Start-RoomPeer([string]$name, [string]$course, [string]$flags) {
    $arguments = "-batchmode -nographics -kart-bot -kart-laps 1 -kart-quit -kart-name $name -kart-profile $profile$name -kart-course $course -kart-results `"$dir/$name.json`" -logFile `"$dir/$name.log`" $flags"
    Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
}
$peers = @()
try {
    Write-Output "Logs in $dir"
    $flags = "-kart-relay-host -kart-autostart 2 -kart-lobby-hold 2 -kart-code-file `"$code`""
    if ($LobbyCourse) { $flags += " -kart-lobby-course $LobbyCourse" }
    $peers += Start-RoomPeer 'Host' $HostCourse $flags
    $deadline = (Get-Date).AddSeconds(45)
    while (!(Test-Path -LiteralPath $code)) {
        if ($peers[0].HasExited -or (Get-Date) -gt $deadline) { throw 'Relay host failed to open a room' }
        Start-Sleep -Milliseconds 300
    }
    $peers += Start-RoomPeer 'Guest' $GuestCourse "-kart-relay-join `"@$code`""
    $deadline = (Get-Date).AddSeconds(150)
    while (($peers | Where-Object { !$_.HasExited }) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 750
    }
    $results = foreach ($name in 'Host','Guest') {
        $r = Get-Content "$dir/$name.json" -Raw | ConvertFrom-Json
        if ($r.course -ne $target -or $r.laps -lt 1 -or !$r.remotes.Count) { throw "$name missed the selected course or did not finish" }
        if (Select-String -Path "$dir/$name.log" -Pattern 'Exception:|\[Online\] Join failed' -Quiet) { throw "$name logged an exception" }
        $r
    }
    if ($results[0].localSlot -eq $results[1].localSlot -or $results[0].host.takeovers -ne 0) { throw 'Lost a seat' }
    if (($results[0].standings | ConvertTo-Json -Compress) -ne ($results[1].standings | ConvertTo-Json -Compress)) { throw 'Inconsistent results' }
    Write-Output "PASS $HostCourse + $GuestCourse -> $target"
} finally {
    foreach ($peer in $peers) { if (!$peer.HasExited) { Stop-Process -Id $peer.Id -ErrorAction SilentlyContinue } }
}
