using System.Collections.Generic;
using UnityEngine;
using KartUnity.Audio;

namespace KartUnity.Courses
{
    // Kart for every course, with arcade racing controls:
    //  - drift: hold drift while steering at speed; the kart slides into the turn and charges sparks
    //    (blue, orange, pink). Releasing gives a mini-boost that grows with the spark tier. Grass does not cancel it.
    //  - items: drive through a star-candy pod to roll an item (odds depend on race position); the item button uses it.
    //    Dash, Bubble (shield), Honey (puddle behind), Balloon (homing water balloon), Rocket (4 s ram), Cloud (slows
    //    every kart ahead), TripleDash.
    //  - bumps: karts push each other (two circles per kart, heavier karts win), a rocket spins whatever it touches.
    //  - slipstream: stay right behind a kart for a second for a boost. Start dash: press the throttle in the last
    //    0.6 s of the countdown; pressing it too early spins the wheels.
    //  - look back: hold to see behind the kart; the view is locked to the kart while held.
    // Input comes from the keyboard, a gamepad and a phone controller (Course03PhonePad) for the same slot.
    public partial class Course03Drive : MonoBehaviour, IKartBody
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
        public int raceSlot = 0;                             // 0-based grid slot (minimap colour, balloon targets)
        [System.NonSerialized] public int driverIndex;      // 0-3: Original 1-4 (for race voice feedback)
        public float weight = 1f;                            // KartRoster: heavier karts push lighter ones away
        [System.NonSerialized] public float raceClock = 1f;  // seconds since GO, negative during the countdown (OnlineRace)
        [System.NonSerialized] public float cpuStartChance = .5f;   // autopilot karts: chance of a start dash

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
        public int Bumps { get; private set; }               // kart-to-kart contacts that bounced
        public int BalloonHits { get; private set; }
        public int CloudHits { get; private set; }
        public int RocketRams { get; private set; }          // karts spun by this kart's rocket
        public int StartBoosts { get; private set; }
        public int StartStalls { get; private set; }
        public int SlipBoosts { get; private set; }
        public bool Boosting => boostRemaining > 0f;
        public bool Drifting { get; private set; }
        public int DriftTier => !Drifting ? 0 : driftCharge >= 2.6f ? 3 : driftCharge >= 1.6f ? 2 : driftCharge >= .8f ? 1 : 0;
        public float DriftCharge => driftCharge;
        public bool LookingBack { get; private set; }
        public bool Spinning => spinRemaining > 0f;
        public bool Stalled => stallRemaining > 0f;
        public float ShieldTime => shieldRemaining;
        public bool Rocket => rocketRemaining > 0f;
        public float RocketTime => rocketRemaining;
        public bool Clouded => cloudRemaining > 0f;
        public bool Drafting { get; private set; }
        public float SlipCharge => slipCharge;
        public int DashCharges => dashCharges;
        public Course03Item CurrentItem { get; private set; }
        public bool Rolling => rollRemaining > 0f;
        public bool PhoneDriving { get; private set; }
        public float SimTime { get; private set; }
        public float SlideAngle => slide;
        public float SteerInput { get; private set; }
        public float BestLap { get; private set; }

        // IKartBody: how other karts, balloons and the minimap see this one.
        int IKartBody.RaceSlot => raceSlot;
        public Vector3 Position => transform.position;
        public Vector3 Velocity => stepVelocity;
        float IKartBody.Weight => weight;
        public float Progress => !course ? 0f : LapStarted ? CompletedLaps * course.Length + Distance : Distance - course.Length;
        float IKartBody.Station => Distance;
        float IKartBody.Side => Lateral;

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
        public bool Airborne => fallSpeed > 0f || flight > 0f || Gliding;
        public const float OffRoadLimit = 8.8f, FencedLimit = 5.3f;
        public const float OffRoadFactor = .6f;              // top speed on the grass (was .39 and cancelled drifts)
        public const float StartWindow = .6f, StartTooEarly = 1.4f;
        const float BodyHalf = .55f, BodyRadius = .74f;      // a kart is two circles 1.1 m apart
        const float Bounce = .6f, MinKick = 3.5f, RocketMass = 40f;
        const float SlipNeed = 1f, SlipCooldown = 1.2f;
        static readonly float[] MiniBoostSeconds = { 0f, .7f, 1.1f, 1.5f };
        static readonly float[] MiniBoostKick = { 0f, 3f, 4.5f, 6f };
        static readonly Color[] TierColor = { new Color(1f, 1f, 1f), new Color(.45f, .75f, 1f), new Color(1f, .62f, .25f), new Color(1f, .45f, .85f) };
        public static readonly string[] ItemNames = { "-", "대시", "버블", "꿀", "물풍선", "로켓 사탕", "먹구름", "트리플 대시" };
        static readonly Color[] ItemColors = { Color.white, new Color(1f, .8f, .45f), new Color(.65f, .9f, 1f), new Color(1f, .85f, .4f), new Color(.55f, .8f, 1f), new Color(1f, .55f, .75f), new Color(.72f, .74f, .84f), new Color(1f, .72f, .35f) };
        static readonly Color HoneyColor = new Color(1f, .8f, .3f), BalloonColor = new Color(.5f, .78f, 1f), RocketColor = new Color(1f, .5f, .72f), CloudColor = new Color(.55f, .6f, .72f), StarColor = new Color(1f, .93f, .55f);

        int segment;
        float heading, roll, steeringVisual, boostRemaining, boostCap = 30f;
        float driftCharge, slide, hop, spinRemaining, spinAngle, shieldRemaining, rollRemaining;
        float rocketRemaining, cloudRemaining, stallRemaining, slipCharge, slipCooldown, wobble, wobbleTime, ramGuardUntil;
        int driftDir, lastPad = -1, dashCharges;
        bool driftWasHeld, itemWasHeld;
        Vector3 bumpVelocity, stepVelocity;
        readonly Dictionary<IKartBody, float> contactUntil = new Dictionary<IKartBody, float>();
        bool startArmed, startGas; float startGasSince;
        Quaternion[] wheelRest, steeringRest;
        Quaternion helmRest, bodyRest;
        Vector3 bodyRestPos;
        System.Random dice = new System.Random(3);
        float stateSent;
        Transform rocketProp, cloudProp;

        protected void Awake()
        {
            wheelRest = Capture(wheels);
            steeringRest = Capture(frontSteering);
            helmRest = steeringWheel ? steeringWheel.localRotation : Quaternion.identity;
            if (body) { bodyRest = body.localRotation; bodyRestPos = body.localPosition; }
            if (!phone) phone = FindFirstObjectByType<Course03PhonePad>();
            if (sparkMaterial && !Course03Fx.material) Course03Fx.material = sparkMaterial;
            if (humanInput && !GetComponent<KartDriveAudio>())
                KartDriveAudio.Attach(this, driverIndex, 0, true);
            ResetRun();
        }

