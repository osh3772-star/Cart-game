using UnityEngine;

namespace KartUnity.Courses
{
    // Metres along the racing spline. Same data drives the baked road, rails,
    // verge collider, approach markings and the kart's swept support test.
    public readonly struct CourseDrop
    {
        public readonly float Start, End;
        public readonly int Side; // +1 right in the direction of the race
        public const float Shoulder = .28f;
        public const float PostClearance = 1.45f;
        public float Middle => (Start + End) * .5f;

        CourseDrop(float start, float end, int side)
        {
            Start = start;
            End = end;
            Side = side;
        }

        public bool Contains(float s, int side, float margin = 0) =>
            side == Side && s > Start - margin && s < End + margin;

        // Keep the downhill face outside the road. Fade the cut into the bank
        // beyond both ends of the gap so there is no vertical seam at a post.
        public float Exposure(float s) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-6, 0, Mathf.Min(s - Start, End - s)));

        // Leave the introductory roads, solid parkland, shortcuts, launch
        // pads, landing zones and channel entrances protected.
        static readonly CourseDrop[] Mine = { new(39, 57, 1), new(489, 511, 1) };
        static readonly CourseDrop[] Market = { new(160.95f, 174.95f, 1) };
        static readonly CourseDrop[] Festival = { new(377.7f, 395.7f, 1) };
        static readonly CourseDrop[] Sky = { new(99, 129, -1), new(216, 244, -1), new(268, 306, 1) };
        static readonly CourseDrop[] Ranch = { new(291, 317, 1) };
        static readonly CourseDrop[] Forest = { new(152, 180, 1), new(199, 223, -1) };
        static readonly CourseDrop[] Island = { new(38, 66, 1), new(380, 405, 1) };

        public static CourseDrop[] For(string id) => id switch
        {
            "course05" => Mine, "course06" => Market, "course07" => Festival,
            "course08" => Sky, "course09" => Ranch, "course10" => Forest,
            "course11" => Island, _ => System.Array.Empty<CourseDrop>()
        };

        public static bool Open(string id, float s, int side, float margin = 0)
        {
            foreach (var edge in For(id))
                if (edge.Contains(s, side, margin)) return true;
            return false;
        }
    }
}
