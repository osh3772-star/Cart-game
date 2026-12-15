# Local multiplayer on one PC: the game runs windowed (split screen needs real rendering), stand-in phones
# (fake_phones.py) join over wss and drive. -kart-phone-steer-assist lets the autopilot steer each person's kart
# while throttle, drift and item come only from that slot's phone, so a kart only moves if its phone input arrives.
#   full : 2 phones -> P1 and P2 are people, split top/bottom, P3/P4 CPUs; every kart must finish
#   drop : 3 phones, the third disconnects about 10 s into the race -> its kart must pass to a CPU and the race still finish
param([string]$Scenario = 'full', [int]$Laps = 1, [string]$Exe = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Exe) { $Exe = Join-Path $root 'Builds\CartGame\CartGame.exe' }
if (-not (Test-Path $Exe)) { throw "Build the game first (Unity menu Kart > Build game (Windows)): $Exe" }
$W = Join-Path ([IO.Path]::GetTempPath()) "cartgame_local_$Scenario"
if (Test-Path $W) { Remove-Item -Recurse -Force $W }
New-Item -ItemType Directory $W | Out-Null
$phones = if ($Scenario -eq 'drop') { 3 } else { 2 }
$a = @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720', '-kart-local', '-kart-local-phones', "$phones",
       '-kart-phone-steer-assist', '-kart-laps', "$Laps", '-kart-wait-for-cpus', '-kart-results', "`"$W\local.json`"", '-kart-quit',
       '-kart-shot', "`"$W\split.bmp`"", '-kart-shot-delay', '24', '-kart-shot-stay', '-logFile', "`"$W\game.log`"")
$game = Start-Process -FilePath $Exe -ArgumentList $a -PassThru
$py = @("`"$PSScriptRoot\fake_phones.py`"", '--log', "`"$W\game.log`"", '--phones', "$phones", '--seconds', '200') + $(if ($Scenario -eq 'drop') { @('--drop-after', '15') } else { @() })
$fake = Start-Process -FilePath 'python' -ArgumentList $py -PassThru -NoNewWindow -RedirectStandardOutput "$W\phones.txt" -RedirectStandardError "$W\phones.err"
$deadline = (Get-Date).AddSeconds(240)
while (-not $game.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
if (-not $game.HasExited) { Stop-Process -Id $game.Id; "game killed (timeout)" }
if (-not $fake.HasExited) { Stop-Process -Id $fake.Id -ErrorAction SilentlyContinue }
"== phones"; Get-Content "$W\phones.txt"; Get-Content "$W\phones.err" -ErrorAction SilentlyContinue | Select-Object -Last 5
"== results"; if (Test-Path "$W\local.json") { Get-Content "$W\local.json" } else { "no results file" }
"== log"; Select-String -Path "$W\game.log" -Pattern '\[Local\]|\[Phone\]|\[Online\] race|\[Online\] fun|Exception' | Select-Object -First 30 | ForEach-Object { $_.Line }
"== screenshot: $W\split.bmp $(Test-Path "$W\split.bmp")"

