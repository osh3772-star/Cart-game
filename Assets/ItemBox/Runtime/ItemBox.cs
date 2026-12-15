using KartUnity.Audio;
using KartUnity.Courses;
using UnityEngine;
using UnityEngine.Rendering;

namespace KartUnity.ItemBoxes
{
    public enum ItemBoxVisualStyle
    {
        RewardPouch = 0,
        SupplyCrate = 1
    }

    /// <summary>
    /// Chiikawa-style single & double Item Box (보수 주머니 / 토벌 보급 상자).
    /// - Single mode: floats gently on a sin wave with cheerful diagonal + Y-axis rotation.
    /// - Double mode: mirrors 2 symmetric visuals tilted at opposite angles with a warm golden glow & sparkle aura.
    /// - On pickup: immediately disables Collider & visuals to prevent duplicates, emits pooled stardust burst, plays SFX,
    ///   and triggers 1 or up to 2 item roulette slots on the kart's KartItemInventory.
    /// - Respawn: after respawnDelay (3.0s), pops back in with a squishy 0 -> 1.22 -> 0.94 -> 1.0 Ease-Out Back motion.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ItemBox : MonoBehaviour
    {
        private enum BoxState
        {
            Active,
            WaitingRespawn,
            PoppingIn
        }

        [Header("Mode & Style")]
        [Tooltip("False = Single box (1 item). True = Double box (up to 2 items: Main + Sub).")]
        public bool isDoubleBox = false;

        [Tooltip("Visual preset used when generating placeholder meshes or naming.")]
        public ItemBoxVisualStyle visualStyle = ItemBoxVisualStyle.RewardPouch;

        [Header("Swappable Visual Slot")]
        [Tooltip("Parent root for the 3D mesh(es). Replace child mesh(es) inside visualRoot with your imported .fbx / .glb.")]
        public Transform visualRoot;

        [Tooltip("Optional left visual container used in Double mode (auto-created if null).")]
        public Transform doubleLeftSlot;

        [Tooltip("Optional right visual container used in Double mode (auto-created if null).")]
        public Transform doubleRightSlot;

        [Tooltip("Optional center warm golden glow object shown between the two meshes in Double mode.")]
        public GameObject doubleGlowAura;

        [Header("Floating & Rotation Animation")]
        [SerializeField] private float bobAmplitude = 0.22f;
        [SerializeField] private float bobFrequency = 2.35f;
        [SerializeField] private float rotationSpeed = 72f;
        [SerializeField] private float singleDiagonalTilt = 12f;

        [Header("Double Box Layout & Aura")]
        [SerializeField] private float doubleHalfSpacing = 0.56f;
        [SerializeField] private float doubleOppositeTilt = 13f;
        [SerializeField] private float auraSparkleInterval = 0.22f;

        [Header("Respawn (Chiikawa Pop-In)")]
        [Tooltip("Seconds hidden before popping back in.")]
        [Min(0.1f)]
        public float respawnDelay = 3.0f;

        [Tooltip("Duration of the 0 -> 1.22 -> 0.94 -> 1.0 squishy pop-in animation.")]
        [Min(0.08f)]
        [SerializeField] private float popInDuration = 0.44f;

        [Header("Collision & Cart-game Integration")]
        [Tooltip("Tag recognized as a player kart on OnTriggerEnter.")]
        [SerializeField] private string playerTag = "Player";

        [Tooltip("Also check distance to Course03Drive karts in KartField.All (for karts without Physics Colliders).")]
        [SerializeField] private bool enableCourse03ProximityFallback = true;

        [SerializeField] private float proximityPickupRadius = 1.85f;

        [Header("Audio")]
        [Tooltip("Optional custom pickup SFX; falls back to KartAudio.Clips.itemPickup.")]
        [SerializeField] private AudioClip pickupSfxOverride;

        private Collider _triggerCollider;
        private BoxState _state = BoxState.Active;
        private bool _isAvailable = true;
        private float _stateTimer;
        private float _phaseOffset;
        private float _auraTimer;
        private Vector3 _visualBaseLocalPos;
        private Vector3 _visualBaseLocalScale = Vector3.one;
        private Transform _glowTransform;
        private Material _runtimeGlowMaterial;
        private Texture2D _runtimeGlowTexture;
        private Mesh _runtimeGlowMesh;

        private void Awake()
        {
            _triggerCollider = GetComponent<Collider>();
            if (_triggerCollider != null)
            {
                _triggerCollider.isTrigger = true;
            }

            // Ensure a kinematic Rigidbody exists so Unity's OnTriggerEnter fires reliably with non-rigidbody karts too
            var rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
            rb.isKinematic = true;
            rb.useGravity = false;

            EnsureVisualStructure();
            _visualBaseLocalPos = visualRoot.localPosition;
            _visualBaseLocalScale = visualRoot.localScale;
            _phaseOffset = (transform.position.x * 0.73f + transform.position.z * 0.41f) % (Mathf.PI * 2f);
            _auraTimer = Random.Range(0f, auraSparkleInterval);

            ApplyModeLayout();
            SetAvailableVisualState(true);
        }

        private void OnEnable()
        {
            Camera.onPreCull += FaceGlowToCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= FaceGlowToCamera;
        }

        private void OnDestroy()
        {
            if (_runtimeGlowMaterial != null) Destroy(_runtimeGlowMaterial);
            if (_runtimeGlowTexture != null) Destroy(_runtimeGlowTexture);
            if (_runtimeGlowMesh != null) Destroy(_runtimeGlowMesh);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            switch (_state)
            {
                case BoxState.Active:
                    AnimateIdle(dt);
                    if (enableCourse03ProximityFallback && _isAvailable)
                    {
                        CheckCourse03Proximity();
                    }
                    break;

                case BoxState.WaitingRespawn:
                    _stateTimer += dt;
                    if (_stateTimer >= respawnDelay)
                    {
                        BeginPopIn();
                    }
                    break;

                case BoxState.PoppingIn:
                    _stateTimer += dt;
                    AnimateIdle(dt);
                    UpdatePopInScale();
                    break;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isAvailable || other == null) return;
            if (!TryResolveCollector(other, out GameObject collectorGo, out Course03Drive drive, out KartItemInventory inventory))
            {
                return;
            }

            CollectByKart(collectorGo, drive, inventory);
        }

        private bool TryResolveCollector(
            Collider other,
            out GameObject collectorGo,
            out Course03Drive drive,
            out KartItemInventory inventory)
        {
            inventory = other.GetComponentInParent<KartItemInventory>();
            drive = other.GetComponentInParent<Course03Drive>();

            if (inventory != null)
            {
                collectorGo = inventory.gameObject;
                return true;
            }

            if (drive != null)
            {
                collectorGo = drive.gameObject;
                return true;
            }

            Transform root = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
            if (!string.IsNullOrEmpty(playerTag) && (other.CompareTag(playerTag) || root.CompareTag(playerTag)))
            {
                collectorGo = root.gameObject;
                return true;
            }

            collectorGo = null;
            return false;
        }

        private void CheckCourse03Proximity()
        {
            var allKarts = KartField.All;
            if (allKarts == null || allKarts.Count == 0) return;

            Vector3 boxPos = transform.position;
            float radius = isDoubleBox ? proximityPickupRadius + doubleHalfSpacing * 0.65f : proximityPickupRadius;
            float radiusSq = radius * radius;

            for (int i = 0; i < allKarts.Count; i++)
            {
                if (allKarts[i] is Course03Drive drive && drive != null && drive.isActiveAndEnabled)
                {
                    Vector3 delta = drive.transform.position + Vector3.up * 0.7f - boxPos;
                    if (delta.sqrMagnitude <= radiusSq)
                    {
                        var inventory = drive.GetComponent<KartItemInventory>();
                        CollectByKart(drive.gameObject, drive, inventory);
                        return;
                    }
                }
            }
        }

        private void CollectByKart(GameObject collectorGo, Course03Drive drive, KartItemInventory inventory)
        {
            if (!_isAvailable || (drive && drive.Rescuing)) return;

            // 1. Immediately lock availability, disable collider & hide visual to prevent duplicate triggers
            _isAvailable = false;
            _state = BoxState.WaitingRespawn;
            _stateTimer = 0f;

            if (_triggerCollider != null)
            {
                _triggerCollider.enabled = false;
            }

            SetAvailableVisualState(false);

            // 2. Pooled pastel stardust & golden sparkle burst (zero GC)
            Vector3 burstOrigin = visualRoot != null ? visualRoot.position : transform.position;
            ItemBoxSparklePool.EmitCollectBurst(burstOrigin, isDoubleBox);

            // 3. Pickup SFX
            bool isHuman = drive == null || drive.humanInput;
            PlayPickupAudio(burstOrigin, isHuman);

            // 4. Trigger roulette (1 item for normal box, up to 2 items for double box)
            if (inventory == null && collectorGo != null)
            {
                inventory = collectorGo.AddComponent<KartItemInventory>();
            }

            if (inventory != null)
            {
                inventory.TryTriggerRoulette(isDoubleBox ? 2 : 1);
            }
        }

        private void PlayPickupAudio(Vector3 pos, bool isLocalHuman)
        {
            AudioClip clip = pickupSfxOverride != null
                ? pickupSfxOverride
                : KartAudio.Clips != null ? KartAudio.Clips.itemPickup : null;

            if (clip == null) return;

            float pitch = isDoubleBox ? 1.12f : 1.0f;
            if (KartAudio.Enabled)
            {
                if (isLocalHuman)
                {
                    KartAudio.PlaySfx(clip, isDoubleBox ? 0.95f : 0.85f, pitch, 0.04f);
                }
                else
                {
                    KartAudio.PlaySfxWorld(clip, pos, 0.65f, pitch);
                }
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, pos, isDoubleBox ? 0.95f : 0.85f);
            }
        }

