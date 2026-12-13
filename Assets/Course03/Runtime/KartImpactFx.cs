using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    // Short, world-space contact accents. One reused renderer per racer, three
    // shared meshes, no particle prefabs, colliders or screen-space overlays.
    public sealed class KartImpactFx
    {
        static Mesh skid, splash, burst;
        static Material enamel;

        public static void Prepare()
        {
            if (enamel || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var shader = Resources.Load<Shader>("KartContact");
            if (!shader || !shader.isSupported) return;
            enamel = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            skid = Arcs();
            splash = Strokes(true);
            burst = Strokes(false);
        }
        static readonly int Tint = Shader.PropertyToID("_Color");
        MeshRenderer renderer;
        MeshFilter filter;
        MaterialPropertyBlock block;

        public void Hide()
        {
            if (renderer && renderer.enabled) renderer.enabled = false;
        }

        public void Show(Transform mount, KartImpact hit)
        {
            if (hit.kind == KartContact.None || !enamel) { Hide(); return; }
            bool scrape = hit.kind == KartContact.Rail || hit.kind == KartContact.Bump;
            bool slide = hit.kind == KartContact.Honey;
            bool guard = hit.kind == KartContact.Block;
            bool rain = hit.kind == KartContact.Cloud;
            bool water = hit.kind == KartContact.Balloon || rain;
            float t = hit.age / (slide ? .70f : scrape ? .31f : .42f);
            if (t >= 1) { Hide(); return; }

            if (!renderer)
            {
                var go = new GameObject("Contact strokes", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(mount, false);
                filter = go.GetComponent<MeshFilter>();
                renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = enamel;
                block = new MaterialPropertyBlock();
            }
            renderer.enabled = true;
            var shape = slide || guard ? skid : water ? splash : burst;
            if (filter.sharedMesh != shape) filter.sharedMesh = shape;
            float open = 1 - (1 - t) * (1 - t);
            float span = slide ? 1.18f + .67f * open : guard ? 1.04f + .74f * open :
                (scrape ? .78f : rain ? 1.01f : 1.38f) * (.54f + .57f * open);
            float height = slide ? .10f : guard ? .82f : rain ? 1.98f - open * 1.04f : water ? .15f : scrape ? .42f : .65f;
            var at = new Vector3(scrape ? -.86f * hit.side : 0, height, 0);
            var spin = slide ? 270 * t * hit.side : guard ? -105 * t : 16 * hit.side * t;
            var local = filter.transform;
            local.SetLocalPositionAndRotation(at, Quaternion.Euler(guard ? 26 : 0, spin, guard ? -23 : 0));
            local.localScale = new Vector3(span, rain ? .58f : water ? .53f + .69f * Sin(PI * t) : span, span);
            Color c = slide ? new Color(1,.64f,.08f) : guard ? new Color(.35f,1,.86f) :
                rain ? new Color(.58f,.69f,1) : water ? new Color(.21f,.78f,1) :
                hit.kind == KartContact.Ram ? new Color(1,.35f,.49f) :
                hit.kind == KartContact.Lantern ? new Color(1,.4f,.1f) : new Color(1,.78f,.24f);
            c.a = hit.strength * (1 - t * t) * .92f;
            block.SetColor(Tint, c);
            renderer.SetPropertyBlock(block);
        }

        // A few disjoint, tapered ribbons. The shader samples radial falloff
        // across each strip, softening the edge without an extra texture.
        static Mesh Arcs()
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int arc = 0; arc < 5; arc++)
            {
                for (int j = 0; j <= 12; j++)
                {
                    float u = j / 12f;
                    float a = (arc * 72 + u * 56) * Deg2Rad;
                    var d = new Vector3(Sin(a), 0, Cos(a));
                    var c = d * (.83f + .14f * u) + Vector3.up * (.055f * u + .06f * (arc % 2));
                    float width = .069f * Sin(PI * u);
                    if (j < 12) Quad(tri, v.Count);
                    v.Add(c - d * width);
                    v.Add(c + d * width);
                    uv.Add(new Vector2(.3f, .06f));
                    uv.Add(new Vector2(.3f, .94f));
                }
            }
            return MeshOf("Skid ribbons", v, uv, tri);
        }

        static Mesh Strokes(bool wet)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * PI / 8;
                var d = new Vector3(Sin(a), 0, Cos(a));
                var w = Vector3.Cross(d, Vector3.up) * (wet ? .099f : .11f);
                float level = i % 2 == 0 ? .48f : .18f;
                var start = d * .58f + Vector3.up * (wet ? .02f : level - .27f);
                var end = d * (i % 3 == 0 ? 1.28f : 1.03f) + Vector3.up * (wet ? level * 2 : level + .13f);
                Quad(tri, v.Count);
                v.Add(start - w);
                v.Add(start + w);
                v.Add(end - w * (wet ? 1.2f : .08f));
                v.Add(end + w * (wet ? 1.2f : .08f));
                uv.Add(Vector2.zero); uv.Add(Vector2.right);
                uv.Add(Vector2.up); uv.Add(Vector2.one);
            }
            return MeshOf(wet ? "Spray" : "Impact rays", v, uv, tri);
        }

        static void Quad(List<int> t, int i)
        {
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i + 2); t.Add(i + 1); t.Add(i + 3);
        }

        static Mesh MeshOf(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        public static void Tyres(Transform mount, Color color, int pairs, Vector3 velocity)
        {
            if (!Course03Fx.material || !Application.isPlaying) return;
            for (int i = 0; i < pairs; i++)
            {
                float progress = (i + .5f) / pairs;
                for (int side = -1; side <= 1; side += 2)
                {
                    var v = velocity * .45f + mount.right * (side * (1.6f + progress * 2)) +
                        Vector3.up * (1.9f - progress) - mount.forward * (1 + 2 * progress);
                    Course03Fx.Emit(mount.TransformPoint(side * .52f, .12f, -.8f), v, color, .18f + .16f * progress, .25f);
                }
            }
        }
    }
}
