using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using KartUnity.Audio;
using KartUnity.Courses;
using KartUnity.Game;

namespace KartUnity.Online
{
    // The waiting room (Phase.Lobby) of local multiplayer and online races, with the interaction keys of
    // LOBBY_INTERACTIONS.md (summary: docs/lobby-interactions.md).
    //  - Every seat of the room stands on a stage (LobbyStage): people with the kart they picked, empty seats with the
    //    CPU that will take them, picked when the room opens (and kept for the race).
    //  - Keys come only from the phone controller: it shows six buttons while the game sends it "lobby" states
    //    (the user's spec: no keyboard or on-screen PC buttons). Waiting room only: the race and the results ignore them.
    //  - The host accepts a key (1.5 s cooldown per seat), decides whether it gets the speakers (one voice at a time,
    //    first press wins, later ones only move) and sends it to every PC ("ems"). Every screen acts it out on that
    //    character, every PC plays the voice on its own speakers.
    //  - Now and then (7-14 s, not within 1.5 s of a person's key) a CPU seat uses a key too, so the room looks alive.
    public partial class OnlineRace
    {
        LobbyStage stage;
        Texture2D lobbyScenery;
        List<int> lobbyHumans;
        readonly double[] lastEmote = Enumerable.Repeat(-100.0, 8).ToArray();   // host: last key accepted per seat
        readonly double[] lastPress = Enumerable.Repeat(-100.0, 8).ToArray();   // this PC: last key pressed per seat
        readonly int[] cpuDriver = new int[8], cpuVehicle = new int[8], cpuPaint = new int[8];
        readonly bool[] cpuRolled = new bool[8];
        double nextCpuEmote = -1, lastHumanEmote = -100;
        bool cpuSeatsShown = true;          // clients: the host's "empty seats get CPUs" setting, from the roster
        int emotesShown;
        static string CpuLevelName(int i) => i == 0 ? GameLoc.T("쉬움", "かんたん") : i == 1 ? GameLoc.T("보통", "ふつう") : GameLoc.T("어려움", "むずかしい");

        struct Seat { public bool shown, person, cpu, me; public int driver, vehicle, paint; public string name, note; }

        int Seats => Mathf.Min(maxSlots, LobbyStage.Columns);

        bool PersonSeat(int i) => mode == GameMode.Local ? (lobbyHumans ?? LocalHumans()).Contains(i) : slots[i].owner != NoOwner;

        Seat SeatOf(int i)
        {
            var seat = new Seat();
            if (i < 0 || i >= Seats) return seat;
            if (mode == GameMode.Local && (lobbyHumans ?? LocalHumans()).Contains(i))
            {
                seat.shown = seat.person = true; seat.me = i == 0;
                seat.driver = localDriver[i]; seat.vehicle = localVehicle[i];
                seat.paint = PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
                seat.name = KartRoster.DriverNames[seat.driver]; seat.note = DeviceLabel(i);
                return seat;
            }
            if (mode != GameMode.Local && slots[i].owner != NoOwner)
            {
                var s = slots[i];
                seat.shown = seat.person = true; seat.me = i == localSlot;
                seat.driver = Mathf.Clamp(s.driver, 0, KartRoster.DriverNames.Length - 1); seat.vehicle = Mathf.Clamp(s.vehicle, 0, KartRoster.VehicleNames.Length - 1); seat.paint = s.paint;
                seat.name = s.name + (seat.me ? GameLoc.T("  (나)", "  (自分)") : ""); seat.note = KartLabel(s);
                return seat;
            }
            bool cpus = mode == GameMode.Local || (IsHost ? fillWithCpu : cpuSeatsShown);
            if (!cpus || !cpuRolled[i]) return seat;
            seat.shown = seat.cpu = true;
            seat.driver = cpuDriver[i]; seat.vehicle = cpuVehicle[i]; seat.paint = cpuPaint[i];
            seat.name = KartRoster.DriverNames[seat.driver];
            seat.note = mode == GameMode.Local ? "CPU · " + CpuLevelName(Mathf.Clamp(GameSession.CpuLevel, 0, 2)) : "CPU";
            return seat;
        }

