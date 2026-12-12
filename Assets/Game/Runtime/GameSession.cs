using UnityEngine;

namespace KartUnity.Game
{
    // The three modes: single (Solo vs 3 CPUs, or TimeAttack alone), Local (phones + split screen on one PC), Online (Relay / LAN).
    public enum GameMode { Solo, TimeAttack, Online, Local }

    // What the player picked in the menu, carried into the race scene and remembered between launches.
    public static class GameSession
    {
        public static bool FromMenu;            // the race scene was opened from the menu
        public static GameMode Mode = GameMode.Solo;
        public static int Driver;               // 0-3: Original 1-4
        public static int Vehicle;              // 0-7: garage vehicles
        public static Color32 Paint = new Color32(240, 140, 120, 255);   // colour of the basic kart (vehicle 0)
        public static string Course = "course01";
        public static int Laps = 3;
        public static int CpuLevel = 1;         // 0 easy, 1 normal, 2 hard
        const string Key = "kart.session.";

        public static void Load()
        {
            Mode = (GameMode)Mathf.Clamp(PlayerPrefs.GetInt(Key + "mode", 0), 0, 3);
            Driver = Mathf.Clamp(PlayerPrefs.GetInt(Key + "driver", 0), 0, 3);
            Vehicle = Mathf.Clamp(PlayerPrefs.GetInt(Key + "vehicle", 0), 0, KartRoster.VehicleNames.Length - 1);
            int rgb = PlayerPrefs.GetInt(Key + "paint", 0xF08C78);
            Paint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Course = PlayerPrefs.GetString(Key + "course", "course01");
            if (CourseCatalog.Find(Course) == null) Course = CourseCatalog.Courses[0].id;
            Laps = Mathf.Clamp(PlayerPrefs.GetInt(Key + "laps", 3), 1, 9);
            CpuLevel = Mathf.Clamp(PlayerPrefs.GetInt(Key + "cpu", 1), 0, 2);
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(Key + "mode", (int)Mode);
            PlayerPrefs.SetInt(Key + "driver", Driver);
            PlayerPrefs.SetInt(Key + "vehicle", Vehicle);
            PlayerPrefs.SetInt(Key + "paint", Paint.r << 16 | Paint.g << 8 | Paint.b);
            PlayerPrefs.SetString(Key + "course", Course);
            PlayerPrefs.SetInt(Key + "laps", Laps);
            PlayerPrefs.SetInt(Key + "cpu", CpuLevel);
            PlayerPrefs.Save();
        }

        // Best times per course and lap count, for time attack.
        public static float BestRace(string course, int laps) => PlayerPrefs.GetFloat($"kart.best.{course}.{laps}", 0f);
        public static float BestLap(string course) => PlayerPrefs.GetFloat($"kart.bestlap.{course}", 0f);

        public static bool Record(string course, int laps, float race, float lap)
        {
            bool record = false;
            if (race > 0f && (BestRace(course, laps) <= 0f || race < BestRace(course, laps))) { PlayerPrefs.SetFloat($"kart.best.{course}.{laps}", race); record = true; }
            if (lap > 0f && (BestLap(course) <= 0f || lap < BestLap(course))) { PlayerPrefs.SetFloat($"kart.bestlap.{course}", lap); record = true; }
            PlayerPrefs.Save();
            return record;
        }
    }

    // Courses that can be raced. A course is a scene with an OnlineRace in it; add new ones here.
    public static class CourseCatalog
    {
        public class Course
        {
            public string id, name, subtitle, scene;
            public float lengthMetres;
        }

        public static readonly Course[] Courses =
        {
            new Course { id = "course01", name = "첫 초원 서킷", subtitle = "꽃길 · 교차 다리", scene = "online-course01", lengthMetres = 548.72f },
            new Course { id = "course02", name = "호숫가 순환로", subtitle = "연꽃섬 · 가속", scene = "online-course02", lengthMetres = 478.17f },
            new Course { id = "course03", name = "시냇가 언덕", subtitle = "헤어핀 · 나무다리", scene = "online-course03", lengthMetres = 610f },
            new Course { id = "course04", name = "8자 교차 계곡", subtitle = "연못 · 고원 다리", scene = "online-course04", lengthMetres = 613.80f },
            new Course { id = "course05", name = "동굴 깊은 곳", subtitle = "랜턴 · 2단 내리막", scene = "online-course05", lengthMetres = 524.58f },
            new Course { id = "course06", name = "꽃밭 소풍길", subtitle = "꽃 언덕 · 물결 코너", scene = "online-course06", lengthMetres = 548.61f },
            new Course { id = "course07", name = "축제 스타디움", subtitle = "석양 · 두 번의 교차", scene = "online-course07", lengthMetres = 476.65f },
            new Course { id = "course08", name = "구름 위 하늘정원", subtitle = "별빛 교차로 · 급강하", scene = "online-course08", lengthMetres = 549.79f },
            new Course { id = "course09", name = "황혼의 목장", subtitle = "언덕 · 긴 코너", scene = "online-course09", lengthMetres = 533.71f },
            new Course { id = "course10", name = "깊은 숲 정글", subtitle = "숲 터널 · 세 번의 낙하", scene = "online-course10", lengthMetres = 478.64f },
        };

        public static Course Find(string id) => System.Array.Find(Courses, c => c.id == id);
    }
}
