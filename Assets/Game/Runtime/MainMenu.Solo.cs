using UnityEngine;
using KartUnity.Audio;

namespace KartUnity.Game
{
    public partial class MainMenu
    {
        bool seriesMenu;
        int soloChoice, seriesIndex, seriesLevel;
        bool LessonMenu => soloChoice == 3;
        static string SoloLabel(int choice) => choice switch
        {
            0 => GameLoc.T("CPU 대전", "CPU対戦"),
            1 => GameLoc.T("타임 어택", "タイムアタック"),
            2 => GameLoc.T("컵 대회", "カップ戦"),
            _ => GameLoc.T("주행 연습", "走行レッスン")
        };

        static void ToggleGhost()
        {
            TimeTrial.ShowGhost = !TimeTrial.ShowGhost;
            KartAudio.PlayUiClick();
        }

        static void DrawTrialBadge()
        {
            string id = GameSession.Course;
            int laps = GameSession.Laps;
            var r = new Rect(32,638,566,54);
            GameUi.Fill(r, GameUi.Cream, 18);
            GameUi.Outline(r, GameUi.Cocoa, 2, 18);
            if (GameUi.TrophyGold) GUI.DrawTexture(new Rect(r.x+14,r.y+8,38,38),GameUi.TrophyGold,ScaleMode.ScaleToFit);
            GameUi.Text(new Rect(r.x+56, r.y, r.width-64, r.height), TimeTrial.Targets(id,laps), 17, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GameUi.Chip(new Rect(32,128,250,32), GameLoc.T("타임 어택  ·  아이템 없음", "タイムアタック  ·  アイテムなし"), GameUi.MintSoft, GameUi.Ink, 14);
        }

        void OpenSeriesMenu()
        {
            seriesMenu = true;
            seriesIndex = 0;
            seriesLevel = GameSession.CpuLevel;
            PrimeHubStick();
            KartAudio.PlayUiClick();
        }

        void CloseSeriesMenu()
        {
            seriesMenu = false;
            hubStickHold = true;
            PrimeHubStick();
            KartAudio.PlayUiBack();
        }

        void LaunchSeries()
        {
            if (GameTransition.Busy) return;
            if (LessonMenu) SoloSeries.StartPractice(seriesIndex);
            else SoloSeries.StartCup(seriesIndex, seriesLevel);
            KartAudio.PlayUiStart();
            SoloSeries.LoadStage();
        }

        void UpdateSeriesMenu()
        {
            if (GameTransition.Busy) return;
            if (Input.GetKeyDown(KeyCode.Escape) || PadKeyDown(KeyCode.JoystickButton1)) { CloseSeriesMenu(); return; }
            float x = Input.GetAxisRaw("Horizontal"), y = Input.GetAxisRaw("Vertical");
            bool Left() => PadKeyDown(KeyCode.JoystickButton13) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || x < -.6f && hubStickX >= -.6f;
            bool Right() => PadKeyDown(KeyCode.JoystickButton14) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || x > .6f && hubStickX <= .6f;
            bool up = PadKeyDown(KeyCode.JoystickButton11) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || y > .6f && hubStickY <= .6f;
            bool down = PadKeyDown(KeyCode.JoystickButton12) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) || y < -.6f && hubStickY >= -.6f;
            int step = Left() ? -1 : Right() ? 1 : 0;
            hubStickX = x; hubStickY = y;
            if (step != 0) { seriesIndex = (seriesIndex + step + 3) % 3; KartAudio.PlayUiClick(); }
            else if (!LessonMenu && (up || down)) { seriesLevel = (seriesLevel + (up ? 1 : 2)) % 3; KartAudio.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)
                || PadKeyDown(KeyCode.JoystickButton0)) LaunchSeries();
        }

        void SeriesPhoto(Rect rect, string id)
        {
            int index = System.Array.FindIndex(CourseCatalog.Courses, c => c.id == id);
            if (index < 0) return;
            if (!sceneries[index]) sceneries[index] = Resources.Load<Texture2D>("Scenery/" + id);
            if (sceneries[index])
                GUI.DrawTexture(rect, sceneries[index], ScaleMode.ScaleAndCrop, false, 0, Color.white,
                    Vector4.zero, new Vector4(12, 12, 12, 12));
            GameUi.Outline(rect, GameUi.Cocoa, 1.5f, 12);
        }

        static string PracticeTip(int lesson) => lesson switch
        {
            0 => GameLoc.T("숫자 1이 사라지기 직전에\n가속을 누르고 유지하세요.", "「1」が消える直前に\nアクセルを押し続けよう。"),
            1 => GameLoc.T("가속하며 방향을 꺾고 드리프트!\n별이 하나 뜨면 손을 떼세요.", "加速しながら曲がってドリフト。\n星が1つ出たら離そう。"),
            _ => GameLoc.T("낙엽 안쪽을 타며 길게 드리프트!\n별 3개에서 손을 떼세요.", "紅葉のインを長くドリフト。\n星が3つ出たら離そう。")
        };