        void OnEnable() { if (!KartField.All.Contains(this)) KartField.All.Add(this); }
        void OnDisable() => KartField.All.Remove(this);

        private static Quaternion[] Capture(Transform[] nodes)
        {
            var result = new Quaternion[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) result[i] = nodes[i].localRotation;
            return result;
        }

        public void ResetRun()
        {
            ClearCourseEffects();
            glideHeight = lift = waterDepth = bubbleDebt = 0;
            bendLook = crestLook = horizonRoll = 0f;
            Distance = course.Length - 4f;
            segment = Mathf.FloorToInt(Distance / course.Length * course.Count);
            Vector3 forward = course.Forward(Distance);
            heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(spawn.position, Quaternion.LookRotation(forward));
            fallSpeed = 0f;
            Speed = roll = Timer = LastLap = steeringVisual = 0f;
            CompletedLaps = BoostCount = MiniBoostCount = ItemsUsed = HoneyHits = ShieldBlocks = PodRolls = 0; BestLap = 0f;
            Bumps = BalloonHits = CloudHits = RocketRams = StartBoosts = StartStalls = SlipBoosts = 0;
            boostRemaining = driftCharge = slide = hop = spinRemaining = spinAngle = shieldRemaining = rollRemaining = 0f;
            rocketRemaining = cloudRemaining = stallRemaining = slipCharge = slipCooldown = wobble = trauma = fovKick = ramGuardUntil = 0f;
            bumpVelocity = stepVelocity = Vector3.zero; contactUntil.Clear(); ramUntil.Clear(); Drafting = false;
            startArmed = startGas = false;
            Drifting = false; driftWasHeld = itemWasHeld = false; lastPad = -1;
            CurrentItem = Course03Item.None; dashCharges = 0; dice = new System.Random(3);
            LapStarted = false;
            NextCheckpoint = 1;
            flashUntil = hitUntil = 0f;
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
            WatchStart(input);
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

        // ------------------------------------------------------------------ start dash
        // During the countdown remember when the throttle went down; at GO a late press pays out, an early one stalls.
        void WatchStart(KartSlotInput input)
        {
            if (frozen && raceClock < 0f)
            {
                startArmed = true;
                bool gas = input.throttle > .5f;
                if (gas && !startGas) startGasSince = raceClock;
                startGas = gas;
                return;
            }
            if (!startArmed || frozen || raceClock < 0f) return;   // a pause during the countdown is not the start
            startArmed = false;
            if (!humanInput)
            {
                if (Random.value < cpuStartChance) StartDash();
                return;
            }
            if (!startGas || input.throttle <= .5f) return;
            if (startGasSince >= -StartWindow) StartDash();
            else if (startGasSince < -StartTooEarly)
            {
                stallRemaining = .9f; StartStalls++;
                Flash("헛바퀴!", new Color(.75f, .78f, .85f));
                if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.startStall, 0.9f, 1f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "hit", 1, 0.6f); }
            }
        }

        void StartDash()
        {
            Boost(1.3f, 6f, 9f);
            StartBoosts++; fovKick = Mathf.Max(fovKick, 7f); AddTrauma(.18f);
            Flash("스타트 대시!", new Color(1f, .82f, .3f));
            Course03Fx.Burst(transform.position - transform.forward * .9f + Vector3.up * .3f, new Color(1f, .78f, .35f), 12, 3f, .55f, .4f, 1f, 2f);
            if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.95f, 1.06f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "start", 1, 0.5f); }
        }

        // ------------------------------------------------------------------ driving
        // Kept for the course01/02 style tests: throttle and steer only.
        public void Drive(float throttle, float steer, float dt) => Drive(new KartSlotInput { throttle = throttle, steer = steer }, dt);

        public void Drive(KartSlotInput input, float dt)
        {
            SimTime += dt;
            if (items && !items.externalClock) items.now = SimTime;
            float itemNow = items ? items.now : SimTime;
            float previousDistance = Distance;
            bool wasFlying = Airborne, press = input.drift && !driftWasHeld;
            float throttle = input.throttle, steer = Mathf.Clamp(input.steer, -1f, 1f);
            LookingBack = input.lookback;
            if (stallRemaining > 0f) { stallRemaining = Mathf.Max(0f, stallRemaining - dt); throttle = 0f; }
            if (Slowed) steer *= .71f;
            if (Spinning) { throttle = 0f; steer = 0f; }

            // Item button: use on press.
            if (input.item && !itemWasHeld) UseItem();
            itemWasHeld = input.item;
            if (rollRemaining > 0f && (rollRemaining -= dt) <= 0f)
            {
                CurrentItem = pendingItem != Course03Item.None ? pendingItem : OfflineRoll();
                dashCharges = CurrentItem == Course03Item.TripleDash ? 3 : 0;
                pendingItem = Course03Item.None;
            }
            shieldRemaining = Mathf.Max(0f, shieldRemaining - dt);
            rocketRemaining = Mathf.Max(0f, rocketRemaining - dt);
            cloudRemaining = Mathf.Max(0f, cloudRemaining - dt);

            // Drift: a press hops; holding it while steering at speed starts the slide. Grass does not end it.
            if (!Airborne && input.drift && !driftWasHeld) { hop = .2f; if (humanInput) KartAudio.PlaySfx(KartAudio.Clips?.kartHop, 0.68f, 1f, 0.06f); }
            driftWasHeld = input.drift;
            if (!Airborne && !Drifting && input.drift && Mathf.Abs(steer) > .35f && Speed > 8f && !Spinning)
            {
                Drifting = true; driftDir = steer > 0 ? 1 : -1; driftCharge = 0f;
            }
            if (Drifting && (!input.drift || Speed < 6f || Spinning))
            {
                int tier = input.drift || Spinning ? 0 : DriftTier;   // only a clean release pays out
                Drifting = false;
                if (tier > 0)
                {
                    Boost(MiniBoostSeconds[tier], 5f, MiniBoostKick[tier]); MiniBoostCount++;
                    if (humanInput)
                    {
                        KartAudio.PlaySfx(KartAudio.Clips?.boostMini, 0.80f + tier * 0.05f, 0.94f + tier * 0.08f, 0.03f);
                        if (tier >= 2) KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f);
                    }
                }
                driftCharge = 0f;
            }

            float cap = Mathf.Abs(Lateral) > 5.4f ? topSpeed * OffRoadFactor : topSpeed;
            boostRemaining = Mathf.Max(0f, boostRemaining - dt);
            if (Boosting) cap = Mathf.Max(cap, boostCap);
            if (Drifting) cap *= .97f;
            float power = acceleration;
            if (course.Tour) cap = AdjustForTerrain(cap, ref power, dt);
            if (Submerged)
            {
                cap *= .90f;
                if (!Boosting) power *= .75f;
            }
            if (Clouded && !Rocket) cap *= .65f;
            float target = throttle > 0f ? cap * throttle : throttle < 0f ? -4.5f : 0f;
            float accel = throttle < 0f && Speed > 0f ? 24f : throttle != 0f ? power : 5f;
            if (Boosting && throttle >= 0f && (!Clouded || Rocket)) { target = cap; accel = 16f; }
            if (Clouded && Speed > cap) accel = Mathf.Max(accel, 14f);
            if (Spinning) { target = 0f; accel = 14f; }
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);

            if (Drifting)
            {
                float into = steer * driftDir;   // -1 counter-steer .. +1 into the turn
                heading += driftDir * Mathf.Lerp(30f, 95f, (into + 1f) * .5f) * steering * (Submerged ? .85f : Gliding ? .88f : 1f) * dt;
                bool apex = course.Tour && course.Tour.number == 3 && TourStage.Apex(Distance,Lateral);
                driftCharge += dt * Mathf.Lerp(.7f, 1.3f, (into + 1f) * .5f) * driftGrip * (Submerged ? .8f : 1f) * (apex ? 1.5f : 1);
            }
            else heading += steer * Mathf.Sign(Speed) * Mathf.Min(Mathf.Abs(Speed) * 11f, 88f) * steering * (Submerged ? .85f : Gliding ? .88f : 1f) * dt;

            Vector3 direction = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            stepVelocity = direction * Speed + bumpVelocity;       // what other karts see this step (before bumps)
            Vector3 position = transform.position + stepVelocity * dt;
            if (!frozen) Collide(ref position, direction);
            bumpVelocity *= Mathf.Exp(-4.5f * dt);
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
            float rawOffset = lateral;
            if (course.Tour) CheckCourse(previousDistance, itemNow, ref lateral);
            if (rawOffset != lateral) position = center + right * lateral;
            if (Mathf.Abs(lateral) > maxOffset)
            {
                lateral = Mathf.Clamp(lateral, -maxOffset, maxOffset);
                position = center + right * lateral;
                Speed = Mathf.MoveTowards(Speed, 0f, 16f * dt);
                float outward = Vector3.Dot(bumpVelocity, right) * Mathf.Sign(lateral);
                if (outward > 0f) bumpVelocity -= right * Mathf.Sign(lateral) * outward;   // a bump into the fence stops there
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
            if (course.Tour)
            {
                Arc(previousDistance, dt, ref position);
                UpdateTravel(previousDistance, dt, ref position);
                Trick(wasFlying, press, dt);
            }
            Vector3 normal = course.SurfaceNormal(Distance, lateral);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, normal), normal));

            Slipstream(position, direction, dt);

            int pad = Airborne ? -1 : course.BoostPadAt(Distance, lateral);
            if (pad >= 0 && pad != lastPad && Speed > 0f && Vector3.Dot(direction, tangent) > .45f)
            {
                Boost(1.1f, 7f, 7.5f);
                BoostCount++;
                if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.90f, 1f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f); }
                else KartAudio.PlaySfxWorld(KartAudio.Clips?.boostPad, position, 0.55f);
            }
            lastPad = pad;

            if (items && !Airborne)
            {
                if (items.net != null) { foreach (int podIndex in items.Touch(Distance, Lateral, itemNow)) items.net.ClaimPod(this, podIndex); }
                else if (items.Collect(Distance, Lateral, itemNow) > 0 && CurrentItem == Course03Item.None && !Rolling)
                {
                    rollRemaining = 1.1f; PodRolls++;
                    if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.itemPickup, 0.85f, 1f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "item", 0, 2.8f); }
                }
                int puddle = items.HitHoneyId(Distance, Lateral, itemNow);
                if (puddle >= 0)
                {
                    bool landed = TakeHit(Course03Hit.Honey);
                    items.net?.ReportHoneyHit(this, puddle, !landed);
                }
                if (!frozen)
                {
                    int balloon = items.HitBalloon(raceSlot, position);
                    if (balloon >= 0)
                    {
                        TakeHit(Course03Hit.Balloon);
                        items.net?.ReportBalloonHit(this, balloon);
                    }
                }
            }
            if (spinRemaining > 0f) { spinRemaining = Mathf.Max(0f, spinRemaining - dt); spinAngle += 720f * dt; } else spinAngle = 0f;

            UpdateLap(previousDistance, Distance, dt);
            ApplyVisuals(steer, dt);
        }

        // Sets a boost of `seconds` with a top speed `over` m/s above normal and an instant `kick`; never lowers a bigger boost.
        void Boost(float seconds, float over, float kick)
        {
            boostCap = Boosting ? Mathf.Max(boostCap, topSpeed + over) : topSpeed + over;
            boostRemaining = Mathf.Max(boostRemaining, seconds);
            Speed = Mathf.Max(Speed, Mathf.Min((topSpeed + over) * (Submerged ? .90f : 1f), Speed + kick));
        }

        // ------------------------------------------------------------------ bumps
        // Each kart is two circles on its heading. This kart pushes itself out of every kart it overlaps by the other's
        // share of the weight and bounces off it. A pair of karts simulated on this PC is settled once, for both;
        // a kart from another PC is settled there for its own side.
        void Collide(ref Vector3 position, Vector3 direction)
        {
            Vector2 me = Flat(position), fwd = Flat(direction).normalized;
            for (int i = 0; i < KartField.All.Count; i++)
            {
                var other = KartField.All[i];
                if (ReferenceEquals(other, this)) continue;
                var otherLocal = other as Course03Drive;
                if (otherLocal && otherLocal.frozen) continue;
                Vector3 op = other.Position;
                if (Mathf.Abs(op.y - position.y) > 2.2f) continue;            // a road crossing over or under this one
                Vector2 o = Flat(op);
                if ((o - me).sqrMagnitude > 9f) continue;
                Vector2 ofwd = other is Component c && c ? Flat(c.transform.forward).normalized : fwd;
                Closest(me - fwd * BodyHalf, me + fwd * BodyHalf, o - ofwd * BodyHalf, o + ofwd * BodyHalf, out Vector2 pa, out Vector2 pb);
                Vector2 delta = pa - pb;
                float dist = delta.magnitude;
                if (dist >= 2f * BodyRadius) continue;
                Vector2 n = dist > 1e-3f ? delta / dist : (me - o).sqrMagnitude > 1e-6f ? (me - o).normalized : new Vector2(fwd.y, -fwd.x);
                Vector3 n3 = new Vector3(n.x, 0f, n.y);
                float myMass = Rocket ? RocketMass : weight, otherMass = other.Rocket ? RocketMass : Mathf.Max(.2f, other.Weight);
                float share = otherMass / (myMass + otherMass);                 // how much of the push is mine
                float pen = 2f * BodyRadius - dist;
                position += n3 * pen * share;
                if (otherLocal) otherLocal.transform.position -= n3 * pen * (1f - share);
                me = Flat(position);

                Vector3 contact = new Vector3((pa.x + pb.x) * .5f, position.y + .5f, (pa.y + pb.y) * .5f);
                if (other.Rocket && !Rocket && !Spinning && TakeHit(Course03Hit.Rocket) && otherLocal) otherLocal.RocketRams++;   // a remote rammer counts on its own PC
                if (Rocket && otherLocal && !otherLocal.Rocket && !otherLocal.Spinning && otherLocal.TakeHit(Course03Hit.Rocket)) RocketRams++;
                else if (Rocket && !otherLocal && !other.Rocket && NewRam(other)) RocketRams++;      // its own PC spins it

                float closing = Vector2.Dot(Flat(stepVelocity) - Flat(other.Velocity), n);
                if (closing >= 0f || InContact(other)) continue;
                float total = Mathf.Max((1f + Bounce) * -closing, MinKick);
                Bounced(n3 * total * share, direction, contact, total * share);
                MarkContact(other);
                if (otherLocal)
                {
                    otherLocal.Bounced(-n3 * total * (1f - share), Quaternion.Euler(0, otherLocal.heading, 0) * Vector3.forward, contact, total * (1f - share));
                    otherLocal.MarkContact(this);
                }
            }
        }

        // A bounce of `dv` (world, planar): the part along the heading changes the speed, the rest slides the kart sideways.
        void Bounced(Vector3 dv, Vector3 direction, Vector3 contact, float strength)
        {
            float along = Vector3.Dot(dv, direction);
            Speed = Mathf.Clamp(Speed + along, -6f, topSpeed + 10f);
            bumpVelocity += dv - direction * along;
            if (bumpVelocity.sqrMagnitude > 81f) bumpVelocity = bumpVelocity.normalized * 9f;
            Bumps++;
            float side = Vector3.Dot(Vector3.Cross(Vector3.up, direction), dv);
            wobble = Mathf.Clamp(strength * 3f, 4f, 16f) * (side >= 0f ? 1f : -1f); wobbleTime = 0f;
            AddTrauma(Mathf.Clamp(strength / 9f, .12f, .45f));
            Course03Fx.Burst(contact, StarColor, Mathf.Clamp(Mathf.RoundToInt(strength * 2f), 5, 14), 4f, .38f, .45f, 2.2f, 7f);
            float bumpVol = Mathf.Clamp(0.45f + strength * 0.06f, 0.45f, 0.92f);
            if (humanInput) KartAudio.PlaySfx(KartAudio.Clips?.kartBump, bumpVol, 1f, 0.08f, 0.09f);
            else KartAudio.PlaySfxWorld(KartAudio.Clips?.kartBump, contact, bumpVol * 0.7f, 1f, 34f, 0.12f);
        }

        bool InContact(IKartBody other) => contactUntil.TryGetValue(other, out float until) && SimTime < until;
        void MarkContact(IKartBody other) => contactUntil[other] = SimTime + .35f;
        readonly Dictionary<IKartBody, float> ramUntil = new Dictionary<IKartBody, float>();
        bool NewRam(IKartBody other) { if (ramUntil.TryGetValue(other, out float until) && SimTime < until) return false; ramUntil[other] = SimTime + 1.2f; return true; }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        // Closest points of segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).
        static void Closest(Vector2 p1, Vector2 q1, Vector2 p2, Vector2 q2, out Vector2 c1, out Vector2 c2)
        {
            Vector2 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = d1.sqrMagnitude, e = d2.sqrMagnitude, f = Vector2.Dot(d2, r), s, t;
            if (a <= 1e-6f && e <= 1e-6f) s = t = 0f;
            else if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float cc = Vector2.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-cc / a); }
                else
                {
                    float b = Vector2.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - cc * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-cc / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - cc) / a); }
                }
            }
            c1 = p1 + d1 * s; c2 = p2 + d2 * t;
        }

        // ------------------------------------------------------------------ slipstream
        // Right behind a moving kart (2-11 m, within 1.5 m of its line) the gauge fills; full after a second it pays a boost.
        void Slipstream(Vector3 position, Vector3 direction, float dt)
        {
            Drafting = false;
            slipCooldown = Mathf.Max(0f, slipCooldown - dt);
            if (Speed > 13f && !Spinning && !Rocket && !frozen)
            {
                Vector3 right = Vector3.Cross(Vector3.up, direction);
                foreach (var other in KartField.All)
                {
                    if (ReferenceEquals(other, this)) continue;
                    Vector3 rel = other.Position - position;
                    if (Mathf.Abs(rel.y) > 2f) continue;
                    float along = Vector3.Dot(rel, direction), side = Mathf.Abs(Vector3.Dot(rel, right));
                    if (along > 2.2f && along < 11f && side < 1.5f && Vector3.Dot(other.Velocity, direction) > 9f) { Drafting = true; break; }
                }
            }
            slipCharge = Drafting && slipCooldown <= 0f ? slipCharge + dt : Mathf.Max(0f, slipCharge - dt * 1.5f);
            if (slipCharge < SlipNeed) return;
            slipCharge = 0f; slipCooldown = SlipCooldown; SlipBoosts++;
            Boost(1.2f, 4.5f, 2.5f);
            fovKick = Mathf.Max(fovKick, 5f);
            if (humanInput)
            {
                Flash("슬립스트림!", new Color(.8f, .95f, 1f), .8f);
                KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.85f, 1.12f, 0.03f);
                KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f);
            }
        }

        // ------------------------------------------------------------------ items and hits
        public void UseItem()
        {
            if (CurrentItem == Course03Item.None || Rolling) return;
            var c = KartAudio.Clips;
            switch (CurrentItem)
            {
                case Course03Item.Dash:
                    Boost(1.5f, 7f, 8f);
                    if (humanInput) { KartAudio.PlaySfx(c?.boostPad, 0.90f, 1.02f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.4f); }
                    else KartAudio.PlaySfxWorld(c?.boostPad, transform.position, 0.55f);
                    break;
                case Course03Item.TripleDash:
                    Boost(1.2f, 7f, 7f); ItemsUsed++; fovKick = Mathf.Max(fovKick, 4f);
                    if (humanInput) { KartAudio.PlaySfx(c?.boostMini, 0.90f, 1.08f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.4f); }
                    else KartAudio.PlaySfxWorld(c?.boostMini, transform.position, 0.55f);
                    if (--dashCharges > 0) return;   // keep the rest
                    CurrentItem = Course03Item.None; return;
                case Course03Item.Bubble:
                    shieldRemaining = 8f;
                    if (humanInput) KartAudio.PlaySfx(c?.itemBubbleOn, 0.88f, 1f, 0.04f);
                    else KartAudio.PlaySfxWorld(c?.itemBubbleOn, transform.position, 0.55f);
                    break;
                case Course03Item.Honey:
                    if (items && items.net != null) items.net.RequestHoney(this, Distance - 3.6f, Mathf.Clamp(Lateral, -5f, 5f));
                    else if (items) items.DropHoney(Distance - 3.6f, Mathf.Clamp(Lateral, -5f, 5f), items.now);
                    if (humanInput) KartAudio.PlaySfx(c?.itemHoneyDrop, 0.85f, 1f, 0.06f);
                    else KartAudio.PlaySfxWorld(c?.itemHoneyDrop, transform.position, 0.55f);
                    break;
                case Course03Item.Balloon:
                    float station = Distance + 2.5f, lateral = Mathf.Clamp(Lateral, -6f, 6f);
                    if (items && items.net != null) items.net.RequestBalloon(this, station, lateral);
                    else if (items) { var target = KartField.Ahead(this); items.LaunchBalloon(raceSlot, target != null ? target.RaceSlot : -1, station, lateral, items.now); }
                    if (humanInput) KartAudio.PlaySfx(c?.itemBalloonThrow, 0.88f, 1f, 0.05f);
                    else KartAudio.PlaySfxWorld(c?.itemBalloonThrow, transform.position, 0.60f);
                    break;
                case Course03Item.Rocket:
                    rocketRemaining = 4f; Boost(4f, 9f, 6f); fovKick = Mathf.Max(fovKick, 9f); AddTrauma(.2f);
                    if (humanInput) { Flash("로켓 사탕!", RocketColor); KartAudio.PlaySfx(c?.itemRocketStart, 0.95f, 1f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "boost", 1, 1.0f); }
                    else KartAudio.PlaySfxWorld(c?.itemRocketStart, transform.position, 0.70f);
                    break;
                case Course03Item.Cloud:
                    if (items && items.net != null) items.net.RequestCloud(this);
                    else
                    {
                        int clouded = 0;
                        foreach (var k in KartField.All.ToArray())
                            if (k is Course03Drive d && d != this && d.Progress > Progress && d.TakeHit(Course03Hit.Cloud)) clouded++;
                        if (humanInput) Flash(clouded > 0 ? "먹구름 발사!" : "먹구름: 앞에 아무도 없음", CloudColor);
                    }
                    if (humanInput) KartAudio.PlaySfx(c?.itemCloudCast, 0.90f, 1f, 0.04f);
                    else KartAudio.PlaySfxWorld(c?.itemCloudCast, transform.position, 0.65f);
                    break;
            }
            CurrentItem = Course03Item.None; dashCharges = 0; ItemsUsed++;
        }

        bool AbsorbWithBubble()
        {
            if (shieldRemaining > 0f)
            {
                shieldRemaining = 0f; ShieldBlocks++;
                Course03Fx.Burst(transform.position + Vector3.up * .8f, new Color(.75f, .92f, 1f), 14, 4f, .4f, .4f, 1f, 3f);
                if (humanInput) { Flash("버블이 막았다!", new Color(.7f, .9f, 1f)); KartAudio.PlaySfx(KartAudio.Clips?.itemBubbleBlock, 0.92f, 1f, 0.04f); }
                else KartAudio.PlaySfxWorld(KartAudio.Clips?.itemBubbleBlock, transform.position, 0.65f);
                return true;
            }
            return false;
        }

        // Applies a hit to this kart. A rocket ignores everything; a bubble blocks one hit. Returns true if it landed.
        public bool TakeHit(Course03Hit kind)
        {
            if (Rocket) return false;
            if (kind == Course03Hit.Rocket)
            {
                if (SimTime < ramGuardUntil) return false;      // one ram per pass, so a popped bubble still saves you
                ramGuardUntil = SimTime + 1.2f;
            }
            if (AbsorbWithBubble()) return false;
            Vector3 at = transform.position + Vector3.up * .7f;
            var c = KartAudio.Clips;
            switch (kind)
            {
                case Course03Hit.Honey:
                    Spin(1f, .4f); HoneyHits++;
                    Course03Fx.Burst(at, HoneyColor, 12, 3f, .45f, .5f, 1.5f, 8f);
                    Hit("꿀에 걸렸다!", HoneyColor, .5f);
                    if (humanInput) { KartAudio.PlaySfx(c?.itemHoneyHit, 0.90f); KartAudio.PlaySfx(c?.itemSpinOut, 0.65f); }
                    else KartAudio.PlaySfxWorld(c?.itemHoneyHit, at, 0.65f);
                    break;
                case Course03Hit.Balloon:
                    Spin(1.2f, .3f); BalloonHits++;
                    Course03Fx.Burst(at, BalloonColor, 20, 5f, .5f, .6f, 2.5f, 9f);
                    Hit("물풍선!", BalloonColor, .65f);
                    if (humanInput) { KartAudio.PlaySfx(c?.itemBalloonHit, 0.95f); KartAudio.PlaySfx(c?.itemSpinOut, 0.70f); }
                    else KartAudio.PlaySfxWorld(c?.itemBalloonHit, at, 0.72f);
                    break;
                case Course03Hit.Rocket:
                    Spin(1.1f, .35f);
                    Course03Fx.Burst(at, StarColor, 16, 6f, .45f, .5f, 3f, 8f);
                    Hit("로켓에 받혔다!", RocketColor, .7f);
                    if (humanInput) { KartAudio.PlaySfx(c?.propHit, 0.95f); KartAudio.PlaySfx(c?.itemSpinOut, 0.72f); }
                    else KartAudio.PlaySfxWorld(c?.propHit, at, 0.72f);
                    break;
                case Course03Hit.Cloud:
                    cloudRemaining = 3f; CloudHits++;
                    Hit("먹구름!", CloudColor, .3f);
                    if (humanInput) KartAudio.PlaySfx(c?.itemCloudCast, 0.88f, 0.95f);
                    break;
            }
            if (humanInput) KartAudio.PlayDriverVoice(driverIndex, "hit", 1, 1.8f);
            return true;
        }

        void Spin(float seconds, float keep)
        {
            spinRemaining = Mathf.Max(spinRemaining, seconds); Speed *= keep;
            Drifting = false; driftCharge = 0f;
        }

        void Hit(string text, Color color, float shake)
        {
            AddTrauma(shake);
            hitColor = color; hitUntil = Time.time + .35f;
            if (humanInput || showHud) Flash(text, color);
        }

        Course03Item OfflineRoll()
        {
            int n = 0, ahead = 0;
            foreach (var k in KartField.All) { n++; if (!ReferenceEquals(k, this) && k.Progress > Progress) ahead++; }
            return Course03Items.Roll(n > 1 ? ahead / (n - 1f) : 0f, dice);
        }

        // For tests and tutorials.
        public void GiveItem(Course03Item item) { CurrentItem = item; rollRemaining = 0f; dashCharges = item == Course03Item.TripleDash ? 3 : 0; }

        // Online: the host granted a pod's item; it appears after the usual roll.
        public void GrantItem(Course03Item item)
        {
            if (!CanTakeItem) return;
            pendingItem = item; rollRemaining = 1.1f; PodRolls++; ItemsGranted++;
            if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.itemPickup, 0.85f, 1f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "item", 0, 2.8f); }
        }

        // Continue from another peer's kart state (a CPU takes over a slot whose player left).
        public void Adopt(Vector3 position, float headingDegrees, float speed, float distance, int laps, bool lapStarted, int nextCheckpoint)
        {
            fallSpeed = 0f;
            if (course.HasLedges && position.y > course.Sample(distance).y + .05f)
                fallSpeed = Mathf.Sqrt(2f * FallGravity * Mathf.Max(.01f, course.Sample(distance).y + 3.015f - position.y));
            glideHeight = lift = 0;
            if (course.Tour && course.Tour.number == 8 && distance > SkyTideCourse.Lip)
            {
                var side = Vector3.Cross(Vector3.up, course.Forward(distance)).normalized;
                float x = Vector3.Dot(position - course.Sample(distance), side);
                glideHeight = Mathf.Max(0, position.y - course.SurfaceHeight(distance,x) - .015f);
                if (glideHeight < .05f) glideHeight = 0;
                lift = Mathf.Clamp(5.2f - 3.55f*(distance-SkyTideCourse.Lip)/Mathf.Max(speed,8),-6,5.2f);
            }
            waterDepth = course.Tour && course.Tour.number == 4 ? SkyTideCourse.Depth(distance) : 0;
            transform.position = position; heading = headingDegrees; Speed = speed; Distance = distance;
            segment = Mathf.FloorToInt(Mathf.Repeat(distance, course.Length) / course.Length * course.Count) % course.Count;
            CompletedLaps = laps; LapStarted = lapStarted; NextCheckpoint = Mathf.Max(1, nextCheckpoint);
            Drifting = false; driftCharge = 0f; spinRemaining = 0f; bumpVelocity = Vector3.zero; startArmed = false;
            transform.rotation = Quaternion.Euler(0, heading, 0);
        }

        // ------------------------------------------------------------------ visuals
        void ApplyVisuals(float steer, float dt)
        {
            roll += (Stalled ? 30f : Speed) * dt / .247f * Mathf.Rad2Deg;
            steeringVisual = Mathf.MoveTowards(steeringVisual, steer * 25f, 125f * dt);
            SteerInput = steer;
            DrawTravel(steer,dt);
            visualTick?.Invoke(Stalled ? 6f : Speed, steer, dt);
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = wheelRest[i] * Quaternion.AngleAxis(roll, Vector3.right);
            for (int i = 0; i < frontSteering.Length; i++) frontSteering[i].localRotation = steeringRest[i] * Quaternion.AngleAxis(steeringVisual, Vector3.forward);
            if (steeringWheel) steeringWheel.localRotation = helmRest * Quaternion.AngleAxis(-steeringVisual * 2.1f, Vector3.forward);
            slide = Mathf.MoveTowards(slide, Drifting ? driftDir * 24f : 0f, (Drifting ? 140f : 90f) * dt);
            hop = Mathf.Max(0f, hop - dt);
            wobbleTime += dt;
            float shake = wobble * Mathf.Exp(-wobbleTime * 6f) * Mathf.Sin(wobbleTime * 38f);
            if (body)
            {
                float bank = trick ? Mathf.Sin(Mathf.Min(1f,trickTime/.56f)*Mathf.PI)*28 : 0;
                body.localRotation = Quaternion.Euler(0, slide + spinAngle + shake, bank) * bodyRest;
                body.localPosition = bodyRestPos + Vector3.up * (Mathf.Sin(hop / .2f * Mathf.PI) * .22f + (Rocket ? .04f * Mathf.Sin(SimTime * 60f) : 0f));
            }
            if (bubble)
            {
                bool on = shieldRemaining > 0f;
                if (bubble.gameObject.activeSelf != on) bubble.gameObject.SetActive(on);
                if (on) bubble.localScale = Vector3.one * (1f + .04f * Mathf.Sin(SimTime * 7f)) * (shieldRemaining < 1.5f && Mathf.Repeat(SimTime, .25f) < .12f ? .92f : 1f);
            }
            Props();
            EmitEffects(dt);
        }

        // Rocket candy strapped behind the kart and a rain cloud above it, built on first use from the item material.
        void Props()
        {
            var material = items ? items.material : null;
            if (Rocket && !rocketProp && material) rocketProp = MakeProp("Rocket candy", KartProps.Rocket(), material, new Vector3(0, .5f, -1.25f));
            if (Clouded && !cloudProp && material) cloudProp = MakeProp("Rain cloud", KartProps.Cloud(), material, new Vector3(0, 2.7f, 0));
            if (rocketProp && rocketProp.gameObject.activeSelf != Rocket) rocketProp.gameObject.SetActive(Rocket);
            if (cloudProp)
            {
                if (cloudProp.gameObject.activeSelf != Clouded) cloudProp.gameObject.SetActive(Clouded);
                if (Clouded) cloudProp.localPosition = new Vector3(0, 2.7f + .1f * Mathf.Sin(SimTime * 3f), 0);
            }
        }

        Transform MakeProp(string name, Mesh mesh, Material material, Vector3 local)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false); go.transform.localPosition = local;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        float sparkDebt, puffDebt, rainDebt, windDebt;

        void EmitEffects(float dt)
        {
            if (!Course03Fx.material || dt <= 0f) return;
            int tier = DriftTier;
            sparkDebt += (Drifting ? (tier > 0 ? 90f : 30f) : 0f) * dt;
            while (sparkDebt >= 1f)
            {
                sparkDebt -= 1f;
                float side = Random.value < .5f ? -1f : 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f)),
                    -transform.forward * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + transform.right * side * Random.Range(.2f, 1.2f),
                    TierColor[tier], tier > 0 ? .34f + .06f * tier : .16f, tier > 0 ? .3f : .2f);
            }
            puffDebt += (Rocket ? 55f : Boosting ? 40f : Stalled ? 30f : 0f) * dt;
            while (puffDebt >= 1f)
            {
                puffDebt -= 1f;
                float side = Random.value < .5f ? -1f : 1f;
                if (Rocket)
                    Course03Fx.Emit(transform.TransformPoint(new Vector3(Random.Range(-.1f, .1f), .5f, -1.85f)), stepVelocity * .65f - transform.forward * Random.Range(2f, 4f) + Random.insideUnitSphere * .6f,
                        Random.value < .5f ? RocketColor : new Color(1f, .7f, .3f), Random.Range(.28f, .42f), .24f, -1f);   // short flame
                else if (Stalled)
                    Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .15f, -.9f)), Vector3.up * Random.Range(.5f, 1.4f) - transform.forward * .8f,
                        new Color(.85f, .85f, .88f), Random.Range(.4f, .65f), .55f, -.6f);
                else
                    Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f)), -transform.forward * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + transform.right * side * Random.Range(.2f, 1.2f),
                        new Color(1f, .78f, .35f), .5f, .32f);
            }
            rainDebt += (Clouded ? 40f : 0f) * dt;
            while (rainDebt >= 1f)
            {
                rainDebt -= 1f;
                Course03Fx.Emit(transform.position + new Vector3(Random.Range(-.8f, .8f), 2.45f, Random.Range(-.6f, .6f)), stepVelocity + Vector3.down * 5f, new Color(.55f, .7f, 1f), .14f, .4f, 4f);
            }
            windDebt += (Drafting ? 25f : 0f) * dt;
            while (windDebt >= 1f)
            {
                windDebt -= 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(Random.Range(-1f, 1f), Random.Range(.3f, 1.3f), 2.2f)), -transform.forward * Random.Range(14f, 20f) + transform.forward * Speed,
                    new Color(.8f, .9f, 1f, .6f), .12f, .25f, 0f);
            }
        }

        private void UpdateLap(float previous, float current, float dt)
        {
            if (LapStarted) Timer += dt;
            if (previous > .85f * course.Length && current < .15f * course.Length)
            {
                if (NextCheckpoint == CheckpointCount && LapStarted) { passedGates = 0; LastLap = Timer; CompletedLaps++; BestLap = BestLap <= 0f ? LastLap : Mathf.Min(BestLap, LastLap); }
                Timer = 0f; LapStarted = true; NextCheckpoint = 1;
                return;
            }
            if (!LapStarted || NextCheckpoint >= CheckpointCount || current < previous) return;
            float marker = NextCheckpoint * course.Length / CheckpointCount;
            if (previous < marker && current >= marker) NextCheckpoint++;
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

        protected void LateUpdate()
        {
            float dt = Time.deltaTime;
            trauma = Mathf.Max(0f, trauma - 1.5f * dt);
            fovKick = Mathf.MoveTowards(fovKick, 0f, 12f * dt);
            UpdateCamera(1f - Mathf.Exp(-8f * dt));
        }

        float trauma, fovKick;
        Vector3 cameraBase; bool cameraBaseSet;
        void AddTrauma(float amount) { if (chaseCamera) trauma = Mathf.Min(1f, trauma + amount); }

        bool wasLookingBack;
        float bendLook, crestLook, horizonRoll;
        public void UpdateCamera(float blend)
        {
            if (!chaseCamera) return;
            if (!cameraBaseSet) { cameraBase = chaseCamera.transform.position; cameraBaseSet = true; }
            // In play the yaw comes from `heading`; editor previews (Course03Author, MeadowAudit) never ran Awake, so use the transform.
            Vector3 front = Application.isPlaying ? Quaternion.Euler(0, heading, 0) * Vector3.forward : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, front);
            Vector3 target, look;
            if (LookingBack)
            {
                // Locked to the kart while held: no lag, so the view does not drift as the kart moves or turns.
                target = transform.position + front * 3.6f + Vector3.up * 2.0f;
                look = transform.position - front * 9f + Vector3.up * .9f;
                blend = 1f;
            }
            else
            {
                target = transform.position - front * 4.8f + Vector3.up * 2.45f - side * slide * .035f;
                look = transform.position + Vector3.up * .92f + front * 3.7f;
                if (course.Tour)
                {
                    // Aim slightly into a fast bend. Ease across sharp lips so the view
                    // stays on the next road panel without pitching at a vertical face.
                    float speed = Mathf.InverseLerp(7, 22, Speed);
                    var ahead = course.Forward(Distance + 8f);
                    float curve = Vector3.Dot(side, ahead) * speed;
                    float grade = Mathf.Clamp(ahead.y, -.21f, .18f) * speed;
                    float response = blend * .65f;
                    bendLook = Mathf.Lerp(bendLook, Mathf.Clamp(curve, -.48f, .48f), response);
                    crestLook = Mathf.Lerp(crestLook, grade, response);
                    horizonRoll = Mathf.Lerp(horizonRoll, Mathf.Clamp(course.Bank(Distance) * 12f - curve * 2.1f, -2.4f, 2.4f) * speed, response);
                    look += side * bendLook * 1.64f + Vector3.up * crestLook * 2.42f;
                }
            }
            if (course.Tour && course.Tour.number == 4)
            {
                if (!diveLens) diveLens = chaseCamera.GetComponent<TourLens>();
                if (diveLens) diveLens.immersion = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,3.2f,waterDepth));
            }
            if (gear!=null && !LookingBack)
            {
                target += (-front*.5f + Vector3.up*1.78f)*gear.Open;
                look += Vector3.up*.28f*gear.Open;
            }
            if (LookingBack != wasLookingBack) blend = 1f;    // cut, like a mirror glance
            wasLookingBack = LookingBack;
            if (FloorBelow(target, out float floor)) target.y = Mathf.Max(target.y, floor + 1.1f);
            Vector3 next = Vector3.Lerp(cameraBase, target, blend);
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
            cameraBase = next;
            Vector3 shake = Vector3.zero;
            if (trauma > 0f)
            {
                float t = Time.time * 22f, k = trauma * trauma * .4f;
                shake = (side * (Mathf.PerlinNoise(t, 1.3f) - .5f) + Vector3.up * (Mathf.PerlinNoise(4.7f, t) - .5f)) * 2f * k;
            }
            chaseCamera.transform.position = next + shake;
            chaseCamera.transform.LookAt(look + shake * .5f);
            if (course.Tour && !LookingBack) chaseCamera.transform.Rotate(0, 0, horizonRoll, Space.Self);
            float cruise = course.Tour ? Mathf.Lerp(61f, 67f, Mathf.InverseLerp(8f, 25f, Speed)) : 64f;
            float fov = (Rocket ? 76f : Boosting ? 72f : cruise) + fovKick;
            chaseCamera.fieldOfView = Mathf.Lerp(chaseCamera.fieldOfView, fov, blend);
        }

        // ------------------------------------------------------------------ HUD
        GUIStyle big, small, center, title, banner, flashStyle;
        public bool showHelp = true;
        string flashText; Color flashColor, hitColor; float flashUntil, flashLength = 1.2f, hitUntil;

        // A big message in the middle of this kart's view for a moment ("스타트 대시!", "물풍선!").
        public void Flash(string text, Color color) => Flash(text, color, 1.2f);
        public void Flash(string text, Color color, float seconds) { flashText = text; flashColor = color; flashLength = seconds; flashUntil = Time.time + seconds; }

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
                flashStyle = new GUIStyle(banner) { fontSize = 40 };
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1) showHelp = !showHelp;
            GUI.depth = 2;
            // The HUD lives inside this kart's camera viewport, so split screen gives every slot its own.
            Rect view = chaseCamera ? chaseCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            GUI.BeginGroup(new Rect(view.x, Screen.height - view.yMax, view.width, view.height));
            float W = view.width, H = view.height;
            var prev = GUI.color;

            // Hit tint over the whole view.
            if (Time.time < hitUntil)
            {
                GUI.color = new Color(hitColor.r, hitColor.g, hitColor.b, .32f * (hitUntil - Time.time) / .35f);
                GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
                GUI.color = prev;
            }
            if (!string.IsNullOrEmpty(slotLabel))
            {
                var tag = KartUnity.Game.KartRoster.SlotColors[(slot - 1 + 4) % 4];
                GUI.color = tag; GUI.DrawTexture(new Rect(0, 0, W, 4), Texture2D.whiteTexture); GUI.color = prev;
                GUI.Label(new Rect(W - 120, H - 44, 108, 40), slotLabel, banner);
            }
            GUI.Box(new Rect(18, 18, 250, 96), "");
            GUI.Label(new Rect(30, 22, 230, 30), $"{Mathf.RoundToInt(Mathf.Abs(Speed) * 3.6f)} km/h", big);
            GUI.Label(new Rect(30, 52, 230, 20), $"랩 {Timer:0.00}초" + (CompletedLaps > 0 ? $"   지난 랩 {LastLap:0.00}초" : ""), small);
            GUI.Label(new Rect(30, 72, 230, 20), LapStarted ? $"체크포인트 {NextCheckpoint - 1} / {CheckpointCount - 1}   완주 {CompletedLaps}바퀴" : "출발선을 지나세요", small);
            GUI.Label(new Rect(30, 92, 230, 20), StatusLine(), small);

            // Slipstream gauge under the speed box.
            if (slipCharge > .02f || Drafting)
            {
                GUI.color = new Color(1, 1, 1, .8f); GUI.DrawTexture(new Rect(18, 118, 250, 8), Texture2D.whiteTexture);
                GUI.color = new Color(.45f, .8f, 1f); GUI.DrawTexture(new Rect(19, 119, 248 * Mathf.Clamp01(slipCharge / SlipNeed), 6), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // Minimap on the left: under the speed box (the standings board takes the top right); in split screen at the
            // bottom left, clear of the race banner in the middle of a narrow view.
            float map = Mathf.Clamp(H * .26f, 100f, 200f);
            Course03Minimap.Draw(new Rect(18, compactHud ? H - map - 36f : 134f, map, map), course, this, items ? items.BalloonPositions : null);

            // Item box, top centre.
            float bx = compactHud ? W - 128f : W / 2f - 55f;   // split screen: item box top right, clear of the speed box
            GUI.Box(new Rect(bx, 16, 110, 74), "");
            GUI.Label(new Rect(bx, 18, 110, 18), "아이템", title);
            int shown = Rolling ? 1 + (int)(Time.unscaledTime * 12f) % (ItemNames.Length - 1) : (int)CurrentItem;
            string name = !Rolling && CurrentItem == Course03Item.TripleDash ? $"대시 ×{dashCharges}" : ItemNames[shown];
            GUI.color = Rolling ? new Color(1, 1, 1, .7f) : ItemColors[shown];
            GUI.Label(new Rect(bx, 38, 110, 30), name, center);
            GUI.color = prev;
            if (ShieldTime > 0f) GUI.Label(new Rect(bx, 66, 110, 20), $"버블 {ShieldTime:0.0}초", title);
            else if (Rocket) GUI.Label(new Rect(bx, 66, 110, 20), $"로켓 {rocketRemaining:0.0}초", title);

            if (!string.IsNullOrEmpty(raceBanner)) GUI.Label(new Rect(W / 2f - 260, compactHud ? 120 : 96, 520, 48), raceBanner, banner);

            // Flash message in the middle of the view.
            if (flashText != null && Time.time < flashUntil)
            {
                float left = (flashUntil - Time.time) / flashLength;
                float pop = 1f + .25f * Mathf.Clamp01((left - .85f) / .15f);
                var c = flashColor; c.a = Mathf.Clamp01(left * 2.5f);
                flashStyle.fontSize = Mathf.RoundToInt((compactHud ? 28 : 40) * pop);
                float fy = compactHud ? Mathf.Max(H * .3f, 176f) : H * .3f;   // split screen: below the race banner
                GUI.color = new Color(0, 0, 0, c.a * .55f);
                GUI.Label(new Rect(W / 2f - 300 + 2, fy + 3, 600, 64), flashText, flashStyle);
                GUI.color = c;
                GUI.Label(new Rect(W / 2f - 300, fy, 600, 64), flashText, flashStyle);
                GUI.color = prev;
            }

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

        string StatusLine() =>
            Stalled ? "헛바퀴!" :
            Spinning ? "빙글빙글!" :
            Rocket ? $"로켓 질주  {rocketRemaining:0.0}초" :
            Clouded ? "먹구름 · 감속" :
            Slowed ? "바위 감속" :
            Gliding ? (trick ? "활공 · 착지 가속 준비!" : "활공 중") :
            Submerged ? "잠수 추진기 작동 중" :
            Airborne ? (trick ? "점프 액션!" : "드리프트 키 · 점프 액션") :
            Boosting ? "부스트" :
            Drifting ? "드리프트  " + new string('★', DriftTier + 1) :
            LookingBack ? "뒤 보는 중" :
            Drafting ? "슬립스트림" : "";
    }
}