        private void BeginPopIn()
        {
            _state = BoxState.PoppingIn;
            _stateTimer = 0f;

            if (visualRoot != null)
            {
                visualRoot.localScale = Vector3.zero;
            }
            SetAvailableVisualState(true);
        }

        private void UpdatePopInScale()
        {
            float t = Mathf.Clamp01(_stateTimer / Mathf.Max(0.05f, popInDuration));
            Vector3 popScale = EvaluateChiikawaPopScale(t);

            if (visualRoot != null)
            {
                visualRoot.localScale = Vector3.Scale(_visualBaseLocalScale, popScale);
            }

            if (t >= 1f)
            {
                if (visualRoot != null)
                {
                    visualRoot.localScale = _visualBaseLocalScale;
                }
                _state = BoxState.Active;
                _isAvailable = true;
                if (_triggerCollider != null)
                {
                    _triggerCollider.enabled = true;
                }
            }
        }

        /// <summary>
        /// Evaluates Chiikawa squishy Ease-Out Back pop-in scale:
        /// 0.0 -> 1.22 (overshoot stretch) -> 0.94 (soft squash rebound) -> 1.0 (settled).
        /// </summary>
        public static Vector3 EvaluateChiikawaPopScale(float t)
        {
            t = Mathf.Clamp01(t);

            float uniform;
            float stretchY;
            if (t < 0.52f)
            {
                // Phase 1: 0.00 -> 1.22 (snappy ease-out with smooth vertical stretch)
                float u = t / 0.52f;
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                uniform = Mathf.Lerp(0f, 1.22f, eased);
                stretchY = Mathf.Lerp(1.00f, 1.07f, Mathf.Sin(u * Mathf.PI));
            }
            else if (t < 0.78f)
            {
                // Phase 2: 1.22 -> 0.94 (soft rebound with smooth mochi squash)
                float u = (t - 0.52f) / 0.26f;
                float smooth = u * u * (3f - 2f * u);
                uniform = Mathf.Lerp(1.22f, 0.94f, smooth);
                stretchY = Mathf.Lerp(1.00f, 0.93f, Mathf.Sin(u * Mathf.PI));
            }
            else
            {
                // Phase 3: 0.94 -> 1.00 (elastic settle)
                float u = (t - 0.78f) / 0.22f;
                float smooth = u * u * (3f - 2f * u);
                uniform = Mathf.Lerp(0.94f, 1.00f, smooth);
                stretchY = Mathf.Lerp(1.00f, 1.02f, Mathf.Sin(u * Mathf.PI));
            }

            float xz = uniform / Mathf.Sqrt(Mathf.Max(0.25f, stretchY));
            float y = uniform * stretchY;
            return new Vector3(xz, y, xz);
        }

