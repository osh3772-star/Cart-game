using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Garage;

namespace KartUnity.Game
{
    // Two-stage front-end shell (craft-game-floors: game-shell):
    //  1) Animated Storybook Title Screen: live 3D 4-kart parade stage, cycling panoramic course scenery,
    //     drifting pastel motes, logo lockup, pulsing prompt, and 0.3 s fade into the garage.
    //  2) Garage Menu: mode, character, vehicle (and paint), 2-row 11-course selector, animated stat bars,
    //     mouse-drag 3D preview, sound/accessibility settings, and controls sheet.
    // Keyboard: Tab mode · Q/E character · 1-8 / Arrows vehicle · Z/X course · A/D turn · F1 controls · Enter start · Esc back.
    public class MainMenu : MonoBehaviour
    {
        public GarageCatalog catalog;
        public Texture2D[] driverIcons = new Texture2D[4];
        public Texture2D[] vehicleIcons = new Texture2D[8];
        public Texture2D[] coursePreviews;

        const float W = 1280f, H = 720f;

        // Garage single-kart 3D stage
        Transform stage;
        Camera studio;
        RenderTexture view;
        GarageRig preview;
        float spin = 30f, spinVelocity = 18f;
        bool draggingPreview;
        float dragLastX;

        // Title live 3D 4-kart parade stage
        Transform titleStage;
        Camera titleCam;
        RenderTexture titleView;
        readonly GarageRig[] paradeRigs = new GarageRig[4];
        readonly Vector3[] paradeRestPos = new Vector3[4];
        static readonly int[] ParadeVehicles = { 0, 1, 3, 6 };
        static readonly Color32[] ParadePaints =
        {
            new Color32(240, 140, 120, 255), new Color32(124, 196, 240, 255),
            new Color32(130, 210, 160, 255), new Color32(250, 210, 100, 255)
        };

        // Title scenery crossfade & floating motes
        bool showingTitle;
        float titleEnteredAt;
        int titleSceneIdx, titlePrevIdx = -1;
        float titleSceneTimer;
        Texture2D titleBgCur, titleBgPrev;
        readonly float[] moteSeed = new float[22];

        // Garage animations & UI state
        bool showControls, showSound;
        readonly Texture2D[] symbols = new Texture2D[CourseCatalog.Courses.Length];
        readonly float[] shownBars = new float[5];
        float driverPopAt = -99f, vehiclePopAt = -99f, coursePopAt = -99f;
        Texture2D shadow, backdrop;
        string backdropId;
        Courses.TracksideCrew guest;

        static readonly string[] ModeNames = { "싱글", "로컬 멀티", "온라인" };
        static readonly GameMode[] TabModes = { GameMode.Solo, GameMode.Local, GameMode.Online };
        static readonly string[] DriverShortTraits = { "균형", "속도+", "최고속", "고가속" };
        static int Tab(GameMode m) => m == GameMode.Local ? 1 : m == GameMode.Online ? 2 : 0;
        static string ModeTitle(GameMode m) => m == GameMode.TimeAttack ? "타임 어택" : m == GameMode.Solo ? "싱글 · CPU 3대" : ModeNames[Tab(m)];
        static string ModeNote(GameMode m) => m == GameMode.Solo ? "CPU 3대와 레이스" : m == GameMode.TimeAttack ? "기록 도전 · 혼자 주행" : m == GameMode.Local ? "한 PC · 휴대폰 컨트롤러 · 분할 화면" : "참가 코드 또는 같은 네트워크";
        static readonly string[] CpuNames = { "쉬움", "보통", "어려움" };

        // Test and server flags skip the menu and go straight to the race scene (see OnlineRace).
        static readonly string[] DirectFlags = { "-kart-solo", "-kart-local", "-kart-lan-host", "-kart-lan-join", "-kart-relay-host", "-kart-relay-join" };

        static string ShortCourseName(string id) => id switch
        {
            "course01" => "초원 서킷",
            "course02" => "호숫가",
            "course03" => "숲속 보물",
            "course04" => "개울 마을",
            "course05" => "지하 감옥",
            "course06" => "책장터",
            "course07" => "노을 라이브",
            "course08" => "하늘정원",
            "course09" => "초원 언덕",
            "course10" => "깊은 숲",
            "course11" => "인어섬",
            _ => id
        };

        static string DrivingTip(string course) => course switch
        {
            "course01" => "오른쪽 편지를 받아 왼쪽 우체통에 배달하세요.",
            "course02" => "물속에서 파란 물살을 29m 이상 따라가면 가속해요.",
            "course03" => "두 곳의 단풍길에서 드리프트해 열쇠를 모으세요.",
            "course04" => "개울에 잠수하면 오른쪽 비눗방울로 보호막을 얻어요.",
            "course05" => "움직이는 바위 옆을 아슬아슬하게 지나가면 가속해요.",
            "course06" => "오른쪽에서 활공하거나 왼쪽 아이템을 노려 보세요.",
            "course07" => "건반을 지날 때마다 드리프트 키를 한 번씩 누르세요.",
            "course08" => "활공 중 오른쪽, 왼쪽 순서로 별 고리를 통과하세요.",
            "course09" => "오른쪽 데크는 바람개비, 왼쪽 길은 아이템이 있어요.",
            "course10" => "세 번의 낙하마다 뜨자마자 드리프트 키를 누르세요.",
            "course11" => "물속 진주를 챙긴 뒤 하늘의 조개 고리를 통과하세요.",
            _ => ""
        };

