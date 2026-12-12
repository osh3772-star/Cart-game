using System.Collections.Generic;
using UnityEngine;

namespace KartUnity.Courses
{
    // Test-drive kart for course03 with arcade racing controls:
    //  - drift: hold drift while steering at speed; the kart slides into the turn and charges sparks
    //    (blue, orange, pink). Releasing gives a mini-boost that grows with the spark tier.
    //  - items: drive through a star-candy pod to roll an item; the item button uses it.
    //    Dash = speed burst, Bubble = shield against one hit, Honey = sticky puddle dropped behind.
    //  - look back: hold to see behind the kart.
    // Input comes from the keyboard, a gamepad and a phone controller (Course03PhonePad) for the same slot.
    public class Course03Drive : MonoBehaviour
    {
        public Course03Track course;
        public Course03Items items;
        public Course03PhonePad phone;
        public int slot = 1;
        public Camera chaseCamera;
        public Collider[] cameraFloor;
        public Transform[] wheels;
        public Transform[] frontSteering;
        public Transform steeringWheel;
        public Transform spawn;
        public Transform body;
        public Transform bubble;
        public Material sparkMaterial;
        // Who drives: a person on this PC (keyboard, gamepad, phone) or an autopilot (CPU kart).
        public bool humanInput = true;
        public KeyScheme keys = KeyScheme.All;               // split screen: which keys this slot listens to
        public bool compactHud;                              // split screen: no help box or QR in the slot's view
        [System.NonSerialized] public string slotLabel;      // split screen: "P2" tag in the slot's view
        [System.NonSerialized] public bool steerAssist;      // tests only: autopilot steers, the phone gives throttle and buttons
        public bool showHud = true;
        public System.Func<Course03Drive, KartSlotInput> autopilot;
        [System.NonSerialized] public bool frozen;           // before the start: wheels locked, no throttle
        [System.NonSerialized] public string raceBanner;     // extra HUD line from the race (position, countdown)

        public float Speed { get; private set; }
        public float Distance { get; private set; }
        public float Lateral { get; private set; }
        public int CompletedLaps { get; private set; }
        public float LastLap { get; private set; }
        public bool LapStarted { get; private set; }
        public int NextCheckpoint { get; private set; }
        public float Timer { get; private set; }
        public int BoostCount { get; private set; }          // boost pads taken
        public int MiniBoostCount { get; private set; }      // drift releases that paid out
        public int ItemsUsed { get; private set; }
        public int HoneyHits { get; private set; }
        public int ShieldBlocks { get; private set; }
        public int PodRolls { get; private set; }            // item rolls started by driving through a pod
        public bool Boosting => boostRemaining > 0f;
        public bool Drifting { get; private set; }
        public int DriftTier => !Drifting ? 0 : driftCharge >= 2.6f ? 3 : driftCharge >= 1.6f ? 2 : driftCharge >= .8f ? 1 : 0;
        public float DriftCharge => driftCharge;
        public bool LookingBack { get; private set; }
        public bool Spinning => spinRemaining > 0f;
        public float ShieldTime => shieldRemaining;
        public Course03Item CurrentItem { get; private set; }
        public bool Rolling => rollRemaining > 0f;
        public bool PhoneDriving { get; private set; }
        public float SimTime { get; private set; }
        public float SlideAngle => slide;
        public float SteerInput { get; private set; }
        public float BestLap { get; private set; }

        // Handling, per character and vehicle (KartUnity.Game.KartRoster). Defaults are the course03 test kart.
        [Header("Handling")]
        public float topSpeed = 23f;          // m/s on the road
        public float acceleration = 9.5f;     // m/s² under throttle
        public float steering = 1f;           // turn-rate multiplier; above 1 is twitchier
        public float driftGrip = 1f;          // spark charge rate; below 1 is harder to hold
        // Optional model animation (a garage rig): speed, steer, dt. When set, the wheel/steer pivots are not driven here.
        public System.Action<float, float, float> visualTick;
        public float Heading => heading;
        public bool CanTakeItem => CurrentItem == Course03Item.None && !Rolling;
        public int ItemsGranted { get; private set; }
        Course03Item pendingItem;

