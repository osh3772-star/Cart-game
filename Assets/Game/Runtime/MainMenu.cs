using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Courses;
using KartUnity.Garage;

namespace KartUnity.Game
{
    // Studio-Grade Pastel Watercolor Front-End Shell:
    //  1) Full-Bleed Living Title Diorama: Catenary curved pastel bunting, Nano Banana title logo emblem,
    //     4-kart live 3D parade with alternating hops, circular toy utility icons, and pulsing butter-gold jelly CTA.
    //  2) Full-Bleed Living 3D Garage & Course Atlas: Open sunlit course world across the entire screen (no boxed-in TV frame!),
    //     interactive 3D turntable & click-to-greet pilot, floating hand-painted stitched parchment drawer with 2 spacious tabs
    //     (Tab 0: 카트 꾸미기 with live hover stat comparison bars; Tab 1: 11-Course Illustrated Postcard Atlas),
    //     plus dedicated Star-Candy Item Encyclopedia & Controls modals.
    public class MainMenu : MonoBehaviour
    {
        public GarageCatalog catalog;
        public Texture2D[] driverIcons = new Texture2D[4];
        public Texture2D[] vehicleIcons = new Texture2D[8];
        public Texture2D[] coursePreviews;

        const float W = 1280f, H = 720f;

        // Garage single-kart 3D stage (full-bleed showcase on left half of screen)
        Transform stage;
        Camera studio;
        RenderTexture view;
        GarageRig preview;
        Vector3 pilotRestPos, pilotRestScale = Vector3.one;
        Quaternion pilotRestRot = Quaternion.identity;
        float emoteAt = -99f;
        float spin = 28f, spinVelocity = 16f;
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

        // Garage tabs, modals, hover comparison & cached course thumbnails
        int garageTab; // 0 = 카트 꾸미기, 1 = 코스 · 규칙
        bool showControls, showSound, showItemGuide;
        int hoverDriver = -1, hoverVehicle = -1;
        readonly Texture2D[] symbols = new Texture2D[CourseCatalog.Courses.Length];
        readonly Texture2D[] sceneries = new Texture2D[CourseCatalog.Courses.Length];
        readonly float[] shownBars = new float[5];
        float driverPopAt = -99f, vehiclePopAt = -99f, coursePopAt = -99f;
        Texture2D shadow, backdrop;
        string backdropId;
        TracksideCrew guest;

        static readonly string[] ModeNames = { "싱글", "로컬 멀티", "온라인" };
        static readonly GameMode[] TabModes = { GameMode.Solo, GameMode.Local, GameMode.Online };
        static readonly string[] DriverShortTraits = { "균형형", "속도+", "최고속", "고가속" };
        static readonly string[] CpuNames = { "쉬움", "보통", "어려움" };
        static readonly string[] DirectFlags = { "-kart-solo", "-kart-local", "-kart-lan-host", "-kart-lan-join", "-kart-relay-host", "-kart-relay-join" };

        static int Tab(GameMode m) => m == GameMode.Local ? 1 : m == GameMode.Online ? 2 : 0;
        static string ModeTitle(GameMode m) => m == GameMode.TimeAttack ? "타임 어택" : m == GameMode.Solo ? "싱글 · CPU 3대" : ModeNames[Tab(m)];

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
            bool forceCourses = System.Array.IndexOf(args, "-kart-courses") >= 0;
            bool forceTitle = System.Array.IndexOf(args, "-kart-title") >= 0;
            bool forceGuide = System.Array.IndexOf(args, "-kart-itemguide") >= 0;
            showingTitle = forceTitle || (!forceMenu && !forceCourses && !forceGuide && !GameSession.TitleDismissed);
            if (forceCourses) garageTab = 1;
            if (forceGuide) showItemGuide = true;
            titleEnteredAt = Time.unscaledTime;

            for (int i = 0; i < moteSeed.Length; i++) moteSeed[i] = i * 1.6180339f + 0.37f;