        // Host: picks a CPU for every empty seat (characters nobody else has), keeping earlier picks unless a person
        // took that character since. True when something changed.
        bool RollCpuSeats()
        {
            bool changed = false;
            var taken = new HashSet<int>();
            for (int i = 0; i < Seats; i++) if (PersonSeat(i)) taken.Add(mode == GameMode.Local ? localDriver[i] : slots[i].driver);
            for (int i = 0; i < Seats; i++)
            {
                if (PersonSeat(i)) continue;
                if (cpuRolled[i] && !taken.Contains(cpuDriver[i])) { taken.Add(cpuDriver[i]); continue; }
                int dc = KartRoster.DriverNames.Length;
                var free = Enumerable.Range(0, dc).Where(d => !taken.Contains(d)).ToList();
                cpuDriver[i] = free.Count > 0 ? free[dice.Next(free.Count)] : dice.Next(dc);
                cpuVehicle[i] = dice.Next(KartRoster.VehicleNames.Length);
                cpuPaint[i] = PaintInt(KartRoster.PaintPresets[dice.Next(KartRoster.PaintPresets.Length)]);
                cpuRolled[i] = true; taken.Add(cpuDriver[i]); changed = true;
            }
            return changed;
        }

        // The CPU that takes empty seat i when the race starts: the one shown in the waiting room, if still free.
        bool LobbyCpu(int i, out int driver, out int vehicle, out int paint)
        {
            driver = vehicle = paint = 0;
            if (i >= cpuRolled.Length || !cpuRolled[i]) return false;
            int d = cpuDriver[i];
            if (slots.Any(s => s.Active && s.driver == d)) return false;
            driver = d; vehicle = cpuVehicle[i]; paint = cpuPaint[i];
            return true;
        }

        // Every frame while the waiting room is open (local multiplayer and online only).
        void LobbyTick()
        {
            if (!stage) stage = LobbyStage.Create(catalog, racerPrefab);
            stage.SetLive(true);
            if (mode == GameMode.Local) lobbyHumans = LocalHumans();
            int nowPeople = mode == GameMode.Local ? lobbyHumans.Count : slots.Count(s => s.owner != NoOwner);
            if (prevLobbyCount > 0 && nowPeople > prevLobbyCount) KartAudio.PlaySfx(KartAudio.Clips?.lobbyJoin, 0.80f);
            prevLobbyCount = nowPeople;
            if (IsHost && RollCpuSeats() && mode == GameMode.Online) BroadcastRoster();
            for (int i = 0; i < Seats; i++)
            {
                var seat = SeatOf(i);
                stage.SetSeat(i, seat.shown, seat.driver, seat.vehicle, seat.paint);
            }
            LobbyKeys();
            if (IsHost) CpuEmotes();
        }

        void LobbyReset()
        {
            for (int i = 0; i < cpuRolled.Length; i++) cpuRolled[i] = false;   // fresh CPUs for every round
            nextCpuEmote = -1;
        }

        // The race begins: the stage sleeps, and phones not driving a kart stop showing the lobby buttons.
        void LobbyClosed()
        {
            if (stage) stage.SetLive(false);
            if (!phone) return;
            for (int p = 1; p <= Course03PhonePad.MaxSlots; p++)
                phone.SetRawState(p, "{\"type\":\"state\",\"slot\":" + p + ",\"item\":\"\",\"itemReady\":false,\"drift\":0,\"boost\":false}");
        }

        bool lobbyTestPressed;

