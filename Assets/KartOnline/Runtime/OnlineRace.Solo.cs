using UnityEngine;
using KartUnity.Game;
using KartUnity.Courses;
using KartUnity.Audio;

namespace KartUnity.Online
{
    public partial class OnlineRace
    {
        CupRun Cup => mode == GameMode.Solo ? SoloSeries.Cup : null;
        bool Training => mode == GameMode.TimeAttack && SoloSeries.Practice;
        bool lessonPassed, cupBest;
        string lessonReport;
        int GoalTier => SoloSeries.Lesson == 1 ? 1 : 3;
        float LessonLimit => SoloSeries.Lesson == 0 ? 1.25f : SoloSeries.Lesson == 1 ? 8 : 9;

        void BeginSoloStage()
        {
            cupBest = lessonPassed = false;
            lessonReport = "";
            if (mode != GameMode.TimeAttack) return;
            // Use the same, repeatable course as the medal reference, with no random box rolls.
            foreach (var p in items.pods) p.hiddenUntil = float.PositiveInfinity;
            if (Training && SoloSeries.Lesson > 0) PositionForLesson(slots[localSlot].kart, 0);
            if (!Training) BeginTrial();
        }

        // Place the kart before the bend during the countdown. At GO it already
        // has enough momentum to drift, even when the player is still learning to accelerate.
        public static void PositionForLesson(Course03Drive k, float speed)
        {
            float station = k.lesson == 1 ? 44f : 283f;
            var track = k.course;
            Vector3 f = track.Forward(station), p = track.Sample(station);
            p.y = track.SurfaceHeight(station, 0) + .015f;
            int next = Mathf.FloorToInt(Course03Drive.CheckpointCount * station / track.Length) + 1;
            k.Adopt(p, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, speed, station, 0, true, next);
        }

        bool UpdateLesson(float clock)
        {
            var k = slots[localSlot].kart;
            bool start = SoloSeries.Lesson == 0;
            lessonPassed = start ? k.StartBoosts > 0 : k.LastMiniTier >= GoalTier;
            if (clock < LessonLimit && !lessonPassed && (start || k.MiniBoostCount == 0)) return false;
            if (start && clock < 1f) return false;
            if (lessonPassed) lessonReport = start ? GameLoc.T("가속 타이밍이 정확했어요!", "アクセルのタイミングはぴったり！")
                : GameLoc.T($"미니터보 {k.LastMiniTier}단 성공!", $"ミニターボ {k.LastMiniTier}段成功！");
            else if (start) lessonReport = k.StartStalls > 0
                ? GameLoc.T("너무 일찍 눌렀어요. 노란 신호를 기다려요.", "少し早かったよ。黄色の合図を待とう。")
                : GameLoc.T("‘지금 가속’이 뜨면 GO까지 가속을 유지해요.", "「今だ！」が出たらGOまでアクセルを押し続けよう。");
            else if (k.LastMiniTier > 0) lessonReport = GameLoc.T($"{k.LastMiniTier}단에서 놓았어요. 별 3개가 될 때까지 유지해요.", $"{k.LastMiniTier}段で離したよ。星3つまで続けよう。");
            else if (k.DriftTier >= GoalTier) lessonReport = GameLoc.T("별이 모이면 드리프트 버튼을 놓으세요.", "星がたまったらドリフトボタンを離そう。");
            else lessonReport = GameLoc.T("가속하고 꺾으면서 드리프트 버튼을 누르세요.", "アクセルを押し、曲がりながらドリフトしよう。");
            State = Phase.Results;
            resultsFocus = 0;
            resultsShownAt = Time.unscaledTime;
            k.raceBanner = null;
            k.showHud = false;
            k.frozen = true;
            if (lessonPassed) KartAudio.PlayFinish(true, false);
            else KartAudio.PlayUiBack();
            return true;
        }

