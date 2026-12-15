using UnityEngine;
using KartUnity.Courses;

namespace KartUnity.Game
{
    // Characters, vehicles and their handling:
    //   Chiikawa balanced; Hachiware a little faster; Usagi fastest and quick to accelerate but twitchy,
    //   harder to hold a drift; Momonga slowest top speed, best acceleration, sharp steering;
    //   Shisa hearty power and stable drift grip.
    // Vehicles shift those numbers a little; the character decides most of the feel.
    // Weight (kart-kart bumps: the heavier kart pushes the lighter one) = driver weight x vehicle multiplier.
    public static class KartRoster
    {
        static readonly string[] DriverNamesKo = { "치이카와", "하치와레", "우사기", "모몽가", "시사" };
        static readonly string[] DriverNamesJa = { "ちいかわ", "ハチワレ", "うさぎ", "モモンガ", "シーサー" };
        static readonly string[] DriverNotesKo = { "균형형", "균형 + 약간 빠름", "최고속 · 고위험", "가속 최고 · 코너형", "파워 · 안정 드리프트" };
        static readonly string[] DriverNotesJa = { "バランス型", "バランス + やや速い", "最高速 · ハイリスク", "加速特化 · コーナー型", "パワー · 安定ドリフト" };
        static readonly string[] VehicleNamesKo = { "기본 카트", "시트러스 코멧", "베리 멜로", "볼트 핀", "허니 번", "캐럿 픽업", "달빛 글라이더", "푸딩 왜건", "별사탕 UFO" };
        static readonly string[] VehicleNamesJa = { "ベーシックカート", "シトラスコメット", "ベリーメロウ", "ボルトフィン", "ハニーバン", "キャロットピックアップ", "ムーンライトグライダー", "プリンワゴン", "こんぺいとうUFO" };
        static readonly string[] VehicleKindsKo = { "카트", "카트", "카트", "스포츠 바이크", "스쿠터", "픽업트럭", "카트", "카트", "호버 카트" };
        static readonly string[] VehicleKindsJa = { "カート", "カート", "カート", "スポーツバイク", "スクーター", "ピックアップ", "カート", "カート", "ホバーカート" };

        public static string DriverName(int i) => GameLoc.IsJa ? DriverNamesJa[Mathf.Clamp(i, 0, DriverNamesJa.Length - 1)] : DriverNamesKo[Mathf.Clamp(i, 0, DriverNamesKo.Length - 1)];
        public static string DriverNote(int i) => GameLoc.IsJa ? DriverNotesJa[Mathf.Clamp(i, 0, DriverNotesJa.Length - 1)] : DriverNotesKo[Mathf.Clamp(i, 0, DriverNotesKo.Length - 1)];
        public static string VehicleName(int i) => GameLoc.IsJa ? VehicleNamesJa[Mathf.Clamp(i, 0, VehicleNamesJa.Length - 1)] : VehicleNamesKo[Mathf.Clamp(i, 0, VehicleNamesKo.Length - 1)];
        public static string VehicleKind(int i) => GameLoc.IsJa ? VehicleKindsJa[Mathf.Clamp(i, 0, VehicleKindsJa.Length - 1)] : VehicleKindsKo[Mathf.Clamp(i, 0, VehicleKindsKo.Length - 1)];
        public static string[] DriverNames => GameLoc.IsJa ? DriverNamesJa : DriverNamesKo;
        public static string[] DriverNotes => GameLoc.IsJa ? DriverNotesJa : DriverNotesKo;
        public static string[] VehicleNames => GameLoc.IsJa ? VehicleNamesJa : VehicleNamesKo;
        public static string[] VehicleKinds => GameLoc.IsJa ? VehicleKindsJa : VehicleKindsKo;

        public struct Stats { public float topSpeed, acceleration, steering, driftGrip, weight; }

