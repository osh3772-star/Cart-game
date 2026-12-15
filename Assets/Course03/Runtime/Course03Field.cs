using System.Collections.Generic;
using UnityEngine;

namespace KartUnity.Courses
{
    // A kart on the track as the other karts see it: one simulated here (Course03Drive) or on another PC (RemoteKart).
    // Bumps, slipstream, homing balloons, clouds and the minimap all read KartField.All.
    public interface IKartBody
    {
        int RaceSlot { get; }          // 0-based grid slot, -1 when unknown
        Vector3 Position { get; }
        Vector3 Velocity { get; }      // planar, m/s
        float Weight { get; }          // 1 = basic kart; heavier karts push lighter ones away
        float Progress { get; }        // laps * lap length + station: higher is further ahead
        float Station { get; }         // distance along the lap
        float Side { get; }            // offset to the right of the centreline
        bool Protected { get; }       // in rescue or in the brief return grace period
        bool Rocket { get; }           // a rocket candy rams everything it touches
    }

    public static class KartField
    {
        public static readonly List<IKartBody> All = new List<IKartBody>();
        public static readonly int[] SlotDrivers = { 0, 1, 2, 3, 0, 1, 2, 3 };

        public static IKartBody Slot(int slot)
        {
            foreach (var k in All) if (k.RaceSlot == slot && !k.Protected) return k;
            return null;
        }

        // The kart just ahead of `me` on the race order (smallest lead), or null when `me` leads.
        public static IKartBody Ahead(IKartBody me)
        {
            IKartBody best = null; float gap = float.PositiveInfinity;
            foreach (var k in All)
            {
                if (k == me || k.Protected) continue;
                float d = k.Progress - me.Progress;
                if (d > .5f && d < gap) { gap = d; best = k; }
            }
            return best;
        }
    }

    // Shared pool of soft billboard dots (spark shader) for drift sparks, boost puffs, bump stars, splashes and rain.
    // Every camera turns the dots to face itself just before it renders, so split screen views all see them round.
    public class Course03Fx : MonoBehaviour
    {
        public static Material material;
        static Course03Fx instance;
        const int PoolSize = 320;

        class Dot { public Transform t; public MeshRenderer r; public Vector3 v; public float life, age, size, gravity; public Color color; }
        readonly List<Dot> dots = new List<Dot>();
        MaterialPropertyBlock block;
        int cursor;

        public static void Emit(Vector3 position, Vector3 velocity, Color color, float size, float life, float gravity = 6f)
        {
            if (!material || !Application.isPlaying) return;   // editor probes (MeadowAudit) drive karts in edit mode, where Awake never builds the pool
            if (!instance) instance = new GameObject("Kart effects").AddComponent<Course03Fx>();
            instance.Spawn(position, velocity, color, size, life, gravity);
        }