        void LobbyKeys()
        {
            // -kart-lobby-press <1-6>: a headless test peer presses that key once its player has a seat.
            int mine = mode == GameMode.Local ? 0 : localSlot;
            if (!lobbyTestPressed && mine >= 0 && int.TryParse(Arg("-kart-lobby-press"), out int testKey)) { lobbyTestPressed = true; PressEmote(mine, testKey - 1); }
            if (!phone) return;
            // Local: phone P(n) is seat n. Online: phone P1 is this PC's player; other phones have no seat here.
            for (int p = 1; p <= Course03PhonePad.MaxSlots; p++)
            {
                int slot = mode == GameMode.Local ? p - 1 : p == 1 ? localSlot : -1;
                while (phone.TryTakeEmote(p, out int key)) PressEmote(slot, key);
                var seat = SeatOf(slot);
                double cool = slot >= 0 && slot < Seats ? Math.Max(0, LobbyEmotes.Cooldown - (LocalNow - lastPress[slot])) : 0;
                phone.SetRawState(p, "{\"type\":\"lobby\",\"slot\":" + p + ",\"seat\":" + (slot + 1) + ",\"driver\":" + (seat.person ? seat.driver : -1) +
                                     ",\"cool\":" + cool.ToString("0.00", CultureInfo.InvariantCulture) + "}");
            }
        }

