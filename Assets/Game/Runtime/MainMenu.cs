using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Courses;
using KartUnity.Garage;

namespace KartUnity.Game
{
    // Cozy Pastel Watercolor Storybook Front-End Shell:
    //  1) Animated Title Screen: Nano Banana hand-painted title logo emblem, fluttering pastel bunting,
    //     live 3D 4-kart parade with alternating playful hops, cycling panoramic scenery, drifting star-candy motes,
    //     pulsing butter-gold jelly CTA, and warm cream utility pills.
    //  2) Garage Menu: Sunlit sky-and-cream festival ribbon header (zero corporate dark navy!),
    //     interactive 3D kart showcase with character greeting hop & sparkle burst, course difficulty stars +
    //     hand-painted course crests + best-time trophy ribbon, animated stat bars, 2-row 11-course visual selector,
    //     and a dedicated "아이템 도감" (Item Guide) & Controls modal!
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
        Vector3 pilotRestPos, pilotRestScale = Vector3.one;
        Quaternion pilotRestRot = Quaternion.identity;
        float emoteAt = -99f;
        float spin = 30f, spinVelocity = 18f;
        bool draggingPreview;
        float dragLastX, dragDist;

        // Title live 3D 4-kart parade stage
        Transform titleStage;
        Camera titleCam;
        RenderTexture titleView;
        readonly GarageRig[] paradeRigs = new GarageRig[4];
        readonly Vector3[] paradeRestPos = new Vector3[4];
        readonly Vector3[] paradePilotRest = new Vector3[4];
        static readonly int[] ParadeVehicles = { 0, 1, 3, 6 };
        static readonly Color32[] ParadePaints =
        {
            new Color32(247, 168, 184, 255), new Color32(121, 195, 251, 255),
            new Color32(153, 192, 135, 255), new Color32(252, 227, 138, 255)
        };

        // Title scenery crossfade & floating motes
        bool showingTitle;
        float titleEnteredAt;
        int titleSceneIdx, titlePrevIdx = -1;
        float titleSceneTimer;
        Texture2D titleBgCur, titleBgPrev;
        readonly float[] moteSeed = new float[24];

        // Garage modals & animations
        bool showControls, showSound, showItemGuide;
        readonly Texture2D[] symbols = new Texture2D[CourseCatalog.Courses.Length];
        readonly float[] shownBars = new float[5];
        float driverPopAt = -99f, vehiclePopAt = -99f, coursePopAt = -99f;
        Texture2D shadow, backdrop;
        string backdropId;
        TracksideCrew guest;

        static readonly string[] ModeNames = { "싱글", "로컬 멀티", "온라인" };
        static readonly GameMode[] TabModes = { GameMode.Solo, GameMode.Local, GameMode.Online };
        static readonly string[] DriverShortTraits = { "균형", "속도+", "최고속", "고가속" };
        static readonly Color[] DriverPastels = { GameUi.Berry, GameUi.SkyTop, GameUi.Sun, GameUi.Lavender };
        static int Tab(GameMode m) => m == GameMode.Local ? 1 : m == GameMode.Online ? 2 : 0;
        static string ModeTitle(GameMode m) => m == GameMode.TimeAttack ? "타임 어택" : m == GameMode.Solo ? "싱글 · CPU 3대" : ModeNames[Tab(m)];
        static string ModeNote(GameMode m) => m == GameMode.Solo ? "CPU 3대와 레이스" : m == GameMode.TimeAttack ? "기록 도전 · 혼자 주행" : m == GameMode.Local ? "한 PC · 휴대폰 컨트롤러 · 분할 화면" : "참가 코드 또는 같은 네트워크";
        static readonly string[] CpuNames = { "쉬움", "보통", "어려움" };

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

