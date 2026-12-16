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
    // LOBBY_INTERACTIONS.md (summary: docs/lobby-interactions.md) plus live kart customization, ready state,
    // course info/switching, split-screen preview, and storybook UI polish.
    //  - Every seat of the room stands on a stage (LobbyStage): people with the kart they picked, empty seats with the
    //    CPU that will take them, picked when the room opens (and kept for the race).
    //  - Interaction keys come from the phone controller while the game sends it "lobby" states (waiting room only).
    //  - Online players can live-customize driver, vehicle & paint and toggle Ready right inside the waiting room.
    public partial class OnlineRace
    {
        LobbyStage stage;
        Texture2D lobbyScenery, lobbyCourseSymbol;
        List<int> lobbyHumans;
        readonly double[] lastEmote = Enumerable.Repeat(-100.0, 8).ToArray();   // host: last key accepted per seat
        readonly double[] lastPress = Enumerable.Repeat(-100.0, 8).ToArray();   // this PC: last key pressed per seat
        readonly int[] cpuDriver = new int[8], cpuVehicle = new int[8], cpuPaint = new int[8];
        readonly bool[] cpuRolled = new bool[8];
        readonly int[] localPaint = new int[4];
        byte readyMask;                     // bit i = seat i toggled Ready in Online lobby
        bool showLobbySound;
        double nextCpuEmote = -1, lastHumanEmote = -100;
        bool cpuSeatsShown = true;          // clients: the host's "empty seats get CPUs" setting, from the roster
        int emotesShown;
        static string CpuLevelName(int i) => i == 0 ? GameLoc.T("쉬움", "かんたん") : i == 1 ? GameLoc.T("보통", "ふつう") : GameLoc.T("어려움", "むずかしい");

        struct Seat { public bool shown, person, cpu, me, ready, host; public int driver, vehicle, paint; public string name, note; }

        int Seats => Mathf.Min(maxSlots, LobbyStage.Columns);

        bool PersonSeat(int i) => mode == GameMode.Local ? (lobbyHumans ?? LocalHumans()).Contains(i) : slots[i].owner != NoOwner;

        bool IsSeatReady(int i) => (readyMask & (1 << i)) != 0;

        Seat SeatOf(int i)
        {
            var seat = new Seat();
            if (i < 0 || i >= Seats) return seat;
            if (mode == GameMode.Local && (lobbyHumans ?? LocalHumans()).Contains(i))
            {
                seat.shown = seat.person = true; seat.me = i == 0; seat.ready = true;
                seat.driver = localDriver[i]; seat.vehicle = localVehicle[i];
                seat.paint = localPaint[i] != 0 ? localPaint[i] : PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
                seat.name = KartRoster.DriverNames[seat.driver]; seat.note = DeviceLabel(i);
                return seat;
            }
            if (mode != GameMode.Local && slots[i].owner != NoOwner)
            {
                var s = slots[i];
                seat.shown = seat.person = true; seat.me = i == localSlot; seat.host = i == 0;
                seat.ready = seat.host || IsSeatReady(i);
                seat.driver = Mathf.Clamp(s.driver, 0, KartRoster.DriverNames.Length - 1); seat.vehicle = Mathf.Clamp(s.vehicle, 0, KartRoster.VehicleNames.Length - 1); seat.paint = s.paint;
                seat.name = s.name + (seat.me ? GameLoc.T(" (나)", " (自分)") : ""); seat.note = KartLabel(s);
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
            if (mode == GameMode.Local) { AssignLocalPhones(); lobbyHumans = LocalHumans(); }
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
            lobbyFocus = 0;   // the lobby reopens on its first row, not on a map/laps row from the last visit
            for (int i = 0; i < cpuRolled.Length; i++) cpuRolled[i] = false;   // fresh CPUs for every round
            readyMask = 1; // host P1 is always ready by default
            showLobbySound = false;
            nextCpuEmote = -1;
        }

        // The race begins: the stage sleeps, and phones not driving a kart stop showing the lobby buttons.
        void LobbyClosed()
        {
            showLobbySound = false;
            if (stage) stage.SetLive(false);
            if (!phone) return;
            for (int p = 1; p <= Course03PhonePad.MaxSlots; p++)
                phone.SetRawState(p, "{\"type\":\"state\",\"slot\":" + p + ",\"item\":\"\",\"itemReady\":false,\"drift\":0,\"boost\":false}");
        }

        bool lobbyTestPressed;

        // Online host only: phones P2+ on this PC claim free seats of their own. The host then
        // simulates those karts from phone input and relays their states like CPU slots, so the
        // phone gets lobby reactions and drives in the race. Phones on a guest PC cannot claim
        // seats (the host owns the roster); the phone page and QR card say so instead of
        // promising a seat from the next race. P1 keeps mapping to this PC's own seat.
        int HostPhoneSeat(int p)
        {
            if (!Net) return -1;
            for (int i = 0; i < Seats; i++)
                if (slots[i].seatPhone == p && slots[i].owner == Net.LocalClientId) return i;
            return -1;
        }

        void HostPhoneSeats()
        {
            if (!IsHost || mode != GameMode.Online || !phone || !Net) return;
            bool changed = false;
            for (int i = 0; i < Seats; i++)
            {
                var s = slots[i];
                if (s.seatPhone <= 0) continue;
                if (s.owner == Net.LocalClientId && PhoneOn(s.seatPhone - 1)) continue;
                s.seatPhone = 0; s.local = false; s.keys = KeyScheme.All;   // phone left, or the seat was taken over/reassigned since
                if (s.owner == Net.LocalClientId && i != localSlot) { s.owner = NoOwner; s.cpu = false; s.name = ""; readyMask &= (byte)~(1 << i); }
                changed = true;
            }
            for (int p = 2; p <= Course03PhonePad.MaxSlots; p++)
            {
                if (!PhoneOn(p - 1) || HostPhoneSeat(p) >= 0) continue;
                int seat = -1;
                if (p - 1 < Seats && slots[p - 1].owner == NoOwner && !slots[p - 1].cpu) seat = p - 1;
                else for (int i = 0; i < Seats; i++) if (slots[i].owner == NoOwner && !slots[i].cpu) { seat = i; break; }
                if (seat < 0) continue;   // room full: this phone stays seatless and its page says why
                var s = slots[seat];
                int driver, vehicle, paint;
                if (cpuRolled[seat] && !slots.Any(x => x.Active && x.driver == cpuDriver[seat]))
                { driver = cpuDriver[seat]; vehicle = cpuVehicle[seat]; paint = cpuPaint[seat]; }
                else
                {
                    driver = seat % KartRoster.DriverNames.Length;
                    for (int d = 0; d < KartRoster.DriverNames.Length; d++)
                        if (!slots.Any(x => x.Active && x.driver == d)) { driver = d; break; }
                    vehicle = cpuRolled[seat] ? cpuVehicle[seat] : 0;
                    paint = cpuRolled[seat] ? cpuPaint[seat] : PaintInt(KartRoster.PaintPresets[seat * 2 % KartRoster.PaintPresets.Length]);
                }
                s.owner = Net.LocalClientId; s.cpu = false; s.local = true; s.seatPhone = p; s.keys = KeyScheme.None;
                s.driver = driver; s.vehicle = vehicle; s.paint = paint; s.phoneSeen = true; s.phoneLost = -1;
                s.name = KartRoster.DriverNames[driver] + GameLoc.T($" · 폰 P{p}", $" · スマホP{p}");
                changed = true;
            }
            if (changed) BroadcastRoster();
        }

        void LobbyKeys()
        {
            // -kart-lobby-press <1-6>: a headless test peer presses that key once its player has a seat.
            int mine = mode == GameMode.Local ? 0 : localSlot;
            if (!lobbyTestPressed && mine >= 0 && int.TryParse(Arg("-kart-lobby-press"), out int testKey)) { lobbyTestPressed = true; PressEmote(mine, testKey - 1); }
            if (!phone) return;
            if (IsHost && mode == GameMode.Online) HostPhoneSeats();
            // Local: use the assigned seat. Online: P1 is this PC's player; P2+ get a host-claimed seat on the host PC only.
            for (int p = 1; p <= Course03PhonePad.MaxSlots; p++)
            {
                int slot = mode == GameMode.Local ? LocalPhoneSeat(p) : p == 1 ? localSlot : IsHost ? HostPhoneSeat(p) : -1;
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

        bool HostEmote(int slot, int key, bool person)
        {
            if (State != Phase.Lobby || slot < 0 || slot >= Seats || key < 0 || key >= LobbyEmotes.Keys) return false;
            var seat = SeatOf(slot);
            if (!seat.shown || (person && !seat.person)) return false;
            if (LocalNow - lastEmote[slot] < LobbyEmotes.Cooldown - .1) return false;    // a little slack for the sender's own clock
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
            return true;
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

        // Online lobby live customization & ready toggle (additive messages — keeps WireRevision = 6 compatible).
        void RequestOnlineKartChange(int driver, int vehicle, int paint)
        {
            if (State != Phase.Lobby || localSlot < 0 || localSlot >= Seats) return;
            int nd = KartRoster.DriverNames.Length;
            driver = ((driver % nd) + nd) % nd;
            vehicle = (vehicle + KartRoster.VehicleNames.Length) % KartRoster.VehicleNames.Length;
            GameSession.Driver = driver;
            GameSession.Vehicle = vehicle;
            GameSession.Paint = new Color32((byte)(paint >> 16), (byte)(paint >> 8), (byte)paint, 255);
            GameSession.Save();
            if (IsHost) HostApplyKartChoice(localSlot, driver, vehicle, paint);
            else if (Net && Net.IsConnectedClient)
                ToHost("ch", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)localSlot); w.WriteValueSafe((byte)driver); w.WriteValueSafe((byte)vehicle); w.WriteValueSafe(paint); });
        }

        bool HostApplyKartChoice(int slot, int driver, int vehicle, int paint)
        {
            if (State != Phase.Lobby || slot < 0 || slot >= maxSlots || slots[slot].owner == NoOwner) return false;
            slots[slot].driver = Mathf.Clamp(driver, 0, KartRoster.DriverNames.Length - 1);
            slots[slot].vehicle = Mathf.Clamp(vehicle, 0, KartRoster.VehicleNames.Length - 1);
            slots[slot].paint = paint;
            choices[slots[slot].owner] = (slots[slot].driver, slots[slot].vehicle, paint);
            RollCpuSeats();
            BroadcastRoster();
            return true;
        }

        void ToggleOnlineReady()
        {
            if (State != Phase.Lobby || localSlot < 0 || localSlot >= Seats) return;
            bool next = !IsSeatReady(localSlot);
            if (IsHost) HostSetReady(localSlot, next);
            else if (Net && Net.IsConnectedClient)
                ToHost("rd", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)localSlot); w.WriteValueSafe(next); });
            KartAudio.PlayUiSelect();
        }

        bool HostSetReady(int slot, bool ready)
        {
            if (State != Phase.Lobby || slot < 0 || slot >= 8) return false;   // ready is lobby-only: a mid-race rd must not mutate the mask
            if (ready) readyMask |= (byte)(1 << slot); else readyMask &= (byte)~(1 << slot);
            byte mask = readyMask;
            ToClients("lr", (ref FastBufferWriter w) => w.WriteValueSafe(mask));
            return true;
        }

        void RegisterLobbyHandlers(CustomMessagingManager m)
        {
            m.RegisterNamedMessageHandler("em", (sender, r) =>
            {
                if (!AcceptClientMessage("em", sender)) return;
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte key);
                if (Owns(sender, slot) && HostEmote(slot, key, true)) Heard(sender);   // liveness only when the emote was accepted (lobby state + cooldown)
            });
            m.RegisterNamedMessageHandler("ems", (sender, r) =>
            {
                if (!AcceptHostMessage("ems", sender)) return;
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte driver); r.ReadValueSafe(out byte key); r.ReadValueSafe(out bool voice); r.ReadValueSafe(out byte variant);
                ShowEmote(slot, driver, key, voice, variant);
            });
            m.RegisterNamedMessageHandler("ch", (sender, r) =>
            {
                if (!AcceptClientMessage("ch", sender)) return;
                if (!RebroadcastOk("ch", sender, .25)) return;   // each ch rebroadcasts the roster reliably
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte driver); r.ReadValueSafe(out byte vehicle); r.ReadValueSafe(out int paint);
                if (Owns(sender, slot) && HostApplyKartChoice(slot, driver, vehicle, paint)) Heard(sender);
            });
            m.RegisterNamedMessageHandler("rd", (sender, r) =>
            {
                if (!AcceptClientMessage("rd", sender)) return;
                if (!RebroadcastOk("rd", sender, .25)) return;   // each rd rebroadcasts the ready mask reliably
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out bool ready);
                if (Owns(sender, slot) && HostSetReady(slot, ready)) Heard(sender);
            });
            m.RegisterNamedMessageHandler("lr", (sender, r) => { if (!AcceptHostMessage("lr", sender)) return; r.ReadValueSafe(out byte mask); readyMask = mask; });
        }

        void SwitchLocalCourse(int step)
        {
            var list = CourseCatalog.Courses;
            int idx = System.Array.FindIndex(list, c => c.id == CourseId);
            var next = list[(idx < 0 ? 0 : idx + step + list.Length) % list.Length];
            if (next.id == CourseId) return;
            GameSession.Course = next.id;
            GameSession.Mode = GameMode.Local;
            GameSession.Laps = laps;
            GameSession.Keyboard2P = keyboard2;
            // P2-P4 seat picks live only in this instance's arrays; carry them across the scene
            // change or the next InitLocalLobby resets them to defaults.
            for (int i = 1; i < 4; i++)
            {
                GameSession.LocalSeatDriver[i] = localDriver[i];
                GameSession.LocalSeatVehicle[i] = localVehicle[i];
                GameSession.LocalSeatPaint[i] = localPaint[i];
            }
            GameSession.FromMenu = true;
            GameSession.Save();
            KartAudio.PlayUiSelect();
            Leave();
            GameTransition.FadeToScene(next.scene);
        }

        // ------------------------------------------------------------------ screens (Storybook Pastel Waiting Rooms)
        void DrawLobbyHeader(string modeLabel, string subline)
        {
            var cInfo = CourseCatalog.Find(LobbyCourse);
            if (!lobbyCourseSymbol) lobbyCourseSymbol = Resources.Load<Texture2D>("Symbols/" + LobbyCourse);

            // Sunlit Sky-to-Cream Storybook Header + Festive Catenary Bunting in the open middle gap (zero text overlap!)
            GameUi.DrawHeaderBar(UiW, 74f, withBunting: false);
            if (CourseDrop.For(LobbyCourse).Length > 0)
            {
                GameUi.DrawCatenaryBunting(new Vector2(416f,-2f),new Vector2(540f,-2f),16f,4,12f,Time.unscaledTime,.92f);
                if (CourseFallToggle.Draw(new Rect(544,5,188,35), LobbyCourse, roomFalls,
                    IsHost && !showLobbySound && !preparing, true)) ToggleRoomFalls();
            }
            else GameUi.DrawCatenaryBunting(new Vector2(416f, -2f), new Vector2(772f, -2f), 24f, 9, 16f, Time.unscaledTime, 0.92f);

            if (lobbyCourseSymbol)
            {
                var crR = new Rect(22, 13, 46, 46);
                GameUi.Fill(crR, GameUi.Cream, 14f);
                GUI.DrawTexture(new Rect(crR.x + 3, crR.y + 3, 40, 40), lobbyCourseSymbol, ScaleMode.ScaleToFit);
                GameUi.Outline(crR, GameUi.Cocoa, 1.8f, 14f);
            }
            GameUi.Text(new Rect(78, 10, 340, 32), GameLoc.T($"대기방  ·  {modeLabel}", $"待機室  ·  {modeLabel}"), 24, GameUi.Ink, true);
            GameUi.BodyText(new Rect(78, 42, 660, 22), subline, 13, GameUi.Muted, true);

            if (mode == GameMode.Online && IsHost && cInfo != null)
            {
                if (Stepper(new Rect(746, 14, 350, 46), GameLoc.T("맵  ·  ", "マップ  ·  ") + cInfo.DisplayName, out int step) && !showLobbySound)
                    ChangeRoomCourse(step);
                if (!showLobbySound && lobbyFocus == 2) GameUi.Outline(new Rect(746, 14, 350, 46), GameUi.Cocoa, 2.6f, 14f);
            }
            else if (cInfo != null)
            {
                var badge = new Rect(780, 15, 258, 44);
                GameUi.HudBox(badge, 22f, GameUi.Sun);
                if (lobbyCourseSymbol) GUI.DrawTexture(new Rect(badge.x + 10, badge.y + 7, 30, 30), lobbyCourseSymbol, ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(badge.x + 44, badge.y + 3, badge.width - 54, 21), cInfo.DisplayName, 14, GameUi.Ink, true);
                GameUi.BodyText(new Rect(badge.x + 44, badge.y + 22, badge.width - 54, 18), $"{cInfo.lengthMetres:0}m  ·  {cInfo.DisplaySubtitle}", 12, GameUi.Muted, true);
            }

            var sound = new Rect(UiW - 106, 5, 44, 44);
            if (GameUi.IconButton(sound, GameUi.IconSound, GameLoc.T("설정", "設定"), showLobbySound))
            { KartAudioUi.BeginModal(); showLobbySound = true; KartAudio.PlayUiClick(); }
            if (!showLobbySound && lobbyFocus == LobbySoundFocus) GameUi.Outline(sound, GameUi.Cocoa, 2.6f, 12f);
        }

        void DrawStageCard(Rect card)
        {
            GameUi.CardBox(card, null, 26f, null, 7f);
            var view = new Rect(card.x + 12, card.y + 12, card.width - 24, (card.width - 24) / LobbyStage.Aspect);
            if (!lobbyScenery) lobbyScenery = Resources.Load<Texture2D>("Scenery/" + LobbyCourse);
            if (lobbyScenery) GUI.DrawTexture(view, lobbyScenery, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(16, 16, 10, 10));
            else GameUi.Fill(view, GameUi.Sky, 16);
            GameUi.DrawCatenaryBunting(new Vector2(view.x + 10, view.y + 2), new Vector2(view.xMax - 10, view.y + 2), 20f, 16, 15f, Time.unscaledTime, 0.88f);
            if (stage) stage.Draw(view);
            GameUi.Outline(view, GameUi.WithAlpha(GameUi.Cocoa, .60f), 1.8f, 14f);

            for (int i = 0; i < Seats; i++)
            {
                var seat = SeatOf(i);
                float cx = LobbyStage.ColumnX(view, i), w = (card.width - 24) / LobbyStage.Columns - 10;
                if (!seat.shown)
                {
                    var emptyR = new Rect(cx - 72, view.center.y - 24, 144, 48);
                    GameUi.HudBox(emptyR, 24f);
                    GameUi.Text(emptyR, GameLoc.T("빈자리", "空席"), 16, GameUi.Muted, true, TextAnchor.MiddleCenter);
                }

                // Hand-Painted Wax-Seal Stamp for Host / Ready status in Online Waiting Room!
                if (seat.person && mode == GameMode.Online)
                {
                    if (seat.host || seat.ready)
                        GameUi.DrawStamp(new Rect(cx - 34f, view.y + 14f, 68f, 68f), seat.host ? GameLoc.T("★방장", "★ホスト") : GameLoc.T("준비\n완료!", "準備\n完了！"), 12,
                            seat.host ? new Color(1f, .92f, .64f) : Color.white, seat.host ? -7f : 7f);
                    else
                        GameUi.Chip(new Rect(cx - 46f, view.y + 22f, 92f, 26f), GameLoc.T("대기 중", "待機中"), GameUi.Cream, GameUi.Ink, 12);
                }

                var plate = new Rect(cx - w / 2, view.yMax + 8, w, card.yMax - view.yMax - 18);
                GameUi.Fill(plate, seat.me ? GameUi.MintSoft : GameUi.Card, 15f);
                GameUi.Outline(plate, seat.me ? GameUi.Cocoa : GameUi.CardBorder, seat.me ? 2.2f : 1.4f, 15f);

                // Expressive Character Portrait Medallion on occupied seats, slot dot on empty seats!
                var badgeR = new Rect(plate.x + 8, plate.center.y - 20, 40, 40);
                if (seat.shown)
                {
                    GameUi.DrawDriverPortrait(badgeR, seat.driver, KartRoster.SlotColors[i % 4], false);
                    var pPill = new Rect(badgeR.x - 2, badgeR.yMax - 14, 22, 15);
                    GameUi.Fill(pPill, KartRoster.SlotColors[i % 4], 7.5f);
                    GameUi.Outline(pPill, GameUi.Cocoa, 1.2f, 7.5f);
                    GameUi.Text(pPill, $"P{i + 1}", 9, GameUi.Ink, true, TextAnchor.MiddleCenter);
                }
                else
                {
                    GameUi.Fill(badgeR, KartRoster.SlotColors[i % 4], 20f);
                    GameUi.Outline(badgeR, GameUi.Cocoa, 1.5f, 20f);
                    GameUi.Text(badgeR, $"P{i + 1}", 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
                }

                double coolLeft = Math.Max(0, LobbyEmotes.Cooldown - (LocalNow - lastPress[i]));
                if (coolLeft > 0.02)
                    GameUi.Fill(new Rect(plate.x + 10, plate.yMax - 5, (plate.width - 20) * (float)(coolLeft / LobbyEmotes.Cooldown), 3.5f), GameUi.Mint, 1.75f);

                if (!seat.shown)
                {
                    GameUi.Text(new Rect(plate.x + 54, plate.y, plate.width - 58, plate.height),
                        mode == GameMode.Online && !(IsHost ? fillWithCpu : cpuSeatsShown) ? GameLoc.T("빈자리", "空席") : GameLoc.T("빈자리 · CPU", "空席 · CPU"), 13, GameUi.Muted);
                    continue;
                }
                GameUi.Text(new Rect(plate.x + 54, plate.y + 6, plate.width - 58, 22), seat.name, 14, GameUi.Ink, true);
                GameUi.BodyText(new Rect(plate.x + 54, plate.y + 28, plate.width - 58, 18), seat.note ?? "", 11, seat.cpu ? GameUi.Muted : GameUi.Leaf, true);
            }
        }

        static bool Stepper(Rect r, string value, out int step)
        {
            step = 0;
            GameUi.Fill(new Rect(r.x + 1, r.y + 2.5f, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, .14f), 14f);
            GameUi.Fill(r, GameUi.Cream, 14f);
            GameUi.Outline(r, GameUi.Cocoa, 1.7f, 14f);
            GameUi.Text(new Rect(r.x + 34, r.y, r.width - 68, r.height), value, 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
            float bSz = Mathf.Min(28f, r.height - 6f);
            float by = r.center.y - bSz * 0.5f;
            if (GameUi.Button(new Rect(r.x + 4, by, bSz, bSz), "‹", GameUi.SunSoft, GameUi.Ink, 16, true, bSz * 0.5f)) step = -1;
            if (GameUi.Button(new Rect(r.xMax - bSz - 4, by, bSz, bSz), "›", GameUi.SunSoft, GameUi.Ink, 16, true, bSz * 0.5f)) step = 1;
            return step != 0;
        }

        // Sleek Hand-Painted Cream Pill Tray (replaces squashed 9-slice parchment on thin 44px bar!)
        void DrawEmoteGuideStrip(Rect r, int driver)
        {
            GameUi.Fill(new Rect(r.x + 2, r.y + 3.5f, r.width - 4, r.height), GameUi.WithAlpha(GameUi.Cocoa, .18f), 22f);
            GameUi.Fill(r, GameUi.Cream, 22f);
            GameUi.Outline(r, GameUi.Cocoa, 2.0f, 22f);
            GameUi.Outline(new Rect(r.x + 3.5f, r.y + 3.5f, r.width - 7f, r.height - 7f), GameUi.WithAlpha(GameUi.SunDeep, 0.35f), 1.2f, 18.5f);
            GameUi.Chip(new Rect(r.x + 10, r.center.y - 13, 140, 26), GameLoc.T("♪ 휴대폰 리액션 6키", "♪ スマホリアクション6キー"), GameUi.Sun, GameUi.Ink, 11);
            float startX = r.x + 158, slotW = (r.width - 168) / 6f;
            for (int k = 0; k < LobbyEmotes.Keys; k++)
            {
                var em = LobbyEmotes.Get(driver, k);
                var cr = new Rect(startX + k * slotW, r.center.y - 13, slotW - 6, 26);
                GameUi.Fill(cr, k >= 4 ? GameUi.SunSoft : GameUi.Card, 13f);
                GameUi.Outline(cr, GameUi.WithAlpha(GameUi.Cocoa, .55f), 1.2f, 13f);
                GameUi.Text(cr, $"{k + 1} {em.ActiveLabel}", 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
            }
        }

        void DrawSplitPreview(Rect r, int people)
        {
            GameUi.Fill(r, GameUi.Cream, 14f);
            GameUi.Outline(r, GameUi.Cocoa, 1.6f, 14f);
            var box = new Rect(r.x + 10, r.y + 7, 46, r.height - 14);
            GameUi.Fill(box, GameUi.Cocoa, 6f);
            if (people <= 1)
                GameUi.Fill(new Rect(box.x + 3, box.y + 3, box.width - 6, box.height - 6), KartRoster.SlotColors[0], 3f);
            else if (people == 2)
            {
                float hh = (box.height - 8) * 0.5f;
                GameUi.Fill(new Rect(box.x + 3, box.y + 3, box.width - 6, hh), KartRoster.SlotColors[0], 2f);
                GameUi.Fill(new Rect(box.x + 3, box.y + 5 + hh, box.width - 6, hh), KartRoster.SlotColors[1], 2f);
            }
            else
            {
                float hw = (box.width - 8) * 0.5f, hh = (box.height - 8) * 0.5f;
                for (int k = 0; k < 4; k++)
                    GameUi.Fill(new Rect(box.x + 3 + (k % 2) * (hw + 2), box.y + 3 + (k / 2) * (hh + 2), hw, hh),
                        k < people ? KartRoster.SlotColors[k] : GameUi.Card, 2f);
            }
            string desc = people <= 1 ? GameLoc.T("1P 전체 화면", "1P 全画面") : people == 2 ? GameLoc.T("2인 상하 분할 화면", "2人上下画面分割") : people == 3 ? GameLoc.T("3인 분할 + 순위표", "3人分割 + 順位表") : GameLoc.T("4인 사분할 화면", "4人画面分割");
            GameUi.Text(new Rect(r.x + 66, r.y + 3, r.width - 74, 18), desc, 13, GameUi.Ink, true);
            GameUi.BodyText(new Rect(r.x + 66, r.y + 20, r.width - 74, 16), GameLoc.T($"사람 {people}명  +  CPU {Seats - people}대", $"プレイヤー {people}人  +  CPU {Seats - people}台"), 11, GameUi.Muted, true);
        }

        static string LobbyRules => GameLoc.T("휴대폰 리액션은 대기방에서만 사용 가능  ·  재사용 1.5초  ·  PC에서 소리 재생", "スマホリアクションは待機室限定  ·  1.5秒間隔  ·  音声はPCから再生");

        void DrawPhoneCard(Rect card, bool local)
        {
            GameUi.CardBox(card, null, 22f, null, 6f);
            var r = GameUi.CardContentRect(card, 4f);
            bool running = phone && phone.Running;
            int count = running ? phone.ConnectedCount : 0;
            string title = local ? GameLoc.T("휴대폰으로 참가", "スマホで参加") : GameLoc.T("휴대폰 핸들 연결", "スマホハンドル接続");
            if (GameUi.IconPhone) GUI.DrawTexture(new Rect(r.x, r.y, 24, 24), GameUi.IconPhone, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(r.x + 30, r.y, r.width - 30, 24), title, 16, GameUi.Ink, true);
            float side = local ? 128 : 116;
            var qr = new Rect(r.x, r.y + 32, side, side);
            bool hasQr = running && phone.Qr;
            if (hasQr)
            {
                GameUi.Fill(qr, Color.white, 10f);
                GUI.DrawTexture(new Rect(qr.x + 6, qr.y + 6, side - 12, side - 12), phone.Qr);
            }
            string help = !running ? GameLoc.T("휴대폰 연결을 사용할 수 없어요", "スマホ接続は利用できません")
                : !hasQr ? GameLoc.T("같은 Wi-Fi에서 아래 주소를 열어 주세요", "同じWi-Fiで下のURLを開いてください")
                : count > 0 && !local ? GameLoc.T("대기방에서 리액션\n레이스에서 조향", "待機室でリアクション\nレースでハンドル操作")
                : local ? GameLoc.T("같은 Wi-Fi에서\n모두 이 QR로\n빈자리에 참가", "同じWi-Fiで\n全員このQRから\n空席に参加")
                : GameLoc.T("같은 Wi-Fi에서\nQR을 스캔하세요", "同じWi-Fiで\nQRを読み取ります");
            float left = hasQr ? qr.xMax + 8 : r.x;
            GameUi.WrappedText(new Rect(left, qr.y + 2, r.xMax - left, side - 40), help, 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
            string status = !running ? (phone && !string.IsNullOrEmpty(phone.Error) ? GameLoc.T("재시도 중", "再試行中") : GameLoc.T("서버 꺼짐", "停止中"))
                : count == 0 ? GameLoc.T("연결 대기", "接続待ち") : GameLoc.T($"{count}대 연결됨", $"{count}台接続中");
            GameUi.Chip(new Rect(left, qr.yMax - 34, r.xMax - left, 30), status, count > 0 ? GameUi.Mint : GameUi.SunSoft, GameUi.Ink, 13);
            if (running) GameUi.Text(new Rect(r.x, qr.yMax + 4, r.width, 22), phone.LoopbackOnly ? GameLoc.T("폰 주소 연결 불가 (127.0.0.1) · 같은 와이파이 확인", "接続不可のアドレス (127.0.0.1) · 同じWi-Fiを確認") : phone.Address, 12, GameUi.Ink, true, TextAnchor.MiddleCenter);   // W19-7: a loopback-only address is unreachable from a phone, warn instead of showing it as normal
            if (!local) return;
            GameUi.BodyText(new Rect(r.x, qr.yMax + 26, r.width, 18),
                GameLoc.T("자리 선택 · 기기 변경    × 참가 해제", "席を選んで切替    × 参加解除"),
                11, GameUi.Muted, true, TextAnchor.MiddleCenter);
            float w = (r.width - 6) / 2;
            for (int i = 0; i < Seats; i++)
            {
                string label = localPhones[i] > 0 ? DeviceLabel(i) :
                    phonesOnly ? GameLoc.T("대기", "待機") : i == 0 ? (keyboard2 ? "WASD" : GameLoc.T("키보드 · 패드", "キー・パッド")) :
                    i == 1 && keyboard2 ? GameLoc.T("방향키", "矢印キー") : "CPU";
                var button = new Rect(r.x + (i % 2) * (w + 6), r.yMax - 56 + (i / 2) * 30, w, 26);
                if (localPhones[i] > 0 || (i == 1 && keyboard2))
                {
                    button.width -= 28;
                    if (GameUi.Button(new Rect(button.xMax + 2, button.y, 26, 26), "×", GameUi.Cream, GameUi.Ink, 15, true, 9f))
                        CycleLocalDevice(i, true);
                }
                if (GameUi.Button(button, $"P{i + 1}  {label}", localPhones[i] > 0 ? GameUi.Mint :
                    label == "CPU" ? GameUi.Card : GameUi.Cream, GameUi.Ink, 12, true, 9f))
                    CycleLocalDevice(i);
            }
        }

        // Lobby keyboard focus rows: 0 Start/Ready, 1 Exit, then the host room rows
        // (2 Map/Course, 3 Laps, 4 CPU-fill/Keyboard-2P), then per-seat kart rows:
        // driver, vehicle, and paint (paint only while the seat's vehicle is the basic kart).
        // Online: one seat's rows after the room rows; local: those rows per occupied seat.
        int OnlineSeatFocusBase() => IsHost ? 5 : 2;
        bool OnlinePaintRow => localSlot >= 0 && localSlot < Seats && slots[localSlot].vehicle == 0;

        int LobbyBaseFocusCount()
        {
            if (mode == GameMode.Local) return 5 + Enumerable.Range(0, Seats).Where(i => SeatOf(i).person).Sum(i => 2 + (localVehicle[i] == 0 ? 1 : 0));
            if (IsHost) return 5 + (localSlot >= 0 ? 2 + (OnlinePaintRow ? 1 : 0) : 0);
            return localSlot >= 0 ? 2 + 2 + (OnlinePaintRow ? 1 : 0) : 1;
        }

        // Trailing focus rows after the base rows: the sound modal opener (keyboard/gamepad
        // reach for the mouse-only header icon button), then the copy row when a join code
        // or LAN address can be copied.
        int LobbySoundFocus => LobbyBaseFocusCount();
        int LobbyCopyFocus => LobbyBaseFocusCount() + 1;
        bool LobbyCopyRow => mode == GameMode.Online && (JoinCode != null || IsHost);
        int LobbyFocusCount() => LobbyBaseFocusCount() + 1 + (LobbyCopyRow ? 1 : 0);

        void CopyLobbyJoinInfo()
        {
            if (JoinCode != null)
            {
                GUIUtility.systemCopyBuffer = JoinCode;
                KartAudio.PlayUiSelect();
                GameTransition.Toast(GameLoc.T($"참가 코드 {JoinCode} 복사됨!", $"参加コード {JoinCode} をコピーしました！"), GameUi.Mint);
            }
            else if (IsHost)
            {
                // Copy the bare IP: the join scan covers the host port range anyway, and an
                // ip:port string truncated by the IP field's length cap would scan port 0.
                string ip = Course03PhonePad.LanAddress();
                GUIUtility.systemCopyBuffer = ip;
                KartAudio.PlayUiSelect();
                GameTransition.Toast(GameLoc.T($"LAN 주소 {ip} 복사됨!", $"LANアドレス {ip} をコピーしました！"), GameUi.Mint);
            }
        }

        int LocalSeatFocus(int seat, bool vehicle) => LocalSeatFocus(seat, vehicle ? 1 : 0);

        // kind: 0 driver, 1 vehicle, 2 paint (paint only for the basic kart, like the dots).
        int LocalSeatFocus(int seat, int kind)
        {
            if (!SeatOf(seat).person) return -1;
            if (kind == 2 && localVehicle[seat] != 0) return -1;
            int idx = 5;
            for (int i = 0; i < seat; i++) if (SeatOf(i).person) idx += 2 + (localVehicle[i] == 0 ? 1 : 0);
            return idx + kind;
        }

        void CycleLaps(int[] options, int step)
        {
            int idx = System.Array.IndexOf(options, laps);
            if (idx < 0) idx = 0;
            laps = options[(idx + step + options.Length) % options.Length];
            GameSession.Laps = laps; GameSession.Save();
        }

        void SelectLocalPreset(int preset)
        {
            phonesOnly = GameSession.PhonesOnly = preset == 0;
            keyboard2 = GameSession.Keyboard2P = preset == 2;
            Array.Clear(localPhones, 0, localPhones.Length);
            Array.Clear(waitingPhones, 0, waitingPhones.Length);
            AssignLocalPhones();
            lobbyHumans = LocalHumans();
            GameSession.Save();
            KartAudio.PlayUiClick();
        }

        void ToggleCpuFill() { fillWithCpu = !fillWithCpu; GameSession.FillWithCpu = fillWithCpu; GameSession.Save(); BroadcastRoster(); KartAudio.PlayUiClick(); }

        void LobbyAdjust(int step)
        {
            if (mode == GameMode.Local)
            {
                if (lobbyFocus == 2) { SwitchLocalCourse(step); return; }
                if (lobbyFocus == 3) { CycleLaps(new[] { 1, 3, 5 }, step); KartAudio.PlayUiClick(); return; }
                if (lobbyFocus == 4) { SelectLocalPreset((LocalPreset + step + 3) % 3); return; }
                int nd = KartRoster.DriverNames.Length, nv = KartRoster.VehicleNames.Length;
                for (int i = 0; i < Seats; i++)
                {
                    if (lobbyFocus == LocalSeatFocus(i, false))
                    {
                        localDriver[i] = ((localDriver[i] + step) % nd + nd) % nd;
                        if (i == 0) GameSession.Driver = localDriver[i]; else GameSession.LocalSeatDriver[i] = localDriver[i]; GameSession.Save();
                        KartAudio.PlayUiSelect(); KartAudio.PlayDriverVoice(localDriver[i], "idle", 1, 0.35f);
                    }
                    else if (lobbyFocus == LocalSeatFocus(i, true))
                    {
                        localVehicle[i] = (localVehicle[i] + step + nv) % nv;
                        if (i == 0) GameSession.Vehicle = localVehicle[i]; else GameSession.LocalSeatVehicle[i] = localVehicle[i]; GameSession.Save();
                        KartAudio.PlayUiSelect();
                    }
                    else if (lobbyFocus == LocalSeatFocus(i, 2))
                    {
                        var presets = KartRoster.PaintPresets;
                        int curP = localPaint[i] != 0 ? localPaint[i] : PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
                        int cur = 0;
                        for (int p = 0; p < presets.Length; p++) if (PaintInt(presets[p]) == curP) { cur = p; break; }
                        var c = presets[(cur + step + presets.Length) % presets.Length];
                        localPaint[i] = PaintInt(c);
                        if (i == 0) GameSession.Paint = c; else GameSession.LocalSeatPaint[i] = localPaint[i]; GameSession.Save();
                        KartAudio.PlayUiClick();
                    }
                }
                return;
            }
            // Online kart customizer rows (driver / vehicle / paint) for host and client alike.
            int seatBase = OnlineSeatFocusBase();
            if (localSlot >= 0 && lobbyFocus >= seatBase)
            {
                var me = slots[localSlot];
                if (lobbyFocus == seatBase)
                {
                    int nd = KartRoster.DriverNames.Length;
                    int next = ((me.driver + step) % nd + nd) % nd;
                    RequestOnlineKartChange(me.driver + step, me.vehicle, me.paint);
                    KartAudio.PlayUiSelect(); KartAudio.PlayDriverVoice(next, "idle", 1, 0.35f);
                }
                else if (lobbyFocus == seatBase + 1) { RequestOnlineKartChange(me.driver, me.vehicle + step, me.paint); KartAudio.PlayUiSelect(); }
                else if (lobbyFocus == seatBase + 2 && me.vehicle == 0)
                {
                    var presets = KartRoster.PaintPresets;
                    int cur = 0;
                    for (int p = 0; p < presets.Length; p++) if (PaintInt(presets[p]) == me.paint) { cur = p; break; }
                    RequestOnlineKartChange(me.driver, me.vehicle, PaintInt(presets[(cur + step + presets.Length) % presets.Length]));
                    KartAudio.PlayUiClick();
                }
                return;
            }
            if (!IsHost) return;
            if (lobbyFocus == 2) ChangeRoomCourse(step);
            else if (lobbyFocus == 3) { CycleLaps(new[] { 1, 2, 3, 5 }, step); BroadcastRoster(); KartAudio.PlayUiClick(); }
            else if (lobbyFocus == 4) ToggleCpuFill();
        }

        void LobbyActivateAdjust()
        {
            if (mode == GameMode.Local && lobbyFocus == 4) SelectLocalPreset((LocalPreset + 1) % 3);
            else if (mode != GameMode.Local && IsHost && lobbyFocus == 4) ToggleCpuFill();
            else LobbyAdjust(1);
        }

        void DrawLocalLobby()
        {
            // Modal up: draw only the modal, so IMGUI clicks cannot reach the buttons behind it.
            if (showLobbySound) { GameUi.DrawBackdrop(UiW, UiH); showLobbySound = KartAudioUi.DrawModal(UiW, UiH); return; }
            GameUi.DrawBackdrop(UiW, UiH);
            DrawLobbyHeader(GameLoc.T("로컬 멀티", "ローカルマルチ"), GameLoc.T("키보드 또는 휴대폰으로 참가하세요", "キーボードまたはスマホで参加できます"));

            var card = new Rect(36, 90, 882, 384);
            DrawStageCard(card);

            int nv = KartRoster.VehicleNames.Length;
            for (int i = 0; i < Seats; i++)
            {
                float cw = card.width / LobbyStage.Columns - 12, cx = card.x + i * card.width / LobbyStage.Columns + 6, y = card.yMax + 12;
                if (!SeatOf(i).person)
                {
                    var emptyCard = new Rect(cx, y, cw, 108);
                    GameUi.Fill(emptyCard, GameUi.WithAlpha(GameUi.Cream, .72f), 16f);
                    GameUi.Outline(emptyCard, GameUi.CardBorder, 1.4f, 16f);
                    if (GameUi.IconPhone) GUI.DrawTexture(new Rect(cx + 12, y + 16, 36, 36), GameUi.IconPhone, ScaleMode.ScaleToFit, true);
                    GameUi.Text(new Rect(cx + 52, y + 14, cw - 60, 40), GameLoc.T("휴대폰 QR 연결 시\n플레이어 참가", "スマホQR接続時\nプレイヤー参加"), 12, GameUi.Ink, true, TextAnchor.MiddleLeft);
                    GameUi.Chip(new Rect(cx + cw * 0.5f - 48, y + 70, 96, 24), phonesOnly ? GameLoc.T($"P{i + 1} 대기", $"P{i + 1} 待機") : GameLoc.T("현재 CPU", "現在 CPU"), GameUi.Card, GameUi.Muted, 11);
                    continue;
                }
                int nd = KartRoster.DriverNames.Length;
                if (Stepper(new Rect(cx, y, cw, 32), KartRoster.DriverNames[localDriver[i]], out int dd))
                { localDriver[i] = ((localDriver[i] + dd) % nd + nd) % nd; if (i == 0) GameSession.Driver = localDriver[i]; else GameSession.LocalSeatDriver[i] = localDriver[i]; GameSession.Save(); KartAudio.PlayUiSelect(); KartAudio.PlayDriverVoice(localDriver[i], "idle", 1, 0.35f); }
                if (Stepper(new Rect(cx, y + 37, cw, 32), KartRoster.VehicleNames[localVehicle[i]], out int dv))
                { localVehicle[i] = (localVehicle[i] + dv + nv) % nv; if (i == 0) GameSession.Vehicle = localVehicle[i]; else GameSession.LocalSeatVehicle[i] = localVehicle[i]; GameSession.Save(); KartAudio.PlayUiSelect(); }
                if (lobbyFocus == LocalSeatFocus(i, false)) GameUi.Outline(new Rect(cx, y, cw, 32), GameUi.Cocoa, 2.6f, 10f);
                if (lobbyFocus == LocalSeatFocus(i, true)) GameUi.Outline(new Rect(cx, y + 37, cw, 32), GameUi.Cocoa, 2.6f, 10f);
                if (localVehicle[i] == 0)
                {
                    // Compact paint dots for Basic Kart
                    float sw = 20f, gap = 5f, rowW = 8 * sw + 7 * gap, sx0 = cx + (cw - rowW) * 0.5f;
                    int curP = localPaint[i] != 0 ? localPaint[i] : PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
                    for (int p = 0; p < KartRoster.PaintPresets.Length; p++)
                    {
                        var pr = new Rect(sx0 + p * (sw + gap), y + 76, sw, 20);
                        int rgb = PaintInt(KartRoster.PaintPresets[p]);
                        if (rgb == curP) GameUi.Fill(new Rect(pr.x - 2, pr.y - 2, pr.width + 4, pr.height + 4), GameUi.Ink, 7f);
                        GameUi.Fill(pr, KartRoster.PaintPresets[p], 5f);
                        if (GUI.Button(pr, GUIContent.none, GUIStyle.none))
                        {
                            localPaint[i] = rgb;
                            if (i == 0) GameSession.Paint = KartRoster.PaintPresets[p]; else GameSession.LocalSeatPaint[i] = localPaint[i]; GameSession.Save();
                            KartAudio.PlayUiClick();
                        }
                    }
                    if (lobbyFocus == LocalSeatFocus(i, 2)) GameUi.Outline(new Rect(sx0 - 2, y + 74, rowW + 4, 24), GameUi.Cocoa, 2.6f, 7f);
                }
                else GameUi.Text(new Rect(cx, y + 76, cw, 22), GameLoc.T("기본 카트에서 색상 변경", "ベーシックカートで色変更"), 11, GameUi.Muted, false, TextAnchor.MiddleCenter);
            }

            DrawEmoteGuideStrip(new Rect(36, 606, 882, 42), localDriver[0]);
            GameUi.Text(new Rect(36, 656, 882, 22), LobbyRules, 12, GameUi.Muted, true);

            float qx = 938, qw = 306;
            DrawPhoneCard(new Rect(qx, 90, qw, 318), true);

            // Course quick-switcher right inside local lobby
            var curCourse = CourseCatalog.Find(CourseId);
            if (Stepper(new Rect(qx, 414, qw, 34), curCourse != null ? curCourse.DisplayName : CourseId, out int cStep))
                SwitchLocalCourse(cStep);
            if (lobbyFocus == 2) GameUi.Outline(new Rect(qx, 414, qw, 34), GameUi.Cocoa, 2.6f, 12f);

            // Laps + Keyboard 2P (puffy pastel toggles — zero dark navy!)
            GameUi.Text(new Rect(qx, 456, 62, 32), GameLoc.T("바퀴 수", "周回数"), 14, GameUi.Ink, true);
            int[] lapChoices = { 1, 3, 5 };
            for (int i = 0; i < lapChoices.Length; i++)
            {
                var lapR = new Rect(qx + 68 + i * 50, 457, 44, 30);
                if (GameUi.Button(lapR, lapChoices[i].ToString(),
                    laps == lapChoices[i] ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 14, true, 10f))
                { laps = lapChoices[i]; GameSession.Laps = laps; GameSession.Save(); KartAudio.PlayUiClick(); }
                if (lobbyFocus == 3 && laps == lapChoices[i]) GameUi.Outline(lapR, GameUi.Cocoa, 2.6f, 10f);
            }

            float presetWidth = (qw - 10) / 3;
            for (int i = 0; i < 3; i++)
            {
                string label = i == 0 ? GameLoc.T("휴대폰 4인", "スマホ4人")
                    : i == 1 ? GameLoc.T("키보드 1인", "キー1人") : GameLoc.T("키보드 2인", "キー2人");
                if (GameUi.ButtonEx(new Rect(qx + i * (presetWidth + 5), 496, presetWidth, 36),
                    label, LocalPreset == i ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 13, true, 12f,
                    focused: lobbyFocus == 4 && LocalPreset == i))
                    SelectLocalPreset(i);
            }

            int people = LocalHumans().Count;
            if (WaitingForPhones)
            {
                GameUi.BodyText(new Rect(qx, 540, qw, 42),
                    GameLoc.T("같은 QR을 휴대폰 4대로 스캔하세요", "4台で同じQRを読み取ってください"),
                    14, GameUi.Ink, true, TextAnchor.MiddleCenter);
                var waiting = new Rect(qx, 592, qw, 54);
                GameUi.Fill(waiting, GameUi.Card, 16f);
                GameUi.Text(waiting, GameLoc.T($"휴대폰 연결 대기   {people} / 4", $"スマホ接続待ち   {people} / 4"),
                    18, GameUi.Muted, true, TextAnchor.MiddleCenter);
            }
            else
            {
                DrawSplitPreview(new Rect(qx, 540, qw, 42), people);
                if (GameUi.ButtonEx(new Rect(qx, 592, qw, 54), GameLoc.T($"레이스 시작   ›   {people}명 + CPU {Seats - people}", $"レース開始   ›   {people}人 + CPU {Seats - people}"), GameUi.Sun, GameUi.Ink, 18, true, 16f, focused: !showLobbySound && lobbyFocus == 0))
                { KartAudio.PlayUiStart(); StartRace(); }
            }

            if (GameUi.ButtonEx(new Rect(qx, 654, qw, 38), GameLoc.T("‹  메인 메뉴", "‹  メインメニュー"), GameUi.Cream, GameUi.Ink, 14, true, 12f, focused: !showLobbySound && lobbyFocus == 1))
            { KartAudio.PlayUiBack(); QuitToMenu(); }
        }

        void DrawLobby()
        {
            // Modal up: draw only the modal, so IMGUI clicks cannot reach the buttons behind it.
            if (showLobbySound) { GameUi.DrawBackdrop(UiW, UiH); showLobbySound = KartAudioUi.DrawModal(UiW, UiH); return; }
            GameUi.DrawBackdrop(UiW, UiH);
            bool ready = localSlot >= 0 && IsSeatReady(localSlot);
            string sub = IsHost ? GameLoc.T("코스를 바꾸면 참가자의 준비 상태가 초기화됩니다", "コース変更で参加者の準備状態がリセットされます")
                : localSlot >= 0 ? GameLoc.T($"{laps}바퀴  ·  방장이 코스를 선택합니다", $"{laps}周  ·  ホストがコースを選択します") : GameLoc.T("다음 레이스 대기 중", "次のレースを待っています");
            DrawLobbyHeader(GameLoc.T("온라인", "オンライン"), sub);

            var card = new Rect(36, 90, 882, 384);
            DrawStageCard(card);

            // Live Online Kart Customizer & Ready strip (mathematically guaranteed safe stitch padding!)
            var customCard = new Rect(36, 484, 882, 144);
            GameUi.CardBox(customCard, null, 20f, null, 5f);
            var cuIn = GameUi.CardContentRect(customCard, 4f);
            if (localSlot >= 0 && localSlot < Seats)
            {
                var me = slots[localSlot];
                int nd = KartRoster.DriverNames.Length;
                int myDriver = Mathf.Clamp(me.driver, 0, nd - 1);
                int myVeh = Mathf.Clamp(me.vehicle, 0, KartRoster.VehicleNames.Length - 1);
                int myPaint = me.paint;

                GameUi.Text(new Rect(cuIn.x + 4, cuIn.y, 220, 20), GameLoc.T($"내 카트 설정  (P{localSlot + 1})", $"マイカート設定  (P{localSlot + 1})"), 15, GameUi.Ink, true);
                GameUi.Text(new Rect(cuIn.x + 228, cuIn.y, 240, 20), GameLoc.T("캐릭터 선택", "キャラクター選択"), 12, GameUi.Muted, true);

                // Driver selection grid: one portrait card per driver (like the MainMenu garage row), replacing the
                // old prev/next driver Stepper. Clicking a card picks that driver through the same
                // RequestOnlineKartChange path, so the stage preview re-renders via stage.SetSeat.
                float gridW = cuIn.width - 8f, gridGap = 6f, cardW = (gridW - (nd - 1) * gridGap) / nd;
                for (int d = 0; d < nd; d++)
                {
                    bool on = myDriver == d;
                    var r = new Rect(cuIn.x + 4 + d * (cardW + gridGap), cuIn.y + 23, cardW, 52);
                    bool hov = r.Contains(Event.current.mousePosition);
                    Color fill = on ? Color.Lerp(GameUi.DriverPastels[d % GameUi.DriverPastels.Length], Color.white, 0.54f)
                        : hov ? GameUi.SunSoft : GameUi.Card;
                    if (on || hov) GameUi.Fill(new Rect(r.x + 2, r.y + 3, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, .18f), 12f);
                    GameUi.Fill(r, fill, 12f);
                    GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.6f : 1.4f, 12f);
                    GameUi.DrawDriverPortrait(new Rect(r.x + 6, r.center.y - 18, 36, 36), d, on ? GameUi.Cocoa : GameUi.CardBorder, false);
                    GameUi.Text(new Rect(r.x + 46, r.y, r.width - 50, r.height), KartRoster.DriverNames[d], 13, GameUi.Ink, true, TextAnchor.MiddleLeft);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        if (!on) { RequestOnlineKartChange(d, myVeh, myPaint); KartAudio.PlayUiSelect(); KartAudio.PlayDriverVoice(d, "idle", 1, 0.35f); }
                    }
                }
                if (lobbyFocus == OnlineSeatFocusBase()) GameUi.Outline(new Rect(cuIn.x + 4, cuIn.y + 23, gridW, 52), GameUi.Cocoa, 2.6f, 12f);

                if (Stepper(new Rect(cuIn.x + 4, cuIn.y + 81, 214, 30), KartRoster.VehicleNames[myVeh], out int dv))
                { RequestOnlineKartChange(myDriver, myVeh + dv, myPaint); KartAudio.PlayUiSelect(); }
                if (lobbyFocus == OnlineSeatFocusBase() + 1) GameUi.Outline(new Rect(cuIn.x + 4, cuIn.y + 81, 214, 30), GameUi.Cocoa, 2.6f, 10f);

                // Paint swatches when Basic Kart
                if (myVeh == 0)
                {
                    GameUi.Text(new Rect(cuIn.x + 228, cuIn.y + 81, 86, 30), GameLoc.T("차체 색", "ボディカラー"), 12, GameUi.Muted, true, TextAnchor.MiddleLeft);
                    for (int p = 0; p < KartRoster.PaintPresets.Length; p++)
                    {
                        var pr = new Rect(cuIn.x + 318 + p * 27, cuIn.y + 84, 22, 24);
                        int rgb = PaintInt(KartRoster.PaintPresets[p]);
                        if (rgb == myPaint) GameUi.Fill(new Rect(pr.x - 2, pr.y - 2, pr.width + 4, pr.height + 4), GameUi.Ink, 7f);
                        GameUi.Fill(pr, KartRoster.PaintPresets[p], 6f);
                        if (GUI.Button(pr, GUIContent.none, GUIStyle.none)) { RequestOnlineKartChange(myDriver, myVeh, rgb); KartAudio.PlayUiClick(); }
                    }
                    if (lobbyFocus == OnlineSeatFocusBase() + 2) GameUi.Outline(new Rect(cuIn.x + 316, cuIn.y + 82, 218, 28), GameUi.Cocoa, 2.6f, 7f);
                }
                else GameUi.Text(new Rect(cuIn.x + 228, cuIn.y + 81, 260, 30), GameLoc.T("기본 카트에서 색상 변경 가능", "ベーシックカートで色変更可能"), 12, GameUi.Muted, false, TextAnchor.MiddleLeft);

                DrawEmoteGuideStrip(new Rect(36, 634, 882, 38), myDriver);
            }
            else
            {
                GameUi.Text(cuIn, string.IsNullOrEmpty(Status) ? GameLoc.T("다음 레이스부터 자리에 자동 배정됩니다", "次のレースから自動で席に割り当てられます") : Status, 15, GameUi.Muted, true, TextAnchor.MiddleCenter);
            }
            if (localSlot >= 0) GameUi.Text(new Rect(36, 678, 882, 22), LobbyRules, 12, GameUi.Muted, true);

            // Right column: Join code, Phone QR Boarding Pass, Host Controls (100% safe inside stitched parchment!)
            float qx = 938, qw = 306;
            var codeCard = new Rect(qx, 90, qw, 146);
            GameUi.CardBox(codeCard, null, 22f, null, 6f);
            var coIn = GameUi.CardContentRect(codeCard, 4f);
            if (JoinCode != null)
            {
                if (GameUi.IconGlobe) GUI.DrawTexture(new Rect(coIn.x, coIn.y - 1, 22, 22), GameUi.IconGlobe, ScaleMode.ScaleToFit, true);
                GameUi.Text(new Rect(coIn.x + 28, coIn.y, coIn.width - 28, 20), GameLoc.T("참가 코드 (친구에게 공유)", "参加コード (友達に共有)"), 12, GameUi.Muted, true);
                GameUi.Text(new Rect(coIn.x, coIn.y + 22, coIn.width, 40), JoinCode, 32, GameUi.Ink, true);
                if (GameUi.Button(new Rect(coIn.x, coIn.yMax - 32, 134, 32), GameLoc.T("코드 복사", "コードコピー"), GameUi.Mint, GameUi.Ink, 14, true, 14f)) CopyLobbyJoinInfo();
                if (lobbyFocus == LobbyCopyFocus) GameUi.Outline(new Rect(coIn.x, coIn.yMax - 32, 134, 32), GameUi.Cocoa, 2.6f, 10f);
            }
            else if (IsHost)
            {
                if (GameUi.IconGlobe) GUI.DrawTexture(new Rect(coIn.x, coIn.y - 1, 22, 22), GameUi.IconGlobe, ScaleMode.ScaleToFit, true);
                GameUi.Text(new Rect(coIn.x + 28, coIn.y, coIn.width - 28, 20), GameLoc.T("같은 와이파이 IP로 참가", "同じWi-Fi IPで参加"), 12, GameUi.Muted, true);
                string ip = $"{Course03PhonePad.LanAddress()}:{lanPort}";
                GameUi.Text(new Rect(coIn.x, coIn.y + 24, coIn.width, 36), ip, 24, GameUi.Ink, true);
                if (GameUi.Button(new Rect(coIn.x, coIn.yMax - 32, 134, 32), GameLoc.T("IP 복사", "IPコピー"), GameUi.Card, GameUi.Ink, 13, true, 14f)) CopyLobbyJoinInfo();
                if (lobbyFocus == LobbyCopyFocus) GameUi.Outline(new Rect(coIn.x, coIn.yMax - 32, 134, 32), GameUi.Cocoa, 2.6f, 10f);
            }
            else
            {
                GameUi.Chip(new Rect(coIn.x, coIn.y, coIn.width, 26), GameLoc.T("LAN 연결됨", "LAN 接続済み"), GameUi.MintSoft, GameUi.Ink, 14);
                GameUi.Text(new Rect(coIn.x, coIn.y + 31, coIn.width, 34), GameLoc.T("방장  ", "ホスト  ") + slots[0].name, 17, GameUi.Ink, true, TextAnchor.MiddleCenter);
                int humans = slots.Count(slot => slot.owner != NoOwner);
                GameUi.BodyText(new Rect(coIn.x, coIn.yMax - 30, coIn.width, 26), GameLoc.T($"참가자  {humans} / {Seats}", $"参加者  {humans} / {Seats}"), 14, GameUi.Muted, true, TextAnchor.MiddleCenter);
            }

            DrawPhoneCard(new Rect(qx, 246, qw, 218), false);

            if (IsHost)
            {
                GameUi.Text(new Rect(qx, 474, 64, 32), GameLoc.T("바퀴 수", "周回数"), 14, GameUi.Ink, true);
                int[] lapOpts = { 1, 2, 3, 5 };
                for (int i = 0; i < lapOpts.Length; i++)
                {
                    var lapR = new Rect(qx + 68 + i * 50, 475, 44, 30);
                    if (GameUi.Button(lapR, lapOpts[i].ToString(),
                        laps == lapOpts[i] ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 14, true, 10f) && laps != lapOpts[i])
                    { laps = lapOpts[i]; GameSession.Laps = laps; GameSession.Save(); BroadcastRoster(); KartAudio.PlayUiClick(); }
                    if (lobbyFocus == 3 && laps == lapOpts[i]) GameUi.Outline(lapR, GameUi.Cocoa, 2.6f, 10f);
                }

                if (GameUi.ButtonEx(new Rect(qx, 514, qw, 38), fillWithCpu ? GameLoc.T("빈자리 CPU  켜짐", "空席CPU  ON") : GameLoc.T("빈자리 CPU  꺼짐", "空席CPU  OFF"),
                    fillWithCpu ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 14, true, 12f, focused: lobbyFocus == 4))
                { ToggleCpuFill(); }

                int humans = 0, readyCount = 0;
                for (int i = 0; i < Seats; i++)
                {
                    if (slots[i].owner == NoOwner) continue;
                    humans++;
                    if (i == 0 || IsSeatReady(i)) readyCount++;
                }
                bool allReady = readyCount == humans;
                string progress = allReady ? GameLoc.T($"준비 완료  {readyCount} / {humans}", $"準備完了  {readyCount} / {humans}")
                    : GameLoc.T($"준비 중인 참가자  {humans - readyCount}명", $"準備中  {humans - readyCount}人");
                GameUi.Chip(new Rect(qx, 562, qw, 34), progress, allReady ? GameUi.MintSoft : GameUi.SunSoft, GameUi.Ink, 15);
                string start = allReady ? GameLoc.T("레이스 시작   ›", "レース開始   ›") : GameLoc.T("지금 시작   ›", "今すぐ開始   ›");
                if (GameUi.ButtonEx(new Rect(qx, 604, qw, 54), start, GameUi.Sun, GameUi.Ink, 20, true, 16f, focused: !showLobbySound && lobbyFocus == 0))
                { KartAudio.PlayUiStart(); StartRace(); }
            }
            else if (localSlot >= 0)
            {
                GameUi.CardBox(new Rect(qx, 474, qw, 122), GameUi.Cream, 18f, GameUi.CardBorder, 4f);
                GameUi.Chip(new Rect(qx + 28, 496, qw - 56, 34), ready ? GameLoc.T("준비 완료", "準備完了") : GameLoc.T("준비 중", "準備中"),
                    ready ? GameUi.Mint : GameUi.SunSoft, GameUi.Ink, 16);
                GameUi.Text(new Rect(qx + 12, 536, qw - 24, 34), ready ? GameLoc.T("방장이 시작할 때까지 기다려 주세요", "ホストの開始をお待ちください")
                    : GameLoc.T("카트를 고른 뒤 준비를 눌러 주세요", "カートを選んで準備完了を押してください"), 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GameUi.ButtonEx(new Rect(qx, 604, qw, 54), ready ? GameLoc.T("준비 취소", "準備を取り消す") : GameLoc.T("준비", "準備完了"),
                    ready ? GameUi.Cream : GameUi.Sun, GameUi.Ink, 19, true, 16f, focused: lobbyFocus == 0))
                    ToggleOnlineReady();
            }

            if (GameUi.ButtonEx(new Rect(qx, 666, qw, 38), GameLoc.T("대기방 나가기", "待機室を出る"), GameUi.Cream, GameUi.Ink, 15, true, 13f, focused: lobbyFocus == (IsHost || localSlot >= 0 ? 1 : 0)))
            { KartAudio.PlayUiBack(); Leave(); }
        }
    }
}
