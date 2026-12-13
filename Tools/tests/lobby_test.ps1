# Waiting-room interaction keys (docs/lobby-interactions.md) in local multiplayer, with the built game windowed.
# Two stand-in phones (fake_phones.py) join, see the waiting room ("lobby" states), press a key every 4 s; the room
# stays open -Hold seconds (CPU seats use keys too), then a 1-lap race runs and the phones must be back on race states.
# Checks: [Lobby] lines for both phone seats and a CPU seat, presses inside the 1.5 s cooldown dropped, a screenshot
# of the waiting room, the race finishing.
#   powershell -File lobby_test.ps1 [-Hold 22] [-Exe Builds\LobbyTest\CartGame.exe]
param([int]$Hold = 22, [string]$Exe = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Exe) { $Exe = Join-Path $root 'Builds\CartGame\CartGame.exe' }
if (-not (Test-Path $Exe)) { throw "Build the game first (Unity menu Kart > Build game (Windows)): $Exe" }
$W = Join-Path ([IO.Path]::GetTempPath()) 'cartgame_lobby'
if (Test-Path $W) { Remove-Item -Recurse -Force $W }
New-Item -ItemType Directory $W | Out-Null
$a = @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720', '-kart-local', '-kart-local-phones', '2',
       '-kart-lobby-hold', "$Hold", '-kart-phone-steer-assist', '-kart-laps', '1', '-kart-results', "`"$W\local.json`"", '-kart-quit',
       '-kart-shot', "`"$W\lobby.bmp`"", '-kart-shot-delay', "$([Math]::Max(8, $Hold - 6))", '-kart-shot-stay', '-logFile', "`"$W\game.log`"")
$game = Start-Process -FilePath $Exe -ArgumentList $a -PassThru
$py = @("`"$PSScriptRoot\fake_phones.py`"", '--log', "`"$W\game.log`"", '--phones', '2', '--seconds', "$($Hold + 150)", '--emote-every', '4')
$fake = Start-Process -FilePath 'python' -ArgumentList $py -PassThru -NoNewWindow -RedirectStandardOutput "$W\phones.txt" -RedirectStandardError "$W\phones.err"
$deadline = (Get-Date).AddSeconds($Hold + 200)
while (-not $game.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
if (-not $game.HasExited) { Stop-Process -Id $game.Id; "game killed (timeout)" }
if (-not $fake.HasExited) { Stop-Process -Id $fake.Id -ErrorAction SilentlyContinue }
"== phones"; Get-Content "$W\phones.txt"; Get-Content "$W\phones.err" -ErrorAction SilentlyContinue | Select-Object -Last 5
"== waiting room"
$lines = @(Select-String -Path "$W\game.log" -Pattern '\[Lobby\] P\d' | ForEach-Object { $_.Line })
$lines | Select-Object -First 24
foreach ($seat in 1, 2) { "P$seat keys shown: $(@($lines | Where-Object { $_ -match "\[Lobby\] P$seat " }).Count)" }
"CPU seats keys shown: $(@($lines | Where-Object { $_ -match '\[Lobby\] P[34] ' }).Count)"
"motion only (voice busy): $(@($lines | Where-Object { $_ -match 'motion only' }).Count)"
"== results"; if (Test-Path "$W\local.json") { Get-Content "$W\local.json" } else { "no results file" }
"== log"; Select-String -Path "$W\game.log" -Pattern '\[Local\]|\[Online\] race|Exception|no voice clip' | Select-Object -First 20 | ForEach-Object { $_.Line }
"== screenshot: $W\lobby.bmp $(Test-Path "$W\lobby.bmp")"