        // A round burst: `count` dots flying out from `at`.
        public static void Burst(Vector3 at, Color color, int count, float speed, float size, float life, float up = 1.5f, float gravity = 6f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) * .6f;
                Emit(at, dir.normalized * speed * Random.Range(.55f, 1f) + Vector3.up * up * Random.Range(.5f, 1f), color, size * Random.Range(.75f, 1.2f), life * Random.Range(.8f, 1.15f), gravity);
            }
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            var quad = new Mesh { name = "Fx quad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Fx", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false); go.SetActive(false);
                go.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                dots.Add(new Dot { t = go.transform, r = r });
            }
        }

        void OnEnable() => Camera.onPreCull += Face;
        void OnDisable() => Camera.onPreCull -= Face;

        void Spawn(Vector3 position, Vector3 velocity, Color color, float size, float life, float gravity)
        {
            if (dots.Count == 0) return;
            Dot d = null;
            for (int n = 0; n < dots.Count && d == null; n++)
            {
                var c = dots[(cursor + n) % dots.Count];
                if (!c.t.gameObject.activeSelf) d = c;
            }
            if (d == null) d = dots[cursor];          // all busy: reuse the oldest slot
            cursor = (dots.IndexOf(d) + 1) % dots.Count;
            d.t.position = position; d.v = velocity; d.color = color; d.size = size; d.life = Mathf.Max(.05f, life); d.age = 0f; d.gravity = gravity;
            d.t.localScale = Vector3.one * size;
            d.t.gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var d in dots)
            {
                if (!d.t.gameObject.activeSelf) continue;
                d.age += dt;
                if (d.age >= d.life) { d.t.gameObject.SetActive(false); continue; }
                d.v += Vector3.down * d.gravity * dt;
                d.t.position += d.v * dt;
                float k = 1f - d.age / d.life;
                d.t.localScale = Vector3.one * d.size * (.45f + .55f * k);
                block.SetColor("_Color", d.color * (.9f + .9f * k));
                d.r.SetPropertyBlock(block);
            }
        }

        void Face(Camera cam)
        {
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            foreach (var d in dots)
                if (d.t.gameObject.activeSelf) d.t.rotation = Quaternion.LookRotation(d.t.position - eye);
        }
    }

    // Small vertex-coloured meshes for the pastel material: the dark cloud and the rocket candy.
    public static class KartProps
    {
        static Mesh cloud, rocket;

        public static Mesh Cloud()
        {
            if (cloud) return cloud;
            var b = new Builder();
            var grey = new Color(.42f, .44f, .52f); var light = new Color(.6f, .62f, .7f);
            b.Sphere(new Vector3(0, 0, 0), new Vector3(.75f, .5f, .6f), grey, light);
            b.Sphere(new Vector3(-.62f, -.08f, .05f), new Vector3(.5f, .38f, .45f), grey, light);
            b.Sphere(new Vector3(.64f, -.06f, -.04f), new Vector3(.52f, .4f, .46f), grey, light);
            b.Sphere(new Vector3(.18f, .26f, .1f), new Vector3(.5f, .42f, .45f), grey, light);
            b.Sphere(new Vector3(-.25f, .2f, -.15f), new Vector3(.42f, .36f, .4f), grey, light);
            return cloud = b.Build("Dark cloud");
        }

        // A striped candy rocket lying along +z (nose forward), about 1 m long.
        public static Mesh Rocket()
        {
            if (rocket) return rocket;
            var b = new Builder();
            var pink = new Color(1f, .45f, .66f); var white = new Color(1f, .97f, .94f);
            for (int i = 0; i < 6; i++) b.Ring(-.45f + i * .14f, -.45f + (i + 1) * .14f, .2f, .2f, i % 2 == 0 ? pink : white);
            b.Ring(.39f, .62f, .2f, .02f, pink);                                     // nose
            b.Ring(-.55f, -.45f, .12f, .2f, new Color(.55f, .5f, .62f));             // nozzle
            return rocket = b.Build("Rocket candy");
        }

        class Builder
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();

            public void Sphere(Vector3 center, Vector3 radius, Color bottom, Color top)
            {
                const int Lat = 8, Lon = 12;
                int start = v.Count;
                for (int a = 0; a <= Lat; a++)
                {
                    float th = Mathf.PI * a / Lat;
                    for (int o = 0; o <= Lon; o++)
                    {
                        float ph = 2f * Mathf.PI * o / Lon;
                        var unit = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        v.Add(center + Vector3.Scale(unit, radius));
                        n.Add(new Vector3(unit.x / radius.x, unit.y / radius.y, unit.z / radius.z).normalized);
                        c.Add(Color.Lerp(bottom, top, unit.y * .5f + .5f));
                    }
                }
                for (int a = 0; a < Lat; a++)
                    for (int o = 0; o < Lon; o++)
                    {
                        int i0 = start + a * (Lon + 1) + o, i1 = i0 + Lon + 1;
                        t.AddRange(new[] { i0, i0 + 1, i1, i0 + 1, i1 + 1, i1 });
                    }
            }

            // A frustum along z from z0 (radius r0) to z1 (radius r1), with caps.
            public void Ring(float z0, float z1, float r0, float r1, Color color)
            {
                const int Sides = 14;
                int start = v.Count;
                float slope = (r0 - r1) / Mathf.Max(.001f, z1 - z0);
                for (int s = 0; s <= Sides; s++)
                {
                    float a = 2f * Mathf.PI * s / Sides;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    var normal = (dir + Vector3.forward * slope).normalized;
                    v.Add(dir * r0 + Vector3.forward * z0); n.Add(normal); c.Add(color);
                    v.Add(dir * r1 + Vector3.forward * z1); n.Add(normal); c.Add(color);
                }
                for (int s = 0; s < Sides; s++)
                {
                    int i = start + s * 2;
                    t.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
                Cap(z0, r0, -1, color); Cap(z1, r1, 1, color);
            }

            void Cap(float z, float r, int facing, Color color)
            {
                if (r < .01f) return;
                const int Sides = 14;
                int centre = v.Count;
                v.Add(Vector3.forward * z); n.Add(Vector3.forward * facing); c.Add(color);
                for (int s = 0; s <= Sides; s++)
                {
                    float a = 2f * Mathf.PI * s / Sides;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); n.Add(Vector3.forward * facing); c.Add(color);
                }
                for (int s = 0; s < Sides; s++)
                {
                    if (facing > 0) t.AddRange(new[] { centre, centre + 1 + s, centre + 2 + s });
                    else t.AddRange(new[] { centre, centre + 2 + s, centre + 1 + s });
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }

    // High-resolution 512x512 SDF anti-aliased course minimap with Trilinear mipmaps & expressive driver portrait pins!
    public static class Course03Minimap
    {
        const int N = 512;
        static Course03Track cached;
        static Texture2D texture;
        static Vector2 origin;
        static float scale;   // pixels per metre

        static void Build(Course03Track course)
        {
            cached = course;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < course.Count; i++)
            {
                var p = course.Point(i);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            float size = Mathf.Max(maxX - minX, maxZ - minZ, 1f);
            scale = (N - 86) / size;
            origin = new Vector2((minX + maxX) * .5f, (minZ + maxZ) * .5f);
            if (!texture) texture = new Texture2D(N, N, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp, name = "Minimap" };
            var px = new Color32[N * N];
            // Soft warm drop shadow + bold cocoa outline + crisp cream track ribbon (anti-aliased SDF coverage!)
            Stamp(px, course, 14.2f, new Color32(107, 74, 58, 72), new Vector2(2.5f, -3.5f));
            Stamp(px, course, 13.4f, new Color32(107, 74, 58, 248));
            Stamp(px, course, 8.2f, new Color32(255, 250, 238, 255));
            if(course.Tour)
            {
                var travel=course.Tour.Travel;
                void Band(float start,float end,Color32 paint)
                {
                    for(float s=start;s<end;s+=.42f)
                        Dot(px,ToPixel(course.Sample(s)),8.0f,paint);
                }
                if(travel.Water) Band(travel.Start,travel.End,new Color32(14,154,190,255));
                if(travel.Flight) Band(travel.Lip-TravelProfile.Run,travel.Lip+travel.Span*.71f,new Color32(172,80,170,255));
            }
            // Checkered start / finish bar across the track (high-res 512px anti-aliased!)
            Vector3 s0 = course.Sample(0f), side = Vector3.Cross(Vector3.up, course.Forward(0f)).normalized * 8.5f;
            for (int seg = -4; seg <= 4; seg++)
            {
                float u = seg / 4f;
                Color32 c = (seg & 1) == 0 ? new Color32(74, 48, 36, 255) : new Color32(253, 218, 113, 255);
                Dot(px, ToPixel(s0 + side * u), 4.4f, c);
            }
            texture.SetPixels32(px); texture.Apply(true, false);
        }

        static Vector2 ToPixel(Vector3 world) => new Vector2(N * .5f + (world.x - origin.x) * scale, N * .5f + (world.z - origin.y) * scale);

        static void Stamp(Color32[] px, Course03Track course, float radius, Color32 color, Vector2 pixelOffset = default)
        {
            float step = .6f / scale;
            for (float s = 0; s < course.Length; s += step)
            {
                var p = course.Sample(s);
                if (!course.HasFork || !HillFork.Active(s)) { Dot(px, ToPixel(p) + pixelOffset, radius, color); continue; }
                float split = HillFork.Extra(s) / 2.53f;
                var offset = Vector3.Cross(Vector3.up, course.Forward(s)).normalized * (4.99f * split);
                float ink = radius * (1 - .34f * split);
                Dot(px, ToPixel(p - offset) + pixelOffset, ink, color);
                Dot(px, ToPixel(p + offset) + pixelOffset, ink, color);
            }
        }

        // Smooth SDF anti-aliased alpha-compositing disc stamp (zero stair-step jagged pixels!)
        static void Dot(Color32[] px, Vector2 c, float radius, Color32 color)
        {
            float outer = radius + 1.25f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - outer)), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(c.x + outer));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - outer)), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(c.y + outer));
            float srcA0 = color.a / 255f;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - c.x;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float cov = Mathf.Clamp01(radius + 0.75f - dist);
                    if (cov <= 0.001f) continue;
                    int idx = y * N + x;
                    float sa = srcA0 * cov;
                    Color32 dst = px[idx];
                    if (sa >= 0.995f) { px[idx] = new Color32(color.r, color.g, color.b, 255); continue; }
                    float da = dst.a / 255f;
                    float outA = sa + da * (1f - sa);
                    if (outA <= 0.001f) continue;
                    byte nr = (byte)Mathf.RoundToInt((color.r * sa + dst.r * da * (1f - sa)) / outA);
                    byte ng = (byte)Mathf.RoundToInt((color.g * sa + dst.g * da * (1f - sa)) / outA);
                    byte nb = (byte)Mathf.RoundToInt((color.b * sa + dst.b * da * (1f - sa)) / outA);
                    px[idx] = new Color32(nr, ng, nb, (byte)Mathf.RoundToInt(outA * 255f));
                }
            }
        }

        // `r` is in the current GUI group's coordinates.
        public static void Draw(Rect r, Course03Track course, IKartBody me, IEnumerable<Vector3> balloons = null)
        {
            if (!course) return;
            if (cached != course || !texture) Build(course);
            // Hand-painted stitched-parchment minimap scroll with expressive Character Face Portrait Pins!
            var was = GUI.color;
            KartUnity.Game.GameUi.CardBox(r, null, 20f, null, 4f);
            var inner = KartUnity.Game.GameUi.CardContentRect(r, 0f);
            GUI.color = Color.white;
            GUI.DrawTexture(inner, texture, ScaleMode.StretchToFill, true);
            float k = inner.width / N;
            Vector2 ToGui(Vector3 w) { var p = ToPixel(w); return new Vector2(inner.x + p.x * k, inner.yMax - p.y * k); }
            if (balloons != null)
                foreach (var b in balloons)
                {
                    var p = ToGui(b);
                    Disc(p, 4.5f, new Color(.42f, .29f, .23f));
                    Disc(p, 3.2f, new Color(.97f, .52f, .60f));
                }
            bool compact = r.width < 130f;
            float rivalSz = compact ? 15f : 20f;
            float mySz = compact ? 19f : 26f;
            foreach (var kart in KartField.All)
            {
                if (kart == me) continue;
                var pt = ToGui(kart.Position);
                int rs = Mathf.Max(0, kart.RaceSlot);
                int drv = rs < KartField.SlotDrivers.Length ? KartField.SlotDrivers[rs] : rs % KartUnity.Game.KartRoster.DriverNames.Length;
                Color ring = KartUnity.Game.KartRoster.SlotColors[rs % 4];
                KartUnity.Game.GameUi.DrawDriverPortrait(new Rect(pt.x - rivalSz * 0.5f, pt.y - rivalSz * 0.5f, rivalSz, rivalSz), drv, ring, false);
            }
            if (me != null)
            {
                var p = ToGui(me.Position);
                int ms = Mathf.Max(0, me.RaceSlot);
                int myDrv = ms < KartField.SlotDrivers.Length ? KartField.SlotDrivers[ms] : ms % KartUnity.Game.KartRoster.DriverNames.Length;
                float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f);
                float sz = mySz * pulse;
                Disc(p, sz * 0.60f, new Color(.992f, .855f, .445f, .78f));
                KartUnity.Game.GameUi.DrawDriverPortrait(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), myDrv, KartUnity.Game.GameUi.Cocoa, true);
            }
            GUI.color = was;
        }

        static void Disc(Vector2 c, float radius, Color color) =>
            GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
    }
}