        void DrawSeriesMenu()
        {
            const TextAnchor mid = TextAnchor.MiddleCenter;
            GameUi.Fill(new Rect(-2000,-2000,6000,6000), GameUi.Scrim);
            GameUi.CardBox(new Rect(94, 72, 1092, 588), null, 32, null, 9);
            GameUi.DrawRibbon(new Rect(454, 52, 372, 64), SoloLabel(soloChoice), 26);
            string intro = LessonMenu
                ? GameLoc.T("원하는 단계부터 시작할 수 있어요. 연습 기록은 저장되지 않아요.", "好きなステップから始められます。練習は記録に残りません。")
                : GameLoc.T("4개 코스 · 각 3바퀴     1위부터 15 / 12 / 10 / 8점씩 받아요.", "全4コース · 各3周     1位から順に15 / 12 / 10 / 8ポイント。");
            GameUi.Text(new Rect(138, 122, 1004, 34), intro, 17, GameUi.Ink, true, mid);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(138 + i * 342, 174, 320, 308);
                bool on = i == seriesIndex;
                Color tint = i == 0 ? GameUi.MintSoft : i == 1 ? GameUi.SunSoft : GameUi.Lavender;
                GameUi.Fill(r, on ? tint : GameUi.Cream, 22);
                GameUi.Outline(r, on ? GameUi.Cocoa : r.Contains(Event.current.mousePosition) ? GameUi.Sun : GameUi.CardBorder, on ? 3f : 1.5f, 22);
                float x = r.x + 16, w = r.width - 32;
                string label = LessonMenu ? SoloSeries.LessonName(i) : CupRun.Name(i);
                GameUi.Chip(new Rect(x, r.y + 14, 44, 32), (i + 1).ToString("00"), on ? GameUi.Sun : tint, GameUi.Ink, 15);
                GameUi.Text(new Rect(x + 54, r.y + 12, w - 54, 36), label, 20, GameUi.Ink, true);
                if (LessonMenu)
                {
                    string id = SoloSeries.LessonCourse(i);
                    SeriesPhoto(new Rect(x,r.y+58,w,108), id);
                    GameUi.Text(new Rect(x,r.y+172,w,30), CourseCatalog.Find(id).DisplayName, 15, GameUi.Ink, true, mid);
                    GameUi.BodyText(new Rect(x,r.y+202,w,60), PracticeTip(i), 15, GameUi.Ink, true, mid);
                    string key = i == 0 ? GameLoc.T("가속   W / 패드 A", "アクセル   W / パッド A") : GameLoc.T("드리프트   Space / RB", "ドリフト   Space / RB");
                    GameUi.Chip(new Rect(x,r.y+264,w,30), key, Color.white, GameUi.Ink, 14);
                }
                else
                {
                    for (int j = 0; j < CupRun.Rounds; j++)
                    {
                        var c = CourseCatalog.Find(CupRun.Track(i,j));
                        float y = r.y + 56 + j * 50;
                        SeriesPhoto(new Rect(x, y, 72, 40), c.id);
                        GameUi.Text(new Rect(x + 84, y, w - 84, 40), c.DisplayName, 15, GameUi.Ink, true);
                    }
                    int best = CupRun.Best(i, seriesLevel);
                    string mark = best > 0 ? GameLoc.T($"최고 {best}위", $"最高 {best}位") : GameLoc.T("첫 도전", "初挑戦");
                    GameUi.Chip(new Rect(x,r.y+262,w,32), CpuName(seriesLevel) + "   ·   " + mark, Color.white, GameUi.Ink, 15);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { seriesIndex = i; KartAudio.PlayUiSelect(); }
            }

            GameUi.DrawDriverPortrait(new Rect(140, 494, 62, 62), GameSession.Driver, GameUi.Cocoa, true);
            GameUi.Text(new Rect(214, 501, 406, 42), KartRoster.DriverNames[GameSession.Driver] + "  ·  " + KartRoster.VehicleNames[GameSession.Vehicle], 17, GameUi.Ink, true);
            if (LessonMenu)
                GameUi.Text(new Rect(610, 501, 528, 42), GameLoc.T("3단계에서는 보조 조향이 잠시 꺼져요.", "ステップ3ではアシストが一時的にオフになります。"), 15, GameUi.Muted, true, TextAnchor.MiddleRight);
            else
            {
                GameUi.Text(new Rect(624, 501, 104, 42), GameLoc.T("난이도  ↑ ↓", "難易度  ↑ ↓"), 15, GameUi.Ink, true);
                for (int i = 0; i < 3; i++)
                    if (GameUi.Button(new Rect(732 + i*138, 502, 130, 40), CpuName(i), i == seriesLevel ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 16, true, 20))
                    { seriesLevel = i; KartAudio.PlayUiClick(); }
            }
            if (GameUi.Button(new Rect(138,569,180,52), GameLoc.T("뒤로  Esc / B", "戻る  Esc / B"), GameUi.Cream, GameUi.Ink, 16, true, 24)) CloseSeriesMenu();
            GameUi.Text(new Rect(328,569,410,52), GameLoc.T("◀ ▶  선택     Enter / A  출발", "◀ ▶  選択     Enter / A  スタート"), 15, GameUi.Muted, true, mid);
            string start = LessonMenu ? GameLoc.T($"{seriesIndex+1}단계 연습하기", $"ステップ {seriesIndex+1} を練習") : CupRun.Name(seriesIndex) + GameLoc.T(" 출발", " スタート");
            if (GameUi.ButtonEx(new Rect(752, 569, 390, 52), start + "   ›", GameUi.Sun, GameUi.Ink, 19, true, 26, true)) LaunchSeries();
        }
    }
}