        void DrawLessonGoal()
        {
            var k = slots[localSlot].kart;
            if (!k) return;
            int n = SoloSeries.Lesson;
            string goal;
            bool ready = n == 0 ? k.StartBoosts > 0 : k.Drifting && k.DriftTier >= GoalTier;
            if (n == 0) goal = GameLoc.T("‘지금 가속’이 뜨면 가속을 유지하세요.   W / 패드 A", "「今だ！」でアクセルを押し続けよう。   W / パッド A");
            else if (ready) goal = GameLoc.T("지금 드리프트 버튼을 놓으세요!", "今だ！ドリフトボタンを離そう！");
            else if (k.Drifting)
                goal = n == 1 ? GameLoc.T("별이 뜰 때까지 유지하세요.", "星が出るまでそのまま。")
                    : GameLoc.T($"★ {k.DriftTier} / 3   안쪽 낙엽을 밟으며 유지하세요.", $"★ {k.DriftTier} / 3   インの紅葉でチャージしよう。");
            else
            {
                string turn = n == 1 ? GameLoc.T("오른쪽", "右") : GameLoc.T("왼쪽", "左");
                goal = GameLoc.T($"가속 + {turn} + 드리프트 유지   Space / RB", $"アクセル + {turn} + ドリフト長押し   Space / RB");
            }
            const TextAnchor mid = TextAnchor.MiddleCenter;
            var box = new Rect(378, 26, 524, 94);
            GameUi.CardBox(box, ready ? GameUi.SunSoft : GameUi.Cream, 22, null, 5);
            string title = $"{n + 1} / 3   {SoloSeries.LessonName(n)}";
            if (n > 0 && k.raceClock >= 0) title += $"     {Mathf.CeilToInt(Mathf.Max(0, LessonLimit - k.raceClock))} s";
            GameUi.Text(new Rect(box.x, box.y + 8, box.width, 32), title, 19, GameUi.Ink, true, mid);
            GameUi.BodyText(new Rect(box.x, box.y + 40, box.width, 36), goal, 16, GameUi.Ink, true, mid);
            if (n > 0)
            {
                float fill = Mathf.Clamp01(k.DriftCharge / (n == 1 ? .8f : 2.6f));
                GameUi.Fill(new Rect(box.x + 32, box.yMax - 15, 460, 6), GameUi.CardBorder, 3);
                if (fill > 0) GameUi.Fill(new Rect(box.x + 32, box.yMax - 15, 460 * fill, 6), ready ? GameUi.Sun : GameUi.Mint, 3);
            }
        }

        bool HasNextLesson => Training && lessonPassed && SoloSeries.Lesson < 2;
        int SeriesButtons => HasNextLesson ? 3 : 2;

        void ChooseSeriesResult(int choice)
        {
            if (GameTransition.Busy || State != Phase.Results) return;
            if (choice == SeriesButtons - 1) { KartAudio.PlayUiBack(); QuitToMenu(); return; }
            KartAudio.PlayUiStart();
            if (Training)
            {
                if (choice != 0 || !HasNextLesson) { Restart(); return; }
                SoloSeries.StartPractice(SoloSeries.Lesson + 1);
                if (CourseId == SoloSeries.Course) { Restart(); return; }
            }
            else if (Cup != null)
            {
                if (Cup.Complete) SoloSeries.StartCup(Cup.Id, Cup.Level);
                else if (!Cup.Advance()) { QuitToMenu(); return; }
            }
            Leave();
            SoloSeries.LoadStage();
        }

        void DrawSeriesActions(Rect r, string primary)
        {
            int count = SeriesButtons;
            float w = (r.width - (count - 1) * 16) / count;
            for (int i = 0; i < count; i++)
            {
                string title = i == 0 ? primary : i == count-1 ? GameLoc.T("메뉴로", "メニューへ") : GameLoc.T("한 번 더", "もう一度");
                if (GameUi.ButtonEx(new Rect(r.x+i*(w+16), r.y, w, r.height), title, i == 0 ? GameUi.Sun : GameUi.Cream,
                    GameUi.Ink, 17, true, 24, focused: resultsFocus == i) && Time.unscaledTime - resultsShownAt >= .25f)
                { ChooseSeriesResult(i); return; }
            }
        }

        void DrawPracticeResult()
        {
            const TextAnchor mid = TextAnchor.MiddleCenter;
            int n = SoloSeries.Lesson;
            var r = Panel(674, 286, GameUi.Scrim);
            string heading = lessonPassed ? (n == 2 ? GameLoc.T("연습 완료!", "レッスン完了！") : GameLoc.T("성공!", "クリア！")) : GameLoc.T("다시 도전!", "もう一度！");
            GameUi.DrawRibbon(new Rect(478, r.y - 20, 324, 64), heading, 26);
            GameUi.Text(new Rect(r.x, r.y + 59, r.width, 42), $"{n + 1} / 3   {SoloSeries.LessonName(n)}", 23, GameUi.Ink, true, mid);
            GameUi.BodyText(new Rect(r.x, r.y + 112, r.width, 38), lessonReport, 18, GameUi.Ink, true, mid);
            GameUi.Text(new Rect(r.x, r.y + 158, r.width, 26), GameLoc.T("◀ ▶  선택     Enter / A  결정     Esc / B  메뉴", "◀ ▶  選択     Enter / A  決定     Esc / B  メニュー"), 14, GameUi.Muted, true, mid);
            DrawSeriesActions(new Rect(r.x+36,r.yMax-80,r.width-72,50), HasNextLesson ? GameLoc.T("다음 단계   ›", "次のステップ   ›") : GameLoc.T("다시 연습", "もう一度練習"));
        }