            // High-res Garage preview stage (y = 500)
            stage = new GameObject("Preview stage").transform; stage.position = new Vector3(0, 500, 0);
            studio = new GameObject("Preview camera").AddComponent<Camera>();
            studio.clearFlags = CameraClearFlags.SolidColor; studio.backgroundColor = new Color(0, 0, 0, 0);
            studio.orthographic = true; studio.orthographicSize = 1.40f; studio.nearClipPlane = .05f; studio.farClipPlane = 20f; studio.allowHDR = false;
            view = new RenderTexture(1440, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            studio.targetTexture = view;

            shadow = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 128; x++)
                {
                    float r = new Vector2((x - 63.5f) / 64f, (y - 31.5f) / 32f).magnitude;
                    shadow.SetPixel(x, y, new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .30f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1f, r)))));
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

        void TriggerPreviewEmote() => emoteAt = Time.unscaledTime;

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
                showSound = showControls = showItemGuide = false;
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
                showSound = showControls = showItemGuide = false;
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
                        float extraY = (i == activeHopper && hopPhase < 0.42f) ? 0.24f * 4f * (hopPhase / 0.42f) * (1f - hopPhase / 0.42f) : 0f;
                        rig.pilot.transform.localPosition = paradePilotRest[i] + Vector3.up * extraY;
                    }
                    rig.Tick(2.5f, Mathf.Sin(t * 0.85f + i * 1.1f) * 0.42f, dt);
                }
            }

            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); return; }
            if (Input.GetKeyDown(KeyCode.F2)) { showItemGuide = !showItemGuide; showSound = showControls = false; KartAudio.PlayUiClick(); return; }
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
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4)) { garageTab = 0; Choose(GameSession.Driver - 1, GameSession.Vehicle); }
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5)) { garageTab = 0; Choose(GameSession.Driver + 1, GameSession.Vehicle); }
            for (int i = 0; i < 8; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { garageTab = 0; Choose(GameSession.Driver, i); }
            if (Input.GetKeyDown(KeyCode.LeftArrow)) { garageTab = 0; Choose(GameSession.Driver, GameSession.Vehicle - 1); }
            if (Input.GetKeyDown(KeyCode.RightArrow)) { garageTab = 0; Choose(GameSession.Driver, GameSession.Vehicle + 1); }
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
                spinVelocity = Mathf.MoveTowards(spinVelocity, turn != 0 ? turn * 120f : 16f, 240f * dt);
                spin += spinVelocity * dt;
            }
            stage.rotation = Quaternion.Euler(0, spin, 0);

            if (backdropId != GameSession.Course)
            {
                backdropId = GameSession.Course;
                backdrop = Resources.Load<Texture2D>("Scenery/" + backdropId);
                if (guest) Destroy(guest.gameObject);
                var source = CourseCatalog.Find(backdropId)?.story == true ? null : Resources.Load<TracksideCrew>("Crew/" + backdropId);
                if (source)
                {
                    guest = Instantiate(source, stage.position + new Vector3(-1.55f, .015f, .25f), Quaternion.Euler(0, 152, 0));
                    guest.transform.localScale = Vector3.one * .60f;
                    guest.Bind();
                }
            }
            if (guest) guest.Pose(Time.time);

            if (preview && preview.pilot)
            {
                float eAge = Time.unscaledTime - emoteAt;
                if (eAge >= 0f && eAge < 0.72f)
                {
                    float u1 = Mathf.Clamp01(eAge / 0.34f), u2 = Mathf.Clamp01((eAge - 0.34f) / 0.34f);
                    float hop = (eAge < 0.34f ? 0.24f * 4f * u1 * (1f - u1) : 0.14f * 4f * u2 * (1f - u2));
                    float wiggle = Mathf.Sin(eAge * Mathf.PI * 5f) * 10f * (1f - eAge / 0.72f);
                    float sq = 1f + 0.12f * Mathf.Sin(eAge * Mathf.PI * 4f) * (1f - eAge / 0.72f);
                    preview.pilot.transform.localPosition = pilotRestPos + Vector3.up * hop;
                    preview.pilot.transform.localRotation = pilotRestRot * Quaternion.Euler(0f, 0f, wiggle);
                    preview.pilot.transform.localScale = new Vector3(pilotRestScale.x / Mathf.Sqrt(sq), pilotRestScale.y * sq, pilotRestScale.z / Mathf.Sqrt(sq));
                }
                else
                {
                    preview.pilot.transform.localPosition = pilotRestPos + Vector3.up * (Mathf.Sin(Time.unscaledTime * 2.6f) * 0.015f);
                    preview.pilot.transform.localRotation = pilotRestRot;
                    preview.pilot.transform.localScale = pilotRestScale;
                }
            }

            float h = GameSession.Vehicle >= 6 ? .80f : GameSession.Vehicle == 5 ? .88f : GameSession.Vehicle >= 3 ? .92f : .76f;
            Vector3 focus = stage.position + Vector3.up * h - Vector3.right * .32f;
            studio.transform.position = focus + new Vector3(0, 1.65f, 5.6f);
            studio.transform.LookAt(focus);
            studio.orthographicSize = GameSession.Vehicle >= 6 ? 1.48f : GameSession.Vehicle == 5 ? 1.56f : GameSession.Vehicle >= 3 ? 1.38f : 1.36f;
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

        // ------------------------------------------------------------------ 1) Title Diorama (Zero Clutter, Curved Catenary Bunting, Toy Icons!)
        void DrawTitleScreen()
        {
            float now = Time.unscaledTime;
            float enter = UiEase.OutCubic(Mathf.Clamp01((now - titleEnteredAt) / 0.55f));
            GameUi.DrawBackdrop(W, H);

            // Full-bleed panoramic storybook world (bleeds cleanly across 21:9 ultrawide too!)
            float panX = Mathf.Sin(now * 0.14f) * 32f;
            var bgRect = new Rect(-420f + panX, -32f, W + 840f, H + 64f);
            float cross = Mathf.Clamp01(titleSceneTimer / 1.4f);
            if (titleBgPrev && cross < 1f) GUI.DrawTexture(bgRect, titleBgPrev, ScaleMode.ScaleAndCrop, false);
            if (titleBgCur)
            {
                GUI.color = new Color(1f, 1f, 1f, titleBgPrev ? cross : 1f);
                GUI.DrawTexture(bgRect, titleBgCur, ScaleMode.ScaleAndCrop, false);
                GUI.color = Color.white;
            }

            GUI.DrawTexture(new Rect(-400, 0, W + 800, H), GameUi.SoftVignette, ScaleMode.StretchToFill, true);

            // Graceful natural Catenary Curved Bunting Swags from both top corners (leaving open sunlit sky behind logo!)
            GameUi.DrawCatenaryBunting(new Vector2(-40f, 6f), new Vector2(440f, -6f), 44f, 11, 24f, now, 0.94f);
            GameUi.DrawCatenaryBunting(new Vector2(W - 440f, -6f), new Vector2(W + 40f, 6f), 44f, 11, 24f, now + 1.2f, 0.94f);

            // Floating pastel star-candy & blossom petals
            Color[] moteColors = { GameUi.Cream, GameUi.Sun, GameUi.Berry, GameUi.Mint, GameUi.SkyTop };
            for (int i = 0; i < moteSeed.Length; i++)
            {
                float seed = moteSeed[i];
                float u = Mathf.Repeat(now * (0.045f + (i % 4) * 0.012f) + seed, 1f);
                float mx = Mathf.Repeat((seed * 417f + now * (18f + (i % 3) * 8f) + Mathf.Sin(now * 1.2f + seed) * 24f), W + 80f) - 40f;
                float my = H * 0.92f - u * (H * 0.88f);
                float alpha = Mathf.Sin(u * Mathf.PI) * 0.78f;
                float sz = 7f + (i % 3) * 4f;
                Color mc = GameUi.WithAlpha(moteColors[i % moteColors.Length], alpha);
                if (i % 3 == 0) GameUi.Text(new Rect(mx - sz, my - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.5f), mc, true, TextAnchor.MiddleCenter);
                else GameUi.Fill(new Rect(mx - sz * 0.5f, my - sz * 0.5f, sz, sz), mc, sz * 0.5f);
            }

            // Live 3D 4-kart parade stage across lower-center of the frame
            float paradeY = 232f + (1f - enter) * 26f;
            if (shadow)
            {
                float[] sx = { 216f, 474f, 738f, 996f };
                float[] sy = { 566f, 578f, 578f, 566f };
                for (int i = 0; i < 4; i++) GUI.DrawTexture(new Rect(sx[i] - 96f, sy[i] - 18f, 192f, 36f), shadow);
            }
            if (titleView) GUI.DrawTexture(new Rect(0f, paradeY, W, 456f), titleView, ScaleMode.ScaleToFit, true);

            // Subtle course postcard tag in top-left
            var curCourse = CourseCatalog.Courses[titleSceneIdx];
            if (!symbols[titleSceneIdx]) symbols[titleSceneIdx] = Resources.Load<Texture2D>("Symbols/" + curCourse.id);
            var previewPill = new Rect(22, 46, 232, 38);
            GameUi.HudBox(previewPill, 19f);
            if (symbols[titleSceneIdx]) GUI.DrawTexture(new Rect(previewPill.x + 8, previewPill.y + 4, 30, 30), symbols[titleSceneIdx], ScaleMode.ScaleToFit);
            GameUi.Text(new Rect(previewPill.x + 44, previewPill.y, previewPill.width - 52, previewPill.height), curCourse.name, 14, GameUi.Ink, true);

            // Hand-Painted Circular Toy Icon Tray in top-right (matching btn_item.png & wheel.png!)
            if (GameUi.IconButton(new Rect(W - 266, 36, 52, 52), GameUi.IconGuide, "아이템 도감", showItemGuide))
            { showItemGuide = !showItemGuide; showControls = showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 200, 36, 52, 52), GameUi.IconGamepad, "조작법", showControls))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 134, 36, 52, 52), GameUi.IconSound, KartAudio.Muted ? "음소거" : "사운드", showSound, KartAudio.Muted))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 72, 46, 54, 34), "종료", GameUi.Cream, GameUi.Ink, 12, true, 17f))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Rotating sunburst + Floating Hand-Painted Nano Banana Title Emblem!
            float bobY = Mathf.Sin(now * 2.1f) * 5f + (1f - enter) * -22f;
            float logoY = 38f + bobY;
            GameUi.DrawRotatingSunburst(new Vector2(W * 0.5f, logoY + 132f), 260f, GameUi.WithAlpha(GameUi.SunSoft, 0.72f), 10f);

            if (GameUi.TitleLogo)
            {
                float lw = 590f, lh = lw * (440f / 1024f);
                GUI.DrawTexture(new Rect(W * 0.5f - lw * 0.5f, logoY, lw, lh), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);
            }
            else GameUi.OutlinedText(new Rect(0, logoY + 42f, W, 96f), "CART  GAME", 78, GameUi.Sun, GameUi.Cocoa, TextAnchor.MiddleCenter, 4f);

            // Hand-painted Swallowtail Subtitle Ribbon
            GameUi.DrawRibbon(new Rect(W * 0.5f - 246f, logoY + 236f, 492f, 52f), "★  11개 동화 코스 · 4인 로컬 · 온라인 & 휴대폰 핸들  ★", 13);

            // Pulsing Hand-Painted Butter-Gold Jelly Start CTA (`btn_cta_gold.png`)
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (Mathf.PI * 2f / 1.6f));
            float ctaScale = 1f + 0.035f * pulse;
            float ctaW = 336f * ctaScale, ctaH = 68f * ctaScale;
            var ctaR = new Rect(W * 0.5f - ctaW * 0.5f, H - 118f - (ctaH - 68f) * 0.5f, ctaW, ctaH);
            if (GameUi.ButtonEx(ctaR, "시작하기   ›", GameUi.Sun, GameUi.Ink, 27, true, 34f, focused: !showControls && !showSound && !showItemGuide))
                EnterGarage();

            GameUi.OutlinedText(new Rect(0, H - 44f, W, 24f), "아무 키나 누르거나 클릭하여 차고로 입장하세요  ·  PRESS ANY KEY", 13,
                GameUi.WithAlpha(GameUi.Cream, 0.78f + 0.22f * pulse), GameUi.WithAlpha(GameUi.Cocoa, 0.85f), TextAnchor.MiddleCenter, 1.8f);
        }

        // ------------------------------------------------------------------ 2) Full-Bleed Living 3D Garage & 2-Step Course Atlas!
        void DrawGarageScreen()
        {
            float now = Time.unscaledTime;
            var courses = CourseCatalog.Courses;
            var selected = CourseCatalog.Find(GameSession.Course) ?? courses[0];
            int ci = System.Array.IndexOf(courses, selected);

            // 1. FULL-BLEED LUSH COURSE SCENERY BACKDROP across the entire viewport (including 21:9 ultrawide!)
            GameUi.DrawBackdrop(W, H);
            Texture2D landscape = backdrop;
            if (!landscape && coursePreviews != null && ci < coursePreviews.Length) landscape = coursePreviews[ci];
            if (landscape)
                GUI.DrawTexture(new Rect(-420f, -20f, W + 840f, H + 40f), landscape, ScaleMode.ScaleAndCrop, false);

            // Gentle sunlit watercolor atmospheric veil so foreground 3D kart & parchment drawer pop cleanly
            GUI.DrawTexture(new Rect(-420f, 0, W + 840f, H), GameUi.SoftVignette, ScaleMode.StretchToFill, true);
            GameUi.Fill(new Rect(-420f, 0, W + 840f, 94f), new Color(GameUi.Cream.r, GameUi.Cream.g, GameUi.Cream.b, .28f));

            // Natural drooping catenary bunting swags across the open sky gap between mode pills & toy icons (zero overlap!)
            GameUi.DrawCatenaryBunting(new Vector2(656f, -4f), new Vector2(W - 232f, -4f), 26f, 9, 17f, now, 0.90f);

            // 2. OPEN-AIR HUGE LIVE 3D KART & CHARACTER SHOWCASE on the Left 52% (NO TV BOX!)
            var stageHit = new Rect(16, 92, 600, 480);
            var ev = Event.current;
            if (!showControls && !showSound && !showItemGuide)
            {
                if (ev.type == EventType.MouseDown && stageHit.Contains(ev.mousePosition))
                { draggingPreview = true; dragLastX = ev.mousePosition.x; dragDist = 0f; }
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

            // Soft sunlit golden halo behind the live 3D racer
            GUI.color = GameUi.WithAlpha(GameUi.Cream, 0.42f);
            GUI.DrawTexture(new Rect(36, 130, 540, 420), GameUi.RadialGlow);
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(96, 482, 368, 66), shadow);
            if (guest) GUI.DrawTexture(new Rect(428, 490, 114, 30), shadow);
            if (view) GUI.DrawTexture(new Rect(-12, 108, 636, 476), view, ScaleMode.ScaleToFit, true);

            // Joyful sparkle burst overlay when the pilot jumps & greets!
            float eAge = now - emoteAt;
            if (eAge >= 0f && eAge < 0.70f)
            {
                float u = eAge / 0.70f;
                Vector2 center = new Vector2(280f, 340f);
                Color[] scols = { GameUi.Sun, GameUi.Berry, GameUi.SkyTop, GameUi.Mint };
                for (int s = 0; s < 8; s++)
                {
                    float ang = (s * 45f + u * 48f) * Mathf.Deg2Rad;
                    float rad = 52f + 96f * UiEase.OutCubic(u);
                    Vector2 sp = center + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.72f);
                    float sz = Mathf.Lerp(22f, 9f, u);
                    GameUi.OutlinedText(new Rect(sp.x - sz, sp.y - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz),
                        GameUi.WithAlpha(scols[s % scols.Length], 1f - u), GameUi.WithAlpha(GameUi.Cocoa, (1f - u) * 0.85f), TextAnchor.MiddleCenter, 1.5f);
                }
            }

            // 3. FLOATING OPEN-SKY TOP NAVIGATION (Circular Toy Icons + Hand-Painted Mode Pills!)
            if (GameUi.IconButton(new Rect(20, 18, 48, 48), GameUi.IconBack)) ReturnToTitle();
            if (GameUi.TitleLogo) GUI.DrawTexture(new Rect(76, 8, 154, 62), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);

            // 3 Sculpted Hand-Painted Mode Tabs
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(246 + i * 136, 19, 126, 44);
                bool on = Tab(GameSession.Mode) == i;
                Color tabCol = on ? (i == 0 ? GameUi.Sun : i == 1 ? GameUi.Berry : GameUi.Mint) : GameUi.Cream;
                if (GameUi.Button(r, ModeNames[i], tabCol, GameUi.Ink, 16, true, 22f) && !on)
                { GameSession.Mode = TabModes[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
            }

            // Right Circular Hand-Painted Toy Icons (NO boxy text-button clutter!)
            if (GameUi.IconButton(new Rect(W - 216, 14, 48, 48), GameUi.IconGuide, "도감", showItemGuide))
            { showItemGuide = !showItemGuide; showControls = showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 154, 14, 48, 48), GameUi.IconGamepad, "조작법", showControls))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 92, 14, 48, 48), GameUi.IconSound, KartAudio.Muted ? "음소거" : "사운드", showSound, KartAudio.Muted))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }

            // 4. LEFT-BOTTOM FLOATING VEHICLE & COURSE SHOWCASE RIBBON (Directly over open sunlit stage!)
            GameUi.Chip(new Rect(32, 92, 164, 28), "클릭 인사 · 드래그 회전", GameUi.WithAlpha(GameUi.Cream, .90f), GameUi.Ink, 11);

            // Vehicle Identity Swallowtail Ribbon + Current Course Pill at bottom-left
            var vehRib = new Rect(22, 542, 344, 66);
            GameUi.DrawRibbon(vehRib, KartRoster.VehicleNames[GameSession.Vehicle], 24);
            GameUi.OutlinedText(new Rect(42, 604, 304, 24), $"{KartRoster.DriverNames[GameSession.Driver]}  ·  {KartRoster.DriverNotes[GameSession.Driver]}", 14, GameUi.Cream, GameUi.Cocoa, TextAnchor.MiddleCenter, 2f);

            // Compact live course postcard pill next to vehicle ribbon (clicking opens Tab 2: Course Atlas!)
            var curBadge = new Rect(378, 548, 224, 68);
            GameUi.Fill(new Rect(curBadge.x + 2, curBadge.y + 5, curBadge.width - 2, curBadge.height), new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .24f), 18f);
            GameUi.Fill(curBadge, GameUi.Cream, 18f);
            GameUi.Outline(curBadge, GameUi.Cocoa, 2.2f, 18f);
            GameUi.Outline(new Rect(curBadge.x + 4, curBadge.y + 4, curBadge.width - 8, curBadge.height - 8), GameUi.WithAlpha(GameUi.SunDeep, 0.50f), 1.4f, 14f);
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci]) GUI.DrawTexture(new Rect(curBadge.x + 12, curBadge.y + 11, 46, 46), symbols[ci], ScaleMode.ScaleToFit);
            GameUi.Text(new Rect(curBadge.x + 66, curBadge.y + 11, 146, 24), ShortCourseName(selected.id), 15, GameUi.Ink, true);
            string stars = new string('★', CourseStars(selected.id)) + new string('☆', 3 - CourseStars(selected.id));
            GameUi.BodyText(new Rect(curBadge.x + 66, curBadge.y + 36, 146, 22), $"{stars} · {GameSession.Laps}바퀴", 12, GameUi.Muted, true);
            if (GUI.Button(curBadge, GUIContent.none, GUIStyle.none)) { garageTab = 1; KartAudio.PlayUiClick(); }

            // Best time trophy pill at bottom-left if a record exists
            float bestCourse = GameSession.BestRace(GameSession.Course, GameSession.Laps);
            if (bestCourse > 0f)
            {
                var trR = new Rect(32, 128, 178, 34);
                GameUi.HudBox(trR, 17f, GameUi.Sun);
                if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(trR.x + 10, trR.y + 4, 26, 26), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
                GameUi.Text(new Rect(trR.x + 40, trR.y, 130, trR.height), $"최고 {GameUi.Time(bestCourse)}", 13, GameUi.Ink, true);
            }

            // 5. RIGHT FLOATING HAND-PAINTED STITCHED PARCHMENT DRAWER (2 Spacious Progressive-Disclosure Tabs!)
            var drawer = new Rect(618, 76, 634, 624);
            GameUi.CardBox(drawer, null, 28f, null, 8f);
            float px = drawer.x + 30, pw = drawer.width - 60;

            // Spacious 2-Step Drawer Tabs: [ ① 카트 꾸미기 ]  [ ② 코스 · 규칙 ]
            float tabW = (pw - 10f) * 0.5f;
            if (GameUi.Button(new Rect(px, drawer.y + 22, tabW, 42), "①  카트 꾸미기", garageTab == 0 ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 16, true, 20f) && garageTab != 0)
            { garageTab = 0; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(px + tabW + 10f, drawer.y + 22, tabW, 42), "②  코스 · 규칙", garageTab == 1 ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 16, true, 20f) && garageTab != 1)
            { garageTab = 1; KartAudio.PlayUiClick(); }

            if (garageTab == 0) DrawKartTab(drawer, px, pw);
            else DrawCourseTab(drawer, px, pw, courses, selected, ci);
        }

        // --- Drawer Tab 1: Racer, Vehicle, Paint & Live Stat Comparison Bars! ---
        void DrawKartTab(Rect drawer, float px, float pw)
        {
            float y0 = drawer.y + 76;
            hoverDriver = -1; hoverVehicle = -1;

            // 1. Characters (4 spacious circular-portrait cards!)
            GameUi.Text(new Rect(px, y0, 200, 24), "캐릭터 선택", 17, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, y0, 140, 24), "Q / E · LB / RB", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float dPop = Mathf.Clamp01((Time.unscaledTime - driverPopAt) / 0.24f);
            float cw4 = (pw - 24f) * 0.25f;
            for (int i = 0; i < 4; i++)
            {
                bool on = GameSession.Driver == i;
                var baseR = new Rect(px + i * (cw4 + 8f), y0 + 28, cw4, 96);
                bool hov = !showControls && !showSound && !showItemGuide && baseR.Contains(Event.current.mousePosition);
                if (hov) hoverDriver = i;
                float sc = (on && dPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(dPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);
                Color cardCol = on ? Color.Lerp(GameUi.DriverPastels[i], Color.white, 0.52f) : hov ? GameUi.SunSoft : GameUi.Card;
                GameUi.Fill(r, cardCol, 18f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.8f : 1.4f, 18f);
                GameUi.DrawDriverPortrait(new Rect(r.center.x - 28f, r.y + 8f, 56f, 56f), i, on ? GameUi.Cocoa : GameUi.CardBorder, false);
                GameUi.Text(new Rect(r.x, r.yMax - 26, r.width, 22), DriverShortTraits[i], 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(i, GameSession.Vehicle);
            }

            // 2. Vehicles (8 spacious cards in 4x2 grid!)
            float yv = y0 + 136;
            GameUi.Text(new Rect(px, yv, 200, 24), "탈것 선택", 17, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, yv, 140, 24), "1 - 8 · ◀ ▶", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float vPop = Mathf.Clamp01((Time.unscaledTime - vehiclePopAt) / 0.24f);
            for (int i = 0; i < 8; i++)
            {
                bool on = GameSession.Vehicle == i;
                var baseR = new Rect(px + (i % 4) * (cw4 + 8f), yv + 28 + (i / 4) * 86, cw4, 78);
                bool hov = !showControls && !showSound && !showItemGuide && baseR.Contains(Event.current.mousePosition);
                if (hov) hoverVehicle = i;
                float sc = (on && vPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(vPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);
                GameUi.Fill(r, on ? GameUi.MintSoft : hov ? GameUi.SunSoft : GameUi.Card, 16f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.6f : 1.3f, 16f);
                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 8, r.y + 3, r.width - 16, r.height - 25), vehicleIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x, r.yMax - 22, r.width, 20), KartRoster.VehicleNames[i], 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(GameSession.Driver, i);
            }

            // 3. Glossy Paint-Drop Swatches (for Basic Kart)
            float yc = yv + 206;
            if (GameSession.Vehicle == 0)
            {
                GameUi.Text(new Rect(px, yc, 74, 26), "차체 색", 14, GameUi.Ink, true);
                for (int i = 0; i < KartRoster.PaintPresets.Length; i++)
                {
                    var r = new Rect(px + 78 + i * 40, yc + 1, 28, 24);
                    Color32 c = KartRoster.PaintPresets[i];
                    bool on = c.r == GameSession.Paint.r && c.g == GameSession.Paint.g && c.b == GameSession.Paint.b;
                    if (on) GameUi.Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), GameUi.Sun, 12f);
                    GameUi.Fill(r, c, 10f);
                    GameUi.Fill(new Rect(r.x + 5, r.y + 3, r.width - 10, 4), new Color(1f, 1f, 1f, .46f), 2f);
                    GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.WithAlpha(GameUi.Cocoa, .55f), on ? 2.2f : 1.2f, 10f);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Paint = c; GameSession.Save(); if (preview) preview.SetBodyColor(c); KartAudio.PlayUiClick(); }
                }
            }
            else GameUi.BodyText(new Rect(px, yc + 2, pw, 22), "※ 차체 색상은 1번 [기본 카트] 선택 시 자유롭게 바꿀 수 있어요", 12, GameUi.Muted, true);

            // 4. Arcade Live Comparison Stat Panel!
            float ys = yc + 34;
            var statR = new Rect(px, ys, pw, 86);
            GameUi.Fill(statR, GameUi.Card, 16f);
            GameUi.Outline(statR, GameUi.CardBorder, 1.5f, 16f);

            int cmpD = hoverDriver >= 0 ? hoverDriver : GameSession.Driver;
            int cmpV = hoverVehicle >= 0 ? hoverVehicle : GameSession.Vehicle;
            bool comparing = cmpD != GameSession.Driver || cmpV != GameSession.Vehicle;
            var cmpStats = KartRoster.For(cmpD, cmpV);
            float[] cmpBars = { KartRoster.SpeedBar(cmpStats), KartRoster.AccelBar(cmpStats), KartRoster.HandlingBar(cmpStats), KartRoster.DriftBar(cmpStats), KartRoster.WeightBar(cmpStats) };
            string[] labels = { "최고 속도", "가속", "핸들링", "드리프트", "무게" };
            Color[] barCols = { GameUi.Coral, GameUi.Sun, GameUi.Mint, GameUi.SkyTop, GameUi.Lavender };

            for (int i = 0; i < 5; i++)
            {
                float bx = statR.x + 14 + (i % 3) * 186, by = statR.y + 16 + (i / 3) * 34;
                GameUi.Text(new Rect(bx, by, 62, 22), labels[i], 13, GameUi.Ink, true);
                GameUi.ComparisonBar(new Rect(bx + 64, by + 5, 108, 12), shownBars[i], comparing ? cmpBars[i] : shownBars[i], barCols[i]);
            }
            if (comparing)
                GameUi.Text(new Rect(statR.xMax - 190, statR.y + 50, 176, 22), "● 상승(녹색)  ● 하락(산호)", 11, GameUi.Muted, true, TextAnchor.MiddleRight);

            // 5. Bottom Dual CTA: [ 코스 고르기 › ]  +  [ 바로 출발! › ]
            float yBtn = drawer.yMax - 76;
            if (GameUi.Button(new Rect(px, yBtn, 198, 52), "코스 · 규칙 고르기 ›", GameUi.MintSoft, GameUi.Ink, 15, true, 24f))
            { garageTab = 1; KartAudio.PlayUiClick(); }
            if (GameUi.ButtonEx(new Rect(px + 210, yBtn, pw - 210, 52), $"출발하기   ›   {ModeTitle(GameSession.Mode)}", GameUi.Sun, GameUi.Ink, 19, true, 26f, focused: !showControls && !showSound && !showItemGuide))
                StartRace();
        }

        // --- Drawer Tab 2: Spacious Illustrated 11-Course Postcard Atlas & Race Rules! ---
        void DrawCourseTab(Rect drawer, float px, float pw, CourseCatalog.Course[] courses, CourseCatalog.Course selected, int ci)
        {
            float y0 = drawer.y + 74;

            // 1. Selected Course Hero Postcard Header
            var hero = new Rect(px, y0, pw, 72);
            GameUi.Fill(hero, GameUi.SunSoft, 16f);
            GameUi.Outline(hero, GameUi.Cocoa, 1.8f, 16f);
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci]) GUI.DrawTexture(new Rect(hero.x + 10, hero.y + 10, 52, 52), symbols[ci], ScaleMode.ScaleToFit);
            int stars = CourseStars(selected.id);
            string starTxt = new string('★', stars) + new string('☆', 3 - stars);
            GameUi.Text(new Rect(hero.x + 70, hero.y + 8, 310, 26), $"{ci + 1:00}  {selected.name}", 19, GameUi.Ink, true);
            GameUi.Chip(new Rect(hero.xMax - 156, hero.y + 10, 144, 24), $"{starTxt} · {selected.lengthMetres:0}m", GameUi.Cream, GameUi.Ink, 12);
            GameUi.BodyText(new Rect(hero.x + 70, hero.y + 38, hero.width - 84, 24), DrivingTip(selected.id), 13, GameUi.Muted, true);

            if (GameSession.Course == "course10" &&
                GameUi.Button(new Rect(hero.xMax - 116, hero.y + 38, 104, 26), GameSession.ForestMist ? "안개 켜짐" : "안개 꺼짐",
                    GameSession.ForestMist ? GameUi.Mint : GameUi.Card, GameUi.Ink, 11, true, 12f))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }

            // 2. Spacious 11-Course Illustrated Postcard Grid (4 cols x 3 rows with real Scenery paintings!)
            float yg = y0 + 82;
            float cPop = Mathf.Clamp01((Time.unscaledTime - coursePopAt) / 0.24f);
            const int Cols = 4;
            float gap = 8f, cw = (pw - gap * (Cols - 1)) / Cols, ch = 88f;
            for (int i = 0; i < courses.Length; i++)
            {
                int row = i / Cols, col = i % Cols;
                float rowOffset = row == 2 ? (cw + gap) * 0.5f : 0f; // center final 3 postcards on row 3
                var baseR = new Rect(px + rowOffset + col * (cw + gap), yg + row * (ch + gap), cw, ch);
                bool on = GameSession.Course == courses[i].id;
                bool hov = !showControls && !showSound && !showItemGuide && baseR.Contains(Event.current.mousePosition);
                float sc = (on && cPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(cPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);

                if (!sceneries[i]) sceneries[i] = Resources.Load<Texture2D>("Scenery/" + courses[i].id);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);

                // Postcard frame + real painted scenery photo + bottom cream name band + corner crest sticker!
                GameUi.Fill(r, on ? GameUi.Sun : GameUi.Cream, 14f);
                var thumbR = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 26);
                if (sceneries[i])
                    GUI.DrawTexture(thumbR, sceneries[i], ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(11, 11, 4, 4));
                else GameUi.Fill(thumbR, GameUi.Sky, 10f);

                if (symbols[i])
                {
                    var cr = new Rect(r.x + 6, r.y + 6, 26, 26);
                    GameUi.Fill(cr, GameUi.WithAlpha(GameUi.Cream, .92f), 8f);
                    GUI.DrawTexture(new Rect(cr.x + 2, cr.y + 2, 22, 22), symbols[i], ScaleMode.ScaleToFit);
                }
                GameUi.Text(new Rect(r.x + 4, r.yMax - 23, r.width - 8, 21), $"{i + 1:00} {ShortCourseName(courses[i].id)}", 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.8f : 1.4f, 14f);

                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                { GameSession.Course = courses[i].id; coursePopAt = Time.unscaledTime; GameSession.Save(); KartAudio.PlayUiSelect(); }
            }

            // 3. Mode Rules Row (Laps + CPU Difficulty)
            float yo = yg + 3 * (ch + gap) + 8f;
            if (GameSession.Mode != GameMode.Online)
            {
                GameUi.Text(new Rect(px, yo, 64, 34), "바퀴 수", 14, GameUi.Ink, true);
                int[] lapChoices = { 1, 3, 5 };
                for (int i = 0; i < lapChoices.Length; i++)
                {
                    bool on = GameSession.Laps == lapChoices[i];
                    if (GameUi.Button(new Rect(px + 64 + i * 48, yo + 1, 44, 32), lapChoices[i].ToString(), on ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 14, true, 14f))
                    { GameSession.Laps = lapChoices[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
                }
                GameUi.Text(new Rect(px + 224, yo, 42, 34), "CPU", 14, GameUi.Ink, true);
                for (int i = 0; i < 4; i++)
                {
                    if (i == 3 && GameSession.Mode == GameMode.Local) break;
                    bool on = i == 3 ? GameSession.Mode == GameMode.TimeAttack : GameSession.Mode != GameMode.TimeAttack && GameSession.CpuLevel == i;
                    string label = i == 3 ? "타임어택" : CpuNames[i];
                    if (GameUi.Button(new Rect(px + 266 + i * 77, yo + 1, 72, 32), label, on ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 12, true, 14f))
                    {
                        if (i == 3) GameSession.Mode = GameMode.TimeAttack;
                        else { GameSession.CpuLevel = i; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                        GameSession.Save(); KartAudio.PlayUiClick();
                    }
                }
            }
            else GameUi.BodyText(new Rect(px, yo + 4, pw, 26), "다음 화면에서 온라인 방을 만들거나 참가 코드로 합류합니다", 13, GameUi.Muted, true);

            // 4. Bottom Action Bar
            float yBtn = drawer.yMax - 76;
            if (GameUi.Button(new Rect(px, yBtn, 168, 52), "‹ 카트 꾸미기", GameUi.Cream, GameUi.Ink, 15, true, 24f))
            { garageTab = 0; KartAudio.PlayUiClick(); }
            if (GameUi.ButtonEx(new Rect(px + 180, yBtn, pw - 180, 52), $"출발하기   ›   {ModeTitle(GameSession.Mode)}", GameUi.Sun, GameUi.Ink, 20, true, 26f, focused: !showControls && !showSound && !showItemGuide))
                StartRace();
        }

        static Rect ScaleCentered(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        // ------------------------------------------------------------------ 3) Star-Candy Item Encyclopedia Modal
        void DrawItemGuideModal()
        {
            var r = new Rect(146, 56, 988, 608);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);

            GameUi.DrawRibbon(new Rect(r.center.x - 210, r.y - 16, 420, 56), "★  별사탕 아이템 도감  ★", 22);
            if (GameUi.Button(new Rect(r.xMax - 134, r.y + 24, 100, 36), "닫기", GameUi.Sun, GameUi.Ink, 15, true, 18f))
            { showItemGuide = false; KartAudio.PlayUiBack(); }

            GameUi.BodyText(new Rect(r.x + 36, r.y + 50, r.width - 72, 22), "별사탕 상자를 통과하면 순위에 맞춘 아이템이 룰렛으로 뽑혀요!  주 슬롯 + 예비 슬롯 최대 2개 보관 가능!", 14, GameUi.Muted, true, TextAnchor.MiddleCenter);

            Course03Item[] order = { Course03Item.Dash, Course03Item.TripleDash, Course03Item.Bubble, Course03Item.Honey, Course03Item.Balloon, Course03Item.Rocket, Course03Item.Cloud };
            float startX = r.x + 32, startY = r.y + 84;
            float colW = (r.width - 80) * 0.5f, rowH = 108f;
            for (int i = 0; i < order.Length; i++)
            {
                var item = order[i];
                int col = i % 2, row = i / 2;
                var card = new Rect(startX + col * (colW + 16f), startY + row * (rowH + 10f), colW, rowH);
                GameUi.Fill(card, GameUi.Card, 18f);
                GameUi.Outline(card, GameUi.WithAlpha(GameUi.Cocoa, 0.65f), 1.8f, 18f);

                var iconBox = new Rect(card.x + 12, card.y + 14, 80, 80);
                GameUi.Fill(new Rect(iconBox.x + 6, iconBox.y + 6, 68, 68), GameUi.Cream, 14f);
                var tex = Course03ItemIcons.Get(item);
                if (tex) GUI.DrawTexture(new Rect(iconBox.x + 12, iconBox.y + 12, 56, 56), tex, ScaleMode.ScaleToFit, true);
                if (GameUi.SlotFrame) GUI.DrawTexture(iconBox, GameUi.SlotFrame, ScaleMode.StretchToFill, true);

                GameUi.Text(new Rect(card.x + 104, card.y + 12, 170, 26), Course03Drive.ItemNames[(int)item], 18, GameUi.Ink, true);
                GameUi.Chip(new Rect(card.xMax - 122, card.y + 12, 108, 24), Course03ItemIcons.DropBand(item), Course03ItemIcons.DropColor(item), GameUi.Ink, 11);
                GameUi.WrappedText(new Rect(card.x + 104, card.y + 42, card.width - 118, 56), Course03ItemIcons.Describe(item), 13, GameUi.Muted);
            }

            var tipCard = new Rect(startX + (colW + 16f), startY + 3 * (rowH + 10f), colW, rowH);
            GameUi.Fill(tipCard, GameUi.SunSoft, 18f);
            GameUi.Outline(tipCard, GameUi.Cocoa, 2f, 18f);
            var qTex = Course03ItemIcons.Mystery();
            if (qTex) GUI.DrawTexture(new Rect(tipCard.x + 12, tipCard.y + 14, 80, 80), qTex, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(tipCard.x + 104, tipCard.y + 12, tipCard.width - 116, 26), "듀얼 슬롯 & 바로 멈추기 팁!", 17, GameUi.Ink, true);
            GameUi.WrappedText(new Rect(tipCard.x + 104, tipCard.y + 42, tipCard.width - 118, 56),
                "주 슬롯을 쓰면 예비 슬롯이 자동으로 올라와요. 룰렛이 돌아갈 때 아이템 버튼을 한 번 더 누르면 더 빨리 멈출 수 있어요!", 13, GameUi.Ink);

            if (GameUi.Button(new Rect(r.x + 32, r.yMax - 52, 176, 36), "‹ 조작법 안내 보기", GameUi.MintSoft, GameUi.Ink, 13, true, 18f))
            { showItemGuide = false; showControls = true; KartAudio.PlayUiClick(); }
        }

        // ------------------------------------------------------------------ 4) Controls Modal
        void DrawControlsModal()
        {
            var r = new Rect(216, 76, 848, 568);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 160, r.y - 16, 320, 54), "조작법 안내", 22);

            if (GameUi.Button(new Rect(r.xMax - 274, r.y + 28, 132, 36), "★ 아이템 도감 ›", GameUi.SunSoft, GameUi.Ink, 13, true, 18f))
            { showControls = false; showItemGuide = true; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(r.xMax - 134, r.y + 28, 100, 36), "닫기", GameUi.Sun, GameUi.Ink, 15, true, 18f))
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
            string[] head = { "", "키보드", "게임패드", "휴대폰 (대기방 QR)" };
            float[] cols = { 34, 236, 416, 584 };
            for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 82, 220, 24), head[c], 14, GameUi.Muted, true);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                if (i % 2 == 0) GameUi.Fill(new Rect(r.x + 26, r.y + 112 + i * 46, r.width - 52, 40), GameUi.Card, 12f);
                for (int c = 0; c < 4; c++) GameUi.BodyText(new Rect(r.x + cols[c], r.y + 116 + i * 46, 230, 30), rows[i, c], 15, GameUi.Ink, c == 0);
            }
            GameUi.BodyText(new Rect(r.x + 34, r.yMax - 114, 780, 24), "코너에서 드리프트를 모았다가 떼면 가속 · 1 이후에 가속하면 스타트 대시 · 앞 카트 뒤 1초면 슬립스트림", 13, GameUi.Muted, true);
            GameUi.Text(new Rect(r.x + 34, r.yMax - 84, 780, 24), "★ 아이템은 주 슬롯 + 예비 슬롯 최대 2개 보유 가능! 주 슬롯 사용 시 예비 아이템이 자동으로 올라옵니다.", 14, GameUi.Ink, true);
            GameUi.BodyText(new Rect(r.x + 34, r.yMax - 54, 780, 24), "대시 · 버블 · 꿀 · 물풍선 · 로켓 사탕 · 먹구름 · 트리플 대시   (뒤처질수록 역전 아이템 확률 상승)", 13, GameUi.Muted, true);
        }
    }
}
