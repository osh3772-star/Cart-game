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
        const int WireRevision = 13; // Kart state carries pending (still-rolling) item grants for takeover; balloon target is a signed sbyte (-1 = straight flight); invuln/ram-guard remaining time rides along for takeover.
        const float SendInterval = 1f / 30f;
        const float MaxLegalSpeed = 38f;   // fastest legal combo (26.3 top + ~9.5 boost, bump clamp top+10) plus slack
        static double LocalNow => Time.realtimeSinceStartupAsDouble;

        class Slot
        {
            public ulong owner = NoOwner; public string name = ""; public bool cpu;
            public int driver, vehicle, paint = 0xF08C78;
            public Course03Drive kart; public RemoteKart remote;
            public bool hasState; public KartNetState last;
            public bool finished; public float finishTime;
            public int validatedLaps; public bool sawFinalCheckpoint; // host: lap claims checked against the final checkpoint
            public float observedDrive;             // host: forward progress actually observed in stepOk steps since the first packet (a late first packet at the line must not anchor a lap by itself)
            public int sawFinalAtSurplus = -1;       // host: raw laps ahead of validatedLaps when the final checkpoint was sighted
            public bool finishCredited;              // host: finish credited only when validatedLaps reaches the race lap count
            public float progressCredit = 25f; public double progressCreditAt = -1; // host: cumulative-progress token bucket (see ProgressCreditOk)
            public double sTokens = 30, sTokenAt = -1; // host: per-slot s arrival token bucket (design rate is 30/s; see AdmitStatePacket)
            public bool lastStepOk = true;              // host: last relayed state passed ProgressCreditOk (an implausible jump has not)
            public float plausibleProgress; public bool hasPlausibleProgress; // host: last stepOk progress; standings clamp here while a jump is in debt
            public KartNetState plausibleState; public bool hasPlausibleState; // host: last stepOk state; the only state a CPU takeover may adopt
            public double crossAt = -1;              // time of the first state past the last lap (finish precision ~1 state)
            public double rocketActiveUntil = -1;    // host: expiry of the host-validated remote Rocket activation window (see ReceiveState)
            public bool local;                       // local multiplayer: another person on this PC
            public int seatPhone;                    // online host only: phone P(seatPhone) on this PC drives this seat (0 = none); the host simulates the kart and relays its states like a CPU slot
            public KeyScheme keys = KeyScheme.All;   // local multiplayer: which keys drive it (None = phone only)
            public bool phoneSeen; public double phoneLost = -1;
            public bool Active => owner != NoOwner || cpu;
        }

        Slot[] slots;
        readonly Dictionary<int, Course03Item> lastGrantedBySlot = new Dictionary<int, Course03Item>();   // host: previous pod item per slot, excluded from its next grant
        readonly Dictionary<int, List<Course03Item>> grantedBySlot = new Dictionary<int, List<Course03Item>>();   // host: items granted per slot and not yet consumed; ownership evidence for remote HoldsItem
        Func<bool> rocketGrantProbe;   // published to Course03Items.RocketFielded so a second Rocket cannot roll inside the grant-to-state window
        int localSlot = -1;
        double startHostTime, clockOffset, firstFinish = -1, lastSend, lastStandings, lastPing;
        readonly List<double> offsetSamples = new List<double>();
        readonly Dictionary<ulong, string> waiting = new Dictionary<ulong, string>();   // joined while racing
        readonly Dictionary<ulong, double> lastHeard = new Dictionary<ulong, double>();  // host: last message from each client
        readonly Dictionary<string, double> lastRebroadcast = new Dictionary<string, double>();   // host: per sender+message rebroadcast cooldown (lobby flood guard)
        public const double SilentAfter = .5, DropAfter = 3.0;
        List<(int slot, bool finished, float time)> standings = new List<(int, bool, float)>();
        System.Random dice = new System.Random();
        UnityTransport transport;
        ISession session;
        int nextPuddle = 1, nextBalloon = 1;
        readonly HashSet<int> burstBalloons = new HashSet<int>();   // host: balloon hits already relayed
        double cloudActiveUntil = -1;   // host: race-clock time until which an issued cloud is active (the only cloud guard)
        string playerName = "Player";
        bool handlersRegistered;
        int connectGeneration;   // bumped by Leave()/each connect attempt: stale async completions must not enter the lobby
        bool lanScanning, roomCallbacksBound;
        int lanScanAttempts;
        string lanJoinAddress;
        ushort lanScanFirst, lanScanPort, lanScanLast;
        ushort lanDefaultPort = 7777;   // configured scan base, captured at Awake before any scan/host run pollutes lanPort
        double lanScanDeadline;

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
            if (Arg("-kart-name") is string argName) playerName = argName;
            else if (PlayerPrefs.HasKey("kart.name")) playerName = PlayerPrefs.GetString("kart.name");
            else
            {
                // Save the generated default once: reading it with a random default but never
                // writing it re-rolled the name on every launch until the player edited it.
                playerName = "Player" + UnityEngine.Random.Range(10, 99);
                PlayerPrefs.SetString("kart.name", playerName);
                PlayerPrefs.Save();
            }
            if (int.TryParse(Arg("-kart-laps"), out int l)) laps = Mathf.Clamp(l, 1, 9);
            if (ushort.TryParse(Arg("-kart-port"), out ushort port)) lanPort = port;
            lanDefaultPort = lanPort;
            rocketGrantProbe = () => grantedBySlot.Values.Any(held => held.Contains(Course03Item.Rocket));
            Course03Items.RocketGrantHeld = rocketGrantProbe;
            trace = Flag("-kart-trace");
            // Shared effect dots and the water balloon look (not set in the scenes).
            if (sparkMaterial) Course03Fx.material = sparkMaterial;
            if (items) { if (!items.balloonMesh) items.balloonMesh = bubbleMesh; if (!items.balloonMaterial) items.balloonMaterial = bubbleMaterial; }
            if (!ReferenceEquals(transferring, null)) { ResumeRoom(); return; }
            if (!GameSession.FromMenu)
            {
                GameSession.Load();
                fillWithCpu = GameSession.FillWithCpu;
                if (int.TryParse(Arg("-kart-driver"), out int d)) GameSession.Driver = Mathf.Clamp(d, 0, KartRoster.DriverNames.Length - 1);
                if (int.TryParse(Arg("-kart-vehicle"), out int v)) GameSession.Vehicle = Mathf.Clamp(v, 0, KartRoster.VehicleNames.Length - 1);
            }
        }

        GameMode mode = GameMode.Online;
        bool fromMenu, autostartLocal, paused, trace;
        double pausedAt;
        int lastCountdownTick = 4, lastTrackedLap, lastTrackedRank = -1, prevLobbyCount;
        bool countdownGoPlayed;
        // Keyboard/gamepad focus for the mouse-drawn screens (online menu, lobby, results),
        // following the MainMenu hub pattern: arrows/dpad/stick move, Enter/Space/JB0 confirms, Esc/JB1 goes back.
        int menuFocus = MenuFocusHostOnline, lobbyFocus, resultsFocus, pauseFocus;   // fresh menu keeps the old host-first focus
        // Online-menu focus stops, top to bottom: nickname field, host, join-code field,
        // code join, LAN host, LAN IP field, IP join, back. Confirming a field stop opens
        // the gamepad on-screen keyboard (OpenPadKeyboard); the action stops keep their
        // old confirm behaviour (host / submit code / LAN host / join IP / back).
        const int MenuFocusCount = 8;
        const int MenuFocusNickname = 0, MenuFocusHostOnline = 1, MenuFocusCode = 2, MenuFocusCodeJoin = 3,
            MenuFocusLanHost = 4, MenuFocusIp = 5, MenuFocusIpJoin = 6, MenuFocusBack = 7;
        float uiStickX, uiStickY;
        bool uiWasFocused = true;
        readonly bool[] padKeyLatch = new bool[16];   // pad buttons held across a focus loss, suppressed until released (see PrimePadKeysOnFocusReturn)

        void Start()
        {
            PrimeUiStick();   // scene entry: a stick held tilted through the load must not fire a first-frame menu/lobby edge
            fromMenu = GameSession.FromMenu; GameSession.FromMenu = false;
            if (resumedRoom) return;
            if (fromMenu)
            {
                mode = GameSession.Mode; laps = GameSession.Laps;
                if (mode == GameMode.Online) fillWithCpu = GameSession.FillWithCpu;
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
            const ushort protocol = WireRevision * 100;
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
                ProtocolVersion = protocol,
                EnableSceneManagement = false, ConnectionApproval = false, TickRate = 30 };
        }

        // Solo and time attack: a host only this PC can reach (loopback), so no firewall prompt; CPUs fill the grid.
        public void HostLocal(bool autostart = true)
        {
            EnsureNetwork();
            // Bounded int counter: a ushort p++ wraps 65535 to 0 while the bound stays int, looping forever near the top of the port range.
            for (int i = 0; i < 10; i++)
            {
                int p = lanPort + 31 + i;
                if (p > 65535) break;
                transport.SetConnectionData("127.0.0.1", (ushort)p, "127.0.0.1");
                if (Net.StartHost()) { autostartLocal = autostart; OnStarted(); if (mode == GameMode.Local) InitLocalLobby(); return; }
            }
            string failMsg = GameLoc.T("로컬 레이스를 시작하지 못했습니다", "ローカルレースを開始できませんでした");
            Fail(failMsg);
            // A solo/local start that entered from the menu returns there with the error shown,
            // instead of falling through to the online menu drawn over the course scene.
            if (fromMenu && mode != GameMode.Online) { GameTransition.Toast(failMsg, GameUi.Coral); QuitToMenu(); }
        }

        bool NameReady(bool joining = false)
        {
            if (!string.IsNullOrWhiteSpace(playerName)) return true;
            Status = joining
                ? GameLoc.T("닉네임을 입력한 뒤 참가해 주세요.", "ニックネームを入力してから参加してください。")
                : GameLoc.T("닉네임을 입력한 뒤 방을 만들어 주세요.", "ニックネームを入力してからルームを作成してください。");
            return false;
        }

        public void HostLan()
        {
            if (!NameReady()) return;
            EnsureNetwork();
            // Scan from the configured default, not lanPort: a guest scan leaves lanPort at its
            // last tried port, and hosting from there could open past the range a default guest scans.
            for (int i = 0; i < 10; i++)
            {
                int p = lanDefaultPort + i;
                if (p > 65535) break;
                transport.SetConnectionData("127.0.0.1", (ushort)p, "0.0.0.0");
                if (Net.StartHost()) { lanPort = (ushort)p; OnStarted(); return; }
            }
            Fail(GameLoc.T($"포트 {lanDefaultPort}을 열지 못했습니다. 다른 프로그램이 사용 중일 수 있습니다.", $"ポート {lanDefaultPort}を開けませんでした。他のプログラムが使用中の可能性があります。"));
        }

        public void JoinLan(string address)
        {
            if (!NameReady(true)) return;   // empty-name guests would all be renamed "Player" by the host
            address = (address ?? "").Trim();
            if (address.Length == 0) { Status = GameLoc.T("호스트 IP를 입력하세요.", "ホストIPを入力してください。"); return; }
            EnsureNetwork();
            // The host falls back to base+1..+9 when its first port is taken, so scan the same
            // range instead of only the base port. An explicit "ip:port" starts the scan there.
            // Always start from the configured default: lanPort itself is left at the last scanned
            // or hosted port, which would shift every later scan off a default-port host.
            ushort basePort = lanDefaultPort;
            int colon = address.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(address.Substring(colon + 1), out ushort p) && p > 0) { basePort = p; address = address.Substring(0, colon); }
            lanJoinAddress = address; lanScanFirst = lanScanPort = basePort;
            lanScanLast = (ushort)Mathf.Min(65535, basePort + 9);
            State = Phase.Connecting; Status = GameLoc.T($"{address}:{basePort} 에 연결 중...", $"{address}:{basePort} に接続中...");
            lanScanAttempts = 0;
            if (TryStartLanClient()) { lanScanning = true; lanScanDeadline = LocalNow + 3.0; }
            else { lanScanning = true; lanScanAttempts = 1; lanScanDeadline = LocalNow + .3; }   // shutdown lag: the scan retries this port
            OnStarted();
        }

        bool TryStartLanClient()
        {
            Net.OnClientConnectedCallback -= OnClientConnected;
            Net.OnClientDisconnectCallback -= OnClientDisconnected;
            Net.OnTransportFailure -= OnTransportFailure;
            try { if (Net.IsListening) Net.Shutdown(); } catch { }
            transport.SetConnectionData(lanJoinAddress, lanScanPort);
            lanPort = lanScanPort;
            bool started = false;
            try { started = Net.StartClient(); } catch { }
            Net.OnClientConnectedCallback += OnClientConnected;
            Net.OnClientDisconnectCallback += OnClientDisconnected;
            Net.OnTransportFailure += OnTransportFailure;
            roomCallbacksBound = true;
            return started;
        }

        public async void HostOnline()
        {
            if (!NameReady()) return;
            int gen = ++connectGeneration;
            State = Phase.Connecting; Status = GameLoc.T("온라인 방을 만드는 중...", "オンラインルームを作成中...");
            if (!await SignIn()) return;
            if (gen != connectGeneration) return;   // cancelled while signing in
            try
            {
                EnsureNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = maxSlots, IsPrivate = true }.WithRelayNetwork());
                if (gen != connectGeneration) { try { session?.LeaveAsync(); } catch { } session = null; return; }
                JoinCode = session.Code;
                var file = Arg("-kart-code-file");
                if (file != null) File.WriteAllText(file, JoinCode);
                OnStarted();
            }
            catch (Exception e) { if (gen != connectGeneration) return; Fail(GameLoc.T("방을 만들지 못했습니다: ", "ルームを作成できませんでした: ") + e.Message); }
        }

        public async void JoinOnline(string code)
        {
            if (!NameReady(true)) return;   // empty-name guests would all be renamed "Player" by the host
            code = CleanRoomCode(code);
            if (code.Length != CodeLength) { Status = GameLoc.T("참가 코드 6자리를 입력해 주세요.", "参加コード6桁を入力してください。"); return; }
            int gen = ++connectGeneration;
            State = Phase.Connecting; Status = code + GameLoc.T(" 방에 참가하는 중...", " ルームに参加中...");
            if (!await SignIn()) return;
            if (gen != connectGeneration) return;   // cancelled while signing in
            try
            {
                EnsureNetwork();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                if (gen != connectGeneration) { try { session?.LeaveAsync(); } catch { } session = null; return; }
                JoinCode = session.Code;
                OnStarted();
            }
            catch (Exception e)
            {
                if (gen != connectGeneration || !this) return;
                Leave();
                Debug.LogWarning("[Online] Join failed: " + e.Message);
                Fail(GameLoc.T("참가 실패 · 방 코드와 게임 버전, 빈자리를 확인하세요.", "参加失敗 · ルームコードとバージョン、空席を確認してください。"));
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
                if (State != Phase.Connecting) return false;   // cancelled (Leave) while signing in
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (State != Phase.Connecting) return false;
                return true;
            }
            catch (Exception e)
            {
                Fail(GameLoc.T("온라인 서비스를 쓸 수 없습니다 (Unity Cloud 연결과 Relay 사용 설정을 확인하세요): ", "オンラインサービスを利用できません（Unity Cloud接続とRelay設定を確認してください）: ") + e.Message);
                return false;
            }
        }

        static int PaintInt(Color32 c) => c.r << 16 | c.g << 8 | c.b;
        static Color PaintColor(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        void MyKart(Slot s) { s.driver = GameSession.Driver; s.vehicle = GameSession.Vehicle; s.paint = PaintInt(GameSession.Paint); }

        string ReadCode(string value) => value.StartsWith("@") && File.Exists(value.Substring(1)) ? File.ReadAllText(value.Substring(1)).Trim() : value;

        void BindRoom()
        {
            RegisterHandlers();
            if (roomCallbacksBound) return;
            roomCallbacksBound = true;
            Net.OnClientConnectedCallback += OnClientConnected;
            Net.OnClientDisconnectCallback += OnClientDisconnected;
            Net.OnTransportFailure += OnTransportFailure;
        }

        void OnStarted()
        {
            BindRoom();
            SelectCourse(CourseId);
            if (IsHost)
            {
                State = Phase.Lobby; Status = JoinCode != null ? GameLoc.T("참가 코드 ", "参加コード ") + JoinCode : GameLoc.T($"같은 네트워크에서 {Course03PhonePad.LanAddress()}:{lanPort} 로 참가", $"同じネットワークから {Course03PhonePad.LanAddress()}:{lanPort} で参加");
                slots[0].owner = Net.LocalClientId; slots[0].name = playerName; localSlot = 0; MyKart(slots[0]);
                readyMask = 1;
                BroadcastRoster();
                if (!autostartLocal) KartAudio.PlayLobbyBgm();
            }
            else if (Net.IsConnectedClient) OnClientConnected(Net.LocalClientId);   // a Relay join may finish connecting first
        }

        public void Leave()
        {
            connectGeneration++;   // invalidate any in-flight connect attempt (overlay cancel)
            // Clear pause state like QuitToMenu/EndRace/Restart do, or the next session on this
            // object starts paused with the muffled pause BGM filter still applied.
            if (paused) { paused = false; KartAudio.SetPaused(false); Time.timeScale = 1f; AudioListener.pause = false; }
            KartAudio.SetFinalLap(false); KartAudio.SetUnderwater(false); KartAudio.StopBgm();
            try { session?.LeaveAsync(); } catch { }
            session = null;
            if (Net)
            {
                Net.OnClientConnectedCallback -= OnClientConnected;
                Net.OnClientDisconnectCallback -= OnClientDisconnected;
                Net.OnTransportFailure -= OnTransportFailure;
                roomCallbacksBound = false; lanScanning = false;
                if (Net.IsListening) Net.Shutdown();
            }
            preparing = loadRequested = localLoaded = false;
            loadRound = 0;
            selectedCourse = null;
            lobbyScenery = lobbyCourseSymbol = null;
            handlersRegistered = false;
            waiting.Clear();
            choices.Clear();
            lastHeard.Clear();
            lastRebroadcast.Clear();
            offsetSamples.Clear();
            clockOffset = lastPing = 0;
            LobbyReset();
            editingCode = false;   // menu keyboard nav owns the keys until the code box is clicked/confirmed
            padTextTarget = -1; padKeyRows = null;   // no stale pad on-screen keyboard over the menu
            selectCode = codeInput.Length > 0;
            DestroyPodium();   // release the results podium camera/RT now, not at the next BuildPodium
            ClearKarts();
            for (int i = 0; i < maxSlots; i++) slots[i] = new Slot();
            localSlot = -1; JoinCode = null; State = Phase.Menu; Status = "";   // no stale "creating room..." line back in the menu
        }

        void Fail(string message) { Status = message; Debug.LogWarning("[Online] " + message); if (State == Phase.Connecting) State = Phase.Menu; }

        void OnTransportFailure() { if (lanScanning) return; Leave(); Fail(GameLoc.T("네트워크 연결이 끊겼습니다", "ネットワーク接続が切れました")); }

        void OnClientConnected(ulong id)
        {
            Debug.Log($"[Online] connect id={id} local={Net.LocalClientId} host={IsHost}");
            if (!IsHost && id == Net.LocalClientId)
            {
                Status = GameLoc.T("연결됨", "接続済み");
                int driver = GameSession.Driver, vehicle = GameSession.Vehicle, paint = PaintInt(GameSession.Paint);
                ToHost("j", (ref FastBufferWriter w) => { w.WriteValueSafe(playerName); w.WriteValueSafe((byte)driver); w.WriteValueSafe((byte)vehicle); w.WriteValueSafe(paint); });
                for (int i = 0; i < 5; i++) Ping();
            }
        }

        void OnClientDisconnected(ulong id)
        {
            // Host shutdown can run after the track has been unloaded. Never spawn a replacement on exit.
            // While a LAN scan is between ports, stale shutdown events must not abort the scan.
            if (!this || !course || !Net || lanScanning || (IsHost && Net.ShutdownInProgress)) return;
            Debug.Log($"[Online] disconnect id={id} local={Net.LocalClientId} host={IsHost} state={State} t={HostNow - startHostTime:0.00} reason='{Net.DisconnectReason}'");
            if (!IsHost)
            {
                if (id == Net.LocalClientId || id == NetworkManager.ServerClientId)
                {
                    Status = GameLoc.T("호스트와 연결이 끊겼습니다", "ホストとの接続が切れました");
                    bool racing = State == Phase.Racing || State == Phase.Countdown;
                    bool results = State == Phase.Results;
                    if (racing)
                    {
                        // Host departure ends the race with the current standings: run the same
                        // EndRace/record processing as a received "end", so an already-finished
                        // client still records its time before leaving.
                        ApplyStandings();
                        EndRace();
                    }
                    Leave();
                    if (racing || results) DestroyPodium();
                    Status = racing ? GameLoc.T("호스트가 나가서 레이스가 끝났습니다", "ホストが退出したためレースが終了しました") : GameLoc.T("호스트와 연결이 끊겼습니다", "ホストとの接続が切れました");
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
                    if (s.remote) Destroy(s.remote.gameObject);
                    s.remote = null;
                    s.kart = SpawnDrive(i, false);
                    if (s.hasState && s.hasPlausibleState)
                    {
                        // Adopt only the last stepOk state, never the raw last packet: a
                        // pose-matching teleport packet is stored/relayed for the remote kart
                        // but fails ProgressCreditOk, so adopting it (position + final
                        // checkpoint) would hand the CPU a free lap. With no stepOk state at
                        // all the CPU keeps its fresh SpawnDrive grid state instead.
                        var last = s.plausibleState;
                        float len = course ? course.Length : 0f;
                        int adoptedLaps = Mathf.Min(last.laps, s.validatedLaps);
                        float adoptedDistance = len > 0f ? Mathf.Clamp(last.distance, 0f, len) : last.distance;
                        int adoptedCheckpoint = Mathf.Clamp(last.nextCheckpoint, 1, Course03Drive.CheckpointCount);
                        if (len > 0f)
                        {
                            // A stepOk packet can still forge nextCheckpoint alone (progress
                            // credit never reads it): never adopt a checkpoint the adopted
                            // distance cannot have reached. Before the first line crossing the
                            // honest checkpoint is 1, however far behind the line the grid sits.
                            int reached = last.Has(KartNetState.LapStarted)
                                ? Mathf.Clamp(Mathf.FloorToInt(adoptedDistance * Course03Drive.CheckpointCount / len) + 1, 1, Course03Drive.CheckpointCount) : 1;
                            if (adoptedCheckpoint > reached) adoptedCheckpoint = reached;
                        }
                        if (!s.lastStepOk) Debug.Log($"[Online] P{i + 1} takeover: last packet was unverified, adopting last validated state instead");
                        // The departed peer's item fields are self-reported: adopt only items the
                        // host actually granted this slot (each grant once), never a forged item.
                        var pool = grantedBySlot.TryGetValue(i, out var heldGrants) ? new List<Course03Item>(heldGrants) : new List<Course03Item>();
                        Course03Item GrantedItem(byte reported)
                        {
                            var item = (Course03Item)reported;
                            if (item == Course03Item.None) return Course03Item.None;
                            int at = pool.IndexOf(item);
                            if (at < 0) return Course03Item.None;
                            pool.RemoveAt(at);
                            return item;
                        }
                        var adoptedItem = GrantedItem(last.item);
                        var adoptedReserve = GrantedItem(last.reserveItem);
                        var adoptedPending = GrantedItem(last.pendingItem);
                        var adoptedPendingReserve = GrantedItem(last.pendingReserveItem);
                        grantedBySlot.Remove(i);   // the CPU kart now owns them locally
                        s.kart.Adopt(last.position, last.heading, last.speed, adoptedDistance, adoptedLaps, last.Has(KartNetState.LapStarted), adoptedCheckpoint,
                            last.boostLeft, last.boostCap, last.spinLeft, last.shieldLeft, last.rocketLeft, last.cloudLeft, last.stallLeft,
                            last.lapTime, last.driftCharge, last.Has(KartNetState.Drifting), last.driftDir,
                            adoptedItem, adoptedReserve, last.dashCharges, last.Has(KartNetState.BehindStart),
                            adoptedPending, adoptedPendingReserve,
                            adoptedPending != Course03Item.None ? last.rollLeft : 0f,
                            adoptedPendingReserve != Course03Item.None ? last.reserveRollLeft : 0f,
                            last.invulnLeft, last.ramGuardLeft);
                    }
                    else if (s.hasState) Debug.Log($"[Online] P{i + 1} takeover: no validated state to adopt, CPU starts from the grid");
                }
                // In Results the departed slot keeps its last known name so the results table does not
                // show a blank; the name is cleared when the room returns to the lobby (BackToLobbyLocal).
                else { s.cpu = false; if (State != Phase.Results) s.name = ""; readyMask &= (byte)~(1 << i); }
            }
            if (State == Phase.Lobby && !preparing) PromoteWaiting();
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
            // Host side (only the host runs these; a client receiving one ignores it)
            m.RegisterNamedMessageHandler("j", (sender, r) =>
            {
                if (!AcceptClientMessage("j", sender)) return;
                if (!RebroadcastOk("j", sender, 1.0)) return;   // each j rebroadcasts the roster reliably
                r.ReadValueSafe(out string name);
                byte d = 0, v = 0; int paint = 0xF08C78;
                if (r.TryBeginRead(6)) { r.ReadValue(out d); r.ReadValue(out v); r.ReadValue(out paint); }
                if (HostJoin(sender, name, d, v, paint)) Heard(sender);   // only a fresh seat/waiting registration is liveness; a re-sent j while seated is not
            });
            m.RegisterNamedMessageHandler("p", (sender, r) =>
            {
                if (!AcceptClientMessage("p", sender)) return;
                if (!RebroadcastOk("p", sender, .25)) return;   // cap po replies (legit cadence is .4 s in lobby, 1 s in race)
                // Ping is clock sync, not race liveness: during Countdown/Racing/Results only
                // state packets refresh lastHeard, so a ping-only seated client still hits the
                // DropAfter drop / CPU takeover. In the lobby an idle client's pings are its only
                // traffic, so they keep its seat there. A registered waiter (joined mid-race, no
                // kart to send states from) is the lobby exception: its pings keep it spectating
                // until PromoteWaiting seats it, and a dead waiter's silence still drops it.
                if (State == Phase.Lobby || waiting.ContainsKey(sender)) Heard(sender);
                r.ReadValueSafe(out double sent); double now = LocalNow; SendTo("po", sender, (ref FastBufferWriter w) => { w.WriteValueSafe(sent); w.WriteValueSafe(now); });
            });
            m.RegisterNamedMessageHandler("c", (sender, r) => { if (!AcceptClientMessage("c", sender)) return; r.ReadValueSafe(out byte slot); r.ReadValueSafe(out short pod); if (Owns(sender, slot)) HostClaim(slot, pod); });
            m.RegisterNamedMessageHandler("h", (sender, r) => { if (!AcceptClientMessage("h", sender)) return; r.ReadValueSafe(out byte slot); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); if (!IsFinite(station) || !IsFinite(lateral)) { Debug.LogWarning($"[Online] ignoring 'h' for slot {slot} from client {sender}: non-finite station/lateral"); return; } if (Owns(sender, slot)) HostHoney(slot, station, lateral); });
            m.RegisterNamedMessageHandler("x", (sender, r) => { if (!AcceptClientMessage("x", sender)) return; r.ReadValueSafe(out byte slot); r.ReadValueSafe(out int puddle); r.ReadValueSafe(out bool blocked); if (Owns(sender, slot)) HostHit(slot, puddle); });
            m.RegisterNamedMessageHandler("b", (sender, r) => { if (!AcceptClientMessage("b", sender)) return; r.ReadValueSafe(out byte slot); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); if (!IsFinite(station) || !IsFinite(lateral)) { Debug.LogWarning($"[Online] ignoring 'b' for slot {slot} from client {sender}: non-finite station/lateral"); return; } if (Owns(sender, slot)) HostBalloon(slot, station, lateral); });
            m.RegisterNamedMessageHandler("bx", (sender, r) => { if (!AcceptClientMessage("bx", sender)) return; r.ReadValueSafe(out byte slot); r.ReadValueSafe(out int id); if (Owns(sender, slot)) HostBalloonHit(slot, id); });
            m.RegisterNamedMessageHandler("k", (sender, r) => { if (!AcceptClientMessage("k", sender)) return; r.ReadValueSafe(out byte slot); if (Owns(sender, slot)) HostCloud(slot); });
            // Both: kart states (client -> host -> other clients). On a client only the host's relay counts.
            m.RegisterNamedMessageHandler("s", (sender, r) =>
            {
                var state = ReadState(ref r);   // Heard moves to ReceiveState's accepted path: rejected packets must not refresh liveness
                if (!IsHost && sender != NetworkManager.ServerClientId) { Debug.LogWarning($"[Online] ignoring 's' for slot {state.slot} from client {sender}: states arrive via the host"); return; }
                ReceiveState(sender, state);
            });
            // Client side (only the host may send these; forged copies from other clients are ignored)
            m.RegisterNamedMessageHandler("po", (sender, r) => { if (!AcceptHostMessage("po", sender)) return; r.ReadValueSafe(out double sent); r.ReadValueSafe(out double hostTime); AddClockSample(sent, hostTime); });
            m.RegisterNamedMessageHandler("w", (sender, r) => { if (!AcceptHostMessage("w", sender)) return; r.ReadValueSafe(out int slot); Status = slot >= 0 ? GameLoc.T($"P{slot + 1} 로 참가했습니다", $"P{slot + 1} として参加しました") : slot == -1 ? GameLoc.T("레이스 진행 중: 다음 판부터 참가합니다", "レース進行中：次のレースから参加します") : GameLoc.T("방이 가득 찼습니다", "ルームが満員です"); });
            m.RegisterNamedMessageHandler("r", (sender, r) => { if (!AcceptHostMessage("r", sender)) return; ReadRoster(ref r); });
            m.RegisterNamedMessageHandler("go", (sender, r) => { if (IsHost || sender != NetworkManager.ServerClientId || !preparing || !localLoaded || LobbyCourse != CourseId) return; r.ReadValueSafe(out double start); r.ReadValueSafe(out int lapCount); BeginRace(start, lapCount); });
            m.RegisterNamedMessageHandler("g", (sender, r) =>
            {
                if (!AcceptHostMessage("g", sender)) return;
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte item);
                if (slot >= slots.Length) { Debug.LogWarning($"[Online] ignoring 'g' with out-of-range slot {slot}"); return; }
                if (slot == localSlot && slots[slot].kart) slots[slot].kart.GrantItem((Course03Item)item);
            });
            m.RegisterNamedMessageHandler("ph", (sender, r) => { if (!AcceptHostMessage("ph", sender)) return; r.ReadValueSafe(out short pod); r.ReadValueSafe(out float until); items.HidePod(pod, until); });
            m.RegisterNamedMessageHandler("hs", (sender, r) => { if (!AcceptHostMessage("hs", sender)) return; r.ReadValueSafe(out int id); r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); r.ReadValueSafe(out float armed); items.SpawnHoney(id, station, lateral, armed); });
            m.RegisterNamedMessageHandler("hr", (sender, r) => { if (!AcceptHostMessage("hr", sender)) return; r.ReadValueSafe(out int id); items.RemoveHoney(id); });
            m.RegisterNamedMessageHandler("bs", (sender, r) =>
            {
                if (!AcceptHostMessage("bs", sender)) return;
                r.ReadValueSafe(out int id); r.ReadValueSafe(out byte shooter); r.ReadValueSafe(out sbyte target);
                r.ReadValueSafe(out float station); r.ReadValueSafe(out float lateral); r.ReadValueSafe(out float t0);
                // target -1 means "nobody ahead": straight flight, spawned on every peer.
                if (shooter >= maxSlots || target < -1 || target >= maxSlots) { Debug.LogWarning($"[Online] ignoring 'bs' with out-of-range slot shooter={shooter} target={target}"); return; }
                if (State == Phase.Countdown || State == Phase.Racing || State == Phase.Results) items.SpawnBalloon(id, shooter, target, station, lateral, t0);
            });
            m.RegisterNamedMessageHandler("br", (sender, r) => { if (!AcceptHostMessage("br", sender)) return; r.ReadValueSafe(out int id); items.RemoveBalloon(id); });
            m.RegisterNamedMessageHandler("ks", (sender, r) =>
            {
                if (!AcceptHostMessage("ks", sender)) return;
                r.ReadValueSafe(out byte shooter); r.ReadValueSafe(out byte mask);
                if (shooter >= maxSlots) { Debug.LogWarning($"[Online] ignoring 'ks' with out-of-range shooter {shooter}"); return; }
                ApplyCloud(shooter, mask);
            });
            m.RegisterNamedMessageHandler("st", (sender, r) =>
            {
                if (!AcceptHostMessage("st", sender)) return;
                if (State != Phase.Countdown && State != Phase.Racing) { Debug.LogWarning($"[Online] ignoring 'st' in state {State}"); return; }
                standings = ReadStandings(ref r); ApplyStandings();
            });
            m.RegisterNamedMessageHandler("end", (sender, r) =>
            {
                if (!AcceptHostMessage("end", sender)) return;
                if (State != Phase.Countdown && State != Phase.Racing) { Debug.LogWarning($"[Online] ignoring 'end' in state {State}"); return; }
                standings = ReadStandings(ref r); ApplyStandings(); EndRace();
            });
            m.RegisterNamedMessageHandler("lob", (sender, r) =>
            {
                if (!AcceptHostMessage("lob", sender)) return;
                if (State != Phase.Countdown && State != Phase.Racing && State != Phase.Results) { Debug.LogWarning($"[Online] ignoring 'lob' in state {State}"); return; }
                BackToLobbyLocal();
            });
            RegisterCourseMessages(m);
            RegisterLobbyHandlers(m);
        }

        bool Silent(ulong id) => lastHeard.TryGetValue(id, out double t) && LocalNow - t > SilentAfter;

        // Host rebroadcast cooldown per sender+message: a flood of j/ch/rd from one modified
        // client must not turn into a reliable rebroadcast storm for the whole room (the emote
        // path already rate-limits this way in HostEmote).
        bool RebroadcastOk(string message, ulong sender, double cooldown)
        {
            string key = message + ":" + sender;
            if (lastRebroadcast.TryGetValue(key, out double t) && LocalNow - t < cooldown) return false;
            lastRebroadcast[key] = LocalNow;
            return true;
        }
        void Heard(ulong id) { if (IsHost && id != Net.LocalClientId) lastHeard[id] = LocalNow; }

        bool Owns(ulong sender, int slot) => slot >= 0 && slot < maxSlots && slots[slot].owner == sender;

        // Sender-role validation for named messages: host-authoritative messages (standings, end/lobby
        // transitions, item replication) are only accepted from the host on a client, and host-side
        // handlers only run on the host. A modified client forging these is ignored and logged.
        bool AcceptHostMessage(string name, ulong sender)
        {
            if (!IsHost && sender == NetworkManager.ServerClientId) return true;
            Debug.LogWarning($"[Online] ignoring '{name}' from client {sender}: only the host may send it");
            return false;
        }

        bool AcceptClientMessage(string name, ulong sender)
        {
            if (IsHost) return true;
            Debug.LogWarning($"[Online] ignoring '{name}' from client {sender}: only the host handles it");
            return false;
        }

        static void WriteState(ref FastBufferWriter w, KartNetState s)
        {
            w.WriteValueSafe(s.slot); w.WriteValueSafe(s.time); w.WriteValueSafe(s.position);
            w.WriteValueSafe(s.heading); w.WriteValueSafe(s.speed); w.WriteValueSafe(s.distance); w.WriteValueSafe(s.lateral); w.WriteValueSafe(s.slide);
            w.WriteValueSafe(s.laps); w.WriteValueSafe(s.nextCheckpoint); w.WriteValueSafe(s.flags); w.WriteValueSafe(s.steer);
            w.WriteValueSafe(s.fx);
            w.WriteValueSafe(s.posePhase);
            w.WriteValueSafe(s.posture); w.WriteValueSafe(s.contact); w.WriteValueSafe(s.contactPhase);
            w.WriteValueSafe(s.boostLeft); w.WriteValueSafe(s.boostCap); w.WriteValueSafe(s.spinLeft); w.WriteValueSafe(s.shieldLeft);
            w.WriteValueSafe(s.rocketLeft); w.WriteValueSafe(s.cloudLeft); w.WriteValueSafe(s.stallLeft); w.WriteValueSafe(s.lapTime);
            w.WriteValueSafe(s.driftCharge); w.WriteValueSafe(s.driftDir);
            w.WriteValueSafe(s.item); w.WriteValueSafe(s.reserveItem); w.WriteValueSafe(s.dashCharges);
            w.WriteValueSafe(s.pendingItem); w.WriteValueSafe(s.pendingReserveItem); w.WriteValueSafe(s.rollLeft); w.WriteValueSafe(s.reserveRollLeft);
            w.WriteValueSafe(s.invulnLeft); w.WriteValueSafe(s.ramGuardLeft);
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
            r.ReadValueSafe(out s.boostLeft); r.ReadValueSafe(out s.boostCap); r.ReadValueSafe(out s.spinLeft); r.ReadValueSafe(out s.shieldLeft);
            r.ReadValueSafe(out s.rocketLeft); r.ReadValueSafe(out s.cloudLeft); r.ReadValueSafe(out s.stallLeft); r.ReadValueSafe(out s.lapTime);
            r.ReadValueSafe(out s.driftCharge); r.ReadValueSafe(out s.driftDir);
            r.ReadValueSafe(out s.item); r.ReadValueSafe(out s.reserveItem); r.ReadValueSafe(out s.dashCharges);
            r.ReadValueSafe(out s.pendingItem); r.ReadValueSafe(out s.pendingReserveItem); r.ReadValueSafe(out s.rollLeft); r.ReadValueSafe(out s.reserveRollLeft);
            r.ReadValueSafe(out s.invulnLeft); r.ReadValueSafe(out s.ramGuardLeft);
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

        // Returns true only for a fresh registration (new seat, or newly waiting): re-sent joins
        // from an already seated/waiting peer change nothing and must not refresh liveness.
        bool HostJoin(ulong sender, string name, int driver = 0, int vehicle = 0, int paint = 0xF08C78)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Substring(0, Math.Min(name.Length, 16));
            if (choices.TryGetValue(sender, out var known) && driver == 0 && vehicle == 0 && paint == 0xF08C78) (driver, vehicle, paint) = known;
            choices[sender] = (Mathf.Clamp(driver, 0, KartRoster.DriverNames.Length - 1), Mathf.Clamp(vehicle, 0, KartRoster.VehicleNames.Length - 1), paint);
            if (Array.Exists(slots, seat => seat.owner == sender)) { BroadcastRoster(); return false; }
            bool freshWaiting = !waiting.ContainsKey(sender);
            if (State != Phase.Lobby || preparing) { waiting[sender] = name; SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(-1)); BroadcastRoster(); return freshWaiting; }
            int slot = Array.FindIndex(slots, s => !s.Active || (s.cpu && s.owner == NoOwner));
            if (slot < 0) { waiting[sender] = name; SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(-2)); return freshWaiting; }
            slots[slot].owner = sender; slots[slot].cpu = false; slots[slot].name = name;
            slots[slot].seatPhone = 0; slots[slot].local = false; slots[slot].keys = KeyScheme.All;   // a reassigned seat (released phone seat / CPU takeover) starts clean for its new remote owner
            (slots[slot].driver, slots[slot].vehicle, slots[slot].paint) = choices[sender];
            SendTo("w", sender, (ref FastBufferWriter w) => w.WriteValueSafe(slot));
            byte curReady = readyMask;
            SendTo("lr", sender, (ref FastBufferWriter w) => w.WriteValueSafe(curReady));
            BroadcastRoster();
            return true;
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
                w.WriteValueSafe(LobbyCourse);
                w.WriteValueSafe(readyMask);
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
            r.ReadValueSafe(out string hostCourse);
            r.ReadValueSafe(out readyMask);
            SelectCourse(hostCourse);
            if (State == Phase.Connecting) { State = Phase.Lobby; KartAudio.PlayLobbyBgm(); }
        }

        // ------------------------------------------------------------------ race flow
        public void StartRace()
        {
            if (!IsHost || State != Phase.Lobby) return;
            if (mode == GameMode.Online) { RequestRace(); return; }
            StartLoadedRace();
        }

        void StartLoadedRace()
        {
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
            preparing = false;
            Debug.Log($"[Online] race start in {start - HostNow:0.00}s, {lapCount} laps, local slot {localSlot}");
            laps = lapCount; startHostTime = start; firstFinish = -1;
            LobbyClosed();
            ClearKarts();
            items.net = this; items.externalClock = true; items.ClearHazards(); items.now = 0f;
            standings.Clear();
            lastGrantedBySlot.Clear();
            grantedBySlot.Clear();
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                s.finished = false; s.hasState = false; s.crossAt = -1; s.validatedLaps = 0; s.sawFinalCheckpoint = false; s.observedDrive = 0f; s.sTokens = 30; s.sTokenAt = -1; s.hasPlausibleProgress = false; s.plausibleProgress = 0f; s.hasPlausibleState = false; s.plausibleState = default;
                s.sawFinalAtSurplus = -1; s.finishCredited = false; s.rocketActiveUntil = -1;
                s.progressCredit = 25f; s.progressCreditAt = -1; cloudActiveUntil = -1;
                if (i < KartField.SlotDrivers.Length) KartField.SlotDrivers[i] = Mathf.Clamp(s.driver, 0, KartRoster.DriverNames.Length - 1);
                if (!s.Active) continue;
                if (i == localSlot || s.local) s.kart = SpawnDrive(i, true);
                else if (IsHost && s.cpu) s.kart = SpawnDrive(i, false);
                else s.remote = SpawnRemote(i);
                var stats = KartRoster.For(s.driver, s.vehicle);
                Debug.Log($"[Online] P{i + 1} {s.name}: driver {s.driver + 1}, vehicle {s.vehicle}{(s.kart ? $", top {s.kart.topSpeed:0.0} accel {s.kart.acceleration:0.0}" : $", top {stats.topSpeed:0.0} (remote)")}{(catalog ? "" : ", placeholder model")}");
            }
            if (mode == GameMode.Local) LayoutSplitScreen();
            State = Phase.Countdown;
            resultsShownAt = -99f;
            lastCountdownTick = 4; countdownGoPlayed = false; lastTrackedLap = 0; lastTrackedRank = -1;
            KartAudio.SetFinalLap(false); KartAudio.SetUnderwater(false);
            KartAudio.PlayCourseBgm(CourseId);
        }

        void EndRace()
        {
            Debug.Log("[Online] race end: " + string.Join(", ", standings.Select(e => $"P{e.Item1 + 1}{(e.Item2 ? " " + e.Item3.ToString("0.00") : " dnf")}")));
            State = Phase.Results;
            resultsFocus = 0;   // results open on their first row, not on the row Enter picked last race
            resultsShownAt = Time.unscaledTime;
            BuildPodium();
            foreach (var s in slots) if (s.kart) { if (s.kart.humanInput) s.kart.raceBanner = null; s.kart.showHud = false; s.kart.frozen = true; }
            if (paused) SetPaused(false);
            newRecord = false;
            if (mode != GameMode.Local && localSlot >= 0 && slots[localSlot].finished && !Flag("-kart-bot"))
            {
                var k = slots[localSlot].kart;
                newRecord = GameSession.Record(CourseId, laps, slots[localSlot].finishTime, k ? k.BestLap : 0f);
            }
            // A waiting client (joined mid-race, localSlot < 0) is a spectator: it must not
            // inherit P1's result, voice line or podium treatment. myPos stays 0 for spectators.
            int mySlot = localSlot;
            int myPos = localSlot >= 0 ? standings.FindIndex(e => e.Item1 == mySlot) + 1 : 0;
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

        // Promote waiting/rejected peers into any free seat (lobby return, course-load
        // cancel, seat release). Peers still without a seat re-register as waiting.
        void PromoteWaiting()
        {
            if (!IsHost || waiting.Count == 0) return;
            var pairs = waiting.ToList();
            waiting.Clear();
            foreach (var pair in pairs)
                if (Net && Net.ConnectedClientsIds.Contains(pair.Key)) HostJoin(pair.Key, pair.Value);
        }

        public void BackToLobby()
        {
            if (!IsHost) return;
            ToClients("lob", (ref FastBufferWriter w) => w.WriteValueSafe((byte)0));
            BackToLobbyLocal();
            PromoteWaiting();
            BroadcastRoster();
        }

        void BackToLobbyLocal()
        {
            DestroyPodium();
            ClearKarts();
            items.ClearHazards();   // balloons only fly during a race; none may wait in the lobby
            for (int i = 0; i < maxSlots; i++) if (slots[i].owner == NoOwner) { slots[i].cpu = false; slots[i].name = ""; slots[i].seatPhone = 0; slots[i].local = false; }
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
            PrimePadKeysOnFocusReturn();
            if (preparing)
            {
                // The loading wait must not swallow M / Esc: mute still works, Esc, gamepad B (JB1) or Start exits.
                if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
                if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1) || PadKeyDown(KeyCode.JoystickButton7)) CancelCourseLoad();
                if (preparing) TickCourseLoad();
                PrimeUiStick();   // HandleScreenKeys is skipped for the whole prep wait: keep the stick-edge memory fresh so leaving prep (manual cancel included) cannot fire a stale crossing in the lobby
                return;
            }
            if (lanScanning && State == Phase.Connecting && Net)
            {
                if (Net.IsConnectedClient) { lanScanning = false; lanScanAttempts = 0; }
                else if (LocalNow >= lanScanDeadline)
                {
                    // Deadline with no live start attempt means this port timed out: advance.
                    // A failed StartClient (shutdown lag) retries the same port a few times first.
                    if (lanScanAttempts == 0)
                    {
                        if (lanScanPort < lanScanLast)
                        {
                            lanScanPort++;
                            Status = GameLoc.T($"{lanJoinAddress}:{lanScanPort} 에 연결 중...", $"{lanJoinAddress}:{lanScanPort} に接続中...");
                        }
                        else { lanScanning = false; Fail(GameLoc.T($"호스트에 연결하지 못했습니다. 주소와 포트({lanScanFirst}-{lanScanLast})를 확인하세요.", $"ホストに接続できませんでした。アドレスとポート({lanScanFirst}-{lanScanLast})を確認してください。")); }
                    }
                    if (lanScanning)
                    {
                        if (TryStartLanClient()) { lanScanAttempts = 0; lanScanDeadline = LocalNow + 3.0; }
                        else if (++lanScanAttempts >= 4) { lanScanAttempts = 0; lanScanDeadline = LocalNow; }
                        else lanScanDeadline = LocalNow + .3;
                    }
                }
            }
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
                if (Application.isBatchMode && Arg("-kart-lobby-course") is string target && CourseCatalog.Find(target) != null && target != LobbyCourse)
                {
                    var list = CourseCatalog.Courses;
                    ChangeRoomCourse(Array.FindIndex(list, c => c.id == target) - Array.FindIndex(list, c => c.id == LobbyCourse));
                }
                if (LocalNow - autostartAt >= LobbyHold(0)) { autostartAt = -1; StartRace(); }   // tests may keep the room open first
            }
            if (State == Phase.Lobby && IsHost && autostartLocal) { autostartLocal = false; StartRace(); }
            if (State == Phase.Lobby && mode == GameMode.Local && int.TryParse(Arg("-kart-local-phones"), out int phonesNeeded) && phone && phone.ConnectedCount >= phonesNeeded)
            {
                if (localReadyAt < 0) localReadyAt = LocalNow; else if (LocalNow - localReadyAt > LobbyHold(1)) { localReadyAt = -1; StartRace(); }
            }
            if (State == Phase.Lobby && (mode == GameMode.Local || mode == GameMode.Online)) LobbyTick();
            else if (stage) stage.SetLive(false);
            HandleScreenKeys();
            if (Input.GetKeyDown(KeyCode.M) && State != Phase.Menu) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
            if ((Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1)) && State == Phase.Lobby && showLobbySound) { showLobbySound = false; KartAudio.PlayUiBack(); }
            if ((Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton7)) && (State == Phase.Countdown || State == Phase.Racing)) SetPaused(!paused);
            if (State != Phase.Countdown && State != Phase.Racing && State != Phase.Results) return;
            PhoneRaceWaitNotice();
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
                // Pause blocks local (human) input only: host-simulated CPU karts keep racing, as the
                // pause screen says an online race does not stop. The countdown freezes everyone.
                if (s.kart) { s.kart.frozen = clock < 0f || (paused && s.kart.humanInput) || State == Phase.Results; s.kart.raceClock = clock; }
                if (s.remote) s.remote.Show(now);
            }
            for (int i = 0; i < maxSlots; i++)
            {
                var k = slots[i].kart;
                if ((i == localSlot || slots[i].local) && k && (k.humanInput || k.showHud))
                {
                    k.raceBanner = Banner(clock, i);
                    k.racePosition = standings.FindIndex(e => e.Item1 == i) + 1;
                    k.raceTotal = standings.Count;
                    k.raceLaps = laps;
                }
            }
            if (mode == GameMode.Local || (IsHost && mode == GameMode.Online && slots.Any(s => s.seatPhone > 0))) WatchPhones(now);   // online host: CPU takeover/restore for its phone-driven seats, same as Local

            if (LocalNow - lastSend >= SendInterval)
            {
                lastSend = LocalNow;
                for (int i = 0; i < maxSlots; i++)
                {
                    var k = slots[i].kart;
                    if (!k) continue;
                    var state = Capture(i, k, now);
                    slots[i].last = state; slots[i].hasState = true; NoteCross(slots[i], state);
                    slots[i].plausibleProgress = StateProgress(state, course ? course.Length : 0f); slots[i].hasPlausibleProgress = true;
                    slots[i].plausibleState = state; slots[i].hasPlausibleState = true;   // host-simulated kart: its captured state is observed driving, kept in step with plausibleProgress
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
            if (k.BehindStart) flags |= KartNetState.BehindStart;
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
                boostLeft = k.BoostTime, boostCap = k.BoostCap, spinLeft = k.SpinTime, shieldLeft = k.ShieldTime,
                rocketLeft = k.RocketTime, cloudLeft = k.CloudTime, stallLeft = k.StallTime, lapTime = k.Timer,
                driftCharge = k.DriftCharge, driftDir = (sbyte)k.DriftDirection,
                item = (byte)k.CurrentItem, reserveItem = (byte)k.ReserveItem, dashCharges = (byte)k.DashCharges,
                pendingItem = (byte)k.PendingItem, pendingReserveItem = (byte)k.PendingReserveItem,
                rollLeft = k.RollRemainingTime, reserveRollLeft = k.ReserveRollRemainingTime,
                invulnLeft = k.HitInvulnTime, ramGuardLeft = k.RamGuardTime,
                posePhase = (byte)Mathf.RoundToInt(255f * (k.TrickKind != 0 ? k.TrickProgress : k.TouchdownProgress)),
            };
        }

        // Seed the stick-edge memory with the stick's current tilt, so a stick already held
        // tilted when a screen (or the pad keyboard) opens cannot fire a spurious edge on
        // the first frame: the next edge needs a fresh move out of and back into the tilt.
        void PrimeUiStick()
        {
            uiStickX = Input.GetAxisRaw("Horizontal");
            uiStickY = Input.GetAxisRaw("Vertical");
        }

        // Focus return: a pad button held through the unfocused spell reads as a fresh press on
        // the first focused frame (driving already primes this in KartGamepad). Latch every pad
        // button held right now and re-prime the stick memory, so held-through-focus-loss input
        // stays silent until released on the menu/lobby/title paths too.
        void PrimePadKeysOnFocusReturn()
        {
            if (!Application.isFocused && !Application.isBatchMode) { uiWasFocused = false; return; }
            if (uiWasFocused) return;
            uiWasFocused = true;
            PrimeUiStick();
            for (int i = 0; i < padKeyLatch.Length; i++)
                padKeyLatch[i] = Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0 + i));
        }

        bool PadKeyDown(KeyCode key)
        {
            int i = (int)key - (int)KeyCode.JoystickButton0;
            if ((uint)i >= (uint)padKeyLatch.Length) return Input.GetKeyDown(key);
            bool down = Input.GetKeyDown(key) && !padKeyLatch[i];
            if (!Input.GetKey(key)) padKeyLatch[i] = false;
            return down;
        }

        // Keyboard/gamepad operation for the online menu, lobby and results screens (MainMenu hub pattern).
        // Runs from Update before the modal/pause key lines below it, so an Esc that closes the lobby
        // sound modal is not also read here as "back".
        void HandleScreenKeys()
        {
            float sx = Input.GetAxisRaw("Horizontal"), sy = Input.GetAxisRaw("Vertical");
            bool padL = PadKeyDown(KeyCode.JoystickButton13) || (sx < -.6f && uiStickX >= -.6f);
            bool padR = PadKeyDown(KeyCode.JoystickButton14) || (sx > .6f && uiStickX <= .6f);
            bool padU = PadKeyDown(KeyCode.JoystickButton11) || (sy > .6f && uiStickY <= .6f);
            bool padD = PadKeyDown(KeyCode.JoystickButton12) || (sy < -.6f && uiStickY >= -.6f);
            uiStickX = sx; uiStickY = sy;
            bool left = padL || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool right = padR || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            bool up = padU || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool down = padD || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            bool keyConfirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            bool padConfirm = PadKeyDown(KeyCode.JoystickButton0);
            bool confirm = keyConfirm || padConfirm;
            bool cancel = Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1);

            if (padTextTarget >= 0)
            {
                // The pad on-screen keyboard owns every key while it is open (menu only):
                // directions move between keys, confirm selects, cancel closes without
                // submitting. Leaving the menu for any other state drops it so it cannot
                // reopen stale over the lobby or results.
                if (State != Phase.Menu || padKeyRows == null) { padTextTarget = -1; padKeyRows = null; }
                else
                {
                    padKeyRow = Mathf.Clamp(padKeyRow, 0, padKeyRows.Length - 1);
                    padKeyCol = Mathf.Clamp(padKeyCol, 0, padKeyRows[padKeyRow].Length - 1);
                    if (down) padKeyRow = Mathf.Min(padKeyRows.Length - 1, padKeyRow + 1);
                    else if (up) padKeyRow = Mathf.Max(0, padKeyRow - 1);
                    padKeyCol = Mathf.Clamp(padKeyCol, 0, padKeyRows[padKeyRow].Length - 1);
                    if (left) padKeyCol = (padKeyCol + padKeyRows[padKeyRow].Length - 1) % padKeyRows[padKeyRow].Length;
                    else if (right) padKeyCol = (padKeyCol + 1) % padKeyRows[padKeyRow].Length;
                    if (confirm) ActivatePadKey(CurrentPadKey());
                    else if (cancel) ClosePadKeyboard(false);
                    return;
                }
            }

            if (paused && (State == Phase.Countdown || State == Phase.Racing))
            {
                // Pause menu: Resume / (Restart) / Exit, then the sound/accessibility slider
                // rows (up/down move, left/right adjust, confirm toggles). Esc/JB7 toggle below.
                int buttons = LocalPause ? 3 : 2;
                int count = buttons + KartAudioUi.InlineRowCount;
                pauseFocus = ((pauseFocus % count) + count) % count;
                if (down) { pauseFocus = (pauseFocus + 1) % count; KartAudio.PlayUiClick(); }
                else if (up) { pauseFocus = (pauseFocus + count - 1) % count; KartAudio.PlayUiClick(); }
                else if (right || left)
                {
                    int step = right ? 1 : -1;
                    if (pauseFocus >= buttons) KartAudioUi.InlineAdjust(pauseFocus - buttons, step);
                    else { pauseFocus = (pauseFocus + step + buttons) % buttons; KartAudio.PlayUiClick(); }
                }
                if (confirm)
                {
                    if (pauseFocus >= buttons) KartAudioUi.InlineConfirm(pauseFocus - buttons);
                    else if (pauseFocus == 0) SetPaused(false);
                    else if (LocalPause && pauseFocus == 1) { KartAudio.PlayUiStart(); Restart(); }
                    else { KartAudio.PlayUiBack(); QuitToMenu(); }
                }
                return;
            }

            if (State == Phase.Connecting)
            {
                if (cancel) { KartAudio.PlayUiBack(); Leave(); }   // Leave raises connectGeneration, invalidating the async attempt
                return;
            }

            if (State == Phase.Menu)
            {
                // A text field (nickname / LAN IP) keeps its keys.
                if (GUIUtility.keyboardControl != 0) return;
                if (editingCode)
                {
                    // The join-code editor owns the keys while editing: characters, Enter and
                    // Space go to DrawJoinCode's Event handler only (Enter shows the length
                    // error for an incomplete code), never to menu focus/confirm below. The box
                    // keeps keyboardControl == 0, so the text-field guard cannot see it. Tab
                    // leaves the editor; gamepad confirm still reaches the switch below.
                    bool tabNextE = Input.GetKeyDown(KeyCode.Tab) && !Input.GetKey(KeyCode.LeftShift);
                    bool tabPrevE = Input.GetKeyDown(KeyCode.Tab) && Input.GetKey(KeyCode.LeftShift);
                    if (tabNextE || tabPrevE)
                    {
                        editingCode = false;
                        menuFocus = (menuFocus + (tabNextE ? 1 : MenuFocusCount - 1)) % MenuFocusCount;
                        KartAudio.PlayUiClick();
                        return;
                    }
                    if (cancel && codeInput.Length == 0) { KartAudio.PlayUiBack(); QuitToMenu(); return; }
                    if (!padConfirm) return;
                }
                bool tabNext = Input.GetKeyDown(KeyCode.Tab) && !Input.GetKey(KeyCode.LeftShift);
                bool tabPrev = Input.GetKeyDown(KeyCode.Tab) && Input.GetKey(KeyCode.LeftShift);
                if (down || right || tabNext) { menuFocus = (menuFocus + 1) % MenuFocusCount; KartAudio.PlayUiClick(); }
                if (up || left || tabPrev) { menuFocus = (menuFocus + MenuFocusCount - 1) % MenuFocusCount; KartAudio.PlayUiClick(); }
                if (cancel && !editingCode) { KartAudio.PlayUiBack(); QuitToMenu(); return; }
                if (confirm)
                {
                    // Field stops open the pad on-screen keyboard (the only way a gamepad-only
                    // player can type); action stops act immediately, as before.
                    switch (menuFocus)
                    {
                        case MenuFocusNickname: OpenPadKeyboard(PadTextNickname); break;
                        case MenuFocusHostOnline: KartAudio.PlayUiStart(); HostOnline(); break;
                        case MenuFocusCode: OpenPadKeyboard(PadTextCode); break;
                        case MenuFocusCodeJoin: SubmitRoomCode(); break;
                        case MenuFocusLanHost: KartAudio.PlayUiClick(); HostLan(); break;
                        case MenuFocusIp: OpenPadKeyboard(PadTextIp); break;
                        case MenuFocusIpJoin: KartAudio.PlayUiClick(); JoinLan(ipInput); break;
                        default: KartAudio.PlayUiBack(); QuitToMenu(); break;
                    }
                }
                return;
            }

            if (State == Phase.Lobby)
            {
                if (showLobbySound) return;
                int count = LobbyFocusCount();
                lobbyFocus = ((lobbyFocus % count) + count) % count;
                if (down) { lobbyFocus = (lobbyFocus + 1) % count; KartAudio.PlayUiClick(); }
                else if (up) { lobbyFocus = (lobbyFocus + count - 1) % count; KartAudio.PlayUiClick(); }
                else if (right || left)
                {
                    int step = right ? 1 : -1;
                    if (lobbyFocus >= 2) LobbyAdjust(step);
                    else { lobbyFocus = (lobbyFocus + step + count) % count; KartAudio.PlayUiClick(); }
                }
                if (cancel)
                {
                    KartAudio.PlayUiBack();
                    if (mode == GameMode.Local) QuitToMenu(); else Leave();
                    return;
                }
                if (confirm)
                {
                    if (lobbyFocus == LobbySoundFocus) { showLobbySound = true; KartAudio.PlayUiClick(); }
                    else if (LobbyCopyRow && lobbyFocus == LobbyCopyFocus) CopyLobbyJoinInfo();
                    else if (lobbyFocus >= 2) LobbyActivateAdjust();
                    else if (mode == GameMode.Local)
                    {
                        if (lobbyFocus == 0) { KartAudio.PlayUiStart(); StartRace(); }
                        else { KartAudio.PlayUiBack(); QuitToMenu(); }
                    }
                    else if (IsHost)
                    {
                        if (lobbyFocus == 0) { KartAudio.PlayUiStart(); StartRace(); }
                        else { KartAudio.PlayUiBack(); Leave(); }
                    }
                    else if (localSlot >= 0 && lobbyFocus == 0) ToggleOnlineReady();
                    else { KartAudio.PlayUiBack(); Leave(); }
                }
                return;
            }

            if (State == Phase.Results)
            {
                int count = mode == GameMode.Solo || mode == GameMode.TimeAttack ? 3 : mode == GameMode.Local || IsHost ? 2 : 1;
                resultsFocus %= count;
                if (right || down) { resultsFocus = (resultsFocus + 1) % count; KartAudio.PlayUiClick(); }
                if (left || up) { resultsFocus = (resultsFocus + count - 1) % count; KartAudio.PlayUiClick(); }
                int? chosen = confirm ? resultsFocus : cancel ? count - 1 : (int?)null;
                if (chosen == null) return;
                resultsShownAt = -99f;
                if (mode == GameMode.Solo || mode == GameMode.TimeAttack)
                {
                    if (chosen == 0) { KartAudio.PlayUiStart(); Restart(); }
                    else if (chosen == 1) { KartAudio.PlayUiStart(); NextCourseRace(); }
                    else { KartAudio.PlayUiBack(); QuitToMenu(); }
                }
                else if (mode == GameMode.Local)
                {
                    if (chosen == 0) { KartAudio.PlayUiStart(); Restart(); }
                    else { KartAudio.PlayUiBack(); QuitToMenu(); }
                }
                else if (IsHost)
                {
                    if (chosen == 0) { KartAudio.PlayUiClick(); BackToLobby(); }
                    else { KartAudio.PlayUiBack(); Leave(); }
                }
                else { KartAudio.PlayUiBack(); Leave(); }
            }
        }

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        // Every numeric field a peer can put in a state packet must be finite before it is
        // adopted or relayed: NaN/Infinity position or timers would poison interpolation,
        // standings progress and every kart that reads this body in KartField.
        static bool IsFiniteState(KartNetState s)
        {
            if (float.IsNaN(s.position.x) || float.IsInfinity(s.position.x)) return false;
            if (float.IsNaN(s.position.y) || float.IsInfinity(s.position.y)) return false;
            if (float.IsNaN(s.position.z) || float.IsInfinity(s.position.z)) return false;
            if (float.IsNaN(s.heading) || float.IsInfinity(s.heading)) return false;
            if (float.IsNaN(s.speed) || float.IsInfinity(s.speed)) return false;
            if (float.IsNaN(s.distance) || float.IsInfinity(s.distance)) return false;
            if (float.IsNaN(s.lateral) || float.IsInfinity(s.lateral)) return false;
            if (float.IsNaN(s.slide) || float.IsInfinity(s.slide)) return false;
            if (float.IsNaN(s.boostLeft) || float.IsInfinity(s.boostLeft)) return false;
            if (float.IsNaN(s.boostCap) || float.IsInfinity(s.boostCap)) return false;
            if (float.IsNaN(s.spinLeft) || float.IsInfinity(s.spinLeft)) return false;
            if (float.IsNaN(s.shieldLeft) || float.IsInfinity(s.shieldLeft)) return false;
            if (float.IsNaN(s.rocketLeft) || float.IsInfinity(s.rocketLeft)) return false;
            if (float.IsNaN(s.cloudLeft) || float.IsInfinity(s.cloudLeft)) return false;
            if (float.IsNaN(s.stallLeft) || float.IsInfinity(s.stallLeft)) return false;
            if (float.IsNaN(s.lapTime) || float.IsInfinity(s.lapTime)) return false;
            if (float.IsNaN(s.driftCharge) || float.IsInfinity(s.driftCharge)) return false;
            if (float.IsNaN(s.rollLeft) || float.IsInfinity(s.rollLeft)) return false;
            if (float.IsNaN(s.reserveRollLeft) || float.IsInfinity(s.reserveRollLeft)) return false;
            if (float.IsNaN(s.invulnLeft) || float.IsInfinity(s.invulnLeft)) return false;
            if (float.IsNaN(s.ramGuardLeft) || float.IsInfinity(s.ramGuardLeft)) return false;
            return true;
        }

        // Per-slot arrival rate limit for s packets (host clock): honest clients send 30/s, so a
        // 30-token burst refilling at 45/s admits jitter but drops floods before pose math or relay.
        bool AdmitStatePacket(Slot slot)
        {
            double now = LocalNow;
            if (slot.sTokenAt < 0) { slot.sTokenAt = now; slot.sTokens = 30.0; }
            slot.sTokens = Math.Min(30.0, slot.sTokens + (now - slot.sTokenAt) * 45.0);
            slot.sTokenAt = now;
            if (slot.sTokens < 1.0) return false;
            slot.sTokens -= 1.0;
            return true;
        }

        void ReceiveState(ulong sender, KartNetState s)
        {
            if (s.slot >= maxSlots) return;
            // A far-future timestamp would freeze this kart in RemoteKart.Push, which only accepts
            // monotonically increasing times: every later honest packet looks out of order until the
            // clock catches up. A far-past timestamp is the mirror forgery. Finish times no longer
            // read it (crossAt is host-observed); the window still drops out-of-window times (
            // 1 s of slack above for clock-estimate
            // error, a wider 10 s below for transit delay on top of it) so the next honest packet
            // resumes the kart; the host applies this before relaying.
            if (double.IsNaN(s.time) || double.IsInfinity(s.time) || s.time > HostNow + 1.0 || s.time < HostNow - 10.0)
            {
                Debug.LogWarning($"[Online] ignoring 's' for slot {s.slot} from client {sender}: time {s.time:0.00} outside window (now {HostNow:0.00})");
                return;
            }
            if (!IsFiniteState(s))
            {
                Debug.LogWarning($"[Online] ignoring 's' for slot {s.slot} from client {sender}: non-finite numeric state field");
                return;
            }
            var slot = slots[s.slot];
            if (IsHost)
            {
                if (slot.owner != sender) return;
                if (!AdmitStatePacket(slot)) return;
                if (slot.hasState && s.time <= slot.last.time) return;   // duplicate/replayed timestamps never store or relay
                // A lap counts only when the final checkpoint was sighted in an EARLIER packet than
                // the lap claim, so one forged packet cannot satisfy both halves at once. Both the
                // sighting and the claim must also be progress-consistent with the previous accepted
                // state (near the line, moving at a plausible speed), so a two-packet forgery that
                // just asserts checkpoint=12 then laps+1 from mid-lap is clamped. Unverified claims
                // are clamped (position still syncs) but the sighting is kept, so an honest claim
                // whose crossing packets were dropped validates on the next claim packet. Credit is
                // spent in the clamped space the host stores: a claim ahead of the validated count
                // clamps to it, keeping a surplus lap continuous packet to packet (crediting the raw
                // claim made every later packet look a full lap ahead, starved the bucket, and left
                // the claim unverifiable forever). A crossing-shaped packet (previous state near the
                // line, this one just past it) is credited against validated+1 so the wrap is the
                // small forward step it really is. One sighting + crossing credits exactly one lap,
                // however far ahead the claim runs.
                float len = course ? course.Length : 0f;
                // Range-validate the fields standings, rubber-band and item-gap math read raw:
                // an abnormally large distance (laps kept at the validated count, so lap
                // validation still passes) would otherwise park the sender at the top of the
                // standings while unfinished, and an absurd speed/position poisons every kart
                // that reads this body. Honest states never leave these bounds, so an
                // out-of-range distance/position drops the packet (the slot keeps its last
                // accepted state); speed is clamped into the plausible driving band instead.
                // Lateral gets the same out-of-range drop: Course03Drive clamps Lateral to
                // OffRoadLimit (less where fenced/ledged) every step, so an honest Capture
                // never exceeds it, and the pose check below cannot be trusted alone because
                // it compares against the claimed lateral itself. Heading and slide are
                // angles that accumulate past +/-180 in honest play (lap after lap, spin
                // chains), so they are wrapped into [-180, 180) instead of dropped: the
                // wrapped value is the same orientation and every reader (Euler, LerpAngle)
                // is periodic, while a forged huge angle can no longer degrade precision.
                if (len > 0f && (s.distance < -1f || s.distance > len + 1f
                    || Mathf.Abs(s.position.x) > len + 1000f || Mathf.Abs(s.position.z) > len + 1000f
                    || s.position.y < -1000f || s.position.y > 5000f
                    || Mathf.Abs(s.lateral) > Course03Drive.OffRoadLimit))
                {
                    Debug.LogWarning($"[Online] ignoring 's' for slot {s.slot} from client {sender}: distance/position/lateral out of range");
                    return;
                }
                if (len > 0f) s.distance = Mathf.Clamp(s.distance, 0f, len);
                s.speed = Mathf.Clamp(s.speed, -10f, MaxLegalSpeed);
                s.heading = Mathf.Repeat(s.heading + 180f, 360f) - 180f;
                s.slide = Mathf.Repeat(s.slide + 180f, 360f) - 180f;
                // Position must lie on the track point its distance/lateral claim: a client that
                // only advances `distance` while standing still (or teleports along the road)
                // is metres from the claimed point and the packet is dropped, not relayed.
                if (len > 0f)
                {
                    Vector3 expectedPose = course.Sample(s.distance) + Vector3.Cross(Vector3.up, course.Forward(s.distance)).normalized * s.lateral;
                    float poseDx = s.position.x - expectedPose.x, poseDz = s.position.z - expectedPose.z;
                    if (poseDx * poseDx + poseDz * poseDz > 36f)
                    {
                        Debug.LogWarning($"[Online] ignoring 's' for slot {s.slot} from client {sender}: position does not match claimed distance/lateral");
                        return;
                    }
                    // Height gets the same treatment: an honest kart sits on SurfaceHeight plus at
                    // most a jump apex (~1.8 m: Rise 1.12 + Kick 4.65 at FallGravity), a glide peak
                    // (~5.5 m: Ramp .68 + Kick 5.75 at the weakest glide gravity), or a ledge fall
                    // (~3.015 m, the Adopt bound). The XZ-only check above let a forged y thousands
                    // of metres up pass, drawing the kart where no bump or ram can reach it while
                    // its progress advanced normally. The band is generous over every honest case.
                    float roadY = course.SurfaceHeight(s.distance, s.lateral);
                    if (s.position.y < roadY - 2f || s.position.y > roadY + 12f)
                    {
                        Debug.LogWarning($"[Online] ignoring 's' for slot {s.slot} from client {sender}: position.y {s.position.y:0.0} outside road height band at claimed distance/lateral");
                        return;
                    }
                }
                int rawLaps = s.laps;
                var eff = s;
                int effLaps = Mathf.Min(rawLaps, slot.validatedLaps);
                if (len > 0f && slot.hasState && rawLaps > slot.validatedLaps
                    && slot.last.laps == slot.validatedLaps
                    && slot.last.distance > .85f * len && s.distance < .15f * len)
                    effLaps = slot.validatedLaps + 1;
                eff.laps = (byte)effLaps;
                bool stepOk = ProgressCreditOk(slot, eff, len);
                slot.lastStepOk = stepOk;
                // Progress (standings, rubber-band, item gaps) clamps to the last plausible value
                // while a jump is in debt: a pose-matching teleport packet still syncs visually on
                // respawn-shaped backward steps, but a forward leap never parks the slot at #1.
                if (stepOk) { slot.plausibleProgress = StateProgress(eff, len); slot.hasPlausibleProgress = true; }
                else if (!slot.hasPlausibleProgress)
                {
                    float legal = MaxLegalSpeed * Mathf.Max(0f, (float)(HostNow - startHostTime)) + 25f;
                    slot.plausibleProgress = Mathf.Min(StateProgress(eff, len), legal); slot.hasPlausibleProgress = true;
                }
                if (rawLaps > slot.validatedLaps && slot.sawFinalCheckpoint && len > 0f && slot.hasState
                    && s.Has(KartNetState.LapStarted) && !s.Has(KartNetState.BehindStart)
                    && s.distance >= 0f && s.distance < .15f * len
                    && slot.last.Has(KartNetState.LapStarted) && !slot.last.Has(KartNetState.BehindStart)
                    && slot.last.laps == slot.validatedLaps
                    && (slot.last.distance > .85f * len || slot.last.distance < .15f * len)
                    && stepOk)
                {
                    int surplusAtSighting = slot.sawFinalAtSurplus;
                    slot.validatedLaps++;
                    slot.sawFinalCheckpoint = false; slot.sawFinalAtSurplus = -1;
                    // A one-lap surplus at the sighting must not credit the finish by itself:
                    // one forged packet claiming laps+1 fakes that surplus, so crediting at
                    // validatedLaps == laps-1 stamps a finish one lap early. Only a crossing
                    // that brings the host-validated count to the race lap count credits.
                    if (laps > 0 && slot.validatedLaps >= laps && rawLaps >= laps && surplusAtSighting == 1)
                        slot.finishCredited = true;
                }
                if (s.laps > slot.validatedLaps) s.laps = (byte)slot.validatedLaps;
                if (s.nextCheckpoint >= Course03Drive.CheckpointCount && len > 0f && slot.hasState && slot.observedDrive >= .5f * len
                    && s.Has(KartNetState.LapStarted) && !s.Has(KartNetState.BehindStart)
                    && s.distance > .85f * len && s.laps == slot.validatedLaps
                    && slot.last.Has(KartNetState.LapStarted) && !slot.last.Has(KartNetState.BehindStart)
                    && slot.last.laps == slot.validatedLaps
                    && stepOk)
                { slot.sawFinalCheckpoint = true; slot.sawFinalAtSurplus = rawLaps - slot.validatedLaps; }
                // A remote FxRocket claim is gameplay, not cosmetics: victims ram-spin off
                // RemoteKart.Rocket and RocketFielded pins item rolls while any kart reads
                // Rocket. Validate it against the host's own grant record, like HostCloud
                // guards its issuance timer: only the packet that spends a host-granted
                // Rocket (previous accepted state still reported it held, this one reports
                // it used) opens a fixed host-clock window of at most the legal 4 s, and
                // later packets pass only inside that window with a consistent, in-window
                // rocketLeft. The window is never refreshed by later packets, so a client
                // cannot extend it by re-reporting rocketLeft. Anything else (no grant,
                // fx/rocketLeft disagreeing, expired window) is stripped before the state
                // is stored, pushed to the remote kart, or relayed.
                {
                    static int ReportedRocket(KartNetState st)
                    {
                        int n = 0;
                        if ((Course03Item)st.item == Course03Item.Rocket) n++;
                        if ((Course03Item)st.reserveItem == Course03Item.Rocket) n++;
                        if ((Course03Item)st.pendingItem == Course03Item.Rocket) n++;
                        if ((Course03Item)st.pendingReserveItem == Course03Item.Rocket) n++;
                        return n;
                    }
                    bool fxRocket = s.HasFx(KartNetState.FxRocket);
                    float rocketLeft = Mathf.Clamp(s.rocketLeft, 0f, 4f);
                    if (!fxRocket && rocketLeft <= 0f) { s.rocketLeft = 0f; slot.rocketActiveUntil = -1; }
                    else
                    {
                        bool consistent = fxRocket && rocketLeft > 0f;
                        bool spendsGrant = consistent && slot.hasState && ReportedRocket(slot.last) > 0 && ReportedRocket(s) == 0
                            && grantedBySlot.TryGetValue(s.slot, out var heldRocket) && heldRocket.Contains(Course03Item.Rocket);
                        bool inWindow = consistent && HostNow <= slot.rocketActiveUntil
                            && rocketLeft <= (float)(slot.rocketActiveUntil - HostNow) + 1f;
                        if (spendsGrant) slot.rocketActiveUntil = HostNow + rocketLeft;
                        if (spendsGrant || inWindow) s.rocketLeft = rocketLeft;
                        else
                        {
                            Debug.LogWarning($"[Online] stripping unvalidated FxRocket claim for slot {s.slot} from client {sender}: fxRocket={fxRocket} rocketLeft={s.rocketLeft:0.00}");
                            s.fx = (byte)(s.fx & ~KartNetState.FxRocket);
                            s.rocketLeft = 0f;
                            slot.rocketActiveUntil = -1;
                        }
                    }
                }
                bool hadPrev = slot.hasState; var prevState = slot.last;
                Heard(sender);   // accepted (validated, stored, relayed below): only now does this packet count as liveness
                slot.last = s; slot.hasState = true; NoteCross(slot, s);
                if (stepOk) { slot.plausibleState = s; slot.hasPlausibleState = true; }   // snapshot the stored (laps-clamped, rocket-stripped) form; a stepOk=false teleport never becomes adoptable
                PruneConsumedGrants(s.slot, prevState, hadPrev, s);
                if (slot.finishCredited && slot.crossAt < 0) slot.crossAt = HostNow;   // host-observed, never the claimed time
                if (slot.remote) slot.remote.Push(s);
                ToClients("s", (ref FastBufferWriter w) => WriteState(ref w, s), NetworkDelivery.UnreliableSequenced, sender);
            }
            else if (s.slot != localSlot)
            {
                slot.last = s; slot.hasState = true;
                if (slot.remote) slot.remote.Push(s);
            }
        }

        // Finish time is when the host observed the crossing packet, not the claimed state time:
        // a constant negative offset on s.time must not forge an early finishTime.
        void NoteCross(Slot s, KartNetState state) { if (s.crossAt < 0 && state.laps >= laps) s.crossAt = HostNow; }

        float RawProgress(Slot s) => !s.hasState ? -1e4f : s.last.Has(KartNetState.LapStarted) ? s.last.laps * course.Length + s.last.distance - (s.last.Has(KartNetState.BehindStart) ? course.Length : 0f) : s.last.distance - course.Length;

        float Progress(Slot s) => !s.hasState ? -1e4f : s.hasPlausibleProgress ? s.plausibleProgress : RawProgress(s);

        static float StateProgress(KartNetState s, float len) => s.Has(KartNetState.LapStarted)
            ? s.laps * len + s.distance - (s.Has(KartNetState.BehindStart) ? len : 0f) : s.distance - len;

        // Cumulative-progress token bucket, spent on EVERY accepted step from this slot:
        // credit refills at MaxLegalSpeed (38 m/s: the fastest legal top-speed/boost combo,
        // not the old 60 m/s that let a forged lap pass in ~9 s) of claimed time — claimed
        // times cannot run ahead of the host clock beyond the 1 s window dropped above — and
        // each step spends its forward delta whether it passes or not. A dense stream of
        // forged packets claiming dt~=0.01 therefore cannot accumulate a lap within the
        // per-packet allowance: a 25 m step spends credit that refills at only ~0.4 m per
        // packet. Backward steps (reversing, respawn) refund up to the same cap, with only a
        // small tolerance. (Position-vs-distance consistency is checked in ReceiveState.)
        bool ProgressCreditOk(Slot slot, KartNetState cur, float len)
        {
            if (!slot.hasState)
            {
                // First packet: anchor the bucket at the start line instead of trusting the
                // claim. Legal progress by now is race elapsed * MaxLegalSpeed at the claimed
                // time, plus the 25 m grid allowance; a first packet claiming more seeds a
                // negative bucket that must refill at legal speed before any lap claim can
                // validate, so a fresh client cannot forge a lap in a few packets from a
                // teleported first state (the old unconditional pass banked a free 25 m).
                // A late first packet can still pass on elapsed allowance alone, so it banks no
                // observedDrive: the final-checkpoint sighting requires .5 lap of observed driving.
                float progress = StateProgress(cur, len);
                float legal = MaxLegalSpeed * Mathf.Max(0f, (float)(cur.time - startHostTime)) + 25f;
                slot.progressCredit = Mathf.Clamp(legal - progress, -10000f, 50f);
                slot.progressCreditAt = cur.time;
                return progress <= legal;
            }
            double dt = cur.time - slot.last.time;
            if (dt <= 0) return false;
            // Never reset the bucket to a fresh allowance: a claimed time at/behind the
            // anchor earns nothing, and the anchor never moves backward.
            if (slot.progressCreditAt < 0) slot.progressCreditAt = cur.time;
            else if (cur.time > slot.progressCreditAt)
            {
                slot.progressCredit = Mathf.Min(50f, slot.progressCredit + MaxLegalSpeed * (float)(cur.time - slot.progressCreditAt));
                slot.progressCreditAt = cur.time;
            }
            float delta = StateProgress(cur, len) - StateProgress(slot.last, len);
            bool ok = delta >= -10f && delta <= slot.progressCredit;
            slot.progressCredit = Mathf.Clamp(slot.progressCredit - delta, -10000f, 50f);
            if (ok && delta > 0f) slot.observedDrive += delta;
            return ok;
        }

        void HostStandings(double now)
        {
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (!s.Active || s.finished || !s.hasState || (s.last.laps < laps && !s.finishCredited)) continue;
                s.finished = true; s.finishTime = Mathf.Max(0f, (float)((s.crossAt >= 0 ? s.crossAt : now) - startHostTime));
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
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out byte slot); r.ReadValueSafe(out bool fin); r.ReadValueSafe(out float time);
                if (slot >= maxSlots) { Debug.LogWarning($"[Online] ignoring standings entry with out-of-range slot {slot}"); continue; }
                list.Add((slot, fin, time));
            }
            return list;
        }

        void ApplyStandings()
        {
            foreach (var e in standings)
                if (e.slot >= 0 && e.slot < slots.Length) { slots[e.slot].finished = e.finished; slots[e.slot].finishTime = e.time; }
        }

        string Banner(float clock) => Banner(clock, localSlot);

        string Banner(float clock, int me)
        {
            if (clock < 0f) return clock > -3f ? Mathf.CeilToInt(-clock).ToString() : GameLoc.T("준비", "準備");
            if (clock < 1f) return "GO!";
            if (State == Phase.Results) return null;
            int position = standings.FindIndex(e => e.Item1 == me) + 1;
            var k = slots[me].kart;
            if (k && k.CompletedLaps >= laps) return GameLoc.T($"완주!  {position}위", $"ゴール！  {position}位");
            return position > 0 ? GameLoc.T($"{position}위/{standings.Count}   ·   {Mathf.Min(laps, (k ? k.CompletedLaps : 0) + 1)}/{laps} 바퀴", $"{position}位/{standings.Count}   ·   {Mathf.Min(laps, (k ? k.CompletedLaps : 0) + 1)}/{laps} 周") : "";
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
            if (slot < 0) return;
            if (IsHost) HostHoney(slot, station, lateral);
            else ToHost("h", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe(station); w.WriteValueSafe(lateral); });
        }

        public void ReportHoneyHit(Course03Drive kart, int puddle, bool blocked)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostHit(slot, puddle);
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
            if (IsHost) HostBalloonHit(slot, balloon);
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

        // Host-side plausibility for item messages (W3): Owns() proves the sender owns the slot,
        // these prove the claimed effect matches what the host knows of that slot — the same gates
        // the offline paths apply (pod touch radius, possession on use, honey/balloon proximity).
        // Tolerances carry a few metres of slack for state/command latency at racing speed.
        bool TrySlotPose(int slot, out float distance, out float lateral, out Vector3 position)
        {
            distance = lateral = 0f; position = Vector3.zero;
            if (slot < 0 || slot >= maxSlots) return false;
            var s = slots[slot];
            if (s.kart) { distance = s.kart.Distance; lateral = s.kart.Lateral; position = s.kart.transform.position; return true; }
            // A remote pose is claim evidence only when the step that produced it was credited
            // and it is fresh: a teleported pose (implausible jump, progress still in debt) or a
            // stale relayed pose must not pass the proximity gate at claim time.
            if (s.hasState && s.lastStepOk && HostNow - s.last.time <= 2.0) { distance = s.last.distance; lateral = s.last.lateral; position = s.last.position; return true; }
            return false;
        }

        float StationGap(float a, float b)
        {
            // A huge finite station overflows a*360f/len to Infinity and DeltaAngle to NaN, and
            // NaN > tolerance is false: fail closed so the proximity gate can never pass on NaN.
            if (!IsFinite(a) || !IsFinite(b)) return float.PositiveInfinity;
            if (!course || course.Length <= 0f) return Mathf.Abs(a - b);
            return Mathf.Abs(Mathf.DeltaAngle(a * 360f / course.Length, b * 360f / course.Length)) * course.Length / 360f;
        }

        bool NearStation(int slot, float station, float lateral, float gapTol, float latTol) =>
            TrySlotPose(slot, out float d, out float l, out _) && StationGap(d, station) <= gapTol && Mathf.Abs(l - lateral) <= latTol;

        bool HoldsItem(int slot, Course03Item item)
        {
            if (slot < 0 || slot >= maxSlots) return false;
            var s = slots[slot];
            if (s.kart) return s.kart.CurrentItem == item;
            // Remote ownership comes from the host's own grant record, never from the
            // self-reported item byte in the client's state packet: a forged item
            // byte plus a b/h/k message must not spawn items that were never granted.
            return grantedBySlot.TryGetValue(slot, out var held) && held.Contains(item);
        }

        void ConsumeGrant(int slot, Course03Item item)
        {
            if (grantedBySlot.TryGetValue(slot, out var held) && held.Remove(item) && held.Count == 0)
                grantedBySlot.Remove(slot);
        }

        int HeldGrantCount(int slot) => grantedBySlot.TryGetValue(slot, out var held) ? held.Count : 0;

        // Self-use items (Dash/TripleDash/Rocket/Bubble) are consumed on the client's own PC, with
        // no host message, so their grant records retire when a relayed state stops reporting an
        // item the previous accepted state still held or was rolling. Honey/Balloon/Cloud records
        // retire only on their host-verified h/b/k use, so a forged empty inventory in s can
        // neither free capacity nor stockpile grants beyond the two inventory slots.
        void PruneConsumedGrants(int slot, KartNetState prev, bool hadPrev, KartNetState cur)
        {
            if (!hadPrev || !grantedBySlot.TryGetValue(slot, out var held) || held.Count == 0) return;
            static int Reported(KartNetState st, Course03Item item)
            {
                int n = 0;
                if ((Course03Item)st.item == item) n++;
                if ((Course03Item)st.reserveItem == item) n++;
                if ((Course03Item)st.pendingItem == item) n++;
                if ((Course03Item)st.pendingReserveItem == item) n++;
                return n;
            }
            foreach (var item in new[] { Course03Item.Dash, Course03Item.TripleDash, Course03Item.Rocket, Course03Item.Bubble })
            {
                for (int excess = Reported(prev, item) - Reported(cur, item); excess > 0; excess--) held.Remove(item);
            }
            if (held.Count == 0) grantedBySlot.Remove(slot);
        }

        void HostClaim(int slot, int pod)
        {
            if (State != Phase.Countdown && State != Phase.Racing) return;   // no item grants outside a live race
            float now = items.now;
            if (!items.PodVisible(pod, now)) return;                    // someone else got it first
            var claimPod = items.pods[pod];
            if (!NearStation(slot, claimPod.station, claimPod.lateral, Course03Items.PodReach + 3f, Course03Items.PodReach + 2f)) return;
            // Record a grant only when the client can actually receive it: a full/rolling
            // inventory drops GrantItem locally, and the orphaned host record would otherwise
            // pass HoldsItem for an item the client never held. Remote eligibility comes from
            // the host's own grant records (two inventory slots), never from the self-reported
            // item fields or claimed time of the last state packet.
            var claimSlot = slots[slot];
            bool canReceive = claimSlot.kart ? claimSlot.kart.CanTakeItem
                : claimSlot.hasState && HeldGrantCount(slot) < 2;
            if (!canReceive) return;
            claims++;
            float until = now + items.respawnSeconds;
            items.HidePod(pod, until);
            ToClients("ph", (ref FastBufferWriter w) => { w.WriteValueSafe((short)pod); w.WriteValueSafe(until); });
            Course03Item exclude = lastGrantedBySlot.TryGetValue(slot, out var previous) ? previous : Course03Item.None;
            float gap = 0f;
            if (course && course.Length > 0f)
            {
                float leader = Progress(slots[slot]);
                for (int i = 0; i < maxSlots; i++) if (slots[i].Active) leader = Mathf.Max(leader, Progress(slots[i]));
                gap = Mathf.Max(0f, (leader - Progress(slots[slot])) / course.Length * 100f);
            }
            var item = Course03Items.Roll(gap, dice, exclude: exclude);   // leaders get defence, the back gets catch-up items
            lastGrantedBySlot[slot] = item;
            grants++;
            if (!grantedBySlot.TryGetValue(slot, out var heldItems)) grantedBySlot[slot] = heldItems = new List<Course03Item>();
            heldItems.Add(item);   // host grant record: the only ownership evidence for a remote slot
            var s = slots[slot];
            if (s.kart) s.kart.GrantItem(item);
            else if (s.owner != NoOwner) SendTo("g", s.owner, (ref FastBufferWriter w) => { w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)item); });
        }

        // h/b claims carry client-supplied station/lateral: finite and on the track (honest claims
        // sit within a few metres of the sender's own distance) before any gap math reads them.
        bool ItemClaimInRange(float station, float lateral) =>
            IsFinite(station) && IsFinite(lateral) && (!course || course.Length <= 0f || (station >= -10f && station <= course.Length + 10f));

        void HostHoney(int slot, float station, float lateral)
        {
            if (!HoldsItem(slot, Course03Item.Honey)) return;             // use requires holding Honey (offline UseItem gate)
            // The client already spent the item locally in UseItem whatever the verdict
            // here, so retire the grant record on any refusal after possession is proven
            // (consume-on-attempt, like HostCloud): keeping it would desync client/host,
            // block later pod grants via HeldGrantCount, and let a forged h spawn from
            // the leftover record. Only consenting claims spawn the puddle below.
            ConsumeGrant(slot, Course03Item.Honey);
            if (State != Phase.Countdown && State != Phase.Racing) return;   // no hazards spawn after the race ends
            if (!ItemClaimInRange(station, lateral)) return;
            if (!TrySlotPose(slot, out float dist, out float senderLat, out _) || StationGap(station, dist - 3.6f) > 6f || Mathf.Abs(lateral) > 6f || Mathf.Abs(lateral - senderLat) > 6f) return;
            int id = nextPuddle++; float armed = items.now + .6f; honeySpawned++;
            items.SpawnHoney(id, station, lateral, armed);
            ToClients("hs", (ref FastBufferWriter w) => { w.WriteValueSafe(id); w.WriteValueSafe(station); w.WriteValueSafe(lateral); w.WriteValueSafe(armed); });
        }

        // The victim's PC already removed the puddle and applied the hit there, so its
        // report is confirmed consumption: remove the puddle for every peer even when
        // the host's pose for the reporter is stale or has moved past the distance gate.
        void HostHit(int slot, int puddle)
        {
            if (State != Phase.Countdown && State != Phase.Racing) return;   // like the sibling handlers: no hazard removal in Results
            var hit = items.Puddles.FirstOrDefault(p => p.id == puddle);
            if (hit == null) return;
            honeyHits++;
            items.RemoveHoney(puddle);
            ToClients("hr", (ref FastBufferWriter w) => w.WriteValueSafe(puddle));
        }

        // A water balloon flies at the nearest racer ahead of the thrower (none when leading); every peer flies it from t0.
        void HostBalloon(int slot, float station, float lateral)
        {
            if (!HoldsItem(slot, Course03Item.Balloon)) return;          // use requires holding Balloon (offline UseItem gate)
            ConsumeGrant(slot, Course03Item.Balloon);   // consume-on-attempt, as HostHoney: the client already spent it locally
            if (State != Phase.Countdown && State != Phase.Racing) return;   // no hazards spawn after the race ends
            if (!ItemClaimInRange(station, lateral)) return;
            if (!TrySlotPose(slot, out float dist, out float senderLat, out _) || StationGap(station, dist + 2.5f) > 6f || Mathf.Abs(lateral) > 6.5f || Mathf.Abs(lateral - senderLat) > 6f) return;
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
                w.WriteValueSafe(id); w.WriteValueSafe((byte)slot); w.WriteValueSafe((sbyte)target);
                w.WriteValueSafe(station); w.WriteValueSafe(lateral); w.WriteValueSafe(t0);
            });
        }

        // The PC of the kart that got hit decides it; everyone else just pops the balloon.
        // Its report means the balloon is already gone (and the hit applied) on the victim's
        // PC, so the host relays the pop without re-checking its possibly stale pose for the
        // reporter — otherwise the balloon ghosts on host/peers for its whole lifetime.
        void HostBalloonHit(int slot, int id)
        {
            if (State != Phase.Countdown && State != Phase.Racing) return;   // like the sibling handlers: no hazard removal in Results
            var balloon = items.GetBalloon(id);
            if (balloon == null) return;
            if (balloon.shooter == slot && items.now - balloon.launchedAt < 3f) return;   // never your own fresh throw
            if (!burstBalloons.Add(id)) return;          // two karts reported the same balloon
            balloonHits++;
            items.RemoveBalloon(id);
            ToClients("br", (ref FastBufferWriter w) => w.WriteValueSafe(id));
        }

        // A rain cloud over every racer ahead of the shooter; each PC rains on the karts it simulates.
        void HostCloud(int shooter)
        {
            if (State != Phase.Countdown && State != Phase.Racing) return;   // a leftover grant cannot fire a cloud in Results
            if (!HoldsItem(shooter, Course03Item.Cloud)) return;        // use requires holding Cloud (offline UseItem gate)
            // Guard on the host's own ks issuance timer only. The old check trusted each
            // client's self-reported FxCloud/cloudLeft, so one modified client reporting
            // cloudLeft=3 on every state packet permanently blocked every player's cloud.
            if (items.now < cloudActiveUntil)
            { ConsumeGrant(shooter, Course03Item.Cloud); return; }   // consumed on attempt, like a cast item
            ConsumeGrant(shooter, Course03Item.Cloud);
            float mine = Progress(slots[shooter]);
            byte mask = 0;
            bool anyHit = false;
            for (int i = 0; i < maxSlots && i < 8; i++)
            {
                if (i == shooter || !slots[i].Active || slots[i].finished || Progress(slots[i]) <= mine) continue;
                mask |= (byte)(1 << i);
                // A victim already rocketing, hit-invulnerable or bubbled turns TakeHit away, so
                // no cloud is actually present: only a cast that can land may start the
                // simultaneous-cloud timer, or it would eat the next cast's grant for 3 s
                // (the offline cast with no hit leaves the next cast free).
                var v = slots[i];
                bool immune = v.kart ? v.kart.Rocket || v.kart.HitInvulnerable || v.kart.ShieldTime > 0f
                    : v.hasState && (v.last.rocketLeft > 0f || v.last.invulnLeft > 0f || v.last.shieldLeft > 0f);
                if (!immune) anyHit = true;
            }
            if (anyHit) cloudActiveUntil = items.now + 3f;   // matches the cloud duration in Course03Drive.TakeHit
            clouds++;
            ToClients("ks", (ref FastBufferWriter w) => { w.WriteValueSafe((byte)shooter); w.WriteValueSafe(mask); });
            ApplyCloud(shooter, mask);
        }

        void ApplyCloud(int shooter, byte mask)
        {
            for (int i = 0; i < maxSlots && i < 8; i++)
                if ((mask & (1 << i)) != 0 && slots[i].kart) slots[i].kart.TakeHit(Course03Hit.Cloud);
            var k = shooter >= 0 && shooter < maxSlots ? slots[shooter].kart : null;
            if (k && k.humanInput) k.Flash(mask == 0 ? GameLoc.T("먹구름: 앞에 아무도 없음", "雨雲：前方に誰もいません") : GameLoc.T("먹구름 발사!", "雨雲発射！"), new Color(.55f, .6f, .72f));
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
            drive.helpKeyOwner = mode == GameMode.Local ? slot == 0 : slot == localSlot;   // global F1/pad help keys belong to the primary local kart only (same primary rule as the audio listener below)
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
            else if (human && s.local && s.seatPhone > 0)
            {
                // Online host: this PC's phone P(seatPhone) drives the seat and the host relays
                // its states like a CPU slot's. Phone-only input, no split-screen view or HUD.
                drive.slot = s.seatPhone;
                drive.keys = KeyScheme.None;
                drive.showHud = false;
                drive.chaseCamera = null;
            }
            drive.sparkMaterial = human ? sparkMaterial : null;
            float[] cpuPace = { 16.0f, 18.2f, 20.6f };
            float pace = bot ? 17f : (mode == GameMode.Solo || mode == GameMode.Local ? cpuPace[Mathf.Clamp(GameSession.CpuLevel, 0, 2)] : 18.5f);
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
                if (course.Tour) offset = course.Tour.Cut.Aim(ahead, offset, slot);   // shortcuts: choosing slots aim at the trail centre (can exceed the ±4.6 lane clamp)
                Vector3 aim = course.Sample(ahead) + Vector3.Cross(Vector3.up, course.Forward(ahead)).normalized * offset;
                Vector3 delta = aim - k.transform.position; delta.y = 0;
                float steer = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(k.transform.forward, Vector3.up), delta, Vector3.up) / 32f, -1f, 1f);
                float corner = Vector3.Angle(course.Forward(k.Distance + 3), course.Forward(k.Distance + 19));
                float target = Mathf.Lerp(pace, 8.5f, Mathf.Clamp01(corner / 61f));
                // Bounded rubber-banding: only a progress gap over 15% of the lap adjusts the target speed.
                float rubberFactor = 1f;
                float lapLength = course.Length;
                if (lapLength > 0f)
                {
                    float leaderProgress = k.Progress, chaserProgress = float.NegativeInfinity;
                    foreach (var other in KartField.All)
                    {
                        if (ReferenceEquals(other, k)) continue;
                        if (other.Progress > leaderProgress) leaderProgress = other.Progress;
                        if (other.Progress < k.Progress && other.Progress > chaserProgress) chaserProgress = other.Progress;
                    }
                    float deadZone = lapLength * .15f;
                    float behindLeader = leaderProgress - k.Progress;
                    if (behindLeader > deadZone)
                        rubberFactor = Mathf.Clamp(1f + (behindLeader - deadZone) / deadZone * .05f, .95f, 1.05f);
                    else if (behindLeader <= 0f && chaserProgress != float.NegativeInfinity && k.Progress - chaserProgress > deadZone)
                        rubberFactor = Mathf.Clamp(1f - (k.Progress - chaserProgress - deadZone) / deadZone * .05f, .95f, 1.05f);
                }
                target *= rubberFactor;
                bool ready = k.CurrentItem != Course03Item.None && !k.Rolling;
                holding = ready ? holding + Time.deltaTime : 0f;
                bool use = ready && holding > 1.5f && Time.frameCount % 2 == 0;
                if (use && k.CurrentItem == Course03Item.Balloon && holding <= 4f && KartField.Ahead(k) == null) use = false;   // nobody to aim at yet
                if (use && k.CurrentItem == Course03Item.Rocket && corner >= 25f) use = false;                                  // rockets on gentle road only
                if (use) holding = 0f;   // one press, then wait again: a triple dash keeps the item for its next charge
                bool action=k.Airborne;
                if(course.Tour && !k.steerAssist)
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
        // A phone that drops for 2 s in total (1.5 s for PhoneOn to report the drop, then a 0.5 s grace in
        // WatchPhones) hands its kart to a CPU on the spot (UNITY_REBUILD_PROMPT 3-6).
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
            keyboard2 = Flag("-kart-local-kbd2") || GameSession.Keyboard2P;
            if (int.TryParse(Arg("-kart-laps"), out int l)) laps = Mathf.Clamp(l, 1, 9);
            localDriver[0] = GameSession.Driver; localVehicle[0] = GameSession.Vehicle;
            localPaint[0] = PaintInt(GameSession.Paint);
            for (int i = 1; i < 4; i++)
            {
                // Restore seats saved by a previous local course switch when still usable.
                int savedDriver = GameSession.LocalSeatDriver[i];
                localDriver[i] = savedDriver >= 0 && !localDriver.Take(i).Contains(savedDriver)
                    ? savedDriver
                    : Enumerable.Range(0, KartRoster.DriverNames.Length).First(d => !localDriver.Take(i).Contains(d));
                int savedVehicle = GameSession.LocalSeatVehicle[i];
                localVehicle[i] = savedVehicle >= 0 ? savedVehicle : (GameSession.Vehicle + i * 3) % KartRoster.VehicleNames.Length;
                localPaint[i] = GameSession.LocalSeatPaint[i] >= 0 ? GameSession.LocalSeatPaint[i] : PaintInt(KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
            }
            Status = "";
        }

        bool PhoneOn(int slot) => phone && phone.TryGetInput(slot + 1, out _);

        // A phone that connects (or reconnects seatless) while an online race is already running
        // gets no kart this race: HostPhoneSeats claims seats in the lobby only, and the mid-race
        // CPU takeover is Local-only. Show its page the waiting panel with a race-in-progress
        // note (lobby driver=-1 + racing, like the lobby no-seat notice) instead of a live-looking
        // dead controller. Seated phones keep driving from their kart state, untouched.
        void PhoneRaceWaitNotice()
        {
            if (mode != GameMode.Online || !phone || (State != Phase.Countdown && State != Phase.Racing)) return;
            for (int p = 1; p <= Course03PhonePad.MaxSlots; p++)
            {
                int slot = p == 1 ? localSlot : IsHost ? HostPhoneSeat(p) : -1;
                if (slot >= 0 && slot < Seats && slots[slot].Active) continue;
                phone.SetRawState(p, "{\"type\":\"lobby\",\"slot\":" + p + ",\"seat\":0,\"driver\":-1,\"cool\":0,\"racing\":1}");
            }
        }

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
            string keys = i == 0 ? (keyboard2 ? GameLoc.T("키보드 WASD", "キーボード WASD") : GameLoc.T("키보드 · 패드", "キーボード · パッド")) : i == 1 && keyboard2 ? GameLoc.T("키보드 방향키", "キーボード 矢印") : null;
            return keys != null && p ? keys + GameLoc.T(" + 휴대폰", " + スマホ") : keys ?? (p ? GameLoc.T("휴대폰", "スマホ") : null);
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
                s.paint = localPaint[i] != 0 ? localPaint[i] : PaintInt(i == 0 ? GameSession.Paint : KartRoster.PaintPresets[i * 2 % KartRoster.PaintPresets.Length]);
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
            if (State != Phase.Countdown && State != Phase.Racing) return;   // Results keeps recorded driver names: no takeover suffix churn on the results screen
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i]; var k = s.kart;
                if (!k) continue;
                bool phoneHere = PhoneOn(s.seatPhone > 0 ? s.seatPhone - 1 : i);   // an online host phone seat's race index need not equal its phone number
                // A phone that joins mid-race to a seat the CPU started on (no phone in the
                // lobby, so ClaimLocalSlots left it a fresh Slot with keys=All and SpawnDrive
                // gave it phone=null) takes that seat over — it must not sit connected-but-dead.
                // Local only: online, a phone with no claimed seat gets no kart (the lobby/phone
                // screens say so), and split-screen layout must never run in an online race.
                if (s.keys != KeyScheme.None)
                {
                    if (mode == GameMode.Local && i > 0 && s.cpu && !s.local && !k.humanInput && (State == Phase.Racing || State == Phase.Countdown) && phoneHere)
                    {
                        k.humanInput = true; k.phone = phone; k.slot = i + 1; k.keys = KeyScheme.None;
                        k.autopilot = k.steerAssist ? Autopilot(i, 17f) : null;
                        k.showHud = true;
                        s.keys = KeyScheme.None; s.cpu = false; s.local = true; s.owner = Net.LocalClientId; s.phoneSeen = true; s.phoneLost = -1;
                        if (!k.chaseCamera) k.chaseCamera = SlotCamera(i);   // after s.local: SlotCamera counts local humans
                        if (s.name.EndsWith(" (CPU)")) s.name = s.name.Substring(0, s.name.Length - " (CPU)".Length);
                        k.raceBanner = null;
                        LayoutSplitScreen();
                        Debug.Log($"[Local] P{i + 1} phone joined a CPU-started seat: human control taken over");
                    }
                    continue;   // keyboard slots never drop; None = phone-only person slot
                }
                if (!k.humanInput)
                {
                    // A phone that reconnects after a takeover gives its kart back to the person.
                    if (!phoneHere) continue;
                    k.humanInput = true;
                    k.autopilot = k.steerAssist ? Autopilot(i, 17f) : null;   // steerAssist is inert while humanInput is false, so it survived the takeover
                    s.cpu = false; s.local = true; s.owner = Net.LocalClientId; s.phoneSeen = true; s.phoneLost = -1;
                    if (s.name.EndsWith(" (CPU)")) s.name = s.name.Substring(0, s.name.Length - " (CPU)".Length);
                    k.raceBanner = null;
                    Debug.Log($"[Local] P{i + 1} phone reconnected: human control restored");
                    continue;
                }
                if (phoneHere) { s.phoneSeen = true; s.phoneLost = -1; continue; }
                if (!s.phoneSeen) continue;
                if (s.phoneLost < 0) { s.phoneLost = now; continue; }
                if (now - s.phoneLost < 0.5) continue;
                // The phone is gone: a CPU takes the wheel where the kart is.
                k.humanInput = false; k.autopilot = Autopilot(i, 18.2f); k.raceBanner = GameLoc.T("CPU가 대신 달리는 중", "CPUが代走中");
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
            if (on) pauseFocus = 0;   // every pause opens on Resume (계속하기), never on the row the last pause left focused
            bool local = LocalPause;
            paused = on;
            KartAudio.SetPaused(on);
            KartAudio.PlayUiBack();
            // Driving input is gated behind the pause screen in every mode (the Update loop
            // keeps frozen set while paused; a local pause stops the loop, so set it here too).
            // Human karts only: an online pause must not stop host-simulated CPU karts.
            if (on) foreach (var s in slots) if (s.kart && s.kart.humanInput) s.kart.frozen = true;
            if (!local) return;
            if (on) { pausedAt = LocalNow; Time.timeScale = 0f; AudioListener.pause = true; return; }
            double away = LocalNow - pausedAt;
            startHostTime += away;
            bool beforeGo = HostNow - startHostTime < 0;   // resumed during the countdown: stay on the grid
            foreach (var s in slots) if (s.kart) s.kart.frozen = beforeGo;
            if (firstFinish > 0) firstFinish += away;
            foreach (var s in slots) { if (s.hasState) s.last.time += away; if (s.crossAt >= 0) s.crossAt += away; }
            Time.timeScale = 1f; AudioListener.pause = false;
        }

        void OnDisable() { DestroyPodium(); Time.timeScale = 1f; AudioListener.pause = false; KartAudio.SetPaused(false); KartAudio.SetUnderwater(false); KartAudio.SetFinalLap(false); }

        void OnDestroy()
        {
            if (rocketGrantProbe != null && ReferenceEquals(Course03Items.RocketGrantHeld, rocketGrantProbe)) Course03Items.RocketGrantHeld = null;
        }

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
            GameSession.TitleDismissed = true;
            Leave();
            if (Application.CanStreamedLevelBeLoaded("menu")) GameTransition.FadeToScene("menu");
        }

        void NextCourseRace()
        {
            string nextId = GameSession.NextCourseId(CourseId);
            var next = CourseCatalog.Find(nextId);
            if (next == null) { QuitToMenu(); return; }
            SetPaused(false);
            Time.timeScale = 1f; AudioListener.pause = false;
            GameSession.Course = next.id;
            GameSession.Mode = mode;
            GameSession.Laps = laps;
            GameSession.FillWithCpu = fillWithCpu;
            GameSession.FromMenu = true;
            GameSession.TitleDismissed = true;
            GameSession.Save();
            Leave();
            GameTransition.FadeToScene(next.scene);
        }

        void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / UiW, Screen.height / UiH);
            if (preparing)
            {
                Fit(scale);
                GameUi.DrawBackdrop(UiW, UiH);
                GameUi.Text(new Rect(100, 270, 1080, 60), CourseCatalog.Find(LobbyCourse)?.DisplayName, 34, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(100, 338, 1080, 44), GameLoc.T("모두 코스를 불러오면 출발합니다", "全員のコース読み込み完了後にスタートします"), 21, GameUi.Muted, true, TextAnchor.MiddleCenter);
                string progress;
                if (IsHost)
                {
                    int total = slots.Count(s => s.owner != NoOwner);
                    int loaded = (localLoaded ? 1 : 0) + loadedPeers.Count(id => slots.Any(s => s.owner == id));
                    progress = GameLoc.T($"로드 완료 {loaded}/{total}명", $"ロード完了 {loaded}/{total}名");
                }
                else progress = localLoaded
                    ? GameLoc.T("코스 로드 완료 · 호스트 대기 중", "コース読み込み完了 · ホスト待ち")
                    : GameLoc.T("코스 로드 중...", "コース読み込み中...");
                GameUi.Text(new Rect(100, 388, 1080, 36), progress, 18, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GameUi.Button(new Rect(UiW * .5f - 110f, 438, 220, 44), IsHost ? GameLoc.T("준비 취소", "準備をキャンセル") : GameLoc.T("방 나가기", "ルームを退出"), GameUi.Cream, GameUi.Ink, 16, true, 12f))
                { KartAudio.PlayUiBack(); CancelCourseLoad(); }
                GameUi.Text(new Rect(100, 492, 1080, 28), GameLoc.T("Esc / 패드 B 키로도 나갈 수 있어요", "Esc / パッドBキーでも退出できます"), 13, GameUi.Muted, true, TextAnchor.MiddleCenter);
                return;
            }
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
            GameUi.CardBox(r, GameUi.Cream, 24f, GameUi.CardBorder, 7f);
            return r;
        }

        string Field(Rect r, string value, int max)
        {
            if (field == null) field = new GUIStyle(GUI.skin.textField) { font = GameUi.Font, fontSize = 19, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 4, 4) };
            field.normal.textColor = field.focused.textColor = field.hover.textColor = GameUi.Ink;
            field.normal.background = field.focused.background = field.hover.background = null;
            GameUi.Fill(r, GameUi.Card, 10f);
            GameUi.Outline(r, GameUi.CardBorder, 1.2f, 10f);
            float s = GameUi.ActiveMatrixScale();
            field.fontSize = Mathf.Max(14, Mathf.RoundToInt(18 * s));
            field.padding = new RectOffset(Mathf.RoundToInt(12 * s), Mathf.RoundToInt(12 * s), Mathf.RoundToInt(4 * s), Mathf.RoundToInt(4 * s));
            var prevM = GUI.matrix;
            float inv = 1f / s;
            GUI.matrix = prevM * Matrix4x4.Scale(new Vector3(inv, inv, 1f));
            string res = GUI.TextField(new Rect(Mathf.Round(r.x * s), Mathf.Round(r.y * s), r.width * s, r.height * s), value, max, field);
            GUI.matrix = prevM;
            return res;
        }

        string KartLabel(Slot s) => $"{KartRoster.DriverNames[Mathf.Clamp(s.driver, 0, KartRoster.DriverNames.Length - 1)]} · {KartRoster.VehicleNames[Mathf.Clamp(s.vehicle, 0, KartRoster.VehicleNames.Length - 1)]}";

        // Keep the room code independent of the name/IP text editor and the OS IME.
        bool editingCode, selectCode;   // entered on box click, paste, or a menu confirm on the code row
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
            if (value.Length == CodeLength) { codeInput = value; Status = ""; }
            else Status = GameLoc.T("참가 코드 6자리를 복사한 뒤 붙여넣어 주세요.", "参加コード6桁をコピーしてから貼り付けてください。");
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
                Status = GameLoc.T("참가 코드 6자리를 입력해 주세요. (영문 또는 숫자)", "参加コード6桁を入力してください。（英数字）");
                return;
            }
            selectCode = true;
            KartAudio.PlayUiStart();
            JoinOnline(codeInput);
        }

        // Gamepad on-screen keyboard for the three menu text rows (nickname, join code, LAN IP).
        // GUI.TextField focus, the code box's KeyDown handler and paste all need a physical
        // keyboard or mouse, so a gamepad-only player could not type any character at all and
        // code/LAN join was impossible. Confirming a field focus stop opens this editor:
        // stick/dpad/arrows move, confirm (A/Enter/Space) presses the focused key, cancel
        // (B/Esc) closes without submitting, and the last row always holds erase/clear/done
        // (done on the code field submits, like Enter in the code box). Mouse clicks on the
        // keys work too. Physical-key entry in the fields themselves is unchanged. The
        // nickname pad also cycles Latin/Hangul/Kana layouts (PadKeyLayout): Hangul jamo
        // compose into syllables as they are pressed and the kana layout carries hiragana
        // and katakana, so a pad-only player can enter the same Korean/Japanese nickname
        // the physical-keyboard field accepts.
        const int PadTextNickname = 0, PadTextCode = 1, PadTextIp = 2;
        const string PadKeyBack = "{bk}", PadKeyClear = "{clr}", PadKeyDone = "{done}", PadKeyLayout = "{layout}";
        static readonly string[][] NicknamePadKeys =
        {
            new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J" },
            new[] { "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T" },
            new[] { "U", "V", "W", "X", "Y", "Z" },
            new[] { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j" },
            new[] { "k", "l", "m", "n", "o", "p", "q", "r", "s", "t" },
            new[] { "u", "v", "w", "x", "y", "z" },
            new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" },
            new[] { "-", "_", ".", " " },
            new[] { PadKeyBack, PadKeyClear, PadKeyLayout, PadKeyDone },
        };
        // Hangul layout: choseong (initial) jamo rows, then jungseong (medial) rows;
        // composition into syllables happens in ComposeHangulJamo.
        static readonly string[][] HangulPadKeys =
        {
            new[] { "ㄱ", "ㄲ", "ㄴ", "ㄷ", "ㄸ", "ㄹ", "ㅁ", "ㅂ", "ㅃ", "ㅅ" },
            new[] { "ㅆ", "ㅇ", "ㅈ", "ㅉ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" },
            new[] { "ㅏ", "ㅐ", "ㅑ", "ㅒ", "ㅓ", "ㅔ", "ㅕ", "ㅖ", "ㅛ", "ㅜ" },
            new[] { "ㅠ", "ㅡ", "ㅢ", "ㅣ", "ㅗ", "ㅘ", "ㅙ", "ㅚ", "ㅝ", "ㅞ", "ㅟ" },
            new[] { PadKeyBack, PadKeyClear, PadKeyLayout, PadKeyDone },
        };
        // Kana layout: hiragana, katakana, small kana, then composing dakuten marks.
        static readonly string[][] KanaPadKeys =
        {
            new[] { "あ", "い", "う", "え", "お", "か", "き", "く", "け", "こ" },
            new[] { "さ", "し", "す", "せ", "そ", "た", "ち", "つ", "て", "と" },
            new[] { "な", "に", "ぬ", "ね", "の", "は", "ひ", "ふ", "へ", "ほ" },
            new[] { "ま", "み", "む", "め", "も", "や", "ゆ", "よ" },
            new[] { "ら", "り", "る", "れ", "ろ", "わ", "を", "ん" },
            new[] { "ア", "イ", "ウ", "エ", "オ", "カ", "キ", "ク", "ケ", "コ" },
            new[] { "サ", "シ", "ス", "セ", "ソ", "タ", "チ", "ツ", "テ", "ト" },
            new[] { "ナ", "ニ", "ヌ", "ネ", "ノ", "ハ", "ヒ", "フ", "ヘ", "ホ" },
            new[] { "マ", "ミ", "ム", "メ", "モ", "ヤ", "ユ", "ヨ" },
            new[] { "ラ", "リ", "ル", "レ", "ロ", "ワ", "ヲ", "ン" },
            new[] { "ぁ", "ぃ", "ぅ", "ぇ", "ぉ", "っ", "ゃ", "ゅ", "ょ", "ゎ" },
            new[] { "ー", "゙", "゚" },
            new[] { PadKeyBack, PadKeyClear, PadKeyLayout, PadKeyDone },
        };
        int padLayout;   // nickname pad layout: 0 Latin, 1 Hangul, 2 Kana (remembered between opens)

        static string[][] NicknameLayout(int layout) => layout == 1 ? HangulPadKeys : layout == 2 ? KanaPadKeys : NicknamePadKeys;

        // Compatibility jamo in syllable-index order: initials 0-18, medials 0-20.
        const string HangulInitials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        const string HangulMedials = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";

        static bool IsHangulSyllable(char c) => c >= '가' && c <= '힣';
        static bool IsHangulJamo(char c) => HangulInitials.IndexOf(c) >= 0 || HangulMedials.IndexOf(c) >= 0;
        static int JongToInitial(int jong) => jong switch { 1 => 0, 2 => 1, 4 => 2, 7 => 3, 8 => 5, 16 => 6, 17 => 7, 19 => 9, 20 => 10, 21 => 11, 22 => 12, 23 => 14, 24 => 15, 25 => 16, 26 => 17, 27 => 18, _ => -1 };
        static int InitialToJong(int initial) => initial switch { 0 => 1, 1 => 2, 2 => 4, 3 => 7, 5 => 8, 6 => 16, 7 => 17, 9 => 19, 10 => 20, 11 => 21, 12 => 22, 14 => 23, 15 => 24, 16 => 25, 17 => 26, 18 => 27, _ => 0 };
        static readonly string[][] CodePadKeys =
        {
            new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J" },
            new[] { "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T" },
            new[] { "U", "V", "W", "X", "Y", "Z" },
            new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" },
            new[] { PadKeyBack, PadKeyClear, PadKeyDone },
        };
        static readonly string[][] IpPadKeys =
        {
            new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" },
            new[] { ".", ":" },
            new[] { PadKeyBack, PadKeyClear, PadKeyDone },
        };
        int padTextTarget = -1, padKeyRow, padKeyCol;
        string[][] padKeyRows;

        string PadTextValue => padTextTarget == PadTextNickname ? playerName : padTextTarget == PadTextCode ? codeInput : ipInput;
        int PadTextMax => padTextTarget == PadTextNickname ? 16 : padTextTarget == PadTextCode ? CodeLength : 32;

        void SetPadTextValue(string value)
        {
            if (padTextTarget == PadTextNickname) { playerName = value; PlayerPrefs.SetString("kart.name", value); PlayerPrefs.Save(); }
            else if (padTextTarget == PadTextCode) codeInput = value;
            else ipInput = value;
        }

        void OpenPadKeyboard(int target)
        {
            padTextTarget = target;
            padKeyRows = target == PadTextNickname ? NicknameLayout(padLayout) : target == PadTextCode ? CodePadKeys : IpPadKeys;
            padKeyRow = padKeyCol = 0;
            editingCode = false;   // the pad editor owns the keys while open (code box physical handler off)
            GUIUtility.keyboardControl = 0;
            PrimeUiStick();
            KartAudio.PlayUiClick();
        }

        void ClosePadKeyboard(bool submit)
        {
            int target = padTextTarget;
            padTextTarget = -1; padKeyRows = null;
            PrimeUiStick();
            if (target == PadTextCode && submit) SubmitRoomCode();
            else if (target == PadTextCode) { editingCode = false; selectCode = codeInput.Length == CodeLength; }
        }

        string CurrentPadKey()
        {
            if (padKeyRows == null || padKeyRows.Length == 0) return "";
            int r = Mathf.Clamp(padKeyRow, 0, padKeyRows.Length - 1);
            int c = Mathf.Clamp(padKeyCol, 0, padKeyRows[r].Length - 1);
            return padKeyRows[r][c];
        }

        void ActivatePadKey(string key)
        {
            if (padTextTarget < 0 || string.IsNullOrEmpty(key)) return;
            if (key == PadKeyDone) { ClosePadKeyboard(true); return; }
            if (key == PadKeyLayout)
            {
                padLayout = (padLayout + 1) % 3;
                padKeyRows = NicknameLayout(padLayout);
                padKeyRow = padKeyCol = 0;
                KartAudio.PlayUiClick();
                return;
            }
            if (key == PadKeyClear) SetPadTextValue("");
            else if (key == PadKeyBack)
            {
                string v = PadTextValue;
                if (v.Length == 0) { }
                else if (padTextTarget == PadTextNickname && HangulBackspace(v, out string shortened)) SetPadTextValue(shortened);
                else SetPadTextValue(v.Substring(0, v.Length - 1));
            }
            else if (key.Length == 1)
            {
                if (padTextTarget == PadTextNickname && IsHangulJamo(key[0])) { if (!ComposeHangulJamo(key[0])) return; }
                else
                {
                    if (PadTextValue.Length >= PadTextMax) { KartAudio.PlayUiClick(); return; }
                    SetPadTextValue(PadTextValue + key);
                }
            }
            else return;
            if (padTextTarget == PadTextCode) Status = "";
            KartAudio.PlayUiClick();
        }

        // Hangul jamo composition for the nickname pad (append-at-end editing):
        // initial+medial compose a syllable, a following initial becomes its
        // final, and a medial after a final steals that final as the next
        // initial (가게 typed ㄱㅏㄱㅔ). Compound finals are not on the pad,
        // so they never compose here. Returns false when the 16-char cap
        // blocks the press (the click already played).
        bool ComposeHangulJamo(char jamo)
        {
            bool TrySet(string next)
            {
                if (next.Length > PadTextMax) { KartAudio.PlayUiClick(); return false; }
                SetPadTextValue(next);
                return true;
            }
            string v = PadTextValue;
            int medial = HangulMedials.IndexOf(jamo), initial = HangulInitials.IndexOf(jamo);
            if (v.Length == 0) return TrySet(jamo.ToString());
            char last = v[v.Length - 1];
            string head = v.Substring(0, v.Length - 1);
            if (IsHangulSyllable(last))
            {
                int code = last - 0xAC00, init = code / 588, med = (code % 588) / 28, jong = code % 28;
                if (medial >= 0)
                {
                    int stolen = JongToInitial(jong);
                    if (stolen < 0) return TrySet(v + jamo);
                    char first = (char)(0xAC00 + (init * 21 + med) * 28);
                    char second = (char)(0xAC00 + (stolen * 21 + medial) * 28);
                    return TrySet(head + first + second);
                }
                int newJong = InitialToJong(initial);
                if (jong == 0 && newJong > 0) return TrySet(head + (char)(last + newJong));
                return TrySet(v + jamo);
            }
            if (medial >= 0 && HangulInitials.IndexOf(last) >= 0)
                return TrySet(head + (char)(0xAC00 + (HangulInitials.IndexOf(last) * 21 + medial) * 28));
            return TrySet(v + jamo);
        }

        // Nickname-pad backspace peels one jamo step off a composed syllable
        // (final, then medial back to the initial jamo, then the char itself).
        static bool HangulBackspace(string v, out string shortened)
        {
            shortened = v;
            if (v.Length == 0 || !IsHangulSyllable(v[v.Length - 1])) return false;
            char last = v[v.Length - 1];
            int code = last - 0xAC00, init = code / 588, jong = code % 28;
            string head = v.Substring(0, v.Length - 1);
            if (jong > 0) shortened = head + (char)(last - jong);
            else shortened = head + HangulInitials[init];   // every syllable has a medial (index 0 is ㅏ), so peel to the initial jamo
            return true;
        }

        string PadKeyLabel(string key) =>
            key == PadKeyBack ? GameLoc.T("지우기", "削除")
            : key == PadKeyClear ? GameLoc.T("전부", "全消去")
            : key == PadKeyDone ? GameLoc.T("완료", "完了")
            : key == PadKeyLayout ? (padLayout == 0 ? "한글" : padLayout == 1 ? "かな" : "ABC")
            : key == " " ? "SPC" : key;

        void DrawJoinCode(Rect row, bool idle)
        {
            Rect box = new Rect(row.x, row.y, row.width - 280, row.height);
            Event e = Event.current;
            if (idle && e.type == EventType.MouseDown)
            {
                editingCode = box.Contains(e.mousePosition);
                if (editingCode)
                {
                    menuFocus = MenuFocusCode;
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
                    codeInput = selectCode || k != KeyCode.Backspace || codeInput.Length == 0 ? "" : codeInput.Substring(0, codeInput.Length - 1);
                    selectCode = false;
                    Status = "";
                }
                else if (k >= KeyCode.A && k <= KeyCode.Z || k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9 || k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)
                {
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
            GameUi.Text(box, empty ? GameLoc.T("참가 코드 6자리", "参加コード6桁") : codeInput + caret, empty ? 16 : 24, empty ? GameUi.Muted : GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (idle && menuFocus == MenuFocusCode) GameUi.Outline(box, GameUi.SunDeep, 2.5f, 10f);
            if (GameUi.Button(new Rect(box.xMax + 8, row.y, 106, row.height), GameLoc.T("붙여넣기", "貼り付け"), GameUi.Card, GameUi.Ink, 16)) PasteRoomCode();
            if (GameUi.ButtonEx(new Rect(row.xMax - 158, row.y, 158, row.height), GameLoc.T("코드로 참가", "コードで参加"), GameUi.Ink, Color.white, 17, true, 14f, focused: idle && menuFocus == MenuFocusCodeJoin)) SubmitRoomCode();
        }

        void DrawPadKeyboard()
        {
            if (padTextTarget < 0 || padKeyRows == null || padKeyRows.Length == 0) return;
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GUI.enabled = true;   // the pad's own keys are the only live controls while it is open (menu controls were disabled above)
            var r = Panel(800, 160 + padKeyRows.Length * 36);
            var cIn = GameUi.CardContentRect(r, 8f);
            string title = padTextTarget == PadTextNickname ? GameLoc.T("닉네임 입력", "ニックネーム入力")
                : padTextTarget == PadTextCode ? GameLoc.T("참가 코드 입력", "参加コード入力")
                : GameLoc.T("호스트 IP 입력", "ホストIP入力");
            GameUi.Text(new Rect(cIn.x, cIn.y, cIn.width, 26f), title, 20, GameUi.Ink, true, TextAnchor.MiddleCenter);
            string value = PadTextValue;
            GameUi.Text(new Rect(cIn.x, cIn.y + 28f, cIn.width, 28f),
                value.Length == 0 ? GameLoc.T("빈 칸", "空欄") : value, 22,
                value.Length == 0 ? GameUi.Muted : GameUi.Ink, true, TextAnchor.MiddleCenter);
            int cols = 1;
            foreach (var row in padKeyRows) cols = Mathf.Max(cols, row.Length);
            const float cellH = 30f, gap = 6f;
            float cellW = (cIn.width - (cols - 1) * gap) / cols;
            float y = cIn.y + 60f;
            for (int ri = 0; ri < padKeyRows.Length; ri++)
            {
                bool actionRow = ri == padKeyRows.Length - 1;
                float w = actionRow ? (cIn.width - (padKeyRows[ri].Length - 1) * gap) / padKeyRows[ri].Length : cellW;
                for (int ci = 0; ci < padKeyRows[ri].Length; ci++)
                {
                    string key = padKeyRows[ri][ci];
                    bool focused = ri == padKeyRow && ci == padKeyCol;
                    if (GameUi.ButtonEx(new Rect(cIn.x + ci * (w + gap), y, w, cellH), PadKeyLabel(key),
                        focused ? GameUi.Sun : GameUi.Card, GameUi.Ink, 16, true, 10f, focused: focused))
                        ActivatePadKey(key);
                }
                y += cellH + gap;
            }
            GameUi.Text(new Rect(cIn.x, y + 2f, cIn.width, 20f),
                GameLoc.T("스틱·방향키: 이동 · A/Enter: 선택 · B/Esc: 닫기", "スティック·方向キー: 移動 · A/Enter: 選択 · B/Esc: 閉じる"),
                13, GameUi.Muted, true, TextAnchor.MiddleCenter);
        }

        float resultsShownAt = -99f;
        ResultsPodium resultsPodium;
        Texture2D resultsScenery;

        void DestroyPodium()
        {
            if (resultsPodium) { Destroy(resultsPodium.gameObject); resultsPodium = null; }
        }

        void BuildPodium()
        {
            DestroyPodium();
            if (standings == null || standings.Count == 0) return;
            var top = new List<(int driver, int vehicle, int paint, string name)>();
            for (int i = 0; i < Mathf.Min(3, standings.Count); i++)
            {
                int slot = standings[i].slot;
                if (slot < 0 || slot >= slots.Length) { Debug.LogWarning($"[Online] ignoring podium entry with out-of-range slot {slot}"); continue; }
                var s = slots[slot];
                top.Add((s.driver, s.vehicle, s.paint, s.name));
            }
            resultsPodium = ResultsPodium.Create(catalog, racerPrefab, top);
            if (!resultsScenery) resultsScenery = Resources.Load<Texture2D>("Scenery/" + CourseId);
        }

        void DrawOnlineMenu()
        {
            GameUi.DrawBackdrop(UiW, UiH);
            GameUi.DrawCatenaryBunting(new Vector2(24f, -4f), new Vector2(460f, -6f), 26f, 10, 18f, Time.unscaledTime, 0.90f);
            GameUi.DrawCatenaryBunting(new Vector2(UiW - 460f, -6f), new Vector2(UiW - 24f, -4f), 26f, 10, 18f, Time.unscaledTime + 1.1f, 0.90f);
            var r = Panel(690, 566);
            var cIn = GameUi.CardContentRect(r, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 196f, r.y - 20f, 392f, 58f), GameLoc.T("★  온라인 레이스  ★", "★  オンラインレース  ★"), 22);
            float x = cIn.x, w = cIn.width, y = cIn.y + 18f;
            var curCourse = CourseCatalog.Find(CourseId);

            // Player Identity + Selected Course Strip
            var idRow = new Rect(x, y, w, 46f);
            GameUi.Fill(idRow, GameUi.SunSoft, 14f);
            GameUi.Outline(idRow, GameUi.CardBorder, 1.4f, 14f);
            GameUi.DrawDriverPortrait(new Rect(idRow.x + 8f, idRow.center.y - 18f, 36f, 36f), GameSession.Driver, GameUi.Cocoa, false);
            GameUi.Text(new Rect(idRow.x + 52f, idRow.y + 4f, 250f, 20f), $"{KartRoster.DriverNames[GameSession.Driver]} · {KartRoster.VehicleNames[GameSession.Vehicle]}", 14, GameUi.Ink, true);
            GameUi.BodyText(new Rect(idRow.x + 52f, idRow.y + 23f, 250f, 18f), GameLoc.T("내 카트 세팅 (차고에서 변경)", "マイカート設定（ガレージで変更）"), 11, GameUi.Muted, true);
            if (curCourse != null) GameUi.Chip(new Rect(idRow.xMax - 190f, idRow.center.y - 14f, 180f, 28f), curCourse.DisplayName, GameUi.MintSoft, GameUi.Ink, 12);

            bool padOpen = padTextTarget >= 0;
            bool idle = State == Phase.Menu && !padOpen;   // the pad keyboard is modal: while it is open the menu controls behind it must stay disabled, or IMGUI gives the click's hot control to the first enabled button under the pointer (drawn earlier) instead of the pad key drawn on top
            GUI.enabled = idle;

            // Nickname row
            float yn = y + 58f;
            GameUi.Text(new Rect(x + 4f, yn, 68f, 38f), GameLoc.T("닉네임", "ニックネーム"), 15, GameUi.Ink, true);
            var nameR = new Rect(x + 76f, yn, w - 76f, 38f);
            string typed = Field(nameR, playerName, 16);
            if (idle && menuFocus == MenuFocusNickname) GameUi.Outline(nameR, GameUi.SunDeep, 3f, 10f);
            if (typed != playerName) { playerName = typed; PlayerPrefs.SetString("kart.name", playerName); PlayerPrefs.Save(); }   // flush now: a forced quit loses unsaved prefs (normal exit persists them)

            // Card 1: Internet Multiplayer (Relay Join Code) with IconGlobe!
            var netCard = new Rect(x, yn + 50f, w, 152f);
            GameUi.Fill(netCard, GameUi.Card, 16f);
            GameUi.Outline(netCard, GameUi.CardBorder, 1.5f, 16f);
            if (GameUi.IconGlobe) GUI.DrawTexture(new Rect(netCard.x + 14f, netCard.y + 10f, 30f, 30f), GameUi.IconGlobe, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(netCard.x + 50f, netCard.y + 12f, netCard.width - 64f, 26f), GameLoc.T("인터넷 멀티플레이  ·  코드만 입력하면 방장 코스로 참가합니다", "インターネット対戦  ·  コード入力でホストのコースに参加"), 15, GameUi.Ink, true);
            if (GameUi.ButtonEx(new Rect(netCard.x + 14f, netCard.y + 46f, netCard.width - 28f, 44f), GameLoc.T("새 온라인 방 만들기   ›", "新しいオンラインルームを作成   ›"), GameUi.Sun, GameUi.Ink, 18, true, 22f, focused: idle && menuFocus == MenuFocusHostOnline)) { KartAudio.PlayUiStart(); HostOnline(); }
            float rowW = netCard.width - 28f;
            DrawJoinCode(new Rect(netCard.x + 14f, netCard.y + 100f, rowW, 40f), idle);

            // Card 2: Local Wi-Fi (LAN) with IconPhone!
            var lanCard = new Rect(x, netCard.yMax + 12f, w, 98f);
            GameUi.Fill(lanCard, GameUi.Card, 16f);
            GameUi.Outline(lanCard, GameUi.CardBorder, 1.5f, 16f);
            if (GameUi.IconPhone) GUI.DrawTexture(new Rect(lanCard.x + 14f, lanCard.y + 10f, 28f, 28f), GameUi.IconPhone, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(lanCard.x + 48f, lanCard.y + 11f, lanCard.width - 62f, 24f), GameLoc.T($"같은 와이파이 LAN   ·   내 IP: {Course03PhonePad.LanAddress()}", $"同じWi-Fi LAN   ·   自分のIP: {Course03PhonePad.LanAddress()}"), 14, GameUi.Ink, true);
            if (GameUi.ButtonEx(new Rect(lanCard.x + 14f, lanCard.y + 46f, 162f, 40f), GameLoc.T("LAN 방 열기", "LANルーム作成"), GameUi.MintSoft, GameUi.Ink, 14, true, 18f, focused: idle && menuFocus == MenuFocusLanHost)) { KartAudio.PlayUiClick(); HostLan(); }
            var ipR = new Rect(lanCard.x + 184f, lanCard.y + 46f, rowW - 332f, 40f);
            ipInput = Field(ipR, ipInput, 32);   // room for a pasted host:port (JoinLan parses the port)
            if (idle && menuFocus == MenuFocusIp) GameUi.Outline(ipR, GameUi.SunDeep, 3f, 10f);
            if (string.IsNullOrEmpty(ipInput)) GameUi.BodyText(new Rect(ipR.x + 12f, ipR.y, ipR.width - 20f, ipR.height), GameLoc.T("호스트 IP 입력 (예: 192.168.0.10)", "ホストIPを入力 (例: 192.168.0.10)"), 13, GameUi.WithAlpha(GameUi.Muted, 0.72f));
            if (GameUi.ButtonEx(new Rect(lanCard.x + 14f + rowW - 140f, lanCard.y + 46f, 140f, 40f), GameLoc.T("IP로 참가", "IPで参加"), GameUi.Cream, GameUi.Ink, 14, true, 18f, focused: idle && menuFocus == MenuFocusIpJoin)) { KartAudio.PlayUiClick(); JoinLan(ipInput); }
            GUI.enabled = !padOpen;   // stays off for the back button too while the modal pad is open; DrawPadKeyboard re-enables for its own keys

            if (!string.IsNullOrEmpty(Status) && idle)
            {
                var stR = new Rect(x, lanCard.yMax + 10f, w, 38f);
                GameUi.Fill(stR, new Color(1f, .92f, .90f), 12f);
                GameUi.Outline(stR, GameUi.Coral, 1.4f, 12f);
                GameUi.Text(new Rect(stR.x + 14f, stR.y, stR.width - 28f, stR.height), Status, 13, new Color(.75f, .24f, .20f), true);
            }
            if (GameUi.ButtonEx(new Rect(x, cIn.yMax - 44f, 180f, 44f), GameLoc.T("‹  메인 메뉴", "‹  メインメニュー"), GameUi.Cream, GameUi.Ink, 15, true, 22f, focused: idle && menuFocus == MenuFocusBack)) { KartAudio.PlayUiBack(); QuitToMenu(); }

            DrawPadKeyboard();

            // Dedicated Animated Storybook Connecting / Matchmaking Overlay!
            if (State == Phase.Connecting || Flag("-kart-online-connect")) DrawConnectingOverlay();
        }

        void DrawConnectingOverlay()
        {
            float now = Time.unscaledTime;
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            var r = new Rect((UiW - 440f) * 0.5f, (UiH - 290f) * 0.5f, 440f, 290f);
            GameUi.CardBox(r, null, 28f, null, 8f);
            var cIn = GameUi.CardContentRect(r, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 148f, r.y - 18f, 296f, 54f), GameLoc.T("네트워크 연결 중", "ネットワーク接続中"), 20);

            Vector2 center = new Vector2(cIn.center.x, cIn.y + 72f);
            GameUi.DrawRotatingSunburst(center, 66f, GameUi.WithAlpha(GameUi.Sun, 0.65f), 28f);
            float hop = Mathf.Abs(Mathf.Sin(now * 6.5f)) * 7f;
            if (GameUi.IconGlobe)
                GameUi.DrawRotated(GameUi.IconGlobe, new Rect(center.x - 36f, center.y - 36f - hop, 72f, 72f), Mathf.Sin(now * 3.5f) * 10f);
            GameUi.DrawDriverPortrait(new Rect(center.x + 14f, center.y + 2f - hop * 0.6f, 36f, 36f), GameSession.Driver, GameUi.SunDeep, true);

            string dots = new string('.', 1 + (Mathf.FloorToInt(now * 3f) % 3));
            string msg = string.IsNullOrEmpty(Status) ? GameLoc.T($"온라인 방에 연결하는 중{dots}", $"オンラインルームに接続中{dots}") : Status;
            GameUi.Text(new Rect(cIn.x, cIn.y + 132f, cIn.width, 28f), msg, 15, GameUi.Ink, true, TextAnchor.MiddleCenter);

            // Animated pastel wave dots
            for (int d = 0; d < 5; d++)
            {
                float wave = Mathf.Sin(now * 6f - d * 0.65f) * 4f;
                GameUi.Fill(new Rect(cIn.center.x - 40f + d * 18f, cIn.y + 168f + wave, 10f, 10f), GameUi.BuntingPalette[d % GameUi.BuntingPalette.Length], 5f);
            }

            if (GameUi.ButtonEx(new Rect(cIn.center.x - 84f, cIn.yMax - 40f, 168f, 40f), GameLoc.T("연결 취소", "接続キャンセル"), GameUi.Cream, GameUi.Ink, 14, true, 20f, focused: true))
            { KartAudio.PlayUiBack(); Leave(); }
        }

        void DrawPause()
        {
            var r = Panel(500, LocalPause ? 654 : 606, GameUi.Scrim);
            var pIn = GameUi.CardContentRect(r, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 156f, r.y - 18f, 312f, 56f), GameLoc.T("일시정지", "ポーズ"), 22);
            float x = pIn.x, w = pIn.width, by = pIn.y + 22f;
            if (!LocalPause) { GameUi.BodyText(new Rect(x, by - 4f, w, 20f), GameLoc.T("온라인 레이스는 멈추지 않습니다", "オンラインレースは止まりません"), 13, GameUi.Muted, true, TextAnchor.MiddleCenter); by += 22f; }
            if (GameUi.ButtonEx(new Rect(x, by, w, 46f), GameLoc.T("계속하기   (Esc)", "続ける   (Esc)"), GameUi.Sun, GameUi.Ink, 18, true, 23f, focused: pauseFocus == 0)) SetPaused(false);
            by += 54f;
            if (LocalPause) { if (GameUi.ButtonEx(new Rect(x, by, w, 42f), GameLoc.T("처음부터 다시", "最初からやり直す"), GameUi.MintSoft, GameUi.Ink, 16, true, 21f, focused: pauseFocus == 1)) { KartAudio.PlayUiStart(); Restart(); } by += 50f; }
            if (GameUi.ButtonEx(new Rect(x, by, w, 42f), GameLoc.T("메인 메뉴로 나가기", "メインメニューへ戻る"), GameUi.Cream, GameUi.Ink, 16, true, 21f, focused: LocalPause ? pauseFocus == 2 : pauseFocus == 1)) { KartAudio.PlayUiBack(); QuitToMenu(); }
            by += 52f;
            GameUi.Fill(new Rect(x, by - 4f, w, 1.6f), GameUi.WithAlpha(GameUi.Cocoa, .30f));
            if (GameUi.IconSound) GUI.DrawTexture(new Rect(x, by + 2f, 24f, 24f), GameUi.IconSound, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(x + 30f, by + 3f, w - 30f, 22f), GameLoc.T("사운드 · 화면 설정", "サウンド・言語・画面設定"), 14, GameUi.Ink, true);
            int pauseButtons = LocalPause ? 3 : 2;
            if (pauseFocus >= pauseButtons) KartAudioUi.SetInlineFocus(pauseFocus - pauseButtons);
            KartAudioUi.DrawSliders(x, by + 32f, w, 32f, true);
        }

        void DrawResults()
        {
            if (resultsShownAt < 0f) resultsShownAt = Time.unscaledTime;
            float age = Time.unscaledTime - resultsShownAt;
            float pop = age < 0.34f ? UiEase.OutBack(age / 0.34f) : 1f;

            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);

            // Waiting spectator (localSlot < 0): no personal rank, headline or confetti.
            int mySlot = localSlot;
            int myRank = localSlot >= 0 ? standings.FindIndex(e => e.Item1 == mySlot) + 1 : 0;
            if (newRecord || mode == GameMode.TimeAttack || (myRank > 0 && myRank <= 3))
            {
                Color[] confCols = { GameUi.Sun, GameUi.Mint, GameUi.Berry, GameUi.SkyTop, GameUi.Lavender };
                for (int i = 0; i < 36; i++)
                {
                    float u = Mathf.Repeat(age * (0.20f + (i % 4) * 0.05f) + i * 0.137f, 1f);
                    float cx = Mathf.Repeat(i * 197.3f + Mathf.Sin(age * 2.2f + i) * 34f, UiW);
                    float cy = -20f + u * (UiH + 40f);
                    float cw = 9f + (i % 3) * 3f, ch = 5f + ((i + 1) % 3) * 3f;
                    GameUi.Fill(new Rect(cx, cy, cw, ch), GameUi.WithAlpha(confCols[i % confCols.Length], 0.88f * Mathf.Sin(u * Mathf.PI)), 2.5f);
                }
            }

            bool hasPodium = resultsPodium && resultsPodium.HasPicture && standings.Count > 0;
            float baseW = 880f, baseH = hasPodium ? 712f : 624f;
            float pw = baseW * Mathf.Lerp(0.92f, 1f, pop), ph = baseH * Mathf.Lerp(0.92f, 1f, pop);
            var r = new Rect((UiW - pw) * 0.5f, (UiH - ph) * 0.5f + 4f, pw, ph);
            GameUi.CardBox(r, null, 28f, null, 8f);
            float x = r.x + 32, w = r.width - 64, y = r.y + 20;

            var curCourse = CourseCatalog.Find(CourseId);
            bool myFinished = myRank > 0 && standings[myRank - 1].Item2;
            string headline = mode == GameMode.TimeAttack
                ? GameLoc.T("★  타임 어택 완주!  ★", "★  タイムアタック完走！  ★")
                : myRank == 1 ? GameLoc.T("★  1위 우승!  ★", "★  1位優勝！  ★")
                : myRank > 1 && myFinished ? GameLoc.T($"★  {myRank}위 완주!  ★", $"★  {myRank}位ゴール！  ★")
                : myRank > 1 ? GameLoc.T($"★  {myRank}위 레이스 결과  ★", $"★  {myRank}位レース結果  ★")
                : GameLoc.T("레이스 결과", "レース結果");
            GameUi.DrawRibbon(new Rect(r.center.x - 200f, r.y - 20f, 400f, 58f), headline, 23);
            if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(x, y - 4, 42, 42), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
            if (curCourse != null) GameUi.BodyText(new Rect(x + 48, y + 12, 260, 22), GameLoc.T($"{curCourse.DisplayName}  ·  {laps}바퀴", $"{curCourse.DisplayName}  ·  {laps}周"), 13, GameUi.Muted, true);
            if (newRecord) GameUi.DrawStamp(new Rect(r.xMax - 110f, r.y - 8f, 82f, 82f), GameLoc.T("★\n신기록!", "★\n新記録！"), 12, new Color(1f, .92f, .64f), 9f);

            float ry = y + 44;
            if (hasPodium)
            {
                var podR = new Rect(x, ry, w, 204f);
                resultsPodium.Draw(podR, resultsScenery);
                ry += 212f;
            }

            bool showPoints = standings.Count >= 2 && mode != GameMode.TimeAttack;
            var head = new Rect(x, ry, w, 24f);
            GameUi.Text(new Rect(head.x, ry, 90f, 24f), GameLoc.T("순위", "順位"), 12, GameUi.Muted, true);
            GameUi.Text(new Rect(head.x + 100f, ry, 340f, 24f), GameLoc.T("드라이버", "ドライバー"), 12, GameUi.Muted, true);
            GameUi.Text(new Rect(head.xMax - 350f, ry, 100f, 24f), GameLoc.T("베스트랩", "ベストラップ"), 12, GameUi.Muted, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(head.xMax - 206f, ry, 114f, 24f), GameLoc.T("기록", "記録"), 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            if (showPoints) GameUi.Text(new Rect(head.xMax - 84f, ry, 68f, 24f), GameLoc.T("포인트", "ポイント"), 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            ry += 28f;

            float firstTime = standings.Count > 0 && standings[0].finished ? standings[0].time : 0f;
            float fastestLap = 0f;
            foreach (var fe in standings)
            {
                var fk = slots[fe.Item1].kart;
                if (fk && fk.BestLap > 0f && (fastestLap <= 0f || fk.BestLap < fastestLap)) fastestLap = fk.BestLap;
            }
            int[] rankPoints = { 15, 12, 10, 8 };
            float rowH = hasPodium ? 48f : 54f, rowStep = hasPodium ? 53f : 62f;
            int pos = 1;
            foreach (var e in standings)
            {
                var s = slots[e.Item1];
                bool isMe = e.Item1 == localSlot;
                bool champ = pos == 1 && e.Item2;
                float thisH = rowH + (champ ? 16f : 0f);
                var row = new Rect(x, ry, w, thisH);
                GameUi.Fill(row, champ ? GameUi.Gold : isMe ? GameUi.MintSoft : GameUi.Card, 15f);
                GameUi.Outline(row, champ || isMe ? GameUi.Cocoa : GameUi.CardBorder, champ ? 2.6f : isMe ? 2.2f : 1.3f, 15f);

                Color medal = champ ? GameUi.Cream : pos == 1 ? GameUi.Gold : pos == 2 ? GameUi.Silver : pos == 3 ? GameUi.Bronze : GameUi.LavenderSoft;
                float medalSize = champ ? 44f : 34f;
                var mR = new Rect(row.x + 10, row.y + (thisH - medalSize) * 0.5f, medalSize, medalSize);
                GameUi.Fill(mR, medal, medalSize * 0.5f);
                GameUi.Outline(mR, GameUi.Cocoa, champ ? 2.4f : 1.8f, medalSize * 0.5f);
                GameUi.Text(mR, pos.ToString(), champ ? 22 : 18, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (champ && GameUi.CrownGold)
                    GameUi.DrawRotated(GameUi.CrownGold, new Rect(mR.center.x - 14, mR.y - 8, 28, 20), -8f);

                // Character Face Portrait Medallion on every Results row (champion portrait is larger)!
                float portraitSize = champ ? 52f : 38f;
                float portraitX = champ ? row.x + 62 : row.x + 52;
                GameUi.DrawDriverPortrait(new Rect(portraitX, row.center.y - portraitSize * 0.5f, portraitSize, portraitSize), s.driver, champ ? GameUi.Cocoa : KartRoster.SlotColors[e.Item1 % 4], false);
                float nameX = champ ? row.x + 122 : row.x + 100;
                GameUi.Text(new Rect(nameX, row.y + (champ ? 7f : 4f), champ ? 330f : 340f, 22), s.name + (isMe ? GameLoc.T("  (나)", "  (自分)") : ""), champ ? 19 : 15, GameUi.Ink, true);
                GameUi.BodyText(new Rect(nameX, row.y + (champ ? 33f : 25f), champ ? 330f : 340f, 18), KartLabel(s), 12, champ ? GameUi.Ink : GameUi.Muted, true);

                float rowBest = s.kart ? s.kart.BestLap : 0f;
                bool isFastest = fastestLap > 0f && rowBest > 0f && Mathf.Abs(rowBest - fastestLap) < 0.001f;
                GameUi.Text(new Rect(row.xMax - 350, row.y, 100, thisH), (isFastest ? "★ " : "") + GameUi.Time(rowBest), champ ? 16 : 14, isFastest ? GameUi.Ink : GameUi.Muted, isFastest, TextAnchor.MiddleCenter);
                if (showPoints)
                    GameUi.Text(new Rect(row.xMax - 84, row.y, 68, thisH), rankPoints[Mathf.Clamp(pos - 1, 0, rankPoints.Length - 1)].ToString(), champ ? 19 : 16, e.Item2 ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleRight);

                if (e.Item2)
                {
                    if (champ && GameUi.TrophyGold)
                        GUI.DrawTexture(new Rect(row.xMax - 238, row.center.y - 22, 44, 44), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
                    GameUi.Text(new Rect(row.xMax - 206, row.y + (champ ? 6f : 4f), 114, 24), GameUi.Time(e.Item3), champ ? 21 : 18, GameUi.Ink, true, TextAnchor.MiddleRight);
                    string gapTxt = champ ? GameLoc.T("★ 우승", "★ 優勝") : firstTime > 0f ? $"+{Mathf.Max(0f, e.Item3 - firstTime):0.00}{GameLoc.T("초", "秒")}" : "";
                    GameUi.Text(new Rect(row.xMax - 206, row.y + (champ ? 36f : 26f), 114, 18), gapTxt, champ ? 13 : 11, champ ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleRight);
                }
                else GameUi.Text(new Rect(row.xMax - 206, row.y, 114, thisH), GameLoc.T("완주 못함", "リタイア"), 15, GameUi.Muted, true, TextAnchor.MiddleRight);

                ry += rowStep + (champ ? 16f : 0f); pos++;
            }

            var mine = localSlot >= 0 ? slots[localSlot].kart : null;
            if (mine)
            {
                var hi = new Rect(x, ry + 2, w, 56);
                GameUi.Fill(hi, GameUi.SunSoft, 14f);
                GameUi.Outline(hi, GameUi.WithAlpha(GameUi.Cocoa, .65f), 1.5f, 14f);
                float best = GameSession.BestRace(CourseId, laps), bestLap = GameSession.BestLap(CourseId);
                GameUi.Text(new Rect(hi.x + 16, hi.y + 5, hi.width - 32, 22),
                    GameLoc.T($"최고 랩 {GameUi.Time(mine.BestLap)}   ·   미니 부스트 {mine.MiniBoostCount}회   ·   아이템 {mine.ItemsUsed}회   ·   충돌 {mine.Bumps}회", $"ベストラップ {GameUi.Time(mine.BestLap)}   ·   ミニブースト {mine.MiniBoostCount}回   ·   アイテム {mine.ItemsUsed}回   ·   衝突 {mine.Bumps}回"), 13, GameUi.Ink, true);
                GameUi.BodyText(new Rect(hi.x + 16, hi.y + 29, hi.width - 32, 20),
                    GameLoc.T($"{laps}바퀴 최고 기록 {GameUi.Time(best)}   ·   코스 최고 랩 {GameUi.Time(bestLap)}   ·   코스 챌린지 {mine.RouteRewards}회", $"{laps}周ベスト記録 {GameUi.Time(best)}   ·   コースベストラップ {GameUi.Time(bestLap)}   ·   コースチャレンジ {mine.RouteRewards}回"), 12, GameUi.Muted, true);
            }

            if (mode == GameMode.Solo || mode == GameMode.TimeAttack)
            {
                float bw = (w - 24f) / 3f;
                if (GameUi.ButtonEx(new Rect(x, r.yMax - 68, bw, 48), GameLoc.T("다시 달리기", "もう一度走る"), GameUi.Mint, GameUi.Ink, 17, true, 24f, focused: resultsFocus == 0)) { resultsShownAt = -99f; KartAudio.PlayUiStart(); Restart(); }
                if (GameUi.ButtonEx(new Rect(x + bw + 12f, r.yMax - 68, bw, 48), GameLoc.T("다음 코스   ›", "次のコース   ›"), GameUi.Sun, GameUi.Ink, 18, true, 24f, focused: resultsFocus == 1)) { resultsShownAt = -99f; KartAudio.PlayUiStart(); NextCourseRace(); }
                if (GameUi.ButtonEx(new Rect(x + (bw + 12f) * 2f, r.yMax - 68, bw, 48), GameLoc.T("메뉴로", "メニューへ"), GameUi.Cream, GameUi.Ink, 16, true, 24f, focused: resultsFocus == 2)) { resultsShownAt = -99f; KartAudio.PlayUiBack(); QuitToMenu(); }
            }
            else if (mode == GameMode.Local)
            {
                if (GameUi.ButtonEx(new Rect(x, r.yMax - 68, w - 208, 48), GameLoc.T("다시 달리기", "もう一度走る"), GameUi.Sun, GameUi.Ink, 18, true, 24f, focused: resultsFocus == 0)) { resultsShownAt = -99f; KartAudio.PlayUiStart(); Restart(); }
                if (GameUi.ButtonEx(new Rect(r.xMax - 226, r.yMax - 68, 196, 48), GameLoc.T("메뉴로", "メニューへ"), GameUi.Cream, GameUi.Ink, 16, true, 24f, focused: resultsFocus == 1)) { resultsShownAt = -99f; KartAudio.PlayUiBack(); QuitToMenu(); }
            }
            else
            {
                if (IsHost) { if (GameUi.ButtonEx(new Rect(x, r.yMax - 68, w - 208, 48), GameLoc.T("대기방으로 (한 판 더)", "待機室へ (もう1戦)"), GameUi.Sun, GameUi.Ink, 18, true, 24f, focused: resultsFocus == 0)) { resultsShownAt = -99f; KartAudio.PlayUiClick(); BackToLobby(); } }
                else GameUi.Text(new Rect(x, r.yMax - 68, w - 208, 48), GameLoc.T("호스트를 기다리는 중...", "ホストを待機中..."), 16, GameUi.Muted, true);
                if (GameUi.ButtonEx(new Rect(r.xMax - 226, r.yMax - 68, 196, 48), GameLoc.T("나가기", "退出"), GameUi.Cream, GameUi.Ink, 16, true, 24f, focused: IsHost ? resultsFocus == 1 : resultsFocus == 0)) { resultsShownAt = -99f; KartAudio.PlayUiBack(); Leave(); }
            }
        }

        void DrawFourthView()
        {
            GUI.matrix = Matrix4x4.identity;
            var r = new Rect(Screen.width / 2f, Screen.height / 2f, Screen.width / 2f, Screen.height / 2f);
            GameUi.Fill(r, GameUi.Cream);
            GameUi.Outline(r, GameUi.Cocoa, 3f, 0f);
            float s = Mathf.Max(.7f, r.height / 360f);
            GameUi.DrawCatenaryBunting(new Vector2(r.x, r.y + 2f * s), new Vector2(r.xMax, r.y + 2f * s), 16f * s, 10, 14f * s, Time.unscaledTime, 0.85f);
            GameUi.Text(new Rect(r.x + 28 * s, r.y + 22 * s, r.width, 38 * s), GameLoc.T($"★  실시간 순위   ·   {laps}바퀴", $"★  リアルタイム順位   ·   {laps}周"), (int)(22 * s), GameUi.Ink, true);
            int pos = 1;
            foreach (var e in standings)
            {
                float ry = r.y + (76 + (pos - 1) * 58) * s;
                bool isHuman = slots[e.Item1].kart && slots[e.Item1].kart.humanInput;
                var row = new Rect(r.x + 26 * s, ry, r.width - 52 * s, 48 * s);
                GameUi.Fill(row, isHuman ? GameUi.MintSoft : GameUi.Card, 14 * s);
                GameUi.Outline(row, GameUi.Cocoa, 1.8f * s, 14 * s);
                Color medal = pos == 1 ? GameUi.Gold : pos == 2 ? GameUi.Silver : pos == 3 ? GameUi.Bronze : GameUi.LavenderSoft;
                var mR = new Rect(row.x + 8 * s, row.y + 8 * s, 32 * s, 32 * s);
                GameUi.Fill(mR, medal, 16 * s);
                GameUi.Outline(mR, GameUi.Cocoa, 1.4f * s, 16 * s);
                GameUi.Text(mR, pos.ToString(), (int)(18 * s), GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.DrawDriverPortrait(new Rect(row.x + 48 * s, row.y + 6 * s, 36 * s, 36 * s), slots[e.Item1].driver, KartRoster.SlotColors[e.Item1 % 4], false);
                GameUi.Text(new Rect(row.x + 92 * s, row.y, row.width - 106 * s, 48 * s), slots[e.Item1].name + (e.Item2 ? GameLoc.T("  · 완주", "  · ゴール") : ""), (int)(16 * s), GameUi.Ink, true);
                pos++;
            }
        }

        // Sleek Arcade Character-Portrait Standings Ladder (compact footprint preserves wide right-horizon sightline!)
        void DrawStandings(float scale)
        {
            if (extraCameras.Count == 2) { DrawFourthView(); return; }
            if (standings.Count == 0 || extraCameras.Count > 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float right = Screen.width / scale, cardW = 224f, rowStep = 31f, x = right - cardW - 14f, y = 14f;
            var cardR = new Rect(x, y, cardW, 28f + standings.Count * rowStep);
            var prevC = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.90f);
            GameUi.CardBox(cardR, null, 18f, null, 4f);
            GUI.color = Color.white;
            var sIn = GameUi.CardContentRect(cardR, 0f);
            int pos = 1;
            foreach (var e in standings)
            {
                float ry = sIn.y + (pos - 1) * rowStep;
                bool isMe = e.Item1 == localSlot;
                if (isMe)
                {
                    GameUi.Fill(new Rect(sIn.x, ry, sIn.width, 28f), GameUi.MintSoft, 11f);
                    GameUi.Outline(new Rect(sIn.x, ry, sIn.width, 28f), GameUi.Cocoa, 1.4f, 11f);
                }
                Color medal = pos == 1 ? GameUi.Gold : pos == 2 ? GameUi.Silver : pos == 3 ? GameUi.Bronze : GameUi.Card;
                var mR = new Rect(sIn.x + 4f, ry + 4f, 20f, 20f);
                GameUi.Fill(mR, medal, 10f);
                GameUi.Outline(mR, GameUi.Cocoa, 1.3f, 10f);
                GameUi.Text(mR, pos.ToString(), 12, GameUi.Ink, true, TextAnchor.MiddleCenter);

                // Tight Face-Cropped Character Portrait Avatar!
                GameUi.DrawDriverPortrait(new Rect(sIn.x + 29f, ry + 1.5f, 25f, 25f), slots[e.Item1].driver, KartRoster.SlotColors[e.Item1 % 4], false);
                string disp = slots[e.Item1].name;
                if (disp.EndsWith(" (CPU)")) disp = disp.Substring(0, disp.Length - 6);
                GameUi.Text(new Rect(sIn.x + 59f, ry, sIn.width - 82f, 28f), disp + (e.Item2 ? GameLoc.T(" · 완주", " · ゴール") : ""), 13, GameUi.Ink, isMe);
                if (pos == 1 && GameUi.CrownGold)
                    GUI.DrawTexture(new Rect(sIn.xMax - 23f, ry + 4f, 20f, 18f), GameUi.CrownGold, ScaleMode.ScaleToFit, true);
                pos++;
            }
            GUI.color = prevC;
            GUI.matrix = Matrix4x4.identity;
        }
    }
}
