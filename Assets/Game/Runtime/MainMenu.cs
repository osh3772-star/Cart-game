using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Garage;

namespace KartUnity.Game
{
    // The garage menu: pick a mode, a character, a vehicle (and paint for the basic kart), a course and options,
    // then start. The selected kart turns on a stage rendered into the left half of the screen.
    // Keyboard: Tab mode · Q/E character · 1-9 vehicle · A/D turn the preview · F1 controls · Enter start · Esc quit.
    public class MainMenu : MonoBehaviour
    {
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


        static bool titleDismissed;
        bool showingTitle;
        int titleSceneIdx;
        float titleSceneTimer;
        Texture2D titleBgCur, titleBgPrev, titleLogo;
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
            titleBgPrev = titleBgCur;
            titleSceneIdx = (nextIdx + list.Length) % list.Length;
            titleBgCur = Resources.Load<Texture2D>("Scenery/" + list[titleSceneIdx].id);
            if (!titleBgCur && coursePreviews != null && titleSceneIdx < coursePreviews.Length)
                titleBgCur = coursePreviews[titleSceneIdx];
            titleSceneTimer = 0f;
        }

        void UpdateTitle(float dt)
        {
            titleSceneTimer += dt;
            if (titleSceneTimer >= 7.5f) LoadTitleBackdrop(titleSceneIdx + 1);

            if (titleCam && titleStage)
            {
                float t = Time.unscaledTime;
                float angle = Mathf.Sin(t * 0.22f) * 6f * Mathf.Deg2Rad;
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


            if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.JoystickButton7)) OpenGarage();
        }

        void OpenGarage()
        {
            showingTitle = false;
            titleDismissed = true;
            if (titleStage) Destroy(titleStage.gameObject);
            if (titleCam) titleCam.targetTexture = null;
            if (titleView) { titleView.Release(); Destroy(titleView); }
            titleBgCur = titleBgPrev = null;
            studio.enabled = true;
            KartAudio.PlayUiStart();
        }

        void DrawTitle()
        {
            float t = Time.unscaledTime;
            var bg = new Rect(-28 + 22 * Mathf.Sin(t * .2f), -16, W + 56, H + 32);
            float fade = Mathf.Clamp01(titleSceneTimer / 1.1f);
            if (titleBgPrev && fade < 1) GUI.DrawTexture(bg, titleBgPrev, ScaleMode.ScaleAndCrop, false);
            if (titleBgCur)
            {
                GUI.color = new Color(1, 1, 1, titleBgPrev ? fade : 1);
                GUI.DrawTexture(bg, titleBgCur, ScaleMode.ScaleAndCrop, true);
                GUI.color = Color.white;
            }
            float y = 8 + Mathf.Sin(t * 2f) * 5;
            if (titleLogo) GUI.DrawTexture(new Rect(290, y, 700, 302), titleLogo, ScaleMode.ScaleToFit);
            GameUi.Fill(new Rect(526, y + 242, 228, 48), GameUi.Ink, 24);
            GameUi.Text(new Rect(526, y + 240, 228, 48), "ちいカート", 28, Color.white, true, TextAnchor.MiddleCenter);
            var parade = new Rect(0, 189, W, 525);
            for (int i = 0; i < paradeRigs.Length; i++)
            {
                var rig = paradeRigs[i];
                if (!rig || !titleCam) continue;
                Vector3 at = titleCam.WorldToViewportPoint(rig.transform.position);
                float sx = parade.center.x + (at.x - .5f) * parade.height * titleCam.aspect;
                float sy = parade.yMax - at.y * parade.height;
                GUI.DrawTexture(new Rect(sx - 114, sy - 23, 228, 46), shadow);
            }
            if (titleView) GUI.DrawTexture(parade, titleView, ScaleMode.ScaleToFit, true);
            var start = new Rect(454, 609 + Mathf.Sin(t * 3) * 3, 372, 68);
            GameUi.Fill(new Rect(start.x-4, start.y-4, start.width+8, start.height+12), GameUi.Ink, 40);
            GameUi.Fill(start, GameUi.Sun, 34);
            GameUi.Text(start, GameLoc.T("시작하기   ▶", "スタート   ▶"), 30, GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (GUI.Button(new Rect(0,0,W,H), GUIContent.none, GUIStyle.none)) OpenGarage();
        }

        public GarageCatalog catalog;
        public Texture2D[] driverIcons = new Texture2D[KartRoster.DriverNames.Length];
        public Texture2D[] vehicleIcons = new Texture2D[KartRoster.VehicleNames.Length];
        public Texture2D[] coursePreviews;

        const float W = 1280f, H = 720f;
        Transform stage;
        Camera studio;
        RenderTexture view;
        GarageRig preview;
        float spin = 30f, spinVelocity = 18f;
        bool showControls, showSound;
        readonly Texture2D[] symbols = new Texture2D[CourseCatalog.Courses.Length];
        Texture2D shadow, backdrop;
        string backdropId;
        Courses.TracksideCrew guest;
        // Tabs: 0 single (Solo or TimeAttack), 1 local multiplayer, 2 online.
        static string ModeName(int tab) => tab == 0 ? GameLoc.T("싱글", "シングル") : tab == 1 ? GameLoc.T("로컬 멀티", "ローカルマルチ") : GameLoc.T("온라인", "オンライン");
        static readonly GameMode[] TabModes = { GameMode.Solo, GameMode.Local, GameMode.Online };
        static int Tab(GameMode m) => m == GameMode.Local ? 1 : m == GameMode.Online ? 2 : 0;
        static string ModeTitle(GameMode m) => m == GameMode.TimeAttack ? GameLoc.T("타임 어택", "タイムアタック") : m == GameMode.Solo ? GameLoc.T("싱글 · CPU 3대", "シングル · CPU 3台") : ModeName(Tab(m));
        static string ModeNote(GameMode m) => m == GameMode.Solo ? GameLoc.T("CPU 3대와 레이스", "CPU 3台とレース") : m == GameMode.TimeAttack ? GameLoc.T("기록 도전 · 혼자 주행", "記録に挑戦 · ソロ走行") : m == GameMode.Local ? GameLoc.T("한 PC · 휴대폰 컨트롤러 · 분할 화면", "1台のPC · スマホコントローラー · 画面分割") : GameLoc.T("참가 코드 또는 같은 네트워크", "参加コードまたは同じネットワーク");
        static string CpuName(int i) => i == 0 ? GameLoc.T("쉬움", "かんたん") : i == 1 ? GameLoc.T("보통", "ふつう") : GameLoc.T("어려움", "むずかしい");

        // Test and server flags skip the menu and go straight to the race scene (see OnlineRace).
        static readonly string[] DirectFlags = { "-kart-online-menu", "-kart-solo", "-kart-local", "-kart-lan-host", "-kart-lan-join", "-kart-relay-host", "-kart-relay-join" };


        static string DrivingTip(string course) => course switch
        {
            "course01" => GameLoc.T("오른쪽 편지를 받아 왼쪽 우체통에 배달하세요.", "右の手紙を拾って左のポストに届けましょう。"),
            "course02" => GameLoc.T("물속에서 파란 물살을 29m 이상 따라가면 가속해요.", "水中で青い水流を29m以上たどると加速します。"),
            "course03" => GameLoc.T("두 곳의 단풍길에서 드리프트해 열쇠를 모으세요.", "2か所の紅葉道でドリフトして鍵を集めましょう。"),
            "course04" => GameLoc.T("개울에 잠수하면 오른쪽 비눗방울로 보호막을 얻어요.", "小川に潜ると右のシャボン玉でバリアを得られます。"),
            "course05" => GameLoc.T("움직이는 바위 옆을 아슬아슬하게 지나가면 가속해요.", "動く岩のすぐそばをすり抜けると加速します。"),
            "course06" => GameLoc.T("오른쪽에서 활공하거나 왼쪽 아이템을 노려 보세요.", "右から滑空するか、左のアイテムを狙ってみましょう。"),
            "course07" => GameLoc.T("건반을 지날 때마다 드리프트 키를 한 번씩 누르세요.", "鍵盤を通るたびにドリフトキーを1回ずつ押しましょう。"),
            "course08" => GameLoc.T("활공 중 오른쪽, 왼쪽 순서로 별 고리를 통과하세요.", "滑空中、右・左の順に星リングをくぐりましょう。"),
            "course09" => GameLoc.T("오른쪽 데크는 바람개비, 왼쪽 길은 아이템이 있어요.", "右のデッキは風車、左の道にはアイテムがあります。"),
            "course10" => GameLoc.T("세 번의 낙하마다 뜨자마자 드리프트 키를 누르세요.", "3回の落下ごとに浮いた瞬間にドリフトキーを押しましょう。"),
            "course11" => GameLoc.T("물속 진주를 챙긴 뒤 하늘의 조개 고리를 통과하세요.", "水中の真珠を取ってから空の貝リングをくぐりましょう。"),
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
                    shadow.SetPixel(x, y, new Color(.02f, .12f, .16f, .26f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, r)))));
                }
            shadow.Apply();
            showingTitle = !Application.isBatchMode && !titleDismissed && !args.Contains("-kart-menu");
            if (showingTitle)
            {
                studio.enabled = false;
                titleLogo = Resources.Load<Texture2D>("UiArt/title_logo");
                BuildTitleParade();
                LoadTitleBackdrop(0);
            }
            Spawn();
            KartAudio.PlayMenuBgm();
        }

        void OnDestroy() { if (titleView) titleView.Release(); if (titleStage) Destroy(titleStage.gameObject); if (guest) Destroy(guest.gameObject); if (view) view.Release(); if (shadow) Destroy(shadow); if (stage) Destroy(stage.gameObject); }

        void Spawn()
        {
            if (preview) Destroy(preview.gameObject);
            preview = catalog ? catalog.Spawn(GameSession.Driver, GameSession.Vehicle, stage) : null;
            if (preview) preview.SetBodyColor(GameSession.Paint);
        }

        void Choose(int driver, int vehicle)
        {
            int driverCount = KartRoster.DriverNames.Length;
            int nextDriver = ((driver % driverCount) + driverCount) % driverCount;
            bool driverChanged = nextDriver != GameSession.Driver;
            GameSession.Driver = nextDriver;
            GameSession.Vehicle = (vehicle + KartRoster.VehicleNames.Length) % KartRoster.VehicleNames.Length;
            GameSession.Save(); Spawn();
            KartAudio.PlayUiSelect();
            if (driverChanged) KartAudio.PlayDriverVoice(GameSession.Driver, "idle", 1, 0.35f);
        }

        void Update()
        {
            if (showingTitle) { UpdateTitle(Time.unscaledDeltaTime); return; }
            if (showControls || showSound)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F1))
                    showControls = showSound = false;
                return;
            }
            if (Input.GetKeyDown(KeyCode.Q)) Choose(GameSession.Driver - 1, GameSession.Vehicle);
            if (Input.GetKeyDown(KeyCode.E)) Choose(GameSession.Driver + 1, GameSession.Vehicle);
            for (int i = 0; i < KartRoster.VehicleNames.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Choose(GameSession.Driver, i);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Choose(GameSession.Driver, GameSession.Vehicle - 1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Choose(GameSession.Driver, GameSession.Vehicle + 1);
            if (Input.GetKeyDown(KeyCode.Tab)) { GameSession.Mode = TabModes[(Tab(GameSession.Mode) + 1) % 3]; GameSession.Save(); KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.X))
            {
                var entries = CourseCatalog.Courses;
                int current = System.Array.FindIndex(entries, c => c.id == GameSession.Course);
                int step = Input.GetKeyDown(KeyCode.Z) ? -1 : 1;
                GameSession.Course = entries[(current + step + entries.Length) % entries.Length].id;
                GameSession.Save();
                KartAudio.PlayUiSelect();
            }
            if (Input.GetKeyDown(KeyCode.F1)) { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }
            if (!showSound && !showControls && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) StartRace();
            if (Input.GetKeyDown(KeyCode.Escape)) { if (showSound) { showSound = false; KartAudio.PlayUiBack(); } else if (showControls) { showControls = false; KartAudio.PlayUiBack(); } else Application.Quit(); }
            float turn = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            spinVelocity = Mathf.MoveTowards(spinVelocity, turn != 0 ? turn * 120f : 18f, 240f * Time.deltaTime);
            spin += spinVelocity * Time.deltaTime;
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
            if (preview) preview.Tick(0f, Mathf.Sin(Time.time * .7f) * .35f, Time.deltaTime);
        }

        public void StartRace()
        {
            var course = CourseCatalog.Find(GameSession.Course);
            if (course == null) return;
            KartAudio.PlayUiStart();
            GameSession.FromMenu = true; GameSession.Save();
            SceneManager.LoadScene(course.scene);
        }

        void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / W, Screen.height / H);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - W * scale) / 2, (Screen.height - H * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Sky);

            if (showingTitle) { DrawTitle(); return; }
            if (showControls || showSound) GUI.enabled = false;
            // Header: title and modes.
            GameUi.Fill(new Rect(0, 0, W, 76), GameUi.Ink);
            GameUi.Text(new Rect(36, 12, 360, 52), "ちいカート", 30, Color.white, true);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(430 + i * 164, 16, 152, 44);
                bool on = Tab(GameSession.Mode) == i;
                if (GameUi.Button(r, ModeName(i), on ? GameUi.Mint : new Color(.2f, .3f, .4f), on ? GameUi.Ink : Color.white, 18) && !on) { GameSession.Mode = TabModes[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
            }
            if (GameUi.Button(new Rect(W - 344, 20, 98, 36), KartAudio.Muted ? GameLoc.T("음소거", "ミュート") : GameLoc.T("사운드", "サウンド"), showSound ? GameUi.Mint : new Color(.2f, .3f, .4f), showSound ? GameUi.Ink : Color.white, 15)) { showSound = !showSound; if (showSound) showControls = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 236, 20, 106, 36), GameLoc.T("조작법 F1", "操作方法 F1"), showControls ? GameUi.Mint : new Color(.2f, .3f, .4f), showControls ? GameUi.Ink : Color.white, 15)) { showControls = !showControls; if (showControls) showSound = false; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(W - 120, 20, 90, 36), GameLoc.T("종료", "終了"), new Color(.2f, .3f, .4f), Color.white, 15)) { KartAudio.PlayUiBack(); Application.Quit(); }

            // Preview and stats.
            var stats = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            GameUi.Fill(new Rect(36, 98, 150, 30), GameUi.Ink, 15);
            GameUi.Text(new Rect(36, 98, 150, 30), $"{KartRoster.VehicleKinds[GameSession.Vehicle]}  /  {GameSession.Vehicle + 1:00}", 14, GameUi.Mint, true, TextAnchor.MiddleCenter);
            GameUi.Text(new Rect(36, 132, 560, 60), KartRoster.VehicleNames[GameSession.Vehicle], 42, GameUi.Ink, true);
            GameUi.Text(new Rect(38, 190, 560, 28), $"{KartRoster.DriverNames[GameSession.Driver]}  ·  {KartRoster.DriverNotes[GameSession.Driver]}", 17, GameUi.Muted);
            var courses = CourseCatalog.Courses;
            var selected = CourseCatalog.Find(GameSession.Course) ?? courses[0];
            int ci = System.Array.IndexOf(courses, selected);
            GameUi.Fill(new Rect(36, 224, 554, 382), GameUi.Ink, 20);
            Texture2D landscape = backdrop;
            if (!landscape && coursePreviews != null && ci < coursePreviews.Length) landscape = coursePreviews[ci];
            if (landscape) GUI.DrawTexture(new Rect(36, 224, 554, 312), landscape, ScaleMode.ScaleAndCrop, false,
                0, Color.white, Vector4.zero, new Vector4(20, 20, 0, 0));
            GUI.DrawTexture(new Rect(95, 466, 336, 58), shadow);
            if (guest) GUI.DrawTexture(new Rect(414, 471, 102, 26), shadow);
            if (view) GUI.DrawTexture(new Rect(40, 234, 544, 308), view, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(54, 541, 380, 28), $"{ci+1:00}   {selected.name}", 18, GameUi.Mint, true);
            GameUi.Text(new Rect(54, 569, 512, 25), DrivingTip(selected.id), 15, Color.white);
            if (GameSession.Course == "course10" &&
                GameUi.Button(new Rect(464, 545, 108, 30), GameSession.ForestMist ? GameLoc.T("안개  켜짐", "霧  ON") : GameLoc.T("안개  꺼짐", "霧  OFF"),
                    GameSession.ForestMist ? GameUi.Mint : GameUi.Card, GameUi.Ink, 16))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }
            // 3 x 2 grid; weight is a trait rather than "more is better", so its bar is yellow.
            string[] labels = { GameLoc.T("최고 속도", "最高速度"), GameLoc.T("가속", "加速"), GameLoc.T("핸들링", "ハンドリング"), GameLoc.T("드리프트", "ドリフト"), GameLoc.T("무게", "重さ") };
            float[] values = { KartRoster.SpeedBar(stats), KartRoster.AccelBar(stats), KartRoster.HandlingBar(stats), KartRoster.DriftBar(stats), KartRoster.WeightBar(stats) };
            for (int i = 0; i < labels.Length; i++)
            {
                float x = 40 + (i % 3) * 185, y = 626 + (i / 3) * 28;
                GameUi.Text(new Rect(x, y, 70, 22), labels[i], 14, GameUi.Ink, true);
                GameUi.Bar(new Rect(x + 72, y + 6, 100, 10), values[i], i == 4 ? GameUi.Sun : GameUi.Mint);
            }

            // Selection panel.
            var panel = new Rect(620, 96, 624, 604);
            GameUi.Fill(panel, Color.white, 22);
            float px = panel.x + 26, pw = panel.width - 52, y0 = panel.y + 14;
            GameUi.Text(new Rect(px, y0, 200, 30), GameLoc.T("캐릭터", "キャラクター"), 20, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 120, y0, 120, 30), "Q / E", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
            int driverCount = KartRoster.DriverNames.Length;
            float dw = pw / driverCount;
            for (int i = 0; i < driverCount; i++)
            {
                var r = new Rect(px + i * dw, y0 + 34, dw - 6, 84);
                bool on = GameSession.Driver == i;
                GameUi.Fill(r, on ? GameUi.Mint : GameUi.Card, 12);
                if (driverIcons != null && i < driverIcons.Length && driverIcons[i]) GUI.DrawTexture(new Rect(r.x + 6, r.y + 2, r.width - 12, r.height - 22), driverIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x, r.y + r.height - 21, r.width, 19), KartRoster.DriverNames[i], 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x + 6, r.y + 2, 26, 16), $"0{i + 1}", 11, GameUi.Ink, true);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Choose(i, GameSession.Vehicle);
            }
            float yv = y0 + 130;
            GameUi.Text(new Rect(px, yv, 200, 30), GameLoc.T("탈것", "マシン"), 20, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 120, yv, 120, 30), $"1 - {KartRoster.VehicleNames.Length}", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
            for (int i = 0; i < KartRoster.VehicleNames.Length; i++)
            {
                var r = new Rect(px + (i % 3) * (pw / 3), yv + 34 + (i / 3) * 56, pw / 3 - 8, 52);
                bool on = GameSession.Vehicle == i;
                GameUi.Fill(r, on ? GameUi.Mint : GameUi.Card, 12);
                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i]) GUI.DrawTexture(new Rect(r.x + 12, r.y + 2, 71, 48), vehicleIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x + 80, r.y, r.width - 85, r.height), KartRoster.VehicleNames[i], 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x + 7, r.y + 2, 20, 16), (i + 1).ToString(), 11, GameUi.Ink, true);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Choose(GameSession.Driver, i);
            }
            float yc = yv + 210;
            if (GameSession.Vehicle == 0)
            {
                GameUi.Text(new Rect(px, yc, 120, 26), GameLoc.T("차체 색", "ボディカラー"), 15, GameUi.Ink, true);
                for (int i = 0; i < KartRoster.PaintPresets.Length; i++)
                {
                    var r = new Rect(px + 90 + i * 40, yc + 2, 30, 22);
                    Color32 c = KartRoster.PaintPresets[i];
                    bool on = c.r == GameSession.Paint.r && c.g == GameSession.Paint.g && c.b == GameSession.Paint.b;
                    if (on) GameUi.Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), GameUi.Ink, 8);
                    GameUi.Fill(r, c, 6);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Paint = c; GameSession.Save(); if (preview) preview.SetBodyColor(c); KartAudio.PlayUiClick(); }
                }
            }
            else GameUi.Text(new Rect(px, yc, pw, 26), GameLoc.T("차체 색은 기본 카트에서 바꿀 수 있습니다", "ボディカラーはベーシックカートで変更できます"), 13, GameUi.Muted);

            // Course cards.
            float yk = yc + 36;
            GameUi.Text(new Rect(px, yk, 200, 28), GameLoc.T("코스   Z / X", "コース   Z / X"), 20, GameUi.Ink, true);
            GameUi.Text(new Rect(px + 130, yk, pw - 136, 28),
                $"{selected.lengthMetres:0} m  ·  {selected.DisplaySubtitle}", 14, GameUi.Muted, false, TextAnchor.MiddleRight);
            bool compact = courses.Length > 7;
            for (int i = 0; i < courses.Length; i++)
            {
                var r = new Rect(px + i * (pw / courses.Length), yk + 32, pw / courses.Length - 5, 64);
                bool on = GameSession.Course == courses[i].id;
                GameUi.Fill(r, on ? GameUi.Ink : GameUi.Card, 12);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);
                if (symbols[i]) GUI.DrawTexture(new Rect(r.center.x - 18, r.y + 4, 36, 36), symbols[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x, r.y + 39, r.width, 24), compact ? (i + 1).ToString("00") : courses[i].DisplayName,
                    compact ? 14 : courses.Length > 5 ? 11 : 13,
                    on ? Color.white : GameUi.Ink, true, TextAnchor.MiddleCenter);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Course = courses[i].id; GameSession.Save(); KartAudio.PlayUiSelect(); }
            }

            // Options for the selected mode.
            float yo = yk + 110;
            if (GameSession.Mode != GameMode.Online)
            {
                GameUi.Text(new Rect(px, yo, 90, 30), GameLoc.T("바퀴 수", "周回数"), 15, GameUi.Ink, true);
                int[] lapChoices = { 1, 3, 5 };
                for (int i = 0; i < lapChoices.Length; i++)
                {
                    bool on = GameSession.Laps == lapChoices[i];
                    if (GameUi.Button(new Rect(px + 80 + i * 52, yo + 1, 46, 28), lapChoices[i].ToString(), on ? GameUi.Ink : GameUi.Card, on ? Color.white : GameUi.Ink, 15)) { GameSession.Laps = lapChoices[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
                }
                GameUi.Text(new Rect(px + 246, yo, 50, 30), "CPU", 15, GameUi.Ink, true);
                for (int i = 0; i < 4; i++)
                {
                    // Single: three CPU levels or no CPUs (time attack). Local: CPU level for the empty slots.
                    if (i == 3 && GameSession.Mode == GameMode.Local) break;
                    bool on = i == 3 ? GameSession.Mode == GameMode.TimeAttack : GameSession.Mode != GameMode.TimeAttack && GameSession.CpuLevel == i;
                    string label = i == 3 ? GameLoc.T("없음", "なし") : CpuName(i);
                    if (GameUi.Button(new Rect(px + 292 + i * 70, yo + 1, 66, 28), label, on ? GameUi.Ink : GameUi.Card, on ? Color.white : GameUi.Ink, 14))
                    {
                        if (i == 3) GameSession.Mode = GameMode.TimeAttack;
                        else { GameSession.CpuLevel = i; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                        GameSession.Save();
                        KartAudio.PlayUiClick();
                    }
                }
            }
            else GameUi.Text(new Rect(px, yo, pw, 30), GameLoc.T("다음 화면에서 방을 만들거나 참가 코드로 들어갑니다", "次の画面でルームを作成するか、参加コードで入室します"), 14, GameUi.Muted);

            if (GameUi.Button(new Rect(px, panel.yMax - 66, pw, 50), $"{GameLoc.T("출발", "スタート")}   ›   {ModeTitle(GameSession.Mode)}", GameUi.Sun, GameUi.Ink, 22)) StartRace();
            GameUi.Text(new Rect(36, H - 26, 560, 22), $"{ModeNote(GameSession.Mode)}{(GameSession.Mode == GameMode.TimeAttack ? $" · {GameLoc.T("최고", "ベスト")} {GameUi.Time(GameSession.BestRace(GameSession.Course, GameSession.Laps))}" : "")}   ·   A / D {GameLoc.T("회전", "回転")}   ·   Tab {GameLoc.T("모드", "モード")}   ·   F1 {GameLoc.T("조작법", "操作方法")}", 13, GameUi.Muted);
            GUI.enabled = true;
            if (showControls) DrawControls();
            if (showSound) showSound = KartAudioUi.DrawModal(W, H);
        }

        void DrawControls()
        {
            var r = new Rect(240, 95, 800, 530);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, .35f));
            GameUi.Fill(r, Color.white, 22);
            GameUi.Text(new Rect(r.x + 30, r.y + 20, 400, 40), GameLoc.T("조작법", "操作方法"), 26, GameUi.Ink, true);
            string[,] rows =
            {
                { GameLoc.T("가속 / 브레이크·후진", "アクセル / ブレーキ・バック"), "W, ↑ / S, ↓", "A / B, X (RT / LT)", GameLoc.T("가속 페달 / 브레이크 페달", "アクセルペダル / ブレーキペダル") },
                { GameLoc.T("조향", "ステアリング"), "A, D, ←, →", GameLoc.T("왼쪽 스틱", "左スティック"), GameLoc.T("기울이기, 핸들 드래그, ◀ ▶", "傾け、ハンドルドラッグ、◀ ▶") },
                { GameLoc.T("드리프트 · 공중 액션", "ドリフト · 空中アクション"), "Space, Shift", "RB", GameLoc.T("드리프트 버튼", "ドリフトボタン") },
                { GameLoc.T("아이템", "アイテム"), "E, Ctrl", "LB", GameLoc.T("아이템 버튼", "アイテムボタン") },
                { GameLoc.T("뒤 보기", "後方確認"), "C, Q", "Y", GameLoc.T("뒤 보기 버튼", "後方確認ボタン") },
                { GameLoc.T("일시정지 · 메뉴", "ポーズ · メニュー"), "Esc", "Start", "—" },
            };
            string[] head = { "", GameLoc.T("키보드", "キーボード"), GameLoc.T("게임패드", "ゲームパッド"), GameLoc.T("휴대폰 (화면의 QR)", "スマホ (画面のQR)") };
            float[] cols = { 30, 230, 400, 560 };
            for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 76, 220, 26), head[c], 14, GameUi.Muted, true);
            for (int i = 0; i < rows.GetLength(0); i++)
                for (int c = 0; c < 4; c++) GameUi.Text(new Rect(r.x + cols[c], r.y + 110 + i * 46, 230, 30), rows[i, c], 15, GameUi.Ink, c == 0);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 108, 740, 24), GameLoc.T("코너에서 드리프트를 모았다가 떼면 가속 · GO 직전에 가속하면 출발 대시 · 앞 카트 뒤 1초면 슬립스트림", "コーナーでドリフトを溜めて離すと加速 · GO直前のアクセルでスタートダッシュ · 前方カート後方1秒でスリップストリーム"), 13, GameUi.Muted);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 80, 740, 24), GameLoc.T("날개 발판과 물속에서 장비가 자동으로 펼쳐져요. 점프나 낙하 직후 드리프트를 한 번 누르면 착지할 때 가속해요.", "ウイングパネルや水中で装備が自動展開します。ジャンプや落下直後にドリフトを1回押すと着地時に加速します。"), 13, GameUi.Ink, true);
            GameUi.Text(new Rect(r.x + 30, r.yMax - 52, 740, 24), GameLoc.T("대시 · 버블 · 꿀 · 물풍선 · 로켓 사탕 · 먹구름 · 트리플 대시    뒤처질수록 강한 아이템이 나와요.", "ダッシュ · バブル · ハチミツ · 水風船 · ロケットキャンディ · 雨雲 · トリプルダッシュ    下位ほど強力なアイテムが出ます。"), 13, GameUi.Muted);
            if (GameUi.Button(new Rect(r.xMax - 130, r.y + 22, 100, 34), GameLoc.T("닫기", "閉じる"), GameUi.Ink, Color.white, 15)) { showControls = false; KartAudio.PlayUiBack(); }
        }
    }
}
