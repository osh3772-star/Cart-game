using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // One continuous ramp with a clear road lane alongside it. Physics, artwork,
    // and the pilot all use metres on the same signed section of road.
    public readonly struct JumpProfile
    {
        public readonly float Lip, Centre, Rise, Kick;
        public const float Run = 10f, Half = 2.275f, Bevel = .8f;
        public bool Active => Lip > 0;
        JumpProfile(float lip, float centre, float rise, float kick)
        {
            Lip = lip; Centre = centre; Rise = rise; Kick = kick;
        }

        public static JumpProfile For(int course) => course switch
        {
            1 => new JumpProfile(135, 2.95f, .84f, 3.65f),
            3 => new JumpProfile(247, -3.1f, 1.04f, 4.25f),
            4 => new JumpProfile(342, 3.175f, .91f, 3.2f),
            5 => new JumpProfile(372, 3.08f, 1.12f, 4.65f),
            7 => new JumpProfile(309, -2.94f, 1f, 4.1f),
            _ => default
        };

        public float Height(float s, float x)
        {
            if (!Active || s < Lip - Run || s > Lip) return 0;
            float u = (s - Lip + Run) / Run;
            return Rise * u * u * Clamp01((Half - Abs(x - Centre)) / Bevel);
        }
    }
}
