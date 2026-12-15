using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using KartUnity.Audio;
using KartUnity.Courses;
using KartUnity.Garage;
using KartUnity.Online;

namespace KartUnity.Game
{
    // Studio-Grade Pastel Watercolor Front-End Shell (3-Tier Console Architecture):
    //  1) Full-Bleed Living Title Diorama: Catenary curved pastel bunting, Nano Banana title logo emblem,
    //     Christmas illustration cast (no 3D parade meshes), circular toy utility icons, and pulsing butter-gold jelly CTA.
    //  2) Console-Style Mode Select Hub: Sunlit crossfading course world + 3 Monumental Pastel Mode Bento Cards
    //     (싱글 레이스 / 로컬 멀티 / 온라인 멀티) + 3 aligned Secondary Dock Cards (★ 종합 도감 / 조작법 / 사운드·설정)
    //     + live Player Loadout & Record Pill, with full Mouse, Keyboard & Gamepad navigation.
    //  3) Full-Bleed Living 3D Garage & 2-Step Course Atlas: Open sunlit course world across the entire screen,
    //     interactive 3D turntable & click-to-greet pilot, floating hand-painted stitched parchment drawer with 2 tabs.
    //  4) 4-Tab Interactive Storybook Encyclopedia (종합 도감): 아이템 (7) · 캐릭터 (4) · 탈것 (8) · 코스 맵 (11),
    //     featuring live stat comparison, voice playback, waiting-room 6-key emotes, personal bests & direct equip/launch!
    public class MainMenu : MonoBehaviour
    {
        public GarageCatalog catalog;
        public Texture2D[] driverIcons = new Texture2D[KartRoster.DriverNames.Length];
        public Texture2D[] vehicleIcons = new Texture2D[KartRoster.VehicleNames.Length];
        public Texture2D[] coursePreviews;

        const float W = 1280f, H = 720f;

        enum ShellState { Title, Hub, Garage }
        ShellState shellState;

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

        // Title & Hub scenery crossfade & floating motes
        float titleEnteredAt, hubEnteredAt;
        int hubFocus; // 0=싱글, 1=로컬 멀티, 2=온라인, 3=종합 도감, 4=조작법, 5=사운드·설정
        float hubStickX, hubStickY;   // previous gamepad stick axes, for edge-triggered menu moves
        bool hubStickHold, hubModalWasOpen;   // after a modal closes, ignore stick edges until the stick recenters
        bool menuWasFocused = true, refocusedThisFrame;
        readonly bool[] padKeyLatch = new bool[16];   // pad buttons held across a focus loss, suppressed until released (see PrimePadKeysOnFocusReturn)
        int titleSceneIdx, titlePrevIdx = -1;
        float titleSceneTimer;
        Texture2D titleBgCur, titleBgPrev;
        Texture2D titleXmas;
        bool titleXmasAttempted;
        Texture2D titleXmasFull;
        bool titleXmasFullAttempted;
        readonly float[] moteSeed = new float[24];

        // Garage tabs, modals, Encyclopedia 4-tab state, hover comparison & cached course thumbnails
        int garageTab; // 0 = 카트 꾸미기, 1 = 코스 · 규칙
        bool showControls, showSound, showItemGuide;
        int guideTab; // 0 = 아이템, 1 = 캐릭터, 2 = 탈것, 3 = 코스 맵
        int guideDriver, guideVehicle, guideCourse;
        int activeEmoteIdx = -1;
        int guideEmote;   // keyboard-selected emote preview in the encyclopedia driver tab
        float activeEmoteAt = -99f;
        string toastText;
        float toastUntil = -99f;
        int hoverDriver = -1, hoverVehicle = -1;
        readonly Texture2D[] symbols = new Texture2D[CourseCatalog.Courses.Length];
        readonly Texture2D[] sceneries = new Texture2D[CourseCatalog.Courses.Length];
        readonly float[] shownBars = new float[5];
        readonly float[] paradeClickHopAt = { -99f, -99f, -99f, -99f };
        float driverPopAt = -99f, vehiclePopAt = -99f, coursePopAt = -99f;
        Texture2D shadow, backdrop;
        string backdropId;
        TracksideCrew guest;

        static string ModeName(int i) => i == 0 ? GameLoc.T("싱글", "シングル") : i == 1 ? GameLoc.T("로컬 멀티", "ローカルマルチ") : GameLoc.T("온라인", "オンライン");
        static readonly GameMode[] TabModes = { GameMode.Solo, GameMode.Local, GameMode.Online };
        static readonly string[] DriverShortTraitsKo = { "균형형", "속도+", "최고속", "고가속", "파워+" };
        static readonly string[] DriverShortTraitsJa = { "バランス型", "速度+", "最高速", "高加速", "パワー+" };
        static string[] DriverShortTraits => GameLoc.IsJa ? DriverShortTraitsJa : DriverShortTraitsKo;
        static readonly string[] DriverRecommendedVehiclesKo = { "기본 카트 · 베리 멜로", "시트러스 코멧 · 기본 카트", "달빛 글라이더 · 볼트 핀", "허니 번 · 푸딩 왜건", "캐럿 픽업 · 푸딩 왜건" };
        static readonly string[] DriverRecommendedVehiclesJa = { "ベーシックカート · ベリーメロウ", "シトラスコメット · ベーシックカート", "ムーンライトグライダー · ボルトフィン", "ハニーバン · プリンワゴン", "キャロットピックアップ · プリンワゴン" };
        static string[] DriverRecommendedVehicles => GameLoc.IsJa ? DriverRecommendedVehiclesJa : DriverRecommendedVehiclesKo;
        static readonly string[] DriverBiosKo =
        {
            "부드럽고 안정적인 주행 감각을 지닌 밸런스 드라이버예요.\n처음 달리는 코스에서도 실수가 적고, 어떤 탈것과도 잘 어울려요.",
            "균형 잡힌 조향 감각에 더 빠른 최고 속도를 더한 올라운더예요.\n직선 추월과 안정적인 코너링을 동시에 노리는 분께 추천해요.",
            "폭발적인 최고 속도와 과감한 주행이 매력적인 스피드형이에요.\n드리프트 제어가 까다로운 대신 숙달하면 최속 기록을 낼 수 있어요.",
            "압도적인 가속력과 예리한 코너링을 자랑하는 테크니션이에요.\n아이템에 맞아도 빠르게 회복하고 급커브 코스에서 특히 강해요.",
            "든든한 무게감과 최상급 드리프트 그립을 갖춘 파워형 드라이버예요.\n몸싸움에 강하고 거친 코너에서도 흔들림 없이 안정적으로 달려요.",
        };
        static readonly string[] DriverBiosJa =
        {
            "滑らかで安定した走りを持つバランスドライバーです。\n初めてのコースでもミスが少なく、どのマシンとも相性抜群です。",
            "バランスの取れたハンドリングに高い最高速を備えたオールラウンダーです。\n直線での追い抜きと安定したコーナリングを両立したい方におすすめです。",
            "爆発的な最高速とアグレッシブな走りが魅力のスピードタイプです。\nドリフト制御はシビアですが、極めれば最速タイムを狙えます。",
            "圧倒的な加速力と鋭いコーナリングを誇るテクニシャンです。\nアイテムを受けても素早く復帰でき、急カーブのコースで特に強いです。",
            "頼もしい重さとトップクラスのドリフトグリップを備えたパワータイプです。\nぶつかり合いに強く、荒れたコーナーでも安定して走れます。",
        };
        static string[] DriverBios => GameLoc.IsJa ? DriverBiosJa : DriverBiosKo;
        static readonly string[] VehicleTagsKo = { "색상 8종", "최고속+", "가속 · 그립", "예리한 조향", "초반 가속+", "충돌 강함", "최고속 특화", "안정 드리프트", "호버 주행" };
        static readonly string[] VehicleTagsJa = { "カラー8種", "最高速+", "加速 · グリップ", "鋭い操舵", "初速+", "接触に強い", "最高速特化", "安定ドリフト", "ホバー走行" };
        static string[] VehicleTags => GameLoc.IsJa ? VehicleTagsJa : VehicleTagsKo;
        static readonly string[] VehicleBiosKo =
        {
            "군더더기 없이 균형 잡힌 스탠다드 카트예요.\n8가지 파스텔 차체 색상을 자유롭게 칠해 나만의 카트로 꾸며요.",
            "유선형 노즈로 바람을 가르는 고속 카트예요.\n초반 가속은 살짝 느긋하지만 긴 직선 주로에서 시원하게 뻗어요.",
            "탄력 있는 가속과 안정적인 드리프트 그립이 조화로운 카트예요.\n코너 탈출이 매끄러워 누구나 편안하게 다룰 수 있어요.",
            "날렵하게 코너 안쪽을 파고드는 경량 스포츠 바이크예요.\n몸싸움에는 주의해야 하지만 민첩한 핸들링이 일품이에요.",
            "귀여운 외형에 놀라운 초반 가속력을 숨긴 초경량 스쿠터예요.\n정지나 감속 후에도 순식간에 최고 속도로 복귀해요.",
            "묵직한 차체로 카트 충돌에서 밀리지 않는 튼튼한 픽업트럭이에요.\n드리프트 그립이 높아 거친 구간에서도 든든하게 달려요.",
            "모든 탈것 중 가장 높은 최고 속도를 자랑하는 롱노즈 카트예요.\n직선 주로와 활공 구간이 긴 코스에서 진가를 발휘해요.",
            "포근한 주행감과 묵직한 안정감, 부드러운 드리프트 그립을\n고루 갖춘 왜건이에요. 기복 없는 안정 주행에 딱 맞아요.",
            "별빛을 흩뿌리며 지면 위를 미끄러지듯 떠다니는 신비로운 호버 UFO예요.\n빠른 가속과 경쾌한 코너링으로 어떤 코스든 화려하게 누벼요.",
        };
        static readonly string[] VehicleBiosJa =
        {
            "無駄のないバランスの取れたスタンダードカートです。\n8種類のパステルカラーで自由にペイントできます。",
            "流線型のノーズで風を切る高速カートです。\n初速はやや穏やかですが、長い直線で爽快に伸びます。",
            "弾むような加速と安定したドリフトグリップが調和したカートです。\nコーナー脱出が滑らかで誰でも扱いやすいです。",
            "鋭くインコースを攻める軽量スポーツバイクです。\n接触には注意が必要ですが、軽快なハンドリングが魅力です。",
            "可愛い見た目と驚きの初速を秘めた超軽量スクーターです。\n減速後でも一瞬で最高速まで復帰します。",
            "重厚なボディで接触に負けないタフなピックアップトラックです。\nドリフトグリップが高く、悪路でも力強く走れます。",
            "全マシン中トップの最高速を誇るロングノーズカートです。\n直線や滑空区間が長いコースで真価を発揮します。",
            "心地よい乗り心地と安定感、滑らかなドリフトグリップを\n兼ね備えたワゴンです。安定した走りにぴったりです。",
            "星屑をまきながら滑るように浮かぶ不思議なホバーUFOです。\n素早い加速と軽快なコーナリングでどんなコースも華麗に駆け抜けます。",
        };
        static string[] VehicleBios => GameLoc.IsJa ? VehicleBiosJa : VehicleBiosKo;
        static readonly string[] EmoteVoiceTags = { "idle", "win", "hit", "lose", "start", "item" };
        static string CpuName(int i) => i == 0 ? GameLoc.T("쉬움", "かんたん") : i == 1 ? GameLoc.T("보통", "ふつう") : GameLoc.T("어려움", "むずかしい");
        static readonly string[] DirectFlags = { "-kart-solo", "-kart-local", "-kart-lan-host", "-kart-lan-join", "-kart-relay-host", "-kart-relay-join", "-kart-online-menu" };

        bool ModalOpen => showControls || showSound || showItemGuide;
        static int Tab(GameMode m) => m == GameMode.Local ? 1 : m == GameMode.Online ? 2 : 0;
        static string ModeTitle(GameMode m) => m == GameMode.TimeAttack ? GameLoc.T("타임 어택", "タイムアタック") : m == GameMode.Solo ? GameLoc.T("싱글 · CPU 3대", "シングル · CPU 3台") : ModeName(Tab(m));