        public const int CheckpointCount = 12;
        const float FallGravity = 18f;
        float fallSpeed;
        public bool Airborne => fallSpeed > 0f;
        public const float OffRoadLimit = 8.8f, FencedLimit = 5.3f;
        static readonly float[] MiniBoostSeconds = { 0f, .7f, 1.1f, 1.5f };
        static readonly float[] MiniBoostKick = { 0f, 3f, 4.5f, 6f };
        static readonly Color[] TierColor = { new Color(1f, 1f, 1f), new Color(.45f, .75f, 1f), new Color(1f, .62f, .25f), new Color(1f, .45f, .85f) };

        int segment;
        float heading, roll, steeringVisual, boostRemaining, boostCap = 30f;
        float driftCharge, slide, hop, spinRemaining, spinAngle, shieldRemaining, rollRemaining;
        int driftDir, lastPad = -1;
        bool driftWasHeld, itemWasHeld;
        Quaternion[] wheelRest, steeringRest;
        Quaternion helmRest, bodyRest;
        Vector3 bodyRestPos;
        System.Random dice = new System.Random(3);
        float stateSent;

        protected void Awake()
        {
            wheelRest = Capture(wheels);
            steeringRest = Capture(frontSteering);
            helmRest = steeringWheel ? steeringWheel.localRotation : Quaternion.identity;
            if (body) { bodyRest = body.localRotation; bodyRestPos = body.localPosition; }
            if (!phone) phone = FindFirstObjectByType<Course03PhonePad>();
            BuildSparks();
            ResetRun();
        }

        private static Quaternion[] Capture(Transform[] nodes)
        {
            var result = new Quaternion[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) result[i] = nodes[i].localRotation;
            return result;
        }

        public void ResetRun()
        {
            Distance = course.Length - 4f;
            segment = Mathf.FloorToInt(Distance / course.Length * course.Count);
            Vector3 forward = course.Forward(Distance);
            heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(spawn.position, Quaternion.LookRotation(forward));
            fallSpeed = 0f;
            Speed = roll = Timer = LastLap = steeringVisual = 0f;
            CompletedLaps = BoostCount = MiniBoostCount = ItemsUsed = HoneyHits = ShieldBlocks = PodRolls = 0; BestLap = 0f;
            boostRemaining = driftCharge = slide = hop = spinRemaining = spinAngle = shieldRemaining = rollRemaining = 0f;
            Drifting = false; driftWasHeld = itemWasHeld = false; lastPad = -1;
            CurrentItem = Course03Item.None; dice = new System.Random(3);
            LapStarted = false;
            NextCheckpoint = 1;
            Lateral = Vector3.Dot(transform.position - course.Sample(Distance), Vector3.Cross(Vector3.up, forward).normalized);
            if (items && items.net == null) items.ClearHazards();
            ApplyVisuals(0f, 0f);
            UpdateCamera(1f);
        }

        protected void Update()
        {
            var input = humanInput ? Course03Controls.ReadLocal(keys) : autopilot != null ? autopilot(this) : default;
            int phonePresses = 0;
            PhoneDriving = humanInput && phone && phone.TryGetInput(slot, out var fromPhone);
            if (PhoneDriving)
            {
                phone.TryGetInput(slot, out fromPhone);
                input = KartSlotInput.Merge(input, fromPhone);
                phonePresses = phone.ConsumeItemPresses(slot);
            }
            if (steerAssist && humanInput && autopilot != null) input.steer = autopilot(this).steer;
            if (input.reset && (items == null || items.net == null)) { ResetRun(); return; }   // no teleporting back online
            if (frozen) { input.throttle = 0f; input.drift = false; input.item = false; phonePresses = 0; }
            if (phonePresses > 0 && !input.item && !itemWasHeld) UseItem();   // a tap shorter than a frame
            float remaining = Mathf.Min(Time.deltaTime, .15f);
            while (remaining > .00001f)
            {
                float dt = Mathf.Min(remaining, 1f / 60f);
                Drive(input, dt);
                remaining -= dt;
            }
            if (humanInput && phone && Time.unscaledTime - stateSent > .2f)
            {
                stateSent = Time.unscaledTime;
                phone.SetState(slot, Rolling ? "rolling" : CurrentItem == Course03Item.None ? "" : CurrentItem.ToString().ToLowerInvariant(), CurrentItem != Course03Item.None && !Rolling, DriftTier, Boosting);
            }
        }

        // Kept for the course01/02 style tests: throttle and steer only.
        public void Drive(float throttle, float steer, float dt) => Drive(new KartSlotInput { throttle = throttle, steer = steer }, dt);

