# Every automated check, grouped by game mode (docs: TASK_3MODES.md). Build the game first: Kart > Build game (Windows).
#   single : race_test solo                      (finish)
#   LAN    : race_test full, drop                (sync, CPU takes a dropped player's kart)
#   local  : local_test full, drop               (2+ phones, split screen, finish; phone lost -> CPU)
#   online : relay_test                          (room code create + join; needs the project linked to Unity Cloud with Relay on)
param([string[]]$Only = @('single', 'lan', 'local', 'online'))
$t = $PSScriptRoot
if ('single' -in $Only) { '##### single: solo';  & "$t\race_test.ps1" -Scenario solo  | Select-String 'race end|fun:|Exception|timeout' }
if ('lan' -in $Only)    { '##### LAN: full';     & "$t\race_test.ps1" -Scenario full -Port 7795 | Select-String 'race end|Exception|timeout'
                          '##### LAN: drop';     & "$t\race_test.ps1" -Scenario drop -Port 7760 | Select-String 'race end|takeovers|Exception|timeout' }
if ('local' -in $Only)  { '##### local: full';   & "$t\local_test.ps1" -Scenario full | Select-String 'race end|\[Local\]|Exception|timeout'
                          '##### local: drop';   & "$t\local_test.ps1" -Scenario drop | Select-String 'race end|\[Local\]|dropped|Exception|timeout' }
if ('online' -in $Only) { '##### online: relay'; & "$t\..\online\relay_test.ps1" 2>&1 | Select-Object -Last 12 }
