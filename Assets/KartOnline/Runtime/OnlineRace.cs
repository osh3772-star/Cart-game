using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Garage;

namespace KartUnity.Online
{
    // Online race on the selected course (DESIGN_online_multiplayer.md).
    //  - Each PC simulates its own kart (Course03Drive) and sends its state 30 times a second.
    //  - The host decides the roster, the start time, standings and finish, item pods and honey puddles,
    //    and drives the CPU karts. A player who leaves mid-race is taken over by a CPU from their last state.
    //  - Connection: a Unity Relay session with a join code (internet), or a direct IP on the same network.
    // Netcode for GameObjects carries the connection; game data travels as named messages.
    public partial class OnlineRace : MonoBehaviour, ICourse03ItemNet
    {
        [Header("Scene")]
        public Course03Track course;
        public Course03Items items;
        public Course03PhonePad phone;
        public Camera chaseCamera;
        public Collider[] cameraFloor;
        public GameObject racerPrefab;
        public GarageCatalog catalog;          // character + vehicle models; racerPrefab is the fallback
        public Material sparkMaterial, bubbleMaterial;
        public Mesh bubbleMesh;

        [Header("Rules")]
        public int maxSlots = 4;
        public int laps = 3;
        public ushort lanPort = 7777;
        public bool fillWithCpu = true;

        public enum Phase { Menu, Connecting, Lobby, Countdown, Racing, Results }
        public Phase State { get; private set; } = Phase.Menu;
        public string JoinCode { get; private set; }
        public string Status { get; private set; } = "";
        public int LocalSlot => localSlot;
        public double HostNow => Net && !Net.IsServer ? LocalNow + clockOffset : LocalNow;

        const ulong NoOwner = ulong.MaxValue;
        const int WireRevision = 9;              // 8 added trick phase, 9 sends visual yaw, posture and contact phase
        const float SendInterval = 1f / 30f;
        static double LocalNow => Time.realtimeSinceStartupAsDouble;

        class Slot
        {
            public ulong owner = NoOwner; public string name = ""; public bool cpu;
            public int driver, vehicle, paint = 0xF08C78;
            public Course03Drive kart; public RemoteKart remote;
            public bool hasState; public KartNetState last;
            public bool finished; public float finishTime;
            public double crossAt = -1;              // time of the first state past the last lap (finish precision ~1 state)
            public bool local;                       // local multiplayer: another person on this PC
            public KeyScheme keys = KeyScheme.All;   // local multiplayer: which keys drive it (None = phone only)
            public bool phoneSeen; public double phoneLost = -1;
            public bool Active => owner != NoOwner || cpu;
        }

        Slot[] slots;
        int localSlot = -1;
        double startHostTime, clockOffset, firstFinish = -1, lastSend, lastStandings, lastPing;
        readonly List<double> offsetSamples = new List<double>();
        readonly Dictionary<ulong, string> waiting = new Dictionary<ulong, string>();   // joined while racing
        readonly Dictionary<ulong, double> lastHeard = new Dictionary<ulong, double>();  // host: last message from each client
        public const double SilentAfter = .5, DropAfter = 3.0;
        List<(int slot, bool finished, float time)> standings = new List<(int, bool, float)>();
        System.Random dice = new System.Random();
        UnityTransport transport;
        ISession session;
        int nextPuddle = 1, nextBalloon = 1;
        readonly HashSet<int> burstBalloons = new HashSet<int>();   // host: balloon hits already relayed
        string playerName = "Player";
        bool handlersRegistered;

        // Host statistics for tests and the results file.
        int claims, grants, honeySpawned, honeyHits, takeovers, balloonsThrown, balloonHits, clouds;

        NetworkManager Net => NetworkManager.Singleton;
        bool IsHost => Net && Net.IsServer;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            TourLens.Attach(chaseCamera,TourStage.Mount(course));
            slots = new Slot[maxSlots];
            for (int i = 0; i < maxSlots; i++) slots[i] = new Slot();
            Application.runInBackground = true;
            if (Application.isBatchMode) Application.targetFrameRate = 60;   // headless test peers
            playerName = Arg("-kart-name") ?? PlayerPrefs.GetString("kart.name", "Player" + UnityEngine.Random.Range(10, 99));
            if (int.TryParse(Arg("-kart-laps"), out int l)) laps = Mathf.Clamp(l, 1, 9);
            if (ushort.TryParse(Arg("-kart-port"), out ushort port)) lanPort = port;
            trace = Flag("-kart-trace");
            // Shared effect dots and the water balloon look (not set in the scenes).
            if (sparkMaterial) Course03Fx.material = sparkMaterial;
            if (items) { if (!items.balloonMesh) items.balloonMesh = bubbleMesh; if (!items.balloonMaterial) items.balloonMaterial = bubbleMaterial; }
            if (!GameSession.FromMenu)
            {
                GameSession.Load();
                if (int.TryParse(Arg("-kart-driver"), out int d)) GameSession.Driver = Mathf.Clamp(d, 0, KartRoster.DriverNames.Length - 1);
                if (int.TryParse(Arg("-kart-vehicle"), out int v)) GameSession.Vehicle = Mathf.Clamp(v, 0, KartRoster.VehicleNames.Length - 1);
            }
        }

        GameMode mode = GameMode.Online;
        bool fromMenu, autostartLocal, paused, trace;
        double pausedAt;
        int lastCountdownTick = 4, lastTrackedLap, lastTrackedRank = -1, prevLobbyCount;
        bool countdownGoPlayed;

        void Start()
        {
            fromMenu = GameSession.FromMenu; GameSession.FromMenu = false;
            if (pendingJoin != null)
            {
                string pending = pendingJoin;
                pendingJoin = null;
                codeInput = pending;
                JoinOnline(pending);
                return;
            }
            if (fromMenu)
            {
                mode = GameSession.Mode; laps = GameSession.Laps;
                if (mode == GameMode.Local) { fillWithCpu = true; HostLocal(false); return; }
                if (mode != GameMode.Online) { fillWithCpu = mode == GameMode.Solo; playerName = KartRoster.DriverNames[GameSession.Driver]; HostLocal(); }
                return;
            }
            if (Flag("-kart-local")) { mode = GameMode.Local; fillWithCpu = true; HostLocal(false); return; }
            if (Flag("-kart-solo")) { mode = GameMode.Solo; if (Arg("-kart-name") == null) playerName = KartRoster.DriverNames[GameSession.Driver]; HostLocal(); return; }
            if (Flag("-kart-lan-host")) HostLan();
            else if (Arg("-kart-lan-join") != null) JoinLan(Arg("-kart-lan-join"));
            else if (Flag("-kart-relay-host")) HostOnline();
            else if (Arg("-kart-relay-join") != null) JoinOnline(ReadCode(Arg("-kart-relay-join")));
        }

