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

        // Optional cliff profile. Old tracks keep the continuous 12 m ribbon.
        [SerializeField] float[] ledgeHalfWidths;
        public bool HasLedges => ledgeHalfWidths != null && ledgeHalfWidths.Length != 0;
        public bool HasFork => courseId=="course09";
        public float HalfWidth(float station) => HasLedges ? Interp(ledgeHalfWidths, station)
            : RoadWidth*.5f + (HasFork && HillFork.Active(station) ? HillFork.Extra(station) : 0);

        public const float RoadWidth = 12f;
        public const float VergeDrop = .32f;
        public string CourseId => courseId;

        // Both art variants are baked with the course. The same instance rule
        // drives every local racer, CPU and incoming remote state for this race.
        [SerializeField, HideInInspector] GameObject dropWarnings, dropRails;
        public bool FallsEnabled { get; private set; } = true;

        public void BindDropLayers(GameObject warnings, GameObject rails)
        {
            dropWarnings = warnings;
            dropRails = rails;
            SetFallsEnabled(true);
        }

        public void SetFallsEnabled(bool enabled)
        {
            FallsEnabled = enabled && CourseDrop.For(courseId).Length != 0;
            if (dropWarnings) dropWarnings.SetActive(FallsEnabled);
            if (dropRails) dropRails.SetActive(!FallsEnabled);
        }
        [System.NonSerialized] public TourStage Tour;
        [HideInInspector] public Texture3D cavernBounce;
        [HideInInspector] public Vector3 cavernOrigin, cavernExtent;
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
            ledgeHalfWidths = null;
        }

        public void SetLedges(float[] widths)
        {
            if (widths.Length != Count) throw new System.ArgumentException("One half-width per sample required.");
            ledgeHalfWidths = widths;
        }

        public Vector3 Point(int index) => transform.TransformPoint(centerline[(index % Count + Count) % Count]);

        public Vector3 Sample(float distance)
        {
            float u = Mathf.Repeat(distance, length) * Count / length;
            int i = Mathf.FloorToInt(u);
            Vector3 a = Point(i), b = Point(i + 1);
            // A terrace stays level right up to its lip. Only the kart interpolates in flight.
            if (HasLedges && a.y - b.y > 1f) b.y = a.y;
            return Vector3.Lerp(a, b, u - i);
        }

        public Vector3 Forward(float distance)
        {
            var d = Sample(distance + .65f) - Sample(distance - .65f);
            if (HasLedges && Mathf.Abs(d.y) > 1f) d.y = 0f;
            return d.normalized;
        }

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

        public float SurfaceHeight(float station, float rightOffset) =>
            RoadHeight(station,rightOffset) + (Tour ? Tour.Cut.Height(station,rightOffset) : 0);

        public float RoadHeight(float station, float rightOffset)
        {
            float half = HalfWidth(station);
            float edge = Mathf.Clamp(rightOffset, -half, half);
            float y = Sample(station).y + edge * Bank(station);
            if(HasFork && HillFork.Active(station)) y+=HillFork.Height(station,edge,half);
            return y - VergeDrop * Mathf.InverseLerp(half, half + 1.45f, Mathf.Abs(rightOffset));
        }

        static float RampTangent(float s, float lip, float run, float h)
        {
            // SurfaceNormal samples a half-metre chord. Height follows h*u^2.
            float u=Mathf.Clamp01(1+(s-lip)/run);
            return h*u/run*Mathf.SmoothStep(1,0,Mathf.InverseLerp(lip,lip+4,s));
        }

        public Vector3 SurfaceNormal(float station, float rightOffset)
        {
            // The tyre contact follows the plane of the lane under the kart,
            // without tipping the entire vehicle down the curb's short bevel.
            if (Tour && Tour.Cut.Divided(station))
            {
                var cut = Tour.Cut;
                float u = rightOffset * cut.Side;
                float edge = cut.Median(station);
                if (u > edge)
                    rightOffset = cut.Side * Mathf.Clamp(u, edge+.7f, cut.Centre(station)+cut.Half-.7f);
                else rightOffset = cut.Side * Mathf.Min(u, edge-.3f);
            }
            Vector3 along = Sample(station + .25f) - Sample(station - .25f);
            along.y = SurfaceHeight(station + .25f, rightOffset) - SurfaceHeight(station - .25f, rightOffset);
            if (HasLedges && Mathf.Abs(along.y) > 1f) along.y = 0f;
            if (Tour)
            {
                // The tyre plane pitches up to the tangent at the lip, then
                // relaxes over the first few airborne metres. Sample the lane
                // profile here too so local and networked karts agree.
                var j = Tour.Jump;
                var g = Tour.Travel;
                if (j.Active && station > j.Lip-JumpProfile.Run && station < j.Lip+4f)
                    along.y += RampTangent(station,j.Lip,JumpProfile.Run,j.Height(j.Lip,rightOffset));
                if (g.Flight && station > g.Lip-TravelProfile.Run && station < g.Lip+4f)
                    along.y += RampTangent(station,g.Lip,TravelProfile.Run,g.Ramp(g.Lip,rightOffset));
            }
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
