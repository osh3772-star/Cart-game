using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using KartUnity.Audio;
using KartUnity.Game;
using KartUnity.Garage;

namespace KartUnity.Online
{
    // The waiting room's stage: the four karts of the room side by side, P1 on the left, rendered into a texture that
    // the lobby screen draws (OnlineRace.Lobby.cs). An interaction key is acted out here: the pilot moves (the models
    // have no skeleton, so the whole pilot hops, spins, tilts, squashes, trembles or glides about its own feet), a
    // speech bubble and an effect appear over it, and its voice clip plays on this PC's speakers.
    // One voice at a time: a key pressed while a clip is still playing only moves (the host decides, see HostEmote).
    public class LobbyStage : MonoBehaviour
    {
        public const int Columns = 4;
        public const float Aspect = 1600f / 560f;
        const int StageLayer = 30;                                  // nothing else uses it; only the stage camera draws it
        const float Ortho = 1.78f, Spacing = Ortho * 2f * Aspect / Columns;   // one kart per quarter of the picture
        const float FlashAt = .8f;                                  // the photo key's shutter

        GarageCatalog catalog;
        GameObject fallbackPrefab;
        Camera cam;
        RenderTexture picture;
        AudioSource voice;
        Texture2D shadow;
        GUIStyle measure;
        readonly Seat[] seats = new Seat[Columns];
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        bool visuals;

        public int Played { get; private set; }
        public bool VoiceFree => !voice || !voice.isPlaying;

        class Seat
        {
            public bool shown; public int driver = -1, vehicle = -1, paint = -1;
            public Transform mount, pivot; public GameObject visual; public GarageRig rig; public Vector3 rest; public float height = 1.1f;
            public LobbyEmote emote; public float start = -99f, length; public int seed;
            public bool shutterPlayed;
            public float joinAt = -99f;
            public Vector3 rigRestScale = Vector3.one;
        }

        public static LobbyStage Create(GarageCatalog catalog, GameObject fallbackPrefab)
        {
            var go = new GameObject("Lobby stage");
            var stage = go.AddComponent<LobbyStage>();
            stage.catalog = catalog; stage.fallbackPrefab = fallbackPrefab;
            stage.Build();
            return stage;
        }

