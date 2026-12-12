using UnityEngine;

namespace KartUnity.Courses
{
    // course03 is a hill course: the road rises and falls, so verges and off-road ground follow the road
    // height (road edge - 0.32 m) instead of a fixed ground plane. Bank is rise per metre toward the right edge.
    public class Course03Track : MonoBehaviour
    {
        [SerializeField] private Vector3[] centerline;
        [SerializeField] private float length;
        [SerializeField] private string courseId = "course03";
        [SerializeField] private float[] bank;
        [SerializeField] private int[] fence;
        [SerializeField] private float[] boostPadStations;

        public const float RoadWidth = 12f;
        public const float VergeDrop = .32f;
        public string CourseId => courseId;
        public float Length => length;
        public int Count => centerline.Length;

        public void SetLayout(Vector3[] points, float lapLength, float[] bankSlopes, int[] fenced, float[] pads, string id = "course03")
        {
            courseId = id;
            centerline = points;
            length = lapLength;
            bank = bankSlopes;
            fence = fenced;
            boostPadStations = pads;
        }

        public Vector3 Point(int index) => transform.TransformPoint(centerline[(index % Count + Count) % Count]);

        public Vector3 Sample(float distance)
        {
            float u = Mathf.Repeat(distance, length) * Count / length;
            int i = Mathf.FloorToInt(u);
            return Vector3.Lerp(Point(i), Point(i + 1), u - i);
        }

        public Vector3 Forward(float distance) => (Sample(distance + .65f) - Sample(distance - .65f)).normalized;

        private float Interp(float[] values, float station)
        {
            if (values == null || values.Length != Count) return 0f;
            float u = Mathf.Repeat(station, length) * Count / length;
            int i = Mathf.FloorToInt(u) % Count;
            return Mathf.Lerp(values[i], values[(i + 1) % Count], u - Mathf.Floor(u));
        }

        public float Bank(float station) => Interp(bank, station);

        // Fenced stations (the stream bridge) hold the kart on the deck between the railings.
        public bool Fenced(float station)
        {
            if (fence == null || fence.Length != Count) return false;
            int i = Mathf.FloorToInt(Mathf.Repeat(station, length) * Count / length) % Count;
            return fence[i] != 0 || fence[(i + 1) % Count] != 0;
        }

        public float SurfaceHeight(float station, float rightOffset)
        {
            float edge = Mathf.Clamp(rightOffset, -6f, 6f);
            float y = Sample(station).y + edge * Bank(station);
            return y - VergeDrop * Mathf.InverseLerp(6f, 7.45f, Mathf.Abs(rightOffset));
        }

        public Vector3 SurfaceNormal(float station, float rightOffset)
        {
            Vector3 along = Sample(station + .25f) - Sample(station - .25f);
            along.y = SurfaceHeight(station + .25f, rightOffset) - SurfaceHeight(station - .25f, rightOffset);
            Vector3 right = Vector3.Cross(Vector3.up, along).normalized;
            right.y = (SurfaceHeight(station, rightOffset + .10f) - SurfaceHeight(station, rightOffset - .10f)) / .2f;
            return Vector3.Cross(along, right).normalized;
        }

        public int BoostPadAt(float station, float rightOffset)
        {
            if (boostPadStations == null || rightOffset > -1.75f || rightOffset < -5.10f) return -1;
            for (int i = 0; i < boostPadStations.Length; i++)
            {
                float gap = Mathf.Abs(Mathf.DeltaAngle(station * 360f / length, boostPadStations[i] * 360f / length)) * length / 360f;
                if (gap <= 2.65f) return i;
            }
            return -1;
        }

        // Search only near the previous segment so a nearby switchback row cannot capture the kart.
        public float Project(Vector3 position, int previous, out int segment, out float lateral)
        {
            float best = float.PositiveInfinity;
            float bestT = 0f;
            segment = previous;
            for (int offset = -10; offset <= 10; offset++)
            {
                int i = (previous + offset + Count) % Count;
                Vector3 a = Point(i);
                Vector3 delta = Point(i + 1) - a;
                Vector2 planar = new Vector2(delta.x, delta.z);
                Vector2 toKart = new Vector2(position.x - a.x, position.z - a.z);
                float t = Mathf.Clamp01(Vector2.Dot(planar, toKart) / planar.sqrMagnitude);
                float error = (toKart - t * planar).sqrMagnitude;
                if (error >= best) continue;
                best = error;
                segment = i;
                bestT = t;
            }
            float distance = (segment + bestT) * length / Count;
            Vector3 right = Vector3.Cross(Vector3.up, Forward(distance)).normalized;
            lateral = Vector3.Dot(position - Sample(distance), right);
            return distance;
        }
    }
}