        static int CourseStars(string id) => id switch
        {
            "course01" or "course02" or "course09" => 1,
            "course03" or "course04" or "course06" or "course07" => 2,
            _ => 3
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
            bool forceGuide = System.Array.IndexOf(args, "-kart-itemguide") >= 0;
            showingTitle = forceTitle || (!forceMenu && !forceGuide && !GameSession.TitleDismissed);
            if (forceGuide) showItemGuide = true;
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
                    shadow.SetPixel(x, y, new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .26f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f, 1f, r)))));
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
                paradePilotRest[i] = rig.pilot ? rig.pilot.transform.localPosition : Vector3.zero;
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
            if (preview)
            {
                preview.SetBodyColor(GameSession.Paint);
                if (preview.pilot)
                {
                    pilotRestPos = preview.pilot.transform.localPosition;
                    pilotRestRot = preview.pilot.transform.localRotation;
                    pilotRestScale = preview.pilot.transform.localScale;
                }
            }
        }

        void TriggerPreviewEmote()
        {
            emoteAt = Time.unscaledTime;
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
            if (driverChanged || vehicleChanged) TriggerPreviewEmote();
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
                showItemGuide = false;
                TriggerPreviewEmote();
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
                showItemGuide = false;
            });
        }

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (titleCam) titleCam.enabled = showingTitle;
            if (studio) studio.enabled = !showingTitle;

            if (showingTitle) { UpdateTitle(udt); return; }
            UpdateGarage(udt);
        }

        void UpdateTitle(float dt)
        {
            titleSceneTimer += dt;
            if (titleSceneTimer >= 7.5f) LoadTitleBackdrop(titleSceneIdx + 1);

            if (titleCam && titleStage)
            {
                float t = Time.unscaledTime;
                float angle = Mathf.Sin(t * 0.22f) * 14f * Mathf.Deg2Rad;
                float camDist = 9.5f;
                Vector3 focus = titleStage.position + new Vector3(0f, 0.80f, 0f);
                titleCam.transform.position = focus + new Vector3(Mathf.Sin(angle) * camDist, 2.05f + 0.12f * Mathf.Sin(t * 0.6f), Mathf.Cos(angle) * camDist);
                titleCam.transform.LookAt(focus);

                // Alternating playful character hops so the 4 racers feel alive & joyful on the Title screen!
                int activeHopper = Mathf.FloorToInt(t / 2.2f) % 4;
                float hopPhase = Mathf.Repeat(t, 2.2f);
                for (int i = 0; i < 4; i++)
                {
                    var rig = paradeRigs[i];
                    if (!rig) continue;
                    float bob = 0.03f * Mathf.Sin(t * 2.5f + i * 1.4f);
                    rig.transform.localPosition = paradeRestPos[i] + Vector3.up * bob;
                    if (rig.pilot)
                    {
                        float extraY = 0f;
                        if (i == activeHopper && hopPhase < 0.42f)
                        {
                            float u = hopPhase / 0.42f;
                            extraY = 0.24f * 4f * u * (1f - u);
                        }
                        rig.pilot.transform.localPosition = paradePilotRest[i] + Vector3.up * extraY;
                    }
                    rig.Tick(2.5f, Mathf.Sin(t * 0.85f + i * 1.1f) * 0.42f, dt);
                }
            }

            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (showSound) { showSound = false; KartAudio.PlayUiBack(); }
                else if (showControls) { showControls = false; KartAudio.PlayUiBack(); }
                else if (showItemGuide) { showItemGuide = false; KartAudio.PlayUiBack(); }
                else Application.Quit();
                return;
            }
            if (!showSound && !showControls && !showItemGuide && Time.unscaledTime - titleEnteredAt > 0.35f)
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
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.F2)) { showItemGuide = !showItemGuide; showSound = showControls = false; KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
            if (!showControls && !showSound && !showItemGuide && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.JoystickButton7))) StartRace();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (showSound) { showSound = false; KartAudio.PlayUiBack(); }
                else if (showControls) { showControls = false; KartAudio.PlayUiBack(); }
                else if (showItemGuide) { showItemGuide = false; KartAudio.PlayUiBack(); }
                else ReturnToTitle();
            }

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
                    Resources.Load<TracksideCrew>("Crew/" + backdropId);
                if (source)
                {
                    guest = Instantiate(source, stage.position + new Vector3(-1.67f, .015f, .22f), Quaternion.Euler(0, 154, 0));
                    guest.transform.localScale = Vector3.one * .62f;
                    guest.Bind();
                }
            }
            if (guest) guest.Pose(Time.time);

            // Interactive 3D Pilot Greeting Hop & Wiggle on selection / click!
            if (preview && preview.pilot)
            {
                float eAge = Time.unscaledTime - emoteAt;
                if (eAge >= 0f && eAge < 0.72f)
                {
                    float u1 = Mathf.Clamp01(eAge / 0.34f);
                    float u2 = Mathf.Clamp01((eAge - 0.34f) / 0.34f);
                    float hop = (eAge < 0.34f ? 0.24f * 4f * u1 * (1f - u1) : 0.14f * 4f * u2 * (1f - u2));
                    float wiggle = Mathf.Sin(eAge * Mathf.PI * 5f) * 10f * (1f - eAge / 0.72f);
                    float sq = 1f + 0.12f * Mathf.Sin(eAge * Mathf.PI * 4f) * (1f - eAge / 0.72f);
                    preview.pilot.transform.localPosition = pilotRestPos + Vector3.up * hop;
                    preview.pilot.transform.localRotation = pilotRestRot * Quaternion.Euler(0f, 0f, wiggle);
                    preview.pilot.transform.localScale = new Vector3(pilotRestScale.x / Mathf.Sqrt(sq), pilotRestScale.y * sq, pilotRestScale.z / Mathf.Sqrt(sq));
                }
                else
                {
                    float idle = Mathf.Sin(Time.unscaledTime * 2.6f) * 0.015f;
                    preview.pilot.transform.localPosition = pilotRestPos + Vector3.up * idle;
                    preview.pilot.transform.localRotation = pilotRestRot;
                    preview.pilot.transform.localScale = pilotRestScale;
                }
            }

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
                if (showControls) DrawControlsModal();
                if (showItemGuide) DrawItemGuideModal();
                if (showSound) showSound = KartAudioUi.DrawModal(W, H);
                return;
            }

            DrawGarageScreen();
            if (showControls) DrawControlsModal();
            if (showItemGuide) DrawItemGuideModal();
            if (showSound) showSound = KartAudioUi.DrawModal(W, H);
        }

        // ------------------------------------------------------------------ 1) Title Screen
        void DrawTitleScreen()
        {
            float now = Time.unscaledTime;
            float enter = UiEase.OutCubic(Mathf.Clamp01((now - titleEnteredAt) / 0.55f));
            GameUi.DrawBackdrop(W, H);

            // Full-bleed panoramic storybook scenery with slow Ken Burns pan & crossfade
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

            // Soft storybook paper vignette + warm cream meadow-glow footer scrim
            GUI.DrawTexture(new Rect(0, 0, W, H), GameUi.SoftVignette, ScaleMode.StretchToFill, true);
            GameUi.Fill(new Rect(0, H - 102f, W, 102f), new Color(GameUi.Cream.r, GameUi.Cream.g, GameUi.Cream.b, .38f));

            // Fluttering pastel festival bunting garland across top edge (full-bleed even on 21:9 ultrawide!)
            GameUi.DrawBunting(new Rect(-800, 0, W + 1600, 22f), 64, now, 0.94f);

            // Drifting pastel star-candy & blossom motes
            Color[] moteColors = { GameUi.Cream, GameUi.Sun, GameUi.Berry, GameUi.Mint, GameUi.SkyTop };
            for (int i = 0; i < moteSeed.Length; i++)
            {
                float seed = moteSeed[i];
                float u = Mathf.Repeat(now * (0.045f + (i % 4) * 0.012f) + seed, 1f);
                float mx = Mathf.Repeat((seed * 417f + now * (18f + (i % 3) * 8f) + Mathf.Sin(now * 1.2f + seed) * 24f), W + 80f) - 40f;
                float my = H * 0.92f - u * (H * 0.88f);
                float alpha = Mathf.Sin(u * Mathf.PI) * 0.80f;
                float sz = 7f + (i % 3) * 4f;
                Color mc = GameUi.WithAlpha(moteColors[i % moteColors.Length], alpha);
                if (i % 3 == 0) GameUi.Text(new Rect(mx - sz, my - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.5f), mc, true, TextAnchor.MiddleCenter);
                else GameUi.Fill(new Rect(mx - sz * 0.5f, my - sz * 0.5f, sz, sz), mc, sz * 0.5f);
            }

            // Live 3D 4-kart parade stage across lower-center of the frame
            float paradeY = 224f + (1f - enter) * 26f;
            if (shadow)
            {
                float[] sx = { 216f, 474f, 738f, 996f };
                float[] sy = { 560f, 572f, 572f, 560f };
                for (int i = 0; i < 4; i++)
                    GUI.DrawTexture(new Rect(sx[i] - 96f, sy[i] - 18f, 192f, 36f), shadow);
            }
            if (titleView)
                GUI.DrawTexture(new Rect(0f, paradeY, W, 456f), titleView, ScaleMode.ScaleToFit, true);

            // Top storybook cream-glass utility pills (NO dark navy boxes!)
            var curCourse = CourseCatalog.Courses[titleSceneIdx];
            if (!symbols[titleSceneIdx]) symbols[titleSceneIdx] = Resources.Load<Texture2D>("Symbols/" + curCourse.id);
            var previewPill = new Rect(24, 26, 276, 40);
            GameUi.HudBox(previewPill, 20f);
            if (symbols[titleSceneIdx]) GUI.DrawTexture(new Rect(previewPill.x + 8, previewPill.y + 5, 30, 30), symbols[titleSceneIdx], ScaleMode.ScaleToFit);
            GameUi.Text(new Rect(previewPill.x + 44, previewPill.y, previewPill.width - 52, previewPill.height), $"코스 미리보기  ·  {curCourse.name}", 13, GameUi.Ink, true);

            if (GameUi.Button(new Rect(W - 486, 26, 114, 38), "★ 아이템 도감", showItemGuide ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 13, true, 19f))
            { showItemGuide = !showItemGuide; showControls = showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 362, 26, 118, 38), KartAudio.Muted ? "음소거 중" : "♪ 사운드·설정", showSound ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 13, true, 19f))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 234, 26, 108, 38), "조작법  F1", showControls ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 13, true, 19f))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 116, 26, 92, 38), "종료", GameUi.Card, GameUi.Ink, 13, true, 19f))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Hand-Painted Nano Banana Watercolor Storybook Logo Emblem!
            float bobY = Mathf.Sin(now * 2.1f) * 5f + (1f - enter) * -22f;
            float logoY = 58f + bobY;

            // Soft warm sunlit cream halo behind logo so it pops effortlessly against any sky
            GUI.color = GameUi.WithAlpha(GameUi.Cream, 0.72f);
            GUI.DrawTexture(new Rect(W * 0.5f - 340f, logoY - 12f, 680f, 250f), GameUi.RadialGlow);
            GUI.color = Color.white;

            if (GameUi.TitleLogo)
            {
                float lw = 560f, lh = lw * (440f / 1024f);
                var logoR = new Rect(W * 0.5f - lw * 0.5f, logoY + 4f, lw, lh);
                GUI.DrawTexture(logoR, GameUi.TitleLogo, ScaleMode.ScaleToFit, true);
            }
            else
            {
                var titleR = new Rect(0, logoY + 34f, W, 96f);
                GameUi.OutlinedText(titleR, "CART  GAME", 78, GameUi.Sun, GameUi.Cocoa, TextAnchor.MiddleCenter, 4f);
            }

            // Crisp warm storybook subtitle pill underneath the logo
            var subPill = new Rect(W * 0.5f - 284f, logoY + 228f, 568f, 34f);
            GameUi.HudBox(subPill, 17f, GameUi.Sun);
            GameUi.Text(subPill, "★  11개 동화 코스  ·  4인 로컬 분할 화면  ·  온라인 & 휴대폰 핸들  ★", 14, GameUi.Ink, true, TextAnchor.MiddleCenter);

            // Pulsing interactive Butter-Gold Jelly Start CTA (1.6s pulse)
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (Mathf.PI * 2f / 1.6f));
            float ctaScale = 1f + 0.032f * pulse;
            float ctaW = 356f * ctaScale, ctaH = 60f * ctaScale;
            var ctaR = new Rect(W * 0.5f - ctaW * 0.5f, H - 122f - (ctaH - 60f) * 0.5f, ctaW, ctaH);

            GUI.color = GameUi.WithAlpha(GameUi.Sun, 0.35f + 0.30f * pulse);
            GUI.DrawTexture(new Rect(ctaR.x - 46f, ctaR.y - 24f, ctaR.width + 92f, ctaR.height + 48f), GameUi.RadialGlow);
            GUI.color = Color.white;

            if (GameUi.ButtonEx(ctaR, "시작하기   ›", GameUi.Sun, GameUi.Ink, 25, true, 30f, focused: !showControls && !showSound && !showItemGuide))
                EnterGarage();

            // Crisp storybook cocoa-outlined "PRESS ANY KEY" caption
            GameUi.OutlinedText(new Rect(0, H - 54f, W, 26f), "아무 키나 누르거나 클릭하여 차고로 입장하세요  ·  PRESS ANY KEY", 14,
                GameUi.WithAlpha(GameUi.Cream, 0.72f + 0.28f * pulse), GameUi.WithAlpha(GameUi.Cocoa, 0.85f), TextAnchor.MiddleCenter, 1.8f);

            // Warm cream footer feature chips
            GameUi.Chip(new Rect(24, H - 34f, 256, 24), "4 RACERS · 8 VEHICLES · 11 COURSES", GameUi.WithAlpha(GameUi.Cream, .88f), GameUi.Ink, 11);
            GameUi.Chip(new Rect(W - 294, H - 34f, 270, 24), "WASD / GAMEPAD / PHONE CONTROLLER", GameUi.WithAlpha(GameUi.Cream, .88f), GameUi.Ink, 11);
        }

        // ------------------------------------------------------------------ 2) Garage Menu
        void DrawGarageScreen()
        {
            GameUi.DrawBackdrop(W, H);

            // Sunlit Sky-to-Cream Storybook Ribbon Header with Pastel Bunting (ZERO corporate dark navy!)
            GameUi.DrawHeaderBar(W, 74f, withBunting: true);

            if (GameUi.Button(new Rect(18, 22, 86, 36), "‹ 타이틀", GameUi.Cream, GameUi.Ink, 14, true, 18f))
                ReturnToTitle();

            if (GameUi.TitleLogo)
                GUI.DrawTexture(new Rect(112, 13, 152, 54), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);
            else
                GameUi.OutlinedText(new Rect(116, 16, 156, 48), "CART GAME", 24, GameUi.Sun, GameUi.Cocoa, TextAnchor.MiddleLeft, 2f);

            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(282 + i * 144, 20, 134, 40);
                bool on = Tab(GameSession.Mode) == i;
                Color tabFill = on ? (i == 0 ? GameUi.Sun : i == 1 ? GameUi.Berry : GameUi.Mint) : GameUi.Cream;
                if (GameUi.Button(r, ModeNames[i], tabFill, GameUi.Ink, 16, true, 16f) && !on)
                {
                    GameSession.Mode = TabModes[i]; GameSession.Save(); KartAudio.PlayUiClick();
                }
            }

            if (GameUi.Button(new Rect(W - 486, 22, 114, 36), "★ 아이템 도감", showItemGuide ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 13, true, 16f))
            { showItemGuide = !showItemGuide; showControls = showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 362, 22, 118, 36), KartAudio.Muted ? "음소거 중" : "♪ 사운드·설정", showSound ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 13, true, 16f))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 234, 22, 108, 36), "조작법 F1", showControls ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 13, true, 16f))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 116, 22, 92, 36), "종료", GameUi.Card, GameUi.Ink, 13, true, 16f))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Left Column: Vehicle Identity, Live 3D Storybook Stage, Animated Stat Bars
            GameUi.Chip(new Rect(36, 90, 162, 28), $"{KartRoster.VehicleKinds[GameSession.Vehicle]}  ·  NO.{GameSession.Vehicle + 1:00}", GameUi.SunSoft, GameUi.Ink, 13);
            GameUi.Text(new Rect(36, 121, 554, 48), KartRoster.VehicleNames[GameSession.Vehicle], 36, GameUi.Ink, true);
            GameUi.BodyText(new Rect(38, 170, 554, 24), $"{KartRoster.DriverNames[GameSession.Driver]}  ·  {KartRoster.DriverNotes[GameSession.Driver]}", 15, GameUi.Muted, true);

            var courses = CourseCatalog.Courses;
            var selected = CourseCatalog.Find(GameSession.Course) ?? courses[0];
            int ci = System.Array.IndexOf(courses, selected);

            // Warm Cream-Framed 3D Stage Card (NO dark ink card!)
            var stageCard = new Rect(36, 200, 554, 394);
            GameUi.CardBox(stageCard, GameUi.Cream, 24f, GameUi.Cocoa, 7f);

            var photoR = new Rect(stageCard.x + 6, stageCard.y + 6, stageCard.width - 12, 302f);
            Texture2D landscape = backdrop;
            if (!landscape && coursePreviews != null && ci < coursePreviews.Length) landscape = coursePreviews[ci];
            if (landscape)
                GUI.DrawTexture(photoR, landscape, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(18, 18, 12, 12));
            GameUi.Outline(photoR, GameUi.WithAlpha(GameUi.Cocoa, .55f), 1.8f, 16f);

            // Interactive mouse drag to spin OR click to make the 3D character hop & cheer!
            var ev = Event.current;
            if (!showControls && !showSound && !showItemGuide)
            {
                if (ev.type == EventType.MouseDown && photoR.Contains(ev.mousePosition))
                {
                    draggingPreview = true; dragLastX = ev.mousePosition.x; dragDist = 0f;
                }
                if (ev.type == EventType.MouseUp && draggingPreview)
                {
                    draggingPreview = false;
                    if (dragDist < 8f)
                    {
                        TriggerPreviewEmote();
                        KartAudio.PlayDriverVoice(GameSession.Driver, "idle", 1, 0.25f);
                        KartAudio.PlayUiClick();
                    }
                }
                if (draggingPreview && ev.type == EventType.MouseDrag)
                {
                    float dx = ev.mousePosition.x - dragLastX;
                    dragLastX = ev.mousePosition.x;
                    dragDist += Mathf.Abs(dx);
                    spin -= dx * 0.65f;
                    spinVelocity = 0f;
                }
            }

            GUI.DrawTexture(new Rect(95, 444, 336, 56), shadow);
            if (guest) GUI.DrawTexture(new Rect(414, 449, 102, 26), shadow);
            if (view) GUI.DrawTexture(new Rect(40, 214, 544, 298), view, ScaleMode.ScaleToFit, true);

            // Sparkle burst overlay on character greeting emote!
            float eAge = Time.unscaledTime - emoteAt;
            if (eAge >= 0f && eAge < 0.70f)
            {
                float u = eAge / 0.70f;
                Vector2 center = new Vector2(photoR.x + photoR.width * 0.44f, photoR.y + photoR.height * 0.46f);
                Color[] scols = { GameUi.Sun, GameUi.Berry, GameUi.SkyTop, GameUi.Mint };
                for (int s = 0; s < 8; s++)
                {
                    float ang = (s * 45f + u * 45f) * Mathf.Deg2Rad;
                    float rad = 42f + 78f * UiEase.OutCubic(u);
                    Vector2 sp = center + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.72f);
                    float sz = Mathf.Lerp(18f, 8f, u);
                    GameUi.OutlinedText(new Rect(sp.x - sz, sp.y - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz),
                        GameUi.WithAlpha(scols[s % scols.Length], 1f - u), GameUi.WithAlpha(GameUi.Cocoa, (1f - u) * 0.8f), TextAnchor.MiddleCenter, 1.3f);
                }
            }

            // Friendly cream hint pill in top-right of stage
            GameUi.Chip(new Rect(photoR.xMax - 152, photoR.y + 10, 142, 24), "클릭 인사 · 드래그 회전", GameUi.WithAlpha(GameUi.Cream, .90f), GameUi.Ink, 11);

            // Best time golden trophy badge in top-left of stage when player has a record!
            float bestCourse = GameSession.BestRace(GameSession.Course, GameSession.Laps);
            if (bestCourse > 0f)
            {
                var trR = new Rect(photoR.x + 10, photoR.y + 10, 168, 30);
                GameUi.HudBox(trR, 15f, GameUi.Sun);
                if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(trR.x + 6, trR.y + 3, 24, 24), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
                GameUi.Text(new Rect(trR.x + 34, trR.y, trR.width - 40, trR.height), $"최고 {GameUi.Time(bestCourse)}", 13, GameUi.Ink, true);
            }

            // Bottom course info ribbon inside warm cream stage card (official hand-painted crest + difficulty stars + tip!)
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci])
            {
                var crR = new Rect(stageCard.x + 14, photoR.yMax + 10, 56, 56);
                GameUi.Fill(crR, GameUi.Card, 14f);
                GUI.DrawTexture(new Rect(crR.x + 3, crR.y + 3, 50, 50), symbols[ci], ScaleMode.ScaleToFit);
                GameUi.Outline(crR, GameUi.Cocoa, 1.8f, 14f);
            }
            int stars = CourseStars(selected.id);
            string starStr = new string('★', stars) + new string('☆', 3 - stars);
            GameUi.Text(new Rect(stageCard.x + 80, photoR.yMax + 10, 310, 26), $"{ci + 1:00}  {selected.name}", 18, GameUi.Ink, true);
            GameUi.Chip(new Rect(stageCard.xMax - 166, photoR.yMax + 10, 150, 24), $"{starStr}  ·  {selected.lengthMetres:0}m", GameUi.SunSoft, GameUi.Ink, 12);
            GameUi.BodyText(new Rect(stageCard.x + 80, photoR.yMax + 40, stageCard.width - 96, 26), DrivingTip(selected.id), 13, GameUi.Muted, true);

            if (GameSession.Course == "course10" &&
                GameUi.Button(new Rect(stageCard.xMax - 122, photoR.yMax + 40, 106, 28), GameSession.ForestMist ? "안개 켜짐" : "안개 꺼짐",
                    GameSession.ForestMist ? GameUi.Mint : GameUi.Card, GameUi.Ink, 12, true, 10f))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }

            // Smoothly animated storybook stat bars inside a cozy cream card
            var statCard = new Rect(36, 606, 554, 78);
            GameUi.CardBox(statCard, GameUi.Cream, 18f, GameUi.Cocoa, 5f);
            string[] labels = { "최고 속도", "가속", "핸들링", "드리프트", "무게" };
            Color[] barCols = { GameUi.Coral, GameUi.Sun, GameUi.Mint, GameUi.SkyTop, GameUi.Lavender };
            for (int i = 0; i < labels.Length; i++)
            {
                float x = statCard.x + 16 + (i % 3) * 178, y = statCard.y + 13 + (i / 3) * 30;
                GameUi.Text(new Rect(x, y, 64, 22), labels[i], 13, GameUi.Ink, true);
                GameUi.Bar(new Rect(x + 66, y + 6, 98, 11), shownBars[i], barCols[i]);
            }

            // Right Selection Panel
            var panel = new Rect(612, 88, 632, 612);
            GameUi.CardBox(panel, GameUi.Cream, 26f, GameUi.Cocoa, 7f);
            float px = panel.x + 24, pw = panel.width - 48, y0 = panel.y + 14;

            // 1) Characters (4 puffy pastel cards)
            GameUi.Text(new Rect(px, y0, 200, 24), "캐릭터", 18, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 150, y0, 150, 24), "Q / E · LB / RB", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float dPop = Mathf.Clamp01((Time.unscaledTime - driverPopAt) / 0.24f);
            for (int i = 0; i < 4; i++)
            {
                bool on = GameSession.Driver == i;
                var baseR = new Rect(px + i * (pw / 4), y0 + 27, pw / 4 - 8, 76);
                float sc = on && dPop < 1f ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(dPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                Color cardCol = on ? Color.Lerp(DriverPastels[i], Color.white, 0.55f) : GameUi.Card;
                GameUi.Fill(r, cardCol, 15f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.6f : 1.3f, 15f);
                if (driverIcons != null && i < driverIcons.Length && driverIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 4, r.y + 3, r.width - 8, r.height - 22), driverIcons[i], ScaleMode.ScaleToFit);
                GameUi.Fill(new Rect(r.x + 6, r.y + 5, 22, 16), DriverPastels[i], 8f);
                GameUi.Text(new Rect(r.x + 6, r.y + 5, 22, 16), $"0{i + 1}", 10, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x, r.yMax - 20, r.width, 18), DriverShortTraits[i], 12, on ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(i, GameSession.Vehicle);
            }

            // 2) Vehicles (8 cards in 4x2 grid)
            float yv = y0 + 111;
            GameUi.Text(new Rect(px, yv, 200, 24), "탈것", 18, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 150, yv, 150, 24), "1 - 8 · ◀ ▶", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float vPop = Mathf.Clamp01((Time.unscaledTime - vehiclePopAt) / 0.24f);
            for (int i = 0; i < 8; i++)
            {
                bool on = GameSession.Vehicle == i;
                var baseR = new Rect(px + (i % 4) * (pw / 4), yv + 27 + (i / 4) * 72, pw / 4 - 8, 66);
                float sc = on && vPop < 1f ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(vPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.MintSoft : GameUi.Card, 14f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.5f : 1.2f, 14f);
                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 6, r.y + 2, r.width - 12, r.height - 21), vehicleIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x, r.yMax - 19, r.width, 18), KartRoster.VehicleNames[i], 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x + 6, r.y + 2, 18, 14), (i + 1).ToString(), 10, GameUi.Muted, true);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(GameSession.Driver, i);
            }

            // 3) Puffy Jelly Paint Swatches
            float yc = yv + 176;
            if (GameSession.Vehicle == 0)
            {
                GameUi.Text(new Rect(px, yc, 76, 24), "차체 색", 14, GameUi.Ink, true);
                for (int i = 0; i < KartRoster.PaintPresets.Length; i++)
                {
                    var r = new Rect(px + 78 + i * 38, yc + 1, 28, 22);
                    Color32 c = KartRoster.PaintPresets[i];
                    bool on = c.r == GameSession.Paint.r && c.g == GameSession.Paint.g && c.b == GameSession.Paint.b;
                    if (on) GameUi.Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), GameUi.Sun, 11f);
                    GameUi.Fill(r, c, 9f);
                    GameUi.Fill(new Rect(r.x + 4, r.y + 3, r.width - 8, 4), new Color(1f, 1f, 1f, .42f), 2f);
                    GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.WithAlpha(GameUi.Cocoa, .55f), on ? 2.2f : 1.2f, 9f);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Paint = c; GameSession.Save(); if (preview) preview.SetBodyColor(c); KartAudio.PlayUiClick(); }
                }
            }
            else GameUi.BodyText(new Rect(px, yc, pw, 24), "차체 색은 기본 카트(1번)에서 바꿀 수 있어요", 13, GameUi.Muted);

            // 4) Courses: Cozy 2-row visual grid (6 + 5) with hand-painted course crests & butter-gold highlight!
            float yk = yc + 31;
            GameUi.Text(new Rect(px, yk, 140, 24), "코스   Z / X", 18, GameUi.Ink, true);
            GameUi.BodyText(new Rect(px + 132, yk, pw - 132, 24), selected.subtitle, 13, GameUi.Muted, true, TextAnchor.MiddleRight);

            float cPop = Mathf.Clamp01((Time.unscaledTime - coursePopAt) / 0.24f);
            const int Cols = 6;
            float cw = pw / Cols;
            for (int i = 0; i < courses.Length; i++)
            {
                int row = i / Cols, col = i % Cols;
                float rowOffset = row == 1 ? cw * 0.5f : 0f;
                var baseR = new Rect(px + rowOffset + col * cw, yk + 27 + row * 57, cw - 6, 51);
                bool on = GameSession.Course == courses[i].id;
                float sc = on && cPop < 1f ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(cPop)) : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.SunSoft : GameUi.Card, 13f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.5f : 1.2f, 13f);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);
                if (symbols[i]) GUI.DrawTexture(new Rect(r.x + 5, r.y + 5, 26, 26), symbols[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x + 33, r.y + 4, r.width - 37, 18), $"{i + 1:00}", 12, on ? GameUi.Cocoa : GameUi.Muted, true);
                GameUi.Text(new Rect(r.x + 3, r.yMax - 20, r.width - 6, 18), ShortCourseName(courses[i].id), 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                {
                    GameSession.Course = courses[i].id; coursePopAt = Time.unscaledTime; GameSession.Save(); KartAudio.PlayUiSelect();
                }
            }

            // 5) Mode options (puffy butter/mint toggles instead of dark navy blocks!)
            float yo = yk + 148;
            if (GameSession.Mode != GameMode.Online)
            {
                GameUi.Text(new Rect(px, yo, 64, 30), "바퀴 수", 14, GameUi.Ink, true);
                int[] lapChoices = { 1, 3, 5 };
                for (int i = 0; i < lapChoices.Length; i++)
                {
                    bool on = GameSession.Laps == lapChoices[i];
                    if (GameUi.Button(new Rect(px + 64 + i * 48, yo + 1, 42, 28), lapChoices[i].ToString(), on ? GameUi.Sun : GameUi.Card, GameUi.Ink, 14, true, 10f))
                    { GameSession.Laps = lapChoices[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
                }
                GameUi.Text(new Rect(px + 226, yo, 42, 30), "CPU", 14, GameUi.Ink, true);
                for (int i = 0; i < 4; i++)
                {
                    if (i == 3 && GameSession.Mode == GameMode.Local) break;
                    bool on = i == 3 ? GameSession.Mode == GameMode.TimeAttack : GameSession.Mode != GameMode.TimeAttack && GameSession.CpuLevel == i;
                    string label = i == 3 ? "없음" : CpuNames[i];
                    if (GameUi.Button(new Rect(px + 268 + i * 76, yo + 1, 70, 28), label, on ? GameUi.Mint : GameUi.Card, GameUi.Ink, 13, true, 10f))
                    {
                        if (i == 3) GameSession.Mode = GameMode.TimeAttack;
                        else { GameSession.CpuLevel = i; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                        GameSession.Save();
                        KartAudio.PlayUiClick();
                    }
                }
            }
            else GameUi.BodyText(new Rect(px, yo, pw, 30), "다음 화면에서 온라인 방을 만들거나 참가 코드로 합류합니다", 14, GameUi.Muted, true);

            // 6) Primary Puffy Butter-Gold Start CTA
            if (GameUi.ButtonEx(new Rect(px, panel.yMax - 64, pw, 52), $"출발하기   ›   {ModeTitle(GameSession.Mode)}", GameUi.Sun, GameUi.Ink, 22, true, 18f, focused: !showControls && !showSound && !showItemGuide))
                StartRace();

            GameUi.BodyText(new Rect(36, H - 28, 560, 22), $"{ModeNote(GameSession.Mode)}   ·   Tab 모드   ·   F2 아이템 도감   ·   Enter 출발   ·   Esc 타이틀", 13, GameUi.Muted, true);
        }

        static Rect ScaleCentered(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        // ------------------------------------------------------------------ 3) NEW Item Guide Modal ("아이템 도감")
        void DrawItemGuideModal()
        {
            var r = new Rect(156, 62, 968, 596);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, GameUi.Cream, 28f, GameUi.Cocoa, 8f);
            GameUi.DrawBunting(new Rect(r.x + 28, r.y + 4, r.width - 56, 12f), 18, Time.unscaledTime, 0.88f);

            GameUi.Text(new Rect(r.x + 30, r.y + 24, 420, 38), "★  별사탕 아이템 도감", 28, GameUi.Ink, true);
            GameUi.BodyText(new Rect(r.x + 32, r.y + 62, 700, 22), "별사탕 상자를 먹으면 순위에 맞춰 아이템이 뽑혀요!  최대 2개(주 슬롯 + 예비 슬롯)까지 보관 가능!", 14, GameUi.Muted, true);
            if (GameUi.Button(new Rect(r.xMax - 134, r.y + 26, 104, 36), "닫기", GameUi.Sun, GameUi.Ink, 15, true, 14f))
            { showItemGuide = false; KartAudio.PlayUiBack(); }

            Course03Item[] order =
            {
                Course03Item.Dash, Course03Item.TripleDash, Course03Item.Bubble, Course03Item.Honey,
                Course03Item.Balloon, Course03Item.Rocket, Course03Item.Cloud
            };

            float startX = r.x + 26, startY = r.y + 96;
            float colW = (r.width - 68) * 0.5f, rowH = 104f;
            for (int i = 0; i < order.Length; i++)
            {
                var item = order[i];
                int col = i % 2, row = i / 2;
                float cx = startX + col * (colW + 16f);
                float cy = startY + row * (rowH + 10f);
                var card = new Rect(cx, cy, colW, rowH);
                GameUi.Fill(card, GameUi.Card, 18f);
                GameUi.Outline(card, GameUi.WithAlpha(GameUi.Cocoa, 0.65f), 1.8f, 18f);

                // Framed watercolor icon badge
                var iconBox = new Rect(card.x + 12, card.y + 12, 80, 80);
                GameUi.Fill(iconBox, GameUi.Cream, 16f);
                if (GameUi.SlotFrame) GUI.DrawTexture(iconBox, GameUi.SlotFrame, ScaleMode.StretchToFill, true);
                else GameUi.Outline(iconBox, GameUi.Cocoa, 2f, 16f);
                var tex = Course03ItemIcons.Get(item);
                if (tex) GUI.DrawTexture(new Rect(iconBox.x + 10, iconBox.y + 10, 60, 60), tex, ScaleMode.ScaleToFit, true);

                // Title + Drop Band pill + Description
                GameUi.Text(new Rect(card.x + 104, card.y + 10, 170, 26), Course03Drive.ItemNames[(int)item], 18, GameUi.Ink, true);
                GameUi.Chip(new Rect(card.xMax - 118, card.y + 11, 104, 24), Course03ItemIcons.DropBand(item), Course03ItemIcons.DropColor(item), GameUi.Ink, 11);
                GameUi.WrappedText(new Rect(card.x + 104, card.y + 40, card.width - 118, 56), Course03ItemIcons.Describe(item), 13, GameUi.Muted);
            }

            // 8th Card: Dual-Slot & Early-Stop Tip Box
            var tipCard = new Rect(startX + (colW + 16f), startY + 3 * (rowH + 10f), colW, rowH);
            GameUi.Fill(tipCard, GameUi.SunSoft, 18f);
            GameUi.Outline(tipCard, GameUi.Cocoa, 2f, 18f);
            var qBox = new Rect(tipCard.x + 12, tipCard.y + 12, 80, 80);
            var qTex = Course03ItemIcons.Mystery();
            if (qTex) GUI.DrawTexture(qBox, qTex, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(tipCard.x + 104, tipCard.y + 10, tipCard.width - 116, 26), "듀얼 슬롯 & 바로 멈추기 팁!", 17, GameUi.Ink, true);
            GameUi.WrappedText(new Rect(tipCard.x + 104, tipCard.y + 40, tipCard.width - 118, 56),
                "주 슬롯을 쓰면 예비 슬롯이 자동으로 올라와요. 룰렛이 돌아갈 때 아이템 버튼을 한 번 더 누르면 더 빨리 멈출 수 있어요!", 13, GameUi.Ink);

            // Switch to Controls tab
            if (GameUi.Button(new Rect(r.x + 26, r.yMax - 46, 170, 34), "‹ 조작법 안내 보기", GameUi.MintSoft, GameUi.Ink, 13, true, 12f))
            { showItemGuide = false; showControls = true; KartAudio.PlayUiClick(); }
        }

        // ------------------------------------------------------------------ 4) Controls Modal
        void DrawControlsModal()
        {
            var r = new Rect(220, 80, 840, 560);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, GameUi.Cream, 26f, GameUi.Cocoa, 8f);
            GameUi.DrawBunting(new Rect(r.x + 28, r.y + 4, r.width - 56, 11f), 16, Time.unscaledTime, 0.85f);

            GameUi.Text(new Rect(r.x + 30, r.y + 24, 340, 38), "조작법 안내", 26, GameUi.Ink, true);
            if (GameUi.Button(new Rect(r.xMax - 274, r.y + 24, 130, 36), "★ 아이템 도감 ›", GameUi.SunSoft, GameUi.Ink, 13, true, 14f))
            { showControls = false; showItemGuide = true; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(r.xMax - 134, r.y + 24, 104, 36), "닫기", GameUi.Sun, GameUi.Ink, 15, true, 14f))
            { showControls = false; KartAudio.PlayUiBack(); }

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
            float[] cols = { 30, 232, 412, 580 };
            for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 78, 220, 24), head[c], 14, GameUi.Muted, true);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                if (i % 2 == 0) GameUi.Fill(new Rect(r.x + 22, r.y + 108 + i * 46, r.width - 44, 40), GameUi.Card, 12f);
                for (int c = 0; c < 4; c++) GameUi.BodyText(new Rect(r.x + cols[c], r.y + 112 + i * 46, 230, 30), rows[i, c], 15, GameUi.Ink, c == 0);
            }
            GameUi.BodyText(new Rect(r.x + 30, r.yMax - 114, 780, 24), "코너에서 드리프트를 모았다가 떼면 가속 · 1 이후에 가속하면 스타트 대시 · 앞 카트 뒤 1초면 슬립스트림", 13, GameUi.Muted, true);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 84, 780, 24), "★ 아이템은 주 슬롯 + 예비 슬롯 최대 2개 보유 가능! 주 슬롯 사용 시 예비 아이템이 자동으로 올라옵니다.", 14, GameUi.Ink, true);
            GameUi.BodyText(new Rect(r.x + 30, r.yMax - 54, 780, 24), "대시 · 버블 · 꿀 · 물풍선 · 로켓 사탕 · 먹구름 · 트리플 대시   (뒤처질수록 역전 아이템 확률 상승)", 13, GameUi.Muted, true);
        }
    }
}
