using UnityEngine;
using UnityEngine.Rendering;

namespace KartUnity.ItemBoxes
{
    /// <summary>
    /// Zero-GC object-pooled billboard particle system for Chiikawa pastel stardust bursts
    /// and double-box warm golden aura sparkles.
    /// Does not depend on Unity's ParticleSystem module so it compiles cleanly in minimal-module projects.
    /// </summary>
    public class ItemBoxSparklePool : MonoBehaviour
    {
        private const int DefaultPoolCapacity = 192;

        private static ItemBoxSparklePool _instance;

        private static readonly Color[] PastelBurstPalette =
        {
            new Color(1.00f, 0.90f, 0.50f, 1f), // Butter Yellow (#FFE57F)
            new Color(1.00f, 0.76f, 0.86f, 1f), // Sakura Pastel Pink
            new Color(0.73f, 0.93f, 0.84f, 1f), // Pastel Mint
            new Color(1.00f, 0.99f, 0.96f, 1f), // Cream White (#FFFDF5)
            new Color(1.00f, 0.83f, 0.32f, 1f), // Warm Gold
            new Color(0.75f, 0.88f, 1.00f, 1f)  // Pastel Sky
        };

        private static readonly Color[] DoubleAuraPalette =
        {
            new Color(1.00f, 0.86f, 0.35f, 0.95f),
            new Color(1.00f, 0.95f, 0.68f, 0.95f),
            new Color(1.00f, 0.99f, 0.90f, 0.90f)
        };

        private struct ParticleSlot
        {
            public GameObject go;
            public Transform tr;
            public MeshRenderer renderer;
            public Vector3 velocity;
            public Color baseColor;
            public float age;
            public float lifetime;
            public float startSize;
            public float gravity;
            public float spinSpeed;
            public float spinAngle;
            public bool active;
        }

        private ParticleSlot[] _pool;
        private int _cursor;
        private Mesh _sharedQuad;
        private Material _sharedMaterial;
        private Texture2D _starTexture;
        private MaterialPropertyBlock _propBlock;
        private int _colorPropId;
        private int _baseColorPropId;
        private bool _initialized;

        public static ItemBoxSparklePool Instance
        {
            get
            {
                if (_instance == null && Application.isPlaying)
                {
                    var go = new GameObject("ItemBoxSparklePool");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<ItemBoxSparklePool>();
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            InitializePool();
        }

        private void OnEnable()
        {
            Camera.onPreCull += FaceCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= FaceCamera;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
            if (_sharedQuad != null) Destroy(_sharedQuad);
            if (_sharedMaterial != null) Destroy(_sharedMaterial);
            if (_starTexture != null) Destroy(_starTexture);
        }

        private void InitializePool()
        {
            if (_initialized) return;
            _initialized = true;

            _propBlock = new MaterialPropertyBlock();
            _colorPropId = Shader.PropertyToID("_Color");
            _baseColorPropId = Shader.PropertyToID("_BaseColor");

            _sharedQuad = BuildUnitQuad();
            _starTexture = CreateStarSparkleTexture(64);
            _sharedMaterial = CreateSparkleMaterial(_starTexture);

            _pool = new ParticleSlot[DefaultPoolCapacity];
            for (int i = 0; i < DefaultPoolCapacity; i++)
            {
                var go = new GameObject("Sparkle");
                go.transform.SetParent(transform, false);
                go.SetActive(false);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sharedQuad;

                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sharedMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                _pool[i] = new ParticleSlot
                {
                    go = go,
                    tr = go.transform,
                    renderer = mr,
                    active = false
                };
            }
        }

        /// <summary>
        /// Emits a one-shot pastel stardust and golden sparkle burst at the collected item box position.
        /// </summary>
        public static void EmitCollectBurst(Vector3 worldPos, bool isDoubleBox)
        {
            if (!Application.isPlaying) return;
            var pool = Instance;
            if (pool == null) return;
            pool.SpawnCollectBurstInternal(worldPos, isDoubleBox);
        }

        /// <summary>
        /// Emits one gentle rising warm golden sparkle for a double item box's center aura.
        /// </summary>
        public static void EmitAuraSparkle(Vector3 worldPos)
        {
            if (!Application.isPlaying) return;
            var pool = Instance;
            if (pool == null) return;
            pool.SpawnAuraSparkleInternal(worldPos);
        }

        private void SpawnCollectBurstInternal(Vector3 worldPos, bool isDoubleBox)
        {
            if (!_initialized) InitializePool();

            int count = isDoubleBox ? 36 : 24;
            float spread = isDoubleBox ? 0.55f : 0.25f;

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.72f + 0.22f;
                dir.Normalize();

                float speed = Random.Range(2.4f, isDoubleBox ? 6.2f : 5.0f);
                Vector3 offset = Random.insideUnitSphere * spread;
                Color col = PastelBurstPalette[i % PastelBurstPalette.Length];
                float size = Random.Range(0.24f, isDoubleBox ? 0.52f : 0.44f);
                float life = Random.Range(0.42f, 0.78f);

                SpawnOne(
                    worldPos + offset,
                    dir * speed + Vector3.up * Random.Range(0.8f, 2.0f),
                    col,
                    size,
                    life,
                    gravity: 5.2f,
                    spinSpeed: Random.Range(-220f, 220f));
            }
        }

        private void SpawnAuraSparkleInternal(Vector3 worldPos)
        {
            if (!_initialized) InitializePool();

            Vector3 offset = new Vector3(
                Random.Range(-0.32f, 0.32f),
                Random.Range(-0.28f, 0.28f),
                Random.Range(-0.22f, 0.22f));

            Vector3 vel = new Vector3(
                Random.Range(-0.25f, 0.25f),
                Random.Range(0.55f, 1.15f),
                Random.Range(-0.25f, 0.25f));

            Color col = DoubleAuraPalette[Random.Range(0, DoubleAuraPalette.Length)];
            SpawnOne(
                worldPos + offset,
                vel,
                col,
                size: Random.Range(0.18f, 0.34f),
                life: Random.Range(0.55f, 0.95f),
                gravity: -0.25f,
                spinSpeed: Random.Range(-90f, 90f));
        }

        private void SpawnOne(
            Vector3 pos,
            Vector3 vel,
            Color color,
            float size,
            float life,
            float gravity,
            float spinSpeed)
        {
            int idx = -1;
            for (int n = 0; n < _pool.Length; n++)
            {
                int candidate = (_cursor + n) % _pool.Length;
                if (!_pool[candidate].active)
                {
                    idx = candidate;
                    break;
                }
            }
            if (idx < 0)
            {
                idx = _cursor;
            }
            _cursor = (idx + 1) % _pool.Length;

            ref ParticleSlot slot = ref _pool[idx];
            slot.active = true;
            slot.age = 0f;
            slot.lifetime = Mathf.Max(0.08f, life);
            slot.velocity = vel;
            slot.baseColor = color;
            slot.startSize = size;
            slot.gravity = gravity;
            slot.spinSpeed = spinSpeed;
            slot.spinAngle = Random.Range(0f, 360f);

            slot.tr.position = pos;
            slot.tr.localScale = Vector3.one * size;
            if (!slot.go.activeSelf)
            {
                slot.go.SetActive(true);
            }

            ApplySlotColor(ref slot, color);
        }

        private void Update()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].active) continue;

