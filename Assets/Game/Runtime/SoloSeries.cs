using System;
using UnityEngine;

namespace KartUnity.Game
{
    // Menu-to-race context only. Series never replace the player's free race settings.
    public static class SoloSeries
    {
        public static CupRun Cup { get; private set; }
        public static int Lesson { get; private set; } = -1;
        public static bool Practice => Lesson >= 0;
        public static string Course => Practice ? LessonCourse(Lesson) : Cup?.Course;
        public static string LessonCourse(int lesson) => lesson == 2 ? "course03" : "course01";
        public static string LessonName(int lesson) => lesson switch
        {
            0 => GameLoc.T("스타트 대시", "スタートダッシュ"),
            1 => GameLoc.T("미니터보", "ミニターボ"),
            _ => GameLoc.T("헤어핀 · 3단 터보", "ヘアピン · 3段ターボ")
        };

        public static void Clear() { Cup = null; Lesson = -1; }
        public static void StartCup(int id, int level)
        {
            Clear();
            Cup = new CupRun(id, level);
        }

        public static void StartPractice(int lesson)
        {
            Clear();
            Lesson = Mathf.Clamp(lesson, 0, 2);
        }

        public static void LoadStage()
        {
            GameSession.FromMenu = GameSession.TitleDismissed = true;
            GameTransition.FadeToScene(CourseCatalog.Find(Course).scene);
        }
    }

    public sealed class CupRun
    {
        static readonly int[,] Courses =
        {
            { 1, 2, 4, 5 },
            { 6, 7, 8, 9 },
            { 10, 3, 11, 1 }
        };
        public const int Count = 3, Rounds = 4, Laps = 3;
        public static string Name(int id) => id switch
        {
            0 => GameLoc.T("들꽃 컵", "野花カップ"),
            1 => GameLoc.T("노을 컵", "夕焼けカップ"),
            _ => GameLoc.T("별빛 컵", "星空カップ")
        };
        public static string Track(int id, int round) => $"course{Courses[id, round]:00}";
        public static int Points(int place) => place switch { 1 => 15, 2 => 12, 3 => 10, _ => 8 };
        public readonly int Id, Level;
        public int Round { get; private set; }
        public bool Scored { get; private set; }
        public bool Complete => Scored && Round == Rounds - 1;
        public string Course => Track(Id, Round);
        public readonly int[] Total = new int[4];
        public readonly int[] Order = { 0, 1, 2, 3 };
        public readonly int[,] Places = new int[4, Rounds];
        readonly int[] wins = new int[4];
        readonly (int driver, int vehicle, int paint)[] roster = new (int, int, int)[4];

        public CupRun(int id, int level)
        {
            Id = Mathf.Clamp(id, 0, Count - 1);
            Level = Mathf.Clamp(level, 0, 2);
            for (int i = 0; i < roster.Length; i++) roster[i].driver = -1;
        }

        public void KeepOpponent(int seat, ref int driver, ref int vehicle, ref int paint)
        {
            if (roster[seat].driver == -1) roster[seat] = (driver, vehicle, paint);
            else (driver, vehicle, paint) = roster[seat];
        }

        // Finishers first, then remaining CPUs in course-progress order, just as on the race board.
        // A duplicate end message, a pause retry or an incomplete roster must never double the score.
        public bool Score(int[] order)
        {
            if (Scored || order == null || order.Length != 4) return false;
            int mask = 0;
            foreach (int seat in order)
            {
                if ((uint)seat >= 4 || (mask & (1 << seat)) != 0) return false;
                mask |= 1 << seat;
            }
            for (int i = 0; i < order.Length; i++)
            {
                Places[order[i], Round] = i + 1;
                Total[order[i]] += Points(i + 1);
            }
            wins[order[0]]++;
            Array.Sort(Order, (a,b) =>
            {
                int d = Total[b] - Total[a];
                if (d == 0) d = wins[b] - wins[a];
                return d != 0 ? d : Places[a, Round] - Places[b, Round];
            });
            Scored = true;
            return true;
        }

        public bool Advance()
        {
            if (!Scored || Complete) return false;
            Round++;
            Scored = false;
            return true;
        }

        public int Rank(int seat) => Array.IndexOf(Order, seat) + 1;
        static string Key(int id, int level) => $"kart.cup.place.{id}.{level}";
        public static int Best(int id, int level) => PlayerPrefs.GetInt(Key(id, level), 0);
        public bool SaveBest(int seat)
        {
            if (!Complete) return false;
            int best = Best(Id, Level), place = Rank(seat);
            if (place == 0 || (best > 0 && best <= place)) return false;
            PlayerPrefs.SetInt(Key(Id, Level), place);
            PlayerPrefs.Save();
            return true;
        }
    }
}
