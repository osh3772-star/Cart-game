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
        public static bool ForestMist
        {
            get => PlayerPrefs.GetInt("kart.forestMist",1)!=0;
            set { PlayerPrefs.SetInt("kart.forestMist",value?1:0); PlayerPrefs.Save(); }
        }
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
            public string id, name, subtitle, scene;
            public float lengthMetres;
            public bool story;
        }

        public static readonly Course[] Courses =
        {
            new Course { id = "course01", name = "첫 초원 서킷", subtitle = "풍차 옆 잔디 지름길", scene = "online-course01", lengthMetres = 548.72f },
            new Course { id = "course02", name = "호숫가 순환로", subtitle = "안쪽 아이템 · 바깥 가속", scene = "online-course02", lengthMetres = 478.17f },
            new Course { id = "course03", story = true, name = "숲속 보물찾기", subtitle = "숲 공터 · 단풍 헤어핀", scene = "online-course03", lengthMetres = 610f },
            new Course { id = "course04", story = true, name = "개울가 마을", subtitle = "연못과 기와집 · 착지 가속", scene = "online-course04", lengthMetres = 613.80f },
            new Course { id = "course05", story = true, name = "지하 감옥", subtitle = "지하 회랑 · 굴러바위", scene = "online-course05", lengthMetres = 524.58f },
            new Course { id = "course06", story = true, name = "한낮의 책장터", subtitle = "파라솔 광장 · 물결 코너", scene = "online-course06", lengthMetres = 548.61f },
            new Course { id = "course07", story = true, name = "노을빛 라이브", subtitle = "야시장 무대 · 회전 등롱", scene = "online-course07", lengthMetres = 476.65f },
            new Course { id = "course08", name = "구름 위 하늘정원", subtitle = "별문 3개 · 급강하", scene = "online-course08", lengthMetres = 549.79f },
            new Course { id = "course09", story = true, name = "노을 초원 언덕", subtitle = "거목 쉼터 · 내리막 가속", scene = "online-course09", lengthMetres = 533.71f },
            new Course { id = "course10", story = true, name = "깊은 숲의 공터", subtitle = "거목 오두막 · 세 번의 낙하", scene = "online-course10", lengthMetres = 478.64f },
        };

        public static Course Find(string id) => System.Array.Find(Courses, c => c.id == id);
    }
}
