using System.Collections.Generic;
using UnityEngine;
using KartUnity.Game;
using KartUnity.Garage;

namespace KartUnity.Online
{
    // Live 3D Celebration Podium rendered for the Race Results screen (StageLayer = 29, isolated from LobbyStage layer 30).
    // Spawns the actual top-3 finishing karts & characters standing atop tiered pastel butter-gold / sky-silver / apricot-bronze pedestals
    // performing cheerful looping victory animations!
    public class ResultsPodium : MonoBehaviour
    {
        const int PodiumLayer = 29;
        public const float Aspect = 1280f / 360f;

        Camera cam;
        RenderTexture picture;
        readonly List<Entry> entries = new List<Entry>();
        bool visuals;

        public bool HasPicture => visuals && picture != null;

        class Entry
        {
            public int rank; // 1, 2, 3
            public Transform mount, pivot;
            public GarageRig rig;
            public Vector3 pilotRest;
            public Quaternion pilotRestRot;
            public string label;
        }

        public static ResultsPodium Create(GarageCatalog catalog, GameObject fallback, IList<(int driver, int vehicle, int paint, string name)> topThree)
        {
            var go = new GameObject("Results podium stage");
            var podium = go.AddComponent<ResultsPodium>();
            podium.Build(catalog, fallback, topThree);
            return podium;
        }