                ref ParticleSlot slot = ref _pool[i];
                slot.age += dt;
                if (slot.age >= slot.lifetime)
                {
                    slot.active = false;
                    slot.go.SetActive(false);
                    continue;
                }

                float t = slot.age / slot.lifetime;
                slot.velocity.y -= slot.gravity * dt;
                slot.velocity *= Mathf.Max(0f, 1f - 1.35f * dt);
                slot.tr.position += slot.velocity * dt;
                slot.spinAngle += slot.spinSpeed * dt;

                // Soft twinkle pop-in and fade-out
                float pop = t < 0.18f ? (t / 0.18f) : 1f;
                float fade = 1f - t;
                float twinkle = 0.85f + 0.22f * Mathf.Sin(slot.age * 24f + i);
                float scale = slot.startSize * pop * (0.35f + 0.65f * fade) * twinkle;
                slot.tr.localScale = new Vector3(scale, scale, scale);

                Color c = slot.baseColor;
                c.a = slot.baseColor.a * Mathf.Clamp01(fade * 1.4f);
                ApplySlotColor(ref slot, c);
            }
        }

        private void FaceCamera(Camera cam)
        {
            if (!_initialized || cam == null) return;
            Quaternion camRot = cam.transform.rotation;

            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].active) continue;
                _pool[i].tr.rotation = camRot * Quaternion.Euler(0f, 0f, _pool[i].spinAngle);
            }
        }

        private void ApplySlotColor(ref ParticleSlot slot, Color c)
        {
            _propBlock.SetColor(_colorPropId, c);
            _propBlock.SetColor(_baseColorPropId, c);
            slot.renderer.SetPropertyBlock(_propBlock);
        }

        private static Mesh BuildUnitQuad()
        {
            var mesh = new Mesh { name = "ItemBoxSparkleQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generates a soft 4-point pastel sparkle star texture with a warm inner glow.
        /// </summary>
        public static Texture2D CreateStarSparkleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ItemBoxStarSparkleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    // Crisp 4-point star diamond falloff + soft radial glow halo
                    float star = Mathf.Clamp01(1f - Mathf.Pow(ax, 0.55f) - Mathf.Pow(ay, 0.55f));
                    float core = Mathf.Clamp01(1f - r * 2.1f);
                    float halo = Mathf.Clamp01(1f - r) * 0.42f;
                    float alpha = Mathf.Clamp01(Mathf.Max(star * 1.15f, core) + halo * halo);

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>
        /// Generates a soft warm radial glow texture for the double-box center aura billboard.
        /// </summary>
        public static Texture2D CreateSoftGlowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ItemBoxSoftGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float falloff = Mathf.Clamp01(1f - r);
                    float alpha = falloff * falloff * (0.45f + 0.55f * falloff);
                    pixels[y * size + x] = new Color(1f, 0.94f, 0.65f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static Material CreateSparkleMaterial(Texture2D tex)
        {
            Shader shader =
                Shader.Find("Sprites/Default") ??
                Shader.Find("Unlit/Transparent") ??
                Shader.Find("KartUnity/Course03 Spark") ??
                Shader.Find("Standard");

            var mat = new Material(shader)
            {
                name = "ItemBoxSparkleMat",
                mainTexture = tex
            };
            mat.color = Color.white;
            return mat;
        }
    }
}