        static readonly Stats[] Drivers =
        {
            new Stats { topSpeed = 23.40f, acceleration = 10.00f, steering = 1.05f, driftGrip = 1.05f, weight = 1.00f },
            new Stats { topSpeed = 23.80f, acceleration = 9.60f, steering = 1.00f, driftGrip = 1.00f, weight = 1.00f },
            new Stats { topSpeed = 24.40f, acceleration = 9.20f, steering = 1.10f, driftGrip = 0.85f, weight = 1.05f },
            new Stats { topSpeed = 22.90f, acceleration = 11.60f, steering = 1.15f, driftGrip = 1.15f, weight = 0.92f },
            new Stats { topSpeed = 23.60f, acceleration = 9.50f, steering = 0.97f, driftGrip = 1.12f, weight = 1.10f },
        };

        static readonly Stats[] VehicleDelta =
        {
            new Stats(),                                                                                   // basic kart
            new Stats { topSpeed = 0.30f, acceleration = -0.40f },                                          // Citrus Comet
            new Stats { topSpeed = -0.20f, acceleration = 0.40f, driftGrip = 0.04f },                       // Berry Mallow
            new Stats { topSpeed = 0.20f, steering = 0.08f, driftGrip = -0.08f },                           // Volt Fin (bike)
            new Stats { topSpeed = -0.30f, acceleration = 0.80f, steering = 0.08f },                        // Honey Bun (scooter)
            new Stats { topSpeed = -0.20f, acceleration = -0.30f, steering = -0.06f, driftGrip = 0.12f },   // Carrot Cab (pickup)
            new Stats { topSpeed = 0.40f, acceleration = -0.50f, steering = -0.04f },                       // Moon Glider
            new Stats { topSpeed = -0.10f, acceleration = 0.20f, driftGrip = 0.05f },                       // Pudding Wagon
            new Stats { topSpeed = -0.20f, acceleration = 0.40f, steering = 0.06f, driftGrip = -0.03f },    // Star Candy UFO
        };

        // Weight multiplier per vehicle (same order as VehicleNames): bike and scooter light, pickup heavy.
        static readonly float[] VehicleWeight = { 1.00f, 1.00f, .95f, .75f, .70f, 1.45f, 1.05f, 1.20f, .88f };

        public static Stats For(int driver, int vehicle)
        {
            int vi = Mathf.Clamp(vehicle, 0, VehicleDelta.Length - 1);
            var d = Drivers[Mathf.Clamp(driver, 0, Drivers.Length - 1)]; var v = VehicleDelta[vi];
            return new Stats { topSpeed = d.topSpeed + v.topSpeed, acceleration = d.acceleration + v.acceleration, steering = d.steering + v.steering, driftGrip = d.driftGrip + v.driftGrip,
                               weight = d.weight * VehicleWeight[vi] };
        }

        public static void Apply(Course03Drive kart, int driver, int vehicle)
        {
            var s = For(driver, vehicle);
            kart.topSpeed = s.topSpeed; kart.acceleration = s.acceleration; kart.steering = s.steering; kart.driftGrip = s.driftGrip; kart.weight = s.weight;
        }

        // 0..1 for the menu bars.
        public static float SpeedBar(Stats s) => Mathf.InverseLerp(22.0f, 25.0f, s.topSpeed);
        public static float AccelBar(Stats s) => Mathf.InverseLerp(8.5f, 12.6f, s.acceleration);
        public static float HandlingBar(Stats s) => Mathf.InverseLerp(.88f, 1.30f, s.steering);
        public static float DriftBar(Stats s) => Mathf.InverseLerp(.70f, 1.30f, s.driftGrip);
        public static float WeightBar(Stats s) => Mathf.InverseLerp(.6f, 1.6f, s.weight);

        public static readonly Color[] SlotColors = { new Color(.94f, .55f, .47f), new Color(.45f, .68f, .95f), new Color(.52f, .82f, .55f), new Color(.98f, .82f, .38f) };
        public static readonly Color32[] PaintPresets =
        {
            new Color32(240, 140, 120, 255), new Color32(244, 182, 200, 255), new Color32(124, 196, 240, 255), new Color32(130, 210, 160, 255),
            new Color32(250, 210, 100, 255), new Color32(152, 47, 225, 255), new Color32(90, 100, 120, 255), new Color32(250, 246, 236, 255),
        };
    }
}