        void PressEmote(int slot, int key)
        {
            if (State != Phase.Lobby || slot < 0 || slot >= Seats || key < 0 || key >= LobbyEmotes.Keys) return;
            if (LocalNow - lastPress[slot] < LobbyEmotes.Cooldown) return;
            lastPress[slot] = LocalNow;
            if (IsHost) HostEmote(slot, key, true);
            else if (Net && Net.IsConnectedClient) ToHost("em", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)key); });
        }

        void HostEmote(int slot, int key, bool person)
        {
            if (State != Phase.Lobby || slot < 0 || slot >= Seats || key < 0 || key >= LobbyEmotes.Keys) return;
            var seat = SeatOf(slot);
            if (!seat.shown || (person && !seat.person)) return;
            if (LocalNow - lastEmote[slot] < LobbyEmotes.Cooldown - .1) return;    // a little slack for the sender's own clock
            lastEmote[slot] = LocalNow;
            if (person) lastHumanEmote = LocalNow;
            // First human wins, but a human press can always interrupt an ambient CPU voice so players never hear silence.
            bool voice = !stage || stage.VoiceFree || (person && !stage.VoiceIsHuman);
            if (voice && stage) stage.MarkVoiceOwner(person);
            int driver = seat.driver, variant = dice.Next(256);
            ToClients("ems", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)driver); w.WriteValueSafe((byte)key); w.WriteValueSafe(voice); w.WriteValueSafe((byte)variant);
            });
            ShowEmote(slot, driver, key, voice, variant);
        }

        void ShowEmote(int slot, int driver, int key, bool voice, int variant)
        {
            if (State != Phase.Lobby || slot >= LobbyStage.Columns) return;
            emotesShown++;
            string who = KartRoster.DriverNames[Mathf.Clamp(driver, 0, KartRoster.DriverNames.Length - 1)];
            Debug.Log($"[Lobby] P{slot + 1} {who} key {key + 1} {LobbyEmotes.Get(driver, key).label}{(voice ? "" : " (motion only)")}");
            if (!stage) stage = LobbyStage.Create(catalog, racerPrefab);
            stage.Play(slot, driver, key, voice, variant);
        }

        void CpuEmotes()
        {
            if (nextCpuEmote < 0) { nextCpuEmote = LocalNow + 5 + dice.NextDouble() * 5; return; }
            if (LocalNow < nextCpuEmote) return;
            nextCpuEmote = LocalNow + 7 + dice.NextDouble() * 7;
            if (LocalNow - lastHumanEmote < LobbyEmotes.Cooldown) return;   // never talk over a person
            var cpus = Enumerable.Range(0, Seats).Where(i => SeatOf(i).cpu).ToList();
            if (cpus.Count > 0) HostEmote(cpus[dice.Next(cpus.Count)], dice.Next(LobbyEmotes.Keys), false);
        }

        void RegisterLobbyHandlers(CustomMessagingManager m)
        {
            m.RegisterNamedMessageHandler("em", (sender, r) =>
            {
                Heard(sender); r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte key);
                if (Owns(sender, slot)) HostEmote(slot, key, true);
            });
            m.RegisterNamedMessageHandler("ems", (sender, r) =>
            {
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte driver); r.ReadValueSafe(out byte key); r.ReadValueSafe(out bool voice); r.ReadValueSafe(out byte variant);
                ShowEmote(slot, driver, key, voice, variant);
            });
        }

        // ------------------------------------------------------------------ screens
        void DrawStageCard(Rect card)
        {
            GameUi.Fill(new Rect(card.x, card.y + 6, card.width, card.height), new Color(0, 0, 0, .12f), 22);
            GameUi.Fill(card, Color.white, 22);
            var view = new Rect(card.x, card.y, card.width, card.width / LobbyStage.Aspect);
            if (!lobbyScenery) lobbyScenery = Resources.Load<Texture2D>("Scenery/" + CourseId);
            if (lobbyScenery) GUI.DrawTexture(view, lobbyScenery, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(22, 22, 0, 0));
            else GameUi.Fill(view, new Color(.8f, .92f, .96f), 22);
            if (stage) stage.Draw(view);
            for (int i = 0; i < Seats; i++)
            {
                var seat = SeatOf(i);
                float cx = LobbyStage.ColumnX(view, i), w = card.width / LobbyStage.Columns - 12;
                if (!seat.shown)
                {
                    GameUi.Fill(new Rect(cx - 70, view.center.y - 26, 140, 52), new Color(1, 1, 1, .72f), 26);
                    GameUi.Text(new Rect(cx - 70, view.center.y - 26, 140, 52), GameLoc.T("빈자리", "空席"), 17, GameUi.Muted, true, TextAnchor.MiddleCenter);
                }
                var plate = new Rect(cx - w / 2, view.yMax + 8, w, card.yMax - view.yMax - 16);
                GameUi.Fill(plate, seat.me ? new Color(.85f, .97f, .95f) : GameUi.Card, 12);
                GameUi.Fill(new Rect(plate.x + 9, plate.center.y - 15, 30, 30), KartRoster.SlotColors[i % 4], 15);
                GameUi.Text(new Rect(plate.x + 9, plate.center.y - 15, 30, 30), $"P{i + 1}", 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (!seat.shown) { GameUi.Text(new Rect(plate.x + 48, plate.y, plate.width - 52, plate.height), mode == GameMode.Online && !(IsHost ? fillWithCpu : cpuSeatsShown) ? GameLoc.T("빈자리", "空席") : GameLoc.T("빈자리 · CPU", "空席 · CPU"), 14, GameUi.Muted); continue; }
                GameUi.Text(new Rect(plate.x + 48, plate.y + 4, plate.width - 52, 24), seat.name, 15, GameUi.Ink, true);
                GameUi.Text(new Rect(plate.x + 48, plate.y + 27, plate.width - 52, 20), seat.note ?? "", 12, seat.cpu ? GameUi.Muted : new Color(.2f, .45f, .5f));
            }
        }

        static bool Stepper(Rect r, string value, out int step)
        {
            step = 0;
            GameUi.Fill(r, Color.white, 10);
            GameUi.Text(new Rect(r.x + 32, r.y, r.width - 64, r.height), value, 14, GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (GameUi.Button(new Rect(r.x + 3, r.y + 3, 28, r.height - 6), "‹", GameUi.Card, GameUi.Ink, 17, true, 8)) step = -1;
            if (GameUi.Button(new Rect(r.xMax - 31, r.y + 3, 28, r.height - 6), "›", GameUi.Card, GameUi.Ink, 17, true, 8)) step = 1;
            return step != 0;
        }

        static string LobbyRules => GameLoc.T("인터랙션은 휴대폰 컨트롤러 버튼으로, 대기방에서만  ·  같은 사람은 1.5초마다  ·  목소리는 한 번에 하나(먼저 누른 사람)", "インタラクションはスマホコントローラーのボタンで待機室のみ  ·  同じ人は1.5秒ごと  ·  ボイスは1つずつ（先着）");

        void DrawLocalLobby()
        {
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), new Color(.89f, .95f, .97f, .97f));
            GameUi.Text(new Rect(40, 16, 700, 40), GameLoc.T("대기방  ·  로컬 멀티", "待機室  ·  ローカルマルチ"), 28, GameUi.Ink, true);
            GameUi.Text(new Rect(40, 54, 880, 24), GameLoc.T("휴대폰으로 QR을 찍으면 빈자리에 들어갑니다. 대기방에서는 휴대폰 버튼으로 인사하고 감정을 표현할 수 있어요.", "スマホでQRを読み取ると空席に入れます。待機室ではスマホボタンで挨拶やエモートができます。"), 14, GameUi.Muted);
            KartAudioUi.DrawVoiceLangRow(944f, 22f, 296f, 34f, playPreview: true, previewDriver: localDriver[0]);
            var card = new Rect(40, 88, 880, 382);
            DrawStageCard(card);
            int nd = KartRoster.DriverNames.Length;
            int nv = KartRoster.VehicleNames.Length;
            for (int i = 0; i < Seats; i++)
            {
                float cw = card.width / LobbyStage.Columns - 12, cx = card.x + i * card.width / LobbyStage.Columns + 6, y = card.yMax + 12;
                if (!SeatOf(i).person)
                {
                    GameUi.Fill(new Rect(cx, y, cw, 74), new Color(1, 1, 1, .55f), 12);
                    GameUi.Text(new Rect(cx, y, cw, 74), GameLoc.T("휴대폰을 연결하면 참가", "スマホを接続すると参加"), 13, GameUi.Muted, false, TextAnchor.MiddleCenter);
                    continue;
                }
                if (Stepper(new Rect(cx, y, cw, 34), KartRoster.DriverNames[localDriver[i]], out int dd)) { localDriver[i] = (localDriver[i] + dd + nd) % nd; KartAudio.PlayUiSelect(); }
                if (Stepper(new Rect(cx, y + 40, cw, 34), KartRoster.VehicleNames[localVehicle[i]], out int dv)) { localVehicle[i] = (localVehicle[i] + dv + nv) % nv; KartAudio.PlayUiSelect(); }
            }
            GameUi.Text(new Rect(40, 576, 880, 22), LobbyRules, 13, GameUi.Muted);

            // Right column: the QR, options, start.
            float qx = 944, qw = 296;
            GameUi.Fill(new Rect(qx, 94, qw, 376), new Color(0, 0, 0, .12f), 22);
            GameUi.Fill(new Rect(qx, 88, qw, 376), Color.white, 22);
            if (phone && phone.Qr) GUI.DrawTexture(new Rect(qx + (qw - 200) / 2, 102, 200, 200), phone.Qr);
            GameUi.Text(new Rect(qx + 10, 306, qw - 20, 22), phone && phone.Running ? phone.Address : GameLoc.T("휴대폰 서버 꺼짐", "スマホサーバー停止中"), 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(qx + 10, 328, qw - 20, 20), GameLoc.T("같은 와이파이 · 경고 화면은 고급 > 계속", "同じWi-Fi · 警告画面は詳細設定 > 続行"), 12, GameUi.Muted, false, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(qx + 10, 354, qw - 20, 26), GameLoc.T($"연결된 휴대폰 {(phone ? phone.ConnectedCount : 0)}대", $"接続中のスマホ {(phone ? phone.ConnectedCount : 0)}台"), 16, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(qx + 16, 386, qw - 32, 70), GameLoc.T("휴대폰 버튼을 누르면 화면의 캐릭터가\n움직이고 PC 스피커로 목소리가 나와요", "スマホボタンを押すと画面のキャラが\n動き、PCスピーカーからボイスが出ます"), 12, GameUi.Muted, false, TextAnchor.UpperCenter);
            GameUi.Text(new Rect(qx, 482, 70, 34), GameLoc.T("바퀴 수", "周回数"), 15, GameUi.Ink, true);
            int[] lapChoices = { 1, 3, 5 };
            for (int i = 0; i < lapChoices.Length; i++)
                if (GameUi.Button(new Rect(qx + 76 + i * 52, 483, 46, 32), lapChoices[i].ToString(), laps == lapChoices[i] ? GameUi.Ink : Color.white, laps == lapChoices[i] ? Color.white : GameUi.Ink, 15)) { laps = lapChoices[i]; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(qx, 526, qw, 38), keyboard2 ? GameLoc.T("키보드 2P 빼기", "キーボード2Pを外す") : GameLoc.T("키보드 2P 참가 (방향키)", "キーボード2P参加 (矢印キー)"), keyboard2 ? GameUi.Ink : Color.white, keyboard2 ? Color.white : GameUi.Ink, 14)) { keyboard2 = !keyboard2; KartAudio.PlayUiClick(); }
            int people = LocalHumans().Count;
            if (GameUi.Button(new Rect(qx, 574, qw, 52), GameLoc.T($"레이스 시작  ·  {people}명 + CPU {Seats - people}", $"レース開始  ·  {people}人 + CPU {Seats - people}"), GameUi.Sun, GameUi.Ink, 18)) { KartAudio.PlayUiStart(); StartRace(); }
            if (GameUi.Button(new Rect(qx, 634, qw, 40), GameLoc.T("‹  메인 메뉴", "‹  メインメニュー"), Color.white, GameUi.Ink, 15)) { KartAudio.PlayUiBack(); QuitToMenu(); }
        }

        void DrawLobby()
        {
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), new Color(.89f, .95f, .97f, .97f));
            GameUi.Text(new Rect(40, 16, 700, 40), GameLoc.T("대기방  ·  온라인", "待機室  ·  オンライン"), 28, GameUi.Ink, true);
            string sub = IsHost ? GameLoc.T("참가한 사람이 여기 나란히 섭니다. 휴대폰 컨트롤러를 연결하면 버튼으로 인사하고 감정을 표현할 수 있어요.", "参加者がここに並びます。スマホコントローラーを接続するとボタンで挨拶やエモートができます。")
                       : localSlot >= 0 ? GameLoc.T($"{laps}바퀴  ·  호스트가 시작하기를 기다리는 중...", $"{laps}周  ·  ホストの開始を待機中...") : GameLoc.T("레이스 진행 중: 끝나면 다음 판부터 자리에 들어갑니다", "レース進行中：終了後、次のレースから参加できます");
            GameUi.Text(new Rect(40, 54, 880, 24), sub, 14, GameUi.Muted);
            int previewDrv = localSlot >= 0 && localSlot < slots.Length ? slots[localSlot].driver : GameSession.Driver;
            KartAudioUi.DrawVoiceLangRow(944f, 22f, 296f, 34f, playPreview: true, previewDriver: previewDrv);
            var card = new Rect(40, 88, 880, 382);
            DrawStageCard(card);
            GameUi.Text(new Rect(40, 488, 880, 22), LobbyRules + GameLoc.T("  ·  소리는 각 PC 스피커로", "  ·  音声は各PCスピーカーから"), 13, GameUi.Muted);
            if (!string.IsNullOrEmpty(Status) && !IsHost) GameUi.Text(new Rect(40, 516, 880, 24), Status, 14, GameUi.Ink);

            float qx = 944, qw = 296;
            GameUi.Fill(new Rect(qx, 94, qw, 140), new Color(0, 0, 0, .12f), 22);
            GameUi.Fill(new Rect(qx, 88, qw, 140), Color.white, 22);
            if (JoinCode != null)
            {
                GameUi.Text(new Rect(qx + 22, 100, qw - 44, 22), GameLoc.T("참가 코드", "参加コード"), 14, GameUi.Muted, true);
                GameUi.Text(new Rect(qx + 22, 122, qw - 44, 52), JoinCode, 38, GameUi.Ink, true);
                if (GameUi.Button(new Rect(qx + 22, 180, 120, 34), GameLoc.T("코드 복사", "コードコピー"), GameUi.Card, GameUi.Ink, 14)) GUIUtility.systemCopyBuffer = JoinCode;
                if (GameUi.Button(new Rect(qx + 152, 180, 122, 34), GameLoc.T("초대 복사", "招待コピー"), GameUi.Mint, GameUi.Ink, 14)) GUIUtility.systemCopyBuffer = JoinCode + "/" + CourseId;
            }
            else
            {
                GameUi.Text(new Rect(qx + 22, 100, qw - 44, 22), GameLoc.T("같은 와이파이에서 IP로 참가", "同じWi-FiからIPで参加"), 14, GameUi.Muted, true);
                GameUi.Text(new Rect(qx + 22, 126, qw - 44, 52), IsHost ? Course03PhonePad.LanAddress() : "LAN", 28, GameUi.Ink, true);
            }
            GameUi.Fill(new Rect(qx, 250, qw, 220), new Color(0, 0, 0, .12f), 22);
            GameUi.Fill(new Rect(qx, 244, qw, 220), Color.white, 22);
            if (phone && phone.Qr) GUI.DrawTexture(new Rect(qx + 16, 258, 132, 132), phone.Qr);
            GameUi.Text(new Rect(qx + 158, 262, qw - 170, 120), GameLoc.T("휴대폰 컨트롤러\n\n대기방에서는\n인터랙션 버튼,\n레이스에서는 핸들", "スマホコントローラー\n\n待機室では\nインタラクションボタン、\nレースではハンドル"), 13, GameUi.Ink, false, TextAnchor.UpperLeft);
            GameUi.Text(new Rect(qx + 16, 398, qw - 32, 20), phone && phone.Running ? phone.Address : GameLoc.T("휴대폰 서버 꺼짐", "スマホサーバー停止中"), 12, GameUi.Muted, true);
            GameUi.Text(new Rect(qx + 16, 420, qw - 32, 22), phone && phone.ConnectedCount > 0 ? GameLoc.T("휴대폰 연결됨", "スマホ接続済み") : GameLoc.T("같은 와이파이에서 QR을 찍으세요", "同じWi-FiでQRを読み取ってください"), 12, GameUi.Muted);
            if (IsHost)
            {
                GameUi.Text(new Rect(qx, 482, 70, 34), GameLoc.T("바퀴 수", "周回数"), 15, GameUi.Ink, true);
                int[] choices = { 1, 2, 3, 5 };
                for (int i = 0; i < choices.Length; i++)
                    if (GameUi.Button(new Rect(qx + 74 + i * 52, 483, 46, 32), choices[i].ToString(), laps == choices[i] ? GameUi.Ink : Color.white, laps == choices[i] ? Color.white : GameUi.Ink, 15) && laps != choices[i]) { laps = choices[i]; BroadcastRoster(); }
                if (GameUi.Button(new Rect(qx, 526, qw, 38), fillWithCpu ? GameLoc.T("빈자리 CPU  켜짐", "空席CPU  ON") : GameLoc.T("빈자리 CPU  꺼짐", "空席CPU  OFF"), fillWithCpu ? GameUi.Mint : Color.white, GameUi.Ink, 14)) { fillWithCpu = !fillWithCpu; BroadcastRoster(); }
                if (GameUi.Button(new Rect(qx, 574, qw, 52), GameLoc.T("레이스 시작", "レース開始"), GameUi.Sun, GameUi.Ink, 20)) { KartAudio.PlayUiStart(); StartRace(); }
            }
            if (GameUi.Button(new Rect(qx, 634, qw, 40), GameLoc.T("나가기", "退出"), Color.white, GameUi.Ink, 15)) { KartAudio.PlayUiBack(); Leave(); }
        }
    }
}
