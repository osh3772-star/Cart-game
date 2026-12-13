using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Garage
{
    // Render-only hover rig. The pilot shares the bank and lift, the road contact remains at track height.
    public sealed class StarDrive : MonoBehaviour
    {
        public Material effect;
        public AudioClip hum, chargeLoop;
        static readonly Color Ice = new Color(.09f, .93f, 1);
        static readonly Color Lemon = new Color(1, .78f, .13f);
        static readonly Color Rose = new Color(1, .16f, .64f);
        static readonly Color[] Tiers = { Ice, new Color(.13f, .48f, 1), new Color(1, .39f, .05f), Rose };
        static readonly int Phase = Shader.PropertyToID("_Phase");

        // All moving elements share one draw and one reusable buffer per kart, including split-screen.
        readonly List<Vector3> points = new List<Vector3>(512);
        readonly List<Color> colors = new List<Color>(512);
        readonly List<Vector4> uv = new List<Vector4>(512);
        readonly List<int> triangles = new List<int>(768);
        Mesh mesh;
        MeshRenderer display;
        MaterialPropertyBlock props;
        float clock, throttle, thrust, turn, burst, charge, floor;
        bool boosting, wet, air, drifting;
        int level;

        public void Bind()
        {
            var obj = new GameObject("Starlight");
            obj.transform.SetParent(transform, false);
            obj.layer = gameObject.layer;
            mesh = new Mesh { name = "Star light field" };
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            display = obj.AddComponent<MeshRenderer>();
            display.sharedMaterial = effect;
            display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            display.receiveShadows = false;
            props = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        public void Rest(Transform lean)
        {
            clock = throttle = thrust = turn = burst = charge = 0;
            floor = 1;
            boosting = wet = air = drifting = false;
            level = 0;
            Tick(lean, 0, 0, 0);
        }

        public void SetState(bool boost, bool drift, int tier, bool water, bool airborne)
        {
            if ((boost && !boosting) || (!airborne && air)) burst = 1;
            if (drift && tier > level) charge = 1;
            level = drift ? Clamp(tier, 0, 3) : 0;
            boosting = boost;
            drifting = drift;
            wet = water;
            air = airborne;
        }

        public float Tick(Transform lean, float speed, float steer, float dt)
        {
            clock += dt;
            throttle = Lerp(throttle, Clamp01(speed / 22), 1 - Exp(-dt * 9));
            thrust = MoveTowards(thrust, boosting ? 1 : 0, dt * (boosting ? 8 : 3));
            turn = Lerp(turn, steer * throttle, 1 - Exp(-dt * 7));
            burst = Max(0, burst - dt * 2);
            charge = Max(0, charge - dt * 2.8f);
            floor = air ? 0 : MoveTowards(floor, 1, dt * 8);
            float roll = -turn * (drifting ? 11 : 7);
            float lift = .054f + .042f * Sin(clock * 3.25f) + .045f * thrust;
            lean.SetLocalPositionAndRotation(Vector3.up * lift,
                Quaternion.Euler(1.25f * Sin(clock * 3.25f + 1) - 3 * thrust, 0, roll));

            points.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
            Color tint = Color.Lerp(wet && level == 0 ? new Color(.2f, .74f, 1) : Tiers[level], Lemon, thrust);
            if (floor > 0)
            {
                var flat = Quaternion.Inverse(lean.localRotation);
                var center = flat * (Vector3.up * (.095f - lift));
                float radius = 1.22f + .09f * throttle;
                Quad(center, flat * Vector3.right * radius, flat * Vector3.forward * radius, 0, 0, Alpha(tint, .91f * floor));
                if (burst > 0)
                {
                    float reach = 1.1f + 1.22f * (1 - burst);
                    Quad(center, flat * Vector3.right * reach, flat * Vector3.forward * reach, 0, 0, Alpha(tint, burst * .78f));
                }
            }
            for (int j = 0; j < 9; j++)
            {
                float a = 6.283185f * j / 9 + clock * 1.85f;
                float h = .48f + .28f * Sin(a * 3 + clock * 2.2f);
                var p = new Vector3(1.12f * Cos(a), h, 1.02f * Sin(a));
                Sprite(p, .045f + .044f * h + .041f * charge, j % 3 == 0 ? Lemon : tint, .81f - .5f * throttle + .55f * charge, 3);
            }
            Engine(-1, tint);
            Engine(1, tint);
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(new Vector3(0, .6f, -1.35f), new Vector3(5.5f, 4, 8));
            props.SetFloat(Phase, clock);
            display.SetPropertyBlock(props);
            return roll;
        }

        void Engine(int side, Color tint)
        {
            var nozzle = new Vector3(side * .369f, .645f, -1.116f);
            float hot = .12f + .65f * throttle + .23f * thrust;
            float length = .09f + throttle * (wet ? .72f : 1.17f) + thrust * 1.62f + charge * .18f;
            float width = .142f + .045f * hot + .082f * thrust;
            float pulse = Sin(clock * 5.3f);
            Quad(nozzle + Vector3.forward * .036f, Vector3.right * .285f, Vector3.up * .285f, 1, side, Alpha(tint, .77f + .08f * pulse + .15f * hot));

            // A soft core sits on top of the opaque lens, the rotor is recessed behind it.
            Sprite(nozzle, .17f + .028f * hot, tint, .78f + .18f * hot, 7);
            // Crossed sheets keep the jet visible from both chase and side cameras.
            Vector3 prior = nozzle;
            float priorWidth = width;
            for (int i = 1; i <= 10; i++)
            {
                float u = i * .1f;
                var p = Path(nozzle, u, length, side);
                float w = width * (1 - .82f * u) * (1 + .12f * Sin(clock * 17 - u * 22));
                Color c = Color.Lerp(tint, thrust > .2f ? Rose : new Color(.45f,.24f,1), u * .9f);
                Ribbon(prior, p, Vector3.right, priorWidth, w, u, Alpha(c, hot));
                Ribbon(prior, p, Vector3.up, priorWidth, w, u, Alpha(c, hot * .84f));
                prior = p;
                priorWidth = w;
            }

            // A pulse travels out of each nozzle on every surge.
            if (thrust > .01f || charge > .01f)
            {
                for (int j = 0; j < 2; j++)
                {
                    float u = Repeat(clock * 2.8f + j * .5f, 1);
                    float r = .19f + .15f * u;
                    Quad(Path(nozzle, .54f * u, length, side), Vector3.right * r, Vector3.up * r,
                        6, 0, Alpha(tint, Sin(u * PI) * .78f * Max(thrust, charge)));
                }
            }
            // Staggered paths make a continuous stream without allocating a particle per frame.
            for (int j = 0; j < 17; j++)
            {
                float t = Repeat(clock * 1.41f + .618034f * j + side * .15f + .018f * Sin(j + clock * 3), 1);
                float a = j * 1.37f + side * (clock * 1.65f + t * 1.6f);
                float spread = (.091f + .36f * t) * (1 + .56f * burst + .34f * thrust);
                var p = Path(nozzle, t, length + .54f, side);
                p += new Vector3(Cos(a) * spread, Sin(a) * spread * .75f + (wet ? t * t * .66f : .04f), 0);
                float fade = Sin(t * PI);
                var c = j % 3 == 0 ? Lemon : j % 3 == 1 ? tint : Color.Lerp(tint, Color.white, .68f);
                float scale = .034f + .025f * (j % 3) + .029f * thrust;
                Sprite(p, scale * (.38f + .72f * fade), wet ? new Color(.50f,.97f,1) : c,
                    fade * (.065f + .91f * throttle + .15f * burst + .15f * thrust), wet ? 4 : j % 4 == 0 ? 5 : 3);
            }
        }

        Vector3 Path(Vector3 p, float t, float length, int side)
        {
            p.z -= t * length;
            p.x += t * t * length * (turn * .29f + side * .049f);
            p.y += (.029f * Sin(clock * 13 - t * 8 + side) + (wet ? .17f : .045f)) * t;
            return p;
        }

        static Color Alpha(Color c, float alpha) { c.a = Clamp01(alpha); return c; }

        void Sprite(Vector3 p, float size, Color c, float alpha, int mode)
        {
            Quad(p, Vector3.zero, Vector3.zero, mode, size, Alpha(c, alpha));
        }

        void Quad(Vector3 c, Vector3 x, Vector3 y, int mode, float param, Color color)
        {
            Face(c - x - y, c + x - y, c + x + y, c - x + y, -1, 1, mode, param, color);
        }

        void Ribbon(Vector3 a, Vector3 b, Vector3 axis, float w1, float w2, float u, Color c)
        {
            Face(a - axis * w1, a + axis * w1, b + axis * w2, b - axis * w2, u - .1f, u, 2, 0, c);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1, int mode, float param, Color tint)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int n = 0; n < 4; n++) colors.Add(tint);
            uv.Add(new Vector4(-1, v0, mode, param)); uv.Add(new Vector4(1, v0, mode, param));
            uv.Add(new Vector4(1, v1, mode, param)); uv.Add(new Vector4(-1, v1, mode, param));
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }
    }
}