        void EnsureNetwork()
        {
            ushort protocol = (ushort)(WireRevision * 100 + course.CourseId switch
                {
                    "course01" => 1, "course02" => 2, "course03" => 3,
                    "course04" => 4, "course05" => 5,
                    "course06" => 6, "course07" => 7,
                    "course08" => 8, "course09" => 9, "course10" => 10, "course11" => 11,
                    _ => 0
                });
            // Netcode keeps the manager alive when the player changes tracks.
            if (Net)
            {
                transport = Net.GetComponent<UnityTransport>();
                if (!Net.IsListening) Net.NetworkConfig.ProtocolVersion = protocol;
                return;
            }
            var go = new GameObject("NetworkManager");
            transport = go.AddComponent<UnityTransport>();
            transport.DisconnectTimeoutMS = 10000;    // a crashed peer is noticed in 10 s, then a CPU takes its kart
            transport.HeartbeatTimeoutMS = 500;
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport,
                // Scene management is disabled. Refuse peers on a different track before streaming transforms.
                // Course number + wire revision: peers on another track or an older build (no bumps, balloons, clouds) are refused.
                ProtocolVersion = protocol,
                EnableSceneManagement = false, ConnectionApproval = false, TickRate = 30 };
        }

        // Solo and time attack: a host only this PC can reach (loopback), so no firewall prompt; CPUs fill the grid.
        public void HostLocal(bool autostart = true)
        {
            EnsureNetwork();
            for (ushort p = (ushort)(lanPort + 31); p < lanPort + 41; p++)
            {
                transport.SetConnectionData("127.0.0.1", p, "127.0.0.1");
                if (Net.StartHost()) { autostartLocal = autostart; OnStarted(); if (mode == GameMode.Local) InitLocalLobby(); return; }
            }
            Fail("로컬 레이스를 시작하지 못했습니다");
        }

        public void HostLan()
        {
            EnsureNetwork();
            transport.SetConnectionData("127.0.0.1", lanPort, "0.0.0.0");
            if (Net.StartHost()) OnStarted(); else Fail($"Could not open port {lanPort}");
        }

        public void JoinLan(string address)
        {
            EnsureNetwork();
            transport.SetConnectionData(address.Trim(), lanPort);
            State = Phase.Connecting; Status = $"{address}:{lanPort} 에 연결 중...";
            if (Net.StartClient()) OnStarted(); else Fail("클라이언트를 시작하지 못했습니다");
        }

        public async void HostOnline()
        {
            State = Phase.Connecting; Status = "온라인 방을 만드는 중...";
            if (!await SignIn()) return;
            try
            {
                EnsureNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = maxSlots, IsPrivate = true }.WithRelayNetwork());
                JoinCode = session.Code;
                var file = Arg("-kart-code-file");
                if (file != null) File.WriteAllText(file, JoinCode);
                OnStarted();
            }
            catch (Exception e) { Fail("방을 만들지 못했습니다: " + e.Message); }
        }

        public async void JoinOnline(string code)
        {
            code = CleanRoomCode(code);
            if (code.Length != CodeLength) { Status = "참가 코드 6자리를 입력해 주세요."; return; }
            State = Phase.Connecting; Status = code + " 방에 참가하는 중...";
            if (!await SignIn()) return;
            try
            {
                EnsureNetwork();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode = session.Code;
                OnStarted();
            }
            catch (Exception e)
            {
                if (!this) return;
                Leave();
                Debug.LogWarning("[Online] Join failed: " + e.Message);
                Fail("참가 실패 · 코드와 코스를 확인하거나 방장의 초대 복사를 사용하세요.");
            }
        }

        async Task<bool> SignIn()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    var options = new InitializationOptions();
                    options.SetProfile(Arg("-kart-profile") ?? "kart" + UnityEngine.Random.Range(1000, 9999));
                    await UnityServices.InitializeAsync(options);
                }
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                return true;
            }
            catch (Exception e)
            {
                Fail("온라인 서비스를 쓸 수 없습니다 (Unity Cloud 연결과 Relay 사용 설정을 확인하세요): " + e.Message);
                return false;
            }
        }

        static int PaintInt(Color32 c) => c.r << 16 | c.g << 8 | c.b;
        static Color PaintColor(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        void MyKart(Slot s) { s.driver = GameSession.Driver; s.vehicle = GameSession.Vehicle; s.paint = PaintInt(GameSession.Paint); }

        string ReadCode(string value) => value.StartsWith("@") && File.Exists(value.Substring(1)) ? File.ReadAllText(value.Substring(1)).Trim() : value;

        void OnStarted()
        {
            RegisterHandlers();
            Net.OnClientConnectedCallback += OnClientConnected;
            Net.OnClientDisconnectCallback += OnClientDisconnected;
            Net.OnTransportFailure += OnTransportFailure;
            if (IsHost)
            {
                State = Phase.Lobby; Status = JoinCode != null ? "참가 코드 " + JoinCode : $"같은 네트워크에서 {Course03PhonePad.LanAddress()}:{lanPort} 로 참가";
                slots[0].owner = Net.LocalClientId; slots[0].name = playerName; localSlot = 0; MyKart(slots[0]);
                BroadcastRoster();
                if (!autostartLocal) KartAudio.PlayLobbyBgm();
            }
            else if (Net.IsConnectedClient) OnClientConnected(Net.LocalClientId);   // a Relay join may finish connecting first
        }

        public void Leave()
        {
            try { session?.LeaveAsync(); } catch { }
            session = null;
            if (Net)
            {
                Net.OnClientConnectedCallback -= OnClientConnected;
                Net.OnClientDisconnectCallback -= OnClientDisconnected;
                Net.OnTransportFailure -= OnTransportFailure;
                if (Net.IsListening) Net.Shutdown();
            }
            handlersRegistered = false;
            waiting.Clear();
            choices.Clear();
            lastHeard.Clear();
            offsetSamples.Clear();
            clockOffset = lastPing = 0;
            LobbyReset();
            editingCode = true;
            selectCode = codeInput.Length > 0;
            ClearKarts();
            for (int i = 0; i < maxSlots; i++) slots[i] = new Slot();
            localSlot = -1; JoinCode = null; State = Phase.Menu;
        }

        void Fail(string message) { Status = message; Debug.LogWarning("[Online] " + message); if (State == Phase.Connecting) State = Phase.Menu; }

        void OnTransportFailure() { Fail("네트워크 연결이 끊겼습니다"); Leave(); }

        void OnClientConnected(ulong id)
        {
            Debug.Log($"[Online] connect id={id} local={Net.LocalClientId} host={IsHost}");
            if (!IsHost && id == Net.LocalClientId)
            {
                Status = "연결됨";
                int driver = GameSession.Driver, vehicle = GameSession.Vehicle, paint = PaintInt(GameSession.Paint);
                ToHost("j", (ref FastBufferWriter w) => { w.WriteValueSafe(playerName); w.WriteValueSafe((byte)driver); w.WriteValueSafe((byte)vehicle); w.WriteValueSafe(paint); });
                for (int i = 0; i < 5; i++) Ping();
            }
        }

        void OnClientDisconnected(ulong id)
        {
            // Host shutdown can run after the track has been unloaded. Never spawn a replacement on exit.
            if (!this || !course || !Net || (IsHost && Net.ShutdownInProgress)) return;
            Debug.Log($"[Online] disconnect id={id} local={Net.LocalClientId} host={IsHost} state={State} t={HostNow - startHostTime:0.00} reason='{Net.DisconnectReason}'");
            if (!IsHost)
            {
                if (id == Net.LocalClientId || id == NetworkManager.ServerClientId)
                {
                    Status = "호스트와 연결이 끊겼습니다";
                    bool racing = State == Phase.Racing || State == Phase.Countdown;
                    Leave();
                    Status = racing ? "호스트가 나가서 레이스가 끝났습니다" : "호스트와 연결이 끊겼습니다";
                }
                return;
            }
            waiting.Remove(id); lastHeard.Remove(id);
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (s.owner != id) continue;
                s.owner = NoOwner;
                if (State == Phase.Racing || State == Phase.Countdown)
                {
                    // A CPU continues the race from the player's last known state.
                    s.cpu = true; s.name += " (CPU)"; takeovers++;
                    var last = s.last;
                    if (s.remote) Destroy(s.remote.gameObject);
                    s.remote = null;
                    s.kart = SpawnDrive(i, false);
                    if (s.hasState) s.kart.Adopt(last.position, last.heading, last.speed, last.distance, last.laps, last.Has(KartNetState.LapStarted), last.nextCheckpoint);
                }
                else { s.cpu = false; s.name = ""; }
            }
            BroadcastRoster();
        }

        // ------------------------------------------------------------------ messages
        delegate void WriteFn(ref FastBufferWriter w);

        void SendTo(string name, ulong client, WriteFn write, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            var w = new FastBufferWriter(128, Allocator.Temp, 8192);
            try { write(ref w); Net.CustomMessagingManager.SendNamedMessage(name, client, w, delivery); }
            finally { w.Dispose(); }
        }

        void ToClients(string name, WriteFn write, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced, ulong except = NoOwner)
        {
            // Peers that went quiet get no streamed states: on a LAN, packets to a crashed game bounce back as
            // errors that starve the host's socket for everyone else. Reliable messages always go out.
            foreach (ulong id in Net.ConnectedClientsIds.ToArray())
                if (id != Net.LocalClientId && id != except && !(delivery == NetworkDelivery.UnreliableSequenced && Silent(id))) SendTo(name, id, write, delivery);
        }

        void ToHost(string name, WriteFn write, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced) => SendTo(name, NetworkManager.ServerClientId, write, delivery);

        void RegisterHandlers()
        {
            if (handlersRegistered) return;
            handlersRegistered = true;
            var m = Net.CustomMessagingManager;
            // Host side
            m.RegisterNamedMessageHandler("j", (sender, r) =>
            {
                Heard(sender); r.ReadValueSafe(out string name);
                byte d = 0, v = 0; int paint = 0xF08C78;
                if (r.TryBeginRead(6)) { r.ReadValue(out d); r.ReadValue(out v); r.ReadValue(out paint); }
                HostJoin(sender, name, d, v, paint);
            });
            m.RegisterNamedMessageHandler("p", (sender, r) => { Heard(sender); r.ReadValueSafe(out double sent); double now = LocalNow; SendTo("po", sender, (ref FastBufferWriter w) => { w.WriteValueSafe(sent); w.WriteValueSafe(now); }); });
            m.RegisterNamedMessageHandler("c", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out short pod); if (Owns(sender, slot)) HostClaim(slot, pod); });
            m.RegisterNamedMessageHandler("h", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); if (Owns(sender, slot)) HostHoney(station, lateral); });
            m.RegisterNamedMessageHandler("x", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out int puddle); r.ReadValueSafe(out bool blocked); if (Owns(sender, slot)) HostHit(puddle); });
            m.RegisterNamedMessageHandler("b", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); if (Owns(sender, slot)) HostBalloon(slot, station, lateral); });
            m.RegisterNamedMessageHandler("bx", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out int id); if (Owns(sender, slot)) HostBalloonHit(id); });
            m.RegisterNamedMessageHandler("k", (sender, r) => { r.ReadValueSafe(out byte slot); if (Owns(sender, slot)) HostCloud(slot); });
            // Both: kart states (client -> host -> other clients)
            m.RegisterNamedMessageHandler("s", (sender, r) => { Heard(sender); ReceiveState(sender, ReadState(ref r)); });
            // Client side
            m.RegisterNamedMessageHandler("po", (sender, r) => { r.ReadValueSafe(out double sent); r.ReadValueSafe(out double hostTime); AddClockSample(sent, hostTime); });
            m.RegisterNamedMessageHandler("w", (sender, r) => { r.ReadValueSafe(out int slot); Status = slot >= 0 ? $"P{slot + 1} 로 참가했습니다" : slot == -1 ? "레이스 진행 중: 다음 판부터 참가합니다" : "방이 가득 찼습니다"; });
            m.RegisterNamedMessageHandler("r", (sender, r) => ReadRoster(ref r));
            m.RegisterNamedMessageHandler("go", (sender, r) => { r.ReadValueSafe(out double start); r.ReadValueSafe(out int lapCount); BeginRace(start, lapCount); });
            m.RegisterNamedMessageHandler("g", (sender, r) => { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte item); if (slot == localSlot && slots[slot].kart) slots[slot].kart.GrantItem((Course03Item)item); });
            m.RegisterNamedMessageHandler("ph", (sender, r) => { r.ReadValueSafe(out short pod); r.ReadValueSafe(out float until); items.HidePod(pod, until); });
            m.RegisterNamedMessageHandler("hs", (sender, r) => { r.ReadValueSafe(out int id); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); r.ReadValueSafe(out float armed); items.SpawnHoney(id, station, lateral, armed); });
            m.RegisterNamedMessageHandler("hr", (sender, r) => { r.ReadValueSafe(out int id); items.RemoveHoney(id); });
            m.RegisterNamedMessageHandler("bs", (sender, r) =>
            {
                r.ReadValueSafe(out int id); r.ReadValueSafe(out byte shooter); r.ReadValueSafe(out int target);
                r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); r.ReadValueSafe(out float t0);
                if (State == Phase.Countdown || State == Phase.Racing || State == Phase.Results) items.SpawnBalloon(id, shooter, target, station, lateral, t0);
            });
            m.RegisterNamedMessageHandler("br", (sender, r) => { r.ReadValueSafe(out int id); items.RemoveBalloon(id); });
            m.RegisterNamedMessageHandler("ks", (sender, r) => { r.ReadValueSafe(out byte shooter); r.ReadValueSafe(out byte mask); ApplyCloud(shooter, mask); });
            m.RegisterNamedMessageHandler("st", (sender, r) => standings = ReadStandings(ref r));
            m.RegisterNamedMessageHandler("end", (sender, r) => { standings = ReadStandings(ref r); EndRace(); });
            m.RegisterNamedMessageHandler("lob", (sender, r) => BackToLobbyLocal());
            RegisterLobbyHandlers(m);
        }

        bool Silent(ulong id) => lastHeard.TryGetValue(id, out double t) && LocalNow - t > SilentAfter;
        void Heard(ulong id) { if (IsHost && id != Net.LocalClientId) lastHeard[id] = LocalNow; }

        bool Owns(ulong sender, int slot) => slot >= 0 && slot < maxSlots && slots[slot].owner == sender;

        static void WriteState(ref FastBufferWriter w, KartNetState s)
        {
            w.WriteValueSafe(s.slot); w.WriteValueSafe(s.time); w.WriteValueSafe(s.position);
            w.WriteValueSafe(s.heading); w.WriteValueSafe(s.speed); w.WriteValueSafe(s.distance); w.WriteValueSafe(s.lateral); w.WriteValueSafe(s.slide);
            w.WriteValueSafe(s.laps); w.WriteValueSafe(s.nextCheckpoint); w.WriteValueSafe(s.flags); w.WriteValueSafe(s.steer);
            w.WriteValueSafe(s.fx);
            w.WriteValueSafe(s.posePhase);
            w.WriteValueSafe(s.posture); w.WriteValueSafe(s.contact); w.WriteValueSafe(s.contactPhase);
        }

        static KartNetState ReadState(ref FastBufferReader r)
        {
            var s = new KartNetState();
            r.ReadValueSafe(out s.slot); r.ReadValueSafe(out s.time); r.ReadValueSafe(out s.position);
            r.ReadValueSafe(out s.heading); r.ReadValueSafe(out s.speed); r.ReadValueSafe(out s.distance); r.ReadValueSafe(out s.lateral); r.ReadValueSafe(out s.slide);
            r.ReadValueSafe(out s.laps); r.ReadValueSafe(out s.nextCheckpoint); r.ReadValueSafe(out s.flags); r.ReadValueSafe(out s.steer);
            r.ReadValueSafe(out s.fx);
            r.ReadValueSafe(out s.posePhase);
            r.ReadValueSafe(out s.posture); r.ReadValueSafe(out s.contact); r.ReadValueSafe(out s.contactPhase);
            return s;
        }

        void Ping() { lastPing = LocalNow; double now = LocalNow; ToHost("p", (ref FastBufferWriter w) => w.WriteValueSafe(now)); }

        void AddClockSample(double sent, double hostTime)
        {
            double now = LocalNow;
            offsetSamples.Add(hostTime + (now - sent) / 2 - now);
            if (offsetSamples.Count > 9) offsetSamples.RemoveAt(0);
            var sorted = offsetSamples.OrderBy(x => x).ToList();
            clockOffset = sorted[sorted.Count / 2];
        }

        // ------------------------------------------------------------------ roster
        readonly Dictionary<ulong, (int d, int v, int paint)> choices = new Dictionary<ulong, (int, int, int)>();

        void HostJoin(ulong sender, string name, int driver = 0, int vehicle = 0, int paint = 0xF08C78)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Substring(0, Math.Min(name.Length, 16));
            if (choices.TryGetValue(sender, out var known) && driver == 0 && vehicle == 0 && paint == 0xF08C78) (driver, vehicle, paint) = known;
            choices[sender] = (Mathf.Clamp(driver, 0, KartRoster.DriverNames.Length - 1), Mathf.Clamp(vehicle, 0, KartRoster.VehicleNames.Length - 1), paint);
            if (Array.Exists(slots, seat => seat.owner == sender)) { BroadcastRoster(); return; }
            if (State != Phase.Lobby) { waiting[sender] = name; SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(-1)); BroadcastRoster(); return; }
            int slot = Array.FindIndex(slots, s => !s.Active || (s.cpu && s.owner == NoOwner));
            if (slot < 0) { SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(-2)); return; }
            slots[slot].owner = sender; slots[slot].cpu = false; slots[slot].name = name;
            (slots[slot].driver, slots[slot].vehicle, slots[slot].paint) = choices[sender];
            SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(slot));
            BroadcastRoster();
        }

        void BroadcastRoster()
        {
            if (!IsHost) return;
            ToClients("r", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(laps); w.WriteValueSafe((byte)maxSlots);
                for (int i = 0; i < slots.Length; i++)
                {
                    // An empty seat carries the CPU the waiting room shows there (OnlineRace.Lobby.cs).
                    var s = slots[i]; bool cpuSeat = s.owner == NoOwner && !s.cpu && i < cpuRolled.Length && cpuRolled[i];
                    w.WriteValueSafe(s.owner); w.WriteValueSafe(s.cpu); w.WriteValueSafe(s.name ?? "");
                    w.WriteValueSafe((byte)(cpuSeat ? cpuDriver[i] : s.driver)); w.WriteValueSafe((byte)(cpuSeat ? cpuVehicle[i] : s.vehicle)); w.WriteValueSafe(cpuSeat ? cpuPaint[i] : s.paint);
                }
                w.WriteValueSafe(fillWithCpu);
            });
        }

        void ReadRoster(ref FastBufferReader r)
        {
            r.ReadValueSafe(out int lapCount); r.ReadValueSafe(out byte count);
            laps = lapCount; localSlot = -1;
            for (int i = 0; i < count && i < maxSlots; i++)
            {
                r.ReadValueSafe(out ulong owner); r.ReadValueSafe(out bool cpu); r.ReadValueSafe(out string name);
                r.ReadValueSafe(out byte driver); r.ReadValueSafe(out byte vehicle); r.ReadValueSafe(out int paint);
                slots[i].owner = owner; slots[i].cpu = cpu; slots[i].name = name; slots[i].driver = driver; slots[i].vehicle = vehicle; slots[i].paint = paint;
                if (owner == Net.LocalClientId) localSlot = i;
                if (owner == NoOwner && !cpu && i < cpuRolled.Length) { cpuDriver[i] = Mathf.Clamp(driver, 0, KartRoster.DriverNames.Length - 1); cpuVehicle[i] = Mathf.Clamp(vehicle, 0, KartRoster.VehicleNames.Length - 1); cpuPaint[i] = paint; cpuRolled[i] = true; }
            }
            r.ReadValueSafe(out cpuSeatsShown);
            if (State == Phase.Connecting) { State = Phase.Lobby; KartAudio.PlayLobbyBgm(); }
        }

        // ------------------------------------------------------------------ race flow
        public void StartRace()
        {
            if (!IsHost || State != Phase.Lobby) return;
            if (mode == GameMode.Local) ClaimLocalSlots();
            for (int i = 0; i < maxSlots; i++)
                if (!slots[i].Active && fillWithCpu)
                {
                    // CPUs are the ones the waiting room showed; otherwise characters nobody picked, on random vehicles.
                    if (!LobbyCpu(i, out int driver, out int vehicle, out int paint))
                    {
                        int dc = KartRoster.DriverNames.Length;
                        var free = Enumerable.Range(0, dc).Where(d => !slots.Any(s => s.Active && s.driver == d)).ToList();
                        driver = free.Count > 0 ? free[dice.Next(free.Count)] : dice.Next(dc);
                        vehicle = dice.Next(KartRoster.VehicleNames.Length);
                        paint = PaintInt(KartRoster.PaintPresets[dice.Next(KartRoster.PaintPresets.Length)]);
                    }
                    slots[i].cpu = true; slots[i].driver = driver; slots[i].vehicle = vehicle; slots[i].paint = paint;
                    slots[i].name = KartRoster.DriverNames[driver] + " (CPU)";
                }
            BroadcastRoster();
            double start = HostNow + 4.0;
            int lapCount = laps;
            ToClients("go", (ref FastBufferWriter w) => { w.WriteValueSafe(start); w.WriteValueSafe(lapCount); });
            BeginRace(start, lapCount);
        }

        void BeginRace(double start, int lapCount)
        {
            Debug.Log($"[Online] race start in {start - HostNow:0.00}s, {lapCount} laps, local slot {localSlot}");
            laps = lapCount; startHostTime = start; firstFinish = -1;
            LobbyClosed();
            ClearKarts();
            items.net = this; items.externalClock = true; items.ClearHazards(); items.now = 0f;
            standings.Clear();
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                s.finished = false; s.hasState = false; s.crossAt = -1;
                if (!s.Active) continue;
                if (i == localSlot || s.local) s.kart = SpawnDrive(i, true);
                else if (IsHost && s.cpu) s.kart = SpawnDrive(i, false);
                else s.remote = SpawnRemote(i);
                var stats = KartRoster.For(s.driver, s.vehicle);
                Debug.Log($"[Online] P{i + 1} {s.name}: driver {s.driver + 1}, vehicle {s.vehicle}{(s.kart ? $", top {s.kart.topSpeed:0.0} accel {s.kart.acceleration:0.0}" : $", top {stats.topSpeed:0.0} (remote)")}{(catalog ? "" : ", placeholder model")}");
            }
            if (mode == GameMode.Local) LayoutSplitScreen();
            State = Phase.Countdown;
            lastCountdownTick = 4; countdownGoPlayed = false; lastTrackedLap = 0; lastTrackedRank = -1;
            KartAudio.SetFinalLap(false); KartAudio.SetUnderwater(false);
            KartAudio.PlayCourseBgm(CourseId);
        }

        void EndRace()
        {
            Debug.Log("[Online] race end: " + string.Join(", ", standings.Select(e => $"P{e.Item1 + 1}{(e.Item2 ? " " + e.Item3.ToString("0.00") : " dnf")}")));
            State = Phase.Results;
            foreach (var s in slots) if (s.kart && s.kart.humanInput) s.kart.raceBanner = null;
            if (paused) SetPaused(false);
            newRecord = false;
            if (mode != GameMode.Local && localSlot >= 0 && slots[localSlot].finished && !Flag("-kart-bot"))
            {
                var k = slots[localSlot].kart;
                newRecord = GameSession.Record(CourseId, laps, slots[localSlot].finishTime, k ? k.BestLap : 0f);
            }
            int mySlot = localSlot >= 0 ? localSlot : 0;
            int myPos = standings.FindIndex(e => e.Item1 == mySlot) + 1;
            bool podiumWin = mode == GameMode.TimeAttack || (myPos > 0 && myPos <= 2);
            KartAudio.PlayFinish(podiumWin, newRecord);
            KartAudio.PlayResultsBgm();
            if (mySlot >= 0 && mySlot < slots.Length)
                KartAudio.PlayDriverVoice(slots[mySlot].driver, podiumWin ? "win" : "lose", 2, 0f);
            if (IsHost)
            {
                // Summary over the karts this PC simulated (headless tests grep this line).
                var mine = slots.Where(s => s.kart).Select(s => s.kart).ToList();
                Debug.Log($"[Online] fun: bumps={mine.Sum(x => x.Bumps)} balloons={balloonsThrown} clouds={clouds} slip={mine.Sum(x => x.SlipBoosts)} starts={mine.Sum(x => x.StartBoosts)}" +
                          $" stalls={mine.Sum(x => x.StartStalls)} balloonHits={balloonHits} rocketRams={mine.Sum(x => x.RocketRams)}" +
                          $" tricks={mine.Sum(x => x.Tricks)} trickLandings={mine.Sum(x => x.CleanLandings)}");
            }
            WriteResults();
        }

        public void BackToLobby()
        {
            if (!IsHost) return;
            ToClients("lob", (ref FastBufferWriter w) => w.WriteValueSafe((byte)0));
            BackToLobbyLocal();
            foreach (var pair in waiting.ToList()) HostJoin(pair.Key, pair.Value);
            waiting.Clear();
            BroadcastRoster();
        }

        void BackToLobbyLocal()
        {
            ClearKarts();
            items.ClearHazards();   // balloons only fly during a race; none may wait in the lobby
            for (int i = 0; i < maxSlots; i++) if (slots[i].cpu && slots[i].owner == NoOwner) { slots[i].cpu = false; slots[i].name = ""; }
            if (mode == GameMode.Local) for (int i = 1; i < maxSlots; i++) if (slots[i].local) { slots[i] = new Slot(); }
            LobbyReset();
            State = Phase.Lobby;
            KartAudio.SetFinalLap(false); KartAudio.SetUnderwater(false);
            if (!autostartLocal) KartAudio.PlayLobbyBgm();
        }

        void ClearKarts()
        {
            foreach (var s in slots)
            {
                if (s.kart) Destroy(s.kart.gameObject);
                if (s.remote) Destroy(s.remote.gameObject);
                s.kart = null; s.remote = null;
            }
            foreach (var c in extraCameras) if (c) Destroy(c.gameObject);
            extraCameras.Clear();
            if (chaseCamera) chaseCamera.rect = new Rect(0, 0, 1, 1);
        }

        double lastFrame, lastTrace;
        void Update()
        {
            if (trace && (State == Phase.Racing) && LocalNow - lastTrace > 5.0)
            {
                lastTrace = LocalNow;   // -kart-trace: where every kart this PC simulates is, for headless tests
                Debug.Log("[Trace] t=" + (HostNow - startHostTime).ToString("0.0") + " " + string.Join(" | ", Enumerable.Range(0, maxSlots).Where(i => slots[i].kart).Select(i =>
                {
                    var k = slots[i].kart;
                    return $"P{i + 1} lap {k.CompletedLaps} d {k.Distance:0} v {k.Speed:0.0} lat {k.Lateral:0.0} bumps {k.Bumps}{(k.Spinning ? " spin" : "")}{(k.Stalled ? " stall" : "")}{(k.Clouded ? " cloud" : "")}";
                })));
            }
            if (lastFrame > 0 && LocalNow - lastFrame > 1.0) Debug.Log($"[Online] frame stall {LocalNow - lastFrame:0.00}s at t={HostNow - startHostTime:0.00}");
            lastFrame = LocalNow;
            if (Net && Net.IsListening && !IsHost && LocalNow - lastPing > (State == Phase.Lobby || State == Phase.Results ? .4 : 1.0)) Ping();
            if (IsHost && Net.IsListening)
                foreach (var pair in lastHeard.ToList())
                    if (LocalNow - pair.Value > DropAfter && Net.ConnectedClientsIds.Contains(pair.Key))
                    {
                        Debug.Log($"[Online] client {pair.Key} silent for {LocalNow - pair.Value:0.0}s: dropping it");
                        lastHeard.Remove(pair.Key);
                        Net.DisconnectClient(pair.Key);
                        OnClientDisconnected(pair.Key);
                    }
            if (State == Phase.Lobby && IsHost && int.TryParse(Arg("-kart-autostart"), out int need) && slots.Count(s => s.owner != NoOwner) >= need)
            {
                if (autostartAt < 0) autostartAt = LocalNow;
                if (LocalNow - autostartAt >= LobbyHold(0)) { autostartAt = -1; StartRace(); }   // tests may keep the room open first
            }
            if (State == Phase.Lobby && IsHost && autostartLocal) { autostartLocal = false; StartRace(); }
            if (State == Phase.Lobby && mode == GameMode.Local && int.TryParse(Arg("-kart-local-phones"), out int phonesNeeded) && phone && phone.ConnectedCount >= phonesNeeded)
            {
                if (localReadyAt < 0) localReadyAt = LocalNow; else if (LocalNow - localReadyAt > LobbyHold(1)) { localReadyAt = -1; StartRace(); }
            }
            if (State == Phase.Lobby && (mode == GameMode.Local || mode == GameMode.Online)) LobbyTick();
            else if (stage) stage.SetLive(false);
            if (Input.GetKeyDown(KeyCode.M) && State != Phase.Menu) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
            if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)) && (State == Phase.Countdown || State == Phase.Racing)) SetPaused(!paused);
            if (State != Phase.Countdown && State != Phase.Racing && State != Phase.Results) return;
            if (paused && LocalPause) return;

            double now = HostNow;
            float clock = (float)(now - startHostTime);
            items.now = Mathf.Max(0f, clock);
            if (State == Phase.Countdown && clock >= 0f) State = Phase.Racing;

            // Countdown 3-2-1-GO audio cues
            if (clock < 0f && clock > -3f)
            {
                int tick = Mathf.CeilToInt(-clock);
                if (tick < lastCountdownTick && tick >= 1) { lastCountdownTick = tick; KartAudio.PlayCountdownTick(tick); }
            }
            else if (clock >= 0f && !countdownGoPlayed)
            {
                countdownGoPlayed = true;
                KartAudio.PlayCountdownGo();
            }

            // Lap, Final Lap tension, and Overtake voice cues
            if (State == Phase.Racing)
            {
                int focusSlot = localSlot >= 0 ? localSlot : 0;
                var focusKart = focusSlot >= 0 && focusSlot < slots.Length ? slots[focusSlot].kart : null;
                if (focusKart && focusKart.humanInput)
                {
                    if (focusKart.CompletedLaps > lastTrackedLap && focusKart.CompletedLaps < laps)
                    {
                        lastTrackedLap = focusKart.CompletedLaps;
                        bool isFinal = laps > 1 && lastTrackedLap == laps - 1;
                        KartAudio.PlayLap(isFinal);
                    }
                    if (clock > 4f && standings.Count > 1)
                    {
                        int rank = standings.FindIndex(e => e.Item1 == focusSlot) + 1;
                        if (rank > 0)
                        {
                            if (lastTrackedRank > 0 && rank < lastTrackedRank)
                                KartAudio.PlayDriverVoice(slots[focusSlot].driver, "overtake", 0, 5.5f);
                            lastTrackedRank = rank;
                        }
                    }
                }
            }

            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (s.kart) { s.kart.frozen = clock < 0f; s.kart.raceClock = clock; }
                if (s.remote) s.remote.Show(now);
            }
            for (int i = 0; i < maxSlots; i++)
                if ((i == localSlot || slots[i].local) && slots[i].kart && (slots[i].kart.humanInput || (trace && slots[i].kart.showHud))) slots[i].kart.raceBanner = Banner(clock, i);
            if (mode == GameMode.Local) WatchPhones(now);

            if (LocalNow - lastSend >= SendInterval)
            {
                lastSend = LocalNow;
                for (int i = 0; i < maxSlots; i++)
                {
                    var k = slots[i].kart;
                    if (!k) continue;
                    var state = Capture(i, k, now);
                    slots[i].last = state; slots[i].hasState = true; NoteCross(slots[i], state);
                    if (IsHost) ToClients("s", (ref FastBufferWriter w) => WriteState(ref w, state), NetworkDelivery.UnreliableSequenced);
                    else ToHost("s", (ref FastBufferWriter w) => WriteState(ref w, state), NetworkDelivery.UnreliableSequenced);
                }
            }
            if (IsHost && State != Phase.Results && LocalNow - lastStandings > .2) { lastStandings = LocalNow; HostStandings(now); }
        }

        KartNetState Capture(int slot, Course03Drive k, double now)
        {
            byte flags = 0;
            if (k.LapStarted) flags |= KartNetState.LapStarted;
            if (k.Drifting) flags |= (byte)(KartNetState.Drifting | (k.DriftTier << 2));
            if (k.Boosting) flags |= KartNetState.Boosting;
            if (k.Spinning) flags |= KartNetState.Spinning;
            if (k.ShieldTime > 0f) flags |= KartNetState.Shield;
            byte fx = 0;
            if (k.Rocket) fx |= KartNetState.FxRocket;
            if (k.Clouded) fx |= KartNetState.FxCloud;
            if (k.Drafting) fx |= KartNetState.FxDraft;
            if (k.Gliding) fx |= KartNetState.FxGlide;
            if (k.Submerged) fx |= KartNetState.FxDive;
            if (k.TrickKind != 0) fx |= (byte)(KartNetState.FxTrick | (k.TrickKind == 2 ? KartNetState.FxTrickRoll : 0) | (k.TrickSign > 0 ? KartNetState.FxTrickRight : 0));
            var impact = k.Impact;
            return new KartNetState
            {
                posture = (byte)k.Posture, contact = impact.Code, contactPhase = impact.Phase,
                slot = (byte)slot, time = now, position = k.transform.position, heading = k.Heading, speed = k.Speed,
                distance = k.Distance, lateral = k.Lateral, slide = k.VisualYaw, laps = (byte)k.CompletedLaps, nextCheckpoint = (byte)k.NextCheckpoint, flags = flags,
                steer = (sbyte)Mathf.RoundToInt(Mathf.Clamp(k.SteerInput, -1f, 1f) * 100f), fx = fx,
                posePhase = (byte)Mathf.RoundToInt(255f * (k.TrickKind != 0 ? k.TrickProgress : k.TouchdownProgress)),
            };
        }

        void ReceiveState(ulong sender, KartNetState s)
        {
            if (s.slot >= maxSlots) return;
            var slot = slots[s.slot];
            if (IsHost)
            {
                if (slot.owner != sender) return;
                slot.last = s; slot.hasState = true; NoteCross(slot, s);
                if (slot.remote) slot.remote.Push(s);
                ToClients("s", (ref FastBufferWriter w) => WriteState(ref w, s), NetworkDelivery.UnreliableSequenced, sender);
            }
            else if (s.slot != localSlot)
            {
                slot.last = s; slot.hasState = true;
                if (slot.remote) slot.remote.Push(s);
            }
        }

        void NoteCross(Slot s, KartNetState state) { if (s.crossAt < 0 && state.laps >= laps) s.crossAt = state.time; }

        float Progress(Slot s) => !s.hasState ? -1e4f : s.last.Has(KartNetState.LapStarted) ? s.last.laps * course.Length + s.last.distance : s.last.distance - course.Length;

        void HostStandings(double now)
        {
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (!s.Active || s.finished || !s.hasState || s.last.laps < laps) continue;
                s.finished = true; s.finishTime = (float)((s.crossAt >= 0 ? s.crossAt : s.last.time) - startHostTime);
                if (firstFinish < 0) firstFinish = now;
            }
            standings = Enumerable.Range(0, maxSlots).Where(i => slots[i].Active)
                .OrderBy(i => slots[i].finished ? 0 : 1).ThenBy(i => slots[i].finished ? slots[i].finishTime : -Progress(slots[i]))
                .Select(i => (i, slots[i].finished, slots[i].finishTime)).ToList();
            var list = standings;
            WriteFn write = (ref FastBufferWriter w) => { w.WriteValueSafe((byte)list.Count); foreach (var e in list) { w.WriteValueSafe((byte)e.slot); w.WriteValueSafe(e.finished); w.WriteValueSafe(e.time); } };
            bool humansDone = slots.Where(s => s.Active && !s.cpu).All(s => s.finished);
            bool allDone = slots.Where(s => s.Active).All(s => s.finished);
            if (allDone || humansDone || (firstFinish > 0 && now - firstFinish > 20))
            {
                ToClients("end", write);
                EndRace();
            }
            else ToClients("st", write, NetworkDelivery.UnreliableSequenced);
        }

        List<(int, bool, float)> ReadStandings(ref FastBufferReader r)
        {
            r.ReadValueSafe(out byte count);
            var list = new List<(int, bool, float)>();
            for (int i = 0; i < count; i++) { r.ReadValueSafe(out byte slot); r.ReadValueSafe(out bool fin); r.ReadValueSafe(out float time); list.Add((slot, fin, time)); }
            return list;
        }

        string Banner(float clock) => Banner(clock, localSlot);

        string Banner(float clock, int me)
        {
            if (clock < 0f) return clock > -3f ? Mathf.CeilToInt(-clock).ToString() : "준비";
            if (clock < 1f) return "GO!";
            if (State == Phase.Results) return null;
            int position = standings.FindIndex(e => e.Item1 == me) + 1;
            var k = slots[me].kart;
            if (k && k.CompletedLaps >= laps) return $"완주!  {position}위";
            return position > 0 ? $"{position}위/{standings.Count}   ·   {Mathf.Min(laps, (k ? k.CompletedLaps : 0) + 1)}/{laps} 바퀴" : "";
        }

        // ------------------------------------------------------------------ items (host decides)
        int SlotOf(Course03Drive kart) => Array.FindIndex(slots, s => s.kart == kart);

        public void ClaimPod(Course03Drive kart, int pod)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostClaim(slot, pod);
            else ToHost("c", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe((short)pod); });
        }

        public void RequestHoney(Course03Drive kart, float station, float lateral)
        {
            int slot = SlotOf(kart);
            if (IsHost) HostHoney(station, lateral);
            else ToHost("h", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe(station); w.WriteValueSafe(lateral); });
        }

        public void ReportHoneyHit(Course03Drive kart, int puddle, bool blocked)
        {
            int slot = SlotOf(kart);
            if (IsHost) HostHit(puddle);
            else ToHost("x", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe(puddle); w.WriteValueSafe(blocked); });
        }

        public void RequestBalloon(Course03Drive kart, float station, float lateral)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostBalloon(slot, station, lateral);
            else ToHost("b", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe(station); w.WriteValueSafe(lateral); });
        }

        public void ReportBalloonHit(Course03Drive kart, int balloon)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostBalloonHit(balloon);
            else ToHost("bx", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe(balloon); });
        }

        public void RequestCloud(Course03Drive kart)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostCloud(slot);
            else ToHost("k", (ref FastBufferWriter w) => w.WriteValueSafe((byte)slot));
        }

        // 0 = leading .. 1 = last, from the standings (progress order before the first standings update).
        float RankFraction(int slot)
        {
            var active = Enumerable.Range(0, maxSlots).Where(i => slots[i].Active).ToList();
            int n = active.Count;
            if (n <= 1) return 0f;
            int p = standings.FindIndex(e => e.Item1 == slot) + 1;
            if (p <= 0) { float mine = Progress(slots[slot]); p = 1 + active.Count(i => i != slot && Progress(slots[i]) > mine); }
            return Mathf.Clamp01((p - 1f) / (n - 1f));
        }

        void HostClaim(int slot, int pod)
        {
            claims++;
            float now = items.now;
            if (!items.PodVisible(pod, now)) return;                    // someone else got it first
            float until = now + items.respawnSeconds;
            items.HidePod(pod, until);
            ToClients("ph", (ref FastBufferWriter w) => { w.WriteValueSafe((short)pod); w.WriteValueSafe(until); });
            var item = Course03Items.Roll(RankFraction(slot), dice);   // leaders get defence, the back gets catch-up items
            grants++;
            var s = slots[slot];
            if (s.kart) s.kart.GrantItem(item);
            else if (s.owner != NoOwner) SendTo("g", s.owner, (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)item); });
        }

        void HostHoney(float station, float lateral)
        {
            int id = nextPuddle++; float armed = items.now + .6f; honeySpawned++;
            items.SpawnHoney(id, station, lateral, armed);
            ToClients("hs", (ref FastBufferWriter w) => { w.WriteValueSafe(id); w.WriteValueSafe(station); w.WriteValueSafe(lateral); w.WriteValueSafe(armed); });
        }

        void HostHit(int puddle)
        {
            honeyHits++;
            items.RemoveHoney(puddle);
            ToClients("hr", (ref FastBufferWriter w) => w.WriteValueSafe(puddle));
        }

        // A water balloon flies at the nearest racer ahead of the thrower (none when leading); every peer flies it from t0.
        void HostBalloon(int slot, float station, float lateral)
        {
            float mine = Progress(slots[slot]), best = float.PositiveInfinity;
            int target = -1;
            for (int i = 0; i < maxSlots; i++)
            {
                if (i == slot || !slots[i].Active || slots[i].finished) continue;
                float p = Progress(slots[i]);
                if (p > mine && p < best) { best = p; target = i; }
            }
            int id = nextBalloon++; float t0 = items.now; balloonsThrown++;
            items.SpawnBalloon(id, slot, target, station, lateral, t0);
            ToClients("bs", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(id); w.WriteValueSafe((byte)slot); w.WriteValueSafe(target);
                w.WriteValueSafe(station); w.WriteValueSafe(lateral); w.WriteValueSafe(t0);
            });
        }

        // The PC of the kart that got hit decides it; everyone else just pops the balloon.
        void HostBalloonHit(int id)
        {
            if (!burstBalloons.Add(id)) return;          // two karts reported the same balloon
            balloonHits++;
            items.RemoveBalloon(id);
            ToClients("br", (ref FastBufferWriter w) => w.WriteValueSafe(id));
        }

        // A rain cloud over every racer ahead of the shooter; each PC rains on the karts it simulates.
        void HostCloud(int shooter)
        {
            float mine = Progress(slots[shooter]);
            byte mask = 0;
            for (int i = 0; i < maxSlots && i < 8; i++)
                if (i != shooter && slots[i].Active && !slots[i].finished && Progress(slots[i]) > mine) mask |= (byte)(1 << i);
            clouds++;
            ToClients("ks", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)shooter); w.WriteValueSafe(mask); });
            ApplyCloud(shooter, mask);
        }

        void ApplyCloud(int shooter, byte mask)
        {
            for (int i = 0; i < maxSlots && i < 8; i++)
                if ((mask & (1 << i)) != 0 && slots[i].kart) slots[i].kart.TakeHit(Course03Hit.Cloud);
            var k = shooter >= 0 && shooter < maxSlots ? slots[shooter].kart : null;
            if (k && k.humanInput) k.Flash(mask == 0 ? "먹구름: 앞에 아무도 없음" : "먹구름 발사!", new Color(.55f, .6f, .72f));
        }

        // ------------------------------------------------------------------ karts
        Course03Drive SpawnDrive(int slot, bool human)
        {
            var root = new GameObject($"P{slot + 1} {slots[slot].name}");
            root.SetActive(false);
            var spawn = course.transform.Find("Grid").GetChild(slot);
            root.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var s = slots[slot];
            var rig = catalog ? catalog.Spawn(s.driver, s.vehicle, root.transform) : null;
            var visual = rig ? rig.gameObject : Instantiate(racerPrefab, root.transform);
            if (rig) rig.SetBodyColor(PaintColor(s.paint)); else Tint(visual, slot);
            var drive = root.AddComponent<Course03Drive>();
            drive.course = course; drive.items = items; drive.spawn = spawn; drive.cameraFloor = cameraFloor;
            drive.body = visual.transform; drive.bubble = MakeBubble(root.transform);
            drive.raceSlot = slot;
            drive.driverIndex = s.driver;
            KartRoster.Apply(drive, s.driver, s.vehicle);
            if (rig) drive.visualTick = rig.Tick;
            bool bot = human && Flag("-kart-bot");
            drive.humanInput = human && !bot;
            drive.showHud = human;
            drive.phone = human ? phone : null;
            drive.chaseCamera = human ? chaseCamera : null;
            if (mode == GameMode.Local && human)
            {
                drive.slot = slot + 1;                 // phone P(n) drives slot n
                drive.keys = s.keys;
                drive.chaseCamera = SlotCamera(slot);
                drive.steerAssist = Flag("-kart-phone-steer-assist");
                if (drive.steerAssist) drive.autopilot = Autopilot(slot, 17f);
            }
            drive.sparkMaterial = human ? sparkMaterial : null;
            float[] cpuPace = { 16.0f, 18.2f, 20.6f };
            float pace = bot ? 17f : (mode == GameMode.Solo || mode == GameMode.Local ? cpuPace[Mathf.Clamp(GameSession.CpuLevel, 0, 2)] : 18.5f) + slot * .4f;
            if (!human || bot) drive.autopilot = Autopilot(slot, Mathf.Min(pace, drive.topSpeed - .5f));
            float[] startChance = { .3f, .5f, .7f };   // CPU start dash odds by level; online CPUs and test bots .5
            drive.cpuStartChance = !bot && (mode == GameMode.Solo || mode == GameMode.Local) ? startChance[Mathf.Clamp(GameSession.CpuLevel, 0, 2)] : .5f;
            if (rig) { drive.wheels = new Transform[0]; drive.frontSteering = new Transform[0]; drive.steeringWheel = null; }
            else
            {
                var t = visual.GetComponentsInChildren<Transform>(true);
                drive.wheels = t.Where(x => x.name.Contains("Wheel_") && !x.name.Contains("Mesh") && !x.GetComponent<MeshFilter>()).ToArray();
                drive.frontSteering = t.Where(x => x.name.Contains("Steer_Front") && !x.name.Contains("Mesh")).ToArray();
                drive.steeringWheel = t.FirstOrDefault(x => x.name.Contains("Steering_Pivot") && !x.name.Contains("Mesh"));
            }
            if (human && !bot)
            {
                bool isPrimary = mode == GameMode.Local ? slot == 0 : slot == localSlot;
                KartDriveAudio.Attach(drive, s.driver, s.vehicle, isPrimary);
            }
            root.SetActive(true);
            return drive;
        }

        RemoteKart SpawnRemote(int slot)
        {
            var root = new GameObject($"P{slot + 1} {slots[slot].name} (remote)");
            root.SetActive(false);
            var spawn = course.transform.Find("Grid").GetChild(slot);
            root.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var s = slots[slot];
            var rig = catalog ? catalog.Spawn(s.driver, s.vehicle, root.transform) : null;
            var visual = rig ? rig.gameObject : Instantiate(racerPrefab, root.transform);
            if (rig) rig.SetBodyColor(PaintColor(s.paint)); else Tint(visual, slot);
            var remote = root.AddComponent<RemoteKart>();
            remote.course = course; remote.body = visual.transform; remote.bubble = MakeBubble(root.transform); remote.rig = rig;
            remote.raceSlot = slot; remote.weight = KartRoster.For(s.driver, s.vehicle).weight; remote.propMaterial = items ? items.material : null;
            remote.wheels = rig ? new Transform[0] : visual.GetComponentsInChildren<Transform>(true).Where(x => x.name.Contains("Wheel_") && !x.name.Contains("Mesh") && !x.GetComponent<MeshFilter>()).ToArray();
            var tag = new GameObject("Name tag").AddComponent<TextMesh>();
            tag.transform.SetParent(root.transform, false); tag.transform.localPosition = new Vector3(0, 2.3f, 0);
            tag.text = $"P{slot + 1} {slots[slot].name}"; tag.characterSize = .09f; tag.fontSize = 48; tag.anchor = TextAnchor.MiddleCenter;
            tag.transform.localPosition = new Vector3(0, rig && rig.Vehicle == 5 ? 2.6f : 2.3f, 0);
            tag.color = new[] { new Color(1f, .5f, .45f), new Color(.45f, .7f, 1f), new Color(.5f, .9f, .55f), new Color(1f, .85f, .35f) }[slot % 4];
            tag.font = GameUi.Font; tag.GetComponent<MeshRenderer>().sharedMaterial = tag.font.material;
            remote.nameTag = tag;
            root.SetActive(true);
            return remote;
        }

        static readonly Color[] SlotColors = { new Color(.94f, .55f, .47f), new Color(.45f, .68f, .95f), new Color(.52f, .82f, .55f), new Color(.98f, .82f, .38f) };

        // Placeholder karts show their slot colour on the part named "Body"; character karts have no such part.
        static void Tint(GameObject visual, int slot)
        {
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != "Body") continue;
                var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block);
                block.SetColor("_Color", SlotColors[slot % SlotColors.Length]); r.SetPropertyBlock(block);
            }
        }

        Transform MakeBubble(Transform parent)
        {
            if (!bubbleMesh || !bubbleMaterial) return null;
            var shell = new GameObject("Bubble shield", typeof(MeshFilter), typeof(MeshRenderer));
            shell.transform.SetParent(parent, false); shell.transform.localPosition = new Vector3(0, .78f, -.05f);
            shell.GetComponent<MeshFilter>().sharedMesh = bubbleMesh; shell.GetComponent<MeshRenderer>().sharedMaterial = bubbleMaterial;
            shell.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shell.SetActive(false);
            return shell.transform;
        }

        // CPU driving: follow a lane of the centreline, slow for corners, use items after a short wait.
        // Lanes are 1.6 m or more apart so CPUs side by side do not rub; a kart in the way is passed on the roomier side.
        Func<Course03Drive, KartSlotInput> Autopilot(int slot, float pace)
        {
            float lane = new[] { 2.4f, -2.4f, .8f, -.8f }[slot % 4];   // same side as the grid box (P1 and P3 start on the right)
            float holding = 0f, dodge = 0f;
            return k =>
            {
                float look = Mathf.Lerp(4.2f, 8.8f, Mathf.Clamp01(k.Speed / 20));
                float ahead = k.Distance + look;
                Vector3 fwd = Vector3.ProjectOnPlane(k.transform.forward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, fwd);
                float want = 0f;
                foreach (var other in KartField.All)
                {
                    if (ReferenceEquals(other, k)) continue;
                    Vector3 rel = other.Position - k.transform.position;
                    if (Mathf.Abs(rel.y) > 2f) continue;
                    float along = Vector3.Dot(rel, fwd), across = Vector3.Dot(rel, side);
                    if (along < .5f || along > 9f || Mathf.Abs(across) > 1.7f) continue;
                    want = across > .2f ? -2.2f : across < -.2f ? 2.2f : lane > 0f ? -2.2f : 2.2f;
                    break;
                }
                dodge = Mathf.MoveTowards(dodge, want, 3f * Time.deltaTime);
                float offset = Mathf.Clamp(lane + dodge, -4.6f, 4.6f);
                if (course.Tour) offset = course.Tour.Aim(ahead, offset, k.items ? k.items.now : k.SimTime, slot, k.Distance, k.Speed);
                Vector3 aim = course.Sample(ahead) + Vector3.Cross(Vector3.up, course.Forward(ahead)).normalized * offset;
                Vector3 delta = aim - k.transform.position; delta.y = 0;
                float steer = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(k.transform.forward, Vector3.up), delta, Vector3.up) / 32f, -1f, 1f);
                float corner = Vector3.Angle(course.Forward(k.Distance + 3), course.Forward(k.Distance + 19));
                float target = Mathf.Lerp(pace, 8.5f, Mathf.Clamp01(corner / 61f));
                bool ready = k.CurrentItem != Course03Item.None && !k.Rolling;
                holding = ready ? holding + Time.deltaTime : 0f;
                bool use = ready && holding > 1.5f && Time.frameCount % 2 == 0;
                if (use && k.CurrentItem == Course03Item.Balloon && holding <= 4f && KartField.Ahead(k) == null) use = false;   // nobody to aim at yet
                if (use && k.CurrentItem == Course03Item.Rocket && corner >= 25f) use = false;                                  // rockets on gentle road only
                if (use) holding = 0f;   // one press, then wait again: a triple dash keeps the item for its next charge
                bool action=k.Airborne && slot%2==0;
                if(course.Tour && slot%2==0 && !k.steerAssist)
                {
                    if(course.Tour.number==7)
                        foreach(var note in CourseChallenges.For(7))
                            action|=Mathf.Abs(k.Distance-note.station)<1.2f;
                    if(course.Tour.number==3 && TourStage.Apex(k.Distance,k.Lateral))
                    {
                        action=(k.Distance>311 && k.Distance<326) || (k.Distance>388 && k.Distance<402);
                        // Give the hop a steering direction even on a settled racing line.
                        if(action && !k.Drifting) steer=k.Distance<360?-.56f:.56f;
                    }
                }
                return new KartSlotInput { throttle = k.Speed < target ? 1 : 0, steer = steer, drift = action, item = use };
            };
        }

        // ------------------------------------------------------------------ results file (tests)
        void WriteResults()
        {
            var path = Arg("-kart-results");
            if (path != null)
            {
                var sb = new StringBuilder();
                sb.Append("{\"role\":\"").Append(IsHost ? "host" : "client").Append("\",\"name\":\"").Append(playerName).Append("\",\"localSlot\":").Append(localSlot);
                sb.Append(",\"standings\":[");
                sb.Append(string.Join(",", standings.Select(e => $"{{\"slot\":{e.Item1},\"name\":\"{slots[e.Item1].name}\",\"finished\":{(e.Item2 ? "true" : "false")},\"time\":{e.Item3.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}}}")));
                sb.Append("],\"remotes\":[");
                sb.Append(string.Join(",", Enumerable.Range(0, maxSlots).Where(i => slots[i].remote).Select(i => $"{{\"slot\":{i},\"received\":{slots[i].remote.Received},\"glide\":{slots[i].remote.GlidePackets},\"dive\":{slots[i].remote.DivePackets},\"largestGap\":{slots[i].remote.LargestGap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}}}")));
                var k = localSlot >= 0 ? slots[localSlot].kart : null;
                sb.Append($"],\"itemsGranted\":{(k ? k.ItemsGranted : 0)},\"itemsUsed\":{(k ? k.ItemsUsed : 0)},\"honeyHits\":{(k ? k.HoneyHits : 0)},\"laps\":{(k ? k.CompletedLaps : 0)}");
                if (k) sb.Append(FormattableString.Invariant($",\"course\":\"{course.CourseId}\",\"diveSeconds\":{k.DiveTime:F3},\"glideSeconds\":{k.GlideTime:F3},\"rewards\":{k.RouteRewards},\"targets\":{k.TargetsReached},\"landings\":{k.CleanLandings}"));
                sb.Append($",\"bumps\":{(k ? k.Bumps : 0)},\"startBoosts\":{(k ? k.StartBoosts : 0)},\"startStalls\":{(k ? k.StartStalls : 0)},\"slipBoosts\":{(k ? k.SlipBoosts : 0)}");
                sb.Append($",\"balloonHits\":{(k ? k.BalloonHits : 0)},\"cloudHits\":{(k ? k.CloudHits : 0)},\"rocketRams\":{(k ? k.RocketRams : 0)}");
                if (IsHost) sb.Append($",\"host\":{{\"claims\":{claims},\"grants\":{grants},\"honeySpawned\":{honeySpawned},\"honeyHits\":{honeyHits},\"takeovers\":{takeovers},\"balloons\":{balloonsThrown},\"balloonHits\":{balloonHits},\"clouds\":{clouds}}}");
                if (mode == GameMode.Local)
                {
                    sb.Append(",\"local\":{\"takeovers\":").Append(localTakeovers).Append(",\"phonesAtEnd\":").Append(phone ? phone.ConnectedCount : 0).Append(",\"slots\":[");
                    sb.Append(string.Join(",", Enumerable.Range(0, maxSlots).Where(i => slots[i].kart).Select(i =>
                    {
                        var kk = slots[i].kart; var cam = kk.chaseCamera;
                        string rect = cam ? $"[{cam.rect.x:0.##},{cam.rect.y:0.##},{cam.rect.width:0.##},{cam.rect.height:0.##}]".Replace(',', ';') : "null";
                        return $"{{\"slot\":{i + 1},\"bumps\":{kk.Bumps},\"person\":{(kk.humanInput || slots[i].phoneSeen ? "true" : "false")},\"phoneMessages\":{(phone ? phone.Messages(i + 1) : 0)},\"keys\":\"{slots[i].keys}\",\"view\":\"{rect}\",\"finished\":{(slots[i].finished ? "true" : "false")},\"time\":{slots[i].finishTime.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}}}";
                    })));
                    sb.Append("]}");
                }
                sb.Append($",\"clockOffset\":{clockOffset.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)}}}");
                File.WriteAllText(path, sb.ToString());
            }
            if (Flag("-kart-quit")) Invoke(nameof(QuitNow), IsHost ? 4f : 1.5f);
        }

        void QuitNow() { Leave(); Application.Quit(); }

        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool Flag(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        // ------------------------------------------------------------------ local multiplayer: phones + split screen on one PC
        // Lobby: P1 is the keyboard (WASD) and gamepads; "키보드 2P" adds P2 on the arrow keys. Every phone that scans the QR
        // takes the lowest free phone slot (P1-P4) and that slot becomes a person. Empty slots are CPUs.
        // Race: one camera per person, split top/bottom for two, quarters for three or four, each with its own HUD.
        // A phone that drops for 2 s hands its kart to a CPU on the spot (UNITY_REBUILD_PROMPT 3-6).
        readonly int[] localDriver = new int[4], localVehicle = new int[4];
        readonly List<Camera> extraCameras = new List<Camera>();
        bool keyboard2;
        double localReadyAt = -1, autostartAt = -1;

        // -kart-lobby-hold <s>: tests keep the waiting room open that long once everyone is in, before auto-starting.
        static double LobbyHold(double fallback) =>
            double.TryParse(Arg("-kart-lobby-hold"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double h) ? h : fallback;
        int localTakeovers;

        void InitLocalLobby()
        {
            keyboard2 = Flag("-kart-local-kbd2");
            if (int.TryParse(Arg("-kart-laps"), out int l)) laps = Mathf.Clamp(l, 1, 9);
            localDriver[0] = GameSession.Driver; localVehicle[0] = GameSession.Vehicle;
            for (int i = 1; i < 4; i++)
            {
                localDriver[i] = Enumerable.Range(0, KartRoster.DriverNames.Length).First(d => !localDriver.Take(i).Contains(d));
                localVehicle[i] = (GameSession.Vehicle + i * 3) % KartRoster.VehicleNames.Length;
            }
            Status = "";
        }

        bool PhoneOn(int slot) => phone && phone.TryGetInput(slot + 1, out _);

        // Slots a person drives right now, in slot order.
        List<int> LocalHumans()
        {
            var list = new List<int>();
            for (int i = 0; i < maxSlots; i++)
                if (i == 0 || (i == 1 && keyboard2) || PhoneOn(i)) list.Add(i);
            return list;
        }

        string DeviceLabel(int i)
        {
            bool p = PhoneOn(i);
            string keys = i == 0 ? (keyboard2 ? "키보드 WASD" : "키보드 · 패드") : i == 1 && keyboard2 ? "키보드 방향키" : null;
            return keys != null && p ? keys + " + 휴대폰" : keys ?? (p ? "휴대폰" : null);
        }

        void ClaimLocalSlots()
        {
            var humans = LocalHumans();
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (!humans.Contains(i)) { if (i > 0) slots[i] = new Slot(); continue; }
                if (i > 0) { s.owner = Net.LocalClientId; s.local = true; s.cpu = false; }
                s.driver = localDriver[i]; s.vehicle = localVehicle[i];
                s.paint = PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
                s.name = $"P{i + 1} {KartRoster.DriverNames[s.driver]}";
                s.keys = i == 0 ? (keyboard2 ? KeyScheme.LeftKeys : KeyScheme.All) : i == 1 && keyboard2 ? KeyScheme.ArrowKeys : KeyScheme.None;
                s.phoneSeen = PhoneOn(i); s.phoneLost = -1;
            }
            Debug.Log($"[Local] people in P{string.Join(",P", humans.Select(h => h + 1))}, phones {(phone ? phone.ConnectedCount : 0)}");
        }

        Camera SlotCamera(int slot)
        {
            var humans = Enumerable.Range(0, maxSlots).Where(i => i == localSlot || slots[i].local).ToList();
            if (humans.IndexOf(slot) <= 0) return chaseCamera;
            var copy = Instantiate(chaseCamera.gameObject, chaseCamera.transform.parent);
            copy.name = $"Chase camera P{slot + 1}";
            foreach (var listener in copy.GetComponents<AudioListener>()) Destroy(listener);
            var cam = copy.GetComponent<Camera>();
            extraCameras.Add(cam);
            return cam;
        }

        void LayoutSplitScreen()
        {
            var people = Enumerable.Range(0, maxSlots).Where(i => slots[i].kart && slots[i].kart.showHud).ToList();
            int n = people.Count;
            for (int k = 0; k < n; k++)
            {
                var kart = slots[people[k]].kart;
                Rect r = n <= 1 ? new Rect(0, 0, 1, 1)
                       : n == 2 ? new Rect(0, k == 0 ? .5f : 0f, 1, .5f)
                       : new Rect(k % 2 * .5f, k < 2 ? .5f : 0f, .5f, .5f);
                if (kart.chaseCamera) kart.chaseCamera.rect = r;
                kart.compactHud = n > 1;
                kart.slotLabel = n > 1 ? $"P{people[k] + 1}" : null;
                Debug.Log($"[Local] P{people[k] + 1} view {r.x:0.##},{r.y:0.##} {r.width:0.##}x{r.height:0.##} keys {kart.keys}");
            }
        }

        void WatchPhones(double now)
        {
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i]; var k = s.kart;
                if (!k || !k.humanInput || s.keys != KeyScheme.None) continue;   // keyboard slots never drop
                if (PhoneOn(i)) { s.phoneSeen = true; s.phoneLost = -1; continue; }
                if (!s.phoneSeen) continue;
                if (s.phoneLost < 0) { s.phoneLost = now; continue; }
                if (now - s.phoneLost < 2.0) continue;
                // The phone is gone: a CPU takes the wheel where the kart is.
                k.humanInput = false; k.steerAssist = false; k.autopilot = Autopilot(i, 18.2f); k.raceBanner = "CPU가 대신 달리는 중";
                s.cpu = true; s.local = false; s.owner = NoOwner; s.name += " (CPU)";
                localTakeovers++; takeovers++;
                Debug.Log($"[Local] P{i + 1} phone lost: CPU takes over");
            }
        }

        // ------------------------------------------------------------------ screens: online menu, lobby, pause, results
        string codeInput = "", ipInput = "";
        bool newRecord;
        GUIStyle field;
        const float UiW = 1280f, UiH = 720f;

        // Solo and time attack run on this PC alone, so pausing can stop the clock; online races keep running.
        bool LocalPause => mode != GameMode.Online && IsHost && Net && Net.ConnectedClientsIds.Count <= 1;
        string CourseId => CourseCatalog.Courses.FirstOrDefault(c => c.scene == SceneManager.GetActiveScene().name)?.id ?? "course03";

        void SetPaused(bool on)
        {
            if (on == paused) return;
            bool local = LocalPause;
            paused = on;
            KartAudio.SetPaused(on);
            KartAudio.PlayUiBack();
            if (!local) return;
            if (on) { foreach (var s in slots) if (s.kart) s.kart.frozen = true; pausedAt = LocalNow; Time.timeScale = 0f; AudioListener.pause = true; return; }
            double away = LocalNow - pausedAt;
            startHostTime += away;
            bool beforeGo = HostNow - startHostTime < 0;   // resumed during the countdown: stay on the grid
            foreach (var s in slots) if (s.kart) s.kart.frozen = beforeGo;
            if (firstFinish > 0) firstFinish += away;
            foreach (var s in slots) { if (s.hasState) s.last.time += away; if (s.crossAt >= 0) s.crossAt += away; }
            Time.timeScale = 1f; AudioListener.pause = false;
        }

        void OnDisable() { Time.timeScale = 1f; AudioListener.pause = false; KartAudio.SetPaused(false); KartAudio.SetUnderwater(false); KartAudio.SetFinalLap(false); }

        void Restart()
        {
            SetPaused(false);
            BackToLobby();
            autostartLocal = true;
        }

        public void QuitToMenu()
        {
            SetPaused(false);
            Time.timeScale = 1f; AudioListener.pause = false;
            Leave();
            if (Application.CanStreamedLevelBeLoaded("menu")) SceneManager.LoadScene("menu");
        }

        void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / UiW, Screen.height / UiH);
            if (State == Phase.Racing || State == Phase.Countdown)
            {
                DrawStandings(Mathf.Max(.75f, scale));
                if (paused) { Fit(scale); DrawPause(); }
                return;
            }
            if (mode != GameMode.Online && mode != GameMode.Local && State == Phase.Lobby) return;   // a solo race starts on the next frame
            Fit(scale);
            if (mode == GameMode.Local && State == Phase.Lobby) DrawLocalLobby();
            else if (State == Phase.Results) DrawResults();
            else if (State == Phase.Lobby) DrawLobby();
            else DrawOnlineMenu();
        }

        static void Fit(float scale) =>
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - UiW * scale) / 2, (Screen.height - UiH * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));

        static Rect Panel(float w, float h, Color? dim = null)
        {
            if (dim.HasValue) GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), dim.Value);
            var r = new Rect((UiW - w) / 2, (UiH - h) / 2, w, h);
            GameUi.Fill(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, .18f), 24);
            GameUi.Fill(r, Color.white, 24);
            return r;
        }

        string Field(Rect r, string value, int max)
        {
            if (field == null) field = new GUIStyle(GUI.skin.textField) { font = GameUi.Font, fontSize = 20, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 4, 4) };
            field.normal.textColor = field.focused.textColor = field.hover.textColor = GameUi.Ink;
            GameUi.Fill(r, GameUi.Card, 10);
            var style = new GUIStyle(field); style.normal.background = style.focused.background = style.hover.background = null;
            return GUI.TextField(r, value, max, style);
        }

        string KartLabel(Slot s) => $"{KartRoster.DriverNames[Mathf.Clamp(s.driver, 0, KartRoster.DriverNames.Length - 1)]} · {KartRoster.VehicleNames[Mathf.Clamp(s.vehicle, 0, KartRoster.VehicleNames.Length - 1)]}";

        // Keep the room code independent of the name/IP text editor and the OS IME.
        static string pendingJoin;
        string inviteCourse;
        bool editingCode = true, selectCode;
        const int CodeLength = 6;

        static string CleanRoomCode(string raw)
        {
            var result = new StringBuilder();
            foreach (char c in (raw ?? "").ToUpperInvariant())
            {
                if (char.IsWhiteSpace(c) || c == '-') continue;
                if (!(c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')) return "";
                result.Append(c);
                if (result.Length > CodeLength) return "";
            }
            return result.ToString();
        }

        void PasteRoomCode()
        {
            string[] parts = (GUIUtility.systemCopyBuffer ?? "").Trim().Split('/');
            string value = CleanRoomCode(parts[0]);
            inviteCourse = parts.Length == 2 ? CourseCatalog.Find(parts[1].Trim())?.id : null;
            if (value.Length == CodeLength) { codeInput = value; Status = ""; }
            else Status = "참가 코드 6자리를 복사한 뒤 붙여넣어 주세요.";
            editingCode = true;
            selectCode = false;
            GUIUtility.keyboardControl = 0;
        }

        void SubmitRoomCode()
        {
            if (State != Phase.Menu) return;
            editingCode = true;
            GUIUtility.keyboardControl = 0;
            if (codeInput.Length != CodeLength)
            {
                Status = "참가 코드 6자리를 입력해 주세요. (영문 또는 숫자)";
                return;
            }
            selectCode = true;
            KartAudio.PlayUiStart();
            var destination = CourseCatalog.Find(inviteCourse);
            if (destination != null && destination.id != CourseId)
            {
                pendingJoin = codeInput;
                GameSession.Course = destination.id;
                GameSession.Mode = GameMode.Online;
                GameSession.Save();
                SceneManager.LoadScene(destination.scene);
                return;
            }
            JoinOnline(codeInput);
        }

        void DrawJoinCode(Rect row, bool idle)
        {
            Rect box = new Rect(row.x, row.y, row.width - 280, row.height);
            Event e = Event.current;
            if (idle && e.type == EventType.MouseDown)
            {
                editingCode = box.Contains(e.mousePosition);
                if (editingCode)
                {
                    GUIUtility.keyboardControl = 0;
                    selectCode = codeInput.Length == CodeLength;
                    e.Use();
                }
            }
            if (idle && editingCode && e.type == EventType.KeyDown)
            {
                KeyCode k = e.keyCode;
                if (e.control || e.command)
                {
                    if (k == KeyCode.V) PasteRoomCode();
                    if (k == KeyCode.A) selectCode = true;
                }
                else if (k == KeyCode.Return || k == KeyCode.KeypadEnter) SubmitRoomCode();
                else if (k == KeyCode.Backspace || k == KeyCode.Delete || k == KeyCode.Escape)
                {
                    inviteCourse = null;
                    codeInput = selectCode || k != KeyCode.Backspace || codeInput.Length == 0 ? "" : codeInput.Substring(0, codeInput.Length - 1);
                    selectCode = false;
                    Status = "";
                }
                else if (k >= KeyCode.A && k <= KeyCode.Z || k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9 || k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)
                {
                    inviteCourse = null;
                    int digit = (int)k;
                    if (k >= KeyCode.Keypad0) digit = '0' + (int)k - (int)KeyCode.Keypad0;
                    if (selectCode) codeInput = "";
                    selectCode = false;
                    if (codeInput.Length < CodeLength) codeInput += char.ToUpperInvariant((char)digit);
                    Status = "";
                }
                e.Use();
            }
            bool active = editingCode && idle;
            GameUi.Fill(box, active ? GameUi.Mint : GameUi.Muted, 10);
            GameUi.Fill(new Rect(box.x + 2, box.y + 2, box.width - 4, box.height - 4), active && selectCode ? GameUi.Mint : GameUi.Card, 9);
            bool empty = codeInput.Length == 0;
            string caret = active && !selectCode && Time.unscaledTime % 1f < .55f ? "|" : "";
            GameUi.Text(box, empty ? "참가 코드 6자리" : codeInput + caret, empty ? 16 : 24, empty ? GameUi.Muted : GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (GameUi.Button(new Rect(box.xMax + 8, row.y, 106, row.height), "붙여넣기", GameUi.Card, GameUi.Ink, 16)) PasteRoomCode();
            if (GameUi.Button(new Rect(row.xMax - 158, row.y, 158, row.height), "코드로 참가", GameUi.Ink, Color.white, 17)) SubmitRoomCode();
        }

        void DrawOnlineMenu()
        {
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), new Color(.89f, .95f, .97f, .92f));
            var r = Panel(620, 560);
            float x = r.x + 40, w = r.width - 80, y = r.y + 30;
            GameUi.Text(new Rect(x, y, w, 40), "온라인 레이스", 30, GameUi.Ink, true);
            GameUi.Text(new Rect(x, y + 42, w, 24), $"내 카트  {KartRoster.DriverNames[GameSession.Driver]} · {KartRoster.VehicleNames[GameSession.Vehicle]}", 15, GameUi.Muted);
            bool idle = State == Phase.Menu;
            GUI.enabled = idle;
            GameUi.Text(new Rect(x, y + 84, 120, 40), "이름", 17, GameUi.Ink, true);
            string typed = Field(new Rect(x + 80, y + 84, w - 80, 40), playerName, 16);
            if (typed != playerName) { playerName = typed; PlayerPrefs.SetString("kart.name", playerName); }

            GameUi.Text(new Rect(x, y + 146, w, 26), $"참가 코드  ·  {CourseCatalog.Find(inviteCourse ?? CourseId)?.DisplayName}  ·  방장과 같은 코스를 선택하세요", 15, GameUi.Muted, true);
            if (GameUi.Button(new Rect(x, y + 176, w, 50), "방 만들기", GameUi.Sun, GameUi.Ink, 20)) { KartAudio.PlayUiStart(); HostOnline(); }
            DrawJoinCode(new Rect(x, y + 238, w, 46), idle);
            GameUi.Text(new Rect(x, y + 304, w, 26), "같은 와이파이에서 (LAN)", 15, GameUi.Muted, true);
            if (GameUi.Button(new Rect(x, y + 334, 170, 42), "LAN 방 열기", GameUi.Card, GameUi.Ink, 16)) { KartAudio.PlayUiClick(); HostLan(); }
            ipInput = Field(new Rect(x + 180, y + 334, w - 350, 42), ipInput, 15);
            if (GameUi.Button(new Rect(x + w - 160, y + 334, 160, 42), "IP로 참가", GameUi.Card, GameUi.Ink, 16)) { KartAudio.PlayUiClick(); JoinLan(ipInput); }
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(Status)) GameUi.Text(new Rect(x, y + 392, w, 48), Status, 14, State == Phase.Connecting ? GameUi.Ink : new Color(.75f, .3f, .25f));
            if (GameUi.Button(new Rect(x, r.yMax - 76, 180, 44), "‹  메인 메뉴", GameUi.Card, GameUi.Ink, 16)) { KartAudio.PlayUiBack(); QuitToMenu(); }
        }

        void DrawPause()
        {
            var r = Panel(440, LocalPause ? 556 : 516, new Color(0, 0, 0, .35f));
            float x = r.x + 36, w = r.width - 72, y = r.y + 24;
            GameUi.Text(new Rect(x, y, w, 40), "일시정지", 28, GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (!LocalPause) GameUi.Text(new Rect(x, y + 40, w, 22), "온라인 레이스는 멈추지 않습니다", 13, GameUi.Muted, false, TextAnchor.MiddleCenter);
            float by = y + (LocalPause ? 56 : 70);
            if (GameUi.Button(new Rect(x, by, w, 46), "계속하기", GameUi.Sun, GameUi.Ink, 19)) SetPaused(false);
            by += 56;
            if (LocalPause) { if (GameUi.Button(new Rect(x, by, w, 42), "처음부터 다시", GameUi.Card, GameUi.Ink, 17)) { KartAudio.PlayUiStart(); Restart(); } by += 52; }
            if (GameUi.Button(new Rect(x, by, w, 42), "메뉴로 나가기", GameUi.Card, GameUi.Ink, 17)) { KartAudio.PlayUiBack(); QuitToMenu(); }
            by += 58;
            GameUi.Text(new Rect(x, by, w, 22), "사운드", 14, GameUi.Muted, true);
            KartAudioUi.DrawSliders(x, by + 24, w, 31f);
        }

        void DrawResults()
        {
            var r = Panel(660, 560, new Color(0, 0, 0, .3f));
            float x = r.x + 40, w = r.width - 80, y = r.y + 26;
            GameUi.Text(new Rect(x, y, w, 44), mode == GameMode.TimeAttack ? "타임 어택 기록" : "레이스 결과", 30, GameUi.Ink, true);
            if (newRecord) { GameUi.Fill(new Rect(r.xMax - 170, y + 6, 130, 34), GameUi.Sun, 17); GameUi.Text(new Rect(r.xMax - 170, y + 6, 130, 34), "신기록!", 17, GameUi.Ink, true, TextAnchor.MiddleCenter); }
            float ry = y + 60;
            int pos = 1;
            foreach (var e in standings)
            {
                var s = slots[e.Item1];
                var row = new Rect(x, ry, w, 50);
                GameUi.Fill(row, e.Item1 == localSlot ? new Color(.85f, .97f, .95f) : GameUi.Card, 12);
                GameUi.Text(new Rect(row.x + 14, row.y, 40, 50), pos.ToString(), 24, pos == 1 ? new Color(.85f, .55f, .1f) : GameUi.Ink, true);
                GameUi.Fill(new Rect(row.x + 54, row.y + 16, 18, 18), KartRoster.SlotColors[e.Item1 % 4], 9);
                GameUi.Text(new Rect(row.x + 84, row.y + 3, 300, 26), s.name + (e.Item1 == localSlot ? "  (나)" : ""), 16, GameUi.Ink, true);
                GameUi.Text(new Rect(row.x + 84, row.y + 26, 300, 20), KartLabel(s), 12, GameUi.Muted);
                GameUi.Text(new Rect(row.xMax - 170, row.y, 156, 50), e.Item2 ? GameUi.Time(e.Item3) : "완주 못함", 20, GameUi.Ink, true, TextAnchor.MiddleRight);
                ry += 58; pos++;
            }
            var mine = localSlot >= 0 ? slots[localSlot].kart : null;
            if (mine)
            {
                float best = GameSession.BestRace(CourseId, laps), bestLap = GameSession.BestLap(CourseId);
                GameUi.Text(new Rect(x, ry + 4, w, 26), $"이번 최고 랩 {GameUi.Time(mine.BestLap)}   ·   드리프트 부스트 {mine.MiniBoostCount}회   ·   아이템 {mine.ItemsUsed}회   ·   충돌 {mine.Bumps}회", 14, GameUi.Ink);
                GameUi.Text(new Rect(x, ry + 30, w, 26), $"{laps}바퀴 최고 기록 {GameUi.Time(best)}   ·   코스 최고 랩 {GameUi.Time(bestLap)}", 14, GameUi.Muted);
            }
            if (mode != GameMode.Online)
            {
                if (GameUi.Button(new Rect(x, r.yMax - 72, w - 200, 50), "다시 달리기", GameUi.Sun, GameUi.Ink, 20)) { KartAudio.PlayUiStart(); Restart(); }
                if (GameUi.Button(new Rect(r.xMax - 230, r.yMax - 72, 190, 50), "메뉴로", GameUi.Card, GameUi.Ink, 18)) { KartAudio.PlayUiBack(); QuitToMenu(); }
            }
            else
            {
                if (IsHost) { if (GameUi.Button(new Rect(x, r.yMax - 72, w - 200, 50), "대기실로 (한 판 더)", GameUi.Sun, GameUi.Ink, 19)) { KartAudio.PlayUiClick(); BackToLobby(); } }
                else GameUi.Text(new Rect(x, r.yMax - 72, w - 200, 50), "호스트를 기다리는 중...", 16, GameUi.Muted, true);
                if (GameUi.Button(new Rect(r.xMax - 230, r.yMax - 72, 190, 50), "나가기", GameUi.Card, GameUi.Ink, 18)) { KartAudio.PlayUiBack(); Leave(); }
            }
        }

        void DrawFourthView()
        {
            GUI.matrix = Matrix4x4.identity;
            var r = new Rect(Screen.width / 2f, Screen.height / 2f, Screen.width / 2f, Screen.height / 2f);
            GameUi.Fill(r, GameUi.Ink);
            float s = Mathf.Max(.7f, r.height / 360f);
            GameUi.Text(new Rect(r.x + 30 * s, r.y + 20 * s, r.width, 40 * s), $"순위   ·   {laps}바퀴", (int)(24 * s), Color.white, true);
            int pos = 1;
            foreach (var e in standings)
            {
                float ry = r.y + (76 + (pos - 1) * 58) * s;
                GameUi.Fill(new Rect(r.x + 30 * s, ry, r.width - 60 * s, 48 * s), new Color(1, 1, 1, slots[e.Item1].kart && slots[e.Item1].kart.humanInput ? .16f : .07f), 12);
                GameUi.Text(new Rect(r.x + 44 * s, ry, 40 * s, 48 * s), pos.ToString(), (int)(22 * s), GameUi.Sun, true);
                GameUi.Fill(new Rect(r.x + 84 * s, ry + 17 * s, 14 * s, 14 * s), KartRoster.SlotColors[e.Item1 % 4], 7 * s);
                GameUi.Text(new Rect(r.x + 110 * s, ry, r.width - 160 * s, 48 * s), slots[e.Item1].name + (e.Item2 ? "  · 완주" : ""), (int)(17 * s), Color.white, true);
                pos++;
            }
        }

        void DrawStandings(float scale)
        {
            if (extraCameras.Count == 2) { DrawFourthView(); return; }   // three people: the empty quarter shows the standings
            if (standings.Count == 0 || extraCameras.Count > 0) return;   // split screen: each view shows its own position
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float right = Screen.width / scale, x = right - 262, y = 18;
            GameUi.Fill(new Rect(x, y, 244, 14 + standings.Count * 30), new Color(.07f, .14f, .24f, .72f), 14);
            int pos = 1;
            foreach (var e in standings)
            {
                float ry = y + 7 + (pos - 1) * 30;
                if (e.Item1 == localSlot) GameUi.Fill(new Rect(x + 4, ry, 236, 28), new Color(1, 1, 1, .16f), 10);
                GameUi.Text(new Rect(x + 14, ry, 24, 28), pos.ToString(), 16, Color.white, true);
                GameUi.Fill(new Rect(x + 40, ry + 9, 10, 10), KartRoster.SlotColors[e.Item1 % 4], 5);
                GameUi.Text(new Rect(x + 58, ry, 180, 28), slots[e.Item1].name + (e.Item2 ? "  · 완주" : ""), 14, Color.white, e.Item1 == localSlot);
                pos++;
            }
            GUI.matrix = Matrix4x4.identity;
        }
    }
}