        void Build(GarageCatalog catalog, GameObject fallback, IList<(int driver, int vehicle, int paint, string name)> topThree)
        {
            visuals = !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (!visuals || topThree == null || topThree.Count == 0) return;

            transform.position = new Vector3(0f, 1100f, 0f);
            picture = new RenderTexture(1600, 440, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "ResultsPodium" };

            cam = new GameObject("Podium camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 2.55f, -8.4f);
            cam.transform.LookAt(transform.position + new Vector3(0f, 1.25f, 0f));
            cam.orthographic = true;
            cam.orthographicSize = 1.92f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.allowHDR = false;
            cam.cullingMask = 1 << PodiumLayer;
            cam.targetTexture = picture;
            foreach (var other in Camera.allCameras) if (other != cam) other.cullingMask &= ~(1 << PodiumLayer);

            // Standard Olympic / Kart-racer podium layout: 1st Center (tall), 2nd Left (medium), 3rd Right (low)
            float[] xs = { 0f, -2.65f, 2.65f };
            float[] heights = { 0.56f, 0.34f, 0.18f };
            float[] yaws = { 180f, 166f, 194f };
            Color[] pedCols = { new Color(.98f, .84f, .42f), new Color(.76f, .88f, .96f), new Color(.94f, .68f, .50f) };

            int count = Mathf.Min(3, topThree.Count);
            Shader litShader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            for (int idx = 0; idx < count; idx++)
            {
                var info = topThree[idx];
                float h = heights[idx];

                // Tiered matte pastel storybook pedestal cylinder + cocoa base rim + cream cap disc
                var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rim.name = "PedestalBase_" + (idx + 1);
                rim.transform.SetParent(transform, false);
                rim.transform.localPosition = new Vector3(xs[idx], -0.11f, 0f);
                rim.transform.localScale = new Vector3(2.22f, 0.04f, 1.72f);
                var col0 = rim.GetComponent<Collider>(); if (col0) Destroy(col0);
                var mr0 = rim.GetComponent<MeshRenderer>();
                if (mr0 && litShader)
                {
                    var mat0 = new Material(litShader) { color = GameUi.Cocoa };
                    if (mat0.HasProperty("_Glossiness")) mat0.SetFloat("_Glossiness", 0.08f);
                    mr0.material = mat0;
                    mr0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                rim.layer = PodiumLayer;

                var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ped.name = "Pedestal_" + (idx + 1);
                ped.transform.SetParent(transform, false);
                ped.transform.localPosition = new Vector3(xs[idx], h * 0.5f - 0.12f, 0f);
                ped.transform.localScale = new Vector3(2.08f, h * 0.5f, 1.58f);
                var col = ped.GetComponent<Collider>(); if (col) Destroy(col);
                var mr = ped.GetComponent<MeshRenderer>();
                if (mr && litShader)
                {
                    var mat = new Material(litShader) { color = pedCols[idx] };
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.10f);
                    mr.material = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                ped.layer = PodiumLayer;

                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = "PedestalCap_" + (idx + 1);
                cap.transform.SetParent(transform, false);
                cap.transform.localPosition = new Vector3(xs[idx], h - 0.10f, 0f);
                cap.transform.localScale = new Vector3(2.18f, 0.045f, 1.68f);
                var col2 = cap.GetComponent<Collider>(); if (col2) Destroy(col2);
                var mr2 = cap.GetComponent<MeshRenderer>();
                if (mr2 && litShader)
                {
                    var mat2 = new Material(litShader) { color = GameUi.Cream };
                    if (mat2.HasProperty("_Glossiness")) mat2.SetFloat("_Glossiness", 0.08f);
                    mr2.material = mat2;
                    mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                cap.layer = PodiumLayer;

                // Spawn the actual winning racer & kart atop the pedestal
                var mount = new GameObject("Winner_" + (idx + 1)).transform;
                mount.SetParent(transform, false);
                mount.localPosition = new Vector3(xs[idx], h - 0.06f, 0f);
                mount.localRotation = Quaternion.Euler(0f, yaws[idx], 0f);

                var rig = catalog ? catalog.Spawn(Mathf.Clamp(info.driver, 0, KartRoster.DriverNames.Length - 1), Mathf.Clamp(info.vehicle, 0, KartRoster.VehicleNames.Length - 1), mount) : null;
                var visual = rig ? rig.gameObject : fallback ? Instantiate(fallback, mount) : null;
                if (rig) rig.SetBodyColor(new Color32((byte)(info.paint >> 16), (byte)(info.paint >> 8), (byte)info.paint, 255));
                if (!visual) continue;

                foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PodiumLayer;
                foreach (var r in visual.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                Transform pivot = null;
                Vector3 pilotRest = Vector3.zero;
                Quaternion pilotRestRot = Quaternion.identity;
                var pilot = rig ? rig.pilot : visual;
                var parent = rig ? rig.geometry : mount;
                if (pilot)
                {
                    var rs = pilot.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        Bounds b = rs[0].bounds;
                        foreach (var r in rs) b.Encapsulate(r.bounds);
                        pivot = new GameObject("Podium pilot pivot").transform;
                        pivot.SetParent(parent, false);
                        pivot.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), parent.rotation);
                        pivot.gameObject.layer = PodiumLayer;
                        pilot.transform.SetParent(pivot, true);
                        pilotRest = pivot.localPosition;
                        pilotRestRot = pivot.localRotation;
                    }
                    else
                    {
                        pivot = pilot.transform;
                        pilotRest = pivot.localPosition;
                        pilotRestRot = pivot.localRotation;
                    }
                }

                entries.Add(new Entry { rank = idx + 1, mount = mount, pivot = pivot, rig = rig, pilotRest = pilotRest, pilotRestRot = pilotRestRot, label = info.name });
            }
        }

        void LateUpdate()
        {
            if (!visuals || !cam || !cam.enabled) return;
            float t = Time.unscaledTime;
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.rig) e.rig.Tick(0f, Mathf.Sin(t * 1.4f + i) * 0.3f, udt);
                if (!e.pivot) continue;
                if (e.rank == 1)
                {
                    // Joyous double celebration hop for the 1st-place champion!
                    float cyc = Mathf.Repeat(t, 1.8f);
                    float hop = cyc < 0.42f ? 0.34f * 4f * (cyc / 0.42f) * (1f - cyc / 0.42f)
                              : cyc < 0.84f ? 0.22f * 4f * ((cyc - 0.42f) / 0.42f) * (1f - (cyc - 0.42f) / 0.42f) : 0f;
                    e.pivot.localPosition = e.pilotRest + Vector3.up * hop;
                    e.pivot.localRotation = e.pilotRestRot * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 7f) * 8f);
                }
                else if (e.rank == 2)
                {
                    float cyc = Mathf.Repeat(t + 0.55f, 2.1f);
                    float hop = cyc < 0.36f ? 0.18f * 4f * (cyc / 0.36f) * (1f - cyc / 0.36f) : 0f;
                    e.pivot.localPosition = e.pilotRest + Vector3.up * hop;
                    e.pivot.localRotation = e.pilotRestRot * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 4.8f) * 6f);
                }
                else
                {
                    float bob = 0.06f * Mathf.Abs(Mathf.Sin(t * 3.8f));
                    e.pivot.localPosition = e.pilotRest + Vector3.up * bob;
                    e.pivot.localRotation = e.pilotRestRot * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.8f) * 5f);
                }
            }
        }

        public void Draw(Rect r, Texture2D scenery)
        {
            // Framed sunlit storybook window behind the 3D podium
            if (scenery)
                GUI.DrawTexture(r, scenery, ScaleMode.ScaleAndCrop, false, 0, Color.white, Vector4.zero, new Vector4(18, 18, 14, 14));
            else
                GameUi.Fill(r, GameUi.Sky, 18f);

            // Soft rotating golden sunburst behind 1st-place champion!
            GameUi.DrawRotatingSunburst(new Vector2(r.center.x, r.y + r.height * 0.44f), r.height * 0.72f, GameUi.WithAlpha(GameUi.SunSoft, 0.72f), 12f);

            // Soft cream glow along horizon so karts pop cleanly
            GameUi.Fill(new Rect(r.x, r.yMax - 36f, r.width, 36f), new Color(GameUi.Meadow.r, GameUi.Meadow.g, GameUi.Meadow.b, .65f), 12f);

            // Natural Catenary Curved Festival Bunting swags across podium ceremony sky!
            GameUi.DrawCatenaryBunting(new Vector2(r.x - 10f, r.y + 4f), new Vector2(r.center.x - 36f, r.y - 4f), 26f, 8, 16f, Time.unscaledTime, 0.92f);
            GameUi.DrawCatenaryBunting(new Vector2(r.center.x + 36f, r.y - 4f), new Vector2(r.xMax + 10f, r.y + 4f), 26f, 8, 16f, Time.unscaledTime + 1.1f, 0.92f);

            if (!visuals || !picture)
            {
                GameUi.Outline(r, GameUi.Cocoa, 2.2f, 18f);
                return;
            }

            GUI.DrawTexture(r, picture, ScaleMode.ScaleToFit, true);

            // Rank crown & waving checkered flags + pedestal numbers
            float cx = r.center.x;
            float bob = Mathf.Sin(Time.unscaledTime * 4.5f) * 3f;
            if (GameUi.CrownGold)
                GameUi.DrawRotated(GameUi.CrownGold, new Rect(cx - 26f, r.y + 8f + bob, 52f, 42f), -8f + Mathf.Sin(Time.unscaledTime * 3f) * 4f);
            if (GameUi.FlagCheckered)
            {
                GameUi.DrawRotated(GameUi.FlagCheckered, new Rect(r.x + 14f, r.yMax - 70f, 54f, 54f), -12f + Mathf.Sin(Time.unscaledTime * 3.5f) * 4f);
                GameUi.DrawRotated(GameUi.FlagCheckered, new Rect(r.xMax - 68f, r.yMax - 70f, 54f, 54f), 12f - Mathf.Sin(Time.unscaledTime * 3.5f) * 4f);
            }

            // Pedestal number medallions ("1", "2", "3")
            DrawPedestalNum(new Rect(cx - 18f, r.yMax - 36f, 36f, 28f), "1", GameUi.Gold);
            if (entries.Count >= 2) DrawPedestalNum(new Rect(cx - r.width * 0.255f - 16f, r.yMax - 30f, 32f, 24f), "2", GameUi.Silver);
            if (entries.Count >= 3) DrawPedestalNum(new Rect(cx + r.width * 0.255f - 16f, r.yMax - 26f, 32f, 22f), "3", GameUi.Bronze);

            GameUi.Outline(r, GameUi.Cocoa, 2.2f, 18f);
        }

        static void DrawPedestalNum(Rect r, string txt, Color col)
        {
            GameUi.Fill(r, col, r.height * 0.5f);
            GameUi.Outline(r, GameUi.Cocoa, 1.8f, r.height * 0.5f);
            GameUi.Text(r, txt, 15, GameUi.Ink, true, TextAnchor.MiddleCenter);
        }

        void OnDestroy()
        {
            if (picture) picture.Release();
        }
    }
}
