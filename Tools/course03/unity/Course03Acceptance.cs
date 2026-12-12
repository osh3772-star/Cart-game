using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;

// Play-mode acceptance for course03: lap, road surface, drift, items, look-back, phone controller over TLS.
// Tools/course03/build_course03.ps1 -Acceptance copies this into Assets/Editor, runs it, and removes it again.
[InitializeOnLoad]
public static class Course03Acceptance
{
    static readonly string Work = Path.Combine(Path.GetTempPath(), "course03_build");
    static readonly string Out = Path.Combine(Path.GetTempPath(), "course03_build", "photos");   // in-game photos of the run
    const float WaterLevel = -0.55f;   // stream surface, layout.py WATER_LEVEL
    static Course03Acceptance()
    {
        EditorApplication.playModeStateChanged -= Changed;
        EditorApplication.playModeStateChanged += Changed;
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Course03/Scenes/course03.unity");
        SessionState.SetBool("Course03Verify", true);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Course03Verify", false)) return;
        // One editor update later, not delayCall: another package's failing delayCall would cancel this one too.
        EditorApplication.CallbackFunction once = null;
        once = () => { EditorApplication.update -= once; Check(); };
        EditorApplication.update += once;
    }
    [Serializable] class Results
    {
        public string engine;
        public int nodes, roadHits, obstacleSweepTests, spawns, triggers, lapCount, ticks, boostsTaken, boostPads, leftLineBoosts;
        public float leftLineLapSeconds, length3D, heightGain, maxGradePct, maxLateral, maxLateralOnBridge, maxSurfaceError, maxKartHeightError, lapSeconds, minCameraClearance, bridgeDeckToWater, bridgeRailGap;
        public bool forwardStart, reverseRejected, shortcutRejected;
        public string[] passedCheckpoints;
        public int podRolls, miniBoosts, driftTierReached, honeyHits, shieldBlocks, puddlesDropped, phoneWelcomeSlot, phoneItemPresses, phoneSecondSlot, qrModules, controllerPageBytes;
        public float maxSlideAngle, miniBoostSpeedGain, dashSpeedGain, phoneSteerSeen, phoneThrottleSeen;
        public bool lookbackCameraAhead, lookbackFacingBack, cameraBackBehind, phoneTolerantParse, phoneSlotFreedOnClose, phoneTls, phoneHttpRedirect;
        public int phoneFallbackPort;
    }
    static void Check()
    {
        try
        {
            var route = UnityEngine.Object.FindFirstObjectByType<Course03Track>();
            var kart = UnityEngine.Object.FindFirstObjectByType<Course03Drive>();
            if (route == null || kart == null) throw new Exception("Missing scene references");
            if (kart.wheels.Length != 4 || !kart.steeringWheel || kart.chaseCamera == null || kart.cameraFloor.Length != 3) throw new Exception("Incomplete test kart");
            var res = new Results { engine = Application.unityVersion, nodes = route.Count, minCameraClearance = 100f, spawns = route.transform.Find("Grid").childCount, triggers = route.GetComponentsInChildren<BoxCollider>().Count(c => c.isTrigger) };
            if (res.spawns != 4 || res.triggers != 12) throw new Exception("Grid/checkpoint count");
            Physics.SyncTransforms();
            var road = route.transform.Find("Road").GetComponent<MeshCollider>();
            var ignore = new HashSet<string> { "Road", "Ground", "Verge" };
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < route.Count; i++)
            {
                float s = route.Length * i / route.Count; Vector3 center = route.Point(i);
                low = Mathf.Min(low, center.y); high = Mathf.Max(high, center.y);
                Vector3 next = route.Point(i + 1); res.length3D += Vector3.Distance(center, next);
                float run = new Vector2(next.x - center.x, next.z - center.z).magnitude;
                res.maxGradePct = Mathf.Max(res.maxGradePct, Mathf.Abs(next.y - center.y) / run * 100f);
                Vector3 fwd = route.Forward(s); Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                foreach (float x in new[] { -3.5f, 0f, 3.5f })
                {
                    Vector3 p = center + right * x; p.y = route.SurfaceHeight(s, x);
                    if (!road.Raycast(new Ray(p + Vector3.up * .55f, Vector3.down), out RaycastHit hit, 1.12f)) throw new Exception("Road gap at " + s);
                    res.roadHits++; res.maxSurfaceError = Mathf.Max(res.maxSurfaceError, Mathf.Abs(p.y - hit.point.y));
                    var found = Physics.OverlapBox(hit.point + Vector3.up * .99f, new Vector3(.82f, .78f, 1.04f), Quaternion.LookRotation(fwd), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    foreach (var other in found)
                        if (!ignore.Contains(other.name)) throw new Exception($"Obstacle {other.name} at distance {s} and offset {x}");
                    res.obstacleSweepTests++;
                }
            }
            res.heightGain = high - low;
            if (res.maxSurfaceError > .03f) throw new Exception("Road surface mismatch " + JsonUtility.ToJson(res));
            // Stream bridge: the deck stands clear of the water and the railings stand outside the fenced lane.
            float bridgeS = -1;
            for (int i = 0; i < route.Count && bridgeS < 0; i++) if (route.Fenced(route.Length * i / route.Count) && route.Fenced(route.Length * (i + 20) / route.Count)) bridgeS = route.Length * (i + 21) / route.Count;
            {
                Vector3 deck = route.Sample(bridgeS);
                if (!Physics.Raycast(new Vector3(deck.x, WaterLevel + .02f, deck.z), Vector3.up, out RaycastHit under, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) throw new Exception("No deck above the stream");
                res.bridgeDeckToWater = under.point.y - WaterLevel;
                Vector3 right = Vector3.Cross(Vector3.up, route.Forward(bridgeS)).normalized;
                var bridge = route.transform.Find("Bridge").GetComponent<MeshCollider>();
                Vector3 from = deck + Vector3.up * .56f;
                if (!bridge.Raycast(new Ray(from, right), out RaycastHit rail, 8f)) throw new Exception("No railing");
                res.bridgeRailGap = rail.distance - Course03Drive.FencedLimit;
            }
            kart.ResetRun(); kart.UpdateCamera(1f); Photo(kart.chaseCamera, Out + "/course03-grid.png");
            var checkpoints = new List<string>(); int prev = kart.NextCheckpoint;
            var shots = new Dictionary<string, float> { { "course03-esses.png", 150f }, { "course03-hairpin.png", 318f }, { "course03-bridge.png", bridgeS - 14f } };
            for (int t = 0; t < 14000; t++)
            {
                float look = Mathf.Lerp(4.2f, 8.8f, Mathf.Clamp01(kart.Speed / 20));
                Vector3 delta = route.Sample(kart.Distance + look) - kart.transform.position; delta.y = 0;
                float steer = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(kart.transform.forward, Vector3.up), delta, Vector3.up) / 32f, -1f, 1f);
                float corner = Vector3.Angle(route.Forward(kart.Distance + 3), route.Forward(kart.Distance + 19));
                float target = Mathf.Lerp(17f, 8.5f, Mathf.Clamp01(corner / 61f));
                float throttle = kart.Speed < target ? 1 : 0;
                kart.Drive(throttle, steer, 1f / 60); kart.UpdateCamera(1f);
                if (kart.NextCheckpoint != prev) { if (kart.NextCheckpoint > prev) checkpoints.Add((kart.NextCheckpoint - 1).ToString()); prev = kart.NextCheckpoint; }
                res.forwardStart |= kart.LapStarted; res.maxLateral = Mathf.Max(res.maxLateral, Mathf.Abs(kart.Lateral));
                if (route.Fenced(kart.Distance)) res.maxLateralOnBridge = Mathf.Max(res.maxLateralOnBridge, Mathf.Abs(kart.Lateral));
                res.maxKartHeightError = Mathf.Max(res.maxKartHeightError, Mathf.Abs(kart.transform.position.y - .015f - route.SurfaceHeight(kart.Distance, kart.Lateral)));
                if (kart.FloorBelow(kart.chaseCamera.transform.position, out float floor)) res.minCameraClearance = Mathf.Min(res.minCameraClearance, kart.chaseCamera.transform.position.y - floor);
                foreach (var shot in shots.ToList())
                    if (kart.LapStarted && kart.Distance > shot.Value && kart.Distance < shot.Value + 3) { Photo(kart.chaseCamera, Out + "/" + shot.Key); shots.Remove(shot.Key); }
                if (kart.CompletedLaps >= 1)
                {
                    res.lapCount = kart.CompletedLaps; res.ticks = t + 1; res.lapSeconds = kart.LastLap; res.boostsTaken = kart.BoostCount;
                    Photo(kart.chaseCamera, Out + "/course03-finish.png"); break;
                }
            }
            res.passedCheckpoints = checkpoints.ToArray();
            if (res.lapCount != 1 || checkpoints.Count != 11 || !res.forwardStart || res.maxLateral > 5.35f || shots.Count > 0 || res.minCameraClearance < .5f)
                throw new Exception("Lap failed " + JsonUtility.ToJson(res));
            // Boost pads sit in the left lane: count them along the lap, then drive a lap on the left line.
            int lastPad = -1;
            for (float s = 0; s < route.Length; s += .25f) { int pad = route.BoostPadAt(s, -3.4f); if (pad >= 0 && pad != lastPad) res.boostPads++; lastPad = pad; }
            kart.ResetRun();
            for (int t = 0; t < 14000 && kart.CompletedLaps < 1; t++)
            {
                float look = Mathf.Lerp(4.2f, 8.8f, Mathf.Clamp01(kart.Speed / 20)); float ahead = kart.Distance + look;
                Vector3 aim = route.Sample(ahead) + Vector3.Cross(Vector3.up, route.Forward(ahead)).normalized * -3.4f;
                Vector3 delta = aim - kart.transform.position; delta.y = 0;
                float steer = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(kart.transform.forward, Vector3.up), delta, Vector3.up) / 32f, -1f, 1f);
                float corner = Vector3.Angle(route.Forward(kart.Distance + 3), route.Forward(kart.Distance + 19));
                kart.Drive(kart.Speed < Mathf.Lerp(17f, 8.5f, Mathf.Clamp01(corner / 61f)) ? 1 : 0, steer, 1f / 60);
            }
            res.leftLineBoosts = kart.BoostCount; res.leftLineLapSeconds = kart.LastLap;
            if (res.boostPads != 2 || kart.CompletedLaps != 1 || res.leftLineBoosts != 2) throw new Exception("Boost lap failed " + JsonUtility.ToJson(res));
            res.podRolls = kart.PodRolls;
            if (res.podRolls < 1) throw new Exception("No item pod collected on the left-line lap");
            Controls(route, kart, res);
            Phone(res);
            kart.ResetRun();
            for (int i = 0; i < 100; i++) kart.Drive(-1f, 0, 1f / 60);
            res.reverseRejected = kart.CompletedLaps == 0 && !kart.LapStarted;
            kart.ResetRun();
            // Cross forward, reverse across the line, then cross again without any checkpoints.
            for (int i = 0; i < 90; i++) kart.Drive(1f, 0, 1f / 60);
            for (int i = 0; i < 260; i++) kart.Drive(-1f, 0, 1f / 60);
            for (int i = 0; i < 160; i++) kart.Drive(1f, 0, 1f / 60);
            res.shortcutRejected = kart.LapStarted && kart.CompletedLaps == 0;
            if (!res.reverseRejected || !res.shortcutRejected) throw new Exception("False lap credited");
            File.WriteAllText(Work + "/acceptance.json", JsonUtility.ToJson(res, true));
            Debug.Log("COURSE03_PASS " + JsonUtility.ToJson(res));
            SessionState.SetBool("Course03Verify", false); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); SessionState.SetBool("Course03Verify", false); EditorApplication.Exit(1); }
    }
    static float AutoSteer(Course03Track route, Course03Drive kart)
    {
        float look = Mathf.Lerp(4.2f, 8.8f, Mathf.Clamp01(kart.Speed / 20));
        Vector3 delta = route.Sample(kart.Distance + look) - kart.transform.position; delta.y = 0;
        return Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(kart.transform.forward, Vector3.up), delta, Vector3.up) / 32f, -1f, 1f);
    }

    // Drift, items and look-back on the real kart, driven through its input struct.
    static void Controls(Course03Track route, Course03Drive kart, Results res)
    {
        const float dt = 1f / 60;
        // Drift through T1: hold drift and steer left at the turn-in, release after the second spark tier.
        kart.ResetRun();
        for (int t = 0; t < 1200 && !(kart.LapStarted && kart.Distance >= 62f); t++) kart.Drive(new KartSlotInput { throttle = 1, steer = AutoSteer(route, kart) }, dt);
        bool started = false, shot = false;
        for (int t = 0; t < 600; t++)
        {
            float steer = started ? AutoSteer(route, kart) : -1f;
            kart.Drive(new KartSlotInput { throttle = 1, steer = steer, drift = true }, dt);
            started |= kart.Drifting;
            res.driftTierReached = Mathf.Max(res.driftTierReached, kart.DriftTier);
            res.maxSlideAngle = Mathf.Max(res.maxSlideAngle, Mathf.Abs(kart.SlideAngle));
            if (kart.DriftTier >= 1 && !shot) { shot = true; kart.UpdateCamera(1f); Photo(kart.chaseCamera, Out + "/course03-drift.png"); }
            if (kart.DriftCharge >= 1.7f) break;
        }
        float before = kart.Speed;
        kart.Drive(new KartSlotInput { throttle = 1, steer = 0 }, dt);
        res.miniBoosts = kart.MiniBoostCount; res.miniBoostSpeedGain = kart.Speed - before;
        if (!started || res.driftTierReached < 2 || res.miniBoosts != 1 || !kart.Boosting || res.maxSlideAngle < 15f) throw new Exception("Drift failed " + JsonUtility.ToJson(res));

        // Look back: the camera cuts to the front of the kart and faces backwards, then returns.
        kart.Drive(new KartSlotInput { throttle = 1, lookback = true }, dt); kart.UpdateCamera(.2f);
        Vector3 toCam = kart.chaseCamera.transform.position - kart.transform.position;
        res.lookbackCameraAhead = Vector3.Dot(toCam, kart.transform.forward) > 1f;
        res.lookbackFacingBack = Vector3.Dot(kart.chaseCamera.transform.forward, kart.transform.forward) < -.5f;
        Photo(kart.chaseCamera, Out + "/course03-lookback.png");
        kart.Drive(new KartSlotInput { throttle = 1 }, dt); kart.UpdateCamera(.2f);
        res.cameraBackBehind = Vector3.Dot(kart.chaseCamera.transform.position - kart.transform.position, kart.transform.forward) < -1f;
        if (!res.lookbackCameraAhead || !res.lookbackFacingBack || !res.cameraBackBehind) throw new Exception("Look-back failed " + JsonUtility.ToJson(res));

        // Items on the start straight: Dash, then honey ahead (spin), then a bubble that blocks the next honey.
        kart.ResetRun();
        for (int t = 0; t < 120; t++) kart.Drive(new KartSlotInput { throttle = 1, steer = AutoSteer(route, kart) }, dt);
        kart.GiveItem(Course03Item.Dash); before = kart.Speed;
        kart.Drive(new KartSlotInput { throttle = 1, item = true }, dt); kart.Drive(new KartSlotInput { throttle = 1 }, dt);
        res.dashSpeedGain = kart.Speed - before;
        if (res.dashSpeedGain < 5f || !kart.Boosting || kart.CurrentItem != Course03Item.None) throw new Exception("Dash failed " + JsonUtility.ToJson(res));
        kart.GiveItem(Course03Item.Honey); kart.Drive(new KartSlotInput { throttle = 1, item = true }, dt);
        res.puddlesDropped = kart.items.PuddleCount;
        kart.items.DropHoney(kart.Distance + 14f, kart.Lateral, kart.SimTime - 1f);
        for (int t = 0; t < 90 && kart.HoneyHits == 0; t++) kart.Drive(new KartSlotInput { throttle = 1, steer = AutoSteer(route, kart) }, dt);
        res.honeyHits = kart.HoneyHits;
        if (res.honeyHits != 1 || !kart.Spinning) throw new Exception("Honey failed " + JsonUtility.ToJson(res));
        for (int t = 0; t < 90; t++) kart.Drive(new KartSlotInput { throttle = 1, steer = AutoSteer(route, kart) }, dt);
        kart.GiveItem(Course03Item.Bubble); kart.Drive(new KartSlotInput { throttle = 1, item = true }, dt);
        kart.Drive(new KartSlotInput { throttle = 1 }, dt);
        Physics.SyncTransforms(); kart.UpdateCamera(1f); Photo(kart.chaseCamera, Out + "/course03-bubble.png");
        kart.items.DropHoney(kart.Distance + 12f, kart.Lateral, kart.SimTime - 1f);
        for (int t = 0; t < 120 && kart.ShieldBlocks == 0; t++) kart.Drive(new KartSlotInput { throttle = 1, steer = AutoSteer(route, kart) }, dt);
        res.shieldBlocks = kart.ShieldBlocks;
        if (res.shieldBlocks != 1 || kart.HoneyHits != 1 || kart.ShieldTime > 0f) throw new Exception("Bubble failed " + JsonUtility.ToJson(res));
    }

    // Phone controller: the page and its art over HTTP, then the WebSocket protocol, from a real client.
    // Phone controller: the page and its art, then the WebSocket protocol, from a raw client that accepts the
    // pad's self-signed certificate the way a phone does after "Advanced > Proceed".
    static void Phone(Results res)
    {
        var pad = UnityEngine.Object.FindFirstObjectByType<Course03PhonePad>();
        if (pad == null || !pad.Running) throw new Exception("Phone controller server not running: " + pad?.Error);
        res.qrModules = Course03Qr.Encode(pad.Address).GetLength(0);
        File.WriteAllBytes(Work + "/qr.png", pad.Qr.EncodeToPNG());
        res.phoneTls = pad.Address.StartsWith("https://");
        int port = pad.ActivePort;
        if (res.phoneTls)
        {
            // A phone that types the plain http:// address is redirected to https://.
            string reply = Encoding.ASCII.GetString(Http(port, false, "/index.html", out _));
            res.phoneHttpRedirect = reply.StartsWith("HTTP/1.1 301") && reply.Contains("Location: https://127.0.0.1:" + port + "/index.html");
        }
        // A second server (another copy of the game) moves to the next free port.
        var extra = new GameObject("Second phone pad").AddComponent<Course03PhonePad>();
        res.phoneFallbackPort = extra.ActivePort; UnityEngine.Object.DestroyImmediate(extra.gameObject);

        string page = Encoding.UTF8.GetString(Http(port, res.phoneTls, "/", out int status));
        res.controllerPageBytes = page.Length;
        if (status != 200 || !page.Contains("course03") || !page.Contains("lookback")) throw new Exception("Controller page content " + status);
        foreach (var art in new[] { "wheel.png", "pedal_accel.png", "pedal_brake.png", "btn_drift.png", "btn_item.png", "btn_item_disabled.png", "btn_lookback.png", "btn_reset.png", "btn_left.png", "btn_right.png", "bg_sky.jpg" })
            if (Http(port, res.phoneTls, "/assets/" + art, out status).Length < 1000 || status != 200) throw new Exception("Missing art " + art);
        Http(port, res.phoneTls, "/phonepad-cert.pfx", out status);
        if (status == 200) throw new Exception("The TLS key file is downloadable");

        var phone = new RawSocket(port, res.phoneTls);
        string welcome = phone.Exchange("{\"type\":\"hello\",\"role\":\"controller\"}", true);
        res.phoneWelcomeSlot = welcome.Contains("\"slot\":1") ? 1 : 0;
        phone.Exchange("{\"type\":\"input\",\"steer\":0.5,\"throttle\":1,\"drift\":false,\"item\":true,\"lookback\":false,\"seq\":1}", false);
        phone.Exchange("{\"type\":\"input\",\"steer\":0.5,\"throttle\":1,\"drift\":false,\"item\":false,\"lookback\":false,\"seq\":2}", false);
        WaitFor(() => pad.Messages(1) >= 3);
        pad.TryGetInput(1, out var input); res.phoneSteerSeen = input.steer; res.phoneThrottleSeen = input.throttle;
        res.phoneItemPresses = pad.ConsumeItemPresses(1);
        // Tolerant parsing: accel/brake booleans and 0/1 numbers.
        phone.Exchange("{\"type\":\"input\",\"steer\":-1,\"accel\":0,\"brake\":1,\"drift\":1,\"lookback\":true}", false);
        WaitFor(() => pad.Messages(1) >= 4);
        pad.TryGetInput(1, out input);
        res.phoneTolerantParse = input.steer == -1f && input.throttle == -1f && input.drift && input.lookback;
        var second = new RawSocket(port, res.phoneTls);
        res.phoneSecondSlot = second.Exchange("{\"type\":\"hello\"}", true).Contains("\"slot\":2") ? 2 : 0;
        phone.Close(); second.Close();
        WaitFor(() => !pad.TryGetInput(1, out _) && !pad.TryGetInput(2, out _));
        res.phoneSlotFreedOnClose = !pad.TryGetInput(1, out _);
        if (!res.phoneTls || !res.phoneHttpRedirect || res.phoneFallbackPort != port + 1 || res.phoneWelcomeSlot != 1 || Mathf.Abs(res.phoneSteerSeen - .5f) > 1e-4f || res.phoneThrottleSeen != 1f || res.phoneItemPresses != 1 || !res.phoneTolerantParse || res.phoneSecondSlot != 2 || !res.phoneSlotFreedOnClose)
            throw new Exception("Phone protocol failed " + JsonUtility.ToJson(res));
    }

    static Stream Open(int port, bool tls, out System.Net.Sockets.TcpClient client)
    {
        client = new System.Net.Sockets.TcpClient("127.0.0.1", port);
        Stream stream = client.GetStream(); stream.ReadTimeout = 4000;
        if (!tls) return stream;
        var ssl = new System.Net.Security.SslStream(stream, false, (a, b, c, d) => true);
        ssl.AuthenticateAsClient("127.0.0.1"); ssl.ReadTimeout = 4000;
        return ssl;
    }

    // GET over HTTP or HTTPS. Returns the body (or the raw reply for redirects) and the status code.
    static byte[] Http(int port, bool tls, string path, out int status)
    {
        var stream = Open(port, tls, out var client);
        using (client)
        {
            var req = Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nConnection: close\r\n\r\n");
            stream.Write(req, 0, req.Length);
            var all = new MemoryStream(); var buf = new byte[16384]; int n;
            try { while ((n = stream.Read(buf, 0, buf.Length)) > 0) all.Write(buf, 0, n); } catch (IOException) { }
            var bytes = all.ToArray();
            string head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 64));
            status = head.StartsWith("HTTP/1.1 ") && head.Length >= 12 ? int.Parse(head.Substring(9, 3)) : 0;
            if (status != 200) return bytes;
            int split = 0;
            for (int i = 3; i < bytes.Length; i++) if (bytes[i - 3] == 13 && bytes[i - 2] == 10 && bytes[i - 1] == 13 && bytes[i] == 10) { split = i + 1; break; }
            return bytes.Skip(split).ToArray();
        }
    }

    // A minimal masked WebSocket client, as a browser would speak it.
    class RawSocket
    {
        readonly System.Net.Sockets.TcpClient client; readonly Stream stream;
        public RawSocket(int port, bool tls)
        {
            stream = Open(port, tls, out client);
            var req = Encoding.ASCII.GetBytes($"GET /ws HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n\r\n");
            stream.Write(req, 0, req.Length);
            var head = new List<byte>();
            while (!(head.Count >= 4 && head[head.Count - 1] == 10 && head[head.Count - 2] == 13 && head[head.Count - 3] == 10 && head[head.Count - 4] == 13)) { int b = stream.ReadByte(); if (b < 0) break; head.Add((byte)b); }
            string reply = Encoding.ASCII.GetString(head.ToArray());
            if (!reply.StartsWith("HTTP/1.1 101") || !reply.Contains("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=")) throw new Exception("WebSocket handshake: " + reply);
        }
        public string Exchange(string text, bool expectReply)
        {
            var payload = Encoding.UTF8.GetBytes(text); var mask = new byte[] { 1, 2, 3, 4 };
            var frame = new List<byte> { 0x81 };
            if (payload.Length < 126) frame.Add((byte)(0x80 | payload.Length)); else { frame.Add(0x80 | 126); frame.Add((byte)(payload.Length >> 8)); frame.Add((byte)payload.Length); }
            frame.AddRange(mask);
            for (int i = 0; i < payload.Length; i++) frame.Add((byte)(payload[i] ^ mask[i & 3]));
            stream.Write(frame.ToArray(), 0, frame.Count);
            if (!expectReply) return null;
            int b0 = stream.ReadByte(), len = stream.ReadByte() & 0x7F;
            if (len == 126) len = (stream.ReadByte() << 8) | stream.ReadByte();
            var data = new byte[len]; int read = 0;
            while (read < len) read += stream.Read(data, read, len - read);
            return Encoding.UTF8.GetString(data);
        }
        public void Close()
        {
            try { stream.Write(new byte[] { 0x88, 0x82, 1, 2, 3, 4, 0x03 ^ 1, 0xE8 ^ 2 }, 0, 8); stream.Flush(); } catch { }
            Thread.Sleep(100); client.Close();
        }
    }

    static void WaitFor(Func<bool> condition)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < 4000) Thread.Sleep(20);
    }

    static void Photo(Camera cam, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var target = new RenderTexture(1056, 594, 24) { antiAliasing = 4 };
        var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
        cam.targetTexture = target; cam.Render(); RenderTexture.active = target;
        var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget; RenderTexture.active = prevActive; UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(target);
    }
}
