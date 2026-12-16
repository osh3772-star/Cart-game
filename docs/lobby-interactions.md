# Waiting room and interaction keys

The waiting room (lobby) of local multiplayer and online races now shows the karts of the room on a stage, and
players can greet and react with **interaction keys** from their phone controller. Design source: the design folder's
`LOBBY_INTERACTIONS.md` (spec agreed with the user on 2026-12-12).

## What players see

- **Stage**: the four seats side by side (P1 left), each kart with its driver, over the course's scenery. People show
  the kart they picked; empty seats show the CPU that will take them (picked when the room opens and kept for the race).
  Online rooms with "빈자리 CPU 꺼짐" show the seat as empty.
- **Phone controller**: while the waiting room is open the phone shows six buttons for its character instead of the
  wheel and pedals; when the race starts it switches back. Local: phone P(n) is seat n. Online: phone P1 of each PC is
  that PC's player.
- **A key press**: the character acts it out on every screen (motion + speech bubble + effect) and its voice clip plays
  on every PC's own speakers.
- **Phone page language**: Korean or Japanese, from the phone's language list (Japanese first → Japanese; neither
  listed and time zone Japan → Japanese; otherwise Korean). The 日本語 / 한국어 chip switches and remembers it.
  Japanese buttons show the original lines, Korean ones the Korean dub where it was confirmed.

## Keys (per character: four shared slots + two of its own)

| | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| original1 | 인사 | 기쁨 | 놀람 | 거부 (replaces taunt) | 울먹임 | 먹방 흉내 |
| original2 | 인사 | 기쁨 | 놀람 | 흐뭇 (replaces taunt) | 어떻게든 돼라 | 사진 찍기 |
| original3 | 인사 | 기쁨 | 놀람 | 도발 | 기합 | 랩 |
| original4 | 인사 | 기쁨 | 칭얼 (surprise slot) | 명령 (taunt slot) | 칭찬해 | 활공 자랑 |

Table: `Assets/KartOnline/Runtime/LobbyEmotes.cs` (motion, effect, bubble line, voice clips). The phone page keeps its
ko/ja labels in `StreamingAssets/course03-controller/lobby.js`, in the same order.

The character models have no skeleton, so motions move the whole pilot about its feet (hop, spin, tilt, squash,
tremble, a short glide); the bubble and the effect carry the rest.

## Rules

- Phone controller only (no keyboard or on-screen PC buttons, the user's call on 2026-12-12).
- Waiting room only: presses during the countdown, the race and the results are ignored.
- 1.5 s cooldown per seat (the host enforces it; the phone shows it).
- One voice at a time: the host checks its speakers; a key pressed while a clip still plays only moves. The host
  sends that decision with the key ("ems"), so every PC agrees.
- CPU seats use a random key every 7–14 s, never within 1.5 s of a person's key.

## Network

- Client → host `"em"` (seat, key); host → everyone `"ems"` (seat, character, key, voice yes/no, clip variant).
- The roster carries each empty seat's CPU pick and the host's "empty seats get CPUs" setting.
- `OnlineRace.WireRevision` is 5, so builds from before this change are refused online.
- Phone ↔ game: phone sends `{"type":"emote","key":0..5}`; the game sends `{"type":"lobby","slot","seat","driver","cool"}`
  about five times a second while the room is open (`Course03PhonePad.SetRawState` / `TryTakeEmote`).

## Voice clips (kept out of git)

The clips are cut from broadcast audio, so they are never committed: `Assets/StreamingAssets/lobby-voice/` is in
`.gitignore`. Copy them in on each PC with the design folder's `voice-pack/export_lobby_voice.ps1` (it renames them to
`original1_…` – `original4_…`). A missing clip only silences that key. Two keys have no clip yet and look for
`original1_refuse.wav` and `original3_rap.wav` there. A build made on a PC that has the clips contains them.

After exporting the base pack, run `python Tools/prepare_driver1_voice.py "<path-to-voice-pack>"` with
FFmpeg on PATH. This prepares the Korean sigh, whimper and dash and Japanese greeting locally.
The Japanese laugh from `original1_lobby_puff_02.wav` now plays for joy and wins.
Driver 1 never falls back across languages. Its encyclopedia buttons use the same clips as the lobby.

A check of every clip (cut-offs, lines that do not match the key, background left in) and replacement candidates
is in the design folder: `docs-work/lobby-voice-audit.html`.

## Files

- `Assets/KartOnline/Runtime/OnlineRace.Lobby.cs`: seats, CPU picks, keys, network, the two waiting-room screens.
- `Assets/KartOnline/Runtime/LobbyStage.cs`: the stage (render texture), motions, bubbles and effects, wav loading.
- `Assets/KartOnline/Runtime/LobbyEmotes.cs`: the key table.
- `Assets/Course03/Runtime/Course03PhonePad.cs`: emote messages and lobby states.
- `Assets/StreamingAssets/course03-controller/lobby.js`: the phone's lobby buttons and ko/ja text.

## Tests

- `Tools/tests/lobby_test.ps1`: local multiplayer, two stand-in phones press keys every 4 s in a 22 s waiting room,
  then a 1-lap race. Checks the `[Lobby]` lines, a screenshot of the room, phones back on race states, the finish.
- `Tools/tests/race_test.ps1 -Scenario lobby`: LAN host + 2 clients (headless); the room stays open 8 s and each client
  presses one key; every peer must log both.
- Test flags: `-kart-lobby-hold <s>` (keep the room open before an automatic start), `-kart-lobby-press <1-6>`
  (a headless peer presses one key once seated), `fake_phones.py --emote-every <s>`.
- `GameBuild.Build` takes `-kart-build-out <path.exe>` for a test build that leaves `Builds/CartGame` alone.