        public void Drive(KartSlotInput input, float dt)
        {
            SimTime += dt;
            if (items && !items.externalClock) items.now = SimTime;
            float itemNow = items ? items.now : SimTime;
            float previousDistance = Distance;
            float throttle = input.throttle, steer = Mathf.Clamp(input.steer, -1f, 1f);
            LookingBack = input.lookback;
            if (Spinning) { throttle = 0f; steer = 0f; }

            // Item button: use on press.
            if (input.item && !itemWasHeld) UseItem();
            itemWasHeld = input.item;
            if (rollRemaining > 0f && (rollRemaining -= dt) <= 0f) { CurrentItem = pendingItem != Course03Item.None ? pendingItem : (Course03Item)(1 + dice.Next(3)); pendingItem = Course03Item.None; }
            shieldRemaining = Mathf.Max(0f, shieldRemaining - dt);

            // Drift: a press hops; holding it while steering at speed starts the slide.
            if (!Airborne && input.drift && !driftWasHeld) hop = .2f;
            driftWasHeld = input.drift;
            if (!Airborne && !Drifting && input.drift && Mathf.Abs(steer) > .35f && Speed > 8f && Mathf.Abs(Lateral) < 6f && !Spinning)
            {
                Drifting = true; driftDir = steer > 0 ? 1 : -1; driftCharge = 0f;
            }
            if (Drifting && (!input.drift || Speed < 6f || Mathf.Abs(Lateral) > 6.2f || Spinning))
            {
                int tier = input.drift || Spinning ? 0 : DriftTier;   // only a clean release pays out
                Drifting = false;
                if (tier > 0)
                {
                    boostRemaining = Mathf.Max(boostRemaining, MiniBoostSeconds[tier]); boostCap = topSpeed + 5f;
                    Speed = Mathf.Min(topSpeed + 5f, Speed + MiniBoostKick[tier]); MiniBoostCount++;
                }
                driftCharge = 0f;
            }

            float cap = Mathf.Abs(Lateral) > 5.4f ? topSpeed * .39f : topSpeed;
            boostRemaining = Mathf.Max(0f, boostRemaining - dt);
            if (Boosting) cap = Mathf.Max(cap, boostCap);
            if (Drifting) cap *= .97f;
            float target = throttle > 0f ? cap * throttle : throttle < 0f ? -4.5f : 0f;
            float accel = throttle < 0f && Speed > 0f ? 24f : throttle != 0f ? acceleration : 5f;
            if (Boosting && throttle >= 0f) { target = cap; accel = 16f; }
            if (Spinning) { target = 0f; accel = 14f; }
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);

            if (Drifting)
            {
                float into = steer * driftDir;   // -1 counter-steer .. +1 into the turn
                heading += driftDir * Mathf.Lerp(30f, 95f, (into + 1f) * .5f) * steering * dt;
                driftCharge += dt * Mathf.Lerp(.7f, 1.3f, (into + 1f) * .5f) * driftGrip;
            }
            else heading += steer * Mathf.Sign(Speed) * Mathf.Min(Mathf.Abs(Speed) * 11f, 88f) * steering * dt;

