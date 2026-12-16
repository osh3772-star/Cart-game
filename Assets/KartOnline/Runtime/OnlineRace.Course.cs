using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Game;
using KartUnity.Courses;
using KartUnity.Audio;

namespace KartUnity.Online
{
    public partial class OnlineRace
    {
        // The room lives on the persistent NetworkManager. A course is a race setting,
        // not part of the connection protocol. Only load a scene once the host starts.
        string selectedCourse;
        string LobbyCourse => selectedCourse ?? CourseId;
        bool roomFalls;

        void ToggleRoomFalls()
        {
            if (!IsHost || State != Phase.Lobby || preparing || showLobbySound ||
                CourseDrop.For(LobbyCourse).Length == 0) return;
            roomFalls = !roomFalls;
            GameSession.SetFalls(LobbyCourse, roomFalls);
            if (mode == GameMode.Online) readyMask = 1;
            BroadcastRoster();
        }
        bool preparing, loadRequested, localLoaded;
        int loadRound;
        double loadDeadline, nextAck;
        readonly HashSet<ulong> loadedPeers = new HashSet<ulong>();
        static OnlineRace transferring;
        bool resumedRoom;

        void SelectCourse(string id)
        {
            if (CourseCatalog.Find(id) == null || id == selectedCourse) return;
            selectedCourse = id;
            if (IsHost)
            {
                roomFalls = GameSession.FallsFor(id);
                // Standalone bots exercise both rules without touching saved settings.
                if (Flag("-kart-bot") && CourseDrop.For(id).Length > 0)
                {
                    if (Arg("-kart-falls") == "off") roomFalls = false;
                    else if (Flag("-kart-rescue-trial") || Arg("-kart-falls") == "on") roomFalls = true;
                }
            }
            lobbyScenery = lobbyCourseSymbol = null;
            Debug.Log("[Room] course=" + id);
        }

        void ChangeRoomCourse(int step)
        {
            if (!IsHost || mode != GameMode.Online || State != Phase.Lobby || preparing) return;
            var list = CourseCatalog.Courses;
            int index = Array.FindIndex(list, c => c.id == LobbyCourse);
            SelectCourse(list[(index + step + list.Length) % list.Length].id);
            readyMask = 1;
            BroadcastRoster();
            roomList?.UpdateCourseAsync(LobbyCourse);
            KartAudio.PlayUiSelect();
        }

        void RegisterCourseMessages(CustomMessagingManager messages)
        {
            messages.RegisterNamedMessageHandler("course-load", (sender, r) =>
            {
                if (IsHost || sender != NetworkManager.ServerClientId) return;
                r.ReadValueSafe(out int round);
                r.ReadValueSafe(out string id);
                if (round <= loadRound || CourseCatalog.Find(id) == null) return;
                PrepareCourse(round, id);
            });
            messages.RegisterNamedMessageHandler("course-loaded", (sender, r) =>
            {
                if (!IsHost || !preparing) return;
                r.ReadValueSafe(out int round);
                r.ReadValueSafe(out string id);
                if (round != loadRound || id != LobbyCourse) return;
                if (!slots.Any(s => s.owner == sender)) return;   // seat/Owns validation first, like the other messages: liveness only for a seated peer
                Heard(sender);
                loadedPeers.Add(sender);
            });
            messages.RegisterNamedMessageHandler("course-cancel", (sender, r) =>
            {
                if (IsHost || sender != NetworkManager.ServerClientId) return;
                r.ReadValueSafe(out int round);
                byte reason = 0;
                if (r.TryBeginRead(1)) r.ReadValue(out reason);   // 1 = host cancelled manually, absent/0 = timeout
                if (round == loadRound) CancelPreparation(reason != 0 ? GameLoc.T("호스트가 코스 준비를 취소했어요.", "ホストがコース準備をキャンセルしました。") : null);
            });
        }

        void RequestRace()
        {
            if (preparing) return;
            int round = loadRound + 1;
            string id = LobbyCourse;
            PrepareCourse(round, id);
            ToClients("course-load", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(round);
                w.WriteValueSafe(id);
            });
        }

        void PrepareCourse(int round, string id)
        {
            SelectCourse(id);
            loadRound = round;
            preparing = loadRequested = true;
            localLoaded = false;
            loadedPeers.Clear();
            loadDeadline = LocalNow + 35;
            nextAck = 0;
            showLobbySound = false;
        }

        void CancelPreparation(string message = null)
        {
            PrimeUiStick();   // back to the lobby this frame: a stick held tilted through the prep wait must not cross as a fresh edge and jump lobby focus
            preparing = loadRequested = localLoaded = false;
            loadedPeers.Clear();
            GameTransition.Toast(message ?? GameLoc.T("코스 로딩 시간이 초과됐어요. 다시 시작해 주세요.", "コースの読み込みがタイムアウトしました。やり直してください。"), GameUi.Sun);
            if (IsHost) PromoteWaiting();   // peers who joined during loading take a seat now
        }

