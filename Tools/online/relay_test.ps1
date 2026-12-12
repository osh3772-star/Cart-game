# Internet (Unity Relay) race on one PC: a host bot creates a room and writes its join code to a file,
# a client bot joins with that code. Each peer signs in anonymously with its own profile.
param([int]$Laps = 1)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\..\Builds\CartGame\CartGame.exe'   # Unity menu Kart > Build game (Windows); the project must be linked to Unity Cloud with Relay on
$W = Join-Path ([IO.Path]::GetTempPath()) 'kart_online_relay'
if (Test-Path $W) { Remove-Item -Recurse -Force $W }
New-Item -ItemType Directory $W | Out-Null
$code = "$W\code.txt"
function Start-Peer($name, [string[]]$extra) {
  $a = @('-batchmode', '-nographics', '-kart-bot', '-kart-laps', "$Laps", '-kart-name', $name, '-kart-profile', "relay$name",
         '-kart-results', "`"$W\$name.json`"", '-kart-quit', '-logFile', "`"$W\$name.log`"") + $extra
  Start-Process -FilePath $exe -ArgumentList $a -PassThru
}
$host_ = Start-Peer 'Host' @('-kart-relay-host', '-kart-autostart', '2', '-kart-code-file', "`"$code`"")
$deadline = (Get-Date).AddSeconds(40)
while (-not (Test-Path $code) -and -not $host_.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
if (-not (Test-Path $code)) { "no join code (room not created)"; Select-String -Path "$W\Host.log" -Pattern '\[Online\]|Exception|Relay|Authentication' | Select-Object -First 8 | ForEach-Object { $_.Line }; Stop-Process -Id $host_.Id -ErrorAction SilentlyContinue; exit 1 }
"join code: " + (Get-Content $code)
$client = Start-Peer 'Guest' @('-kart-relay-join', "@$code")
$deadline = (Get-Date).AddSeconds(180)
foreach ($p in @($host_, $client)) { while (-not $p.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 } }
foreach ($p in @($host_, $client)) { if (-not $p.HasExited) { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue; "killed $($p.Id) (timeout)" } }
Get-ChildItem $W -Filter *.json | ForEach-Object { "== $($_.Name)"; Get-Content $_.FullName }
Get-ChildItem $W -Filter *.log | ForEach-Object { "-- $($_.Name)"; Select-String -Path $_.FullName -Pattern '\[Online\]|Exception' | Select-Object -First 8 | ForEach-Object { $_.Line } }