            Vector3 direction = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            Vector3 position = transform.position + direction * (Speed * dt);
            int previousSegment = segment;
            Distance = course.Project(position, segment, out segment, out float lateral);
            if (course.HasLedges && course.Sample(Distance).y - course.Sample(previousDistance).y > 1f)
            {
                // The vertical face is one-way, including when reversing during a fall.
                Distance = previousDistance;
                segment = previousSegment;
                lateral = Lateral;
                position = transform.position;
                Speed = 0f;
            }
            Vector3 center = course.Sample(Distance);
            Vector3 tangent = course.Forward(Distance);
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            float maxOffset = course.Fenced(Distance) ? FencedLimit : OffRoadLimit;
            if (course.HasLedges) maxOffset = course.HalfWidth(Distance) - .85f;
            if (Mathf.Abs(lateral) > maxOffset)
            {
                lateral = Mathf.Clamp(lateral, -maxOffset, maxOffset);
                position = center + right * lateral;
                Speed = Mathf.MoveTowards(Speed, 0f, 16f * dt);
            }
            Lateral = lateral;
            position.y = course.SurfaceHeight(Distance, lateral) + .015f;
            if (course.HasLedges)
            {
                float clearance = transform.position.y - position.y;
                if (Airborne || clearance > 1f)
                {
                    float drop = (fallSpeed + .5f * FallGravity * dt) * dt;
                    if (drop < clearance)
                    {
                        position.y = transform.position.y - drop;
                        fallSpeed += FallGravity * dt;
                    }
                    else fallSpeed = 0f;
                }
            }
            Vector3 normal = course.SurfaceNormal(Distance, lateral);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, normal), normal));

            int pad = course.BoostPadAt(Distance, lateral);
            if (pad >= 0 && pad != lastPad && Speed > 0f && Vector3.Dot(direction, tangent) > .45f)
            {
                Speed = Mathf.Min(topSpeed + 7f, Speed + 7.5f);
                boostRemaining = Mathf.Max(boostRemaining, 1.1f); boostCap = topSpeed + 7f;
                BoostCount++;
            }
            lastPad = pad;

            if (items && !Airborne)
            {
                if (items.net != null) { foreach (int podIndex in items.Touch(Distance, Lateral, itemNow)) items.net.ClaimPod(this, podIndex); }
                else if (items.Collect(Distance, Lateral, itemNow) > 0 && CurrentItem == Course03Item.None && !Rolling) { rollRemaining = 1.1f; PodRolls++; }
                int puddle = items.HitHoneyId(Distance, Lateral, itemNow);
                if (puddle >= 0)
                {
                    bool blocked = shieldRemaining > 0f;
                    if (blocked) { shieldRemaining = 0f; ShieldBlocks++; }
                    else { spinRemaining = 1.0f; Speed *= .4f; HoneyHits++; }
                    items.net?.ReportHoneyHit(this, puddle, blocked);
                }
            }
            if (spinRemaining > 0f) { spinRemaining = Mathf.Max(0f, spinRemaining - dt); spinAngle += 720f * dt; } else spinAngle = 0f;

            UpdateLap(previousDistance, Distance, dt);
            ApplyVisuals(steer, dt);
        }

        public void UseItem()
        {
            if (CurrentItem == Course03Item.None || Rolling) return;
            switch (CurrentItem)
            {
                case Course03Item.Dash:
                    boostRemaining = Mathf.Max(boostRemaining, 1.5f); boostCap = topSpeed + 7f; Speed = Mathf.Min(topSpeed + 7f, Speed + 8f); break;
                case Course03Item.Bubble:
                    shieldRemaining = 8f; break;
                case Course03Item.Honey:
                    if (items && items.net != null) items.net.RequestHoney(this, Distance - 3.6f, Mathf.Clamp(Lateral, -5f, 5f));
                    else if (items) items.DropHoney(Distance - 3.6f, Mathf.Clamp(Lateral, -5f, 5f), items.now); break;
            }
            CurrentItem = Course03Item.None; ItemsUsed++;
        }

        // For tests and tutorials.
        public void GiveItem(Course03Item item) { CurrentItem = item; rollRemaining = 0f; }

        // Online: the host granted a pod's item; it appears after the usual roll.
        public void GrantItem(Course03Item item)
        {
            if (!CanTakeItem) return;
            pendingItem = item; rollRemaining = 1.1f; PodRolls++; ItemsGranted++;
        }

        // Continue from another peer's kart state (a CPU takes over a slot whose player left).
        public void Adopt(Vector3 position, float headingDegrees, float speed, float distance, int laps, bool lapStarted, int nextCheckpoint)
        {
            fallSpeed = 0f;
            if (course.HasLedges && position.y > course.Sample(distance).y + .05f)
                fallSpeed = Mathf.Sqrt(2f * FallGravity * Mathf.Max(.01f, course.Sample(distance).y + 3.015f - position.y));
            transform.position = position; heading = headingDegrees; Speed = speed; Distance = distance;
            segment = Mathf.FloorToInt(Mathf.Repeat(distance, course.Length) / course.Length * course.Count) % course.Count;
            CompletedLaps = laps; LapStarted = lapStarted; NextCheckpoint = Mathf.Max(1, nextCheckpoint);
            Drifting = false; driftCharge = 0f; spinRemaining = 0f;
            transform.rotation = Quaternion.Euler(0, heading, 0);
        }

        void ApplyVisuals(float steer, float dt)
        {
            roll += Speed * dt / .247f * Mathf.Rad2Deg;
            steeringVisual = Mathf.MoveTowards(steeringVisual, steer * 25f, 125f * dt);
            SteerInput = steer;
            visualTick?.Invoke(Speed, steer, dt);
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = wheelRest[i] * Quaternion.AngleAxis(roll, Vector3.right);
            for (int i = 0; i < frontSteering.Length; i++) frontSteering[i].localRotation = steeringRest[i] * Quaternion.AngleAxis(steeringVisual, Vector3.forward);
            if (steeringWheel) steeringWheel.localRotation = helmRest * Quaternion.AngleAxis(-steeringVisual * 2.1f, Vector3.forward);
            slide = Mathf.MoveTowards(slide, Drifting ? driftDir * 24f : 0f, (Drifting ? 140f : 90f) * dt);
            hop = Mathf.Max(0f, hop - dt);
            if (body)
            {
                body.localRotation = Quaternion.Euler(0, slide + spinAngle, 0) * bodyRest;
                body.localPosition = bodyRestPos + Vector3.up * (Mathf.Sin(hop / .2f * Mathf.PI) * .22f);
            }
            if (bubble)
            {
                bool on = shieldRemaining > 0f;
                if (bubble.gameObject.activeSelf != on) bubble.gameObject.SetActive(on);
                if (on) bubble.localScale = Vector3.one * (1f + .04f * Mathf.Sin(SimTime * 7f)) * (shieldRemaining < 1.5f && Mathf.Repeat(SimTime, .25f) < .12f ? .92f : 1f);
            }
            EmitSparks(dt);
        }

        private void UpdateLap(float previous, float current, float dt)
        {
            if (LapStarted) Timer += dt;
            if (previous > .85f * course.Length && current < .15f * course.Length)
            {
                if (NextCheckpoint == CheckpointCount && LapStarted) { LastLap = Timer; CompletedLaps++; BestLap = BestLap <= 0f ? LastLap : Mathf.Min(BestLap, LastLap); }
                Timer = 0f; LapStarted = true; NextCheckpoint = 1;
                return;
            }
            if (!LapStarted || NextCheckpoint >= CheckpointCount || current < previous) return;
            float marker = NextCheckpoint * course.Length / CheckpointCount;
            if (previous < marker && current >= marker) NextCheckpoint++;
        }

        // ------------------------------------------------------------------ sparks and boost puffs
        class Spark { public Transform t; public MeshRenderer r; public Vector3 v; public float life, age, size; public Color color; }
        readonly List<Spark> sparks = new List<Spark>();
        MaterialPropertyBlock block;
        float sparkDebt;

        void BuildSparks()
        {
            if (!sparkMaterial) return;
            block = new MaterialPropertyBlock();
            var quad = new Mesh { name = "Spark quad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("Spark", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform.parent, false); go.SetActive(false);
                go.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = sparkMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                sparks.Add(new Spark { t = go.transform, r = r });
            }
        }

        void EmitSparks(float dt)
        {
            if (sparks.Count == 0) return;
            int tier = DriftTier;
            float rate = Drifting ? (tier > 0 ? 90f : 30f) : Boosting ? 40f : 0f;
            sparkDebt += rate * dt;
            while (sparkDebt >= 1f)
            {
                sparkDebt -= 1f;
                var s = sparks.Find(x => !x.t.gameObject.activeSelf);
                if (s == null) break;
                bool boostPuff = !Drifting;
                float side = Random.value < .5f ? -1f : 1f;
                Vector3 origin = transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f));
                s.t.position = origin; s.age = 0f; s.life = boostPuff ? .32f : tier > 0 ? .3f : .2f;
                s.size = boostPuff ? .5f : tier > 0 ? .34f + .06f * tier : .16f;
                s.color = boostPuff ? new Color(1f, .78f, .35f) : TierColor[tier];
                s.v = (-transform.forward * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + transform.right * side * Random.Range(.2f, 1.2f));
                s.t.gameObject.SetActive(true);
            }
            Vector3 cam = chaseCamera ? chaseCamera.transform.position : transform.position + Vector3.up;
            foreach (var s in sparks)
            {
                if (!s.t.gameObject.activeSelf) continue;
                s.age += dt;
                if (s.age >= s.life) { s.t.gameObject.SetActive(false); continue; }
                s.v += Vector3.down * 6f * dt;
                s.t.position += s.v * dt;
                float k = 1f - s.age / s.life;
                s.t.localScale = Vector3.one * s.size * (.45f + .55f * k);
                s.t.rotation = Quaternion.LookRotation(s.t.position - cam);
                block.SetColor("_Color", s.color * (0.9f + .9f * k));
                s.r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ camera
        public bool FloorBelow(Vector3 point, out float height)
        {
            height = float.NegativeInfinity;
            bool found = false;
            if (cameraFloor == null) return false;
            var ray = new Ray(point + Vector3.up * 60f, Vector3.down);
            foreach (var floor in cameraFloor)
                if (floor && floor.Raycast(ray, out RaycastHit hit, 140f) && hit.point.y > height) { height = hit.point.y; found = true; }
            return found;
        }

        protected void LateUpdate() => UpdateCamera(1f - Mathf.Exp(-8f * Time.deltaTime));

        bool wasLookingBack;
        public void UpdateCamera(float blend)
        {
            if (!chaseCamera) return;
            Vector3 front = transform.forward; front.y = 0; front.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, front);
            Vector3 target, look;
            if (LookingBack)
            {
                target = transform.position + front * 3.6f + Vector3.up * 2.0f;
                look = transform.position - front * 9f + Vector3.up * .9f;
            }
            else
            {
                target = transform.position - front * 4.8f + Vector3.up * 2.45f - side * slide * .035f;
                look = transform.position + Vector3.up * .92f + front * 3.7f;
            }
            if (LookingBack != wasLookingBack) blend = 1f;    // cut, like a mirror glance
            wasLookingBack = LookingBack;
            if (FloorBelow(target, out float floor)) target.y = Mathf.Max(target.y, floor + 1.1f);
            Vector3 next = Vector3.Lerp(chaseCamera.transform.position, target, blend);
            if (FloorBelow(next, out floor)) next.y = Mathf.Max(next.y, floor + .8f);
            // A slow kart can land within one camera length of a vertical lip.
            // Slide the camera forward if the road itself would hide the kart.
            if (course.HasLedges && cameraFloor != null)
            {
                Vector3 focus = transform.position + Vector3.up * .92f;
                Vector3 ray = next - focus;
                float length = ray.magnitude;
                foreach (var surface in cameraFloor)
                    if (surface && surface.Raycast(new Ray(focus, ray), out var hit, length))
                        length = Mathf.Max(0f, hit.distance - .22f);
                if (length < ray.magnitude)
                {
                    float fraction = length / ray.magnitude;
                    next = focus + ray * fraction;
                    next.y = Mathf.Max(next.y, transform.position.y + 2.45f);
                }
            }
            chaseCamera.transform.position = next;
            chaseCamera.transform.LookAt(look);
            chaseCamera.fieldOfView = Mathf.Lerp(chaseCamera.fieldOfView, Boosting ? 72f : 64f, blend);
        }

        // ------------------------------------------------------------------ HUD
        GUIStyle big, small, center, title, banner;
        public bool showHelp = true;

        protected void OnGUI()
        {
            if (!showHud) return;
            if (big == null)
            {
                var font = KartUnity.Game.GameUi.Font;   // Korean-capable OS font
                big = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13 };
                center = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 12, alignment = TextAnchor.MiddleCenter };
                banner = new GUIStyle(GUI.skin.label) { font = font, fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1) showHelp = !showHelp;
            GUI.depth = 2;
            // The HUD lives inside this kart's camera viewport, so split screen gives every slot its own.
            Rect view = chaseCamera ? chaseCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            GUI.BeginGroup(new Rect(view.x, Screen.height - view.yMax, view.width, view.height));
            float W = view.width, H = view.height;
            if (!string.IsNullOrEmpty(slotLabel))
            {
                var tag = KartUnity.Game.KartRoster.SlotColors[(slot - 1 + 4) % 4];
                var was = GUI.color; GUI.color = tag; GUI.DrawTexture(new Rect(0, 0, W, 4), Texture2D.whiteTexture); GUI.color = was;
                GUI.Label(new Rect(W - 120, H - 44, 108, 40), slotLabel, banner);
            }
            GUI.Box(new Rect(18, 18, 250, 96), "");
            GUI.Label(new Rect(30, 22, 230, 30), $"{Mathf.RoundToInt(Mathf.Abs(Speed) * 3.6f)} km/h", big);
            GUI.Label(new Rect(30, 52, 230, 20), $"랩 {Timer:0.00}초" + (CompletedLaps > 0 ? $"   지난 랩 {LastLap:0.00}초" : ""), small);
            GUI.Label(new Rect(30, 72, 230, 20), LapStarted ? $"체크포인트 {NextCheckpoint - 1} / {CheckpointCount - 1}   완주 {CompletedLaps}바퀴" : "출발선을 지나세요", small);
            GUI.Label(new Rect(30, 92, 230, 20), Spinning ? "꿀에 걸렸다!" : Boosting ? "부스트" : Drifting ? "드리프트  " + new string('★', DriftTier + 1) : LookingBack ? "뒤 보는 중" : "", small);

            // Item box, top centre.
            float bx = compactHud ? W - 128f : W / 2f - 55f;   // split screen: item box top right, clear of the speed box
            GUI.Box(new Rect(bx, 16, 110, 74), "");
            GUI.Label(new Rect(bx, 18, 110, 18), "아이템", title);
            string[] itemNames = { "대시", "버블", "꿀" };
            string name = Rolling ? itemNames[(int)(Time.unscaledTime * 12f) % 3] : CurrentItem == Course03Item.Dash ? itemNames[0] : CurrentItem == Course03Item.Bubble ? itemNames[1] : CurrentItem == Course03Item.Honey ? itemNames[2] : "-";
            var prev = GUI.color;
            GUI.color = Rolling ? new Color(1, 1, 1, .7f) : CurrentItem == Course03Item.Dash ? new Color(1f, .8f, .45f) : CurrentItem == Course03Item.Bubble ? new Color(.65f, .9f, 1f) : CurrentItem == Course03Item.Honey ? new Color(1f, .85f, .4f) : Color.white;
            GUI.Label(new Rect(bx, 38, 110, 30), name, center);
            GUI.color = prev;
            if (ShieldTime > 0f) GUI.Label(new Rect(bx, 66, 110, 20), $"버블 {ShieldTime:0.0}초", title);

            if (!string.IsNullOrEmpty(raceBanner)) GUI.Label(new Rect(W / 2f - 260, compactHud ? 120 : 96, 520, 48), raceBanner, banner);

            // Drift charge bar.
            if (Drifting)
            {
                float w = 220f, x = W / 2f - w / 2f, y = H - 54f;
                GUI.Box(new Rect(x, y, w, 16), "");
                GUI.color = TierColor[Mathf.Max(1, DriftTier)];
                GUI.DrawTexture(new Rect(x + 2, y + 2, (w - 4) * Mathf.Clamp01(driftCharge / 2.6f), 12), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // Phone controller: QR until a phone drives this slot.
            if (phone && phone.Running)
            {
                if (!PhoneDriving && compactHud) GUI.Label(new Rect(22, H - 30, 300, 20), keys == KeyScheme.ArrowKeys ? "방향키 · 오른쪽 Shift 드리프트" : keys == KeyScheme.LeftKeys ? "WASD · Space 드리프트" : $"P{slot} 휴대폰 대기 중", small);
                else if (!PhoneDriving && phone.Qr)
                {
                    GUI.Box(new Rect(18, H - 240, 236, 222), "");
                    GUI.DrawTexture(new Rect(26, H - 232, 140, 140), phone.Qr);
                    GUI.Label(new Rect(26, H - 88, 226, 66), $"같은 와이파이의 휴대폰으로 찍기\n{phone.Address}" + (phone.Address.StartsWith("https") ? "\n경고 화면: 고급 > 계속" : ""), small);
                }
                else if (PhoneDriving) GUI.Label(new Rect(22, H - 30, 260, 20), $"휴대폰 연결됨  P{slot}", small);
            }
            else if (phone && phone.Error != null) GUI.Label(new Rect(22, H - 30, 420, 20), "휴대폰 컨트롤러 꺼짐: " + phone.Error, small);

            if (showHelp && !compactHud)
            {
                const string help = "W / S   가속 / 브레이크\nA / D   조향\nSpace, Shift   드리프트\nE, Ctrl   아이템\nC, Q   뒤 보기\nR 리셋   Esc 일시정지   F1 도움말\n패드  A 가속 · B 브레이크 · RB 드리프트\n        LB 아이템 · Y 뒤 보기";
                GUI.Box(new Rect(W - 296, H - 178, 278, 160), "");
                GUI.Label(new Rect(W - 286, H - 172, 266, 155), help, small);
            }
            GUI.EndGroup();
        }
    }
}
