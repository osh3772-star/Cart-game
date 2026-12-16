using UnityEngine;

namespace KartUnity.Game
{
    // The three modes: single (Solo vs 3 CPUs, or TimeAttack alone), Local (phones + split screen on one PC), Online (Relay / LAN).
    public enum GameMode { Solo, TimeAttack, Online, Local }

    // What the player picked in the menu, carried into the race scene and remembered between launches.
    public static class GameSession
    {
        public static bool OpenOnlineGarage; // Consumed once when returning from the online menu.
        public static bool FromMenu;            // the race scene was opened from the menu
        public static bool TitleDismissed;      // session-only: show the animated title screen on cold start
        public static GameMode Mode = GameMode.Solo;
        public static int Driver;               // 0-4: 치이카와, 하치와레, 우사기, 모몽가, 시사
        public static int Vehicle;              // 0-8: garage vehicles
        public static Color32 Paint = new Color32(240, 140, 120, 255);   // colour of the basic kart (vehicle 0)
        public static string Course = "course01";
        // One choice per course. Guest lobby state never writes these preferences.
        public static bool FallsFor(string courseId) =>
            Courses.CourseDrop.For(courseId).Length > 0 && PlayerPrefs.GetInt(Key + "falls." + courseId, 1) != 0;

        public static void SetFalls(string courseId, bool active)
        {
            if (Courses.CourseDrop.For(courseId).Length == 0) return;
            PlayerPrefs.SetInt(Key + "falls." + courseId, active ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static bool ForestMist
        {
            get => PlayerPrefs.GetInt("kart.forestMist",1)!=0;
            set { PlayerPrefs.SetInt("kart.forestMist",value?1:0); PlayerPrefs.Save(); }
        }
        public static int Laps = 3;
        public static bool FillWithCpu = true;   // online lobby: fill empty seats with CPU
        public static int CpuLevel = 1;         // 0 easy, 1 normal, 2 hard
        public static float ShakeStrength = 1f; // accessibility: 0..1 screen shake intensity
        public static bool ReduceFlash;         // accessibility: soften bright screen flashes
        // Local seat order, independent of character, input device and CPU takeover.
        static readonly bool[] assist = new bool[4];
        public static bool AssistFor(int seat) => (uint)seat < assist.Length && assist[seat];
        public static void SetAssist(int seat, bool on)
        {
            if ((uint)seat >= assist.Length) return;
            assist[seat] = on;
            PlayerPrefs.SetInt(Key + "assist." + seat, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static bool PhonesOnly;         // local lobby preset survives course switches
        public static bool Keyboard2P;          // local lobby: arrow-key second player joined
        public static readonly int[] LocalSeatDriver = { -1, -1, -1, -1 };   // local lobby seats (index 0 unused); -1 = unset
        public static readonly int[] LocalSeatVehicle = { -1, -1, -1, -1 };
        public static readonly int[] LocalSeatPaint = { -1, -1, -1, -1 };   // rgb int; -1 = unset
        const string Key = "kart.session.";

        public static void Load()
        {
            Mode = (GameMode)Mathf.Clamp(PlayerPrefs.GetInt(Key + "mode", 0), 0, 3);
            Driver = Mathf.Clamp(PlayerPrefs.GetInt(Key + "driver", 0), 0, KartRoster.DriverNames.Length - 1);
            Vehicle = Mathf.Clamp(PlayerPrefs.GetInt(Key + "vehicle", 0), 0, KartRoster.VehicleNames.Length - 1);
            int rgb = PlayerPrefs.GetInt(Key + "paint", 0xF08C78);
            Paint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Course = PlayerPrefs.GetString(Key + "course", "course01");
            if (CourseCatalog.Find(Course) == null) Course = CourseCatalog.Courses[0].id;
            Laps = Mathf.Clamp(PlayerPrefs.GetInt(Key + "laps", 3), 1, 9);
            FillWithCpu = PlayerPrefs.GetInt(Key + "fillCpu", 1) != 0;
            CpuLevel = Mathf.Clamp(PlayerPrefs.GetInt(Key + "cpu", 1), 0, 2);
            ShakeStrength = Mathf.Clamp01(PlayerPrefs.GetFloat(Key + "shake", 1f));
            ReduceFlash = PlayerPrefs.GetInt(Key + "reduceFlash", 0) != 0;
            Keyboard2P = PlayerPrefs.GetInt(Key + "kbd2p", 0) != 0;
            for (int i = 0; i < 4; i++)
            {
                assist[i] = PlayerPrefs.GetInt(Key + "assist." + i, 0) != 0;
                int d = PlayerPrefs.GetInt(Key + "seatDriver" + i, -1);
                LocalSeatDriver[i] = d < 0 ? -1 : Mathf.Clamp(d, 0, KartRoster.DriverNames.Length - 1);
                int v = PlayerPrefs.GetInt(Key + "seatVehicle" + i, -1);
                LocalSeatVehicle[i] = v < 0 ? -1 : Mathf.Clamp(v, 0, KartRoster.VehicleNames.Length - 1);
                LocalSeatPaint[i] = PlayerPrefs.GetInt(Key + "seatPaint" + i, -1);
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(Key + "mode", (int)Mode);
            PlayerPrefs.SetInt(Key + "driver", Driver);
            PlayerPrefs.SetInt(Key + "vehicle", Vehicle);
            PlayerPrefs.SetInt(Key + "paint", Paint.r << 16 | Paint.g << 8 | Paint.b);
            PlayerPrefs.SetString(Key + "course", Course);
            PlayerPrefs.SetInt(Key + "laps", Laps);
            PlayerPrefs.SetInt(Key + "fillCpu", FillWithCpu ? 1 : 0);
            PlayerPrefs.SetInt(Key + "cpu", CpuLevel);
            PlayerPrefs.SetFloat(Key + "shake", ShakeStrength);
            PlayerPrefs.SetInt(Key + "reduceFlash", ReduceFlash ? 1 : 0);
            PlayerPrefs.SetInt(Key + "kbd2p", Keyboard2P ? 1 : 0);
            for (int i = 0; i < 4; i++)
            {
                PlayerPrefs.SetInt(Key + "seatDriver" + i, LocalSeatDriver[i]);
                PlayerPrefs.SetInt(Key + "seatVehicle" + i, LocalSeatVehicle[i]);
                PlayerPrefs.SetInt(Key + "seatPaint" + i, LocalSeatPaint[i]);
            }
            PlayerPrefs.Save();
        }

        public static string NextCourseId(string currentId)
        {
            var list = CourseCatalog.Courses;
            int idx = System.Array.FindIndex(list, c => c.id == currentId);
            return list[(idx < 0 ? 0 : idx + 1) % list.Length].id;
        }

        // Best times per course and lap count, for time attack.
        public static float BestRace(string course, int laps) => PlayerPrefs.GetFloat($"kart.tour.best.{course}.{laps}", 0f);
        public static float BestLap(string course) => PlayerPrefs.GetFloat($"kart.tour.bestlap.{course}", 0f);

        public static bool Record(string course, int laps, float race, float lap)
        {
            bool record = false;
            if (race > 0f && (BestRace(course, laps) <= 0f || race < BestRace(course, laps))) { PlayerPrefs.SetFloat($"kart.tour.best.{course}.{laps}", race); record = true; }
            if (lap > 0f && (BestLap(course) <= 0f || lap < BestLap(course))) { PlayerPrefs.SetFloat($"kart.tour.bestlap.{course}", lap); record = true; }
            PlayerPrefs.Save();
            return record;
        }
    }

    // Courses that can be raced. A course is a scene with an OnlineRace in it; add new ones here.
    public static class CourseCatalog
    {
        public class Course
        {
            public string id, name, nameJa, subtitle, subtitleJa, scene;
            public float lengthMetres;
            public bool story;
            public string DisplayName => GameLoc.T(name, nameJa);
            public string DisplaySubtitle => GameLoc.T(subtitle, subtitleJa);
        }

        public static readonly Course[] Courses =
        {
            new Course { id = "course01", name = "첫 초원 서킷", nameJa = "はじまりの草原サーキット", subtitle = "풍차 마을 · 편지 배달", subtitleJa = "風車村 · 手紙配達", scene = "online-course01", lengthMetres = 548.72f },
            new Course { id = "course02", name = "호숫가 순환로", nameJa = "湖畔サーキット", subtitle = "달빛 부두 · 수중 물살", subtitleJa = "月明かりの桟橋 · 水中水流", scene = "online-course02", lengthMetres = 478.17f },
            new Course { id = "course03", story = true, name = "숲속 보물찾기", nameJa = "森の宝探し", subtitle = "낙엽 드리프트 · 황금 열쇠", subtitleJa = "落ち葉ドリフト · 黄金の鍵", scene = "online-course03", lengthMetres = 610f },
            new Course { id = "course04", story = true, name = "개울가 마을", nameJa = "小川の村", subtitle = "개울 잠수 · 점프대 착지", subtitleJa = "小川ダイブ · ジャンプ台着地", scene = "online-course04", lengthMetres = 613.80f },
            new Course { id = "course05", story = true, name = "지하 감옥", nameJa = "地下牢", subtitle = "수정 폭포 · 굴러바위", subtitleJa = "水晶の滝 · 転がる岩", scene = "online-course05", lengthMetres = 524.58f },
            new Course { id = "course06", story = true, name = "한낮의 책장터", nameJa = "昼下がりの本市場", subtitle = "책장 터널 · 종이비행기 활공", subtitleJa = "本棚トンネル · 紙飛行機グライド", scene = "online-course06", lengthMetres = 548.61f },
            new Course { id = "course07", story = true, name = "노을빛 라이브", nameJa = "夕焼けライブ", subtitle = "건반 연주 · 회전 등롱", subtitleJa = "鍵盤演奏 · 回転灯籠", scene = "online-course07", lengthMetres = 476.65f },
            new Course { id = "course08", name = "구름 위 하늘정원", nameJa = "雲の上の空中庭園", subtitle = "별문 세 개 · 공중 고리 두 개", subtitleJa = "3つの星ゲート · 2つの空中リング", scene = "online-course08", lengthMetres = 549.79f },
            new Course { id = "course09", story = true, name = "노을 초원 언덕", nameJa = "夕暮れの草原の丘", subtitle = "바람개비 갈림길 · 연 활공", subtitleJa = "風車の分岐路 · 凧グライド", scene = "online-course09", lengthMetres = 533.71f },
            new Course { id = "course10", story = true, name = "깊은 숲의 공터", nameJa = "深い森の空き地", subtitle = "야광 버섯 · 세 번의 낙하", subtitleJa = "夜光キノコ · 3回の落下", scene = "online-course10", lengthMetres = 478.64f },
            new Course { id = "course11", story = true, name = "인어섬 파도길", nameJa = "人魚島の波道", subtitle = "산호 바다 잠수 · 절벽 활공", subtitleJa = "サンゴの海ダイブ · 崖グライド", scene = "online-course11", lengthMetres = 586.08f },
        };

        public static Course Find(string id) => System.Array.Find(Courses, c => c.id == id);
    }
}