        void Awake()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (DirectFlags.Any(f => System.Array.IndexOf(args, f) >= 0))
            {
                enabled = false;
                int index = System.Array.IndexOf(args, "-kart-course");
                string id = index >= 0 && index + 1 < args.Length ? args[index + 1] : "course03";
                var selected = CourseCatalog.Find(id);
                if (selected == null) { Debug.LogError("Unknown course " + id); Application.Quit(1); return; }
                SceneManager.LoadScene(selected.scene);
                return;
            }

            GameSession.Load();
            Time.timeScale = 1f;

            bool forceMenu = System.Array.IndexOf(args, "-kart-menu") >= 0;
            bool forceTitle = System.Array.IndexOf(args, "-kart-title") >= 0;
            showingTitle = forceTitle || (!forceMenu && !GameSession.TitleDismissed);
            titleEnteredAt = Time.unscaledTime;

            for (int i = 0; i < moteSeed.Length; i++) moteSeed[i] = i * 1.6180339f + 0.37f;

            // Garage preview stage (y = 500)
            stage = new GameObject("Preview stage").transform; stage.position = new Vector3(0, 500, 0);
            studio = new GameObject("Preview camera").AddComponent<Camera>();
            studio.clearFlags = CameraClearFlags.SolidColor; studio.backgroundColor = new Color(0, 0, 0, 0);
            studio.orthographic = true; studio.orthographicSize = 1.35f; studio.nearClipPlane = .05f; studio.farClipPlane = 20f; studio.allowHDR = false;
            view = new RenderTexture(1352, 768, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            studio.targetTexture = view;

            shadow = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 128; x++)
                {
                    float r = new Vector2((x - 63.5f) / 64f, (y - 31.5f) / 32f).magnitude;
                    shadow.SetPixel(x, y, new Color(.06f, .10f, .16f, .28f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, 1f, r)))));
                }
            shadow.Apply();

            BuildTitleParade();
            Spawn();
            SyncTargetBarsImmediate();
            LoadTitleBackdrop(0);
            KartAudio.PlayMenuBgm();
        }

        void BuildTitleParade()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            titleStage = new GameObject("Title parade stage").transform;
            titleStage.position = new Vector3(0f, 540f, 0f);
            titleCam = new GameObject("Title parade camera").AddComponent<Camera>();
            titleCam.transform.SetParent(titleStage, false);
            titleCam.clearFlags = CameraClearFlags.SolidColor;
            titleCam.backgroundColor = new Color(0, 0, 0, 0);
            titleCam.fieldOfView = 30f;
            titleCam.nearClipPlane = 0.2f;
            titleCam.farClipPlane = 40f;
            titleCam.allowHDR = false;
            titleView = new RenderTexture(1600, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            titleCam.targetTexture = titleView;

            // Arrange all 4 characters in a dynamic curved parade arc facing slightly forward-camera
            float[] xs = { -3.15f, -1.08f, 1.08f, 3.15f };
            float[] zs = { 0.45f, -0.35f, -0.35f, 0.45f };
            float[] yaws = { 26f, 10f, -10f, -26f };
            for (int i = 0; i < 4; i++)
            {
                if (!catalog) continue;
                var rig = catalog.Spawn(i, ParadeVehicles[i], titleStage);
                if (!rig) continue;
                rig.transform.localPosition = new Vector3(xs[i], 0f, zs[i]);
                rig.transform.localRotation = Quaternion.Euler(0f, yaws[i], 0f);
                rig.SetBodyColor(ParadePaints[i]);
                paradeRigs[i] = rig;
                paradeRestPos[i] = rig.transform.localPosition;
            }
        }

        void LoadTitleBackdrop(int nextIdx)
        {
            var list = CourseCatalog.Courses;
            titlePrevIdx = titleSceneIdx;
            titleBgPrev = titleBgCur;
            titleSceneIdx = (nextIdx + list.Length) % list.Length;
            titleBgCur = Resources.Load<Texture2D>("Scenery/" + list[titleSceneIdx].id);
            if (!titleBgCur && coursePreviews != null && titleSceneIdx < coursePreviews.Length)
                titleBgCur = coursePreviews[titleSceneIdx];
            titleSceneTimer = 0f;
        }

        void OnDestroy()
        {
            if (guest) Destroy(guest.gameObject);
            if (view) view.Release();
            if (titleView) titleView.Release();
            if (shadow) Destroy(shadow);
            if (stage) Destroy(stage.gameObject);
            if (titleStage) Destroy(titleStage.gameObject);
        }

        void Spawn()
        {
            if (preview) Destroy(preview.gameObject);
            preview = catalog ? catalog.Spawn(GameSession.Driver, GameSession.Vehicle, stage) : null;
            if (preview) preview.SetBodyColor(GameSession.Paint);
        }

        void SyncTargetBarsImmediate()
        {
            var stats = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            shownBars[0] = KartRoster.SpeedBar(stats);
            shownBars[1] = KartRoster.AccelBar(stats);
            shownBars[2] = KartRoster.HandlingBar(stats);
            shownBars[3] = KartRoster.DriftBar(stats);
            shownBars[4] = KartRoster.WeightBar(stats);
        }

        void Choose(int driver, int vehicle)
        {
            int nextDriver = (driver + 4) % 4;
            int nextVehicle = (vehicle + KartRoster.VehicleNames.Length) % KartRoster.VehicleNames.Length;
            bool driverChanged = nextDriver != GameSession.Driver;
            bool vehicleChanged = nextVehicle != GameSession.Vehicle;
            GameSession.Driver = nextDriver;
            GameSession.Vehicle = nextVehicle;
            GameSession.Save();
            Spawn();
            if (driverChanged) driverPopAt = Time.unscaledTime;
            if (vehicleChanged) vehiclePopAt = Time.unscaledTime;
            KartAudio.PlayUiSelect();
            if (driverChanged) KartAudio.PlayDriverVoice(GameSession.Driver, "idle", 1, 0.35f);
        }

        void EnterGarage()
        {
            if (!showingTitle || GameTransition.Busy) return;
            GameSession.TitleDismissed = true;
            KartAudio.PlayUiStart();
            KartAudio.PlayDriverVoice(GameSession.Driver, "start", 1, 0.2f);
            GameTransition.QuickFade(() =>
            {
                showingTitle = false;
                showSound = false;
                showControls = false;
            });
        }

        void ReturnToTitle()
        {
            if (showingTitle || GameTransition.Busy) return;
            KartAudio.PlayUiBack();
            GameTransition.QuickFade(() =>
            {
                showingTitle = true;
                titleEnteredAt = Time.unscaledTime;
                showSound = false;
                showControls = false;
            });
        }

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // Toggle camera activity so only the active 3D stage renders each frame
            if (titleCam) titleCam.enabled = showingTitle;
            if (studio) studio.enabled = !showingTitle;

            if (showingTitle)
            {
                UpdateTitle(udt);
                return;
            }
            UpdateGarage(udt);
        }

        void UpdateTitle(float dt)
        {
            titleSceneTimer += dt;
            if (titleSceneTimer >= 7.5f) LoadTitleBackdrop(titleSceneIdx + 1);

            if (titleCam && titleStage)
            {
                // Slow scenic orbit (approx 5 deg/s gentle pendulum) framing all 4 karts
                float t = Time.unscaledTime;
                float angle = Mathf.Sin(t * 0.22f) * 14f * Mathf.Deg2Rad;
                float camDist = 9.5f;
                Vector3 focus = titleStage.position + new Vector3(0f, 0.80f, 0f);
                titleCam.transform.position = focus + new Vector3(Mathf.Sin(angle) * camDist, 2.05f + 0.12f * Mathf.Sin(t * 0.6f), Mathf.Cos(angle) * camDist);
                titleCam.transform.LookAt(focus);

                for (int i = 0; i < 4; i++)
                {
                    var rig = paradeRigs[i];
                    if (!rig) continue;
                    // Living idle breathing bob + gentle steering motion (nothing is statuary!)
                    float bob = 0.03f * Mathf.Sin(t * 2.4f + i * 1.3f);
                    rig.transform.localPosition = paradeRestPos[i] + Vector3.up * bob;
                    rig.Tick(2.4f, Mathf.Sin(t * 0.8f + i * 1.1f) * 0.4f, dt);
                }
            }

            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (showSound) { showSound = false; KartAudio.PlayUiBack(); }
                else if (showControls) { showControls = false; KartAudio.PlayUiBack(); }
                else Application.Quit();
                return;
            }
            if (!showSound && !showControls && Time.unscaledTime - titleEnteredAt > 0.35f)
            {
                bool anyConfirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                    || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.JoystickButton7);
                if (anyConfirm || (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2)))
                    EnterGarage();
            }
        }

        void UpdateGarage(float dt)
        {
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4)) Choose(GameSession.Driver - 1, GameSession.Vehicle);
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5)) Choose(GameSession.Driver + 1, GameSession.Vehicle);
            for (int i = 0; i < 8; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Choose(GameSession.Driver, i);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Choose(GameSession.Driver, GameSession.Vehicle - 1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Choose(GameSession.Driver, GameSession.Vehicle + 1);
            if (Input.GetKeyDown(KeyCode.Tab)) { GameSession.Mode = TabModes[(Tab(GameSession.Mode) + 1) % 3]; GameSession.Save(); KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.X))
            {
                var entries = CourseCatalog.Courses;
                int current = System.Array.FindIndex(entries, c => c.id == GameSession.Course);
                int step = Input.GetKeyDown(KeyCode.Z) ? -1 : 1;
                GameSession.Course = entries[(current + step + entries.Length) % entries.Length].id;
                coursePopAt = Time.unscaledTime;
                GameSession.Save();
                KartAudio.PlayUiSelect();
            }
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
            if (!showControls && !showSound && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.JoystickButton7))) StartRace();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (showSound) { showSound = false; KartAudio.PlayUiBack(); }
                else if (showControls) { showControls = false; KartAudio.PlayUiBack(); }
                else ReturnToTitle();
            }

            // Smoothly animate stat bars (craft-game-floors: game-feel — numbers animate, never snap)
            var stats = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            float[] targets = { KartRoster.SpeedBar(stats), KartRoster.AccelBar(stats), KartRoster.HandlingBar(stats), KartRoster.DriftBar(stats), KartRoster.WeightBar(stats) };
            float k = 1f - Mathf.Exp(-12f * dt);
            for (int i = 0; i < 5; i++) shownBars[i] = Mathf.Lerp(shownBars[i], targets[i], k);

            float turn = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            if (!draggingPreview)
            {
                spinVelocity = Mathf.MoveTowards(spinVelocity, turn != 0 ? turn * 120f : 18f, 240f * dt);
                spin += spinVelocity * dt;
            }
            stage.rotation = Quaternion.Euler(0, spin, 0);

            if (backdropId != GameSession.Course)
            {
                backdropId = GameSession.Course;
                backdrop = Resources.Load<Texture2D>("Scenery/" + backdropId);
                if (guest) Destroy(guest.gameObject);
                var source = CourseCatalog.Find(backdropId)?.story == true ? null :
                    Resources.Load<Courses.TracksideCrew>("Crew/" + backdropId);
                if (source)
                {
                    guest = Instantiate(source, stage.position + new Vector3(-1.67f, .015f, .22f), Quaternion.Euler(0, 154, 0));
                    guest.transform.localScale = Vector3.one * .62f;
                    guest.Bind();
                }
            }
            if (guest) guest.Pose(Time.time);
            float h = GameSession.Vehicle >= 6 ? .81f : GameSession.Vehicle == 5 ? .89f : GameSession.Vehicle >= 3 ? .94f : .77f;
            Vector3 focus = stage.position + Vector3.up * h - Vector3.right * .39f;
            studio.transform.position = focus + new Vector3(0, 1.75f, 5.8f);
            studio.transform.LookAt(focus);
            studio.orthographicSize = GameSession.Vehicle >= 6 ? 1.40f : GameSession.Vehicle == 5 ? 1.49f : GameSession.Vehicle >= 3 ? 1.32f : 1.30f;
            if (preview) preview.Tick(0f, Mathf.Sin(Time.time * .7f) * .35f, dt);
        }

        public void StartRace()
        {
            if (GameTransition.Busy) return;
            var course = CourseCatalog.Find(GameSession.Course);
            if (course == null) return;
            KartAudio.PlayUiStart();
            GameSession.FromMenu = true;
            GameSession.TitleDismissed = true;
            GameSession.Save();
            GameTransition.FadeToScene(course.scene);
        }

        void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / W, Screen.height / H);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - W * scale) / 2, (Screen.height - H * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));

            if (showingTitle)
            {
                DrawTitleScreen();
                if (showControls) DrawControls();
                if (showSound) showSound = KartAudioUi.DrawModal(W, H);
                return;
            }

            DrawGarageScreen();
            if (showControls) DrawControls();
            if (showSound) showSound = KartAudioUi.DrawModal(W, H);
        }

        // ------------------------------------------------------------------ 1) Title Screen
        void DrawTitleScreen()
        {
            float now = Time.unscaledTime;
            float enter = UiEase.OutCubic(Mathf.Clamp01((now - titleEnteredAt) / 0.55f));
            GameUi.DrawBackdrop(W, H);

            // Full-bleed panoramic storybook scenery with slow Ken Burns pan & smooth crossfade
            float panX = Mathf.Sin(now * 0.14f) * 36f;
            var bgRect = new Rect(-44f + panX, -24f, W + 88f, H + 48f);
            float cross = Mathf.Clamp01(titleSceneTimer / 1.4f);
            if (titleBgPrev && cross < 1f)
                GUI.DrawTexture(bgRect, titleBgPrev, ScaleMode.ScaleAndCrop, false);
            if (titleBgCur)
            {
                GUI.color = new Color(1f, 1f, 1f, titleBgPrev ? cross : 1f);
                GUI.DrawTexture(bgRect, titleBgCur, ScaleMode.ScaleAndCrop, false);
                GUI.color = Color.white;
            }

            // Gentle edge framing & warm sunlit footer bar so the vibrant scenery stays bright and clear!
            GUI.DrawTexture(new Rect(0, 0, W, H), GameUi.SoftVignette, ScaleMode.StretchToFill, true);
            GameUi.Fill(new Rect(0, H - 110f, W, 110f), new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, .34f));

            // Drifting pastel ambient motes (storybook petals & stars)
            Color[] moteColors = { GameUi.Cream, GameUi.Sun, GameUi.Berry, GameUi.Mint };
            for (int i = 0; i < moteSeed.Length; i++)
            {
                float seed = moteSeed[i];
                float u = Mathf.Repeat(now * (0.045f + (i % 4) * 0.012f) + seed, 1f);
                float mx = Mathf.Repeat((seed * 417f + now * (18f + (i % 3) * 8f) + Mathf.Sin(now * 1.2f + seed) * 24f), W + 80f) - 40f;
                float my = H * 0.92f - u * (H * 0.88f);
                float alpha = Mathf.Sin(u * Mathf.PI) * 0.72f;
                float sz = 6f + (i % 3) * 4f;
                Color mc = GameUi.WithAlpha(moteColors[i % moteColors.Length], alpha);
                if (i % 3 == 0) GameUi.Text(new Rect(mx - sz, my - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.4f), mc, true, TextAnchor.MiddleCenter);
                else GameUi.Fill(new Rect(mx - sz * 0.5f, my - sz * 0.5f, sz, sz), mc, sz * 0.5f);
            }

            // Live 3D 4-kart parade stage across lower-center of the frame
            float paradeY = 212f + (1f - enter) * 26f;
            if (shadow)
            {
                float[] sx = { 216f, 474f, 738f, 996f };
                float[] sy = { 548f, 560f, 560f, 548f };
                for (int i = 0; i < 4; i++)
                    GUI.DrawTexture(new Rect(sx[i] - 96f, sy[i] - 18f, 192f, 36f), shadow);
            }
            if (titleView)
                GUI.DrawTexture(new Rect(0f, paradeY, W, 456f), titleView, ScaleMode.ScaleToFit, true);

            // Top utility bar (sound, controls, quit)
            var curCourse = CourseCatalog.Courses[titleSceneIdx];
            GameUi.HudBox(new Rect(28, 22, 260, 36), 18f);
            GameUi.Text(new Rect(42, 22, 234, 36), $"코스 미리보기  ·  {curCourse.name}", 13, GameUi.Cream, true);

            if (GameUi.Button(new Rect(W - 364, 22, 116, 36), KartAudio.Muted ? "음소거" : "사운드 · 설정", showSound ? GameUi.Mint : GameUi.HudGlass, showSound ? GameUi.Ink : GameUi.Cream, 13, true, 18f))
            { showSound = !showSound; if (showSound) showControls = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 238, 22, 108, 36), "조작법  F1", showControls ? GameUi.Mint : GameUi.HudGlass, showControls ? GameUi.Ink : GameUi.Cream, 13, true, 18f))
            { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 120, 22, 92, 36), "종료", GameUi.HudGlass, GameUi.Cream, 13, true, 18f))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Storybook Title Logo Lockup (upper center) with bright sunburst halo & crisp cocoa outline
            float bobY = Mathf.Sin(now * 2.1f) * 4f + (1f - enter) * -22f;
            float logoY = 64f + bobY;

            // Subtle translucent sky-pill scrim behind logo so title reads sharply over bright clouds too
            GUI.color = GameUi.WithAlpha(GameUi.Ink, 0.36f);
            GUI.DrawTexture(new Rect(W * 0.5f - 360f, logoY + 6f, 720f, 174f), GameUi.RadialGlow);
            GUI.color = Color.white;

            // Golden ribbon pill above logo
            var ribbon = new Rect(W * 0.5f - 186f, logoY, 372f, 32f);
            GameUi.Fill(new Rect(ribbon.x, ribbon.y + 3f, ribbon.width, ribbon.height), new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .35f), 16f);
            GameUi.Fill(ribbon, GameUi.Cream, 16f);
            GameUi.Outline(ribbon, GameUi.Sun, 2f, 16f);
            GameUi.Text(ribbon, "★   파스텔 스토리북 카트 레이싱   ★", 14, GameUi.Cocoa, true, TextAnchor.MiddleCenter);

            // Main Title "CART GAME" with crisp storybook outline + warm golden drop shadow
            var titleR = new Rect(0, logoY + 34f, W, 96f);
            GameUi.Text(new Rect(titleR.x, titleR.y + 7f, titleR.width, titleR.height), "CART  GAME", 78, new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, .72f), true, TextAnchor.MiddleCenter);
            for (int ox = -3; ox <= 3; ox += 3)
                for (int oy = -2; oy <= 4; oy += 3)
                    if (ox != 0 || oy != 0)
                        GameUi.Text(new Rect(titleR.x + ox, titleR.y + oy, titleR.width, titleR.height), "CART  GAME", 78, GameUi.Cocoa, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(titleR.x, titleR.y + 1f, titleR.width, titleR.height), "CART  GAME", 78, GameUi.Sun, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(titleR.x, titleR.y - 2f, titleR.width, titleR.height), "CART  GAME", 78, GameUi.Cream, true, TextAnchor.MiddleCenter);

            // Crisp subtitle pill
            var subPill = new Rect(W * 0.5f - 280f, logoY + 132f, 560f, 32f);
            GameUi.HudBox(subPill, 16f, GameUi.WithAlpha(GameUi.Sun, 0.55f));
            GameUi.Text(subPill, "11개 테마 코스  ·  4인 로컬 분할 화면  ·  온라인 멀티 & 휴대폰 핸들", 15, GameUi.Cream, true, TextAnchor.MiddleCenter);

            // Pulsing interactive start CTA (craft-game-floors: 1.6s pulse on unscaled time)
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (Mathf.PI * 2f / 1.6f));
            float ctaScale = 1f + 0.03f * pulse;
            float ctaW = 356f * ctaScale, ctaH = 58f * ctaScale;
            var ctaR = new Rect(W * 0.5f - ctaW * 0.5f, H - 122f - (ctaH - 58f) * 0.5f, ctaW, ctaH);

            // Soft golden halo under CTA
            GUI.color = GameUi.WithAlpha(GameUi.Sun, 0.25f + 0.25f * pulse);
            GUI.DrawTexture(new Rect(ctaR.x - 42f, ctaR.y - 24f, ctaR.width + 84f, ctaR.height + 48f), GameUi.RadialGlow);
            GUI.color = Color.white;

            if (GameUi.ButtonEx(ctaR, "시작하기   ›", GameUi.Sun, GameUi.Ink, 23, true, 29f, focused: true))
                EnterGarage();

            // Subtle pulsing "PRESS ANY KEY" caption
            GameUi.ShadowText(new Rect(0, H - 54f, W, 24f), "아무 키나 누르거나 클릭하여 차고로 입장하세요  ·  PRESS ANY KEY", 13,
                GameUi.WithAlpha(GameUi.Cream, 0.58f + 0.42f * pulse), true, TextAnchor.MiddleCenter, 1.5f);

            // Footer feature chips
            GameUi.Text(new Rect(28, H - 30f, 400, 20), "4 RACERS  ·  8 VEHICLES  ·  11 COURSES", 11, GameUi.WithAlpha(GameUi.Cream, 0.72f), true);
            GameUi.Text(new Rect(W - 428, H - 30f, 400, 20), "WASD / GAMEPAD / PHONE CONTROLLER", 11, GameUi.WithAlpha(GameUi.Cream, 0.72f), true, TextAnchor.MiddleRight);
        }

        // ------------------------------------------------------------------ 2) Garage Menu
        void DrawGarageScreen()
        {
            GameUi.DrawBackdrop(W, H);

            // Header bar with warm ink + golden accent stripe
            GameUi.Fill(new Rect(0, 0, W, 74), GameUi.Ink);
            GameUi.Fill(new Rect(0, 72, W, 3), GameUi.Sun);

            if (GameUi.Button(new Rect(22, 19, 86, 36), "‹ 타이틀", new Color(.22f, .29f, .40f), GameUi.Cream, 14, true, 18f))
                ReturnToTitle();
            GameUi.Text(new Rect(122, 11, 220, 52), "CART  GAME", 28, GameUi.Sun, true);

            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(366 + i * 162, 15, 150, 44);
                bool on = Tab(GameSession.Mode) == i;
                if (GameUi.Button(r, ModeNames[i], on ? GameUi.Mint : new Color(.22f, .30f, .41f), on ? GameUi.Ink : GameUi.Cream, 17, true, 14f) && !on)
                {
                    GameSession.Mode = TabModes[i]; GameSession.Save(); KartAudio.PlayUiClick();
                }
            }
            if (GameUi.Button(new Rect(W - 364, 19, 120, 36), KartAudio.Muted ? "음소거" : "사운드 · 설정", showSound ? GameUi.Mint : new Color(.22f, .30f, .41f), showSound ? GameUi.Ink : GameUi.Cream, 13, true, 16f))
            { showSound = !showSound; if (showSound) showControls = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 234, 19, 106, 36), "조작법 F1", showControls ? GameUi.Mint : new Color(.22f, .30f, .41f), showControls ? GameUi.Ink : GameUi.Cream, 14, true, 16f))
            { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 118, 19, 92, 36), "종료", new Color(.22f, .30f, .41f), GameUi.Cream, 14, true, 16f))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Left Column: Showcase Preview + Animated Stats
            GameUi.Chip(new Rect(36, 94, 154, 28), $"{KartRoster.VehicleKinds[GameSession.Vehicle]}  ·  {GameSession.Vehicle + 1:00}", GameUi.Ink, GameUi.Mint, 13);
            GameUi.Text(new Rect(36, 125, 554, 52), KartRoster.VehicleNames[GameSession.Vehicle], 38, GameUi.Ink, true);
            GameUi.Text(new Rect(38, 178, 554, 24), $"{KartRoster.DriverNames[GameSession.Driver]}  ·  {KartRoster.DriverNotes[GameSession.Driver]}", 16, GameUi.Muted, true);

            var courses = CourseCatalog.Courses;
            var selected = CourseCatalog.Find(GameSession.Course) ?? courses[0];
            int ci = System.Array.IndexOf(courses, selected);

            var stageCard = new Rect(36, 210, 554, 384);
            GameUi.CardBox(stageCard, GameUi.Ink, 22f, GameUi.Cocoa, 7f);

            var photoR = new Rect(stageCard.x, stageCard.y, stageCard.width, 310f);
            Texture2D landscape = backdrop;
            if (!landscape && coursePreviews != null && ci < coursePreviews.Length) landscape = coursePreviews[ci];
            if (landscape)
                GUI.DrawTexture(photoR, landscape, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(22, 22, 0, 0));

            // Interactive mouse drag to spin the 3D kart preview
            var ev = Event.current;
            if (!showControls && !showSound)
            {
                if (ev.type == EventType.MouseDown && photoR.Contains(ev.mousePosition)) { draggingPreview = true; dragLastX = ev.mousePosition.x; }
                if (ev.type == EventType.MouseUp) draggingPreview = false;
                if (draggingPreview && ev.type == EventType.MouseDrag)
                {
                    float dx = ev.mousePosition.x - dragLastX;
                    dragLastX = ev.mousePosition.x;
                    spin -= dx * 0.65f;
                    spinVelocity = 0f;
                }
            }

            GUI.DrawTexture(new Rect(95, 452, 336, 56), shadow);
            if (guest) GUI.DrawTexture(new Rect(414, 457, 102, 26), shadow);
            if (view) GUI.DrawTexture(new Rect(40, 220, 544, 304), view, ScaleMode.ScaleToFit, true);

            // Subtle drag hint badge
            GameUi.Fill(new Rect(photoR.xMax - 122, photoR.y + 12, 110, 24), new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, .62f), 12f);
            GameUi.Text(new Rect(photoR.xMax - 122, photoR.y + 12, 110, 24), "드래그 / A·D 회전", 11, GameUi.Cream, true, TextAnchor.MiddleCenter);

            // Bottom course strip inside stage card
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci]) GUI.DrawTexture(new Rect(50, 526, 40, 40), symbols[ci], ScaleMode.ScaleToFit);
            GameUi.Text(new Rect(98, 522, 356, 26), $"{ci + 1:00}  {selected.name}   ·   {selected.lengthMetres:0}m", 17, GameUi.Sun, true);
            GameUi.Text(new Rect(98, 550, 474, 24), DrivingTip(selected.id), 14, GameUi.Cream);
            if (GameSession.Course == "course10" &&
                GameUi.Button(new Rect(468, 524, 108, 30), GameSession.ForestMist ? "안개 켜짐" : "안개 꺼짐",
                    GameSession.ForestMist ? GameUi.Mint : GameUi.Card, GameUi.Ink, 14, true, 10f))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }

            // Smoothly animated stat bars (3 x 2 grid) inside a neat cream pill strip
            var statCard = new Rect(36, 606, 554, 78);
            GameUi.CardBox(statCard, GameUi.Cream, 16f, GameUi.CardBorder, 4f);
            string[] labels = { "최고 속도", "가속", "핸들링", "드리프트", "무게" };
            for (int i = 0; i < labels.Length; i++)
            {
                float x = statCard.x + 16 + (i % 3) * 178, y = statCard.y + 14 + (i / 3) * 30;
                GameUi.Text(new Rect(x, y, 64, 22), labels[i], 13, GameUi.Ink, true);
                GameUi.Bar(new Rect(x + 66, y + 6, 98, 10), shownBars[i], i == 4 ? GameUi.Sun : GameUi.Mint);
            }

            // Right Selection Panel
            var panel = new Rect(612, 92, 632, 608);
            GameUi.CardBox(panel, GameUi.Cream, 24f, GameUi.CardBorder, 7f);
            float px = panel.x + 24, pw = panel.width - 48, y0 = panel.y + 12;

            // 1) Characters (4 cards)
            GameUi.Text(new Rect(px, y0, 200, 26), "캐릭터", 18, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, y0, 140, 26), "Q / E · LB / RB", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float dPop = Mathf.Clamp01((Time.unscaledTime - driverPopAt) / 0.22f);
            for (int i = 0; i < 4; i++)
            {
                bool on = GameSession.Driver == i;
                var baseR = new Rect(px + i * (pw / 4), y0 + 28, pw / 4 - 8, 76);
                float sc = on && dPop < 1f ? Mathf.Lerp(0.92f, 1f, UiEase.OutBack(dPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.MintSoft : GameUi.Card, 13f);
                GameUi.Outline(r, on ? GameUi.Mint : GameUi.CardBorder, on ? 2.5f : 1f, 13f);
                if (driverIcons != null && i < driverIcons.Length && driverIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 4, r.y + 2, r.width - 8, r.height - 22), driverIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x + 7, r.y + 2, 26, 16), $"0{i + 1}", 11, GameUi.Muted, true);
                GameUi.Text(new Rect(r.x, r.yMax - 20, r.width, 18), DriverShortTraits[i], 11, on ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(i, GameSession.Vehicle);
            }

            // 2) Vehicles (8 cards in 4x2 grid)
            float yv = y0 + 112;
            GameUi.Text(new Rect(px, yv, 200, 26), "탈것", 18, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, yv, 140, 26), "1 - 8 · ◀ ▶", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float vPop = Mathf.Clamp01((Time.unscaledTime - vehiclePopAt) / 0.22f);
            for (int i = 0; i < 8; i++)
            {
                bool on = GameSession.Vehicle == i;
                var baseR = new Rect(px + (i % 4) * (pw / 4), yv + 28 + (i / 4) * 74, pw / 4 - 8, 68);
                float sc = on && vPop < 1f ? Mathf.Lerp(0.92f, 1f, UiEase.OutBack(vPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.MintSoft : GameUi.Card, 12f);
                GameUi.Outline(r, on ? GameUi.Mint : GameUi.CardBorder, on ? 2.5f : 1f, 12f);
                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 6, r.y + 2, r.width - 12, r.height - 22), vehicleIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x, r.yMax - 20, r.width, 18), KartRoster.VehicleNames[i], 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x + 6, r.y + 2, 20, 14), (i + 1).ToString(), 10, GameUi.Muted, true);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(GameSession.Driver, i);
            }

            // 3) Paint Swatches
            float yc = yv + 180;
            if (GameSession.Vehicle == 0)
            {
                GameUi.Text(new Rect(px, yc, 80, 24), "차체 색", 14, GameUi.Ink, true);
                for (int i = 0; i < KartRoster.PaintPresets.Length; i++)
                {
                    var r = new Rect(px + 78 + i * 38, yc + 1, 28, 22);
                    Color32 c = KartRoster.PaintPresets[i];
                    bool on = c.r == GameSession.Paint.r && c.g == GameSession.Paint.g && c.b == GameSession.Paint.b;
                    if (on) GameUi.Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), GameUi.Ink, 9f);
                    GameUi.Fill(r, c, 7f);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Paint = c; GameSession.Save(); if (preview) preview.SetBodyColor(c); KartAudio.PlayUiClick(); }
                }
            }
            else GameUi.Text(new Rect(px, yc, pw, 24), "차체 색은 기본 카트(1번)에서 바꿀 수 있어요", 13, GameUi.Muted);

            // 4) Courses: Readable 2-row visual grid (6 + 5) showing icon + number + short name!
            float yk = yc + 32;
            GameUi.Text(new Rect(px, yk, 160, 24), "코스   Z / X", 18, GameUi.Ink, true);
            float bestCourse = GameSession.BestRace(GameSession.Course, GameSession.Laps);
            string courseRight = bestCourse > 0f ? $"최고 {GameUi.Time(bestCourse)}  ·  {selected.subtitle}" : $"{selected.lengthMetres:0} m  ·  {selected.subtitle}";
            GameUi.Text(new Rect(px + 132, yk, pw - 132, 24), courseRight, 13, GameUi.Muted, true, TextAnchor.MiddleRight);

            float cPop = Mathf.Clamp01((Time.unscaledTime - coursePopAt) / 0.22f);
            const int Cols = 6;
            float cw = pw / Cols;
            for (int i = 0; i < courses.Length; i++)
            {
                int row = i / Cols, col = i % Cols;
                float rowOffset = row == 1 ? cw * 0.5f : 0f; // center the 5 courses on row 2
                var baseR = new Rect(px + rowOffset + col * cw, yk + 28 + row * 56, cw - 6, 50);
                bool on = GameSession.Course == courses[i].id;
                float sc = on && cPop < 1f ? Mathf.Lerp(0.92f, 1f, UiEase.OutBack(cPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.Ink : GameUi.Card, 11f);
                GameUi.Outline(r, on ? GameUi.Sun : GameUi.CardBorder, on ? 2.2f : 1f, 11f);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);
                if (symbols[i]) GUI.DrawTexture(new Rect(r.x + 5, r.y + 6, 26, 26), symbols[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x + 33, r.y + 4, r.width - 37, 18), $"{i + 1:00}", 12, on ? GameUi.Sun : GameUi.Muted, true);
                string shortName = ShortCourseName(courses[i].id);
                GameUi.Text(new Rect(r.x + 4, r.yMax - 20, r.width - 8, 18), shortName, 11, on ? GameUi.Cream : GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                {
                    GameSession.Course = courses[i].id; coursePopAt = Time.unscaledTime; GameSession.Save(); KartAudio.PlayUiSelect();
                }
            }

            // 5) Mode options
            float yo = yk + 148;
            if (GameSession.Mode != GameMode.Online)
            {
                GameUi.Text(new Rect(px, yo, 70, 30), "바퀴 수", 14, GameUi.Ink, true);
                int[] lapChoices = { 1, 3, 5 };
                for (int i = 0; i < lapChoices.Length; i++)
                {
                    bool on = GameSession.Laps == lapChoices[i];
                    if (GameUi.Button(new Rect(px + 68 + i * 50, yo + 1, 44, 28), lapChoices[i].ToString(), on ? GameUi.Ink : GameUi.Card, on ? GameUi.Cream : GameUi.Ink, 14, true, 9f))
                    { GameSession.Laps = lapChoices[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
                }
                GameUi.Text(new Rect(px + 234, yo, 46, 30), "CPU", 14, GameUi.Ink, true);
                for (int i = 0; i < 4; i++)
                {
                    if (i == 3 && GameSession.Mode == GameMode.Local) break;
                    bool on = i == 3 ? GameSession.Mode == GameMode.TimeAttack : GameSession.Mode != GameMode.TimeAttack && GameSession.CpuLevel == i;
                    string label = i == 3 ? "없음" : CpuNames[i];
                    if (GameUi.Button(new Rect(px + 278 + i * 74, yo + 1, 68, 28), label, on ? GameUi.Ink : GameUi.Card, on ? GameUi.Cream : GameUi.Ink, 13, true, 9f))
                    {
                        if (i == 3) GameSession.Mode = GameMode.TimeAttack;
                        else { GameSession.CpuLevel = i; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                        GameSession.Save();
                        KartAudio.PlayUiClick();
                    }
                }
            }
            else GameUi.Text(new Rect(px, yo, pw, 30), "다음 화면에서 온라인 방을 만들거나 참가 코드로 합류합니다", 14, GameUi.Muted, true);

            // 6) Primary Start CTA
            if (GameUi.ButtonEx(new Rect(px, panel.yMax - 64, pw, 50), $"출발   ›   {ModeTitle(GameSession.Mode)}", GameUi.Sun, GameUi.Ink, 21, true, 16f, focused: !showControls && !showSound))
                StartRace();

            GameUi.Text(new Rect(36, H - 26, 560, 22), $"{ModeNote(GameSession.Mode)}   ·   Tab 모드   ·   Enter 출발   ·   Esc 타이틀", 13, GameUi.Muted, true);
        }

        static Rect ScaleCentered(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        void DrawControls()
        {
            var r = new Rect(230, 88, 820, 544);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, GameUi.Cream, 24f);
            GameUi.Text(new Rect(r.x + 30, r.y + 20, 400, 40), "조작법 안내", 26, GameUi.Ink, true);
            string[,] rows =
            {
                { "가속 / 브레이크·후진", "W, ↑ / S, ↓", "A / B, X (RT / LT)", "가속 페달 / 브레이크 페달" },
                { "조향", "A, D, ←, →", "왼쪽 스틱", "기울이기, 핸들 드래그, ◀ ▶" },
                { "드리프트 · 공중 액션", "Space, Shift", "RB", "드리프트 버튼" },
                { "아이템 (최대 2슬롯)", "E, Ctrl", "LB", "아이템 버튼" },
                { "뒤 보기", "C, Q", "Y", "뒤 보기 버튼" },
                { "일시정지 · 메뉴", "Esc", "Start", "—" },
            };
            string[] head = { "", "키보드", "게임패드", "휴대폰 (화면의 QR)" };
            float[] cols = { 30, 232, 404, 568 };
            for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 76, 220, 26), head[c], 14, GameUi.Muted, true);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                if (i % 2 == 0) GameUi.Fill(new Rect(r.x + 22, r.y + 106 + i * 46, r.width - 44, 40), GameUi.Card, 10f);
                for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 110 + i * 46, 230, 30), rows[i, c], 15, GameUi.Ink, c == 0);
            }
            GameUi.Text(new Rect(r.x + 30, r.yMax - 114, 760, 24), "코너에서 드리프트를 모았다가 떼면 가속 · 1 이후에 가속하면 스타트 대시 · 앞 카트 뒤 1초면 슬립스트림", 13, GameUi.Muted);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 86, 760, 24), "아이템은 주 슬롯 + 예비 슬롯 최대 2개 보유 가능! 주 슬롯 사용 시 예비 아이템이 자동으로 올라옵니다.", 13, GameUi.Ink, true);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 58, 760, 24), "대시 · 버블 · 꿀 · 물풍선 · 로켓 사탕 · 먹구름 · 트리플 대시   (뒤처질수록 역전 아이템 확률 상승)", 13, GameUi.Muted);
            if (GameUi.Button(new Rect(r.xMax - 134, r.y + 22, 104, 34), "닫기", GameUi.Ink, GameUi.Cream, 15)) { showControls = false; KartAudio.PlayUiBack(); }
        }
    }
}