        private void AnimateIdle(float dt)
        {
            if (visualRoot == null) return;

            float time = Time.time;
            float bobY = Mathf.Sin(time * bobFrequency + _phaseOffset) * bobAmplitude;
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bobY, 0f);

            if (!isDoubleBox)
            {
                // Cheerful diagonal tilt + continuous Y-axis spin
                float yaw = (time * rotationSpeed + _phaseOffset * Mathf.Rad2Deg) % 360f;
                float sway = Mathf.Sin(time * 1.7f + _phaseOffset) * 4.5f;
                visualRoot.localRotation = Quaternion.Euler(singleDiagonalTilt + sway, yaw, -singleDiagonalTilt * 0.55f);
            }
            else
            {
                // Keep outer pair upright facing track while each twin spins merrily at opposite diagonal tilts
                visualRoot.localRotation = Quaternion.identity;
                float yaw = (time * rotationSpeed + _phaseOffset * Mathf.Rad2Deg) % 360f;

                if (doubleLeftSlot != null)
                {
                    doubleLeftSlot.localRotation = Quaternion.Euler(doubleOppositeTilt * 0.45f, yaw, doubleOppositeTilt);
                }

                if (doubleRightSlot != null)
                {
                    doubleRightSlot.localRotation = Quaternion.Euler(-doubleOppositeTilt * 0.45f, -yaw + 25f, -doubleOppositeTilt);
                }

                if (_glowTransform != null)
                {
                    float pulse = 1.05f + 0.16f * Mathf.Sin(time * 5.2f + _phaseOffset);
                    _glowTransform.localScale = new Vector3(pulse * 1.15f, pulse * 1.15f, 1f);
                }

                if (_state == BoxState.Active)
                {
                    _auraTimer -= dt;
                    if (_auraTimer <= 0f)
                    {
                        _auraTimer = auraSparkleInterval * Random.Range(0.75f, 1.3f);
                        ItemBoxSparklePool.EmitAuraSparkle(visualRoot.position);
                    }
                }
            }
        }

        private void SetAvailableVisualState(bool visible)
        {
            if (visualRoot != null)
            {
                visualRoot.gameObject.SetActive(visible);
            }
            if (doubleGlowAura != null)
            {
                doubleGlowAura.SetActive(visible && isDoubleBox);
            }
        }

        private void EnsureVisualStructure()
        {
            if (visualRoot == null)
            {
                var found = transform.Find("visualRoot");
                if (found != null)
                {
                    visualRoot = found;
                }
                else
                {
                    var go = new GameObject("visualRoot");
                    go.transform.SetParent(transform, false);
                    visualRoot = go.transform;
                }
            }

            if (visualRoot.childCount == 0 && doubleLeftSlot == null && doubleRightSlot == null)
            {
                BuildPlaceholderMesh(visualRoot, visualStyle);
            }

            if (isDoubleBox)
            {
                EnsureDoubleModeSlots();
            }
        }

        /// <summary>
        /// Configures single vs double visual anchors and warm golden aura.
        /// Can be invoked from Editor setup scripts or runtime.
        /// </summary>
        public void ApplyModeLayout()
        {
            if (visualRoot == null) return;

            if (isDoubleBox)
            {
                EnsureDoubleModeSlots();
                if (doubleLeftSlot != null)
                {
                    doubleLeftSlot.localPosition = new Vector3(-doubleHalfSpacing, 0f, 0f);
                    doubleLeftSlot.localRotation = Quaternion.Euler(0f, 0f, doubleOppositeTilt);
                    doubleLeftSlot.gameObject.SetActive(true);
                }
                if (doubleRightSlot != null)
                {
                    doubleRightSlot.localPosition = new Vector3(doubleHalfSpacing, 0f, 0f);
                    doubleRightSlot.localRotation = Quaternion.Euler(0f, 0f, -doubleOppositeTilt);
                    doubleRightSlot.gameObject.SetActive(true);
                }
                EnsureDoubleGlowAura();
                if (doubleGlowAura != null)
                {
                    doubleGlowAura.SetActive(true);
                }

                // Widen BoxCollider automatically for double boxes
                if (_triggerCollider is BoxCollider box)
                {
                    box.size = new Vector3(Mathf.Max(box.size.x, doubleHalfSpacing * 2f + 1.15f), Mathf.Max(box.size.y, 1.45f), Mathf.Max(box.size.z, 1.35f));
                }
            }
            else
            {
                if (doubleGlowAura != null)
                {
                    doubleGlowAura.SetActive(false);
                }
            }
        }

        private void EnsureDoubleModeSlots()
        {
            if (doubleLeftSlot == null)
            {
                doubleLeftSlot = visualRoot.Find("Twin_Left");
            }
            if (doubleRightSlot == null)
            {
                doubleRightSlot = visualRoot.Find("Twin_Right");
            }

            // If user dropped a single model directly under visualRoot and checked isDoubleBox,
            // automatically wrap it into Twin_Left and clone a symmetric Twin_Right!
            if (doubleLeftSlot == null && doubleRightSlot == null)
            {
                var leftGo = new GameObject("Twin_Left");
                leftGo.transform.SetParent(visualRoot, false);
                doubleLeftSlot = leftGo.transform;

                int existingCount = visualRoot.childCount;
                for (int i = existingCount - 1; i >= 0; i--)
                {
                    Transform child = visualRoot.GetChild(i);
                    if (child == doubleLeftSlot || (doubleGlowAura != null && child.gameObject == doubleGlowAura))
                    {
                        continue;
                    }
                    child.SetParent(doubleLeftSlot, false);
                }

                var rightGo = Instantiate(leftGo, visualRoot);
                rightGo.name = "Twin_Right";
                doubleRightSlot = rightGo.transform;
            }
            else if (doubleLeftSlot != null && doubleRightSlot == null)
            {
                var rightGo = Instantiate(doubleLeftSlot.gameObject, visualRoot);
                rightGo.name = "Twin_Right";
                doubleRightSlot = rightGo.transform;
            }
        }

        private void EnsureDoubleGlowAura()
        {
            if (doubleGlowAura != null)
            {
                _glowTransform = doubleGlowAura.transform;
                return;
            }

            var existing = visualRoot.Find("DoubleGoldenGlow");
            if (existing != null)
            {
                doubleGlowAura = existing.gameObject;
                _glowTransform = existing;
                return;
            }

            var glowGo = new GameObject("DoubleGoldenGlow");
            glowGo.transform.SetParent(visualRoot, false);
            glowGo.transform.localPosition = Vector3.zero;
            glowGo.transform.localScale = new Vector3(1.15f, 1.15f, 1f);

            _runtimeGlowMesh = new Mesh { name = "ItemBoxGlowQuad" };
            _runtimeGlowMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            _runtimeGlowMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _runtimeGlowMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _runtimeGlowMesh.RecalculateNormals();
            _runtimeGlowMesh.RecalculateBounds();

            _runtimeGlowTexture = ItemBoxSparklePool.CreateSoftGlowTexture(64);
            _runtimeGlowMaterial = ItemBoxSparklePool.CreateSparkleMaterial(_runtimeGlowTexture);
            _runtimeGlowMaterial.color = new Color(1f, 0.88f, 0.42f, 0.82f);

            var mf = glowGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _runtimeGlowMesh;

            var mr = glowGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _runtimeGlowMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            doubleGlowAura = glowGo;
            _glowTransform = glowGo.transform;
        }

        private void FaceGlowToCamera(Camera cam)
        {
            if (_glowTransform != null && cam != null && doubleGlowAura != null && doubleGlowAura.activeInHierarchy)
            {
                _glowTransform.rotation = cam.transform.rotation;
            }
        }

        /// <summary>
        /// Builds a cute temporary Chiikawa placeholder prop inside <paramref name="parent"/>
        /// when no imported Blender .glb/.fbx mesh is assigned yet.
        /// </summary>
        public static GameObject BuildPlaceholderMesh(Transform parent, ItemBoxVisualStyle style)
        {
            var holder = new GameObject(style == ItemBoxVisualStyle.RewardPouch ? "Placeholder_RewardPouch" : "Placeholder_SupplyCrate");
            holder.transform.SetParent(parent, false);

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");

            if (style == ItemBoxVisualStyle.RewardPouch)
            {
                var linenMat = new Material(shader) { color = new Color(0.91f, 0.85f, 0.74f) };
                var cordMat = new Material(shader) { color = new Color(0.84f, 0.44f, 0.49f) };

                CreatePrimitivePart(holder.transform, "PouchBody", PrimitiveType.Sphere, new Vector3(0f, -0.08f, 0f), new Vector3(0.82f, 0.76f, 0.78f), linenMat);
                CreatePrimitivePart(holder.transform, "PouchNeck", PrimitiveType.Cylinder, new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.14f, 0.36f), linenMat);
                CreatePrimitivePart(holder.transform, "CordBand", PrimitiveType.Cylinder, new Vector3(0f, 0.21f, 0f), new Vector3(0.42f, 0.055f, 0.42f), cordMat);
            }
            else
            {
                var woodMat = new Material(shader) { color = new Color(0.76f, 0.50f, 0.28f) };
                var trimMat = new Material(shader) { color = new Color(0.70f, 0.72f, 0.74f) };
                var glowMat = new Material(shader) { color = new Color(1.00f, 0.87f, 0.42f) };

                CreatePrimitivePart(holder.transform, "CrateBody", PrimitiveType.Cube, Vector3.zero, new Vector3(0.84f, 0.84f, 0.84f), woodMat);
                CreatePrimitivePart(holder.transform, "GoldenSeam", PrimitiveType.Cube, new Vector3(0f, 0.21f, 0f), new Vector3(0.86f, 0.08f, 0.86f), glowMat);
                CreatePrimitivePart(holder.transform, "TopFrame", PrimitiveType.Cube, new Vector3(0f, 0.38f, 0f), new Vector3(0.90f, 0.12f, 0.90f), trimMat);
                CreatePrimitivePart(holder.transform, "BottomFrame", PrimitiveType.Cube, new Vector3(0f, -0.38f, 0f), new Vector3(0.90f, 0.12f, 0.90f), trimMat);
            }

            return holder;
        }

        private static void CreatePrimitivePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
        }
    }
}
