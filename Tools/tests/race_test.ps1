# Headless races with the built game (Builds/CartGame/CartGame.exe). Bots drive every kart.
#   solo   : one PC, the player against 3 CPUs (the menu's solo mode)
#   full   : LAN host + 2 clients on loopback, each with a different character and vehicle
#   drop   : like full, client 2 is killed mid-race; its kart must pass to a CPU and the race still finish
#   freeze : like full, client 2 hangs mid-race (its socket stays open); the host must take it over
#   lobby  : like full, but the waiting room stays open 8 s and each client presses one interaction key there;
#            every peer must log both keys ("[Lobby] P2 ... key 2", "[Lobby] P3 ... key 5") before the race
param([string]$Scenario = 'solo', [int]$Laps = 1, [int]$Port = 7790, [string]$Exe = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Exe) { $Exe = Join-Path $root 'Builds\CartGame\CartGame.exe' }
if (-not (Test-Path $Exe)) { throw "Build the game first (Unity menu Kart > Build game (Windows)): $Exe" }
$W = Join-Path ([IO.Path]::GetTempPath()) "cartgame_race_$Scenario"
if (Test-Path $W) { Remove-Item -Recurse -Force $W }
New-Item -ItemType Directory $W | Out-Null
function Start-Peer($name, [string[]]$extra) {
  $a = @('-batchmode', '-nographics', '-kart-port', "$Port", '-kart-bot', '-kart-laps', "$Laps", '-kart-name', $name,
         '-kart-wait-for-cpus', '-kart-results', "`"$W\$name.json`"", '-kart-quit', '-kart-trace', '-logFile', "`"$W\$name.log`"") + $extra
  Start-Process -FilePath $Exe -ArgumentList $a -PassThru
}
if ($Scenario -eq 'solo') {
  $all = @(Start-Peer 'Solo' @('-kart-solo', '-kart-driver', '2', '-kart-vehicle', '3'))
  $c2 = $null
} else {
  $hold = if ($Scenario -eq 'lobby') { @('-kart-lobby-hold', '8') } else { @() }
  $host_ = Start-Peer 'Host' (@('-kart-lan-host', '-kart-autostart', '3', '-kart-driver', '0', '-kart-vehicle', '0') + $hold)
  Start-Sleep -Seconds 4
  $c1 = Start-Peer 'Bot1' (@('-kart-lan-join', '127.0.0.1', '-kart-driver', '1', '-kart-vehicle', '6') + $(if ($Scenario -eq 'lobby') { @('-kart-lobby-press', '2') } else { @() }))
  $c2 = Start-Peer 'Bot2' (@('-kart-lan-join', '127.0.0.1', '-kart-driver', '3', '-kart-vehicle', '4') + $(if ($Scenario -eq 'lobby') { @('-kart-lobby-press', '5') } else { @() }))
  if ($Scenario -eq 'drop') { Start-Sleep -Seconds 22; Stop-Process -Id $c2.Id; "Bot2 killed mid-race" }
  if ($Scenario -eq 'freeze') {
    Add-Type -Namespace Native -Name Proc -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr h);'
    Start-Sleep -Seconds 22; [Native.Proc]::NtSuspendProcess($c2.Handle) | Out-Null; "Bot2 frozen mid-race (port stays open)"
  }
  $all = @($host_, $c1) + $(if ($Scenario -in 'drop', 'freeze') { @() } else { @($c2) })
}
$deadline = (Get-Date).AddSeconds(240)
foreach ($p in $all) { while (-not $p.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 } }
foreach ($p in @($all + $c2 | Where-Object { $_ })) { if (-not $p.HasExited) { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue; "killed $($p.Id) (timeout)" } }
Get-ChildItem $W -Filter *.json | ForEach-Object { "== $($_.Name)"; Get-Content $_.FullName }
Get-ChildItem $W -Filter *.log | ForEach-Object { $hits = Select-String -Path $_.FullName -Pattern 'Exception|\[Online\] race|\[Online\] fun|\[Lobby\] P|error' | Select-Object -First 8; if ($hits) { "-- $($_.Name)"; $hits | ForEach-Object { $_.Line } } }