        static string ShortCourseName(string id) => id switch
        {
            "course01" => GameLoc.T("초원 서킷", "草原サーキット"),
            "course02" => GameLoc.T("호숫가", "湖畔"),
            "course03" => GameLoc.T("숲속 보물", "森の宝"),
            "course04" => GameLoc.T("개울 마을", "小川の村"),
            "course05" => GameLoc.T("지하 감옥", "地下牢"),
            "course06" => GameLoc.T("책장터", "本市場"),
            "course07" => GameLoc.T("노을 라이브", "夕焼けライブ"),
            "course08" => GameLoc.T("하늘정원", "空中庭園"),
            "course09" => GameLoc.T("초원 언덕", "草原の丘"),
            "course10" => GameLoc.T("깊은 숲", "深い森"),
            "course11" => GameLoc.T("인어섬", "人魚島"),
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

        static string CourseFeatureNote(string course) => course switch
        {
            "course01" => GameLoc.T("넓은 초원 커브와 완만한 시야로 기본 드리프트와\n아이템 감각을 익히기 좋은 입문 서킷이에요.", "広い草原のカーブと見通しの良さで、基本のドリフトと\nアイテム感覚を覚えるのにぴったりな入門サーキットです。"),
            "course02" => GameLoc.T("잔잔한 호수 부두와 수중 구간이 이어지는 코스예요.\n물속 가속 물살 라인을 타면 크게 앞서갈 수 있어요.", "穏やかな湖の桟橋と水中区間が続くコースです。\n水中の加速水流ラインに乗れば大きくリードできます。"),
            "course03" => GameLoc.T("단풍잎이 흩날리는 숲속 보물찾기 코스예요.\n연속 드리프트로 황금 열쇠를 모아 보상을 노려 보세요.", "紅葉が舞う森の宝探しコースです。\n連続ドリフトで黄金の鍵を集めて報酬を狙いましょう。"),
            "course04" => GameLoc.T("개울 잠수와 점프대 착지가 리드미컬하게 이어져요.\n비눗방울 보호막을 챙기면 혼전에서도 안전해요.", "小川ダイブとジャンプ台着地がリズミカルに続きます。\nシャボン玉バリアを取れば混戦でも安心です。"),
            "course05" => GameLoc.T("수정 폭포와 굴러오는 바위를 피하며 달리는 지하 코스예요.\n바위 옆 스침 가속을 노리면 역전 기회가 열려요.", "水晶の滝と転がる岩を避けながら走る地下コースです。\n岩のそばをかすめる加速を狙えば逆転のチャンスが広がります。"),
            "course06" => GameLoc.T("거대한 책장 터널과 공중 활공 루트가 갈라지는 코스예요.\n순위에 따라 활공과 아이템 루트를 전략적으로 고르세요.", "巨大な本棚トンネルと空中滑空ルートが分かれるコースです。\n順位に応じて滑空とアイテムルートを戦略的に選びましょう。"),
            "course07" => GameLoc.T("노을빛 야외 무대와 건반 주로가 어우러진 리듬 코스예요.\n건반 타이밍에 맞춘 드리프트가 랩 단축의 핵심이에요.", "夕焼けの野外ステージと鍵盤コースが融合したリズムコースです。\n鍵盤のタイミングに合わせたドリフトがタイム短縮の鍵です。"),
            "course08" => GameLoc.T("구름 위를 달리는 개방형 하늘정원 코스예요.\n활공 중 두 개의 별 고리를 연속 통과하면 크게 가속해요.", "雲の上を走る開放的な空中庭園コースです。\n滑空中に2つの星リングを連続でくぐると大きく加速します。"),
            "course09" => GameLoc.T("탁 트인 노을 언덕과 바람개비 갈림길이 매력적인 코스예요.\n가속 데크와 아이템 라인을 상황에 맞게 선택해 보세요.", "見晴らしの良い夕暮れの丘と風車の分岐路が魅力のコースです。\n加速デッキとアイテムラインを状況に合わせて選びましょう。"),
            "course10" => GameLoc.T("신비로운 야광 버섯과 3단 낙하 구간이 있는 상급 코스예요.\n착지 직전 드리프트 진입이 최고 기록의 열쇠예요.", "神秘的な夜光キノコと3段落下区間がある上級コースです。\n着地直前のドリフト入力がベスト記録の鍵です。"),
            "course11" => GameLoc.T("산호 바다 잠수와 절벽 활공이 한 바퀴에 담긴 코스예요.\n바닷속 진주와 하늘 조개 고리를 모두 이어 보세요.", "サンゴの海ダイブと崖グライドが1周に詰まったコースです。\n海中の真珠と空の貝リングをすべて繋げてみましょう。"),
            _ => ""
        };

        static string WeightClassLabel(float weight) => weight >= 1.18f ? GameLoc.T("중량급", "重量級") : weight <= 0.84f ? GameLoc.T("경량급", "軽量級") : GameLoc.T("표준급", "標準級");

        void ShowToast(string msg)
        {
            toastText = msg;
            toastUntil = Time.unscaledTime + 1.85f;
        }

        void SyncGuideSelection()
        {
            guideDriver = Mathf.Clamp(GameSession.Driver, 0, KartRoster.DriverNames.Length - 1);
            guideVehicle = Mathf.Clamp(GameSession.Vehicle, 0, KartRoster.VehicleNames.Length - 1);
            int ci = System.Array.FindIndex(CourseCatalog.Courses, c => c.id == GameSession.Course);
            guideCourse = ci >= 0 ? ci : 0;
        }

        void OpenEncyclopedia(int tab)
        {
            guideTab = Mathf.Clamp(tab, 0, 3);
            SyncGuideSelection();
            showItemGuide = true;
            showControls = false;
            showSound = false;
            KartAudio.PlayUiClick();
        }

        int CountClearedCourses()
        {
            int count = 0;
            var courses = CourseCatalog.Courses;
            for (int i = 0; i < courses.Length; i++)
                if (GameSession.BestLap(courses[i].id) > 0f) count++;
            return count;
        }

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
            bool forceHub = System.Array.IndexOf(args, "-kart-hub") >= 0;
            bool forceGuide = System.Array.IndexOf(args, "-kart-itemguide") >= 0;
            bool forceGuideDrivers = System.Array.IndexOf(args, "-kart-guide-drivers") >= 0;
            bool forceGuideVehicles = System.Array.IndexOf(args, "-kart-guide-vehicles") >= 0;
            bool forceGuideCourses = System.Array.IndexOf(args, "-kart-guide-courses") >= 0;
            bool forceControls = System.Array.IndexOf(args, "-kart-controls") >= 0;
            bool forceSound = System.Array.IndexOf(args, "-kart-sound") >= 0;

            bool anyGuide = forceGuide || forceGuideDrivers || forceGuideVehicles || forceGuideCourses;
            if (forceTitle) shellState = ShellState.Title;
            else if (forceMenu || forceCourses) shellState = ShellState.Garage;
            else if (forceHub || anyGuide || forceControls || forceSound || GameSession.TitleDismissed) shellState = ShellState.Hub;
            else shellState = ShellState.Title;

            if (forceCourses)
            {
                garageTab = 1;
                int index = System.Array.IndexOf(args, "-kart-course");
                if (index >= 0 && index + 1 < args.Length && CourseCatalog.Find(args[index+1]) != null)
                    GameSession.Course = args[index+1];
            }
            if (anyGuide)
            {
                showItemGuide = true;
                guideTab = forceGuideCourses ? 3 : forceGuideVehicles ? 2 : forceGuideDrivers ? 1 : 0;
            }
            if (forceControls) showControls = true;
            if (forceSound) showSound = true;

            hubFocus = Tab(GameSession.Mode);
            // Awake can land directly on the hub (returning player, -kart-hub/guide flags):
            // same held-tilt guard as EnterHub/ReturnToHub, so a stick held tilted through
            // the scene load cannot jump hub focus on the first hub frame.
            if (shellState == ShellState.Hub) { PrimeHubStick(); hubStickHold = true; }
            titleEnteredAt = hubEnteredAt = Time.unscaledTime;
            SyncGuideSelection();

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

            // Title parade meshes are no longer built or drawn (user correction 2026-12-15):
            // the Christmas illustration is the title background now. BuildTitleParade() is kept
            // unused; the garage preview rig (Spawn/stage/studio) is unaffected.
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
                if (i == 0)
                {
                    // D1-VARIANT hero: lead kart close-up in the lower-left foreground,
                    // ~2.3x scale (plus camera proximity) with a -14deg diagonal drift lean.
                    rig.transform.localScale = Vector3.one * 2.3f;
                    rig.transform.localPosition = new Vector3(-2.85f, -0.60f, 1.25f);
                    rig.transform.localRotation = Quaternion.Euler(0f, 36f, -14f);
                }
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
            int driverCount = KartRoster.DriverNames.Length;
            int nextDriver = ((driver % driverCount) + driverCount) % driverCount;
            int vehicleCount = KartRoster.VehicleNames.Length;
            int nextVehicle = ((vehicle % vehicleCount) + vehicleCount) % vehicleCount;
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

        void EnterHub()
        {
            if (shellState == ShellState.Hub || GameTransition.Busy) return;
            GameSession.TitleDismissed = true;
            KartAudio.PlayUiStart();
            KartAudio.PlayDriverVoice(GameSession.Driver, "start", 1, 0.2f);
            GameTransition.QuickFade(() =>
            {
                shellState = ShellState.Hub;
                hubEnteredAt = Time.unscaledTime;
                hubFocus = Tab(GameSession.Mode);
                showSound = showControls = showItemGuide = false;
                // Entering from the title with the stick held tilted must not jump hub
                // focus on the first hub frame (the modal-close path already primes).
                PrimeHubStick();
                hubStickHold = true;
                hubModalWasOpen = false;
            });
        }

        void EnterGarageWithMode(GameMode mode, int targetGarageTab = 0)
        {
            if (GameTransition.Busy) return;
            GameSession.Mode = mode;
            GameSession.TitleDismissed = true;
            GameSession.Save();
            KartAudio.PlayUiStart();
            GameTransition.QuickFade(() =>
            {
                shellState = ShellState.Garage;
                garageTab = targetGarageTab;
                showSound = showControls = showItemGuide = false;
                TriggerPreviewEmote();
            });
        }

        void ReturnToHub()
        {
            if (shellState == ShellState.Hub || GameTransition.Busy) return;
            KartAudio.PlayUiBack();
            GameTransition.QuickFade(() =>
            {
                shellState = ShellState.Hub;
                hubEnteredAt = Time.unscaledTime;
                hubFocus = Tab(GameSession.Mode);
                showSound = showControls = showItemGuide = false;
                // Same held-tilt guard as EnterHub: returning from the garage with the
                // stick tilted must not jump hub focus on the first hub frame.
                PrimeHubStick();
                hubStickHold = true;
                hubModalWasOpen = false;
            });
        }

        void ReturnToTitle()
        {
            if (shellState == ShellState.Title || GameTransition.Busy) return;
            KartAudio.PlayUiBack();
            GameTransition.QuickFade(() =>
            {
                shellState = ShellState.Title;
                titleEnteredAt = Time.unscaledTime;
                showSound = showControls = showItemGuide = false;
            });
        }

        void Update()
        {
            PrimePadKeysOnFocusReturn();
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (titleCam) titleCam.enabled = shellState == ShellState.Title;
            if (studio) studio.enabled = shellState == ShellState.Garage;

            if (shellState == ShellState.Title) { UpdateTitle(udt); return; }
            if (shellState == ShellState.Hub) { UpdateHub(udt); return; }
            UpdateGarage(udt);
        }

        bool HandleCommonModalKeys()
        {
            if (Input.GetKeyDown(KeyCode.M)) { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); return true; }
            // Modal open keys on both devices, so the title/hub/garage icons and the
            // inter-modal buttons (encyclopedia <-> controls) work without a mouse:
            // F1/JB8(Back) controls, F2/JB9(Start) encyclopedia, F3/JB10(L3) sound.
            // JB9 keeps its forest-mist meaning where that toggle lives (the encyclopedia
            // course10 tab and the garage course tab on course10), so it is no modal key there.
            bool mistPadContext = (showItemGuide && guideTab == 3 && guideCourse >= 0 && guideCourse < CourseCatalog.Courses.Length && CourseCatalog.Courses[guideCourse].id == "course10")
                || (shellState == ShellState.Garage && garageTab == 1 && GameSession.Course == "course10" && !ModalOpen);
            bool encyclopediaKey = Input.GetKeyDown(KeyCode.F2) || (PadKeyDown(KeyCode.JoystickButton9) && !mistPadContext);
            if (Input.GetKeyDown(KeyCode.F1) || PadKeyDown(KeyCode.JoystickButton8)) { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); return true; }
            if (encyclopediaKey)
            {
                if (showItemGuide) { showItemGuide = false; KartAudio.PlayUiBack(); }
                else OpenEncyclopedia(guideTab);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F3) || PadKeyDown(KeyCode.JoystickButton10)) { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); return true; }
            if (showItemGuide)
            {
                if (Input.GetKeyDown(KeyCode.Q) || PadKeyDown(KeyCode.JoystickButton4)) { guideTab = (guideTab + 3) % 4; KartAudio.PlayUiClick(); return true; }
                if (Input.GetKeyDown(KeyCode.E) || PadKeyDown(KeyCode.JoystickButton5)) { guideTab = (guideTab + 1) % 4; KartAudio.PlayUiClick(); return true; }
                int step = (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || PadKeyDown(KeyCode.JoystickButton14) ? 1 : 0)
                         - (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || PadKeyDown(KeyCode.JoystickButton13) ? 1 : 0);
                if (step != 0)
                {
                    if (guideTab == 1) { int dc = KartRoster.DriverNames.Length; guideDriver = (guideDriver + step + dc) % dc; KartAudio.PlayUiSelect(); KartAudio.PlayDriverVoice(guideDriver, "idle", 1, 0.35f); }
                    else if (guideTab == 2) { guideVehicle = (guideVehicle + step + KartRoster.VehicleNames.Length) % KartRoster.VehicleNames.Length; KartAudio.PlayUiSelect(); }
                    else if (guideTab == 3) { guideCourse = (guideCourse + step + CourseCatalog.Courses.Length) % CourseCatalog.Courses.Length; KartAudio.PlayUiSelect(); }
                    return true;
                }
                // Forest mist (course10 only, drawn on the course dossier): F or pad Start toggles it.
                if (guideTab == 3 && guideCourse >= 0 && guideCourse < CourseCatalog.Courses.Length && CourseCatalog.Courses[guideCourse].id == "course10"
                    && (Input.GetKeyDown(KeyCode.F) || PadKeyDown(KeyCode.JoystickButton9)))
                { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); return true; }
                // Keyboard/gamepad actions for the mouse-only buttons: Enter/JB0 runs the primary
                // button (equip / go to garage / run now), Space/JB3 the secondary (emote voice preview,
                // paint cycle, select course), up/down picks the emote to preview, V/JB2 the win voice.
                bool primary = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || PadKeyDown(KeyCode.JoystickButton0);
                bool secondary = Input.GetKeyDown(KeyCode.Space) || PadKeyDown(KeyCode.JoystickButton3);
                if (guideTab == 1 && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || PadKeyDown(KeyCode.JoystickButton11) || PadKeyDown(KeyCode.JoystickButton12)))
                {
                    int es = Input.GetKeyDown(KeyCode.UpArrow) || PadKeyDown(KeyCode.JoystickButton11) ? -1 : 1;
                    guideEmote = (guideEmote + es + LobbyEmotes.Keys) % LobbyEmotes.Keys;
                    KartAudio.PlayUiSelect();
                    return true;
                }
                if (primary)
                {
                    if (guideTab == 1)
                    {
                        int d = Mathf.Clamp(guideDriver, 0, KartRoster.DriverNames.Length - 1);
                        if (GameSession.Driver == d) EnterGarageWithMode(GameSession.Mode, 0);
                        else { Choose(d, GameSession.Vehicle); ShowToast(GameLoc.T($"★  {KartRoster.DriverNames[d]} 선택 완료!", $"★  {KartRoster.DriverNames[d]} を選択しました！")); }
                    }
                    else if (guideTab == 2)
                    {
                        int v = Mathf.Clamp(guideVehicle, 0, KartRoster.VehicleNames.Length - 1);
                        if (GameSession.Vehicle == v) EnterGarageWithMode(GameSession.Mode, 0);
                        else { Choose(GameSession.Driver, v); ShowToast(GameLoc.T($"★  {KartRoster.VehicleNames[v]} 장착 완료!", $"★  {KartRoster.VehicleNames[v]} を装備しました！")); }
                    }
                    else if (guideTab == 3)
                    {
                        var course = CourseCatalog.Courses[Mathf.Clamp(guideCourse, 0, CourseCatalog.Courses.Length - 1)];
                        GameSession.Course = course.id; GameSession.Save(); StartRace();
                    }
                    return true;
                }
                if (guideTab == 1 && (Input.GetKeyDown(KeyCode.V) || PadKeyDown(KeyCode.JoystickButton2)))
                {
                    int d = Mathf.Clamp(guideDriver, 0, KartRoster.DriverNames.Length - 1);
                    KartAudio.PlayDriverVoice(d, "win", 1, 0.2f); KartAudio.PlayUiClick();
                    return true;
                }
                if (secondary)
                {
                    if (guideTab == 1)
                    {
                        int d = Mathf.Clamp(guideDriver, 0, KartRoster.DriverNames.Length - 1);
                        guideEmote = Mathf.Clamp(guideEmote, 0, LobbyEmotes.Keys - 1);
                        activeEmoteIdx = guideEmote; activeEmoteAt = Time.unscaledTime;
                        KartAudio.PlayUiClick();
                        KartAudio.PlayDriverVoice(d, EmoteVoiceTags[guideEmote % EmoteVoiceTags.Length], 1, 0.25f);
                    }
                    else if (guideTab == 2)
                    {
                        int v = Mathf.Clamp(guideVehicle, 0, KartRoster.VehicleNames.Length - 1);
                        if (v == 0)
                        {
                            var presets = KartRoster.PaintPresets;
                            int cur = 0;
                            for (int i = 0; i < presets.Length; i++)
                                if (presets[i].r == GameSession.Paint.r && presets[i].g == GameSession.Paint.g && presets[i].b == GameSession.Paint.b) { cur = i; break; }
                            var c = presets[(cur + 1) % presets.Length];
                            GameSession.Paint = c; GameSession.Save();
                            if (preview) preview.SetBodyColor(c);
                            KartAudio.PlayUiClick();
                        }
                    }
                    else if (guideTab == 3)
                    {
                        var course = CourseCatalog.Courses[Mathf.Clamp(guideCourse, 0, CourseCatalog.Courses.Length - 1)];
                        GameSession.Course = course.id; coursePopAt = Time.unscaledTime; GameSession.Save();
                        KartAudio.PlayUiSelect();
                        ShowToast(GameLoc.T($"★  {course.DisplayName} 코스 선택 완료!", $"★  {course.DisplayName} を選択しました！"));
                    }
                    return true;
                }
            }
            if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1))
            {
                if (showSound) { showSound = false; KartAudio.PlayUiBack(); return true; }
                if (showControls) { showControls = false; KartAudio.PlayUiBack(); return true; }
                if (showItemGuide) { showItemGuide = false; KartAudio.PlayUiBack(); return true; }
            }
            return false;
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
                        float clickAge = t - paradeClickHopAt[i];
                        if (clickAge >= 0f && clickAge < 0.52f)
                        {
                            float cu = clickAge / 0.52f;
                            extraY = Mathf.Max(extraY, 0.36f * 4f * cu * (1f - cu));
                        }
                        rig.pilot.transform.localPosition = paradePilotRest[i] + Vector3.up * extraY;
                    }
                    rig.Tick(2.5f, Mathf.Sin(t * 0.85f + i * 1.1f) * 0.42f, dt);
                }
            }

            if (HandleCommonModalKeys()) return;
            if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1)) { Application.Quit(); return; }
            if (!ModalOpen && Time.unscaledTime - titleEnteredAt > 0.35f)
            {
                bool anyConfirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                    || Input.GetKeyDown(KeyCode.Space) || PadKeyDown(KeyCode.JoystickButton0) || PadKeyDown(KeyCode.JoystickButton7);
                // The hint promises any key OR click: a click advances too, except on the
                // title screen's own buttons (course pill, tray icons, start CTA), which keep theirs.
                bool clickAdvance = Input.GetMouseButtonDown(0) && TitleClickAdvance();
                if (anyConfirm || clickAdvance || (!refocusedThisFrame && Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2)))
                    EnterHub();
            }
        }

        // True when this frame's left click landed outside every clickable rect on the title
        // screen (mouse position converted into the 1280x720 GUI space the buttons are drawn in).
        bool TitleClickAdvance()
        {
            float scale = Mathf.Min(Screen.width / W, Screen.height / H);
            if (scale <= 0f) return false;
            float gx = (Input.mousePosition.x - (Screen.width - W * scale) * .5f) / scale;
            float gy = H - (Input.mousePosition.y - (Screen.height - H * scale) * .5f) / scale;
            var p = new Vector2(gx, gy);
            Rect[] ownButtons =
            {
                new Rect(22, 42, 248, 42),
                new Rect(W - 282, 34, 52, 52), new Rect(W - 214, 34, 52, 52),
                new Rect(W - 146, 34, 52, 52), new Rect(W - 78, 34, 52, 52),
                new Rect(W * .5f - 180, H - 119, 360, 72)   // real CTA bounds (pulse-scaled 336x68 at H-118): y 601-673, so the band above it still advances
            };
            foreach (var r in ownButtons) if (r.Contains(p)) return false;
            return true;
        }

        void PrimeHubStick()
        {
            hubStickX = Input.GetAxisRaw("Horizontal");
            hubStickY = Input.GetAxisRaw("Vertical");
        }

        // Focus return: a pad button held through the unfocused spell reads as a fresh press on
        // the first focused frame (driving already primes this in KartGamepad). Latch every pad
        // button held right now and re-prime the hub stick, so held-through-focus-loss input
        // cannot quit from the title, jump hub focus, or fire a garage/modal key on return.
        void PrimePadKeysOnFocusReturn()
        {
            refocusedThisFrame = false;
            if (!Application.isFocused && !Application.isBatchMode) { menuWasFocused = false; return; }
            if (menuWasFocused) return;
            menuWasFocused = true;
            refocusedThisFrame = true;
            PrimeHubStick();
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

        void UpdateHub(float dt)
        {
            titleSceneTimer += dt;
            if (titleSceneTimer >= 7.5f) LoadTitleBackdrop(titleSceneIdx + 1);

            if (HandleCommonModalKeys()) { hubStickHold = true; PrimeHubStick(); hubModalWasOpen = ModalOpen; return; }
            if (ModalOpen) { PrimeHubStick(); hubModalWasOpen = true; return; }
            if (hubModalWasOpen) { hubStickHold = true; hubModalWasOpen = false; }

            if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1)) { ReturnToTitle(); return; }

            int row = hubFocus / 3, col = hubFocus % 3;
            // Gamepad: dpad buttons 13/14 (left/right) and 11/12 (up/down) under the legacy input
            // manager, plus left-stick flicks (edge-triggered against the previous frame's axes).
            // A modal that closed while the stick was tilted primes the previous axes and holds
            // stick edges off until the stick recenters, so the held tilt cannot jump hub focus.
            float stickX = Input.GetAxisRaw("Horizontal"), stickY = Input.GetAxisRaw("Vertical");
            if (hubStickHold && Mathf.Abs(stickX) <= .6f && Mathf.Abs(stickY) <= .6f) hubStickHold = false;
            bool stickLive = !hubStickHold;
            bool padLeft = PadKeyDown(KeyCode.JoystickButton13) || (stickLive && stickX < -.6f && hubStickX >= -.6f);
            bool padRight = PadKeyDown(KeyCode.JoystickButton14) || (stickLive && stickX > .6f && hubStickX <= .6f);
            bool padVertical = PadKeyDown(KeyCode.JoystickButton11) || PadKeyDown(KeyCode.JoystickButton12)
                || (stickLive && Mathf.Abs(stickY) > .6f && Mathf.Abs(hubStickY) <= .6f);
            hubStickX = stickX; hubStickY = stickY;
            bool moved = false;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || padLeft) { col = (col + 2) % 3; moved = true; }
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || padRight) { col = (col + 1) % 3; moved = true; }
            if (padVertical || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            { row = 1 - row; moved = true; }
            if (moved) { hubFocus = row * 3 + col; KartAudio.PlayUiClick(); }

            if (Time.unscaledTime - hubEnteredAt > 0.25f &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || PadKeyDown(KeyCode.JoystickButton0)))
            {
                ActivateHubItem(hubFocus);
            }
        }

        void ActivateHubItem(int idx)
        {
            switch (idx)
            {
                case 0: EnterGarageWithMode(GameSession.Mode == GameMode.TimeAttack ? GameMode.TimeAttack : GameMode.Solo); break;
                case 1: EnterGarageWithMode(GameMode.Local); break;
                case 2: EnterGarageWithMode(GameMode.Online); break;
                case 3: OpenEncyclopedia(0); break;
                case 4: showControls = true; showSound = showItemGuide = false; KartAudio.PlayUiClick(); break;
                case 5: showSound = true; showControls = showItemGuide = false; KartAudio.PlayUiClick(); break;
            }
        }

        void ToggleCourseFalls()
        {
            var id = GameSession.Course;
            if (CourseDrop.For(id).Length == 0) return;
            GameSession.SetFalls(id, !GameSession.FallsFor(id));
        }

        void CycleCourse(int step)
        {
            var entries = CourseCatalog.Courses;
            int current = System.Array.FindIndex(entries, c => c.id == GameSession.Course);
            GameSession.Course = entries[(current + step + entries.Length) % entries.Length].id;
            coursePopAt = Time.unscaledTime;
            GameSession.Save();
            KartAudio.PlayUiSelect();
        }

        void UpdateGarage(float dt)
        {
            if (HandleCommonModalKeys()) return;

            if (!ModalOpen)
            {
                // Drawer tabs by keyboard/gamepad alone: Tab or LT (JoystickButton6) toggles
                // 꾸미기/코스·규칙; Shift+Tab keeps the old Tab mode cycle.
                if (Input.GetKeyDown(KeyCode.Tab))
                {
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    { GameSession.Mode = TabModes[(Tab(GameSession.Mode) + 1) % 3]; GameSession.Save(); KartAudio.PlayUiClick(); }
                    else { garageTab = 1 - garageTab; KartAudio.PlayUiClick(); }
                }
                if (PadKeyDown(KeyCode.JoystickButton6)) { garageTab = 1 - garageTab; KartAudio.PlayUiClick(); }
                if (garageTab == 0)
                {
                    if (Input.GetKeyDown(KeyCode.Q) || PadKeyDown(KeyCode.JoystickButton4)) Choose(GameSession.Driver - 1, GameSession.Vehicle);
                    if (Input.GetKeyDown(KeyCode.E) || PadKeyDown(KeyCode.JoystickButton5)) Choose(GameSession.Driver + 1, GameSession.Vehicle);
                    for (int i = 0; i < KartRoster.VehicleNames.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Choose(GameSession.Driver, i);
                    if (Input.GetKeyDown(KeyCode.LeftArrow) || PadKeyDown(KeyCode.JoystickButton13)) Choose(GameSession.Driver, GameSession.Vehicle - 1);
                    if (Input.GetKeyDown(KeyCode.RightArrow) || PadKeyDown(KeyCode.JoystickButton14)) Choose(GameSession.Driver, GameSession.Vehicle + 1);
                }
                else
                {
                    // Course tab: arrows/dpad left-right and LB/RB change the course (Z/X below works on either tab).
                    int courseStep = (Input.GetKeyDown(KeyCode.RightArrow) || PadKeyDown(KeyCode.JoystickButton14) || PadKeyDown(KeyCode.JoystickButton5) ? 1 : 0)
                                   - (Input.GetKeyDown(KeyCode.LeftArrow) || PadKeyDown(KeyCode.JoystickButton13) || PadKeyDown(KeyCode.JoystickButton4) ? 1 : 0);
                    if (courseStep != 0) CycleCourse(courseStep);
                }
                // Paint swatches (basic kart only, drawn on the kart tab): up/down arrows and dpad cycle presets.
                if (garageTab == 0 && GameSession.Vehicle == 0
                    && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || PadKeyDown(KeyCode.JoystickButton11) || PadKeyDown(KeyCode.JoystickButton12)))
                {
                    int paintStep = Input.GetKeyDown(KeyCode.UpArrow) || PadKeyDown(KeyCode.JoystickButton11) ? -1 : 1;
                    var presets = KartRoster.PaintPresets;
                    int cur = 0;
                    for (int i = 0; i < presets.Length; i++)
                        if (presets[i].r == GameSession.Paint.r && presets[i].g == GameSession.Paint.g && presets[i].b == GameSession.Paint.b) { cur = i; break; }
                    var c = presets[(cur + paintStep + presets.Length) % presets.Length];
                    GameSession.Paint = c; GameSession.Save();
                    if (preview) preview.SetBodyColor(c);
                    KartAudio.PlayUiClick();
                }
                // Laps (dpad up/down) and CPU level (pad west/north): drawn on the course tab outside Online, like the buttons.
                if (garageTab == 1 && GameSession.Mode != GameMode.Online && (PadKeyDown(KeyCode.JoystickButton11) || PadKeyDown(KeyCode.JoystickButton12) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)))
                {
                    int[] lapChoices = { 1, 3, 5 };
                    int li = System.Array.IndexOf(lapChoices, GameSession.Laps);
                    if (li < 0) li = 0;
                    li = (li + (PadKeyDown(KeyCode.JoystickButton11) || Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 1) + lapChoices.Length) % lapChoices.Length;
                    GameSession.Laps = lapChoices[li]; GameSession.Save(); KartAudio.PlayUiClick();
                }
                if (garageTab == 1 && GameSession.Mode != GameMode.Online && (PadKeyDown(KeyCode.JoystickButton2) || PadKeyDown(KeyCode.JoystickButton3) || Input.GetKeyDown(KeyCode.Comma) || Input.GetKeyDown(KeyCode.Period)))
                {
                    int step = PadKeyDown(KeyCode.JoystickButton3) || Input.GetKeyDown(KeyCode.Period) ? 1 : -1;
                    int count = GameSession.Mode == GameMode.Local ? 3 : 4;   // Local has no TimeAttack button
                    int cur = GameSession.Mode == GameMode.TimeAttack ? 3 : Mathf.Clamp(GameSession.CpuLevel, 0, 2);
                    int next = ((cur + step) % count + count) % count;
                    if (next == 3) GameSession.Mode = GameMode.TimeAttack;
                    else { GameSession.CpuLevel = next; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                    GameSession.Save(); KartAudio.PlayUiClick();
                }
                if (Input.GetKeyDown(KeyCode.Z)) CycleCourse(-1);
                if (Input.GetKeyDown(KeyCode.X)) CycleCourse(1);
                // Forest mist (course10 only, drawn on the course tab hero): F or pad Start toggles it.
                if (garageTab == 1 && CourseFallToggle.Pressed) ToggleCourseFalls();
            if (garageTab == 1 && GameSession.Course == "course10" && (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton9)))
                { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || PadKeyDown(KeyCode.JoystickButton0) || PadKeyDown(KeyCode.JoystickButton7)) StartRace();
                if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1)) ReturnToHub();
            }

            var stats = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            float[] targets = { KartRoster.SpeedBar(stats), KartRoster.AccelBar(stats), KartRoster.HandlingBar(stats), KartRoster.DriftBar(stats), KartRoster.WeightBar(stats) };
            float k = 1f - Mathf.Exp(-12f * dt);
            for (int i = 0; i < 5; i++) shownBars[i] = Mathf.Lerp(shownBars[i], targets[i], k);

            float turn = (!ModalOpen && Input.GetKey(KeyCode.D) ? 1 : 0) - (!ModalOpen && Input.GetKey(KeyCode.A) ? 1 : 0);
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

            bool prevEnabled = GUI.enabled;
            if (ModalOpen) GUI.enabled = false;
            if (shellState == ShellState.Title) DrawTitleScreen();
            else if (shellState == ShellState.Hub) DrawModeHubScreen();
            else DrawGarageScreen();
            GUI.enabled = prevEnabled;

            if (showControls) DrawControlsModal();
            if (showItemGuide) DrawEncyclopediaModal();
            if (showSound) showSound = KartAudioUi.DrawModal(W, H);
            DrawToast();
        }

        void DrawToast()
        {
            float rem = toastUntil - Time.unscaledTime;
            if (rem <= 0f || string.IsNullOrEmpty(toastText)) return;
            float fade = Mathf.Clamp01(rem / 0.35f);
            float pop = UiEase.OutBack(Mathf.Clamp01((1.85f - rem) / 0.22f));
            float tw = Mathf.Clamp(toastText.Length * 13f + 56f, 220f, 440f);
            var r = new Rect(W * 0.5f - tw * 0.5f, H - 64f + (1f - pop) * 18f, tw, 40f);
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GameUi.Fill(new Rect(r.x + 2, r.y + 4, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, 0.28f), 20f);
            GameUi.Fill(r, GameUi.Sun, 20f);
            GameUi.Outline(r, GameUi.Cocoa, 2.2f, 20f);
            GameUi.Text(r, toastText, 15, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GUI.color = prev;
        }

        void DrawPanoramicBackdrop(float now, float moteAlpha = 0.78f)
        {
            GameUi.DrawBackdrop(W, H);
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

            Color[] moteColors = { GameUi.Cream, GameUi.Sun, GameUi.Berry, GameUi.Mint, GameUi.SkyTop };
            for (int i = 0; i < moteSeed.Length; i++)
            {
                float seed = moteSeed[i];
                float u = Mathf.Repeat(now * (0.045f + (i % 4) * 0.012f) + seed, 1f);
                float mx = Mathf.Repeat((seed * 417f + now * (18f + (i % 3) * 8f) + Mathf.Sin(now * 1.2f + seed) * 24f), W + 80f) - 40f;
                float my = H * 0.92f - u * (H * 0.88f);
                float alpha = Mathf.Sin(u * Mathf.PI) * moteAlpha;
                float sz = 7f + (i % 3) * 4f;
                Color mc = GameUi.WithAlpha(moteColors[i % moteColors.Length], alpha);
                if (i % 3 == 0) GameUi.Text(new Rect(mx - sz, my - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.5f), mc, true, TextAnchor.MiddleCenter);
                else GameUi.Fill(new Rect(mx - sz * 0.5f, my - sz * 0.5f, sz, sz), mc, sz * 0.5f);
            }
        }

        // ------------------------------------------------------------------ 1) Title Diorama (Zero Clutter, Curved Catenary Bunting, Toy Icons!)
        void DrawTitleScreen()
        {
            float now = Time.unscaledTime;
            float enter = UiEase.OutCubic(Mathf.Clamp01((now - titleEnteredAt) / 0.55f));

            // Christmas illustration background layer (title only, user correction 3, 2026-12-15):
            // the COMPLETE finished illustration (2048x1226, fully opaque, its own background
            // scene with gingerbread houses, Christmas tree and snow) IS the full-screen
            // background, drawn cover-fit over the entire 1280x720 frame (scale 0.625,
            // drawn 1280x766.25, rect x=0 y=-23.125, alpha 1.0, no wash/vignette/tint over it,
            // no DrawBackdrop/DrawPanoramicBackdrop behind it). Fallback when the full art is
            // missing: previous behavior unchanged (old cutout band over the sky base if
            // title_xmas is present, else the panoramic backdrop).
            if (!titleXmasFullAttempted)
            {
                titleXmasFullAttempted = true;
                titleXmasFull = Resources.Load<Texture2D>("UiArt/title_xmas_full");
            }
            if (titleXmasFull && titleXmasFull.width > 0 && titleXmasFull.height > 0)
            {
                float coverScale = Mathf.Max(W / titleXmasFull.width, H / titleXmasFull.height);
                float fullW = titleXmasFull.width * coverScale;
                float fullH = titleXmasFull.height * coverScale;
                var fullRect = new Rect((W - fullW) * 0.5f, (H - fullH) * 0.5f, fullW, fullH);
                GUI.color = Color.white;
                GUI.DrawTexture(fullRect, titleXmasFull, ScaleMode.ScaleToFit, false);
                GUI.color = Color.white;
            }
            else
            {
                if (!titleXmasAttempted)
                {
                    titleXmasAttempted = true;
                    titleXmas = Resources.Load<Texture2D>("UiArt/title_xmas");
                }
                if (titleXmas && titleXmas.width > 0 && titleXmas.height > 0)
                {
                    GameUi.DrawBackdrop(W, H);
                    const float faceTopV = 0.36f, faceBottomV = 0.86f;
                    const float bandTop = 334f, bandBottom = 598f;
                    float xmasScale = (bandBottom - bandTop) / ((faceBottomV - faceTopV) * titleXmas.height);
                    float xmasW = titleXmas.width * xmasScale;
                    float xmasH = titleXmas.height * xmasScale;
                    var xmasRect = new Rect((W - xmasW) * 0.5f - 20f, bandTop - faceTopV * titleXmas.height * xmasScale, xmasW, xmasH);
                    GUI.color = Color.white;
                    GUI.DrawTexture(xmasRect, titleXmas, ScaleMode.ScaleToFit, true);
                    GUI.color = Color.white;
                }
                else DrawPanoramicBackdrop(now, 0.78f);
            }

            // Graceful natural Catenary Curved Bunting Swags from both top corners (leaving open sunlit sky behind logo!)
            GameUi.DrawCatenaryBunting(new Vector2(-40f, 6f), new Vector2(440f, -6f), 44f, 11, 24f, now, 0.94f);
            GameUi.DrawCatenaryBunting(new Vector2(W - 440f, -6f), new Vector2(W + 40f, 6f), 44f, 11, 24f, now + 1.2f, 0.94f);

            // (No 3D parade on the title screen: the Christmas illustration above replaces the
            // hero kart and the other parade karts/characters -- user correction 2026-12-15.
            // The parade render texture, its shadows and its click-to-greet hit areas are gone;
            // hub, garage and race presentation are untouched.)

            // Interactive World-Tour Postcard Pill in top-left
            var curCourse = CourseCatalog.Courses[titleSceneIdx];
            if (!symbols[titleSceneIdx]) symbols[titleSceneIdx] = Resources.Load<Texture2D>("Symbols/" + curCourse.id);
            var previewPill = new Rect(22, 42, 248, 42);
            GameUi.HudBox(previewPill, 21f);
            if (symbols[titleSceneIdx])
            {
                var cr = new Rect(previewPill.x + 7, previewPill.y + 5, 32, 32);
                GameUi.Fill(cr, GameUi.Cream, 8f);
                GUI.DrawTexture(new Rect(cr.x + 2, cr.y + 2, 28, 28), symbols[titleSceneIdx], ScaleMode.ScaleToFit);
            }
            // JA course01 name (はじまりの草原サーキット) measures 179.8px > 170px rect at 14; 13 fits (166.9px). KO stays 14 (TITLE_AUDIT.md).
            GameUi.Text(new Rect(previewPill.x + 46, previewPill.y, previewPill.width - 78, previewPill.height), curCourse.DisplayName, GameLoc.IsJa ? 13 : 14, GameUi.Ink, true);
            GameUi.Text(new Rect(previewPill.xMax - 32, previewPill.y, 24, previewPill.height), "›", 18, GameUi.Muted, true, TextAnchor.MiddleCenter);
            if (!ModalOpen && GUI.Button(previewPill, GUIContent.none, GUIStyle.none))
            { LoadTitleBackdrop(titleSceneIdx + 1); KartAudio.PlayUiClick(); }

            // Unified 4-Icon Hand-Painted Circular Toy Icon Tray in top-right
            if (GameUi.IconButton(new Rect(W - 282, 34, 52, 52), GameUi.IconGuide, GameLoc.T("종합 도감", "総合図鑑"), showItemGuide))
                OpenEncyclopedia(guideTab);
            if (GameUi.IconButton(new Rect(W - 214, 34, 52, 52), GameUi.IconGamepad, GameLoc.T("조작법", "操作方法"), showControls))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 146, 34, 52, 52), GameUi.IconSound, KartAudio.Muted ? GameLoc.T(GameLoc.T("음소거", "ミュート"), "ミュート") : GameLoc.T("사운드", "サウンド"), showSound, KartAudio.Muted))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 78, 34, 52, 52), GameUi.IconExit, GameLoc.T("종료", "終了")))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Rotating sunburst + Floating Hand-Painted Title Emblem
            float bobY = Mathf.Sin(now * 2.1f) * 5f + (1f - enter) * -22f;
            float logoY = 38f + bobY;
            GameUi.DrawRotatingSunburst(new Vector2(W * 0.5f, logoY + 132f), 260f, GameUi.WithAlpha(GameUi.SunSoft, 0.72f), 10f);

            if (GameUi.TitleLogo)
            {
                float lw = 590f, lh = lw * (440f / 1024f);
                GUI.DrawTexture(new Rect(W * 0.5f - lw * 0.5f, logoY, lw, lh), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);
            }
            else GameUi.OutlinedText(new Rect(0, logoY + 42f, W, 96f), "ちいカート", 78, GameUi.Sun, GameUi.Cocoa, TextAnchor.MiddleCenter, 4f);

            // JA ribbon text measures 435.5px > 354.2px inner rect at 13 (371.6px at 11, 337.8px at 10); KO stays 13 (TITLE_AUDIT.md).
            GameUi.DrawRibbon(new Rect(W * 0.5f - 246f, logoY + 236f, 492f, 52f), GameLoc.T("★  11개 동화 코스 · 4인 로컬 · 온라인 & 휴대폰 핸들  ★", "★  11の絵本コース · 4人ローカル · オンライン＆スマホハンドル  ★"), GameLoc.IsJa ? 10 : 13);

            // Bottom info strip flanking the CTA on its row: courses / racers | modes + version badge.
            // Row (y 602..670 at 720p) sits above the hint line (676),
            // with 14px+ horizontal gaps to the pulsing CTA (x 466..814), so nothing overlaps.
            float infoY = H - 118f;
            var infoL = new Rect(24f, infoY, 428f, 68f);
            var infoR = new Rect(W - 452f, infoY, 428f, 68f);
            GameUi.HudBox(infoL, 20f);
            GameUi.HudBox(infoR, 20f);
            // Left segment 1: course count with checkered flag
            if (GameUi.FlagCheckered)
                GUI.DrawTexture(new Rect(infoL.x + 14f, infoL.y + 17f, 36f, 34f), GameUi.FlagCheckered, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(infoL.x + 58f, infoL.y + 6f, 140f, 32f), CourseCatalog.Courses.Length.ToString(), 26, GameUi.Ink, true);
            GameUi.Text(new Rect(infoL.x + 58f, infoL.y + 38f, 150f, 22f), GameLoc.T("동화 코스", "絵本コース"), 13, GameUi.Muted, true);
            GameUi.Fill(new Rect(infoL.x + 214f, infoL.y + 12f, 2f, 44f), GameUi.WithAlpha(GameUi.Cocoa, 0.35f), 1f);
            // Left segment 2: racer count with driver portraits
            for (int i = 0; i < 4; i++)
                GameUi.DrawDriverPortrait(new Rect(infoL.x + 230f + i * 28f, infoL.y + 9f, 24f, 24f), i, GameUi.Cocoa, false);
            GameUi.Text(new Rect(infoL.x + 224f, infoL.y + 38f, 196f, 22f), GameLoc.T("최대 4인 레이서", "最大4人レーサー"), 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
            // Right panel: mode chips + version badge
            GameUi.Text(new Rect(infoR.x + 16f, infoR.y + 5f, 160f, 18f), GameLoc.T("플레이 모드", "モード"), 12, GameUi.Muted, true);
            GameUi.Chip(new Rect(infoR.xMax - 94f, infoR.y + 5f, 80f, 20f), $"Ver {Application.version}", GameUi.Sun, GameUi.Ink, 11);
            string[] infoModes = { GameLoc.T("싱글", "シングル"), GameLoc.T("로컬 멀티", "ローカル"), GameLoc.T("온라인 멀티", "オンライン"), GameLoc.T("타임 어택", "タイムアタック") };
            Color[] infoModeCols = { GameUi.Sun, GameUi.Mint, GameUi.Lavender, GameUi.Berry };
            for (int i = 0; i < infoModes.Length; i++)
                GameUi.Chip(new Rect(infoR.x + 14f + i * 102f, infoR.y + 32f, 94f, 28f), infoModes[i], infoModeCols[i], GameUi.Ink, 11);

            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (Mathf.PI * 2f / 1.6f));
            float ctaScale = 1f + 0.035f * pulse;
            float ctaW = 336f * ctaScale, ctaH = 68f * ctaScale;
            var ctaR = new Rect(W * 0.5f - ctaW * 0.5f, H - 118f - (ctaH - 68f) * 0.5f, ctaW, ctaH);
            if (GameUi.ButtonEx(ctaR, GameLoc.T("시작하기   ›", "はじめる   ›"), GameUi.Sun, GameUi.Ink, 27, true, 34f, focused: !ModalOpen))
                EnterHub();

            GameUi.OutlinedText(new Rect(0, H - 44f, W, 24f), GameLoc.T("아무 키나 누르거나 클릭하여 모드 선택으로 이동하세요  ·  PRESS ANY KEY", "いずれかのキーを押すかクリックしてモード選択へ  ·  PRESS ANY KEY"), 13,
                GameUi.WithAlpha(GameUi.Cream, 0.78f + 0.22f * pulse), GameUi.WithAlpha(GameUi.Cocoa, 0.85f), TextAnchor.MiddleCenter, 1.8f);
        }

        // ------------------------------------------------------------------ 2) Console-Style Mode Select Hub (Bento Cards + Quick Dock)
        void DrawModeHubScreen()
        {
            float now = Time.unscaledTime;
            float enter = UiEase.OutCubic(Mathf.Clamp01((now - hubEnteredAt) / 0.42f));
            DrawPanoramicBackdrop(now, 0.58f);

            // Soft sunlit wash so the pastel Bento cards feel crisp and airy
            GameUi.Fill(new Rect(-420f, 0f, W + 840f, H), new Color(GameUi.Cream.r, GameUi.Cream.g, GameUi.Cream.b, 0.16f));
            // Clean catenary bunting tucked strictly inside the open sky gap between Loadout Pill & top-right toy icons!
            GameUi.DrawCatenaryBunting(new Vector2(746f, -4f), new Vector2(W - 226f, -4f), 26f, 9, 17f, now, 0.90f);

            // Top Floating Navigation Bar (optically centered on y = 40)
            if (GameUi.IconButton(new Rect(22, 16, 48, 48), GameUi.IconBack)) ReturnToTitle();
            if (GameUi.TitleLogo) GUI.DrawTexture(new Rect(78, 10, 152, 60), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);

            // Center Player Loadout Driver Card (clickable shortcut into Garage character select!):
            // 44px portrait medallion + name plate with trait chip + vehicle line, divider,
            // live 속도/가속/드리프트 bars for the current driver+vehicle combo, and a compact
            // cleared-course chip. Gold inner rim frames it as the current selection (MK8DX-style).
            int cleared = CountClearedCourses();
            var profilePill = new Rect(262, 14, 474, 58);
            GameUi.HudBox(profilePill, 22f, GameUi.Sun);
            GameUi.Outline(new Rect(profilePill.x + 3f, profilePill.y + 3f, profilePill.width - 6f, profilePill.height - 6f),
                GameUi.WithAlpha(GameUi.SunDeep, 0.55f), 1.4f, 16f);
            GameUi.DrawDriverPortrait(new Rect(profilePill.x + 7, profilePill.y + 7, 44, 44), GameSession.Driver, GameUi.Cocoa, false);
            int traitIdx = Mathf.Clamp(GameSession.Driver, 0, DriverShortTraits.Length - 1);
            GameUi.Text(new Rect(profilePill.x + 60, profilePill.y + 4, 102, 24), KartRoster.DriverNames[GameSession.Driver], 16, GameUi.Ink, true);
            GameUi.Chip(new Rect(profilePill.x + 166, profilePill.y + 6, 66, 20), DriverShortTraits[traitIdx],
                Color.Lerp(GameUi.DriverPastels[traitIdx % GameUi.DriverPastels.Length], Color.white, 0.35f), GameUi.Ink, 10);
            GameUi.Text(new Rect(profilePill.x + 60, profilePill.y + 31, 172, 18), KartRoster.VehicleNames[GameSession.Vehicle], 11, GameUi.Muted, true);
            GameUi.Fill(new Rect(profilePill.x + 246, profilePill.y + 8, 2, 42), GameUi.WithAlpha(GameUi.Cocoa, 0.35f), 1f);
            var loadout = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            string[] barLabels = { GameLoc.T("속도", "速度"), GameLoc.T("가속", "加速"), GameLoc.T("드리프트", "ドリフト") };
            float[] barVals = { KartRoster.SpeedBar(loadout), KartRoster.AccelBar(loadout), KartRoster.DriftBar(loadout) };
            Color[] barCols = { GameUi.Coral, GameUi.Sun, GameUi.SkyTop };
            for (int b = 0; b < 3; b++)
            {
                float barY = profilePill.y + 10f + b * 16f;
                GameUi.Text(new Rect(profilePill.x + 254, barY - 2f, 38, 12), barLabels[b], 10, GameUi.Muted, true, TextAnchor.MiddleLeft);
                GameUi.Bar(new Rect(profilePill.x + 296, barY, 106, 8), barVals[b], barCols[b]);
            }
            var progR = new Rect(profilePill.xMax - 64, profilePill.y + 11, 54, 36);
            GameUi.Chip(progR, GameLoc.T($"★ 완주\n{cleared}/11", $"★ 走破\n{cleared}/11"), GameUi.SunSoft, GameUi.Ink, 10);
            if (!ModalOpen && GUI.Button(profilePill, GUIContent.none, GUIStyle.none))
                EnterGarageWithMode(GameSession.Mode, 0);

            // Top-Right Toy Icon Tray (matches Title & Garage rhythm!)
            if (GameUi.IconButton(new Rect(W - 216, 14, 48, 48), GameUi.IconGuide, GameLoc.T("도감", "図鑑"), showItemGuide))
                OpenEncyclopedia(guideTab);
            if (GameUi.IconButton(new Rect(W - 152, 14, 48, 48), GameUi.IconSound, KartAudio.Muted ? GameLoc.T(GameLoc.T("음소거", "ミュート"), "ミュート") : GameLoc.T("사운드", "サウンド"), showSound, KartAudio.Muted))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 88, 14, 48, 48), GameUi.IconExit, GameLoc.T("종료", "終了")))
            { KartAudio.PlayUiBack(); Application.Quit(); }

            // Header Ribbon Banner
            float slide = (1f - enter) * 18f;
            GameUi.DrawRibbon(new Rect(W * 0.5f - 236f, 82f - slide * 0.4f, 472f, 52f), GameLoc.T("★   플레이 모드를 선택하세요   ★", "★   プレイモードを選択してください   ★"), 20);

            // 3-Column Bento Grid Metrics (x = 56..1224, colW = 374, gap = 23)
            const float startX = 56f, colW = 374f, colGap = 23f;
            float heroY = 150f + slide, heroH = 342f;
            Color[] heroTints = { new Color(1f, 0.96f, 0.78f), new Color(1f, 0.90f, 0.93f), new Color(0.86f, 0.98f, 0.94f) };
            Color[] heroTagCols = { GameUi.Sun, GameUi.Berry, GameUi.Mint };
            Color[] heroBtnCols = { GameUi.Sun, GameUi.Berry, GameUi.Mint };
            string[] heroTags = { GameLoc.T("1인 플레이  ·  SOLO", "1人プレイ  ·  SOLO"), GameLoc.T("최대 4인  ·  LOCAL PARTY", "最大4人  ·  LOCAL PARTY"), GameLoc.T("인터넷 · LAN  ·  ONLINE", "ネット · LAN  ·  ONLINE") };
            string[] heroTitles = { GameLoc.T("싱글 레이스", "シングルレース"), GameLoc.T("로컬 멀티", "ローカルマルチ"), GameLoc.T("온라인 멀티", "オンラインマルチ") };
            string[] heroDescs =
            {
                GameLoc.T("CPU 3대와 펼치는 짜릿한 대결!\n타임 어택으로 최고 기록에도 도전해요", "CPU 3台と白熱のバトル！\nタイムアタックでベスト記録にも挑戦！"),
                GameLoc.T("한 화면 최대 4인 분할 레이스!\n휴대폰 QR 핸들로 바로 함께 달려요", "1画面で最大4人分割レース！\nスマホQRハンドルですぐ一緒に走れます！"),
                GameLoc.T("참가 코드로 친구와 온라인 대전!\n같은 와이파이 LAN 방도 지원해요", "参加コードで友達とオンライン対戦！\n同じWi-FiのLANルームにも対応！")
            };
            string[] heroCtas = { GameLoc.T("싱글 차고 입장   ›", "シングルガレージへ   ›"), GameLoc.T("로컬 차고 입장   ›", "ローカルガレージへ   ›"), GameLoc.T("온라인 차고 입장   ›", "オンラインガレージへ   ›") };

            for (int i = 0; i < 3; i++)
            {
                var baseR = new Rect(startX + i * (colW + colGap), heroY, colW, heroH);
                // Hover never moves hubFocus: keyboard/gamepad selection owns it, so a resting
                // mouse cannot overwrite pad moves or redirect Enter to the hovered card.
                bool focused = !ModalOpen && hubFocus == i;
                var r = ScaleCentered(baseR, focused ? 1.028f : 1f);

                if (focused)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(now * 4.5f);
                    GUI.color = GameUi.WithAlpha(GameUi.Sun, 0.42f * pulse);
                    GUI.DrawTexture(new Rect(r.x - 18f, r.y - 16f, r.width + 36f, r.height + 32f), GameUi.RadialGlow, ScaleMode.StretchToFill, true);
                    GUI.color = Color.white;
                }

                GameUi.CardBox(r, heroTints[i], 28f, null, focused ? 10f : 7f);
                var cIn = GameUi.CardContentRect(r, 4f);

                // Top Mode Tag Chip
                GameUi.Chip(new Rect(cIn.center.x - 94f, cIn.y, 188f, 24f), heroTags[i], heroTagCols[i], GameUi.Ink, 12);

                // Illustrated Mode Hero Stage Window
                var stageR = new Rect(cIn.x + 6f, cIn.y + 32f, cIn.width - 12f, 126f);
                GameUi.Fill(stageR, GameUi.Cream, 18f);
                GameUi.Outline(stageR, GameUi.WithAlpha(GameUi.Cocoa, 0.50f), 1.5f, 18f);
                GameUi.DrawRotatingSunburst(stageR.center, 74f, GameUi.WithAlpha(heroTagCols[i], 0.34f), i == 1 ? -9f : 10f);

                if (i == 0)
                {
                    // Solo Hero Collage: player's chosen vehicle + portrait + golden trophy!
                    if (vehicleIcons != null && GameSession.Vehicle < vehicleIcons.Length && vehicleIcons[GameSession.Vehicle])
                        GUI.DrawTexture(new Rect(stageR.center.x - 116f, stageR.center.y - 14f, 78f, 60f), vehicleIcons[GameSession.Vehicle], ScaleMode.ScaleToFit);
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x - 42f, stageR.center.y - 44f, 88f, 88f), GameSession.Driver, GameUi.Cocoa, true);
                    if (GameUi.TrophyGold)
                        GUI.DrawTexture(new Rect(stageR.center.x + 48f, stageR.center.y - 36f, 54f, 54f), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
                }
                else if (i == 1)
                {
                    // Local Party Collage: 3 cheerful racers balanced cleanly with phone controller icon!
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x - 108f, stageR.center.y - 26f, 62f, 62f), 0, GameUi.Cocoa, true);
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x + 8f, stageR.center.y - 26f, 62f, 62f), 2, GameUi.Cocoa, true);
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x - 54f, stageR.center.y - 42f, 76f, 76f), 1, GameUi.Cocoa, true);
                    if (GameUi.IconPhone)
                        GUI.DrawTexture(new Rect(stageR.xMax - 58f, stageR.center.y - 22f, 48f, 48f), GameUi.IconPhone, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    // Online Collage: hand-painted globe centerpiece flanked by racers!
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x - 102f, stageR.center.y - 24f, 56f, 56f), 1, GameUi.Cocoa, true);
                    GameUi.DrawDriverPortrait(new Rect(stageR.center.x + 46f, stageR.center.y - 24f, 56f, 56f), 3, GameUi.Cocoa, true);
                    if (GameUi.IconGlobe)
                        GUI.DrawTexture(new Rect(stageR.center.x - 46f, stageR.center.y - 46f, 92f, 92f), GameUi.IconGlobe, ScaleMode.ScaleToFit, true);
                }

                // Mode Title + Description
                GameUi.Text(new Rect(cIn.x, stageR.yMax + 8f, cIn.width, 30f), heroTitles[i], 23, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.WrappedText(new Rect(cIn.x + 6f, stageR.yMax + 40f, cIn.width - 12f, 42f), heroDescs[i], 13, GameUi.Muted, true, TextAnchor.UpperCenter);

                // Bottom Action CTA inside Card
                var ctaBtn = new Rect(cIn.x + 8f, cIn.yMax - 42f, cIn.width - 16f, 42f);
                bool clickedBtn = GameUi.ButtonEx(ctaBtn, heroCtas[i], heroBtnCols[i], GameUi.Ink, 16, true, 21f, focused: focused);
                bool clickedCard = !ModalOpen && GUI.Button(baseR, GUIContent.none, GUIStyle.none);
                if (clickedBtn || clickedCard) ActivateHubItem(i);
            }

            // Row 2: 3 Sleek Secondary Dock Cards aligned cleanly under the 3 Hero Mode Cards!
            float dockY = 514f + slide * 0.7f, dockH = 148f;
            Color[] dockTints = { GameUi.LavenderSoft, GameUi.Card, new Color(0.90f, 0.96f, 1f) };
            for (int d = 0; d < 3; d++)
            {
                int focusId = 3 + d;
                var baseR = new Rect(startX + d * (colW + colGap), dockY, colW, dockH);
                bool focused = !ModalOpen && hubFocus == focusId;
                var r = ScaleCentered(baseR, focused ? 1.025f : 1f);

                if (focused)
                {
                    GUI.color = GameUi.WithAlpha(GameUi.Sun, 0.36f);
                    GUI.DrawTexture(new Rect(r.x - 14f, r.y - 12f, r.width + 28f, r.height + 24f), GameUi.RadialGlow, ScaleMode.StretchToFill, true);
                    GUI.color = Color.white;
                }

                GameUi.CardBox(r, dockTints[d], 22f, null, focused ? 8f : 5f);
                var cIn = GameUi.CardContentRect(r, 2f);

                // Left Circular Icon Medallion (68x68)
                var iconR = new Rect(cIn.x + 4f, cIn.center.y - 34f, 68f, 68f);
                if (d == 0)
                {
                    if (GameUi.IconGuide) GUI.DrawTexture(iconR, GameUi.IconGuide, ScaleMode.ScaleToFit, true);
                    GameUi.Text(new Rect(cIn.x + 82f, cIn.y + 4f, 124f, 26f), GameLoc.T("종합 도감", "総合図鑑"), 19, GameUi.Ink, true);
                    GameUi.Chip(new Rect(cIn.xMax - 112f, cIn.y + 5f, 108f, 22f), GameLoc.T("4개 카테고리", "4カテゴリー"), GameUi.Sun, GameUi.Ink, 11);
                    GameUi.BodyText(new Rect(cIn.x + 82f, cIn.y + 33f, cIn.width - 86f, 20f), GameLoc.T("아이템 · 캐릭터 · 탈것 · 코스 맵", "アイテム · キャラ · マシン · コースマップ"), 13, GameUi.Muted, true);

                    // 4 crisp mini visual preview badges (Item, Driver, Vehicle, Course!)
                    float mx = cIn.x + 82f, my = cIn.y + 58f;
                    var itemTex = Course03ItemIcons.Get(Course03Item.Dash);
                    DrawMiniSticker(new Rect(mx, my, 32f, 32f), itemTex, GameUi.SunSoft);
                    GameUi.DrawDriverPortrait(new Rect(mx + 38f, my, 32f, 32f), GameSession.Driver, GameUi.Cocoa, false);
                    var vehTex = vehicleIcons != null && vehicleIcons.Length > 1 ? vehicleIcons[1] : null;
                    DrawMiniSticker(new Rect(mx + 76f, my, 38f, 32f), vehTex, GameUi.MintSoft);
                    if (!symbols[0]) symbols[0] = Resources.Load<Texture2D>("Symbols/course01");
                    DrawMiniSticker(new Rect(mx + 120f, my, 32f, 32f), symbols[0], GameUi.Cream);
                    GameUi.Text(new Rect(cIn.xMax - 74f, my + 4f, 66f, 24f), GameLoc.T("열기  ›", "開く  ›"), 14, GameUi.Ink, true, TextAnchor.MiddleRight);
                }
                else if (d == 1)
                {
                    if (GameUi.IconGamepad) GUI.DrawTexture(iconR, GameUi.IconGamepad, ScaleMode.ScaleToFit, true);
                    if (GameUi.IconKeyboard) GUI.DrawTexture(new Rect(iconR.xMax - 28f, iconR.yMax - 28f, 32f, 32f), GameUi.IconKeyboard, ScaleMode.ScaleToFit, true);
                    GameUi.Text(new Rect(cIn.x + 84f, cIn.y + 8f, cIn.width - 90f, 26f), GameLoc.T("조작법 & 테크닉", "操作方法＆テクニック"), 19, GameUi.Ink, true);
                    GameUi.WrappedText(new Rect(cIn.x + 84f, cIn.y + 38f, cIn.width - 92f, 44f), GameLoc.T("키보드 · 게임패드 · 휴대폰 핸들\n스타트 대시 · 드리프트 3단계 안내", "キーボード · ゲームパッド · スマホハンドル\nスタートダッシュ · 3段階ドリフト案内"), 13, GameUi.Muted, true);
                    GameUi.Text(new Rect(cIn.xMax - 74f, cIn.yMax - 26f, 66f, 22f), GameLoc.T("보기  ›", "見る  ›"), 14, GameUi.Ink, true, TextAnchor.MiddleRight);
                }
                else
                {
                    if (GameUi.IconSound) GUI.DrawTexture(iconR, GameUi.IconSound, ScaleMode.ScaleToFit, true);
                    GameUi.Text(new Rect(cIn.x + 84f, cIn.y + 8f, cIn.width - 150f, 26f), GameLoc.T("사운드 · 설정", "サウンド・設定"), 19, GameUi.Ink, true);
                    if (KartAudio.Muted) GameUi.Chip(new Rect(cIn.xMax - 72f, cIn.y + 9f, 64f, 22f), GameLoc.T("음소거", "ミュート"), GameUi.Coral, GameUi.Cream, 11);
                    GameUi.WrappedText(new Rect(cIn.x + 84f, cIn.y + 38f, cIn.width - 92f, 44f), GameLoc.T("음소거 4채널 세밀 조절\n화면 흔들림 · 번쩍임 줄임 접근성", "4ch音量・言語の切り替え\n画面揺れ・点滅軽減のアクセシビリティ"), 13, GameUi.Muted, true);
                    GameUi.Text(new Rect(cIn.xMax - 74f, cIn.yMax - 26f, 66f, 22f), GameLoc.T("설정  ›", "設定  ›"), 14, GameUi.Ink, true, TextAnchor.MiddleRight);
                }

                if (!ModalOpen && GUI.Button(baseR, GUIContent.none, GUIStyle.none)) ActivateHubItem(focusId);
            }

            // Bottom Subtle Navigation Prompt
            GameUi.OutlinedText(new Rect(0, H - 38f, W, 24f),
                GameLoc.T("방향키 / 마우스 선택  ·  Enter 결정  ·  F2 종합 도감  ·  F1 조작법  ·  Esc 타이틀로", "矢印キー / マウス選択  ·  Enter 決定  ·  F2 総合図鑑  ·  F1 操作方法  ·  Esc タイトルへ"), 13,
                GameUi.Cream, GameUi.WithAlpha(GameUi.Cocoa, 0.88f), TextAnchor.MiddleCenter, 1.8f);
        }

        static void DrawMiniSticker(Rect r, Texture2D tex, Color bg)
        {
            GameUi.Fill(r, bg, 8f);
            if (tex) GUI.DrawTexture(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), tex, ScaleMode.ScaleToFit, true);
            GameUi.Outline(r, GameUi.WithAlpha(GameUi.Cocoa, 0.65f), 1.3f, 8f);
        }

        // ------------------------------------------------------------------ 3) Full-Bleed Living 3D Garage & 2-Step Course Atlas!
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

            // 2. OPEN-AIR HUGE LIVE 3D KART & CHARACTER SHOWCASE on the Left 52%
            var stageHit = new Rect(16, 92, 600, 480);
            var ev = Event.current;
            if (!ModalOpen)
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

            GUI.color = GameUi.WithAlpha(GameUi.Cream, 0.42f);
            GUI.DrawTexture(new Rect(36, 130, 540, 420), GameUi.RadialGlow);
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(96, 482, 368, 66), shadow);
            if (guest) GUI.DrawTexture(new Rect(428, 490, 114, 30), shadow);
            if (view) GUI.DrawTexture(new Rect(-12, 108, 636, 476), view, ScaleMode.ScaleToFit, true);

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

            // 3. FLOATING OPEN-SKY TOP NAVIGATION (Back returns to Mode Select Hub!)
            if (GameUi.IconButton(new Rect(20, 16, 48, 48), GameUi.IconBack)) ReturnToHub();
            if (GameUi.TitleLogo) GUI.DrawTexture(new Rect(76, 10, 152, 60), GameUi.TitleLogo, ScaleMode.ScaleToFit, true);

            string[] modeTabs = { GameLoc.T("★ 싱글", "★ シングル"), GameLoc.T("◎ 로컬 멀티", "◎ ローカルマルチ"), GameLoc.T("✦ 온라인", "✦ オンライン") };
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(242 + i * 138, 18, 128, 44);
                bool on = Tab(GameSession.Mode) == i;
                Color tabCol = on ? (i == 0 ? GameUi.Sun : i == 1 ? GameUi.Berry : GameUi.Mint) : GameUi.Cream;
                if (GameUi.Button(r, modeTabs[i], tabCol, GameUi.Ink, 15, true, 22f) && !on)
                { GameSession.Mode = TabModes[i]; GameSession.Save(); KartAudio.PlayUiClick(); }
            }

            if (GameUi.IconButton(new Rect(W - 216, 14, 48, 48), GameUi.IconGuide, GameLoc.T("도감", "図鑑"), showItemGuide))
                OpenEncyclopedia(guideTab);
            if (GameUi.IconButton(new Rect(W - 152, 14, 48, 48), GameUi.IconGamepad, GameLoc.T("조작법", "操作方法"), showControls))
            { showControls = !showControls; showSound = showItemGuide = false; KartAudio.PlayUiClick(); }
            if (GameUi.IconButton(new Rect(W - 88, 14, 48, 48), GameUi.IconSound, KartAudio.Muted ? GameLoc.T(GameLoc.T("음소거", "ミュート"), "ミュート") : GameLoc.T("사운드", "サウンド"), showSound, KartAudio.Muted))
            { showSound = !showSound; showControls = showItemGuide = false; KartAudio.PlayUiClick(); }

            // 4. LEFT-BOTTOM FLOATING VEHICLE & COURSE SHOWCASE RIBBON
            GameUi.Chip(new Rect(32, 92, 164, 28), GameLoc.T("클릭 인사 · 드래그 회전", "クリックで挨拶 · ドラッグで回転"), GameUi.WithAlpha(GameUi.Cream, .90f), GameUi.Ink, 11);

            var vehRib = new Rect(22, 542, 344, 66);
            GameUi.DrawRibbon(vehRib, KartRoster.VehicleNames[GameSession.Vehicle], 24);
            GameUi.OutlinedText(new Rect(42, 604, 304, 24), $"{KartRoster.DriverNames[GameSession.Driver]}  ·  {KartRoster.DriverNotes[GameSession.Driver]}", 14, GameUi.Cream, GameUi.Cocoa, TextAnchor.MiddleCenter, 2f);

            var curBadge = new Rect(378, 548, 224, 68);
            GameUi.Fill(new Rect(curBadge.x + 2, curBadge.y + 5, curBadge.width - 2, curBadge.height), new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, .24f), 18f);
            GameUi.Fill(curBadge, GameUi.Cream, 18f);
            GameUi.Outline(curBadge, GameUi.Cocoa, 2.2f, 18f);
            GameUi.Outline(new Rect(curBadge.x + 4, curBadge.y + 4, curBadge.width - 8, curBadge.height - 8), GameUi.WithAlpha(GameUi.SunDeep, 0.50f), 1.4f, 14f);
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci])
            {
                var cr = new Rect(curBadge.x + 12, curBadge.y + 11, 46, 46);
                GameUi.Fill(cr, GameUi.Cream, 10f);
                GUI.DrawTexture(new Rect(cr.x + 2, cr.y + 2, 42, 42), symbols[ci], ScaleMode.ScaleToFit);
            }
            GameUi.Text(new Rect(curBadge.x + 66, curBadge.y + 11, 146, 24), ShortCourseName(selected.id), 15, GameUi.Ink, true);
            string stars = new string('★', CourseStars(selected.id)) + new string('☆', 3 - CourseStars(selected.id));
            GameUi.BodyText(new Rect(curBadge.x + 66, curBadge.y + 36, 146, 22), GameLoc.T($"{stars} · {GameSession.Laps}바퀴", $"{stars} · {GameSession.Laps}周"), 12, GameUi.Muted, true);
            if (!ModalOpen && GUI.Button(curBadge, GUIContent.none, GUIStyle.none)) { garageTab = 1; KartAudio.PlayUiClick(); }

            float bestCourse = GameSession.BestRace(GameSession.Course, GameSession.Laps);
            if (bestCourse > 0f)
            {
                var trR = new Rect(32, 128, 178, 34);
                GameUi.HudBox(trR, 17f, GameUi.Sun);
                if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(trR.x + 10, trR.y + 4, 26, 26), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
                GameUi.Text(new Rect(trR.x + 40, trR.y, 130, trR.height), GameLoc.T($"최고 {GameUi.Time(bestCourse)}", $"ベスト {GameUi.Time(bestCourse)}"), 13, GameUi.Ink, true);
            }

            // 5. RIGHT FLOATING HAND-PAINTED STITCHED PARCHMENT DRAWER (2 Spacious Tabs)
            var drawer = new Rect(614, 78, 640, 624);
            GameUi.CardBox(drawer, null, 28f, null, 8f);
            var dIn = GameUi.CardContentRect(drawer, 6f);
            float px = dIn.x, pw = dIn.width;

            float tabW = (pw - 12f) * 0.5f;
            if (GameUi.Button(new Rect(px, dIn.y, tabW, 40), GameLoc.T("①  카트 꾸미기", "①  カートカスタマイズ"), garageTab == 0 ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 16, true, 20f) && garageTab != 0)
            { garageTab = 0; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(px + tabW + 12f, dIn.y, tabW, 40), GameLoc.T("②  코스 · 규칙", "②  コース · ルール"), garageTab == 1 ? GameUi.Sun : GameUi.Cream, GameUi.Ink, 16, true, 20f) && garageTab != 1)
            { garageTab = 1; KartAudio.PlayUiClick(); }

            if (garageTab == 0) DrawKartTab(dIn, px, pw);
            else DrawCourseTab(dIn, px, pw, courses, selected, ci);
        }

        // --- Drawer Tab 1: Racer, Vehicle, Paint & Balanced 5-Tick Live Stat Comparison Bars! ---
        void DrawKartTab(Rect dIn, float px, float pw)
        {
            float y0 = dIn.y + 50f;
            hoverDriver = -1; hoverVehicle = -1;

            GameUi.Text(new Rect(px, y0, 200, 22), GameLoc.T("캐릭터 선택", "キャラクター選択"), 16, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, y0, 140, 22), "Q / E · LB / RB", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float dPop = Mathf.Clamp01((Time.unscaledTime - driverPopAt) / 0.24f);
            int dc = KartRoster.DriverNames.Length;
            float cwD = (pw - (dc - 1) * 6f) / dc;
            // Enlarged MK-style portrait cards (150h): 78px portrait, overlapping name plate,
            // trait pill and per-driver speed + accel bars; selected card gets a gold inner frame + check badge.
            for (int i = 0; i < dc; i++)
            {
                bool on = GameSession.Driver == i;
                var baseR = new Rect(px + i * (cwD + 6f), y0 + 26, cwD, 150);
                bool hov = !ModalOpen && baseR.Contains(Event.current.mousePosition);
                if (hov) hoverDriver = i;
                float sc = (on && dPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(dPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);
                Color cardCol = on ? Color.Lerp(GameUi.DriverPastels[i % GameUi.DriverPastels.Length], Color.white, 0.54f) : hov ? GameUi.SunSoft : GameUi.Card;
                if (on || hov) GameUi.Fill(new Rect(r.x + 2, r.y + 4, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, .18f), 16f);
                GameUi.Fill(r, cardCol, 16f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 3.2f : 1.4f, 16f);
                if (on) GameUi.Outline(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), GameUi.SunDeep, 2f, 12f);
                GameUi.DrawDriverPortrait(new Rect(r.center.x - 39f, r.y + 4f, 78f, 78f), i, on ? GameUi.Cocoa : GameUi.CardBorder, false);
                var plate = new Rect(r.x + 8f, r.y + 74f, r.width - 16f, 23f);
                GameUi.Fill(plate, on ? GameUi.SunSoft : GameUi.Cream, 11f);
                GameUi.Outline(plate, on ? GameUi.Cocoa : GameUi.WithAlpha(GameUi.Cocoa, 0.55f), on ? 1.8f : 1.1f, 11f);
                GameUi.Text(plate, KartRoster.DriverNames[i], 15, GameUi.Ink, true, TextAnchor.MiddleCenter);
                float pillW = Mathf.Min(r.width - 16f, 84f);
                var pill = new Rect(r.center.x - pillW * 0.5f, r.y + 99f, pillW, 17f);
                GameUi.Fill(pill, on ? GameUi.Cream : Color.Lerp(GameUi.DriverPastels[i % GameUi.DriverPastels.Length], Color.white, 0.58f), 8f);
                GameUi.Outline(pill, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.1f, 8f);
                GameUi.Text(pill, DriverShortTraits[i], 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(r.x + 6f, r.y + 118f, 24f, 13f), GameLoc.T("속도", "速度"), 10, GameUi.Muted, true, TextAnchor.MiddleCenter);
                GameUi.Bar(new Rect(r.x + 32f, r.y + 119f, r.width - 40f, 10f), KartRoster.SpeedBar(KartRoster.For(i, 0)), GameUi.Coral);
                GameUi.Text(new Rect(r.x + 6f, r.y + 131f, 24f, 13f), GameLoc.T("가속", "加速"), 10, GameUi.Muted, true, TextAnchor.MiddleCenter);
                GameUi.Bar(new Rect(r.x + 32f, r.y + 132f, r.width - 40f, 10f), KartRoster.AccelBar(KartRoster.For(i, 0)), GameUi.Sun);
                if (on)
                {
                    var badge = new Rect(r.xMax - 26f, r.y + 6f, 20f, 20f);
                    GameUi.Fill(badge, GameUi.Sun, 10f);
                    GameUi.Outline(badge, GameUi.Cocoa, 1.6f, 10f);
                    GameUi.Text(badge, "✓", 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                }
                if (!ModalOpen && GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(i, GameSession.Vehicle);
            }

            float yv = y0 + 182;
            int vc = KartRoster.VehicleNames.Length;
            GameUi.Text(new Rect(px, yv, 200, 22), GameLoc.T("탈것 선택", "マシン選択"), 16, GameUi.Ink, true);
            GameUi.Text(new Rect(px + pw - 140, yv, 140, 22), $"1 - {vc} · ◀ ▶", 12, GameUi.Muted, true, TextAnchor.MiddleRight);
            float vPop = Mathf.Clamp01((Time.unscaledTime - vehiclePopAt) / 0.24f);
            float cw3 = (pw - 16f) / 3f;
            for (int i = 0; i < vc; i++)
            {
                bool on = GameSession.Vehicle == i;
                var baseR = new Rect(px + (i % 3) * (cw3 + 8f), yv + 22 + (i / 3) * 45, cw3, 42);
                bool hov = !ModalOpen && baseR.Contains(Event.current.mousePosition);
                if (hov) hoverVehicle = i;
                float sc = (on && vPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(vPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);
                if (on || hov) GameUi.Fill(new Rect(r.x + 2, r.y + 3.5f, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, .16f), 14f);
                GameUi.Fill(r, on ? GameUi.MintSoft : hov ? GameUi.SunSoft : GameUi.Card, 14f);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.6f : 1.3f, 14f);
                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i])
                    GUI.DrawTexture(new Rect(r.x + 8, r.y + 4, 62, r.height - 8), vehicleIcons[i], ScaleMode.ScaleToFit);
                GameUi.Text(new Rect(r.x + 72, r.y, r.width - 78, r.height), KartRoster.VehicleNames[i], 13, GameUi.Ink, true, TextAnchor.MiddleLeft);
                if (!ModalOpen && GUI.Button(baseR, GUIContent.none, GUIStyle.none)) Choose(GameSession.Driver, i);
            }

            float yc = yv + 160;
            if (GameSession.Vehicle == 0)
            {
                GameUi.Text(new Rect(px, yc, 74, 24), GameLoc.T("차체 색", "ボディカラー"), 14, GameUi.Ink, true);
                for (int i = 0; i < KartRoster.PaintPresets.Length; i++)
                {
                    var r = new Rect(px + 78 + i * 40, yc, 28, 24);
                    Color32 c = KartRoster.PaintPresets[i];
                    bool on = c.r == GameSession.Paint.r && c.g == GameSession.Paint.g && c.b == GameSession.Paint.b;
                    if (on) GameUi.Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), GameUi.Sun, 12f);
                    GameUi.Fill(r, c, 10f);
                    GameUi.Fill(new Rect(r.x + 5, r.y + 3, r.width - 10, 4), new Color(1f, 1f, 1f, .46f), 2f);
                    GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.WithAlpha(GameUi.Cocoa, .55f), on ? 2.2f : 1.2f, 10f);
                    if (!ModalOpen && GUI.Button(r, GUIContent.none, GUIStyle.none)) { GameSession.Paint = c; GameSession.Save(); if (preview) preview.SetBodyColor(c); KartAudio.PlayUiClick(); }
                }
                GameUi.Text(new Rect(px + 78f + KartRoster.PaintPresets.Length * 40f + 8f, yc + 2f, 150, 22), GameLoc.T("↑ ↓ 색상 변경", "↑ ↓ カラー変更"), 11, GameUi.Muted, true);
            }
            else GameUi.BodyText(new Rect(px, yc + 1, pw, 22), GameLoc.T("※ 차체 색상은 1번 [기본 카트] 선택 시 자유롭게 바꿀 수 있어요", "※ ボディカラーは1番 [ベーシックカート] 選択時に自由に変更できます"), 12, GameUi.Muted, true);

            float ys = yc + 30;
            var statR = new Rect(px, ys, pw, 86);
            GameUi.Fill(statR, GameUi.Card, 16f);
            GameUi.Outline(statR, GameUi.CardBorder, 1.5f, 16f);

            int cmpD = hoverDriver >= 0 ? hoverDriver : GameSession.Driver;
            int cmpV = hoverVehicle >= 0 ? hoverVehicle : GameSession.Vehicle;
            bool comparing = cmpD != GameSession.Driver || cmpV != GameSession.Vehicle;
            var cmpStats = KartRoster.For(cmpD, cmpV);
            float[] cmpBars = { KartRoster.SpeedBar(cmpStats), KartRoster.AccelBar(cmpStats), KartRoster.HandlingBar(cmpStats), KartRoster.DriftBar(cmpStats), KartRoster.WeightBar(cmpStats) };
            string[] labels = { GameLoc.T("최고 속도", "最高速度"), GameLoc.T("가속", "加速"), GameLoc.T("핸들링", "ハンドリング"), GameLoc.T("드리프트", "ドリフト"), GameLoc.T("무게", "重さ") };
            Color[] barCols = { GameUi.Coral, GameUi.Sun, GameUi.Mint, GameUi.SkyTop, GameUi.Lavender };

            float halfCol = (statR.width - 36f) * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                int col = i < 3 ? 0 : 1;
                int row = i < 3 ? i : i - 3;
                float bx = statR.x + 14f + col * (halfCol + 14f);
                float by = statR.y + 11f + row * 24f;
                GameUi.Text(new Rect(bx, by, 64f, 22f), labels[i], 13, GameUi.Ink, true);
                GameUi.ComparisonBar(new Rect(bx + 68f, by + 4f, halfCol - 74f, 14f), shownBars[i], comparing ? cmpBars[i] : shownBars[i], barCols[i]);
            }
            var ratingR = new Rect(statR.x + 14f + (halfCol + 14f), statR.y + 57f, halfCol - 6f, 24f);
            if (comparing)
            {
                GameUi.Fill(ratingR, GameUi.SunSoft, 12f);
                GameUi.Outline(ratingR, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.2f, 12f);
                GameUi.Text(ratingR, GameLoc.T("▲ 상승(녹색)   ▼ 하락(산호)", "▲ 上昇(緑)   ▼ 低下(サンゴ)"), 11, GameUi.Ink, true, TextAnchor.MiddleCenter);
            }
            else
            {
                float avg = (shownBars[0] + shownBars[1] + shownBars[2] + shownBars[3]) * 0.25f;
                int score = Mathf.RoundToInt(Mathf.Lerp(68f, 96f, Mathf.Clamp01(avg)));
                GameUi.Fill(ratingR, GameUi.SunSoft, 12f);
                GameUi.Outline(ratingR, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.2f, 12f);
                GameUi.Text(ratingR, GameLoc.T($"★  종합 주행 레이팅   {score}점", $"★  総合走行レーティング   {score}点"), 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
            }

            GameUi.BodyText(new Rect(px, statR.yMax + 10f, pw, 22), GameLoc.T("Tab / LT : 코스 · 규칙 탭 전환", "Tab / LT : コース · ルールタブ切替"), 12, GameUi.Muted, true);
            float yBtn = dIn.yMax - 52f;
            if (GameUi.Button(new Rect(px, yBtn, 198, 50), GameLoc.T("코스 · 규칙 고르기 ›", "コース · ルール選択 ›"), GameUi.MintSoft, GameUi.Ink, 15, true, 24f))
            { garageTab = 1; KartAudio.PlayUiClick(); }
            if (GameUi.ButtonEx(new Rect(px + 210, yBtn, pw - 210, 50), GameLoc.T($"출발하기   ›   {ModeTitle(GameSession.Mode)}", $"スタート   ›   {ModeTitle(GameSession.Mode)}"), GameUi.Sun, GameUi.Ink, 19, true, 26f, focused: !ModalOpen))
                StartRace();
        }

        // --- Drawer Tab 2: Spacious Illustrated 11-Course Postcard Atlas & Race Rules! ---
        void DrawCourseTab(Rect dIn, float px, float pw, CourseCatalog.Course[] courses, CourseCatalog.Course selected, int ci)
        {
            float y0 = dIn.y + 50f;

            var hero = new Rect(px, y0, pw, 72);
            GameUi.Fill(hero, GameUi.SunSoft, 16f);
            GameUi.Outline(hero, GameUi.Cocoa, 1.8f, 16f);
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + selected.id);
            if (symbols[ci])
            {
                var cr = new Rect(hero.x + 10, hero.y + 10, 52, 52);
                GameUi.Fill(cr, GameUi.Cream, 10f);
                GUI.DrawTexture(new Rect(cr.x + 2, cr.y + 2, 48, 48), symbols[ci], ScaleMode.ScaleToFit);
            }
            int stars = CourseStars(selected.id);
            string starTxt = new string('★', stars) + new string('☆', 3 - stars);
            GameUi.Text(new Rect(hero.x + 70, hero.y + 8, 310, 26), $"{ci + 1:00}  {selected.DisplayName}", 19, GameUi.Ink, true);
            GameUi.Chip(new Rect(hero.xMax - 156, hero.y + 10, 144, 24), $"{starTxt} · {selected.lengthMetres:0}m", GameUi.Cream, GameUi.Ink, 12);
            GameUi.BodyText(new Rect(hero.x + 70, hero.y + 38, hero.width - 84, 24), DrivingTip(selected.id), 13, GameUi.Muted, true);

            if (GameSession.Course == "course10" &&
                GameUi.Button(new Rect(hero.xMax - 116, hero.y + 38, 104, 26), GameSession.ForestMist ? GameLoc.T("안개 켜짐", "霧 ON") : GameLoc.T("안개 꺼짐", "霧 OFF"),
                    GameSession.ForestMist ? GameUi.Mint : GameUi.Card, GameUi.Ink, 11, true, 12f))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }

            float yg = y0 + 80;
            float cPop = Mathf.Clamp01((Time.unscaledTime - coursePopAt) / 0.24f);
            const int Cols = 4;
            float gap = 8f, cw = (pw - gap * (Cols - 1)) / Cols, ch = 88f;
            for (int i = 0; i < courses.Length; i++)
            {
                int row = i / Cols, col = i % Cols;
                var baseR = new Rect(px + col * (cw + gap), yg + row * (ch + gap), cw, ch);
                bool on = GameSession.Course == courses[i].id;
                bool hov = !ModalOpen && baseR.Contains(Event.current.mousePosition);
                float sc = (on && cPop < 1f) ? Mathf.Lerp(0.90f, 1f, UiEase.OutBack(cPop)) : hov ? 1.03f : 1f;
                var r = ScaleCentered(baseR, sc);

                if (!sceneries[i]) sceneries[i] = Resources.Load<Texture2D>("Scenery/" + courses[i].id);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);

                if (on || hov) GameUi.Fill(new Rect(r.x + 2, r.y + 4, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, .18f), 14f);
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
                int cs = CourseStars(courses[i].id);
                var stR = new Rect(thumbR.xMax - (14 + cs * 9), thumbR.yMax - 17, 11 + cs * 9, 15);
                GameUi.Fill(stR, GameUi.WithAlpha(GameUi.Cocoa, 0.72f), 7f);
                GameUi.Text(stR, new string('★', cs), 9, GameUi.Sun, true, TextAnchor.MiddleCenter);
                if (GameSession.BestLap(courses[i].id) > 0f && GameUi.TrophyGold)
                    DrawTrophyMedallion(new Rect(thumbR.xMax - 24, thumbR.y + 3, 21, 21));

                GameUi.Text(new Rect(r.x + 4, r.yMax - 23, r.width - 8, 21), $"{i + 1:00} {ShortCourseName(courses[i].id)}", 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Outline(r, on ? GameUi.Cocoa : GameUi.CardBorder, on ? 2.8f : 1.4f, 14f);

                if (!ModalOpen && GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                { GameSession.Course = courses[i].id; coursePopAt = Time.unscaledTime; GameSession.Save(); KartAudio.PlayUiSelect(); }
            }

            // The last cell of the 4 x 3 course grid is a rule, separate from
            // both the thumbnail targets and the forest mist button.
            int rows = Mathf.CeilToInt((courses.Length + 1f) / Cols);
            var rule = new Rect(px + (Cols-1)*(cw+gap), yg + (rows-1)*(ch+gap), cw, ch);
            if (CourseFallToggle.Draw(rule, selected.id, GameSession.FallsFor(selected.id), !ModalOpen))
                ToggleCourseFalls();

            float yo = yg + rows * (ch + gap) + 10f;
            GameUi.Fill(new Rect(px, yo - 6f, pw, 1.5f), GameUi.WithAlpha(GameUi.Cocoa, 0.22f));
            if (GameSession.Mode != GameMode.Online)
            {
                GameUi.Text(new Rect(px, yo, 64, 34), GameLoc.T("바퀴 수", "周回数"), 14, GameUi.Ink, true);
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
                    string label = i == 3 ? GameLoc.T("타임어택", "タイムアタック") : CpuName(i);
                    if (GameUi.Button(new Rect(px + 266 + i * 77, yo + 1, 72, 32), label, on ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 12, true, 14f))
                    {
                        if (i == 3) GameSession.Mode = GameMode.TimeAttack;
                        else { GameSession.CpuLevel = i; if (GameSession.Mode == GameMode.TimeAttack) GameSession.Mode = GameMode.Solo; }
                        GameSession.Save(); KartAudio.PlayUiClick();
                    }
                }
            }
            else GameUi.BodyText(new Rect(px, yo + 4, pw, 26), GameLoc.T("다음 화면에서 온라인 방을 만들거나 참가 코드로 합류합니다", "次の画面でオンラインルームを作成するか、参加コードで合流します"), 13, GameUi.Muted, true);

            string courseHint = GameLoc.T("◀ ▶ / Z X : 코스 선택 · Tab / LT : 탭 전환 · Enter : 출발하기", "◀ ▶ / Z X : コース選択 · Tab / LT : タブ切替 · Enter : スタート");
            if (GameSession.Course == "course10") courseHint += GameSession.ForestMist ? GameLoc.T(" · F : 안개 끄기", " · F : 霧 OFF") : GameLoc.T(" · F : 안개 켜기", " · F : 霧 ON");
            GameUi.BodyText(new Rect(px, yo + 40f, pw, 22), courseHint, 12, GameUi.Muted, true);
            float yBtn = dIn.yMax - 52f;
            if (GameUi.Button(new Rect(px, yBtn, 168, 50), GameLoc.T("‹ 카트 꾸미기", "‹ カスタマイズ"), GameUi.Cream, GameUi.Ink, 15, true, 24f))
            { garageTab = 0; KartAudio.PlayUiClick(); }
            if (GameUi.ButtonEx(new Rect(px + 180, yBtn, pw - 180, 50), GameLoc.T($"출발하기   ›   {ModeTitle(GameSession.Mode)}", $"スタート   ›   {ModeTitle(GameSession.Mode)}"), GameUi.Sun, GameUi.Ink, 20, true, 26f, focused: !ModalOpen))
                StartRace();
        }

        static Rect ScaleCentered(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        // ------------------------------------------------------------------ 4) 4-Tab Interactive Storybook Encyclopedia (종합 도감)
        void DrawEncyclopediaModal()
        {
            var r = new Rect(100, 34, 1080, 656);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);
            var cIn = GameUi.CardContentRect(r, 6f);

            GameUi.DrawRibbon(new Rect(r.center.x - 224, r.y - 16, 448, 54), GameLoc.T("★  동화 레이싱 종합 도감  ★", "★  絵本レーシング総合図鑑  ★"), 21);

            GameUi.BodyText(new Rect(cIn.x + 6f, cIn.y + 4, 430, 24), GameLoc.T("Q / E 탭 전환  ·  ◀ ▶ 항목 이동  ·  Enter 결정  ·  Space 미리듣기", "Q / E タブ切替  ·  ◀ ▶ 項目移動  ·  Enter 決定  ·  Space 試聴"), 12, GameUi.Muted, true);
            if (GameUi.Button(new Rect(cIn.xMax - 236, cIn.y - 2, 134, 34), GameLoc.T("조작법 안내 ›", "操作方法案内 ›"), GameUi.MintSoft, GameUi.Ink, 13, true, 17f))
            { showItemGuide = false; showControls = true; KartAudio.PlayUiClick(); }
            if (GameUi.Button(new Rect(cIn.xMax - 92, cIn.y - 2, 92, 34), GameLoc.T("닫기", "閉じる"), GameUi.Sun, GameUi.Ink, 15, true, 17f))
            { showItemGuide = false; KartAudio.PlayUiBack(); }

            // 4 Segmented Category Tabs
            string[] tabLabels = { GameLoc.T("★  아이템 (7)", "★  アイテム (7)"), GameLoc.T($"☺  캐릭터 ({KartRoster.DriverNames.Length})", $"☺  キャラ ({KartRoster.DriverNames.Length})"), GameLoc.T($"◈  탈것 ({KartRoster.VehicleNames.Length})", $"◈  マシン ({KartRoster.VehicleNames.Length})"), GameLoc.T($"✦  코스 맵 ({CourseCatalog.Courses.Length})", $"✦  コース ({CourseCatalog.Courses.Length})") };
            Color[] tabCols = { GameUi.Sun, GameUi.Berry, GameUi.Mint, GameUi.SkyTop };
            float tabY = cIn.y + 38f, tabGap = 10f, tabW = (cIn.width - tabGap * 3f) * 0.25f;
            for (int t = 0; t < 4; t++)
            {
                bool on = guideTab == t;
                var tr = new Rect(cIn.x + t * (tabW + tabGap), tabY, tabW, 40f);
                if (GameUi.Button(tr, tabLabels[t], on ? tabCols[t] : GameUi.Cream, GameUi.Ink, 15, true, 20f) && !on)
                {
                    guideTab = t;
                    KartAudio.PlayUiClick();
                }
            }

            var body = new Rect(cIn.x, tabY + 50f, cIn.width, cIn.yMax - (tabY + 50f));
            switch (guideTab)
            {
                case 0: DrawGuideItemsTab(body); break;
                case 1: DrawGuideDriversTab(body); break;
                case 2: DrawGuideVehiclesTab(body); break;
                case 3: DrawGuideCoursesTab(body); break;
            }
        }

        // Tab 0: Star-Candy Item Encyclopedia (7 items + Dual-Slot Tip Card)
        void DrawGuideItemsTab(Rect body)
        {
            GameUi.BodyText(new Rect(body.x, body.y, body.width, 22),
                GameLoc.T("별사탕 상자를 통과하면 순위에 맞춘 아이템이 룰렛으로 뽑혀요!  주 슬롯 + 예비 슬롯 최대 2개 보관 가능!", "こんぺいとうボックスを通過すると順位に応じたアイテムがルーレットで出ます！メイン＋予備で最大2個保持可能！"), 13, GameUi.Muted, true);

            Course03Item[] order = { Course03Item.Dash, Course03Item.TripleDash, Course03Item.Bubble, Course03Item.Honey, Course03Item.Balloon, Course03Item.Rocket, Course03Item.Cloud };
            float startY = body.y + 28f;
            float colW = (body.width - 14f) * 0.5f, rowH = 108f;
            for (int i = 0; i < order.Length; i++)
            {
                var item = order[i];
                int col = i % 2, row = i / 2;
                var card = new Rect(body.x + col * (colW + 14f), startY + row * (rowH + 10f), colW, rowH);
                GameUi.Fill(card, GameUi.Card, 18f);
                GameUi.Outline(card, GameUi.WithAlpha(GameUi.Cocoa, 0.65f), 1.8f, 18f);

                var iconBox = new Rect(card.x + 12, card.y + 14, 80, 80);
                GameUi.Fill(new Rect(iconBox.x + 6, iconBox.y + 6, 68, 68), GameUi.Cream, 14f);
                var tex = Course03ItemIcons.Get(item);
                if (tex) GUI.DrawTexture(new Rect(iconBox.x + 12, iconBox.y + 12, 56, 56), tex, ScaleMode.ScaleToFit, true);
                if (GameUi.SlotFrame) GUI.DrawTexture(iconBox, GameUi.SlotFrame, ScaleMode.StretchToFill, true);

                GameUi.Text(new Rect(card.x + 104, card.y + 12, 184, 26), Course03Drive.ItemNames[(int)item], 18, GameUi.Ink, true);
                GameUi.Chip(new Rect(card.xMax - 120, card.y + 12, 108, 24), Course03ItemIcons.DropBand(item), Course03ItemIcons.DropColor(item), GameUi.Ink, 11);
                GameUi.WrappedText(new Rect(card.x + 104, card.y + 42, card.width - 118, 56), Course03ItemIcons.Describe(item), 13, GameUi.Muted);
            }

            var tipCard = new Rect(body.x + (colW + 14f), startY + 3 * (rowH + 10f), colW, rowH);
            GameUi.Fill(tipCard, GameUi.SunSoft, 18f);
            GameUi.Outline(tipCard, GameUi.Cocoa, 2f, 18f);
            var qTex = Course03ItemIcons.Mystery();
            if (qTex) GUI.DrawTexture(new Rect(tipCard.x + 12, tipCard.y + 14, 80, 80), qTex, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(tipCard.x + 104, tipCard.y + 12, tipCard.width - 116, 26), GameLoc.T("듀얼 슬롯 & 바로 멈추기 팁!", "デュアルスロット＆即決定のコツ！"), 17, GameUi.Ink, true);
            GameUi.WrappedText(new Rect(tipCard.x + 104, tipCard.y + 42, tipCard.width - 118, 56),
                GameLoc.T("주 슬롯을 쓰면 예비 슬롯이 자동으로 올라와요.\n룰렛이 돌 때 아이템 키를 한 번 더 누르면 바로 멈춰요!", "メインスロットを使うと予備スロットが自動で繰り上がります。\nルーレット中にアイテムキーをもう一度押すと即決定できます！"), 13, GameUi.Ink);
        }

        // Tab 1: Character Storybook Dossier (2x2 Portrait Grid + Profile, Stats & Waiting Room 6 Emotes!)
        void DrawGuideDriversTab(Rect body)
        {
            float leftW = 412f, gap = 16f, rightW = body.width - leftW - gap;

            // Left: 2x3 Character Portrait Grid
            int dc = KartRoster.DriverNames.Length;
            GameUi.Text(new Rect(body.x, body.y, 240, 22), GameLoc.T($"드라이버 목록 ({dc}명)", $"ドライバー一覧 ({dc}人)"), 15, GameUi.Ink, true);
            GameUi.BodyText(new Rect(body.x + leftW - 170, body.y, 170, 22), GameLoc.T("Space 목소리 · Enter 선택", "Space ボイス · Enter 選択"), 12, GameUi.Muted, true, TextAnchor.MiddleRight);

            float cw = (leftW - 12f) * 0.5f, ch = 138f;
            for (int i = 0; i < dc; i++)
            {
                int col = i % 2, row = i / 2;
                var baseR = new Rect(body.x + col * (cw + 12f), body.y + 28f + row * (ch + 10f), cw, ch);
                bool sel = guideDriver == i;
                bool eq = GameSession.Driver == i;
                bool hov = baseR.Contains(Event.current.mousePosition);
                var card = ScaleCentered(baseR, hov && !sel ? 1.02f : 1f);

                Color fill = sel ? Color.Lerp(GameUi.DriverPastels[i % GameUi.DriverPastels.Length], Color.white, 0.50f) : hov ? GameUi.SunSoft : GameUi.Card;
                if (sel) GameUi.Fill(new Rect(card.x + 2, card.y + 4, card.width - 2, card.height), GameUi.WithAlpha(GameUi.Cocoa, 0.18f), 16f);
                GameUi.Fill(card, fill, 16f);
                GameUi.Outline(card, sel ? GameUi.Cocoa : GameUi.CardBorder, sel ? 2.8f : 1.5f, 16f);

                if (eq)
                {
                    var eqR = new Rect(card.xMax - 60f, card.y + 6f, 52f, 18f);
                    GameUi.Fill(eqR, GameUi.Mint, 9f);
                    GameUi.Outline(eqR, GameUi.Cocoa, 1.2f, 9f);
                    GameUi.Text(eqR, GameLoc.T("장착 중", "選択中"), 10, GameUi.Ink, true, TextAnchor.MiddleCenter);
                }

                GameUi.DrawDriverPortrait(new Rect(card.center.x - 36f, card.y + 10f, 72f, 72f), i, sel ? GameUi.Cocoa : GameUi.CardBorder, true);
                GameUi.Text(new Rect(card.x + 6, card.y + 86f, card.width - 12, 22), KartRoster.DriverNames[i], 16, GameUi.Ink, true, TextAnchor.MiddleCenter);

                var tagR = new Rect(card.center.x - 42f, card.yMax - 26f, 84f, 20f);
                GameUi.Fill(tagR, sel ? GameUi.Cream : Color.Lerp(GameUi.DriverPastels[i % GameUi.DriverPastels.Length], Color.white, 0.56f), 10f);
                GameUi.Outline(tagR, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.2f, 10f);
                GameUi.Text(tagR, DriverShortTraits[i], 11, GameUi.Ink, true, TextAnchor.MiddleCenter);

                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                {
                    guideDriver = i;
                    activeEmoteIdx = -1;
                    KartAudio.PlayUiSelect();
                    KartAudio.PlayDriverVoice(i, "idle", 1, 0.35f);
                }
            }

            GameUi.BodyText(new Rect(body.x, body.yMax - 24f, leftW, 22f),
                GameLoc.T("※ 캐릭터의 주행 성향이 기본 속도와 코너링을 결정해요!", "※ キャラクターの特性が基本速度とコーナリングを決めます！"), 12, GameUi.Muted, true);

            // Right: Character Dossier Detail Panel
            int d = Mathf.Clamp(guideDriver, 0, dc - 1);
            var det = new Rect(body.x + leftW + gap, body.y, rightW, body.height);
            GameUi.Fill(det, GameUi.Card, 20f);
            GameUi.Outline(det, GameUi.Cocoa, 1.8f, 20f);

            float ix = det.x + 18f, iw = det.width - 36f, iy = det.y + 14f;

            // Hero Header: Sunburst Portrait + Identity + Bio
            GameUi.DrawRotatingSunburst(new Vector2(ix + 54f, iy + 58f), 74f, GameUi.WithAlpha(GameUi.DriverPastels[d], 0.45f), 10f);
            GameUi.DrawDriverPortrait(new Rect(ix, iy + 4f, 108f, 108f), d, GameUi.Cocoa, true);

            GameUi.Text(new Rect(ix + 124f, iy + 2f, 220f, 34f), KartRoster.DriverNames[d], 26, GameUi.Ink, true);
            GameUi.Chip(new Rect(ix + iw - 178f, iy + 6f, 178f, 26f), KartRoster.DriverNotes[d],
                Color.Lerp(GameUi.DriverPastels[d], Color.white, 0.35f), GameUi.Ink, 12);
            GameUi.WrappedText(new Rect(ix + 124f, iy + 40f, iw - 124f, 76f), DriverBios[d], 13, GameUi.Ink);

            // Stats Box (comparing equipped driver vs inspected driver on Basic Kart)
            var statBox = new Rect(ix, iy + 124f, iw, 114f);
            GameUi.Fill(statBox, GameUi.Cream, 16f);
            GameUi.Outline(statBox, GameUi.CardBorder, 1.4f, 16f);

            bool diffDriver = d != GameSession.Driver;
            GameUi.Text(new Rect(statBox.x + 14f, statBox.y + 8f, statBox.width - 28f, 20f),
                diffDriver ? GameLoc.T($"기본 주행 능력치  (현재 [{KartRoster.DriverNames[GameSession.Driver]}] 대비 비교)", $"基本走行性能  (現在 [{KartRoster.DriverNames[GameSession.Driver]}] と比較)") : GameLoc.T("기본 주행 능력치  (기본 카트 기준)", "基本走行性能  (ベーシックカート基準)"),
                13, GameUi.Muted, true);

            var curS = KartRoster.For(GameSession.Driver, 0);
            var tgtS = KartRoster.For(d, 0);
            float[] baseVals = { KartRoster.SpeedBar(curS), KartRoster.AccelBar(curS), KartRoster.HandlingBar(curS), KartRoster.DriftBar(curS), KartRoster.WeightBar(curS) };
            float[] tgtVals = { KartRoster.SpeedBar(tgtS), KartRoster.AccelBar(tgtS), KartRoster.HandlingBar(tgtS), KartRoster.DriftBar(tgtS), KartRoster.WeightBar(tgtS) };
            string[] sLabels = { GameLoc.T("최고 속도", "最高速度"), GameLoc.T("가속", "加速"), GameLoc.T("핸들링", "ハンドリング"), GameLoc.T("드리프트", "ドリフト"), GameLoc.T("무게", "重さ") };
            Color[] sCols = { GameUi.Coral, GameUi.Sun, GameUi.Mint, GameUi.SkyTop, GameUi.Lavender };

            float halfW = (statBox.width - 38f) * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                int col = i < 3 ? 0 : 1, row = i < 3 ? i : i - 3;
                float bx = statBox.x + 14f + col * (halfW + 14f);
                float by = statBox.y + 32f + row * 25f;
                GameUi.Text(new Rect(bx, by, 62f, 20f), sLabels[i], 13, GameUi.Ink, true);
                GameUi.ComparisonBar(new Rect(bx + 66f, by + 3f, halfW - 70f, 14f), diffDriver ? baseVals[i] : tgtVals[i], tgtVals[i], sCols[i]);
            }
            var recR = new Rect(statBox.x + 14f + halfW + 14f, statBox.y + 80f, halfW - 4f, 24f);
            GameUi.Fill(recR, GameUi.SunSoft, 12f);
            GameUi.Outline(recR, GameUi.WithAlpha(GameUi.Cocoa, 0.50f), 1.1f, 12f);
            GameUi.Text(recR, GameLoc.T($"추천 탈것: {DriverRecommendedVehicles[d]}", $"おすすめマシン: {DriverRecommendedVehicles[d]}"), 11, GameUi.Ink, true, TextAnchor.MiddleCenter);

            // Waiting Room 6-Key Emotes Showcase (directly from LobbyEmotes!)
            var emBox = new Rect(ix, iy + 248f, iw, 174f);
            GameUi.Fill(emBox, GameUi.SunSoft, 16f);
            GameUi.Outline(emBox, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.5f, 16f);
            GameUi.Text(new Rect(emBox.x + 14f, emBox.y + 8f, emBox.width - 28f, 22f),
                GameLoc.T("★  대기방 전용 리액션 6종  (클릭하면 반응 목소리를 들을 수 있어요!)", "★  待機室専用リアクション6種  (クリックでボイスを試聴できます！)"), 13, GameUi.Ink, true);

            float ew = (emBox.width - 28f - 16f) / 3f, eh = 60f;
            for (int k = 0; k < LobbyEmotes.Keys; k++)
            {
                var em = LobbyEmotes.Get(d, k);
                int col = k % 3, row = k / 3;
                var er = new Rect(emBox.x + 14f + col * (ew + 8f), emBox.y + 36f + row * (eh + 8f), ew, eh);
                bool activeEm = activeEmoteIdx == k && Time.unscaledTime - activeEmoteAt < 1.1f;
                bool hov = er.Contains(Event.current.mousePosition);
                bool kbSel = guideEmote == k;
                GameUi.Fill(er, activeEm ? GameUi.Sun : kbSel ? GameUi.SunSoft : hov ? GameUi.Cream : GameUi.WithAlpha(GameUi.Cream, 0.92f), 12f);
                GameUi.Outline(er, activeEm || kbSel ? GameUi.Cocoa : GameUi.CardBorder, activeEm || kbSel ? 2.2f : 1.3f, 12f);
                GameUi.Text(new Rect(er.x + 8f, er.y + 6f, er.width - 30f, 22f), $"{k + 1}. {em.label}", 14, GameUi.Ink, true);
                GameUi.Text(new Rect(er.xMax - 22f, er.y + 6f, 16f, 20f), "♪", 12, activeEm ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleRight);
                GameUi.BodyText(new Rect(er.x + 8f, er.y + 31f, er.width - 16f, 22f), $"\"{em.ActiveLine}\"", 12, GameUi.Muted, true);
                if (GUI.Button(er, GUIContent.none, GUIStyle.none))
                {
                    activeEmoteIdx = k;
                    activeEmoteAt = Time.unscaledTime;
                    KartAudio.PlayUiClick();
                    KartAudio.PlayDriverVoice(d, EmoteVoiceTags[k % EmoteVoiceTags.Length], 1, 0.25f);
                }
            }

            // Bottom Action Row
            float btnY = det.yMax - 62f;
            if (GameUi.Button(new Rect(ix, btnY, 174f, 46f), GameLoc.T("♪  목소리 듣기", "♪  ボイスを聴く"), GameUi.Cream, GameUi.Ink, 15, true, 22f))
            {
                KartAudio.PlayDriverVoice(d, "win", 1, 0.2f);
                KartAudio.PlayUiClick();
            }
            if (GameSession.Driver == d)
            {
                if (GameUi.Button(new Rect(ix + 186f, btnY, iw - 186f, 46f), GameLoc.T("✓  현재 출전 중인 캐릭터 · 차고로 이동 ›", "✓  現在出場中のキャラ · ガレージへ ›"), GameUi.MintSoft, GameUi.Ink, 15, true, 22f))
                    EnterGarageWithMode(GameSession.Mode, 0);
            }
            else
            {
                if (GameUi.ButtonEx(new Rect(ix + 186f, btnY, iw - 186f, 46f), GameLoc.T($"★  [{KartRoster.DriverNames[d]}] 캐릭터로 선택하기", $"★  [{KartRoster.DriverNames[d]}] を選択する"), GameUi.Sun, GameUi.Ink, 17, true, 23f, focused: true))
                {
                    Choose(d, GameSession.Vehicle);
                    ShowToast(GameLoc.T($"★  {KartRoster.DriverNames[d]} 선택 완료!", $"★  {KartRoster.DriverNames[d]} を選択しました！"));
                }
            }
        }

        // Tab 2: Vehicle Showroom Dossier (2x4 Grid + Illustrated Pedestal, Lore, Paint Swatches & Stat Comparison!)
        void DrawGuideVehiclesTab(Rect body)
        {
            float leftW = 468f, gap = 16f, rightW = body.width - leftW - gap;

            GameUi.Text(new Rect(body.x, body.y, 240, 22), GameLoc.T($"탈것 컬렉션 ({KartRoster.VehicleNames.Length}종)", $"マシンコレクション ({KartRoster.VehicleNames.Length}種)"), 15, GameUi.Ink, true);
            GameUi.BodyText(new Rect(body.x + leftW - 150, body.y, 150, 22), GameLoc.T("◀ ▶ 항목 이동", "◀ ▶ 項目移動"), 12, GameUi.Muted, true, TextAnchor.MiddleRight);

            float cw = (leftW - 10f) * 0.5f, ch = 84f;
            for (int i = 0; i < KartRoster.VehicleNames.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var baseR = new Rect(body.x + col * (cw + 10f), body.y + 28f + row * (ch + 8f), cw, ch);
                bool sel = guideVehicle == i;
                bool eq = GameSession.Vehicle == i;
                bool hov = baseR.Contains(Event.current.mousePosition);
                var card = ScaleCentered(baseR, hov && !sel ? 1.02f : 1f);

                if (sel) GameUi.Fill(new Rect(card.x + 2, card.y + 4, card.width - 2, card.height), GameUi.WithAlpha(GameUi.Cocoa, 0.16f), 14f);
                GameUi.Fill(card, sel ? GameUi.MintSoft : hov ? GameUi.SunSoft : GameUi.Card, 14f);
                GameUi.Outline(card, sel ? GameUi.Cocoa : GameUi.CardBorder, sel ? 2.6f : 1.4f, 14f);

                if (vehicleIcons != null && i < vehicleIcons.Length && vehicleIcons[i])
                    GUI.DrawTexture(new Rect(card.x + 8f, card.y + 14f, 74f, 62f), vehicleIcons[i], ScaleMode.ScaleToFit);

                if (eq)
                {
                    var eqR = new Rect(card.x + 6f, card.y + 4f, 36f, 15f);
                    GameUi.Fill(eqR, GameUi.Sun, 7f);
                    GameUi.Outline(eqR, GameUi.Cocoa, 1.1f, 7f);
                    GameUi.Text(eqR, GameLoc.T("장착", "装備"), 10, GameUi.Ink, true, TextAnchor.MiddleCenter);
                }

                float tx = card.x + 88f, tw = card.width - 94f;
                GameUi.Text(new Rect(tx, card.y + 8f, tw, 22f), $"{i + 1}. {KartRoster.VehicleNames[i]}", 14, GameUi.Ink, true);
                GameUi.BodyText(new Rect(tx, card.y + 32f, tw, 18f), KartRoster.VehicleKinds[i], 11, GameUi.Muted, true);

                var tagR = new Rect(tx, card.yMax - 25f, Mathf.Min(tw, 90f), 18f);
                GameUi.Fill(tagR, sel ? GameUi.Cream : GameUi.SunSoft, 9f);
                GameUi.Outline(tagR, GameUi.WithAlpha(GameUi.Cocoa, 0.45f), 1.1f, 9f);
                GameUi.Text(tagR, VehicleTags[i], 10, GameUi.Ink, true, TextAnchor.MiddleCenter);

                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                {
                    guideVehicle = i;
                    KartAudio.PlayUiSelect();
                }
            }

            // Right: Vehicle Showroom Detail Card
            int v = Mathf.Clamp(guideVehicle, 0, KartRoster.VehicleNames.Length - 1);
            var det = new Rect(body.x + leftW + gap, body.y, rightW, body.height);
            GameUi.Fill(det, GameUi.Card, 20f);
            GameUi.Outline(det, GameUi.Cocoa, 1.8f, 20f);

            float ix = det.x + 18f, iw = det.width - 36f, iy = det.y + 14f;

            // Sunlit Illustrated Showroom Pedestal
            var ped = new Rect(ix, iy, iw, 158f);
            GameUi.Fill(ped, GameUi.Sky, 18f);
            GameUi.Fill(new Rect(ped.x + 2, ped.yMax - 50f, ped.width - 4, 48f), GameUi.Meadow, 14f);
            GameUi.DrawRotatingSunburst(new Vector2(ped.center.x, ped.center.y - 6f), 82f, GameUi.WithAlpha(GameUi.SunSoft, 0.72f), 8f);
            if (shadow) GUI.DrawTexture(new Rect(ped.center.x - 100f, ped.yMax - 44f, 200f, 28f), shadow);
            if (vehicleIcons != null && v < vehicleIcons.Length && vehicleIcons[v])
                GUI.DrawTexture(new Rect(ped.center.x - 104f, ped.y + 8f, 208f, 132f), vehicleIcons[v], ScaleMode.ScaleToFit);
            GameUi.Outline(ped, GameUi.Cocoa, 1.8f, 18f);

            GameUi.Chip(new Rect(ped.x + 12f, ped.y + 10f, 96f, 24f), KartRoster.VehicleKinds[v], GameUi.Cream, GameUi.Ink, 12);
            GameUi.Chip(new Rect(ped.xMax - 82f, ped.y + 10f, 70f, 24f), $"NO.{v + 1:00}", GameUi.Sun, GameUi.Ink, 12);

            if (v == 0)
            {
                // Live interactive paint preview swatches for Basic Kart!
                for (int c = 0; c < KartRoster.PaintPresets.Length; c++)
                {
                    var sw = new Rect(ped.xMax - 22f - (7 - c) * 24f, ped.yMax - 28f, 18f, 18f);
                    Color32 col = KartRoster.PaintPresets[c];
                    bool onC = col.r == GameSession.Paint.r && col.g == GameSession.Paint.g && col.b == GameSession.Paint.b;
                    if (onC) GameUi.Fill(new Rect(sw.x - 2, sw.y - 2, sw.width + 4, sw.height + 4), GameUi.Sun, 11f);
                    GameUi.Fill(sw, col, 9f);
                    GameUi.Outline(sw, GameUi.Cocoa, onC ? 1.8f : 1.1f, 9f);
                    if (GUI.Button(sw, GUIContent.none, GUIStyle.none))
                    {
                        GameSession.Paint = col; GameSession.Save(); if (preview) preview.SetBodyColor(col);
                        KartAudio.PlayUiClick();
                        ShowToast(GameLoc.T("★  기본 카트 차체 색상이 변경되었어요!", "★  ベーシックカートのカラーを変更しました！"));
                    }
                }
            }

            // Title, Weight Class & Handling Lore
            var curS = KartRoster.For(GameSession.Driver, GameSession.Vehicle);
            var tgtS = KartRoster.For(GameSession.Driver, v);
            GameUi.Text(new Rect(ix, ped.yMax + 10f, 280f, 32f), KartRoster.VehicleNames[v], 24, GameUi.Ink, true);
            GameUi.Chip(new Rect(ix + iw - 178f, ped.yMax + 13f, 82f, 24f), WeightClassLabel(tgtS.weight), GameUi.SunSoft, GameUi.Ink, 11);
            GameUi.Chip(new Rect(ix + iw - 90f, ped.yMax + 13f, 90f, 24f), VehicleTags[v], GameUi.MintSoft, GameUi.Ink, 11);
            GameUi.WrappedText(new Rect(ix, ped.yMax + 46f, iw, 54f), VehicleBios[v], 13, GameUi.Muted);

            // 5-Row Full-Width Stat Comparison Box
            var statBox = new Rect(ix, ped.yMax + 102f, iw, 158f);
            GameUi.Fill(statBox, GameUi.Cream, 16f);
            GameUi.Outline(statBox, GameUi.CardBorder, 1.4f, 16f);

            bool diffVeh = v != GameSession.Vehicle;
            GameUi.Text(new Rect(statBox.x + 14f, statBox.y + 8f, statBox.width - 28f, 20f),
                diffVeh ? GameLoc.T($"주행 성능 비교  ({KartRoster.DriverNames[GameSession.Driver]} 탑승 · 현재 [{KartRoster.VehicleNames[GameSession.Vehicle]}] 대비)", $"走行性能比較  ({KartRoster.DriverNames[GameSession.Driver]} 搭乗 · 現在 [{KartRoster.VehicleNames[GameSession.Vehicle]}] と比較)")
                        : GameLoc.T($"주행 성능  ({KartRoster.DriverNames[GameSession.Driver]} 탑승 기준)", $"走行性能  ({KartRoster.DriverNames[GameSession.Driver]} 搭乗基準)"),
                12, GameUi.Muted, true);

            float[] baseVals = { KartRoster.SpeedBar(curS), KartRoster.AccelBar(curS), KartRoster.HandlingBar(curS), KartRoster.DriftBar(curS), KartRoster.WeightBar(curS) };
            float[] tgtVals = { KartRoster.SpeedBar(tgtS), KartRoster.AccelBar(tgtS), KartRoster.HandlingBar(tgtS), KartRoster.DriftBar(tgtS), KartRoster.WeightBar(tgtS) };
            string[] sLabels = { GameLoc.T("최고 속도", "最高速度"), GameLoc.T("가속", "加速"), GameLoc.T("핸들링", "ハンドリング"), GameLoc.T("드리프트", "ドリフト"), GameLoc.T("무게", "重さ") };
            Color[] sCols = { GameUi.Coral, GameUi.Sun, GameUi.Mint, GameUi.SkyTop, GameUi.Lavender };

            for (int i = 0; i < 5; i++)
            {
                float by = statBox.y + 32f + i * 24f;
                GameUi.Text(new Rect(statBox.x + 14f, by, 72f, 20f), sLabels[i], 13, GameUi.Ink, true);
                GameUi.ComparisonBar(new Rect(statBox.x + 92f, by + 3f, statBox.width - 156f, 14f), diffVeh ? baseVals[i] : tgtVals[i], tgtVals[i], sCols[i]);
                int pct = Mathf.RoundToInt(Mathf.Lerp(40f, 100f, Mathf.Clamp01(tgtVals[i])));
                GameUi.Text(new Rect(statBox.xMax - 56f, by, 44f, 20f), $"{pct}", 13, GameUi.Ink, true, TextAnchor.MiddleRight);
            }

            // Bottom Action Row
            float btnY = det.yMax - 60f;
            if (GameSession.Vehicle == v)
            {
                if (GameUi.Button(new Rect(ix, btnY, iw, 46f), GameLoc.T("✓  현재 장착 중인 탈것 · 차고로 이동 ›", "✓  現在装備中のマシン · ガレージへ ›"), GameUi.MintSoft, GameUi.Ink, 16, true, 22f))
                    EnterGarageWithMode(GameSession.Mode, 0);
            }
            else
            {
                if (GameUi.ButtonEx(new Rect(ix, btnY, iw, 46f), GameLoc.T($"★  [{KartRoster.VehicleNames[v]}] 탈것으로 바로 장착하기", $"★  [{KartRoster.VehicleNames[v]}] を装備する"), GameUi.Sun, GameUi.Ink, 17, true, 23f, focused: true))
                {
                    Choose(GameSession.Driver, v);
                    ShowToast(GameLoc.T($"★  {KartRoster.VehicleNames[v]} 장착 완료!", $"★  {KartRoster.VehicleNames[v]} を装備しました！"));
                }
            }
        }

        // Tab 3: 11-Course World Atlas (3x4 Illustrated Postcard Grid + Scenery Dossier, Strategy & Best Records!)
        void DrawGuideCoursesTab(Rect body)
        {
            var courses = CourseCatalog.Courses;
            int cleared = CountClearedCourses();
            float leftW = 472f, gap = 16f, rightW = body.width - leftW - gap;

            GameUi.Text(new Rect(body.x, body.y, 240, 22), GameLoc.T("동화 코스 맵 (11개)", "絵本コースマップ (11個)"), 15, GameUi.Ink, true);
            GameUi.BodyText(new Rect(body.x + leftW - 180, body.y, 180, 22), GameLoc.T($"완주 기록  {cleared} / {courses.Length}", $"走破記録  {cleared} / {courses.Length}"), 12, GameUi.Muted, true, TextAnchor.MiddleRight);

            const int Cols = 3;
            float cg = 8f, cw = (leftW - cg * (Cols - 1)) / Cols, ch = 110f;
            for (int i = 0; i < courses.Length; i++)
            {
                int col = i % Cols, row = i / Cols;
                var baseR = new Rect(body.x + col * (cw + cg), body.y + 28f + row * (ch + cg), cw, ch);
                bool sel = guideCourse == i;
                bool hov = baseR.Contains(Event.current.mousePosition);
                var r = ScaleCentered(baseR, hov && !sel ? 1.02f : 1f);

                if (!sceneries[i]) sceneries[i] = Resources.Load<Texture2D>("Scenery/" + courses[i].id);
                if (!symbols[i]) symbols[i] = Resources.Load<Texture2D>("Symbols/" + courses[i].id);

                if (sel) GameUi.Fill(new Rect(r.x + 2, r.y + 4, r.width - 2, r.height), GameUi.WithAlpha(GameUi.Cocoa, 0.18f), 14f);
                GameUi.Fill(r, sel ? GameUi.Sun : GameUi.Cream, 14f);
                var thumbR = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 26);
                if (sceneries[i])
                    GUI.DrawTexture(thumbR, sceneries[i], ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(11, 11, 4, 4));
                else GameUi.Fill(thumbR, GameUi.Sky, 10f);

                if (symbols[i])
                {
                    var cr = new Rect(r.x + 6, r.y + 6, 26, 26);
                    GameUi.Fill(cr, GameUi.WithAlpha(GameUi.Cream, 0.94f), 8f);
                    GUI.DrawTexture(new Rect(cr.x + 2, cr.y + 2, 22, 22), symbols[i], ScaleMode.ScaleToFit);
                }
                int cs = CourseStars(courses[i].id);
                var stR = new Rect(thumbR.xMax - (14 + cs * 9), thumbR.yMax - 17, 11 + cs * 9, 15);
                GameUi.Fill(stR, GameUi.WithAlpha(GameUi.Cocoa, 0.74f), 7f);
                GameUi.Text(stR, new string('★', cs), 9, GameUi.Sun, true, TextAnchor.MiddleCenter);
                if (GameSession.BestLap(courses[i].id) > 0f && GameUi.TrophyGold)
                    DrawTrophyMedallion(new Rect(thumbR.xMax - 24, thumbR.y + 3, 21, 21));

                GameUi.Text(new Rect(r.x + 4, r.yMax - 23, r.width - 8, 21), $"{i + 1:00} {ShortCourseName(courses[i].id)}", 12, GameUi.Ink, true, TextAnchor.MiddleCenter);
                GameUi.Outline(r, sel ? GameUi.Cocoa : GameUi.CardBorder, sel ? 2.8f : 1.4f, 14f);

                if (GUI.Button(baseR, GUIContent.none, GUIStyle.none))
                {
                    guideCourse = i;
                    KartAudio.PlayUiSelect();
                }
            }

            // Slot 12 (fills bottom-right of 3x4 grid cleanly with Course Mastery Progress!)
            var progTile = new Rect(body.x + 2 * (cw + cg), body.y + 28f + 3 * (ch + cg), cw, ch);
            GameUi.Fill(progTile, GameUi.SunSoft, 14f);
            GameUi.Outline(progTile, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.5f, 14f);
            if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(progTile.center.x - 18f, progTile.y + 8f, 36f, 36f), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(progTile.x + 6, progTile.y + 46f, progTile.width - 12, 20), GameLoc.T($"정복률 {cleared}/{courses.Length}", $"制覇率 {cleared}/{courses.Length}"), 13, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GameUi.Bar(new Rect(progTile.x + 14, progTile.y + 72f, progTile.width - 28, 12f), cleared / (float)courses.Length, GameUi.SunDeep);
            GameUi.BodyText(new Rect(progTile.x + 6, progTile.y + 86f, progTile.width - 12, 18), GameLoc.T("전 코스 완주 도전!", "全コース走破に挑戦！"), 11, GameUi.Muted, true, TextAnchor.MiddleCenter);

            // Right: Course World Atlas Dossier
            int ci = Mathf.Clamp(guideCourse, 0, courses.Length - 1);
            var course = courses[ci];
            if (!sceneries[ci]) sceneries[ci] = Resources.Load<Texture2D>("Scenery/" + course.id);
            if (!symbols[ci]) symbols[ci] = Resources.Load<Texture2D>("Symbols/" + course.id);

            var det = new Rect(body.x + leftW + gap, body.y, rightW, body.height);
            GameUi.Fill(det, GameUi.Card, 20f);
            GameUi.Outline(det, GameUi.Cocoa, 1.8f, 20f);

            float ix = det.x + 18f, iw = det.width - 36f, iy = det.y + 14f;

            // Panoramic Illustrated Course Postcard
            var photo = new Rect(ix, iy, iw, 184f);
            if (sceneries[ci])
                GUI.DrawTexture(photo, sceneries[ci], ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(16, 16, 16, 16));
            else GameUi.Fill(photo, GameUi.Sky, 16f);

            // Flush bottom-only rounded cocoa scrim strip for crisp white storybook title legibility (zero corner gaps!)
            GUI.DrawTexture(new Rect(photo.x, photo.yMax - 64f, photo.width, 64f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(GameUi.Cocoa.r, GameUi.Cocoa.g, GameUi.Cocoa.b, 0.58f), Vector4.zero, new Vector4(0f, 0f, 16f, 16f));
            GameUi.Outline(photo, GameUi.Cocoa, 2.0f, 16f);

            if (symbols[ci])
            {
                var crestR = new Rect(photo.x + 12f, photo.y + 12f, 56f, 56f);
                GameUi.Fill(crestR, GameUi.WithAlpha(GameUi.Cream, 0.96f), 12f);
                GUI.DrawTexture(new Rect(crestR.x + 4f, crestR.y + 4f, 48f, 48f), symbols[ci], ScaleMode.ScaleToFit);
                GameUi.Outline(crestR, GameUi.Cocoa, 1.8f, 12f);
            }

            int stars = CourseStars(course.id);
            string starTxt = new string('★', stars) + new string('☆', 3 - stars);
            var metaPill = new Rect(photo.xMax - 170f, photo.y + 12f, 158f, 28f);
            GameUi.Fill(metaPill, GameUi.WithAlpha(GameUi.Cocoa, 0.78f), 14f);
            GameUi.Text(metaPill, $"{starTxt}   ·   {course.lengthMetres:0}m", 13, GameUi.Sun, true, TextAnchor.MiddleCenter);

            GameUi.OutlinedText(new Rect(photo.x + 14f, photo.yMax - 58f, photo.width - 140f, 30f),
                $"{ci + 1:00}  {course.DisplayName}", 22, GameUi.Cream, GameUi.Cocoa, TextAnchor.MiddleLeft, 2.0f);
            GameUi.OutlinedText(new Rect(photo.x + 14f, photo.yMax - 28f, photo.width - 140f, 22f),
                course.DisplaySubtitle, 13, GameUi.SunSoft, GameUi.Cocoa, TextAnchor.MiddleLeft, 1.6f);

            if (course.id == "course10" &&
                GameUi.Button(new Rect(photo.xMax - 114f, photo.yMax - 36f, 102f, 26f),
                    GameSession.ForestMist ? GameLoc.T("안개 켜짐", "霧 ON") : GameLoc.T("안개 꺼짐", "霧 OFF"), GameSession.ForestMist ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 11, true, 12f))
            { GameSession.ForestMist = !GameSession.ForestMist; KartAudio.PlayUiClick(); }
            if (course.id == "course10")
                GameUi.Text(new Rect(photo.xMax - 262f, photo.yMax - 32f, 140f, 20f), GameLoc.T("F : 안개 켜기/끄기", "F : 霧 ON/OFF"), 11, GameUi.Cream, true, TextAnchor.MiddleRight);

            // Strategy & Gimmick Guide Box
            var tipBox = new Rect(ix, photo.yMax + 10f, iw, 100f);
            GameUi.Fill(tipBox, GameUi.SunSoft, 16f);
            GameUi.Outline(tipBox, GameUi.WithAlpha(GameUi.Cocoa, 0.55f), 1.5f, 16f);
            GameUi.Text(new Rect(tipBox.x + 14f, tipBox.y + 8f, 280f, 22f), GameLoc.T("★  코스 공략 & 기믹 포인트", "★  コース攻略＆ギミックポイント"), 14, GameUi.Ink, true);
            GameUi.Chip(new Rect(tipBox.xMax - 134f, tipBox.y + 7f, 122f, 22f),
                course.story ? GameLoc.T("스토리 기믹 코스", "ストーリーギミックコース") : GameLoc.T("클래식 서킷", "クラシックサーキット"), course.story ? GameUi.Berry : GameUi.MintSoft, GameUi.Ink, 11);
            GameUi.BodyText(new Rect(tipBox.x + 14f, tipBox.y + 34f, tipBox.width - 28f, 22f), $"• {DrivingTip(course.id)}", 13, GameUi.Ink, true);
            GameUi.WrappedText(new Rect(tipBox.x + 14f, tipBox.y + 57f, tipBox.width - 28f, 38f), CourseFeatureNote(course.id), 12, GameUi.Muted);

            // Personal Best Records Box (1 Lap, 3 Laps, 5 Laps, Best Lap)
            var recBox = new Rect(ix, tipBox.yMax + 10f, iw, 114f);
            GameUi.Fill(recBox, GameUi.Cream, 16f);
            GameUi.Outline(recBox, GameUi.CardBorder, 1.4f, 16f);
            GameUi.Text(new Rect(recBox.x + 14f, recBox.y + 8f, recBox.width - 28f, 22f), GameLoc.T("내 최고 주행 기록  (개인 베스트)", "マイベスト走行記録"), 14, GameUi.Ink, true);

            string[] recLabels = { GameLoc.T("1바퀴", "1周"), GameLoc.T("3바퀴", "3周"), GameLoc.T("5바퀴", "5周"), GameLoc.T("최고 랩", "ベストラップ") };
            float[] recVals =
            {
                GameSession.BestRace(course.id, 1),
                GameSession.BestRace(course.id, 3),
                GameSession.BestRace(course.id, 5),
                GameSession.BestLap(course.id)
            };
            float rw = (recBox.width - 28f - 24f) * 0.25f;
            for (int k = 0; k < 4; k++)
            {
                var mr = new Rect(recBox.x + 14f + k * (rw + 8f), recBox.y + 36f, rw, 66f);
                bool hasRec = recVals[k] > 0f;
                GameUi.Fill(mr, hasRec ? GameUi.SunSoft : GameUi.Card, 12f);
                GameUi.Outline(mr, hasRec ? GameUi.SunDeep : GameUi.CardBorder, hasRec ? 1.6f : 1.1f, 12f);
                GameUi.Text(new Rect(mr.x + 4, mr.y + 8f, mr.width - 8, 20f), recLabels[k], 12, GameUi.Muted, true, TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(mr.x + 4, mr.y + 32f, mr.width - 8, 24f), GameUi.Time(recVals[k]), 15, hasRec ? GameUi.Ink : GameUi.Muted, true, TextAnchor.MiddleCenter);
            }

            // Bottom Dual Action Bar: Select Course / Instant Launch!
            float btnY = det.yMax - 60f;
            bool isSelected = GameSession.Course == course.id;
            if (GameUi.Button(new Rect(ix, btnY, 210f, 46f),
                isSelected ? GameLoc.T("✓  현재 선택된 코스", "✓  現在選択中のコース") : GameLoc.T("이 코스 선택하기", "このコースを選択"),
                isSelected ? GameUi.MintSoft : GameUi.Cream, GameUi.Ink, 15, true, 22f))
            {
                GameSession.Course = course.id;
                coursePopAt = Time.unscaledTime;
                GameSession.Save();
                KartAudio.PlayUiSelect();
                ShowToast(GameLoc.T($"★  {course.DisplayName} 코스 선택 완료!", $"★  {course.DisplayName} を選択しました！"));
            }
            if (GameUi.ButtonEx(new Rect(ix + 222f, btnY, iw - 222f, 46f), GameLoc.T("이 코스로 바로 달리기   ›", "このコースですぐ走る   ›"), GameUi.Sun, GameUi.Ink, 17, true, 23f, focused: true))
            {
                GameSession.Course = course.id;
                GameSession.Save();
                StartRace();
            }
        }

        // ------------------------------------------------------------------ 5) Controls Modal (Hand-Painted Device Icons + Tactile Keycaps!)
        void DrawControlsModal()
        {
            var r = new Rect(186, 54, 908, 612);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);
            var cIn = GameUi.CardContentRect(r, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 168, r.y - 18, 336, 56), GameLoc.T("조작법 안내", "操作方法案内"), 22);

            if (GameUi.Button(new Rect(cIn.xMax - 242, cIn.y - 2, 134, 34), GameLoc.T("★ 종합 도감 ›", "★ 総合図鑑 ›"), GameUi.SunSoft, GameUi.Ink, 13, true, 17f))
                OpenEncyclopedia(guideTab);
            if (GameUi.Button(new Rect(cIn.xMax - 98, cIn.y - 2, 98, 34), GameLoc.T("닫기", "閉じる"), GameUi.Sun, GameUi.Ink, 15, true, 17f))
            { showControls = false; KartAudio.PlayUiBack(); }

            float col0 = cIn.x + 8f, col1 = cIn.x + 188f, col2 = cIn.x + 412f, col3 = cIn.x + 610f;
            float hy = cIn.y + 42f;
            DrawControlHeader(col1, hy, GameUi.IconKeyboard, GameLoc.T("키보드", "キーボード"));
            DrawControlHeader(col2, hy, GameUi.IconGamepad, GameLoc.T("게임패드", "ゲームパッド"));
            DrawControlHeader(col3, hy, GameUi.IconPhone, GameLoc.T("휴대폰 (대기방 QR)", "スマホ (待機室QR)"));

            string[,] rows =
            {
                { GameLoc.T("가속 / 브레이크", "アクセル / ブレーキ"), "W / S", "A / B · RT / LT", GameLoc.T("가속 · 브레이크 페달", "アクセル · ブレーキペダル") },
                { GameLoc.T("조향", "ステアリング"), "A / D · ◀ ▶", GameLoc.T("왼쪽 스틱", "左スティック"), GameLoc.T("기울이기 · 핸들 드래그", "傾け · ハンドルドラッグ") },
                { GameLoc.T("드리프트 · 점프", "ドリフト · ジャンプ"), "Space · Shift", "RB", GameLoc.T("드리프트 버튼", "ドリフトボタン") },
                { GameLoc.T("아이템 (2슬롯)", "アイテム (2スロット)"), "E · Ctrl", "LB", GameLoc.T("아이템 버튼", "アイテムボタン") },
                { GameLoc.T("뒤 보기", "後方確認"), "C · Q", "Y", GameLoc.T("뒤 보기 버튼", "後方確認ボタン") },
                { GameLoc.T("복귀 (리스폰)", "復帰（リスポーン）"), "R · P2 Backspace", "Select (Back)", GameLoc.T("중앙 리셋 버튼", "中央リセットボタン") },
                { GameLoc.T("일시정지 · 메뉴", "ポーズ · メニュー"), "Esc", "Start", "—" },
                { GameLoc.T("도감 · 조작법 · 사운드 열기", "図鑑・操作方法・サウンドを開く"), "F1 · F2 · F3", "Back · Start · L3", "—" },
            };
            float ry0 = hy + 46f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                var rowR = new Rect(cIn.x, ry0 + i * 48f, cIn.width, 42f);
                GameUi.Fill(rowR, i % 2 == 0 ? GameUi.Card : GameUi.WithAlpha(GameUi.Cream, 0.65f), 12f);
                if (i % 2 == 0) GameUi.Outline(rowR, GameUi.WithAlpha(GameUi.CardBorder, 0.55f), 1.1f, 12f);

                GameUi.Text(new Rect(col0, rowR.y, 176f, rowR.height), rows[i, 0], 15, GameUi.Ink, true);

                string kLabel = rows[i, 1];
                float kw = Mathf.Clamp(kLabel.Length * 10.5f + 26f, 68f, 168f);
                GameUi.Keycap(new Rect(col1, rowR.center.y - 14f, kw, 28f), kLabel, i == 2 ? GameUi.SunSoft : i == 3 ? GameUi.MintSoft : GameUi.Cream, 13);

                GameUi.BodyText(new Rect(col2, rowR.y, 190f, rowR.height), rows[i, 2], 14, GameUi.Ink, true);
                GameUi.BodyText(new Rect(col3, rowR.y, cIn.xMax - col3 - 6f, rowR.height), rows[i, 3], 14, GameUi.Muted, true);
            }

            var tipBox = new Rect(cIn.x, cIn.yMax - 102f, cIn.width, 98f);
            GameUi.Fill(tipBox, GameUi.SunSoft, 16f);
            GameUi.Outline(tipBox, GameUi.Cocoa, 1.8f, 16f);
            if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(tipBox.x + 14f, tipBox.center.y - 28f, 56f, 56f), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(tipBox.x + 82f, tipBox.y + 10f, tipBox.width - 96f, 24f), GameLoc.T("★  프로 레이서 핵심 테크닉 3가지!", "★  プロレーサー必須テクニック3選！"), 15, GameUi.Ink, true);
            GameUi.BodyText(new Rect(tipBox.x + 82f, tipBox.y + 36f, tipBox.width - 96f, 24f), GameLoc.T("• 스타트 대시: 카운트다운 1 직후 가속!   • 드리프트 3단계: 미니 → 슈퍼 → 울트라(★★★)!", "• スタートダッシュ: カウント1の直後にアクセル！   • 3段階ドリフト: ミニ → スーパー → ウルトラ(★★★)！"), 13, GameUi.Ink, true);
            GameUi.BodyText(new Rect(tipBox.x + 82f, tipBox.y + 62f, tipBox.width - 96f, 24f), GameLoc.T("• 슬립스트림: 앞 카트 뒤 1초 추월 가속!   • 듀얼 아이템: 주 슬롯 사용 시 예비 슬롯 자동 승격!", "• スリップストリーム: 前方カート後方1秒で加速！   • デュアルアイテム: メイン使用で予備が自動昇格！"), 13, GameUi.Muted, true);
        }

        static void DrawTrophyMedallion(Rect r)
        {
            float rad = r.width * 0.5f;
            GameUi.Fill(r, GameUi.WithAlpha(GameUi.Cream, 0.94f), rad);
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), GameUi.TrophyGold, ScaleMode.ScaleToFit, true);
            GameUi.Outline(r, GameUi.Cocoa, 1.3f, rad);
        }

        static void DrawControlHeader(float x, float y, Texture2D icon, string title)
        {
            if (icon) GUI.DrawTexture(new Rect(x, y, 36f, 36f), icon, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(x + 42f, y, 168f, 36f), title, 15, GameUi.Ink, true);
        }
    }
}