        void DrawCupResult()
        {
            const TextAnchor mid = TextAnchor.MiddleCenter;
            var run = Cup;
            var r = Panel(908, 576, GameUi.Scrim);
            string phase = run.Complete ? GameLoc.T("최종 순위", "最終順位") : $"{run.Round+1} / {CupRun.Rounds}";
            GameUi.DrawRibbon(new Rect(424,r.y-20,432,66), $"{CupRun.Name(run.Id)}   ·   {phase}", 26);
            int rank = run.Rank(localSlot);
            string title = run.Complete
                ? GameLoc.T($"종합 {rank}위   ·   {run.Total[localSlot]}점", $"総合 {rank}位   ·   {run.Total[localSlot]}ポイント")
                : CourseCatalog.Find(CourseId).DisplayName + GameLoc.T($"   ·   현재 {rank}위", $"   ·   現在 {rank}位");
            if (cupBest) title += GameLoc.T("    ★ 최고 기록", "    ★ 自己ベスト");
            GameUi.Text(new Rect(r.x,r.y+56,r.width,42), title, 22, GameUi.Ink, true, mid);
            float top = r.y + 109;
            GameUi.Text(new Rect(230,top,74,30), GameLoc.T("종합", "総合"), 14, GameUi.Muted, true, mid);
            GameUi.Text(new Rect(360,top,186,30), GameLoc.T("드라이버", "ドライバー"), 14, GameUi.Muted, true);
            for (int j=0; j<CupRun.Rounds; j++)
                GameUi.Text(new Rect(558+j*93,top,90,30), $"R{j+1}", 15, j == run.Round ? GameUi.Ink : GameUi.Muted, true, mid);
            GameUi.Text(new Rect(939,top,108,30), GameLoc.T("누적 점수", "合計点"), 14, GameUi.Muted, true, mid);
            for (int i=0; i<run.Order.Length; i++)
            {
                int seat = run.Order[i];
                var p = slots[seat];
                float y = top + 36 + i*68;
                var row = new Rect(222,y,836,60);
                GameUi.Fill(row, seat == localSlot ? GameUi.MintSoft : i == 0 ? GameUi.SunSoft : Color.white, 18);
                if (seat == localSlot) GameUi.Outline(row, GameUi.Mint, 2, 18);
                GameUi.Text(new Rect(230,y,74,60), (i+1).ToString(), 23, GameUi.Ink, true, mid);
                GameUi.DrawDriverPortrait(new Rect(304,y+5,50,50),p.driver,GameUi.Cocoa,true);
                GameUi.Text(new Rect(364,y,184,60), KartRoster.DriverNames[p.driver] + (seat == localSlot ? "   P1" : ""), 17, GameUi.Ink, true);
                for (int j=0; j<CupRun.Rounds; j++)
                {
                    int place = run.Places[seat,j];
                    string value = place > 0 ? "+" + CupRun.Points(place) : "–";
                    GameUi.Text(new Rect(558+j*93,y,90,60), value, 17, j == run.Round ? GameUi.Ink : GameUi.Muted, true, mid);
                }
                GameUi.Text(new Rect(939,y,108,60), run.Total[seat].ToString(), 23, GameUi.Ink, true, mid);
            }
            string detail = run.Complete
                ? GameLoc.T("동점은 우승 횟수, 마지막 경기 순위 순으로 정해요.", "同点の場合は優勝回数、最終戦の順位で決まります。")
                : GameLoc.T("다음 코스   ", "次のコース   ") + CourseCatalog.Find(CupRun.Track(run.Id,run.Round+1)).DisplayName;
            GameUi.Text(new Rect(r.x, r.y+422,r.width,40), detail, 17, GameUi.Ink, true, mid);
            DrawSeriesActions(new Rect(r.x+56,r.yMax-88,r.width-112,54), run.Complete ? GameLoc.T("컵 다시 도전", "カップ再挑戦") : GameLoc.T("다음 경기   ›", "次のレース   ›"));
        }
    }
}