        // Manual exit from the course-loading wait screen: the host cancels the round for
        // everyone and returns to the lobby; a client leaves the room.
        void CancelCourseLoad()
        {
            if (IsHost)
            {
                ToClients("course-cancel", (ref FastBufferWriter w) => { w.WriteValueSafe(loadRound); w.WriteValueSafe((byte)1); });
                CancelPreparation(GameLoc.T("코스 준비를 취소했어요.", "コース準備をキャンセルしました。"));
            }
            else Leave();
        }

        // Move the room state across a synchronous scene change, without leaving Relay.
        // Never carry cameras, vehicles, or track components from the unloaded scene.
        void ResumeRoom()
        {
            var prior = transferring;
            transferring = null;
            if (ReferenceEquals(prior, null)) return;
            resumedRoom = true;
            if (!Net || !Net.IsListening) { Status = GameLoc.T("방과 연결이 끊겼습니다.", "ルームとの接続が切れました。"); return; }
            session = prior.session;
            JoinCode = prior.JoinCode;
            lanPort = prior.lanPort;   // actual listen port (may have fallen back past a busy 7777); the new scene's serialized default would misdisplay it
            playerName = prior.playerName;
            slots = prior.slots;
            localSlot = prior.localSlot;
            laps = prior.laps;
            fillWithCpu = prior.fillWithCpu;
            readyMask = prior.readyMask;
            cpuSeatsShown = prior.cpuSeatsShown;
            Array.Copy(prior.cpuRolled, cpuRolled, cpuRolled.Length);
            Array.Copy(prior.cpuDriver, cpuDriver, cpuDriver.Length);
            Array.Copy(prior.cpuVehicle, cpuVehicle, cpuVehicle.Length);
            Array.Copy(prior.cpuPaint, cpuPaint, cpuPaint.Length);
            clockOffset = prior.clockOffset;
            offsetSamples.AddRange(prior.offsetSamples);
            foreach (var pair in prior.waiting) waiting[pair.Key] = pair.Value;
            foreach (var pair in prior.choices) choices[pair.Key] = pair.Value;
            foreach (var id in prior.lastHeard.Keys) lastHeard[id] = LocalNow;
            transport = Net.GetComponent<UnityTransport>();
            roomList = prior.roomList; roomList?.Rebind(this);
            State = Phase.Lobby;
            mode = GameMode.Online;
            SelectCourse(prior.LobbyCourse);
            roomFalls = prior.roomFalls;
            preparing = true;
            loadRound = prior.loadRound;
            loadDeadline = prior.loadDeadline;
            loadedPeers.UnionWith(prior.loadedPeers);
            throwPeers.UnionWith(prior.throwPeers);
            BindRoom();
            PrimeUiStick();   // room resume in the new scene: a held tilt must not jump lobby focus on the first frame
            Debug.Log("[Room] rebound " + CourseId + " slot=" + localSlot);
        }

        void TickCourseLoad()
        {
            if (loadRequested)
            {
                loadRequested = false;
                if (CourseId != LobbyCourse)
                {
                    var target = CourseCatalog.Find(LobbyCourse);
                    if (target == null || !Application.CanStreamedLevelBeLoaded(target.scene))
                    {
                        Leave();
                        Status = GameLoc.T("코스를 불러올 수 없습니다. 게임을 업데이트해 주세요.", "コースを読み込めません。ゲームをアップデートしてください。");
                        return;
                    }
                    if (GameTransition.Busy) { loadRequested = true; return; }   // another fade is running; retry next frame (FadeToScene drops loads while busy)
                    Net.OnClientConnectedCallback -= OnClientConnected;
                    Net.OnClientDisconnectCallback -= OnClientDisconnected;
                    Net.OnTransportFailure -= OnTransportFailure;
                    transferring = this;
                    GameTransition.FadeToScene(target.scene);   // async loading card with progress, like every other course entry; a synchronous LoadScene froze the last frame
                    enabled = false;
                    return;
                }
            }
            if (!localLoaded)
            {
                localLoaded = true;
                Debug.Log("[Room] loaded " + CourseId + " round=" + loadRound);
            }
            if (!IsHost)
            {
                if (LocalNow > loadDeadline + 5) { Leave(); Status = GameLoc.T("방장 응답 시간 초과", "ホスト応答タイムアウト"); return; }
                if (!Net.IsConnectedClient || LocalNow < nextAck) return;
                nextAck = LocalNow + .75;
                Ping();
                ToHost("course-loaded", (ref FastBufferWriter w) =>
                {
                    w.WriteValueSafe(loadRound);
                    w.WriteValueSafe(CourseId);
                });
                return;
            }
            if (slots.All(s => s.owner == NoOwner || s.owner == Net.LocalClientId || loadedPeers.Contains(s.owner)))
            {
                preparing = false;
                StartLoadedRace();
            }
            else if (LocalNow > loadDeadline)
            {
                ToClients("course-cancel", (ref FastBufferWriter w) => w.WriteValueSafe(loadRound));
                CancelPreparation();
            }
        }
    }
}
