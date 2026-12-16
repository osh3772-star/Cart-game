using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KartUnity.Game
{
    // Persistent Illustrated Storybook Async Loading Screen, Page-Turn Curtain & Toast Notifications.
    // Replaces blank synchronous freezes with a full-bleed destination course postcard, course crest,
    // rotating Nano Banana item/driving tips, and a driver-portrait progress track during async scene loads.
    public sealed class GameTransition : MonoBehaviour
    {
        public static GameTransition Instance { get; private set; }
        public static bool Busy => Instance && Instance.fadingOut;

        const float UiW = 1280f, UiH = 720f;
        const float FadeDuration = 0.26f;
        const float MinLoadShowcase = 0.82f;

        float fadeAlpha;
        float loadProgress;
        bool fadingOut;
        bool loadingVisible;
        bool previewLoading;
        Coroutine fadeRoutine;

        // Loading screen destination metadata & art cache
        CourseCatalog.Course targetCourse;
        string targetHeadline = GameLoc.T("코스 준비 중", "コース準備中");
        string targetSubline = GameLoc.T("동화 서킷으로 이동하고 있어요", "絵本サーキットへ移動しています");
        string targetCourseTip = "";
        int tipIndex;
        Texture2D targetScenery, targetSymbol, targetTipIcon;

        string toastText;
        Color toastColor;
        float toastStart = -99f, toastDuration = 2.0f;

        static readonly (string icon, string titleKo, string titleJa, string bodyKo, string bodyJa)[] RaceTips =
        {
            ("UiArt/item_dash",        "스타트 대시 타이밍!",     "スタートダッシュのタイミング！", "카운트다운 숫자 '1'이 지나간 직후 가속을 누르면 폭발 스타트 대시로 앞서나가요!", "カウントダウン「1」の直後にアクセルを押すとスタートダッシュで飛び出せます！"),
            ("UiArt/item_triple_dash", "3단계 울트라 드리프트!",  "3段階ウルトラドリフト！", "코너에서 드리프트를 길게 모으면 미니 → 슈퍼 → 울트라(★★★) 순으로 강한 부스트가 터져요!", "コーナーでドリフトを長く溜めるとミニ→スーパー→ウルトラ(★★★)の順に強力なブーストが発動！"),
            ("UiArt/item_bubble",      "비눗방울 방어막 활용!",   "シャボン玉バリア活用！", "물풍선이나 먹구름 경고가 뜨면 버블을 써서 공격을 한 번 완벽하게 튕겨낼 수 있어요!", "水風船や雨雲の警告が出たらバブルで攻撃を1回ガードできます！"),
            ("UiArt/item_mystery",     "듀얼 슬롯 & 룰렛 멈추기", "デュアルスロット＆ルーレット止め", "별사탕 상자에서 최대 2개까지 보관 가능! 룰렛 중 아이템 키를 한 번 더 누르면 바로 멈춰요!", "こんぺいとうボックスで最大2個まで保持可能！ルーレット中にアイテムキーをもう一度押すと即決定！"),
            ("UiArt/item_rocket",      "슬립스트림 역전 추월!",   "スリップストリーム逆転！", "앞 카트 바로 뒤를 1초 이상 따라 달리면 바람길이 열리며 짜릿한 추월 가속이 붙어요!", "前方のカートの真後ろを1秒以上走るとスリップストリームで追い抜き加速が発動します！"),
            ("UiArt/item_balloon",     "휴대폰 핸들 & 4인 로컬!", "スマホハンドル＆4人ローカル！", "대기방 QR을 휴대폰으로 찍으면 별도 앱 없이 최대 4명이 함께 달리고 리액션도 할 수 있어요!", "待機室のQRをスマホで読み取るとアプリ不要で最大4人プレイやリアクションが楽しめます！"),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance) return;
            var go = new GameObject("GameTransition");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameTransition>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // Optional CLI preview flag (-kart-loading [-kart-course course03]) for visual QA of the loading screen.
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-kart-loading") >= 0)
            {
                int ci = System.Array.IndexOf(args, "-kart-course");
                string cid = ci >= 0 && ci + 1 < args.Length ? args[ci + 1] : "course03";
                var c = CourseCatalog.Find(cid) ?? CourseCatalog.Courses[2];
                PrepareLoadingCard(c.scene);
                previewLoading = true;
                loadingVisible = true;
                fadeAlpha = 1f;
                loadProgress = 0.72f;
            }
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (previewLoading) return;
            if (fadeAlpha > 0.01f)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                fadeRoutine = StartCoroutine(FadeOutRoutine());
            }
            fadingOut = false;
        }

        static bool IsAutomatedRun()
        {
            if (Application.isBatchMode) return true;
            var args = System.Environment.GetCommandLineArgs();
            return System.Array.IndexOf(args, "-kart-bot") >= 0 || System.Array.IndexOf(args, "-kart-autostart") >= 0;
        }

        public static void FadeToScene(string sceneName)
        {
            if (!Instance || IsAutomatedRun())
            {
                SceneManager.LoadScene(sceneName);
                return;
            }
            if (Instance.fadingOut) return;
            if (Instance.fadeRoutine != null) Instance.StopCoroutine(Instance.fadeRoutine);
            Instance.PrepareLoadingCard(sceneName);
            Instance.fadeRoutine = Instance.StartCoroutine(Instance.AsyncLoadRoutine(sceneName));
        }

        public static void QuickFade(System.Action atPeak)
        {
            if (!Instance || Application.isBatchMode) { atPeak?.Invoke(); return; }
            if (Instance.fadeRoutine != null) Instance.StopCoroutine(Instance.fadeRoutine);
            Instance.loadingVisible = false;
            Instance.fadeRoutine = Instance.StartCoroutine(Instance.QuickRoutine(atPeak));
        }

        public static void Toast(string message, Color? accent = null, float duration = 2.0f)
        {
            if (!Instance || string.IsNullOrEmpty(message)) return;
            Instance.toastText = message;
            Instance.toastColor = accent ?? GameUi.Mint;
            Instance.toastStart = Time.unscaledTime;
            Instance.toastDuration = Mathf.Max(0.8f, duration);
        }

        void PrepareLoadingCard(string sceneName)
        {
            targetCourse = System.Array.Find(CourseCatalog.Courses, c => c.scene == sceneName);
            if (targetCourse == null && sceneName != "menu")
                targetCourse = CourseCatalog.Find(GameSession.Course) ?? CourseCatalog.Courses[0];

            if (targetCourse != null)
            {
                targetHeadline = targetCourse.DisplayName;
                string stars = new string('★', CourseStars(targetCourse.id)) + new string('☆', 3 - CourseStars(targetCourse.id));
                targetSubline = $"{stars}  ·  {targetCourse.lengthMetres:0}m  ·  {targetCourse.DisplaySubtitle}";
                targetCourseTip = CourseTip(targetCourse.id);
                targetScenery = Resources.Load<Texture2D>("Scenery/" + targetCourse.id);
                targetSymbol = Resources.Load<Texture2D>("Symbols/" + targetCourse.id);
            }
            else
            {
                var cur = CourseCatalog.Find(GameSession.Course) ?? CourseCatalog.Courses[0];
                targetHeadline = GameLoc.T("카트 차고로 이동 중", "カートガレージへ移動中");
                targetSubline = GameLoc.T("캐릭터 · 탈것 · 11개 동화 코스를 준비하고 있어요", "キャラ・マシン・11の絵本コースを準備しています");
                targetCourseTip = GameLoc.T("차고에서 캐릭터를 클릭하면 반갑게 인사해요! 드래그로 360° 회전도 가능해요.", "ガレージでキャラをクリックすると挨拶してくれます！ドラッグで360°回転もできます。");
                targetScenery = Resources.Load<Texture2D>("Scenery/" + cur.id);
                targetSymbol = Resources.Load<Texture2D>("Symbols/" + cur.id);
            }
            if (GameSession.FromMenu && SoloSeries.Course == null && GameSession.Mode == GameMode.Online && sceneName != "menu")
            {
                targetCourse = null;
                targetSymbol = GameUi.IconGlobe;
                targetHeadline = GameLoc.T("온라인 멀티", "オンライン対戦");
                targetSubline = GameLoc.T("방 찾기 · 방 만들기", "ルームを探す・作成する");
                targetCourseTip = GameLoc.T("참가하면 방장이 선택한 코스에서 함께 달려요.", "参加するとホストが選んだコースで走ります。");
            }
            else if (sceneName == "menu" && !GameSession.OpenOnlineGarage && GameSession.TitleDismissed)
            {
                targetHeadline = GameLoc.T("모드 선택", "モード選択");
                targetSubline = GameLoc.T("싱글 · 로컬 · 온라인", "シングル・ローカル・オンライン");
            }
            tipIndex = Mathf.Abs((targetCourse != null ? targetCourse.id.GetHashCode() : 0) + Mathf.FloorToInt(Time.unscaledTime)) % RaceTips.Length;
            targetTipIcon = Resources.Load<Texture2D>(RaceTips[tipIndex].icon);
            loadProgress = 0.04f;
        }

        static int CourseStars(string id) => id switch
        {
            "course01" or "course02" or "course04" => 1,
            "course03" or "course06" or "course07" or "course09" => 2,
            _ => 3
        };

        static string CourseTip(string id) => id switch
        {
            "course01" => GameLoc.T("마을 옆 지름길로 빠져나가면 편지 배달 보너스 가속을 얻어요!", "村の横の近道を通ると手紙配達のボーナス加速を得られます！"),
            "course02" => GameLoc.T("호수 속 반짝이는 물살 띠를 따라 달리면 수중 가속이 유지돼요!", "湖の中の光る水流帯に沿って走ると水中加速が維持されます！"),
            "course03" => GameLoc.T("단풍 낙엽이 쌓인 왼쪽 커브에서 길게 드리프트하면 3단계 부스트!", "紅葉が積もった左カーブで長くドリフトすると3段階ブースト！"),
            "course04" => GameLoc.T("개울에 잠수한 뒤 점프대에서 타이밍 맞춰 착지해 가속해 보세요!", "小川に潜ったあとジャンプ台でタイミングよく着地して加速しよう！"),
            "course05" => GameLoc.T("지하 동굴의 구르는 바위 옆을 아슬아슬하게 스치면 추가 가속!", "地下洞窟の転がる岩のそばをかすめると追加加速！"),
            "course06" => GameLoc.T("오른쪽 종이비행기 활공 루트와 왼쪽 아이템 루트를 전략적으로 선택하세요!", "右の紙飛行機グライドルートと左のアイテムルートを戦略的に選ぼう！"),
            "course07" => GameLoc.T("노을빛 건반 위를 지날 때마다 드리프트 키를 눌러 리듬 가속을 노려 보세요!", "夕焼けの鍵盤を通るたびにドリフトキーを押してリズム加速を狙おう！"),
            "course08" => GameLoc.T("구름 위 활공 중 오른쪽, 왼쪽 순서로 공중 별 고리를 통과해 보세요!", "雲の上の滑空中、右・左の順に空中の星リングをくぐろう！"),
            "course09" => GameLoc.T("오른쪽 데크의 바람개비 가속과 왼쪽 아이템 구간 중 상황에 맞게 선택!", "右デッキの風車加速と左のアイテム区間を状況に合わせて選ぼう！"),
            "course10" => GameLoc.T("깊은 숲의 세 번의 낙하마다 뜨자마자 드리프트 키로 공중 액션을 노리세요!", "深い森の3回の落下ごとに浮いた瞬間ドリフトキーで空中アクションを狙おう！"),
            "course11" => GameLoc.T("산호 바다 속 진주를 챙긴 뒤 절벽 활공으로 하늘 조개 고리를 통과하세요!", "サンゴの海で真珠を取ってから崖グライドで空の貝リングをくぐろう！"),
            _ => GameLoc.T("코너 드리프트와 슬립스트림을 조합하면 선두를 쉽게 따라잡을 수 있어요!", "コーナードリフトとスリップストリームを組み合わせれば先頭に追いつきやすいです！")
        };

        IEnumerator AsyncLoadRoutine(string sceneName)
        {
            fadingOut = true;
            loadingVisible = true;
            loadProgress = 0.05f;
            yield return FadeTo(1f, FadeDuration);

            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null) { SceneManager.LoadScene(sceneName); yield break; }
            op.allowSceneActivation = false;

            float shownFor = 0f;
            while (op.progress < 0.89f || shownFor < MinLoadShowcase)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                shownFor += dt;
                float raw = Mathf.Clamp01(op.progress / 0.9f);
                float timed = Mathf.Clamp01(shownFor / MinLoadShowcase);
                float target = Mathf.Min(raw, timed) * 0.96f + 0.04f;
                loadProgress = Mathf.MoveTowards(loadProgress, target, dt * 1.45f);
                yield return null;
            }
            loadProgress = 1f;
            yield return null;
            op.allowSceneActivation = true;
        }

        IEnumerator FadeOutRoutine()
        {
            loadProgress = 1f;
            yield return FadeTo(0f, FadeDuration);
            loadingVisible = false;
        }

        IEnumerator QuickRoutine(System.Action atPeak)
        {
            fadingOut = true;
            loadingVisible = false;
            yield return FadeTo(1f, FadeDuration * 0.72f);
            atPeak?.Invoke();
            fadingOut = false;
            yield return FadeTo(0f, FadeDuration * 0.85f);
        }

        IEnumerator FadeTo(float target, float duration)
        {
            float start = fadeAlpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                fadeAlpha = Mathf.Lerp(start, target, UiEase.InOutSine(elapsed / duration));
                yield return null;
            }
            fadeAlpha = target;
            fadeRoutine = null;
        }

        void OnGUI()
        {
            if (Application.isBatchMode) return;
            int prevDepth = GUI.depth;
            var prevMatrix = GUI.matrix;
            var prevColor = GUI.color;
            GUI.depth = -100; // always above menus, HUD and modals

            float scale = Mathf.Min(Screen.width / UiW, Screen.height / UiH);
            Matrix4x4 uiMatrix = Matrix4x4.TRS(new Vector3((Screen.width - UiW * scale) * 0.5f, (Screen.height - UiH * scale) * 0.5f, 0), Quaternion.identity, new Vector3(scale, scale, 1f));

            // Floating toast banner
            float age = Time.unscaledTime - toastStart;
            if (!string.IsNullOrEmpty(toastText) && age >= 0f && age < toastDuration)
            {
                GUI.matrix = uiMatrix;
                float enter = UiEase.OutBack(Mathf.Clamp01(age / 0.22f));
                float exit = Mathf.Clamp01((toastDuration - age) / 0.28f);
                float alpha = Mathf.Clamp01(age / 0.10f) * exit;
                float w = Mathf.Clamp(toastText.Length * 16f + 68f, 200f, 520f);
                float h = 42f;
                float y = 20f + (1f - enter) * -18f;
                var r = new Rect((UiW - w) * 0.5f, y, w, h);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GameUi.HudBox(r, 21f, toastColor);
                GameUi.Fill(new Rect(r.x + 14f, r.center.y - 5f, 10f, 10f), toastColor, 5f);
                GameUi.Outline(new Rect(r.x + 14f, r.center.y - 5f, 10f, 10f), GameUi.Cocoa, 1.3f, 5f);
                GameUi.Text(new Rect(r.x + 30f, r.y, r.width - 42f, r.height), toastText, 15, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GUI.color = Color.white;
            }

            // Fullscreen Storybook Async Loading Screen (or Quick Page-Turn Cream Curtain)
            if (fadeAlpha > 0.004f)
            {
                if (loadingVisible)
                {
                    GUI.matrix = uiMatrix;
                    DrawStorybookLoadingScreen(fadeAlpha);
                }
                else
                {
                    GUI.matrix = Matrix4x4.identity;
                    GameUi.Fill(new Rect(-10, -10, Screen.width + 20, Screen.height + 20), new Color(GameUi.Cream.r, GameUi.Cream.g, GameUi.Cream.b, fadeAlpha));
                }
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
            GUI.depth = prevDepth;
        }

        void DrawStorybookLoadingScreen(float alpha)
        {
            float now = Time.unscaledTime;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            // 1. Full-bleed destination course postcard panorama (bleeds seamlessly across 21:9 ultrawide!)
            GameUi.DrawBackdrop(UiW, UiH);
            if (targetScenery)
            {
                float pan = Mathf.Sin(now * 0.35f) * 20f;
                GUI.DrawTexture(new Rect(-420f + pan, -20f, UiW + 840f, UiH + 40f), targetScenery, ScaleMode.ScaleAndCrop, false);
            }
            GUI.DrawTexture(new Rect(-420f, 0f, UiW + 840f, UiH), GameUi.SoftVignette, ScaleMode.StretchToFill, true);
            GameUi.Fill(new Rect(-420f, 0f, UiW + 840f, UiH), new Color(GameUi.Cream.r, GameUi.Cream.g, GameUi.Cream.b, 0.22f * alpha));

            // 2. Natural catenary bunting swags across upper corners
            GameUi.DrawCatenaryBunting(new Vector2(-40f, 4f), new Vector2(410f, -6f), 36f, 10, 22f, now, 0.92f * alpha);
            GameUi.DrawCatenaryBunting(new Vector2(UiW - 410f, -6f), new Vector2(UiW + 40f, 4f), 36f, 10, 22f, now + 1.1f, 0.92f * alpha);

            // 3. Top-Center Hero Course Emblem (rounded-square sticker frame matching square course crests!) + Swallowtail Ribbon + Info Pill
            if (targetSymbol)
            {
                var crestR = new Rect(UiW * 0.5f - 44f, 40f, 88f, 88f);
                GameUi.DrawRotatingSunburst(crestR.center, 82f, GameUi.WithAlpha(GameUi.Sun, 0.65f * alpha), 16f);
                GameUi.Fill(new Rect(crestR.x + 2f, crestR.y + 5f, crestR.width - 4f, crestR.height - 4f), GameUi.WithAlpha(GameUi.Cocoa, 0.24f * alpha), 20f);
                GameUi.Fill(crestR, GameUi.Cream, 20f);
                GUI.DrawTexture(new Rect(crestR.x + 7f, crestR.y + 7f, crestR.width - 14f, crestR.height - 14f), targetSymbol, ScaleMode.ScaleToFit, true);
                GameUi.Outline(crestR, GameUi.Cocoa, 2.8f, 20f);
            }

            GameUi.DrawRibbon(new Rect(UiW * 0.5f - 256f, 134f, 512f, 76f), targetHeadline, 30);
            GameUi.Chip(new Rect(UiW * 0.5f - 250f, 212f, 500f, 34f), targetSubline, GameUi.Cream, GameUi.Ink, 14);

            // 4. Stitched Parchment Driving & Item Tip Card (mathematically safe inner padding!)
            var tipCard = new Rect(UiW * 0.5f - 420f, 386f, 840f, 178f);
            GameUi.CardBox(tipCard, null, 26f, null, 8f);
            var inner = GameUi.CardContentRect(tipCard, 8f);

            var tip = RaceTips[tipIndex];
            var slotR = new Rect(inner.x + 6f, inner.center.y - 50f, 100f, 100f);
            GameUi.DrawRotatingSunburst(slotR.center, 66f, GameUi.WithAlpha(GameUi.Sun, 0.55f * alpha), 18f);
            GameUi.Fill(new Rect(slotR.x + 8f, slotR.y + 8f, slotR.width - 16f, slotR.height - 16f), GameUi.Cream, 18f);
            if (targetTipIcon)
                GUI.DrawTexture(new Rect(slotR.x + 14f, slotR.y + 14f, slotR.width - 28f, slotR.height - 28f), targetTipIcon, ScaleMode.ScaleToFit, true);
            if (GameUi.SlotFrame) GUI.DrawTexture(slotR, GameUi.SlotFrame, ScaleMode.StretchToFill, true);

            float tx = slotR.xMax + 22f, tw = inner.xMax - tx - 8f;
            GameUi.Chip(new Rect(tx, inner.y + 2f, 188f, 26f), GameLoc.T("★  코스 공략 · 레이스 팁", "★  コース攻略 · レースのコツ"), GameUi.Sun, GameUi.Ink, 12);
            GameUi.Text(new Rect(tx + 198f, inner.y + 2f, tw - 198f, 26f), GameLoc.T(tip.titleKo, tip.titleJa), 17, GameUi.Ink, true);
            GameUi.BodyText(new Rect(tx, inner.y + 38f, tw, 26f), targetCourseTip, 15, GameUi.Ink, true);
            GameUi.Fill(new Rect(tx, inner.y + 70f, tw, 1.5f), GameUi.WithAlpha(GameUi.Cocoa, 0.22f));
            GameUi.WrappedText(new Rect(tx, inner.y + 78f, tw, 48f), GameLoc.T(tip.bodyKo, tip.bodyJa), 14, GameUi.Muted, true);

            // 5. Animated Bottom Track Progress Bar with Bouncing Character Portrait Medallion!
            float prog = previewLoading ? Mathf.Clamp01(0.68f + Mathf.Sin(now * 1.4f) * 0.08f) : Mathf.Clamp01(loadProgress);
            var barOuter = new Rect(UiW * 0.5f - 420f, 610f, 840f, 26f);

            // Checkered finish flag at the right end of the track!
            if (GameUi.FlagCheckered)
                GameUi.DrawRotated(GameUi.FlagCheckered, new Rect(barOuter.xMax - 12f, barOuter.y - 34f, 52f, 52f), Mathf.Sin(now * 4f) * 6f);

            GameUi.Fill(new Rect(barOuter.x + 2f, barOuter.y + 4f, barOuter.width - 4f, barOuter.height), GameUi.WithAlpha(GameUi.Cocoa, 0.26f * alpha), 13f);
            GameUi.Fill(barOuter, GameUi.Cream, 13f);
            float fillW = Mathf.Max(26f, barOuter.width * prog);
            Color barFill = Color.Lerp(GameUi.Sun, GameUi.Mint, prog);
            GameUi.Fill(new Rect(barOuter.x + 2f, barOuter.y + 2f, fillW - 4f, barOuter.height - 4f), barFill, 11f);
            GameUi.Fill(new Rect(barOuter.x + 8f, barOuter.y + 5f, Mathf.Max(0f, fillW - 16f), 6f), new Color(1f, 1f, 1f, 0.52f * alpha), 3f);
            for (int t = 1; t < 5; t++)
                GameUi.Fill(new Rect(barOuter.x + barOuter.width * (t * 0.2f), barOuter.y + 4f, 1.5f, barOuter.height - 8f), GameUi.WithAlpha(GameUi.Cocoa, 0.25f * alpha));
            GameUi.Outline(barOuter, GameUi.Cocoa, 2.4f, 13f);

            // Bouncing Player Character Portrait racing right along the progress tip with pastel dust puffs!
            float tipX = barOuter.x + fillW;
            float hop = Mathf.Abs(Mathf.Sin(now * 9.5f)) * 6f;
            for (int d = 0; d < 3; d++)
            {
                float du = Mathf.Repeat(now * 2.2f + d * 0.33f, 1f);
                float dx = tipX - 24f - du * 44f;
                float dy = barOuter.center.y - 4f - Mathf.Sin(du * Mathf.PI) * 10f;
                float ds = Mathf.Lerp(10f, 4f, du);
                GameUi.Fill(new Rect(dx - ds * 0.5f, dy - ds * 0.5f, ds, ds), GameUi.WithAlpha(GameUi.Cream, (1f - du) * 0.85f * alpha), ds * 0.5f);
            }
            var riderR = new Rect(tipX - 26f, barOuter.y - 32f - hop, 52f, 52f);
            GameUi.DrawDriverPortrait(riderR, GameSession.Driver, GameUi.SunDeep, true);

            // Animated status label + percentage readout underneath
            string dots = new string('.', 1 + (Mathf.FloorToInt(now * 3f) % 3));
            string modeTxt = targetCourse != null ? GameLoc.T($"{targetCourse.DisplayName} 코스 준비 중{dots}", $"{targetCourse.DisplayName} コース準備中{dots}") : GameLoc.T($"메뉴 준비 중{dots}", $"メニュー準備中{dots}");
            GameUi.OutlinedText(new Rect(barOuter.x, barOuter.yMax + 8f, 660f, 26f), modeTxt, 16, GameUi.Cream, GameUi.Cocoa, TextAnchor.MiddleLeft, 2.0f);
            GameUi.OutlinedText(new Rect(barOuter.xMax - 120f, barOuter.yMax + 8f, 120f, 26f), $"{Mathf.RoundToInt(prog * 100)}%", 18, GameUi.Sun, GameUi.Cocoa, TextAnchor.MiddleRight, 2.2f);
            GUI.color = Color.white;
        }
    }
}
