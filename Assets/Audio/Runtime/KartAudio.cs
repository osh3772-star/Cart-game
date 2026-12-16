using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KartUnity.Audio
{
    public enum BgmState { None, Menu, Lobby, Course, Results }

    // Central persistent audio engine for Cart Game:
    //  - 4-bus volume control (Master, BGM, SFX, Voice) with squared perceptual gain curves & PlayerPrefs persistence.
    //  - Dual-deck seamless BGM crossfading across Menu, Lobby, Courses 01-10, and Results.
    //  - Dynamic effects: Final Lap pitch boost, Underwater low-pass filter (course04), Pause ducking + soft filter,
    //    and automatic BGM ducking under fanfares & character voices.
    //  - Pooled one-shot SFX with anti-machine-gun pitch/volume variation & per-clip cooldown throttling.
    //  - In-race character voice loader reading local StreamingAssets/lobby-voice WAVs (graceful silent fallback).
    public class KartAudio : MonoBehaviour
    {
        public static KartAudio Instance { get; private set; }
        public static bool Enabled => Instance != null && !Instance.headless;
        public static KartAudioCatalog Clips => Instance ? Instance.catalog : null;

        const string PrefKey = "kart.audio.";
        const int SfxPoolSize = 18;

        public const string LangKo = "ko";
        public const string LangJa = "ja";

        public static float MasterVolume { get; private set; } = 0.88f;
        public static float BgmVolume { get; private set; } = 0.72f;
        public static float SfxVolume { get; private set; } = 0.88f;
        public static float VoiceVolume { get; private set; } = 0.95f;
        public static bool Muted { get; private set; }
        public static string VoiceLang { get; private set; } = LangJa;
        public static bool IsJapanese => VoiceLang == LangJa;
        public static event Action VoiceLangChanged;

        public static float MasterGain => Muted ? 0f : MasterVolume * MasterVolume;
        public static float BgmGain => MasterGain * BgmVolume * BgmVolume;
        public static float SfxGain => MasterGain * SfxVolume * SfxVolume;
        public static float VoiceGain => MasterGain * VoiceVolume * VoiceVolume;

        KartAudioCatalog catalog;
        bool headless;

        // Dual BGM decks + LowPassFilters for smooth crossfading, underwater muffling & pause softness.
        AudioSource bgmA, bgmB;
        AudioLowPassFilter lpfA, lpfB;
        bool activeIsA = true;
        float crossfade = 1f, crossfadeSpeed = 1.5f;
        AudioClip currentBgmClip;
        BgmState currentBgmState = BgmState.None;
        string currentCourseId = "";

        // Dynamic music modifiers
        bool paused, underwater, finalLap;
        float bgmPitch = 1f;
        float lpfCutoff = 22000f;
        float duckGain = 1f;
        float duckUntil;
        float duckTarget = 1f;

        // Pooled SFX sources + UI source + Race Voice source
        AudioSource uiSource;
        AudioSource voiceSource;
        readonly AudioSource[] sfxPool = new AudioSource[SfxPoolSize];
        int sfxCursor;
        readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

        // Local WAV cache for in-race character voices (reuses StreamingAssets/lobby-voice)
        readonly Dictionary<string, AudioClip> voiceCache = new Dictionary<string, AudioClip>();
        float lastRaceVoiceAt = -10f;
        float lastVoicePriority;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance) return;
            LoadPrefs();
            var go = new GameObject("KartAudio");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<KartAudio>();
        }

        public static string NormalizeVoiceLang(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return LangJa;
            string s = lang.Trim().ToLowerInvariant();
            return (s == LangJa || s == "jp" || s.StartsWith("ja")) ? LangJa : LangKo;
        }

        public static void LoadPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey + "master", 0.88f));
            BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey + "bgm", 0.72f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey + "sfx", 0.88f));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey + "voice", 0.95f));
            Muted = PlayerPrefs.GetInt(PrefKey + "muted", 0) != 0;
            VoiceLang = NormalizeVoiceLang(PlayerPrefs.GetString(PrefKey + "lang", LangJa));

            // Optional CLI override (-kart-lang ko|ja or -kart-voice-lang ko|ja) for automated testing without clobbering saved prefs.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-kart-lang" || args[i] == "-kart-voice-lang")
                {
                    VoiceLang = NormalizeVoiceLang(args[i + 1]);
                    break;
                }
            }
        }

        public static void SavePrefs()
        {
            PlayerPrefs.SetFloat(PrefKey + "master", MasterVolume);
            PlayerPrefs.SetFloat(PrefKey + "bgm", BgmVolume);
            PlayerPrefs.SetFloat(PrefKey + "sfx", SfxVolume);
            PlayerPrefs.SetFloat(PrefKey + "voice", VoiceVolume);
            PlayerPrefs.SetInt(PrefKey + "muted", Muted ? 1 : 0);
            PlayerPrefs.SetString(PrefKey + "lang", VoiceLang);
            PlayerPrefs.Save();
        }

        public static void SetMaster(float v) { MasterVolume = Mathf.Clamp01(v); SavePrefs(); }
        public static void SetBgm(float v) { BgmVolume = Mathf.Clamp01(v); SavePrefs(); }
        public static void SetSfx(float v) { SfxVolume = Mathf.Clamp01(v); SavePrefs(); }
        public static void SetVoice(float v) { VoiceVolume = Mathf.Clamp01(v); SavePrefs(); }
        public static void SetMuted(bool m) { Muted = m; SavePrefs(); }

        public static void SetVoiceLang(string lang)
        {
            string norm = NormalizeVoiceLang(lang);
            if (VoiceLang == norm) return;
            VoiceLang = norm;
            SavePrefs();
            Instance?.ClearVoiceCache();
            Debug.Log($"[KartAudio] voice language switched to {VoiceLang}");
            VoiceLangChanged?.Invoke();
        }

        void ClearVoiceCache()
        {
            if (voiceSource && voiceSource.isPlaying) voiceSource.Stop();
            foreach (var c in voiceCache.Values) if (c) Destroy(c);
            voiceCache.Clear();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            headless = Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (headless) return;

            catalog = Resources.Load<KartAudioCatalog>("KartAudioCatalog");
            if (!catalog) Debug.LogWarning("[KartAudio] Missing Resources/KartAudioCatalog asset.");

            bgmA = CreateDeck("BGM Deck A", out lpfA);
            bgmB = CreateDeck("BGM Deck B", out lpfB);

            uiSource = Create2DSource("UI Audio", ignorePause: true);
            voiceSource = Create2DSource("Voice Audio", ignorePause: false);

            var poolRoot = new GameObject("SFX Pool");
            poolRoot.transform.SetParent(transform, false);
            for (int i = 0; i < SfxPoolSize; i++)
            {
                var go = new GameObject($"SFX {i:00}");
                go.transform.SetParent(poolRoot.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                sfxPool[i] = s;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (var c in voiceCache.Values) if (c) Destroy(c);
            voiceCache.Clear();
            if (Instance == this) Instance = null;
        }

        AudioSource CreateDeck(string label, out AudioLowPassFilter lpf)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true; // Pause ducks & filters BGM softly instead of hard-cutting
            s.priority = 0;
            lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = 22000f;
            lpf.lowpassResonanceQ = 1f;
            return s;
        }

        AudioSource Create2DSource(string label, bool ignorePause)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = ignorePause;
            s.priority = 32;
            return s;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (headless) return;
            SetPaused(false);
            SetUnderwater(false);
            SetFinalLap(false);
            if (scene.name == "menu") PlayMenuBgm();
            else if (scene.name == "course03") PlayCourseBgm("course03");
        }

        void Update()
        {
            if (headless) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            // Smooth crossfade between decks
            if (crossfade < 1f)
            {
                crossfade = Mathf.MoveTowards(crossfade, 1f, crossfadeSpeed * dt);
                if (crossfade >= 1f)
                {
                    var oldDeck = activeIsA ? bgmB : bgmA;
                    if (oldDeck && oldDeck.isPlaying) oldDeck.Stop();
                }
            }

            // Smooth BGM ducking (fast attack ~45ms, gentle release ~380ms to prevent pumping)
            bool voiceSpeaking = voiceSource && voiceSource.isPlaying;
            float wantedDuck = (Time.unscaledTime < duckUntil || voiceSpeaking)
                ? Mathf.Min(duckTarget, voiceSpeaking ? 0.52f : 1f)
                : 1f;
            float duckRate = wantedDuck < duckGain ? 16f : 3.2f;
            duckGain = Mathf.MoveTowards(duckGain, wantedDuck, duckRate * dt);
            if (Time.unscaledTime >= duckUntil) duckTarget = 1f;

            // Smooth Final Lap pitch lift (+5.8%)
            float targetPitch = finalLap && currentBgmState == BgmState.Course ? 1.058f : 1f;
            bgmPitch = Mathf.MoveTowards(bgmPitch, targetPitch, 0.35f * dt);

            // Smooth Low-Pass Filter for Underwater (course04) or Pause Menu
            float targetCutoff = underwater ? 850f : paused ? 1450f : 22000f;
            float lpfRate = targetCutoff < lpfCutoff ? 10f : 7f;
            lpfCutoff = Mathf.Lerp(lpfCutoff, targetCutoff, 1f - Mathf.Exp(-lpfRate * dt));

            float pauseScale = paused ? 0.38f : 1f;
            float baseVol = BgmGain * duckGain * pauseScale * 0.82f;

            AudioSource cur = activeIsA ? bgmA : bgmB;
            AudioSource prev = activeIsA ? bgmB : bgmA;
            if (cur)
            {
                cur.volume = baseVol * Mathf.Sin(crossfade * Mathf.PI * 0.5f);
                cur.pitch = bgmPitch;
            }
            if (prev)
            {
                prev.volume = baseVol * Mathf.Cos(crossfade * Mathf.PI * 0.5f);
                prev.pitch = bgmPitch;
            }
            if (lpfA) lpfA.cutoffFrequency = lpfCutoff;
            if (lpfB) lpfB.cutoffFrequency = lpfCutoff;
            if (voiceSource) voiceSource.volume = VoiceGain * 0.95f;
        }

        // ------------------------------------------------------------------ BGM API
        public static void PlayTitleTheme(string key)
        {
            if (!Enabled) return;
            var clip = Resources.Load<AudioClip>("TitleThemes/" + key);
            if (clip) Instance.SwitchBgm(BgmState.Menu, clip, key, .55f);
            else PlayMenuBgm();
        }

        public static void PlayMenuBgm()
        {
            if (!Instance) return;
            var catalog = Instance.catalog;
            // Christmas title variant: MainMenu draws the full Christmas illustration
            // (Resources "UiArt/title_xmas_full") as the title background. When that art
            // is present, the title plays the dedicated Christmas BGM; the regular menu
            // BGM asset itself is left untouched. BGM decks are created with loop = true.
            bool useXmas = catalog && catalog.bgmTitleXmas && Resources.Load<Texture2D>("UiArt/title_xmas_full") != null;
            Instance.SwitchBgm(BgmState.Menu, catalog ? (useXmas ? catalog.bgmTitleXmas : catalog.bgmMenu) : null, useXmas ? "xmas" : "", 0.65f);
        }
        public static void PlayLobbyBgm() => Instance?.SwitchBgm(BgmState.Lobby, Instance.catalog ? Instance.catalog.bgmLobby : null, "", 0.65f);
        public static void PlayResultsBgm() => Instance?.SwitchBgm(BgmState.Results, Instance.catalog ? Instance.catalog.bgmResults : null, "", 0.75f);
        public static void PlayCourseBgm(string courseId) =>
            Instance?.SwitchBgm(BgmState.Course, Instance.catalog ? Instance.catalog.GetCourseBgm(courseId) : null, courseId ?? "", 0.55f);

        public static void StopBgm(float fadeSeconds = 0.5f) => Instance?.SwitchBgm(BgmState.None, null, "", fadeSeconds);

        void SwitchBgm(BgmState state, AudioClip clip, string courseId, float fadeSeconds)
        {
            if (headless) return;
            if (state == currentBgmState && clip == currentBgmClip && courseId == currentCourseId)
            {
                var cur = activeIsA ? bgmA : bgmB;
                if (clip && cur && !cur.isPlaying) cur.Play();
                return;
            }
            currentBgmState = state;
            currentBgmClip = clip;
            currentCourseId = courseId;
            if (state != BgmState.Course) { finalLap = false; underwater = false; }

            activeIsA = !activeIsA;
            var next = activeIsA ? bgmA : bgmB;
            crossfadeSpeed = fadeSeconds > 0.02f ? 1f / fadeSeconds : 50f;
            crossfade = 0f;

            if (next)
            {
                next.Stop();
                next.clip = clip;
                next.time = 0f;
                next.volume = 0f;
                next.pitch = bgmPitch;
                if (clip) next.Play();
            }
        }

        public static void SetPaused(bool on) { if (Instance) Instance.paused = on; }
        public static void SetUnderwater(bool on) { if (Instance) Instance.underwater = on; }
        public static void SetFinalLap(bool on) { if (Instance) Instance.finalLap = on; }

        public static void DuckBgm(float seconds, float db = -8f)
        {
            if (!Instance || Instance.headless) return;
            float linear = Mathf.Pow(10f, db / 20f);
            Instance.duckTarget = Mathf.Min(Instance.duckTarget, Mathf.Clamp(linear, 0.06f, 1f));
            Instance.duckUntil = Mathf.Max(Instance.duckUntil, Time.unscaledTime + seconds);
        }

        // ------------------------------------------------------------------ UI & SFX API
        public static void PlayUiClick() => Instance?.PlayUi(Clips?.uiClick, 0.65f, 0.04f);
        public static void PlayUiSelect() => Instance?.PlayUi(Clips?.uiSelect, 0.72f, 0.05f);
        public static void PlayUiStart() => Instance?.PlayUi(Clips?.uiStart, 0.85f, 0.0f);
        public static void PlayUiBack() => Instance?.PlayUi(Clips?.uiBack, 0.70f, 0.03f);

        void PlayUi(AudioClip clip, float volume, float pitchJitter)
        {
            if (headless || !clip || !uiSource) return;
            if (Throttled(clip, 0.045f)) return;
            uiSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            uiSource.PlayOneShot(clip, volume * SfxGain);
        }

        public static void PlaySfx(AudioClip clip, float volume = 0.85f, float pitch = 1f, float pitchJitter = 0.04f, float cooldown = 0.05f, bool duck = false)
        {
            Instance?.PlayPooled(clip, volume, pitch, pitchJitter, cooldown, 0f, duck);
        }

        // Distance-attenuated 2D mix for nearby AI / opponent events (works cleanly in single & split-screen!)
        public static void PlaySfxWorld(AudioClip clip, Vector3 worldPos, float volume = 0.75f, float pitch = 1f, float maxDist = 40f, float cooldown = 0.08f)
        {
            if (!Instance || Instance.headless || !clip) return;
            var cam = Camera.main;
            if (!cam) { Instance.PlayPooled(clip, volume * 0.5f, pitch, 0.05f, cooldown, 0f, false); return; }
            Vector3 rel = worldPos - cam.transform.position;
            float dist = rel.magnitude;
            if (dist > maxDist) return;
            float atten = 1f - Mathf.SmoothStep(3f, maxDist, dist);
            float pan = Mathf.Clamp(Vector3.Dot(cam.transform.right, rel.normalized) * 0.65f, -0.7f, 0.7f);
            Instance.PlayPooled(clip, volume * atten, pitch, 0.05f, cooldown, pan, false);
        }

        void PlayPooled(AudioClip clip, float volume, float pitch, float pitchJitter, float cooldown, float pan, bool duck)
        {
            if (headless || !clip || SfxGain <= 0.0001f) return;
            if (cooldown > 0f && Throttled(clip, cooldown)) return;

            AudioSource chosen = null;
            for (int i = 0; i < SfxPoolSize; i++)
            {
                var candidate = sfxPool[(sfxCursor + i) % SfxPoolSize];
                if (!candidate.isPlaying) { chosen = candidate; sfxCursor = (sfxCursor + i + 1) % SfxPoolSize; break; }
            }
            if (!chosen) { chosen = sfxPool[sfxCursor]; sfxCursor = (sfxCursor + 1) % SfxPoolSize; }

            float volJitter = UnityEngine.Random.Range(0.95f, 1.05f);
            chosen.panStereo = pan;
            chosen.pitch = Mathf.Clamp(pitch + UnityEngine.Random.Range(-pitchJitter, pitchJitter), 0.5f, 2f);
            chosen.volume = Mathf.Clamp01(volume * volJitter * SfxGain);
            chosen.clip = clip;
            chosen.Play();

            if (duck) DuckBgm(Mathf.Min(clip.length, 3.2f), -7.5f);
        }

        bool Throttled(AudioClip clip, float minInterval)
        {
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(clip, out float prev) && now - prev < minInterval) return true;
            lastPlayed[clip] = now;
            return false;
        }

        // ------------------------------------------------------------------ Race Flow Helpers
        public static void PlayCountdownTick(int number)
        {
            // Pitch gently steps down/steady on 3, 2, 1 for warm musical anticipation
            float pitch = number == 3 ? 0.96f : number == 2 ? 1.00f : 1.04f;
            PlaySfx(Clips?.countdownTick, 0.92f, pitch, 0f, 0.2f, duck: true);
        }

        public static void PlayCountdownGo()
        {
            PlaySfx(Clips?.countdownGo, 1.0f, 1f, 0f, 0.3f, duck: true);
        }

        public static void PlayLap(bool isFinalLap)
        {
            if (isFinalLap)
            {
                SetFinalLap(true);
                PlaySfx(Clips?.raceFinalLap, 0.95f, 1f, 0f, 0.5f, duck: true);
            }
            else
            {
                PlaySfx(Clips?.raceLap, 0.85f, 1f, 0f, 0.5f, duck: false);
            }
        }

        public static void PlayFinish(bool podiumWin, bool isNewRecord)
        {
            SetFinalLap(false);
            SetUnderwater(false);
            if (isNewRecord && Clips?.raceNewRecord)
            {
                PlaySfx(Clips.raceNewRecord, 0.95f, 1f, 0f, 0.5f, duck: true);
            }
            PlaySfx(podiumWin ? Clips?.raceFinishWin : Clips?.raceFinishLose, 0.95f, 1f, 0f, 0.5f, duck: true);
        }

        // ------------------------------------------------------------------ Character Voices (Race & Menu)
        // Plays StreamingAssets/lobby-voice/original{driver+1}_{eventKey}_01.wav (or _02.wav).
        // Priority: 0 = idle/boost/item, 1 = hit/overtake/start, 2 = win/lose.
        public static void PlayDriverVoice(int driver, string eventKey, int priority = 0, float cooldown = 2.4f)
        {
            Instance?.PlayVoiceInternal(driver, eventKey, priority, cooldown);
        }

        void PlayVoiceInternal(int driver, string eventKey, int priority, float cooldown)
        {
            if (headless || !voiceSource || VoiceGain <= 0.0001f) return;
            float now = Time.unscaledTime;
            if (voiceSource.isPlaying && priority <= lastVoicePriority) return;
            if (priority < 2 && now - lastRaceVoiceAt < cooldown) return;

            int d = Mathf.Clamp(driver, 0, 4) + 1;
            string prefix = d == 5 ? "shisa" : $"original{d}";
            if (d == 1)
            {
                // Choose by action so removed variants and food sounds cannot enter the idle pool.
                string name = eventKey switch
                {
                    "idle" => "original1_lobby_greet",
                    "win" => "original1_lobby_joy",
                    "lose" => "original1_lose_01",
                    "hit" => "original1_hit_01",
                    "start" => IsJapanese ? "original1_boost_01" : "original1_lobby_greet",
                    "boost" or "overtake" => IsJapanese ? "original1_boost_01" : "original1_dash",
                    "item" => "original1_lobby_puff_01",
                    _ => null
                };
                if (name != null)
                {
                    var clip = LoadLocalVoice(name);
                    if (clip) PlayVoiceClip(clip, priority);
                }
                return;
            }
            var variants = new List<AudioClip>(2);
            var c1 = LoadLocalVoice($"{prefix}_{eventKey}_01") ?? (d == 5 ? LoadLocalVoice($"original5_{eventKey}_01") : null);
            if (c1) variants.Add(c1);
            var c2 = LoadLocalVoice($"{prefix}_{eventKey}_02") ?? (d == 5 ? LoadLocalVoice($"original5_{eventKey}_02") : null);
            if (c2) variants.Add(c2);
            if (variants.Count == 0) return;

            var pick = variants[UnityEngine.Random.Range(0, variants.Count)];
            PlayVoiceClip(pick, priority);
        }

        public static void PreviewLobbyVoice(string[] clips)
        {
            var audio = Instance;
            if (!audio || audio.headless || !audio.voiceSource || VoiceGain <= 0.0001f) return;
            foreach (string name in clips)
            {
                var clip = audio.LoadLocalVoice(name);
                if (!clip) continue;
                audio.PlayVoiceClip(clip, 1);
                return;
            }
        }

        void PlayVoiceClip(AudioClip pick, int priority)
        {
            voiceSource.Stop();
            voiceSource.clip = pick;
            voiceSource.pitch = UnityEngine.Random.Range(0.98f, 1.03f);
            voiceSource.volume = VoiceGain * 0.95f;
            voiceSource.Play();

            lastRaceVoiceAt = Time.unscaledTime;
            lastVoicePriority = priority;
            DuckBgm(Mathf.Min(pick.length + 0.15f, 3.0f), -6.5f);
        }

        // Reviewed slots stay silent even if an older external pack is installed.
        static bool RemovedVoice(string lang, string name)
        {
            switch (lang + "/" + name)
            {
                case "ja/original1_boost_02":
                case "ja/original1_start_01":
                case "ja/original2_boost_01":
                case "ja/original2_boost_02":
                case "ja/original2_lobby_joy_02":
                case "ja/original2_lobby_shout":
                case "ja/original2_overtake_01":
                case "ja/original2_start_01":
                case "ja/original3_boost_01":
                case "ja/original3_idle_02":
                case "ja/original3_lobby_greet_02":
                case "ja/original3_lobby_taunt_02":
                case "ja/original3_overtake_01":
                case "ja/original4_boost_01":
                case "ja/original4_boost_02":
                case "ja/original4_idle_02":
                case "ja/original4_lobby_glide":
                case "ko/original1_boost_01":
                case "ko/original1_lobby_puff_02":
                case "ko/original1_overtake_01":
                case "ko/original1_start_01":
                case "ko/original1_win_01":
                case "ko/original2_boost_02":
                case "ko/original3_hit_01":
                case "ko/original3_idle_02":
                case "ko/original3_overtake_01":
                case "ko/original3_item_01":
                case "ko/original3_lobby_joy_01":
                case "ko/original4_lobby_glide":
                case "ko/shisa_lose_01":
                    return true;
                default:
                    return false;
            }
        }

        public static string ResolveVoicePath(string clipName)
        {
            if (RemovedVoice(VoiceLang, clipName)) return null;
            string root = Path.Combine(Application.streamingAssetsPath, "lobby-voice");
            // Keep both language packs separate. Old installs may still contain rejected takes.
            if (clipName.StartsWith("original1_", StringComparison.Ordinal))
            {
                string take = (VoiceLang, clipName) switch
                {
                    (LangJa, "original1_lobby_greet" or "original1_idle_01") => "original1_hello",
                    (LangJa, "original1_lobby_joy" or "original1_win_01") => "original1_lobby_puff_02",
                    (LangJa, "original1_overtake_01") => "original1_boost_01",
                    (LangJa, "original1_item_01") => "original1_lobby_puff_01",
                    (LangKo, "original1_lose_01") => "original1_sigh",
                    (LangKo, "original1_lobby_cry") => "original1_whimper",
                    _ => clipName
                };
                string local = Path.Combine(root, VoiceLang, take + ".wav");
                return File.Exists(local) ? local : null;
            }
            string file = clipName + ".wav";
            string primary = Path.Combine(root, VoiceLang, file);
            if (File.Exists(primary)) return primary;
            if (VoiceLang != LangJa)
            {
                if (RemovedVoice(LangJa, clipName)) return null;
                string jaPath = Path.Combine(root, LangJa, file);
                if (File.Exists(jaPath)) return jaPath;
            }
            string legacy = Path.Combine(root, file);
            return File.Exists(legacy) ? legacy : null;
        }

        AudioClip LoadLocalVoice(string clipName)
        {
            string key = VoiceLang + "/" + clipName;
            if (voiceCache.TryGetValue(key, out var cached)) return cached;
            string path = ResolveVoicePath(clipName);
            AudioClip clip = path != null ? LoadPcmWav(path, key) : null;
            voiceCache[key] = clip;
            return clip;
        }

        public static AudioClip LoadPcmWav(string path, string name)
        {
            if (!File.Exists(path)) return null;
            try
            {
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
            catch { return null; }
        }
    }
}