        void Build()
        {
            // Headless test peers keep the logic (who pressed what, cooldowns) but draw and play nothing.
            visuals = !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            transform.position = new Vector3(0f, 900f, 0f);
            for (int i = 0; i < Columns; i++)
            {
                var mount = new GameObject("Seat P" + (i + 1)).transform;
                mount.SetParent(transform, false);
                mount.localPosition = new Vector3((i - 1.5f) * Spacing, 0f, 0f);
                mount.localRotation = Quaternion.Euler(0f, 180f - (30f - i * 20f), 0f);   // facing the camera, outer karts turned in
                seats[i] = new Seat { mount = mount };
            }
            if (!visuals) return;
            picture = new RenderTexture(1920, 672, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Lobby stage" };
            cam = new GameObject("Lobby stage camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 3.1f, -9.5f);
            cam.transform.LookAt(transform.position + new Vector3(0f, 1.2f, 0f));
            cam.orthographic = true; cam.orthographicSize = Ortho; cam.nearClipPlane = .1f; cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.allowHDR = false;
            cam.cullingMask = 1 << StageLayer; cam.targetTexture = picture;
            foreach (var other in Camera.allCameras) if (other != cam) other.cullingMask &= ~(1 << StageLayer);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0f; voice.volume = .9f;
            if (!FindAnyObjectByType<AudioListener>()) gameObject.AddComponent<AudioListener>();
            shadow = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 128; x++)
                {
                    float r = new Vector2((x - 63.5f) / 64f, (y - 31.5f) / 32f).magnitude;
                    shadow.SetPixel(x, y, new Color(.02f, .12f, .16f, .28f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, r)))));
                }
            shadow.Apply();
            // Clips are small (under 100 kB each): read them all now so the first press does not hitch.
            for (int d = 0; d < 4; d++)
                for (int k = 0; k < LobbyEmotes.Keys; k++)
                    foreach (var name in LobbyEmotes.Get(d, k).clips) Clip(name);
        }

        void OnDestroy()
        {
            if (picture) picture.Release();
            if (shadow) Destroy(shadow);
            foreach (var c in clips.Values) if (c) Destroy(c);
        }

        // Shown while the waiting room is open; the camera and the karts sleep during the race.
        bool live = true;                               // the camera starts enabled
        public void SetLive(bool live)
        {
            if (this.live == live) return;
            this.live = live;
            if (cam) cam.enabled = live;
            foreach (var s in seats) if (s.visual) s.visual.SetActive(live && s.shown);
            if (!live && voice) voice.Stop();
            if (!live) foreach (var s in seats) s.emote = null;
        }

        public void SetSeat(int i, bool shown, int driver, int vehicle, int paint)
        {
            if (i < 0 || i >= Columns) return;
            var s = seats[i];
            bool wasShown = s.shown;
            s.shown = shown;
            if (!shown) { if (s.visual) s.visual.SetActive(false); s.emote = null; return; }
            if (s.driver != driver || s.vehicle != vehicle || !s.visual)
            {
                if (s.visual) Destroy(s.visual);
                s.driver = driver; s.vehicle = vehicle; s.paint = -1; s.emote = null;
                Spawn(s);
                s.joinAt = Time.unscaledTime;
            }
            else if (!wasShown) s.joinAt = Time.unscaledTime;
            if (s.paint != paint) { s.paint = paint; if (s.rig) s.rig.SetBodyColor(new Color32((byte)(paint >> 16), (byte)(paint >> 8), (byte)paint, 255)); }
            if (s.visual && !s.visual.activeSelf) s.visual.SetActive(true);
        }

        void Spawn(Seat s)
        {
            if (!visuals) return;
            s.rig = catalog ? catalog.Spawn(s.driver, s.vehicle, s.mount) : null;
            s.visual = s.rig ? s.rig.gameObject : fallbackPrefab ? Instantiate(fallbackPrefab, s.mount) : null;
            if (!s.visual) return;
            foreach (var t in s.visual.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StageLayer;
            foreach (var r in s.visual.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The pilot turns about its own feet, so it gets a pivot at the bottom centre of its bounds.
            var pilot = s.rig ? s.rig.pilot : s.visual;
            var parent = s.rig ? s.rig.geometry : s.mount;
            var rs = pilot.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            s.pivot = new GameObject("Pilot pivot").transform;
            s.pivot.SetParent(parent, false);
            s.pivot.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), parent.rotation);
            s.pivot.gameObject.layer = StageLayer;
            pilot.transform.SetParent(s.pivot, true);
            s.rest = s.pivot.localPosition;
            s.height = b.size.y;
            s.rigRestScale = s.visual.transform.localScale;
        }

        // Plays key `key` of character `driver` on column `i`. `variant` picks among the clips (same on every PC).
        public void Play(int i, int driver, int key, bool withVoice, int variant)
        {
            if (i < 0 || i >= Columns) return;
            var s = seats[i];
            var e = LobbyEmotes.Get(driver, key);
            float length = e.seconds;
            if (withVoice && voice && e.clips.Length > 0)
            {
                var clip = Clip(e.clips[variant % e.clips.Length]);
                if (clip)
                {
                    voice.Stop(); voice.clip = clip;
                    voice.volume = KartAudio.VoiceGain * 0.95f;
                    voice.time = Mathf.Clamp(e.clipStart, 0f, Mathf.Max(0f, clip.length - .05f));
                    voice.Play();
                    KartAudio.DuckBgm(Mathf.Min(clip.length - e.clipStart + .2f, 4f), -6.5f);
                    length = Mathf.Max(length, Mathf.Min(clip.length - e.clipStart + .2f, 6f));
                }
            }
            s.emote = e; s.start = Time.unscaledTime; s.length = length; s.seed = variant; s.shutterPlayed = false;
            Played++;
        }

        void LateUpdate()
        {
            if (!visuals || !cam || !cam.enabled) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < Columns; i++)
            {
                var s = seats[i];
                if (!s.shown || !s.pivot) continue;
                float idle = Mathf.Sin(now * 2.4f + i * 1.7f);
                var p = new Pose { scale = Vector3.one };
                if (s.emote != null && now - s.start < s.length)
                {
                    float elapsed = now - s.start;
                    if (s.emote.motion == LobbyMotion.Photo && !s.shutterPlayed && elapsed >= FlashAt)
                    {
                        s.shutterPlayed = true;
                        KartAudio.PlaySfx(KartAudio.Clips?.lobbyShutter, 0.85f, 1f, 0.02f);
                    }
                    p = Evaluate(s.emote.motion, elapsed, s.length);
                }
                else s.emote = s.emote != null && now - s.start < s.length + .4f ? s.emote : null;   // the bubble lingers a moment
                p.pos.y += .012f * idle; p.scale.y *= 1f + .01f * Mathf.Sin(now * 2.4f + i * 1.7f + 1f);
                s.pivot.localPosition = s.rest + p.pos;
                s.pivot.localRotation = Quaternion.Euler(p.euler);
                s.pivot.localScale = p.scale;
                if (s.visual)
                {
                    float jAge = now - s.joinAt;
                    float jScale = (jAge >= 0f && jAge < 0.34f) ? Mathf.Lerp(0.68f, 1f, UiEase.OutBack(jAge / 0.34f)) : 1f;
                    s.visual.transform.localScale = s.rigRestScale * jScale;
                }
                if (s.rig) s.rig.Tick(0f, Mathf.Sin(now * 1.1f + i * 1.5f) * 0.25f, Time.unscaledDeltaTime);
            }
        }

        // ------------------------------------------------------------------ motions
        struct Pose { public Vector3 pos, euler, scale; }

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static float Env(float t, float T) => Mathf.Clamp01(t / .15f) * Mathf.Clamp01((T - t) / .25f);

        // A hop that starts at s and lasts d: stretched in the air, squashed just before take-off and after landing.
        static void Hop(float t, float s, float d, float h, ref Pose p)
        {
            float u = (t - s) / d, g = Mathf.Clamp01(h / .3f), sq = 0f;
            if (u >= 0f && u <= 1f)
            {
                p.pos.y += h * 4f * u * (1f - u);
                float st = .10f * Mathf.Sin(u * Mathf.PI) * g;
                p.scale.y *= 1f + st; p.scale.x *= 1f - st * .5f; p.scale.z *= 1f - st * .5f;
                return;
            }
            if (u > 1f && (u - 1f) * d < .14f) sq = .12f * (1f - (u - 1f) * d / .14f) * g;
            else if (u < 0f && -u * d < .1f) sq = .08f * (1f + u * d / .1f) * g;
            p.scale.y *= 1f - sq; p.scale.x *= 1f + sq * .6f; p.scale.z *= 1f + sq * .6f;
        }

        // Pilot space: +x right, +y up, +z the kart's forward. Euler x > 0 leans forward, x < 0 lifts the chin.
        static Pose Evaluate(LobbyMotion m, float t, float T)
        {
            var p = new Pose { scale = Vector3.one };
            float k = Env(t, T), w = 2f * Mathf.PI;
            switch (m)
            {
                case LobbyMotion.Wave:      // small greeting: two little hops and a side-to-side wiggle
                    Hop(t, .05f, .32f, .12f, ref p); Hop(t, .5f, .32f, .12f, ref p);
                    p.euler.z = 9f * Mathf.Sin(t * w * 2.2f) * k; break;
                case LobbyMotion.JoyJump:   // two happy jumps
                    Hop(t, .12f, .48f, .5f, ref p); Hop(t, .72f, .48f, .5f, ref p);
                    p.euler.z = 7f * Mathf.Sin(t * w * 1.1f) * k; break;
                case LobbyMotion.Startle:   // jolt up, ears up, then a shiver
                {
                    float j = Smooth(0f, .12f, t) * (1f - Smooth(.25f, .5f, t));
                    p.pos.y = .16f * j; p.scale.y = 1f + .12f * j; p.euler.x = -9f * k;
                    if (t > .15f) p.pos.x = .025f * Mathf.Sin(t * 62f) * Mathf.Clamp01(1.2f - t);
                    break;
                }
                case LobbyMotion.Refuse:    // head shaking, stamping
                    p.euler.y = 30f * Mathf.Sin(t * w * 3.2f) * k; p.pos.y = .05f * Mathf.Abs(Mathf.Sin(t * w * 3.2f)) * k;
                    p.euler.z = 5f * Mathf.Sin(t * w * 1.6f) * k; p.euler.x = 6f * k; break;
                case LobbyMotion.Cry:       // crouched and trembling
                    p.scale.y = 1f - .15f * k; p.scale.x = p.scale.z = 1f + .07f * k;
                    p.pos.x = .014f * Mathf.Sin(t * 75f) * k; p.euler.x = 12f * k; break;
                case LobbyMotion.Puff:      // cheeks puffed out, chewing
                {
                    float puff = k * (.78f + .22f * Mathf.Sin(t * w * 1.6f));
                    p.scale.x = p.scale.z = 1f + .17f * puff; p.scale.y = 1f - .05f * puff;
                    p.pos.y = .025f * Mathf.Abs(Mathf.Sin(t * w * 3f)) * k; break;
                }
                case LobbyMotion.Greet:     // opening up wide and leaning in to talk
                    Hop(t, .08f, .36f, .16f, ref p); p.scale.x *= 1f + .12f * k;
                    p.euler.x = 9f * k * (.6f + .4f * Mathf.Sin(t * w * 1.5f)); break;
                case LobbyMotion.Cheer:     // one big jump, arms up
                    Hop(t, .18f, .55f, .6f, ref p); Hop(t, .9f, .3f, .14f, ref p); p.scale.y *= 1f + .06f * k; break;
                case LobbyMotion.Wonder:    // "...is that it!?" - head tilted, leaning in
                    Hop(t, 0f, .24f, .1f, ref p); p.euler.z = 16f * k; p.euler.x = 9f * k; break;
                case LobbyMotion.Nod:       // eyes closed, nodding contentedly
                    p.euler.x = (5f + 8f * Mathf.Max(0f, Mathf.Sin(t * w * 1.5f))) * k; p.euler.z = 4f * Mathf.Sin(t * w * .8f) * k; break;
                case LobbyMotion.Shout:     // gathers itself, then shouts forward
                {
                    float c = Smooth(0f, .25f, t) * (1f - Smooth(.3f, .42f, t));
                    float b = Smooth(.3f, .45f, t) * Mathf.Clamp01((T - t) / .3f);
                    p.scale.y = 1f - .16f * c + .18f * b; p.scale.x = p.scale.z = 1f + .08f * c - .05f * b;
                    p.pos.y = .12f * b; p.euler.x = 12f * c + 14f * b; p.pos.x = .016f * Mathf.Sin(t * 55f) * b; break;
                }
                case LobbyMotion.Photo:     // camera up, still, click
                {
                    float raise = Smooth(0f, .4f, t) * Mathf.Clamp01((T - t) / .3f);
                    float kick = Mathf.Clamp01(1f - Mathf.Abs(t - FlashAt) / .12f);
                    p.pos.y = .06f * raise; p.euler.x = -9f * raise + 6f * kick; p.scale.y = 1f - .06f * kick; break;
                }
                case LobbyMotion.BigJump:   // crouch, big jump, wide open at the top
                    Hop(t, .18f, .6f, .8f, ref p); p.scale.x *= 1f + .15f * Mathf.Clamp01(1f - Mathf.Abs(t - .48f) / .2f); break;
                case LobbyMotion.Hyper:     // tension MAX: hop after hop, shaking all over
                    for (float s0 = 0f; s0 < T - .3f; s0 += .27f) Hop(t, s0, .24f, .28f, ref p);
                    p.euler.z = 10f * Mathf.Sin(t * w * 5f) * k; p.euler.y = 12f * Mathf.Sin(t * w * 2.5f) * k; break;
                case LobbyMotion.Tilt:      // "huh?" - head tilted, chin back
                    p.euler.z = -22f * k; p.euler.x = -10f * k; p.pos.y = .03f * k; break;
                case LobbyMotion.Taunt:     // turns round and wiggles
                {
                    float turn = Smooth(0f, .35f, t) * (1f - Smooth(T - .4f, T - .05f, t));
                    float wig = turn * Mathf.Clamp01((t - .35f) / .1f);
                    p.euler.y = 170f * turn; p.euler.z = 12f * Mathf.Sin(t * w * 3.2f) * wig;
                    p.pos.y = .03f * Mathf.Abs(Mathf.Sin(t * w * 3.2f)) * wig; break;
                }
                case LobbyMotion.Banzai:    // "ura!" - crouch, then stretched up tall
                {
                    float c = Smooth(0f, .18f, t) * (1f - Smooth(.2f, .3f, t));
                    float up = Smooth(.2f, .35f, t) * Mathf.Clamp01((T - t) / .25f);
                    p.scale.y = 1f - .14f * c + .2f * up; p.scale.x = p.scale.z = 1f + .07f * c - .06f * up; p.euler.x = -7f * up;
                    Hop(t, .25f, .32f, .25f, ref p); break;
                }
                case LobbyMotion.Rap:       // on the beat (about 111 bpm): bounce, twist, step
                {
                    float beat = t * 1.85f;
                    p.pos.y = .07f * Mathf.Abs(Mathf.Sin(Mathf.PI * beat)) * k; p.pos.x = .08f * Mathf.Sin(Mathf.PI * beat * .5f) * k;
                    p.euler.y = 18f * Mathf.Sin(Mathf.PI * beat * .5f) * k; p.euler.z = 6f * Mathf.Sin(Mathf.PI * beat) * k; break;
                }
                case LobbyMotion.SpinShow:  // "look at me" - a twirl, then a pose
                    Hop(t, .05f, .5f, .22f, ref p); p.euler.y = 360f * Smooth(.05f, .75f, t);
                    p.euler.x = -7f * Smooth(.7f, .9f, t) * Mathf.Clamp01((T - t) / .25f); p.scale *= 1f + .04f * k; break;
                case LobbyMotion.Smug:      // chin up, swaying, tail wagging
                    p.euler.x = -12f * k; p.euler.z = 7f * Mathf.Sin(t * w * 1.4f) * k; p.euler.y = 10f * Mathf.Sin(t * w * 2.8f) * k;
                    p.scale *= 1f + .04f * k; break;
                case LobbyMotion.Stomp:     // stamping feet, whining
                {
                    float s1 = Mathf.Abs(Mathf.Sin(t * w * 2.6f));
                    p.pos.y = .06f * s1 * k; p.scale.y = 1f - .06f * (1f - s1) * k; p.euler.z = 8f * Mathf.Sin(t * w * 1.3f) * k; p.euler.x = 7f * k; break;
                }
                case LobbyMotion.Command:   // points forward, then chin up
                {
                    float point = Smooth(0f, .18f, t) * (1f - Smooth(.3f, .5f, t));
                    float chin = Smooth(.35f, .55f, t) * Mathf.Clamp01((T - t) / .25f);
                    p.euler.x = 15f * point - 13f * chin; p.scale *= 1f + .05f * chin; Hop(t, .38f, .2f, .06f, ref p); break;
                }
                case LobbyMotion.Proud:     // cheek in hand, pleased with itself
                    p.euler.z = 14f * k; p.euler.x = -8f * k; p.euler.y = 6f * Mathf.Sin(t * w * .9f) * k; p.scale *= 1f + .035f * k; break;
                case LobbyMotion.Glide:     // membranes out, one circle in the air, lands
                {
                    float crouch = Smooth(0f, .2f, t) * (1f - Smooth(.22f, .32f, t));
                    float lift = Smooth(.22f, .7f, t) * (1f - Smooth(T - .75f, T - .15f, t));
                    float round = Smooth(.6f, T - .7f, t), a = round * w, r = .75f * lift;
                    p.pos = new Vector3(Mathf.Sin(a) * r, 1.05f * lift + .05f * Mathf.Sin(t * 9f) * lift, (Mathf.Cos(a) - 1f) * r);
                    p.euler = new Vector3(10f * lift, 360f * round, -18f * Mathf.Sin(Mathf.PI * round) * lift);
                    float land = Mathf.Clamp01(1f - Mathf.Abs(t - (T - .1f)) / .12f);
                    p.scale = new Vector3(1f + .25f * lift + .08f * land, 1f - .05f * lift - .14f * crouch - .12f * land, 1f + .05f * lift);
                    break;
                }
            }
            return p;
        }

        // ------------------------------------------------------------------ drawing (inside OnGUI, canvas units)
        Vector2 ToGui(Rect view, Vector3 world)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2(view.x + v.x * view.width, view.y + (1f - v.y) * view.height);
        }

        // Centre x of column i in a picture drawn at `view` (for name plates under it).
        public static float ColumnX(Rect view, int i) => view.x + view.width * (i + .5f) / Columns;

        // Shadows, the karts, then effects and speech bubbles. `view` must have the stage's aspect (Aspect).
        public void Draw(Rect view)
        {
            if (!visuals || !cam) return;
            float s = view.width / 880f, now = Time.unscaledTime;
            for (int i = 0; i < Columns; i++)
            {
                var seat = seats[i];
                if (!seat.shown || !seat.visual) continue;
                var foot = ToGui(view, seat.mount.position);
                float lift = seat.pivot ? Mathf.Clamp01((seat.pivot.localPosition.y - seat.rest.y) / 1.2f) : 0f;
                float w = (seat.vehicle == 5 ? 190f : 162f) * s * (1f - .25f * lift);
                // Grounded pastel podium ring matching each seat's color + soft shadow
                var slotCol = KartRoster.SlotColors[i % 4];
                var padR = new Rect(foot.x - w * 0.56f, foot.y - 14f * s, w * 1.12f, 32f * s);
                GameUi.Fill(padR, GameUi.WithAlpha(slotCol, 0.24f), padR.height * 0.5f);
                GameUi.Outline(padR, GameUi.WithAlpha(slotCol, 0.65f), 2f * s, padR.height * 0.5f);
                GUI.DrawTexture(new Rect(foot.x - w / 2, foot.y - 18f * s, w, 40f * s), shadow);
            }
            GUI.DrawTexture(view, picture, ScaleMode.StretchToFill, true);
            for (int i = 0; i < Columns; i++)
            {
                var seat = seats[i];
                if (!seat.shown) continue;
                var column = new Rect(view.x + view.width * i / Columns, view.y, view.width / Columns, view.height);
                // Join/swap sparkle burst when a racer appears or switches kart
                float joinAge = now - seat.joinAt;
                if (joinAge >= 0f && joinAge < 0.55f && seat.pivot)
                {
                    var mid = ToGui(view, seat.pivot.TransformPoint(Vector3.up * (seat.height * 0.55f)));
                    float u = joinAge / 0.55f;
                    Color jc = KartRoster.SlotColors[i % 4];
                    for (int n = 0; n < 6; n++)
                    {
                        float a = (n * 60f + u * 50f) * Mathf.Deg2Rad, d = (26f + 46f * UiEase.OutCubic(u)) * s;
                        Glyph(mid + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.65f), "★", (10f + 7f * (1f - u)) * s, Alpha(jc, 1f - u));
                    }
                }
                if (seat.emote == null || !seat.pivot) continue;
                float t = now - seat.start;
                var head = ToGui(view, seat.pivot.TransformPoint(Vector3.up * seat.height));
                DrawFx(seat, column, head, t, s);
                float fade = Mathf.Clamp01((seat.length + .4f - t) / .3f) * Mathf.Clamp01(t / .08f);
                DrawBubble(column, head, seat.emote.line, fade, s, t, KartRoster.SlotColors[i % 4]);
            }
        }

        void DrawBubble(Rect column, Vector2 head, string text, float alpha, float s, float t, Color accent)
        {
            if (measure == null) measure = new GUIStyle { font = GameUi.Font, fontStyle = FontStyle.Bold };
            int size = Mathf.RoundToInt(17f * s);
            measure.fontSize = size;
            var c = measure.CalcSize(new GUIContent(text));
            float pop = t < 0.22f ? UiEase.OutBack(Mathf.Clamp01(t / 0.22f)) : 1f;
            float w = (c.x + 30f * s) * Mathf.Lerp(0.82f, 1f, pop), h = (c.y + 14f * s) * Mathf.Lerp(0.82f, 1f, pop);
            float rise = (1f - Mathf.Clamp01(t / .16f)) * 10f * s;
            float x = Mathf.Clamp(head.x - w / 2, column.x - 30f * s, column.xMax + 30f * s - w);
            var r = new Rect(x, Mathf.Max(column.y + 4f, head.y - h - 26f * s) + rise, w, h);
            var ink = new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, alpha);
            GameUi.Fill(new Rect(r.x, r.y + 3f * s, r.width, r.height), new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .24f * alpha), h / 2);
            Rotated(45f, new Vector2(Mathf.Clamp(head.x, r.x + 16f * s, r.xMax - 16f * s), r.yMax), () =>
                GameUi.Fill(new Rect(Mathf.Clamp(head.x, r.x + 16f * s, r.xMax - 16f * s) - 6f * s, r.yMax - 6f * s, 12f * s, 12f * s), Alpha(GameUi.Cream, alpha)));
            GameUi.Fill(r, Alpha(GameUi.Cream, alpha), h / 2);
            GameUi.Outline(r, Alpha(GameUi.Cocoa, alpha * 0.92f), 2.3f * s, h / 2);
            GameUi.Outline(new Rect(r.x + 2.5f * s, r.y + 2.5f * s, r.width - 5f * s, r.height - 5f * s), Alpha(accent, alpha * 0.72f), 1.5f * s, Mathf.Max(2f, h / 2 - 2.5f * s));
            GameUi.Text(r, text, size, ink, true, TextAnchor.MiddleCenter);
        }

        static void Rotated(float degrees, Vector2 pivot, Action draw)
        {
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            draw();
            GUI.matrix = saved;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        void DrawFx(Seat seat, Rect column, Vector2 head, float t, float s)
        {
            float T = seat.length, life = Mathf.Clamp01((T + .2f - t) / .3f), seed = seat.seed * 37f;
            Color sun = GameUi.Sun, coral = new Color(1f, .45f, .36f), blue = new Color(.4f, .66f, 1f), violet = new Color(.55f, .42f, .88f), pink = new Color(1f, .48f, .66f);
            switch (seat.emote.fx)
            {
                case LobbyFx.Sparkle:
                    for (int n = 0; n < 6; n++)
                    {
                        float u = Frac(t * 1.2f + n / 6f), a = (seed + n * 60f + t * 50f) * Mathf.Deg2Rad, d = (34f + 46f * u) * s;
                        var at = head + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * .7f + 30f * s);
                        Glyph(at, "★", (12f + 8f * Mathf.Sin(u * Mathf.PI)) * s, Alpha(sun, (1f - u) * life));
                    }
                    break;
                case LobbyFx.Exclaim:
                case LobbyFx.Question:
                case LobbyFx.ExclaimQuestion:
                {
                    string mark = seat.emote.fx == LobbyFx.Exclaim ? "!" : seat.emote.fx == LobbyFx.Question ? "?" : "!?";
                    float pop = Mathf.Clamp01(t / .12f), wob = seat.emote.fx == LobbyFx.Question ? 4f * Mathf.Sin(t * 7f) : 0f;
                    var at = new Vector2(head.x + 44f * s, head.y - 4f * s + wob * s - 10f * s * (1f - pop));
                    Glyph(at, mark, (24f + 16f * pop) * s, Alpha(seat.emote.fx == LobbyFx.Question ? blue : coral, life));
                    break;
                }
                case LobbyFx.Tears:
                    for (int n = 0; n < 6; n++)
                    {
                        float u = Frac(t * 1.4f + n / 3f), side = n % 2 == 0 ? -1f : 1f;
                        var at = head + new Vector2(side * (16f + 10f * u) * s, (26f + 60f * u) * s);
                        GameUi.Fill(new Rect(at.x - 4f * s, at.y - 6f * s, 8f * s, 12f * s), Alpha(blue, (1f - u) * life * Mathf.Clamp01(t / .3f)), 4f * s);
                    }
                    break;
                case LobbyFx.Notes:
                    for (int n = 0; n < 4; n++)
                    {
                        float u = Frac(t * .55f + n / 4f);
                        var at = head + new Vector2((-42f + 28f * n) * s + 8f * s * Mathf.Sin(u * 7f), (10f - 80f * u) * s);
                        Glyph(at, n % 2 == 0 ? "♪" : "♬", 24f * s, Alpha(violet, Mathf.Sin(u * Mathf.PI) * life));
                    }
                    break;
                case LobbyFx.Flash:
                    if (t >= FlashAt && t < FlashAt + .4f) GameUi.Fill(column, new Color(1, 1, 1, .9f * (1f - (t - FlashAt) / .4f)), 12f);
                    if (t >= FlashAt) Glyph(head + new Vector2(48f * s, 10f * s), "찰칵!", 18f * s, Alpha(GameUi.Ink, life));
                    break;
                case LobbyFx.Hearts:
                    for (int n = 0; n < 3; n++)
                    {
                        float u = Frac(t * .7f + n / 3f);
                        var at = head + new Vector2((-30f + 30f * n) * s + 6f * s * Mathf.Sin(u * 6f + n), (6f - 64f * u) * s);
                        Glyph(at, "♥", (16f + 6f * u) * s, Alpha(pink, Mathf.Sin(u * Mathf.PI) * life));
                    }
                    break;
                case LobbyFx.Steam:
                    for (int n = 0; n < 4; n++)
                    {
                        float u = Frac(t * 1.6f + n / 4f), side = n % 2 == 0 ? -1f : 1f, d = (10f + 16f * u) * s;
                        var at = head + new Vector2(side * (22f + 18f * u) * s, (8f - 30f * u) * s);
                        GameUi.Fill(new Rect(at.x - d / 2, at.y - d / 2, d, d), new Color(1, 1, 1, .85f * (1f - u) * life), d / 2);
                    }
                    Glyph(head + new Vector2(40f * s, 2f * s), "#", 22f * s, Alpha(coral, life * (.6f + .4f * Mathf.Sin(t * 18f))));
                    break;
                case LobbyFx.Burst:
                {
                    float u = Mathf.Clamp01((t - .25f) / .45f);
                    if (u <= 0f || u >= 1f) break;
                    var centre = head + new Vector2(0f, 40f * s);
                    for (int n = 0; n < 10; n++)
                    {
                        float a = seed + n * 36f, inner = (46f + 40f * u) * s, len = 26f * s * (1f - u * .5f);
                        Rotated(a, centre, () => GameUi.Fill(new Rect(centre.x + inner, centre.y - 2.5f * s, len, 5f * s), Alpha(sun, 1f - u), 2.5f * s));
                    }
                    break;
                }
                case LobbyFx.Wind:
                    for (int n = 0; n < 5; n++)
                    {
                        float u = Frac(t * 1.3f + n / 5f), y = head.y + (16f + n * 16f) * s;
                        float x = head.x + (60f - 140f * u) * s;
                        GameUi.Fill(new Rect(x, y, 34f * s, 3f * s), new Color(1, 1, 1, .9f * Mathf.Sin(u * Mathf.PI) * life), 1.5f * s);
                    }
                    break;
            }
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        static void Glyph(Vector2 centre, string text, float size, Color color) =>
            GameUi.Text(new Rect(centre.x - size * 2, centre.y - size, size * 4, size * 2), text, Mathf.Max(1, Mathf.RoundToInt(size)), color, true, TextAnchor.MiddleCenter);

        // ------------------------------------------------------------------ voice clips
        AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var known)) return known;
            AudioClip clip = null;
            string path = Path.Combine(Application.streamingAssetsPath, "lobby-voice", name + ".wav");
            try { clip = LoadWav(path, name); }
            catch (Exception e) { Debug.LogWarning($"[Lobby] voice {name}: {e.Message}"); }
            if (!clip) Debug.Log($"[Lobby] no voice clip {name} (StreamingAssets/lobby-voice): that key only moves");
            clips[name] = clip;
            return clip;
        }

        // PCM wav (8/16/24/32-bit, or 32-bit float), any rate and channel count.
        static AudioClip LoadWav(string path, string name)
        {
            if (!File.Exists(path)) return null;
            byte[] d = File.ReadAllBytes(path);
            if (d.Length < 44 || Encoding.ASCII.GetString(d, 0, 4) != "RIFF" || Encoding.ASCII.GetString(d, 8, 4) != "WAVE") return null;
            int pos = 12, format = 0, channels = 0, rate = 0, bits = 0, dataAt = -1, dataLength = 0;
            while (pos + 8 <= d.Length)
            {
                string id = Encoding.ASCII.GetString(d, pos, 4);
                int length = BitConverter.ToInt32(d, pos + 4), body = pos + 8;
                if (id == "fmt ") { format = BitConverter.ToUInt16(d, body); channels = BitConverter.ToInt16(d, body + 2); rate = BitConverter.ToInt32(d, body + 4); bits = BitConverter.ToInt16(d, body + 14); }
                else if (id == "data") { dataAt = body; dataLength = Math.Min(length, d.Length - body); break; }
                pos = body + length + (length & 1);
            }
            int width = bits / 8;
            if (dataAt < 0 || channels < 1 || rate < 1 || width < 1) return null;
            int frames = dataLength / (width * channels);
            var samples = new float[frames * channels];
            for (int i = 0; i < samples.Length; i++)
            {
                int at = dataAt + i * width;
                samples[i] = format == 3 && bits == 32 ? BitConverter.ToSingle(d, at)
                    : bits == 16 ? BitConverter.ToInt16(d, at) / 32768f
                    : bits == 24 ? (d[at] | d[at + 1] << 8 | (sbyte)d[at + 2] << 16) / 8388608f
                    : bits == 32 ? BitConverter.ToInt32(d, at) / 2147483648f
                    : (d[at] - 128) / 128f;
            }
            var clip = AudioClip.Create(name, frames, channels, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
