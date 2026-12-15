using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Courses
{
    // Phone controllers over the local Wi-Fi. The game itself serves the controller page
    // (StreamingAssets/course03-controller) and accepts WebSocket connections on the same port, so a phone only
    // needs to scan the QR code. The server speaks HTTPS/WSS with a self-signed certificate shipped as
    // StreamingAssets/course03-controller/phonepad-cert.pfx: a plain-HTTP page is not a secure context, so phone
    // browsers refuse to deliver tilt (deviceorientation) values to it. Without a certificate it serves plain HTTP.
    // Each phone takes the lowest free slot (P1-P4); a phone that stops sending for
    // 1.5 s frees its slot, and the game falls back to the other input for that slot.
    //
    // Protocol (JSON text frames, phone -> game, 30 Hz):
    //   {"type":"hello", "role":"controller"}                 -> {"type":"welcome","slot":1,"course":"course03"}
    //   {"type":"input", "steer":-1..1, "throttle":-1..1, "drift":bool, "item":bool, "lookback":bool, "reset":bool, "seq":n}
    //   "accel"/"brake" booleans are accepted instead of "throttle", and 0/1 instead of booleans.
    //   Jump-trick gestures ride along: "shk" shake id, "shkG" its peak so far (G, gravity removed), "shkX"/"shkY" the
    //   direction it started in (screen axes), "flick" swipe-up count, "flickX" the last swipe's sideways lean.
    //   {"type":"emote", "key":0..5}   waiting-room interaction key (see OnlineRace.Lobby.cs), queued per slot
    // Game -> phone, about 5 Hz: {"type":"state","slot":1,"item":"dash","itemReady":true,"drift":0..3,"boost":bool,"trick":n}
    //   ("trick" counts the tricks landed in a jump's window; the phone buzzes when it goes up)
    // or, while the game's waiting room is open, {"type":"lobby","slot":1,"seat":1,"driver":0..3 or -1,"cool":seconds}
    public class Course03PhonePad : MonoBehaviour
    {
        public int port = 8780;
        public string webFolder = "course03-controller";
        public bool useTls = true;

        const string CertPassword = "course03pad";
        X509Certificate2 certificate;
        bool tlsActive;
        public const int MaxSlots = 4;
        public const float Timeout = 1.5f;

        public string Address { get; private set; }
        public bool LoopbackOnly { get; private set; }   // no usable LAN IPv4: Address/Qr point at 127.0.0.1, unreachable from a phone — lobby warns instead of showing it as normal
        public int ActivePort { get; private set; }
        public string Error { get; private set; }
        public bool PortBusy { get; private set; }   // every candidate port was taken: lobby shows a short localized notice instead of the raw Error text
        public Texture2D Qr { get; private set; }
        public bool Running => listener != null;

        class Slot
        {
            public KartSlotInput input;
            public long lastSeenTicks;
            public bool taken;
            public int itemPresses;
            public bool driftTap;
            public bool itemHeld;
            public int resetPresses;
            public bool resetHeld;
            public int helpPresses;
            public bool helpHeld;
            // Jump-trick gestures: the phone's shake id with its peak (G) and start direction, and its swipe-up count.
            public int shakeId, shakeTaken, flicks, flicksPending;
            public bool flicksSeen;
            public float shakePeak, flickX;
            public Vector2 shakeDir;
            public string pulse;
            public int pulsePriority;
            public long pulseAt;
            public string state = "";
            public string seatId = "";   // reconnect identity: s<slot>-<random>, echoed in welcome and stored by the phone
            public int messages;
            public readonly Queue<int> emotes = new Queue<int>();
        }

        readonly Slot[] slots = new Slot[MaxSlots + 1];
        readonly object gate = new object();
        TcpListener listener;
        Thread acceptThread;
        string root;
        string advertisedHost;
        volatile bool stopping;
        float nextRetryAt, nextAddrCheckAt;
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        void Awake()
        {
            for (int i = 1; i <= MaxSlots; i++) slots[i] = new Slot();
            root = Path.Combine(Application.streamingAssetsPath, webFolder);
        }

        void OnEnable() => StartServer();
        void OnDisable() => StopServer();

        public void StartServer()
        {
            if (listener != null) return;
            try
            {
                PortBusy = false;
                stopping = false;
                tlsActive = useTls && LoadCertificate();
                // Another copy of the game (or anything else) may already hold the port: try the next nine.
                for (int p = port; p < port + 10 && listener == null; p++)
                {
                    try { listener = new TcpListener(IPAddress.Any, p); listener.Start(); ActivePort = p; }
                    catch (SocketException) { listener = null; }
                }
                if (listener == null) { PortBusy = true; throw new Exception(GameLoc.T($"포트 {port}~{port + 9} 사용 중", $"ポート {port}〜{port + 9} 使用中")); }
                acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "course03 phone pad" };
                acceptThread.Start();
                advertisedHost = null;   // a restart may change the port/TLS posture: always re-advertise
                RefreshAddress();
                Error = null;
                Debug.Log($"Phone controller server listening at {Address} (TLS {(tlsActive ? "on" : "off")})");
            }
            catch (Exception e)
            {
                Error = e.Message; listener = null;
                nextRetryAt = Time.unscaledTime + 4f;
                Debug.LogWarning("Phone controller server unavailable: " + e.Message);
            }
        }

        void Update()
        {
            // A failed start (e.g. every candidate port taken by another copy) retries on its
            // own, so freeing a port brings the phone server back without restarting the game.
            if (listener == null && !stopping && Time.unscaledTime >= nextRetryAt) StartServer();
            // The PC's LAN address can change while the lobby is open (Wi-Fi/cable switch):
            // re-advertise Address/Qr so a freshly scanned QR reaches this server.
            else if (listener != null && !stopping && Time.unscaledTime >= nextAddrCheckAt) { nextAddrCheckAt = Time.unscaledTime + 2f; RefreshAddress(); }
        }

        void RefreshAddress()
        {
            string host = LanAddress();
            LoopbackOnly = host == "127.0.0.1";
            if (listener == null || host == advertisedHost) return;
            advertisedHost = host;
            Address = $"{(tlsActive ? "https" : "http")}://{host}:{ActivePort}/";
            if (Qr) Destroy(Qr);
            Qr = Course03Qr.Texture(Address, 6);
        }

        public void StopServer()
        {
            stopping = true;
            try { listener?.Stop(); } catch { }
            listener = null;
        }

        // Self-signed server certificate for TLS: a shipped one (StreamingAssets/phonepad-cert.pfx),
        // a previously generated one (persistentDataPath), or a fresh one generated now and kept.
        bool LoadCertificate()
        {
            // The shipped certificate comes first: Unity's Mono runtime cannot create certificates itself.
            if (TryLoadCertificate(Path.Combine(root, "phonepad-cert.pfx"))) return true;
            if (TryLoadCertificate(Path.Combine(Application.streamingAssetsPath, "phonepad-cert.pfx"))) return true;
            string kept = Path.Combine(Application.persistentDataPath, "phonepad-cert.pfx");
            if (TryLoadCertificate(kept)) return true;
            try
            {
                certificate = GenerateCertificate(kept);
                return certificate != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Phone controller TLS certificate unavailable, serving plain HTTP: " + e.Message);
                return false;
            }
        }

        bool TryLoadCertificate(string path)
        {
            try
            {
                if (!File.Exists(path)) return false;
                certificate = new X509Certificate2(path, CertPassword, X509KeyStorageFlags.Exportable);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Phone controller certificate could not be loaded (" + path + "): " + e.Message);
                return false;
            }
        }

        X509Certificate2 GenerateCertificate(string savePath)
        {
            using (var rsa = RSA.Create(2048))
            {
                var request = new CertificateRequest("CN=course03 phonepad", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                var san = new SubjectAlternativeNameBuilder();
                san.AddDnsName("localhost");
                san.AddIpAddress(IPAddress.Loopback);
                if (IPAddress.TryParse(LanAddress(), out var lan)) san.AddIpAddress(lan);
                request.CertificateExtensions.Add(san.Build());
                request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
                request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
                var eku = new X509EnhancedKeyUsageExtension();
                eku.EnhancedKeyUsages.Add(new Oid("1.3.6.1.5.5.7.3.1"));   // server authentication
                request.CertificateExtensions.Add(eku);
                var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(5));
                var pfx = made.Export(X509ContentType.Pfx, CertPassword);   // re-import so the key is usable by SslStream
                try { File.WriteAllBytes(savePath, pfx); } catch { }
                return new X509Certificate2(pfx, CertPassword, X509KeyStorageFlags.Exportable);
            }
        }

        // Latest input of a slot that a phone is driving right now.
        public bool TryGetInput(int slot, out KartSlotInput input)
        {
            lock (gate)
            {
                var s = slots[slot];
                input = s.input;
                return s.taken && Seconds(s.lastSeenTicks) < Timeout;
            }
        }

        // A piano tap or trick can start and end between frames on slower PCs.
        public bool ReadDrivingFrame(int slot, out KartSlotInput input, out bool driftEdge, out bool itemEdge)
        {
            // Snapshot the levels and the edges together. The socket thread
            // may receive both a press and its release before Update runs.
            lock (gate)
            {
                var s = slots[slot];
                bool live = s.taken && Seconds(s.lastSeenTicks) < Timeout;
                input = live ? s.input : default;
                if (live && s.resetPresses > 0) input.reset = true;
                driftEdge = live && s.driftTap;
                itemEdge = live && s.itemPresses > 0;
                s.driftTap = false;
                s.itemPresses = 0;
                s.resetPresses = 0;
                return live;
            }
        }

        public bool ConsumeDriftTap(int slot)
        {
            lock (gate) { bool tap = slots[slot].driftTap; slots[slot].driftTap = false; return tap; }
        }

        // Reset taps since the last call (a sub-frame tap is latched on its rising edge, like item presses).
        public bool ConsumeResetTap(int slot)
        {
            lock (gate) { bool tap = slots[slot].resetPresses > 0; slots[slot].resetPresses = 0; return tap; }
        }

        // Item presses since the last call (taps shorter than a frame are not lost).
        public int ConsumeItemPresses(int slot)
        {
            lock (gate) { int n = slots[slot].itemPresses; slots[slot].itemPresses = 0; return n; }
        }

        // Help-sheet taps since the last call (the controller page's "?" button, rising edges like item presses).
        public int ConsumeHelpPresses(int slot)
        {
            lock (gate) { int n = slots[slot].helpPresses; slots[slot].helpPresses = 0; return n; }
        }

        public void SetState(int slot, string item, bool itemReady, int driftTier, bool boost, string reserve = "", int charges = 0)
        {
            string json = $"{{\"type\":\"state\",\"slot\":{slot},\"item\":\"{item}\",\"itemReady\":{(itemReady ? "true" : "false")},\"drift\":{driftTier},\"boost\":{(boost ? "true" : "false")},\"reserve\":\"{reserve}\",\"charges\":{charges}}}";
            lock (gate) slots[slot].state = json;
        }

        // A jump-trick gesture from the phone, each one once: a shake whose peak reaches `shakeThreshold` G (direction it
        // was thrown in, screen axes: +x right, +y up) or a swipe up (+y, leaning by its sideways part).
        // Shake ids are compared for change, not size, so a phone that reloads and starts counting again still works.
        public bool TakeTrickGesture(int slot, float shakeThreshold, out Vector2 direction)
        {
            lock (gate)
            {
                var s = slots[slot];
                if (s.flicksPending > 0)
                {
                    s.flicksPending = 0;
                    direction = new Vector2(s.flickX, 1f);
                    return true;
                }
                if (s.shakeId != s.shakeTaken && s.shakePeak >= shakeThreshold)
                {
                    s.shakeTaken = s.shakeId;
                    direction = s.shakeDir;
                    return true;
                }
                direction = default;
                return false;
            }
        }

        // A single pending pulse per player. A landing wins over a trail
        // marker on the same frame. Do not replay stale events on reconnect.
        public void Pulse(int slot, int ms, bool echo, int priority)
        {
            if (ms <= 0) return;
            lock (gate)
            {
                var s = slots[slot];
                if (!s.taken || Seconds(s.lastSeenTicks) > Timeout) return;
                if (s.pulse != null && s.pulsePriority > priority && Seconds(s.pulseAt) < .12) return;
                s.pulseAt = clock.ElapsedTicks;
                s.pulsePriority = priority;
                s.pulse = $"{{\"type\":\"pulse\",\"ms\":{Math.Min(ms, 75)},\"echo\":{(echo ? "true" : "false")}}}";
            }
        }

        public void ClearPulse(int slot)
        {
            lock (gate) slots[slot].pulse = null;
        }

        string TakePulse(int slot)
        {
            lock (gate)
            {
                var s = slots[slot];
                string pulse = s.pulse;
                s.pulse = null;
                return pulse != null && Seconds(s.pulseAt) < .12 ? pulse : null;
            }
        }

        // Any other state message for the phone, already JSON (the waiting room's lobby state).
        public void SetRawState(int slot, string json) { lock (gate) slots[slot].state = json; }

        // Waiting-room interaction keys pressed on the phone, oldest first.
        public bool TryTakeEmote(int slot, out int key)
        {
            lock (gate)
            {
                var q = slots[slot].emotes;
                key = q.Count > 0 ? q.Dequeue() : -1;
                return key >= 0;
            }
        }

        public int ConnectedCount
        {
            get { lock (gate) { int n = 0; for (int i = 1; i <= MaxSlots; i++) if (slots[i].taken && Seconds(slots[i].lastSeenTicks) < Timeout) n++; return n; } }
        }

        public int Messages(int slot) { lock (gate) return slots[slot].messages; }

        static double Seconds(long ticks) => (clock.ElapsedTicks - ticks) / (double)System.Diagnostics.Stopwatch.Frequency;

        void AcceptLoop()
        {
            while (!stopping)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch { break; }
                var t = new Thread(() => Serve(client)) { IsBackground = true };
                t.Start();
            }
        }

        void Serve(TcpClient client)
        {
            int slot = 0;
            Slot connection = null;
            try
            {
                client.NoDelay = true;
                Stream stream = client.GetStream();
                if (tlsActive)
                {
                    // A phone that opened the plain http:// address gets sent to https:// instead of a dead socket.
                    var lead = new byte[1]; client.Client.ReceiveTimeout = 4000;
                    if (client.Client.Receive(lead, 0, 1, SocketFlags.Peek) == 1 && lead[0] != 0x16)
                    {
                        string plain = ReadHeaders(stream);
                        var host = plain == null ? null : Regex.Match(plain, @"(?im)^Host:\s*(\S+)").Groups[1].Value;
                        var path = plain == null ? "/" : plain.Split(' ').Length > 1 ? plain.Split(' ')[1] : "/";
                        var redirect = Encoding.ASCII.GetBytes($"HTTP/1.1 301 Moved Permanently\r\nLocation: https://{(string.IsNullOrEmpty(host) ? LanAddress() + ":" + ActivePort : host)}{path}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        stream.Write(redirect, 0, redirect.Length);
                        return;
                    }
                }
                stream.ReadTimeout = 4000;
                if (tlsActive)
                {
                    var ssl = new SslStream(stream, false);
                    ssl.AuthenticateAsServer(certificate, false, SslProtocols.Tls12 | SslProtocols.Tls11, false);
                    ssl.ReadTimeout = 4000; ssl.WriteTimeout = 4000;
                    stream = ssl;
                }
                string request = ReadHeaders(stream);
                if (request == null) return;
                string[] lines = request.Split(new[] { "\r\n" }, StringSplitOptions.None);
                string[] first = lines[0].Split(' ');
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++)
                {
                    int c = lines[i].IndexOf(':');
                    if (c > 0) headers[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim();
                }
                if (headers.TryGetValue("Upgrade", out var up) && up.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string seatToken = null;
                    if (first.Length > 1)
                    {
                        int q = first[1].IndexOf('?');
                        if (q >= 0) foreach (var pair in first[1].Substring(q + 1).Split('&'))
                        {
                            var kv = pair.Split(new[] { '=' }, 2);
                            if (kv.Length == 2 && kv[0] == "seat") seatToken = Uri.UnescapeDataString(kv[1]);
                        }
                    }
                    slot = Claim(out connection, seatToken);
                    if (slot == 0)
                    {
                        // Browsers discard a 503 body on a failed WebSocket upgrade (the page never
                        // navigates), so the old full-slot HTML page was unreachable. Complete the
                        // handshake and deliver the same localized notice as a WebSocket message
                        // the controller page shows, with its retry link (seat token kept, so a
                        // freed slot is claimed without rescanning the QR code).
                        string retry = seatToken != null ? "/?seat=" + Uri.EscapeDataString(seatToken) : "/";
                        string msg = "{\"type\":\"full\",\"title\":\"" + JsonEsc(KartUnity.Game.GameLoc.T("자리가 가득 찼습니다", "席が満席です"))
                            + "\",\"body\":\"" + JsonEsc(KartUnity.Game.GameLoc.T("네 대의 컨트롤러가 모두 연결 중입니다. 쓰지 않는 폰의 연결을 끊고 다시 시도해 주세요.", "コントローラーが4台すべて接続中です。使用していないスマホの接続を切ってから再試行してください。"))
                            + "\",\"retryLabel\":\"" + JsonEsc(KartUnity.Game.GameLoc.T("다시 시도", "再試行"))
                            + "\",\"retry\":\"" + JsonEsc(retry) + "\"}";
                        try
                        {
                            Handshake(stream, headers["Sec-WebSocket-Key"]);
                            SendText(stream, msg);
                            SendFrame(stream, 8, new byte[] { 0x03, 0xF5 });   // 1013 try again later
                            stream.Flush();
                        }
                        catch { }
                        return;
                    }
                    headers.TryGetValue("User-Agent", out var agent);
                    Debug.Log($"[Phone] P{slot} connected from {client.Client.RemoteEndPoint} ({agent})");
                    Handshake(stream, headers["Sec-WebSocket-Key"]);
                    SocketLoop(stream, slot, connection);
                }
                else ServeFile(stream, first.Length > 1 ? first[1] : "/");
            }
            catch (AuthenticationException e) { Debug.Log("[Phone] TLS handshake refused (certificate not accepted on the phone yet?): " + e.Message); }
            catch (Exception) { }
            finally
            {
                if (slot != 0)
                {
                    lock (gate)
                    {
                        if (slots[slot] == connection) slots[slot] = new Slot { seatId = connection.seatId };
                    }
                    Debug.Log($"[Phone] P{slot} disconnected");
                }
                try { client.Close(); } catch { }
            }
        }

        int Claim(out Slot connection, string seatToken = null)
        {
            connection = null;
            if (!ValidSeatToken(seatToken)) seatToken = null;
            lock (gate)
            {
                int preferred = 0;
                if (seatToken != null)
                {
                    for (int i = 1; i <= MaxSlots; i++) if (slots[i].seatId == seatToken) { preferred = i; break; }
                    // After a server restart the stored ids are gone; the token's s<slot> prefix still names the seat.
                    if (preferred == 0 && int.TryParse(seatToken.Substring(1, seatToken.IndexOf('-') - 1), out int parsed) && parsed >= 1 && parsed <= MaxSlots) preferred = parsed;
                    if (preferred != 0)
                    {
                        var held = slots[preferred];
                        bool mine = held.seatId == seatToken;
                        bool free = !held.taken || Seconds(held.lastSeenTicks) >= Timeout;
                        // A recorded seatId is restored only to its full-token holder: a
                        // prefix-forged token (s3-x) must not pre-empt a disconnected owner's
                        // seat and overwrite their identity. The empty-record case (server
                        // restart, stored ids gone) still honours the s<slot> prefix above.
                        if (mine || (free && string.IsNullOrEmpty(held.seatId)))
                        {
                            slots[preferred] = connection = new Slot { taken = true, lastSeenTicks = clock.ElapsedTicks, seatId = seatToken };
                            return preferred;
                        }
                    }
                }
                for (int i = 1; i <= MaxSlots; i++)
                {
                    var s = slots[i];
                    if (s.taken && Seconds(s.lastSeenTicks) < Timeout) continue;
                    if (!string.IsNullOrEmpty(s.seatId) && s.seatId != seatToken) continue;   // a recorded seat is reserved for its owner, never the lowest free slot for anyone else
                    slots[i] = connection = new Slot { taken = true, lastSeenTicks = clock.ElapsedTicks, seatId = MintSeat(i) };
                    return i;
                }
            }
            return 0;
        }

        static string MintSeat(int slot) => "s" + slot + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        static bool ValidSeatToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token[0] != 's' || token.IndexOf('-') < 2) return false;
            foreach (char c in token) if (!(char.IsLetterOrDigit(c) || c == '-')) return false;
            return true;
        }

        static string ReadHeaders(Stream stream)
        {
            var buffer = new List<byte>(1024);
            int b;
            while ((b = stream.ReadByte()) >= 0)
            {
                buffer.Add((byte)b);
                int n = buffer.Count;
                if (n >= 4 && buffer[n - 4] == '\r' && buffer[n - 3] == '\n' && buffer[n - 2] == '\r' && buffer[n - 1] == '\n') return Encoding.ASCII.GetString(buffer.ToArray(), 0, n - 4);
                if (n > 16384) return null;
            }
            return null;
        }

        static void Handshake(Stream stream, string key)
        {
            string accept;
            using (var sha = SHA1.Create()) accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var reply = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            stream.Write(reply, 0, reply.Length);
        }

        void SocketLoop(Stream stream, int slot, Slot connection)
        {
            stream.ReadTimeout = (int)(Timeout * 1000) + 500;
            long lastState = 0;
            var message = new List<byte>();
            while (!stopping)
            {
                int b0 = stream.ReadByte(), b1 = stream.ReadByte();
                if (b0 < 0 || b1 < 0) return;
                int opcode = b0 & 0x0F; bool fin = (b0 & 0x80) != 0, masked = (b1 & 0x80) != 0;
                long length = b1 & 0x7F;
                if (length == 126) { var l2 = ReadExact(stream, 2); length = (l2[0] << 8) | l2[1]; }
                else if (length == 127) { var l8 = ReadExact(stream, 8); length = 0; for (int i = 0; i < 8; i++) length = (length << 8) | l8[i]; }
                if (length > 65536) return;
                byte[] mask = masked ? ReadExact(stream, 4) : null;
                byte[] payload = ReadExact(stream, (int)length);
                if (masked) for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
                if (opcode == 8) { SendFrame(stream, 8, payload.Length >= 2 ? new[] { payload[0], payload[1] } : new byte[0]); return; }   // echo the close code
                if (opcode == 9) { SendFrame(stream, 10, payload); continue; }
                if (opcode == 10) continue;
                // Cap the reassembled message too: the per-frame cap above does not stop a client
                // streaming FIN-less fragments until the host runs out of memory.
                if (message.Count + payload.Length > 65536) return;
                message.AddRange(payload);
                if (!fin) continue;
                string text = Encoding.UTF8.GetString(message.ToArray()); message.Clear();
                // A timed-out socket can still be unwinding after another
                // phone has claimed its slot. Never route that socket's input
                // or a queued buzz to the replacement.
                string reply, pulse, state;
                lock (gate)
                {
                    if (slots[slot] != connection) return;
                    reply = Handle(slot, text);
                    pulse = TakePulse(slot);
                    state = connection.state;
                }
                if (reply != null) SendText(stream, reply);
                if (pulse != null) SendText(stream, pulse);
                if (Seconds(lastState) > .2)
                {
                    if (!string.IsNullOrEmpty(state)) SendText(stream, state);
                    lastState = clock.ElapsedTicks;
                }
            }
        }

        static byte[] ReadExact(Stream stream, int count)
        {
            var data = new byte[count]; int read = 0;
            while (read < count)
            {
                int n = stream.Read(data, read, count - read);
                if (n <= 0) throw new IOException("closed");
                read += n;
            }
            return data;
        }

        static readonly Regex Pair = new Regex("\"(\\w+)\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\"|true|false|null|-?[0-9.]+(?:[eE][-+]?[0-9]+)?)", RegexOptions.Compiled);

        // Public for the acceptance test; parses one message and updates the slot.
        public string Handle(int slot, string text)
        {
            var f = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Pair.Matches(text)) f[m.Groups[1].Value] = m.Groups[2].Value.Trim('"');
            f.TryGetValue("type", out var type);
            lock (gate)
            {
                var s = slots[slot];
                s.lastSeenTicks = clock.ElapsedTicks; s.messages++;
                if (type == "hello" || type == "join")
                {
                    if (f.TryGetValue("seat", out var presented) && ValidSeatToken(presented) && string.IsNullOrEmpty(s.seatId)) s.seatId = presented;
                    return $"{{\"type\":\"welcome\",\"slot\":{slot},\"course\":\"course03\",\"seat\":\"{s.seatId}\"}}";
                }
                if (type == "emote")
                {
                    if (f.TryGetValue("key", out var k) && s.emotes.Count < 4) s.emotes.Enqueue(Mathf.Clamp(Mathf.RoundToInt(Num(k)), 0, 5));
                    return null;
                }
                if (type != null && type != "input" && type != "controls") return null;
                if (f.TryGetValue("cancel", out var cancel) && Num(cancel) > .5f)
                {
                    s.input = default;
                    s.itemHeld = s.driftTap = s.flicksSeen = s.helpHeld = false;
                    s.resetHeld = false;
                    s.itemPresses = s.flicksPending = s.resetPresses = s.helpPresses = 0;
                    s.shakeTaken = s.shakeId;
                    s.shakePeak = 0;
                    s.pulse = null;
                    return null;
                }
                var input = s.input;
                if (f.TryGetValue("steer", out var v)) input.steer = Mathf.Clamp(Num(v), -1f, 1f);
                if (f.TryGetValue("digital", out v)) input.digitalSteer = Num(v) > .5f;
                if (f.ContainsKey("accel") || f.ContainsKey("brake"))
                    input.Pedals(f.TryGetValue("accel", out v) ? Mathf.Clamp01(Num(v)) : 0,
                        f.TryGetValue("brake", out v) ? Mathf.Clamp01(Num(v)) : 0);
                else if (f.TryGetValue("throttle", out v))
                {
                    input.stopOnly = false;
                    input.throttle = Mathf.Clamp(Num(v), -1f, 1f);
                }
                if (f.TryGetValue("drift", out v))
                {
                    bool held = Num(v) > .5f;
                    if (held && !input.drift) s.driftTap = true;
                    input.drift = held;
                }
                if (f.TryGetValue("lookback", out v) || f.TryGetValue("lookBack", out v) || f.TryGetValue("look_back", out v)) input.lookback = Num(v) > .5f;
                if (f.TryGetValue("reset", out v))
                {
                    bool heldReset = Num(v) > .5f;
                    if (heldReset && !s.resetHeld) s.resetPresses++;
                    s.resetHeld = heldReset;
                    input.reset = heldReset;
                }
                if (f.TryGetValue("shk", out v))
                {
                    int id = Mathf.RoundToInt(Num(v));
                    if (id != s.shakeId) { s.shakeId = id; s.shakePeak = 0f; }
                    if (f.TryGetValue("shkG", out v)) s.shakePeak = Mathf.Max(s.shakePeak, Num(v));
                    if (f.TryGetValue("shkX", out v)) s.shakeDir.x = Mathf.Clamp(Num(v), -1f, 1f);
                    if (f.TryGetValue("shkY", out v)) s.shakeDir.y = Mathf.Clamp(Num(v), -1f, 1f);
                }
                if (f.TryGetValue("flick", out v))
                {
                    // Only a rise counts. The first count heard from a phone, or a drop (the page reloaded), is a new baseline.
                    int n = Mathf.RoundToInt(Num(v));
                    if (s.flicksSeen && n > s.flicks)
                    {
                        s.flicksPending += n - s.flicks;
                        if (f.TryGetValue("flickX", out var fx)) s.flickX = Mathf.Clamp(Num(fx), -1f, 1f);
                    }
                    s.flicks = n; s.flicksSeen = true;
                }
                if (f.TryGetValue("item", out v))
                {
                    bool held = Num(v) > .5f;
                    if (held && !s.itemHeld) s.itemPresses++;
                    s.itemHeld = held; input.item = held;
                }
                if (f.TryGetValue("help", out v))
                {
                    bool heldHelp = Num(v) > .5f;
                    if (heldHelp && !s.helpHeld) s.helpPresses++;
                    s.helpHeld = heldHelp;
                }
                s.input = input;
            }
            return null;
        }

        static string JsonEsc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        static float Num(string v)
        {
            if (v == "true") return 1f;
            if (v == "false" || v == "null") return 0f;
            return float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) ? x : 0f;
        }

        static void SendText(Stream stream, string text) => SendFrame(stream, 1, Encoding.UTF8.GetBytes(text));

        static void SendFrame(Stream stream, int opcode, byte[] payload)
        {
            var frame = new List<byte> { (byte)(0x80 | opcode) };
            if (payload.Length < 126) frame.Add((byte)payload.Length);
            else { frame.Add(126); frame.Add((byte)(payload.Length >> 8)); frame.Add((byte)payload.Length); }
            frame.AddRange(payload);
            var bytes = frame.ToArray();
            stream.Write(bytes, 0, bytes.Length);
        }

        void ServeFile(Stream stream, string target)
        {
            string path = Uri.UnescapeDataString(target.Split('?')[0]);
            if (path == "/" || path == "") path = "/index.html";
            if (path.Contains("..") || !Regex.IsMatch(path, "^/[A-Za-z0-9_./-]+$")) { WriteHttp(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("bad path")); return; }
            // A target like "//abs/path" makes Substring(1) rooted, and Path.Combine(root, rooted)
            // discards root, serving a whitelisted-extension file outside the web folder. Resolve
            // lexically under the root and require the result to stay there before touching disk.
            string rootFull = Path.GetFullPath(root);
            string rel = path.Substring(1).Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrEmpty(rel) || Path.IsPathRooted(rel)) { WriteHttp(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("bad path")); return; }
            string file = Path.GetFullPath(Path.Combine(rootFull, rel));
            string rootPrefix = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString()) ? rootFull : rootFull + Path.DirectorySeparatorChar;
            if (!file.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) { WriteHttp(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("bad path")); return; }
            if (!File.Exists(file)) { WriteHttp(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found")); return; }
            string ext = Path.GetExtension(file).ToLowerInvariant();
            // Only web files leave this folder; the TLS key next to them never does.
            if (Array.IndexOf(new[] { ".html", ".js", ".css", ".png", ".jpg", ".jpeg", ".json", ".svg" }, ext) < 0) { WriteHttp(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found")); return; }
            string type = ext == ".html" ? "text/html; charset=utf-8" : ext == ".js" ? "text/javascript; charset=utf-8" : ext == ".css" ? "text/css; charset=utf-8"
                : ext == ".png" ? "image/png" : ext == ".jpg" || ext == ".jpeg" ? "image/jpeg" : ext == ".json" ? "application/json" : ext == ".svg" ? "image/svg+xml" : "application/octet-stream";
            WriteHttp(stream, "200 OK", type, File.ReadAllBytes(file));
        }

        static void WriteHttp(Stream stream, string status, string type, byte[] body)
        {
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
            stream.Write(head, 0, head.Length); stream.Write(body, 0, body.Length); stream.Flush();
        }

        // The address phones on the same Wi-Fi can reach: the interface the default route uses.
        public static string LanAddress()
        {
            try
            {
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    probe.Connect("10.255.255.255", 9);   // no packet is sent for a UDP connect
                    var ip = ((IPEndPoint)probe.LocalEndPoint).Address;
                    if (!IPAddress.IsLoopback(ip) && !ip.Equals(IPAddress.Any)) return ip.ToString();
                }
            }
            catch { }
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address)) return ua.Address.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
