using System.Collections.Generic;
using UnityEngine;
using KartUnity.Audio;
using Ui=KartUnity.Game.GameUi;

namespace KartUnity.Courses
{
    // Kart for every course, with arcade racing controls:
    //  - drift: hold drift while steering at speed; the kart slides into the turn and charges sparks
    //    (blue, orange, pink). Releasing gives a mini-boost that grows with the spark tier. Grass does not cancel it.
    //  - items: drive through a star-candy pod to roll an item (odds depend on race position); the item button uses it.
    //    Dash, Bubble (shield), Honey (puddle behind), Balloon (homing water balloon), Rocket (4 s ram), Cloud (slows
    //    every kart ahead), TripleDash and the ricocheting Sasumata.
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
        // -1 follows the default player number, 0 means keyboard only.
        [System.NonSerialized] public int localPhone = -1;
        int PhoneSlot => localPhone < 0 ? slot : localPhone;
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
        [System.NonSerialized] public int assistSeat = -1;
        [System.NonSerialized] public int lesson = -1;
        [System.NonSerialized] public bool timeTrial;
        public bool AssistEnabled => humanInput && !steerAssist && KartUnity.Game.GameSession.AssistFor(assistSeat);
        public KeyScheme keys = KeyScheme.All;               // split screen: which keys this slot listens to
        public bool compactHud;                              // split screen: no help box or QR in the slot's view
        [System.NonSerialized] public string slotLabel;      // split screen: "P2" tag in the slot's view
        [System.NonSerialized] public bool steerAssist;      // tests only: autopilot steers, the phone gives throttle and buttons
        public bool showHud = true;
        [System.NonSerialized] public bool helpKeyOwner = true;   // global F1/pad-L3 help keys toggle only the primary local kart (OnlineRace clears this on every other kart; per-slot phone/button toggles are unaffected)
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
        public bool BehindStart => behindStart;
        public int NextCheckpoint { get; private set; }
        public float Timer { get; private set; }
        public float OffRoadTime { get; private set; }
        public int BoostCount { get; private set; }          // boost pads taken
        public int MiniBoostCount { get; private set; }      // drift releases that paid out
        public int ItemsUsed { get; private set; }
        public int HoneyHits { get; private set; }
        public int ShieldBlocks { get; private set; }
        public int PodRolls { get; private set; }            // item rolls started by driving through a pod
        public int Bumps { get; private set; }               // kart-to-kart contacts that bounced
        public int BalloonHits { get; private set; }
        public int SasumataHits { get; private set; }
        public int CloudHits { get; private set; }
        public int RocketRams { get; private set; }          // karts spun by this kart's rocket
        public int StartBoosts { get; private set; }
        public int StartStalls { get; private set; }
        public int SlipBoosts { get; private set; }
        public bool Boosting => boostRemaining > 0f;
        public bool Drifting { get; private set; }
        public int DriftTier => !Drifting ? 0 : driftCharge >= 2.6f && !AssistEnabled ? 3 : driftCharge >= 1.6f ? 2 : driftCharge >= .8f ? 1 : 0;
        public float DriftCharge => AssistEnabled ? Mathf.Min(1.6f, driftCharge) : driftCharge;
        public int LastMiniTier { get; private set; }
        void ChargeDrift(float amount)
        {
            driftCharge += amount;
            if (AssistEnabled) driftCharge = Mathf.Min(1.6f, driftCharge);
        }
        public int DriftDirection => driftDir;
        public bool LookingBack { get; private set; }
        public bool Spinning => spinRemaining > 0f;
        public bool Stalled => stallRemaining > 0f;
        public float ShieldTime => shieldRemaining;
        public bool Rocket => rocketRemaining > 0f;
        public float RocketTime => rocketRemaining;
        public float BoostCap => boostCap;
        public float SpinTime => spinRemaining;
        public float CloudTime => cloudRemaining;
        public float StallTime => stallRemaining;
        public bool Clouded => cloudRemaining > 0f;
        public bool HitInvulnerable => SimTime < hitInvulnUntil;
        public float HitInvulnTime => Mathf.Max(0f, hitInvulnUntil - SimTime);
        public float RamGuardTime => Mathf.Max(0f, ramGuardUntil - SimTime);
        public bool Drafting { get; private set; }
        public float SlipCharge => slipCharge;
        public int DashCharges => dashCharges;
        public Course03Item CurrentItem { get; private set; }
        public Course03Item ReserveItem { get; private set; }
        public bool Rolling => rollRemaining > 0f;
        public bool ReserveRolling => reserveRollRemaining > 0f;
        public Course03Item PendingItem => pendingItem;                 // granted item still rolling into Slot 1
        public Course03Item PendingReserveItem => pendingReserveItem;   // granted item still rolling into Slot 2
        public float RollRemainingTime => rollRemaining;
        public float ReserveRollRemainingTime => reserveRollRemaining;
        public bool AnyRolling => Rolling || ReserveRolling;
        public bool PhoneDriving { get; private set; }
        public float SimTime { get; private set; }
        public float SlideAngle => slide;
        public float SteerInput { get; private set; }
        public float SteeringLoss { get; private set; }
        public float BestLap { get; private set; }
        [System.NonSerialized] public int racePosition, raceTotal, raceLaps = 3;

        // IKartBody: how other karts, balloons and the minimap see this one.
        int IKartBody.RaceSlot => raceSlot;
        public Vector3 Position => transform.position;
        public Vector3 Velocity => stepVelocity;
        float IKartBody.Weight => weight;
        public float Progress => !course ? 0f : LapStarted ? CompletedLaps * course.Length + Distance - (behindStart ? course.Length : 0f) : Distance - course.Length;
        public float LeaderGapPercent
        {
            get
            {
                if (!course || course.Length <= 0f) return 0f;
                float leader = Progress;
                foreach (var k in KartField.All) if (k != null && k.Progress > leader) leader = k.Progress;
                return Mathf.Max(0f, (leader - Progress) / course.Length * 100f);
            }
        }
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
        public bool CanTakeItem => !Rescuing && ((CurrentItem == Course03Item.None && !Rolling) || (ReserveItem == Course03Item.None && !ReserveRolling));
        public int ItemsGranted { get; private set; }
        Course03Item pendingItem, pendingReserveItem;
        Course03Item lastGrantedItem = Course03Item.None;
        const float RollDuration = 1.15f;
        float reserveRollRemaining;
        float pickupPopTime = -99f, usePopTime = -99f, slot1LockTime = -99f, slot2LockTime = -99f, slotPromoteTime = -99f;
        float slot1PickupTime = -99f, slot2PickupTime = -99f, rankPopTime = -99f, lapBannerTime = -99f;
        float diegeticLockTime = -99f, wrongWaySeconds, wrongWayGrace;
        Course03Item diegeticItem;
        public bool WrongWay => wrongWaySeconds > 0.9f && !frozen && !Spinning;
        int prevHudRank = -1, prevHudLap = 0, prevEmitDriftTier;
        string lapBannerText;
        Color lapBannerColor = Color.white;
        Color slot1LockColor = Color.white, slot2LockColor = Color.white;
        Vector3 bodyRestScale = Vector3.one;
        float rouletteSparkDebt, dustDebt;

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
        public const float MinDriftTurn = 15f, MaxDriftTurn = 95f;
        const float FullTurnLoss = .12f, DriftCapFactor = .99f;
        static readonly float[] MiniBoostSeconds = { 0f, .45f, 1.25f, 2.3f };
        static readonly float[] MiniBoostKick = { 0f, 2f, 4f, 6f };
        static readonly Color[] TierColor = { new Color(1f, 1f, 1f), new Color(.45f, .75f, 1f), new Color(1f, .62f, .25f), new Color(1f, .45f, .85f) };
        static readonly string[] ItemNamesKo = { "-", "대시", "버블", "꿀", "물풍선", "로켓 사탕", "먹구름", "트리플 대시", "사스마타" };
        static readonly string[] ItemNamesJa = { "-", "ダッシュ", "バブル", "ハチミツ", "水風船", "ロケットキャンディ", "雨雲", "トリプルダッシュ", "さすまた" };
        public static string[] ItemNames => KartUnity.Game.GameLoc.IsJa ? ItemNamesJa : ItemNamesKo;
        static readonly Color[] ItemColors = { Color.white, new Color(1f, .8f, .45f), new Color(.65f, .9f, 1f), new Color(1f, .85f, .4f), new Color(.55f, .8f, 1f), new Color(1f, .55f, .75f), new Color(.72f, .74f, .84f), new Color(1f, .72f, .35f), new Color(1f, .63f, .79f) };
        static readonly Color HoneyColor = new Color(1f, .8f, .3f), BalloonColor = new Color(.5f, .78f, 1f), RocketColor = new Color(1f, .5f, .72f), CloudColor = new Color(.55f, .6f, .72f), StarColor = new Color(1f, .93f, .55f);

        int segment;
        float heading, roll, steeringVisual, boostRemaining, boostCap = 30f;
        float driftCharge, slide, hop, spinRemaining, spinAngle, shieldRemaining, rollRemaining;
        float rocketRemaining, cloudRemaining, stallRemaining, slipCharge, slipCooldown, wobble, wobbleTime, ramGuardUntil, hitInvulnUntil;
        int driftDir, lastPad = -1, dashCharges;
        bool driftWasHeld, itemWasHeld;
        Vector3 bumpVelocity, stepVelocity;
        readonly Dictionary<IKartBody, float> contactUntil = new Dictionary<IKartBody, float>();
        bool startArmed, startGas; float startGasSince;
        bool behindStart;   // reversed across the start line: station wrapped to the lap end, Progress stays behind it
        Quaternion[] wheelRest, steeringRest;
        Quaternion helmRest, bodyRest;
        Vector3 bodyRestPos;
        System.Random dice = new System.Random(System.Guid.NewGuid().GetHashCode());
        float stateSent;
        Transform rocketProp, cloudProp;

        protected void Awake()
        {
            BindFeedback();
            if (body && course && course.FallsEnabled && CourseDrop.For(course.CourseId).Length > 0)
                rescueView = new RescueView(body,driverIndex);
            wheelRest = Capture(wheels);
            steeringRest = Capture(frontSteering);
            helmRest = steeringWheel ? steeringWheel.localRotation : Quaternion.identity;
            if (body) { bodyRest = body.localRotation; bodyRestPos = body.localPosition; bodyRestScale = body.localScale; }
            if (!phone) phone = FindFirstObjectByType<Course03PhonePad>();
            if (sparkMaterial && !Course03Fx.material) Course03Fx.material = sparkMaterial;
            if (humanInput && !GetComponent<KartDriveAudio>())
                KartDriveAudio.Attach(this, driverIndex, 0, true);
            ResetRun();
        }

        void OnEnable() { if (!KartField.All.Contains(this)) KartField.All.Add(this); }
        void OnDisable()
        {
            StopRumble();
            accents.Hide();
            rescueView?.Clear();
            KartField.All.Remove(this);
        }

        private static Quaternion[] Capture(Transform[] nodes)
        {
            var result = new Quaternion[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) result[i] = nodes[i].localRotation;
            return result;
        }

        public void ResetRun()
        {
            ResetRescue();
            Falls = 0;
            ResetHandling();
            ClearCourseEffects();
            BeginCircuit();
            RouteRewards=TargetsReached=Shortcuts=0;
            GlideTime = DiveTime = OffRoadTime = 0;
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
            LastMiniTier = 0;
            Bumps = BalloonHits = SasumataHits = CloudHits = RocketRams = StartBoosts = StartStalls = SlipBoosts = 0;
            boostRemaining = driftCharge = slide = hop = spinRemaining = spinAngle = shieldRemaining = rollRemaining = 0f;
            rocketRemaining = cloudRemaining = stallRemaining = slipCharge = slipCooldown = wobble = trauma = fovKick = ramGuardUntil = hitInvulnUntil = 0f;
            bumpVelocity = stepVelocity = Vector3.zero; contactUntil.Clear(); ramUntil.Clear(); Drafting = false;
            startArmed = startGas = false;
            Drifting = false; driftWasHeld = itemWasHeld = false; lastPad = -1;
            CurrentItem = Course03Item.None; ReserveItem = Course03Item.None;
            pendingItem = Course03Item.None; pendingReserveItem = Course03Item.None;
            rollRemaining = reserveRollRemaining = 0f; dashCharges = 0; dice = new System.Random(System.Guid.NewGuid().GetHashCode());
            pickupPopTime = usePopTime = slot1LockTime = slot2LockTime = slotPromoteTime = -99f;
            slot1PickupTime = slot2PickupTime = rankPopTime = lapBannerTime = diegeticLockTime = -99f;
            diegeticItem = Course03Item.None; wrongWaySeconds = wrongWayGrace = 0f;
            prevHudRank = -1; prevHudLap = 0; prevEmitDriftTier = 0; lapBannerText = null; rouletteSparkDebt = dustDebt = 0f;
            if (body) body.localScale = bodyRestScale;
            LapStarted = false;
            behindStart = false;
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
            bool driftEdge = false, itemEdge = false;
            KartSlotInput fromPhone = default;
            // Count phone item taps before ReadDrivingFrame snapshots (and zeroes) them:
            // the frame API collapses several taps into one edge, so the first tap rides
            // input.item below and the rest join the phoneItemPresses buffer (W14-2).
            int phoneTaps = humanInput && PhoneSlot > 0 && phone ? phone.ConsumeItemPresses(PhoneSlot) : 0;
            PhoneDriving = humanInput && PhoneSlot > 0 && phone && phone.ReadDrivingFrame(PhoneSlot, out fromPhone, out driftEdge, out itemEdge);
            if (PhoneDriving)
            {
                input = KartSlotInput.Merge(input, fromPhone);
                input.drift |= driftEdge;
                input.item |= itemEdge || phoneTaps > 0;
                // Release and press can both arrive between render frames.
                if (itemEdge || phoneTaps > 0) itemWasHeld = false;
                if (driftEdge) driftWasHeld = false;
                if (phoneTaps > 1) phoneItemPresses += phoneTaps - 1;   // extra taps in the same frame ride the buffer (W14-2); the first rides input.item above
                // A shake (strong enough) or a swipe up on the phone is a trick input; taken even while frozen so it
                // cannot fire later.
                if (phone.TakeTrickGesture(PhoneSlot, shakeThreshold, out var flick) && !frozen) TriggerJumpTrick(flick);
            }
            if (humanInput && helpKeyOwner && Input.GetKeyDown(KeyCode.JoystickButton10)) ToggleManualHelp();   // pad L3 opens the help sheet, like F1 — pad Back stays the respawn key, so the two must not share a button; primary local kart only (W18-2)
            if (steerAssist && humanInput && autopilot != null) { input.steer = autopilot(this).steer; input.digitalSteer = false; }
            if (input.reset && (items == null || items.net == null)) { ResetRun(); return; }   // no teleporting back online
            SelectDevice(input);
            if (lesson <= 0) WatchStart(input);
            if (frozen) { input.throttle = 0f; input.drift = false; input.item = false; }
            float remaining = Mathf.Min(Time.deltaTime, .15f);
            while (remaining > .00001f)
            {
                float dt = Mathf.Min(remaining, 1f / 60f);
                Drive(input, dt);
                remaining -= dt;
            }
            if (humanInput && PhoneSlot > 0 && phone && Time.unscaledTime - stateSent > .2f)
            {
                stateSent = Time.unscaledTime;
                string mainState = Rolling ? "rolling" : PhoneItem(CurrentItem);
                string resState = ReserveRolling ? "rolling" : PhoneItem(ReserveItem);
                phone.SetState(PhoneSlot, mainState, CurrentItem != Course03Item.None && !Rolling, DriftTier, Boosting, resState, dashCharges);
            }
        }

        string PhoneItem(Course03Item item) => item == Course03Item.None ? "" :
            item == Course03Item.Sasumata && driverIndex == 2 ? "staff" : item.ToString().ToLowerInvariant();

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
                Cue(KartCue.Stall);
                Flash(KartUnity.Game.GameLoc.T("헛바퀴!", "空転！"), new Color(.75f, .78f, .85f));
                if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.startStall, 0.9f, 1f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "hit", 1, 0.6f); }
            }
        }

        void StartDash()
        {
            Boost(1.3f, 6f, 9f);
            Cue(KartCue.Launch);
            StartBoosts++; fovKick = Mathf.Max(fovKick, 7f); AddTrauma(.18f);
            Flash(KartUnity.Game.GameLoc.T("스타트 대시!", "スタートダッシュ！"), new Color(1f, .82f, .3f));
            if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.95f, 1.06f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "start", 1, 0.5f); }
        }

        // ------------------------------------------------------------------ driving
        // Kept for the course01/02 style tests: throttle and steer only.
        public void Drive(float throttle, float steer, float dt) => Drive(new KartSlotInput { throttle = throttle, steer = steer }, dt);

        public void Drive(KartSlotInput input, float dt)
        {
            SimTime += dt;
            if (items && !items.externalClock) items.now = SimTime;
            if (Rescuing) { StepRescue(input, dt); return; }
            rescueGuard = Mathf.Max(0f, rescueGuard - dt);
            float itemNow = items ? items.now : SimTime;
            float previousDistance = Distance;
            bool wasFlying = Airborne, wasWet = Submerged, press = input.drift && !driftWasHeld;
            float throttle = Mathf.Clamp(input.throttle, -1f, 1f), steer = Mathf.Clamp(input.steer, -1f, 1f);
            LookingBack = input.lookback;
            if (stallRemaining > 0f) { stallRemaining = Mathf.Max(0f, stallRemaining - dt); throttle = 0f; }
            if (Slowed) steer *= .71f;
            if (Spinning) { throttle = 0f; steer = 0f; }

            // Item button: AdvanceItem uses the press now, or stops Slot 1's roulette at once and uses the locked item.
            // A phone tap joins the same press edge and buffer as keyboard/gamepad.
            bool itemPressed = (input.item && !itemWasHeld) || phoneItemPresses > 0;
            if (phoneItemPresses > 0) phoneItemPresses--;
            AdvanceItem(itemPressed, dt);
            itemWasHeld = input.item;
            if (reserveRollRemaining > 0f && (reserveRollRemaining -= dt) <= 0f)
            {
                ReserveItem = pendingReserveItem != Course03Item.None ? pendingReserveItem : OfflineRoll();
                pendingReserveItem = Course03Item.None;
                OnSlotLocked(2, ReserveItem);
            }
            // If Slot 1 somehow cleared while Slot 2 is occupied/rolling, promote immediately.
            if (CurrentItem == Course03Item.None && !Rolling && (ReserveItem != Course03Item.None || ReserveRolling))
                PromoteReserveSlot();
            shieldRemaining = Mathf.Max(0f, shieldRemaining - dt);
            rocketRemaining = Mathf.Max(0f, rocketRemaining - dt);
            cloudRemaining = Mathf.Max(0f, cloudRemaining - dt);

            // Drift: a press hops; holding it while steering at speed starts the slide. Grass does not end it.
            if (!Airborne && !Spinning && input.drift && !driftWasHeld) { hop = .2f; Cue(KartCue.Hop); if (humanInput) KartAudio.PlaySfx(KartAudio.Clips?.kartHop, 0.68f, 1f, 0.06f); }
            driftWasHeld = input.drift;
            if (!Airborne && !Drifting && input.drift && Mathf.Abs(steer) > .35f && Speed > 8f && !Spinning)
            {
                Drifting = true; driftDir = steer > 0 ? 1 : -1; driftCharge = 0f;
            }
            if (Drifting && (!input.drift || Speed < 6f || Spinning || Airborne))
            {
                int tier = input.drift || Spinning || frozen || Airborne ? 0 : DriftTier;   // only a clean release pays out; a frozen (paused) forced release must not, and going airborne (jump/glide/ledge) ends the drift unpaid
                Drifting = false;
                if (tier > 0)
                {
                    Boost(MiniBoostSeconds[tier], 5f, MiniBoostKick[tier]); MiniBoostCount++; LastMiniTier = tier;
                    if (humanInput)
                    {
                        KartAudio.PlaySfx(KartAudio.Clips?.boostMini, 0.80f + tier * 0.05f, 0.94f + tier * 0.08f, 0.03f);
                        if (tier >= 2) KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f);
                    }
                }
                driftCharge = 0f;
            }

            float asphalt = course.HasFork ? course.HalfWidth(Distance)-.6f : 5.4f;
            var cut = course.Tour ? course.Tour.Cut : default;
            bool inCut = cut.Inside(Distance,Lateral);
            bool rough = inCut ? cut.Number==1 && cut.Divided(Distance) : Mathf.Abs(Lateral)>asphalt;
            if (rough && !Airborne && !frozen && LapStarted && CompletedLaps < raceLaps) OffRoadTime += dt;
            float cap = rough ? topSpeed * OffRoadFactor : topSpeed;
            boostRemaining = Mathf.Max(0f, boostRemaining - dt);
            if (Boosting) cap = Mathf.Max(cap, boostCap);
            // Use the same ramped input as steering so short digital taps stay gentle.
            float turn = KeyTurn(steer, input.digitalSteer, dt);
            if (AssistEnabled && !Drifting && !Airborne && !Spinning && !frozen && Speed > 3f)
                turn = AssistAtEdge(turn, asphalt, cut);
            SteeringLoss = !Drifting && !Airborne && !Boosting && !rough && Speed > 0f
                ? FullTurnLoss * Mathf.InverseLerp(.15f, 1f, Mathf.Abs(turn)) / Mathf.Max(.8f, steering) : 0f;
            cap *= Drifting ? DriftCapFactor : 1f - SteeringLoss;
            float power = acceleration;
            if (course.Tour) cap = AdjustForTerrain(cap, ref power, dt);
            if (Submerged)
            {
                bool current = course.Tour && course.Tour.number==2 && CourseChallenges.InCurrent(Distance,Lateral);
                cap *= current ? 1.12f : .90f;
                if (!Boosting) power *= current ? 1.28f : .75f;
            }
            if (Clouded && !Rocket) cap *= .65f;
            float travelSpeed = Accelerate(throttle, input.stopOnly, cap, power, dt);

            if (Drifting)
            {
                float into = steer * driftDir;   // -1 counter-steer .. +1 into the turn
                heading += driftDir * Mathf.Lerp(MinDriftTurn, MaxDriftTurn, (into + 1f) * .5f) * steering * (Submerged ? .85f : Gliding ? .88f : 1f) * dt;
                bool apex = course.Tour && course.Tour.number == 3 && TourStage.Apex(Distance,Lateral);
                int priorTier = DriftTier;
                ChargeDrift(dt * Mathf.Lerp(.7f, 1.3f, (into + 1f) * .5f) * driftGrip * (Submerged ? .8f : 1f) * (apex ? 1.5f : 1));
                if (DriftTier > priorTier)
                {
                    Cue(DriftTier == 3 ? KartCue.Spark3 : DriftTier == 2 ? KartCue.Spark2 : KartCue.Spark1);
                    if (!reactions?.Hover) KartImpactFx.Tyres(transform, TierColor[DriftTier], 4, stepVelocity);
                }
            }
            else heading += turn * Mathf.Sign(Speed) * Mathf.Min(Mathf.Abs(Speed) * 11f, 88f) * steering * (Submerged ? .85f : Gliding ? .88f : 1f) * dt;

            Vector3 direction = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            stepVelocity = direction * Speed + bumpVelocity;       // what other karts see this step (before bumps)
            Vector3 position = transform.position + (direction * travelSpeed + bumpVelocity) * dt;
            if (!frozen && !Protected) Collide(ref position, direction);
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
            if (course.HasFork && HillFork.Active(Distance))
            {
                lateral=HillFork.KeepSide(Distance,lateral,Lateral);
                if(rawOffset!=lateral)
                {
                    float into=Vector3.Dot(bumpVelocity,right)*Mathf.Sign(lateral);
                    if(into<0) bumpVelocity-=right*into*Mathf.Sign(lateral);
                    Speed=Mathf.MoveTowards(Speed,0,9f*dt);
                }
            }
            if (cut.Divided(Distance))
            {
                lateral = cut.Contain(Distance,lateral,previousDistance,Lateral);
                if (rawOffset != lateral)
                {
                    float normalSpeed = Vector3.Dot(bumpVelocity,right);
                    if (normalSpeed * (rawOffset-lateral)>0) bumpVelocity-=normalSpeed*right;
                    Speed=Mathf.MoveTowards(Speed,0,10f*dt);
                }
            }
            if (rawOffset != lateral) Rail(rawOffset - lateral, right);
            if (LeaveRoad(previousDistance, lateral, ref maxOffset, dt)) return;
            if (course.Tour) CheckCourse(previousDistance, itemNow, ref lateral);
            if (rawOffset != lateral) position = center + right * lateral;
            if (Mathf.Abs(lateral) > maxOffset)
            {
                Rail(lateral, right);
                lateral = Mathf.Clamp(lateral, -maxOffset, maxOffset);
                position = center + right * lateral;
                Speed = Mathf.MoveTowards(Speed, 0f, 16f * dt);
                // Wall drag can cancel all acceleration. At rest steering has zero yaw authority,
                // so guide a forward launch parallel to the rail until the wheels can turn again.
                if (Speed == 0f && throttle > 0f && !Spinning && !Stalled && !Airborne)
                {
                    float roadYaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                    if (Vector3.Dot(direction, tangent) < 0f) roadYaw += 180f;
                    heading = Mathf.MoveTowardsAngle(heading, roadYaw, 72f * dt);
                    direction = Quaternion.Euler(0, heading, 0) * Vector3.forward;
                }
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
                Challenge(previousDistance,itemNow,press,wasFlying);   // before Trick(): it reads `trick` on the landing step
            }
            Trick(wasFlying, press, steer);   // jump trick window (Course03Drive.Trick.cs)
            Vector3 normal = course.SurfaceNormal(Distance, lateral);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, normal), normal));

            Slipstream(position, direction, dt);

            int pad = Airborne ? -1 : course.BoostPadAt(Distance, lateral);
            if (pad >= 0 && pad != lastPad && Speed > 0f && Vector3.Dot(direction, tangent) > .45f)
            {
                Boost(1.1f, 7f, 7.5f);
                BoostCount++;
                fovKick = Mathf.Max(fovKick, 4.5f);
                if (Application.isPlaying && Course03Fx.material)
                    Course03Fx.Burst(position + Vector3.up * 0.35f, StarColor, 14, 5.2f, .40f, .40f, 1.6f, 4f);
                if (humanInput) { KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.90f, 1f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f); }
                else KartAudio.PlaySfxWorld(KartAudio.Clips?.boostPad, position, 0.55f);
                lastPad = pad;
            }
            else if (pad < 0) lastPad = -1;

            // Wrong-way detector (tracks sustained driving opposite to track tangent)
            bool facingWrong = !frozen && !Spinning && Speed > 1.8f && Vector3.Dot(direction, tangent) < -0.35f;
            wrongWaySeconds = facingWrong ? wrongWaySeconds + dt : Mathf.Max(0f, wrongWaySeconds - dt * 3f);
            if (Vector3.Dot(direction, tangent) > 0.35f && Speed > 1.8f) wrongWayGrace = 0f;
            else if (wrongWaySeconds > 0.9f || wrongWayGrace > 0f) wrongWayGrace += dt;
            if (wrongWayGrace >= 5f)
            {
                heading = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                Speed = 0f; wrongWayGrace = 0f; wrongWaySeconds = 0f;
                Drifting = false; driftCharge = 0f;
                transform.SetPositionAndRotation(transform.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(Quaternion.Euler(0, heading, 0) * Vector3.forward, normal), normal));
            }

            if (items && !timeTrial && !Airborne)
            {
                if (items.net != null) { if (CanTakeItem) foreach (int podIndex in items.Touch(Distance, Lateral, itemNow)) items.net.ClaimPod(this, podIndex); }
                else if (CanTakeItem)
                {
                    // Offline grants per pod contacted, like the online per-pod ClaimPod path:
                    // Collect hides every touched pod, so hide at most one per free slot —
                    // a pod with no slot to roll into must stay visible, never vanish itemless.
                    int freeSlots = (CurrentItem == Course03Item.None && !Rolling ? 1 : 0) + (ReserveItem == Course03Item.None && !ReserveRolling ? 1 : 0);
                    int touched = items.Collect(Distance, Lateral, itemNow, freeSlots);
                    for (int i = 0; i < touched; i++) StartItemRoll(Course03Item.None);
                }
                int puddle = Protected ? -1 : items.HitHoneyId(Distance, Lateral, itemNow);
                if (puddle >= 0)
                {
                    bool landed = TakeHit(Course03Hit.Honey);
                    items.net?.ReportHoneyHit(this, puddle, !landed);
                }
            }   // close if (items && !Airborne): pods and honey stay grounded; the balloon below applies mid-air too (W13-1)
            // A homing balloon closes on the kart's actual position, so its proximity
            // hit applies mid-air too (pods and honey stay grounded above). A hit taken
            // while airborne spins the kart, and Trick() then pays no landing boost.
            if (items && !timeTrial && !frozen && !Protected)
            {
                int balloon = items.HitBalloon(raceSlot, position);
                if (balloon >= 0)
                {
                    TakeHit(Course03Hit.Balloon);
                    items.net?.ReportBalloonHit(this, balloon);
                }
            }
            StepSpin(dt);
            DriveFeedback(throttle, rough, wasFlying, wasWet, dt);

            UpdateLap(previousDistance, Distance, dt);
            ApplyVisuals(Drifting ? steer : turn, dt);
        }

        // Sets a boost of `seconds` with a top speed `over` m/s above normal and an instant `kick`; never lowers a bigger boost.
        void Boost(float seconds, float over, float kick)
        {
            float impulse = Mathf.InverseLerp(2f, 8f, kick);
            Cue(KartCue.Boost, Mathf.Lerp(.52f, 1, impulse));
            fovKick = Mathf.Max(fovKick, Mathf.Lerp(1.8f, 4.5f, impulse));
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
                if (ReferenceEquals(other, this) || other.Protected) continue;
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
                if (other.Rocket && !Rocket && !Spinning && TakeHit(Course03Hit.Rocket, Vector3.Dot(transform.right, n3)) && otherLocal) otherLocal.RocketRams++;   // a remote rammer counts on its own PC
                if (Rocket && otherLocal && !otherLocal.Rocket && !otherLocal.Spinning && otherLocal.TakeHit(Course03Hit.Rocket, -Vector3.Dot(otherLocal.transform.right, n3))) RocketRams++;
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
            Contact(KartContact.Bump, side, Mathf.Clamp(strength / 7f, .32f, 1f));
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
            if (Speed > 13f && !Spinning && !Rocket && !frozen && !Protected)
            {
                Vector3 right = Vector3.Cross(Vector3.up, direction);
                foreach (var other in KartField.All)
                {
                    if (ReferenceEquals(other, this) || other.Protected) continue;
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
                Flash(KartUnity.Game.GameLoc.T("슬립스트림!", "スリップストリーム！"), new Color(.8f, .95f, 1f), .8f);
                KartAudio.PlaySfx(KartAudio.Clips?.boostPad, 0.85f, 1.12f, 0.03f);
                KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.8f);
            }
        }

        // ------------------------------------------------------------------ items and hits
        public void UseItem()
        {
            if (Rescuing || CurrentItem == Course03Item.None || Rolling) return;
            Cue(KartCue.Use);
            var used = CurrentItem;
            var c = KartAudio.Clips;
            switch (used)
            {
                case Course03Item.Dash:
                    Boost(1.5f, 7f, 8f); fovKick = Mathf.Max(fovKick, 5.5f);
                    if (humanInput) { KartAudio.PlaySfx(c?.boostPad, 0.90f, 1.02f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.4f); }
                    else KartAudio.PlaySfxWorld(c?.boostPad, transform.position, 0.55f);
                    break;
                case Course03Item.TripleDash:
                    Boost(1.2f, 7f, 7f); ItemsUsed++; fovKick = Mathf.Max(fovKick, 4.5f);
                    PlayItemUseFx(used);
                    if (humanInput) { KartAudio.PlaySfx(c?.boostMini, 0.90f, 1.08f, 0.04f); KartAudio.PlayDriverVoice(driverIndex, "boost", 0, 2.4f); }
                    else KartAudio.PlaySfxWorld(c?.boostMini, transform.position, 0.55f);
                    if (--dashCharges > 0) return;   // keep the rest
                    CurrentItem = Course03Item.None;
                    PromoteReserveSlot();
                    return;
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
                case Course03Item.Sasumata:
                    if (items && items.net != null) items.net.RequestSasumata(this, LookingBack);
                    else if (items) items.ThrowSasumata(raceSlot, driverIndex, Distance, Lateral, Heading, LookingBack);
                    if (humanInput) KartAudio.PlaySfx(c?.itemBalloonThrow, .84f, 1.24f, .05f);
                    else KartAudio.PlaySfxWorld(c?.itemBalloonThrow, transform.position, .55f, 1.24f);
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
                    if (humanInput) { Flash(KartUnity.Game.GameLoc.T("로켓 사탕!", "ロケットキャンディ！"), RocketColor); KartAudio.PlaySfx(c?.itemRocketStart, 0.95f, 1f, 0.03f); KartAudio.PlayDriverVoice(driverIndex, "boost", 1, 1.0f); }
                    else KartAudio.PlaySfxWorld(c?.itemRocketStart, transform.position, 0.70f);
                    break;
                case Course03Item.Cloud:
                    if (items && items.net != null) items.net.RequestCloud(this);
                    else
                    {
                        int clouded = 0;
                        bool alreadyClouded = false;
                        foreach (var k in KartField.All.ToArray())
                            if (k is Course03Drive d && d.Clouded) alreadyClouded = true;
                        if (!alreadyClouded)
                        foreach (var k in KartField.All.ToArray())
                            if (k is Course03Drive d && d != this && d.Progress > Progress && d.TakeHit(Course03Hit.Cloud)) clouded++;
                        if (humanInput) Flash(clouded > 0 ? KartUnity.Game.GameLoc.T("먹구름 발사!", "雨雲発射！") : KartUnity.Game.GameLoc.T("먹구름: 앞에 아무도 없음", "雨雲：前方に誰もいません"), CloudColor);
                    }
                    if (humanInput) KartAudio.PlaySfx(c?.itemCloudCast, 0.90f, 1f, 0.04f);
                    else KartAudio.PlaySfxWorld(c?.itemCloudCast, transform.position, 0.65f);
                    break;
            }
            PlayItemUseFx(used);
            CurrentItem = Course03Item.None; dashCharges = 0; ItemsUsed++;
            PromoteReserveSlot();
        }

        void PlayItemUseFx(Course03Item used)
        {
            usePopTime = Time.unscaledTime;
            if (!Application.isPlaying || !Course03Fx.material) return;
            Color col = ItemColors[Mathf.Clamp((int)used, 0, ItemColors.Length - 1)];
            Vector3 center = transform.position + Vector3.up * 0.75f;
            switch (used)
            {
                case Course03Item.Bubble:
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * (Mathf.PI * 2f / 12f);
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a));
                        Course03Fx.Emit(center + dir * 0.55f, dir * 3.8f + stepVelocity * 0.35f, col, .36f, .42f, 0.5f);
                    }
                    break;
                case Course03Item.Honey:
                    Course03Fx.Burst(transform.position - transform.forward * 1.4f + Vector3.up * .3f, HoneyColor, 10, 3.2f, .38f, .45f, 1.8f, 8f);
                    break;
                case Course03Item.Sasumata:
                    Course03Fx.Burst(center + transform.forward * (LookingBack ? -1.25f : 1.25f), KartUnity.Game.SasumataModels.Tint(driverIndex), 10, 3.5f, .28f, .34f, 1.5f, 4f);
                    break;
                case Course03Item.Balloon:
                    Course03Fx.Burst(transform.position + transform.forward * 1.4f + Vector3.up * .75f, BalloonColor, 12, 4.2f, .34f, .38f, 1.5f, 4f);
                    break;
                case Course03Item.Rocket:
                    Course03Fx.Burst(center, RocketColor, 18, 6.2f, .52f, .48f, 2.2f, 3f);
                    Course03Fx.Burst(center, StarColor, 10, 5.0f, .42f, .42f, 2.5f, 4f);
                    break;
                case Course03Item.Cloud:
                    Course03Fx.Burst(transform.position + Vector3.up * 1.8f, CloudColor, 14, 4.6f, .44f, .55f, 3.8f, 2f);
                    Course03Fx.Burst(transform.position + Vector3.up * 2.0f, StarColor, 8, 5.2f, .30f, .35f, 3.2f, 1f);
                    break;
            }
        }

        void StartItemRoll(Course03Item granted)
        {
            int targetSlot = (CurrentItem == Course03Item.None && !Rolling) ? 1
                           : (ReserveItem == Course03Item.None && !ReserveRolling) ? 2 : 0;
            if (targetSlot == 0) return;

            if (targetSlot == 1)
            {
                pendingItem = granted;
                rollRemaining = RollDuration;
                slot1PickupTime = Time.unscaledTime;
            }
            else
            {
                pendingReserveItem = granted;
                reserveRollRemaining = RollDuration;
                slot2PickupTime = Time.unscaledTime;
            }
            PodRolls++;
            Cue(KartCue.Pickup);
            TriggerPickupFeel(targetSlot);
        }

        void TriggerPickupFeel(int targetSlot)
        {
            pickupPopTime = Time.unscaledTime;
            if (humanInput)
            {
                fovKick = Mathf.Max(fovKick, 2.2f);
                AddTrauma(.10f);
                KartAudio.PlaySfx(KartAudio.Clips?.itemPickup, 0.88f, targetSlot == 2 ? 1.12f : 1f, 0.04f);
            }
            else KartAudio.PlaySfxWorld(KartAudio.Clips?.itemPickup, transform.position, 0.55f);

            if (Application.isPlaying && Course03Fx.material)
            {
                Vector3 at = transform.position + Vector3.up * 0.9f;
                Course03Fx.Burst(at, StarColor, 12, 4.4f, .38f, .44f, 2.5f, 5f);
                Course03Fx.Burst(at, Ui.Mint, 10, 4.0f, .34f, .42f, 2.2f, 4f);
                // Rising pastel sparkle spiral welcoming the new item into the slot
                for (int i = 0; i < 8; i++)
                {
                    float a = i * (Mathf.PI * 0.25f);
                    Vector3 off = new Vector3(Mathf.Cos(a) * 0.72f, 0.3f + i * 0.14f, Mathf.Sin(a) * 0.72f);
                    Course03Fx.Emit(transform.position + off, stepVelocity * 0.5f + Vector3.up * 2.8f,
                        i % 2 == 0 ? Ui.Berry : Ui.SkyTop, .28f, .44f, 0.6f);
                }
            }
        }

        void OnSlotLocked(int slotNum, Course03Item item)
        {
            Color col = ItemColors[Mathf.Clamp((int)item, 0, ItemColors.Length - 1)];
            if (slotNum == 1) { slot1LockTime = Time.unscaledTime; slot1LockColor = col; }
            else { slot2LockTime = Time.unscaledTime; slot2LockColor = col; }
            diegeticItem = item;
            diegeticLockTime = Time.unscaledTime;
            pickupPopTime = Time.unscaledTime;
            if (Application.isPlaying && Course03Fx.material)
            {
                Course03Fx.Burst(transform.position + Vector3.up * 1.45f, col, 16, 4.2f, .38f, .48f, 2.8f, 4.5f);
                Course03Fx.Burst(transform.position + Vector3.up * 1.55f, StarColor, 8, 3.2f, .30f, .40f, 3.0f, 3.5f);
            }
        }

        void PromoteReserveSlot()
        {
            if (ReserveItem == Course03Item.None && !ReserveRolling) return;
            CurrentItem = ReserveItem;
            dashCharges = CurrentItem == Course03Item.TripleDash ? 3 : 0;
            pendingItem = pendingReserveItem;
            rollRemaining = reserveRollRemaining;
            ReserveItem = Course03Item.None;
            pendingReserveItem = Course03Item.None;
            reserveRollRemaining = 0f;
            slotPromoteTime = Time.unscaledTime;
            if (CurrentItem != Course03Item.None)
            {
                slot1LockTime = Time.unscaledTime;
                slot1LockColor = ItemColors[Mathf.Clamp((int)CurrentItem, 0, ItemColors.Length - 1)];
            }
            if (humanInput) KartAudio.PlayUiSelect();
        }

        bool AbsorbWithBubble()
        {
            if (shieldRemaining > 0f)
            {
                shieldRemaining = 0f; ShieldBlocks++;
                Contact(KartContact.Block, 1);
                Course03Fx.Burst(transform.position + Vector3.up * .8f, new Color(.75f, .92f, 1f), 14, 4f, .4f, .4f, 1f, 3f);
                if (humanInput) { Flash(KartUnity.Game.GameLoc.T("버블이 막았다!", "バブルでガード！"), new Color(.7f, .9f, 1f)); KartAudio.PlaySfx(KartAudio.Clips?.itemBubbleBlock, 0.92f, 1f, 0.04f); }
                else KartAudio.PlaySfxWorld(KartAudio.Clips?.itemBubbleBlock, transform.position, 0.65f);
                return true;
            }
            return false;
        }

        // Applies a hit to this kart. A rocket ignores everything; a bubble blocks one hit. Returns true if it landed.
        public bool TakeHit(Course03Hit kind) => TakeHit(kind, Lateral < 0f ? 1 : -1);

        bool TakeHit(Course03Hit kind, float side)
        {
            if (Rocket || Protected) return false;
            if (SimTime < hitInvulnUntil) return false;
            if (kind == Course03Hit.Rocket)
            {
                if (SimTime < ramGuardUntil) return false;      // one ram per pass, so a popped bubble still saves you
                ramGuardUntil = SimTime + 1.2f;
            }
            if (AbsorbWithBubble()) return false;
            hitInvulnUntil = SimTime + 1.0f;
            Vector3 at = transform.position + Vector3.up * .7f;
            var c = KartAudio.Clips;
            switch (kind)
            {
                case Course03Hit.Honey:
                    Spin(1f, .4f); HoneyHits++;
                    Contact(KartContact.Honey, side);
                    Course03Fx.Burst(at, HoneyColor, 12, 3f, .45f, .5f, 1.5f, 8f);
                    Hit(KartUnity.Game.GameLoc.T("꿀에 걸렸다!", "ハチミツにハマった！"), HoneyColor, .5f);
                    if (humanInput) { KartAudio.PlaySfx(c?.itemHoneyHit, 0.90f); KartAudio.PlaySfx(c?.itemSpinOut, 0.65f); }
                    else KartAudio.PlaySfxWorld(c?.itemHoneyHit, at, 0.65f);
                    break;
                case Course03Hit.Sasumata:
                    Spin(1.1f, .35f); SasumataHits++;
                    Contact(KartContact.Balloon, side);
                    Hit(KartUnity.Game.GameLoc.T("사스마타!", "さすまた！"), ItemColors[(int)Course03Item.Sasumata], .6f);
                    if (humanInput) { KartAudio.PlaySfx(c?.propHit, .88f, 1.15f); KartAudio.PlaySfx(c?.itemSpinOut, .62f); }
                    else KartAudio.PlaySfxWorld(c?.propHit, at, .68f, 1.15f);
                    break;
                case Course03Hit.Balloon:
                    Spin(1.2f, .3f); BalloonHits++;
                    Contact(KartContact.Balloon, side);
                    Course03Fx.Burst(at, BalloonColor, 20, 5f, .5f, .6f, 2.5f, 9f);
                    Hit(KartUnity.Game.GameLoc.T("물풍선!", "水風船！"), BalloonColor, .65f);
                    if (humanInput) { KartAudio.PlaySfx(c?.itemBalloonHit, 0.95f); KartAudio.PlaySfx(c?.itemSpinOut, 0.70f); }
                    else KartAudio.PlaySfxWorld(c?.itemBalloonHit, at, 0.72f);
                    break;
                case Course03Hit.Rocket:
                    Spin(1.1f, .35f);
                    Contact(KartContact.Ram, side);
                    Course03Fx.Burst(at, StarColor, 16, 6f, .45f, .5f, 3f, 8f);
                    Hit(KartUnity.Game.GameLoc.T("로켓에 받혔다!", "ロケットに当たった！"), RocketColor, .7f);
                    if (humanInput) { KartAudio.PlaySfx(c?.propHit, 0.95f); KartAudio.PlaySfx(c?.itemSpinOut, 0.72f); }
                    else KartAudio.PlaySfxWorld(c?.propHit, at, 0.72f);
                    break;
                case Course03Hit.Cloud:
                    cloudRemaining = 3f; CloudHits++;
                    Contact(KartContact.Cloud, side);
                    Hit(KartUnity.Game.GameLoc.T("먹구름!", "雨雲！"), CloudColor, .3f);
                    if (humanInput) KartAudio.PlaySfx(c?.itemCloudCast, 0.88f, 0.95f);
                    break;
            }
            if (humanInput) KartAudio.PlayDriverVoice(driverIndex, "hit", 1, 1.8f);
            return true;
        }

        void Spin(float seconds, float keep)
        {
            // Continue from the currently displayed angle (a re-hit must not restart from zero)
            // and target the nearest whole number of turns, so StepSpin ends exactly on a
            // multiple of 360 degrees instead of snapping the remainder away.
            spinFrom = spinAngle;
            spinDurationHit = Mathf.Max(spinRemaining, seconds);
            spinRemaining = spinDurationHit;
            spinTarget = Mathf.Round((spinFrom + 720f * seconds) / 360f) * 360f;
            if (spinTarget <= spinFrom) spinTarget += 360f;
            Speed *= keep;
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
            lastGrantedItem = Course03Items.Roll(LeaderGapPercent, dice, exclude: lastGrantedItem);
            return lastGrantedItem;
        }

        // For tests and tutorials.
        public void GiveItem(Course03Item item) { waitingToUse = false; CurrentItem = item; rollRemaining = 0f; dashCharges = item == Course03Item.TripleDash ? 3 : 0; OnSlotLocked(1, item); }

        public void GiveReserveItem(Course03Item item) { ReserveItem = item; reserveRollRemaining = 0f; OnSlotLocked(2, item); }

        // Online: the host granted a pod's item; it appears after the usual roll (fills Slot 1, then Reserve Slot 2).
        public void GrantItem(Course03Item item)
        {
            if (!CanTakeItem) return;
            lastGrantedItem = item;
            ItemsGranted++;
            StartItemRoll(item);
        }

        // Editor probes place a kart at a station with no buffs to carry over.
        public void Adopt(Vector3 position, float headingDegrees, float speed, float distance, int laps, bool lapStarted, int nextCheckpoint) =>
            Adopt(position, headingDegrees, speed, distance, laps, lapStarted, nextCheckpoint,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false, 0, Course03Item.None, Course03Item.None, 0);

        // Continue from another peer's kart state (a CPU takes over a slot whose player left).
        // The saved buff/item/timer fields carry over: a takeover must not silently strip an active
        // boost, rocket, bubble, spin, cloud, held items or the running lap time (B4).
        public void Adopt(Vector3 position, float headingDegrees, float speed, float distance, int laps, bool lapStarted, int nextCheckpoint,
            float boostLeft, float boostCapSaved, float spinLeft, float shieldLeft, float rocketLeft, float cloudLeft, float stallLeft,
            float lapTimer, float savedDriftCharge, bool drifting, int savedDriftDir, Course03Item item, Course03Item reserveItem, int dash, bool behindStartSaved = false,
            Course03Item pendingItemSaved = Course03Item.None, Course03Item pendingReserveItemSaved = Course03Item.None, float rollLeft = 0f, float reserveRollLeft = 0f,
            float invulnLeft = 0f, float ramGuardLeft = 0f)
        {
            ResetRescue();
            ResetHandling();
            fallSpeed = 0f;
            glideHeight = lift = 0;
            BeginCircuit();
            furthest=lapStarted?distance:0;
            passedGates=0;
            flight=launchHeight=0;
            trick=false;
            Lateral=Vector3.Dot(position-course.Sample(distance),Vector3.Cross(Vector3.up,course.Forward(distance)).normalized);
            // The forest shortcut is above the centreline but still supports the kart.
            float deck = course.SurfaceHeight(distance, Lateral);
            if (course.HasLedges && position.y > deck + .05f)
                fallSpeed = Mathf.Sqrt(2f * FallGravity * Mathf.Max(.01f, deck + 3.015f - position.y));
            var route = course.Tour ? course.Tour.Travel : default;
            if (route.InAirspace(distance))
            {
                glideHeight = Mathf.Max(0, position.y - course.SurfaceHeight(distance,Lateral) - .015f);
                if (glideHeight < .05f) glideHeight = 0;
                lift = Mathf.Clamp(route.Kick - 3.55f*(distance-route.Lip)/Mathf.Max(speed,8),-6,route.Kick);
            }
            var jump = course.Tour ? course.Tour.Jump : default;
            if (jump.Active && distance > jump.Lip && speed > 0f)
            {
                float lipHeight = jump.Height(jump.Lip, Lateral);
                float t = (distance - jump.Lip) / Mathf.Max(speed, 8f);
                float h = lipHeight + t * (jump.Kick - .5f * FallGravity * t);
                float excess = position.y - course.SurfaceHeight(distance, Lateral) - .015f;
                if (lipHeight > .24f && h > 0f && excess > .05f) { launchHeight = lipHeight; flight = t; }
            }
            waterDepth = route.Depth(distance,course.Sample(distance).y);
            transform.position = position; heading = headingDegrees; Speed = Mathf.Clamp(speed, -10f, topSpeed + 10f); Distance = distance;
            segment = Mathf.FloorToInt(Mathf.Repeat(distance, course.Length) / course.Length * course.Count) % course.Count;
            // Adopted state may come from a peer's self-reported packet: clamp every field to its
            // legal cap (the takeover caller additionally clamps items to the host grant record).
            CompletedLaps = Mathf.Max(0, laps); LapStarted = lapStarted; NextCheckpoint = Mathf.Clamp(nextCheckpoint, 1, CheckpointCount); behindStart = behindStartSaved;
            Drifting = drifting; driftCharge = drifting ? Mathf.Clamp(savedDriftCharge, 0f, 2.6f) : 0f; driftDir = drifting ? Mathf.Clamp(savedDriftDir, -1, 1) : 0;
            boostRemaining = Mathf.Clamp(boostLeft, 0f, 4f); boostCap = boostLeft > 0f ? Mathf.Clamp(boostCapSaved, 0f, topSpeed + 10f) : 0f;
            spinRemaining = Mathf.Clamp(spinLeft, 0f, 1.5f); spinDurationHit = spinFrom = spinTarget = spinAngle = 0f; shieldRemaining = Mathf.Clamp(shieldLeft, 0f, 8f); rocketRemaining = Mathf.Clamp(rocketLeft, 0f, 4f);
            cloudRemaining = Mathf.Clamp(cloudLeft, 0f, 3f); stallRemaining = Mathf.Clamp(stallLeft, 0f, 2f);
            CurrentItem = item; ReserveItem = reserveItem; dashCharges = item == Course03Item.TripleDash ? Mathf.Clamp(dash, 0, 3) : 0;
            pendingItem = pendingItemSaved; pendingReserveItem = pendingReserveItemSaved;
            rollRemaining = Mathf.Clamp(rollLeft, 0f, RollDuration); reserveRollRemaining = Mathf.Clamp(reserveRollLeft, 0f, RollDuration);
            Timer = Mathf.Max(0f, lapTimer);
            hitInvulnUntil = SimTime + Mathf.Clamp(invulnLeft, 0f, 1f); ramGuardUntil = SimTime + Mathf.Clamp(ramGuardLeft, 0f, 1.2f);
            bumpVelocity = Vector3.zero; startArmed = false;
            transform.rotation = Quaternion.Euler(0, heading, 0);
        }

        // ------------------------------------------------------------------ visuals
        void ApplyVisuals(float steer, float dt)
        {
            roll += (Stalled ? 30f : Speed) * dt / .247f * Mathf.Rad2Deg;
            steeringVisual = Mathf.MoveTowards(steeringVisual, steer * 25f, 125f * dt);
            SteerInput = steer;
            DrawTravel(steer,dt);
            if (reactions?.Hover)
                reactions.Hover.SetState(Boosting, Drifting, DriftTier, Submerged, Airborne || hop > 0 || TrickKind != 0);
            visualTick?.Invoke(Stalled ? 6f : Speed, steer, dt);
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = wheelRest[i] * Quaternion.AngleAxis(roll, Vector3.right);
            for (int i = 0; i < frontSteering.Length; i++) frontSteering[i].localRotation = steeringRest[i] * Quaternion.AngleAxis(steeringVisual, Vector3.forward);
            if (steeringWheel) steeringWheel.localRotation = helmRest * Quaternion.AngleAxis(-steeringVisual * 2.1f, Vector3.forward);
            slide = Mathf.MoveTowards(slide, Drifting ? driftDir * 24f : 0f, (Drifting ? 140f : 90f) * dt);
            hop = Mathf.Max(0f, hop - dt);
            wobbleTime += dt;
            float shake = wobble * Mathf.Exp(-wobbleTime * 6f) * Mathf.Sin(wobbleTime * 38f);
            AdvanceTrickPose(dt);
            VisualYaw = slide + spinAngle + shake;
            React(steer, dt);
            if (body)
            {
                body.localRotation = TrickTurn * Quaternion.Euler(0, VisualYaw, 0) * bodyRest;
                Vector3 at = bodyRestPos + Vector3.up * (Mathf.Sin(hop / .2f * Mathf.PI) * .22f + (Rocket ? .04f * Mathf.Sin(SimTime * 60f) : 0f));
                body.localPosition = at + KartTrickPose.PivotOffset(TrickTurn, at);
                // Baseline-preserving squash & stretch pop on item pickup / use (craft-game-floors: game-feel)
                Vector3 popScale = Vector3.one;
                float pAge = Time.unscaledTime - pickupPopTime;
                if (pAge >= 0f && pAge < 0.26f)
                {
                    float u = pAge / 0.26f;
                    float env = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.4f);
                    float wave = Mathf.Sin(u * Mathf.PI * 2f) * (1f - u);
                    popScale = new Vector3(1f + 0.14f * env - 0.06f * wave, 1f + 0.16f * wave + 0.06f * env, 1f + 0.14f * env - 0.06f * wave);
                }
                else
                {
                    float uAge = Time.unscaledTime - usePopTime;
                    if (uAge >= 0f && uAge < 0.22f)
                    {
                        float u = uAge / 0.22f;
                        float kick = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f);
                        popScale = new Vector3(1f - 0.08f * kick, 1f - 0.06f * kick, 1f + 0.18f * kick);
                    }
                }
                body.localScale = Vector3.Scale(bodyRestScale, Vector3.Scale(TrickScale, popScale));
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
            if (Drifting && tier > prevEmitDriftTier && tier > 0)
            {
                // Crisp pastel spark pop off both rear wheels whenever drift charge crosses a tier threshold!
                Course03Fx.Burst(transform.TransformPoint(new Vector3(-.58f, .16f, -.86f)), TierColor[tier], 7, 3.4f, .36f, .32f, 1.5f, 5f);
                Course03Fx.Burst(transform.TransformPoint(new Vector3(.58f, .16f, -.86f)), TierColor[tier], 7, 3.4f, .36f, .32f, 1.5f, 5f);
            }
            prevEmitDriftTier = Drifting ? tier : 0;

            sparkDebt += (Drifting ? (tier > 0 ? 96f : 34f) : 0f) * dt;
            while (sparkDebt >= 1f)
            {
                sparkDebt -= 1f;
                float side = Random.value < .5f ? -1f : 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f)),
                    -transform.forward * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + transform.right * side * Random.Range(.2f, 1.2f),
                    TierColor[tier], tier > 0 ? .36f + .06f * tier : .18f, tier > 0 ? .32f : .22f);
            }
            // Soft storybook meadow dust puffs while drifting or driving off-road
            bool offroad = !Airborne && Mathf.Abs(Lateral) > (course && course.HasFork ? course.HalfWidth(Distance) - .6f : 5.4f) && Speed > 5f;
            dustDebt += ((Drifting ? 22f : 0f) + (offroad ? 26f : 0f)) * dt;
            while (dustDebt >= 1f)
            {
                dustDebt -= 1f;
                float side = Random.value < .5f ? -1f : 1f;
                Color dustCol = offroad ? new Color(.84f, .92f, .74f, .85f) : new Color(1f, .97f, .90f, .82f);
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .58f, .12f, -.88f)),
                    -transform.forward * Random.Range(.8f, 2.0f) + Vector3.up * Random.Range(.5f, 1.2f),
                    dustCol, Random.Range(.28f, .44f), .36f, -0.4f);
            }
            puffDebt += (Rocket ? 55f : Stalled ? 30f : 0f) * dt;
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
            // Orbiting star-candy sparkles around the kart while item roulette is spinning
            rouletteSparkDebt += (AnyRolling ? 24f : 0f) * dt;
            while (rouletteSparkDebt >= 1f)
            {
                rouletteSparkDebt -= 1f;
                float ang = SimTime * 11f + Random.Range(0f, 1.2f);
                Vector3 ring = new Vector3(Mathf.Cos(ang) * 1.05f, 0.7f + 0.45f * Mathf.Sin(ang * 1.7f), Mathf.Sin(ang) * 1.05f);
                Color sc = ItemColors[1 + Random.Range(0, ItemColors.Length - 1)];
                Course03Fx.Emit(transform.position + ring, stepVelocity * 0.55f + Vector3.up * 1.3f, sc, .24f, .32f, 1.5f);
            }
        }

        private void UpdateLap(float previous, float current, float dt)
        {
            if (LapStarted) Timer += dt;
            // The start/lap line keeps its airborne guard (R7: a jump over the line must not
            // farm laps), but a checkpoint marker crossed mid-air still counts: the kart's
            // projected path crossed it, and landing beyond it must not strand NextCheckpoint.
            if (!Airborne)
            {
                if (previous > .85f * course.Length && current < .15f * course.Length)
                {
                    behindStart = false;
                    if (NextCheckpoint == CheckpointCount && LapStarted) { passedGates = 0; BeginCircuit(); LastLap = Timer; CompletedLaps++; BestLap = BestLap <= 0f ? LastLap : Mathf.Min(BestLap, LastLap); Timer = 0f; NextCheckpoint = 1; }
                    else if (!LapStarted) { Timer = 0f; LapStarted = true; NextCheckpoint = 1; }
                    // Re-crossing the line without completing the final checkpoint (e.g.
                    // reversing back across it and forward again) is not a lap: Timer and
                    // NextCheckpoint carry on, so no driven time is silently discarded.
                    return;
                }
                // Reversing across the start line wraps the station to the end of the lap;
                // that is not a pass of checkpoint 1, so Progress follows the kart behind
                // the line until it crosses forward again (the branch above).
                if (previous < .15f * course.Length && current > .85f * course.Length)
                {
                    behindStart = true;
                    return;
                }
            }
            if (!LapStarted || NextCheckpoint >= CheckpointCount || current < previous) return;
            // A station wrap (reversed across the line, possibly mid-air) is not a marker pass.
            if (previous < .15f * course.Length && current > .85f * course.Length) return;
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
            UpdateRumble();
            float dt = Time.deltaTime;
            bumpLift *= Mathf.Exp(-13f * dt);
            bumpRoll *= Mathf.Exp(-9f * dt);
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
            if (Rescuing) { RescueCamera(blend); return; }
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
                    float response = 1f - Mathf.Pow(Mathf.Clamp01(1f - blend), .65f);
                    bendLook = Mathf.Lerp(bendLook, Mathf.Clamp(curve, -.48f, .48f), response);
                    crestLook = Mathf.Lerp(crestLook, grade, response);
                    horizonRoll = Mathf.Lerp(horizonRoll, Mathf.Clamp(course.Bank(Distance) * 12f - curve * 2.1f, -2.4f, 2.4f) * speed, response);
                    look += side * bendLook * 1.64f + Vector3.up * crestLook * 2.42f;
                }
            }
            if (course.Tour && course.Tour.number==3)
            {
                if (!diveLens) diveLens = chaseCamera.GetComponent<TourLens>();
                if (diveLens) diveLens.SetTreasure(course.Tour,TreasureAge,stamps);
            }
            if (course.Tour && course.Tour.Travel.Water)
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
            float motion = LookingBack ? 0f : cameraMotion * KartUnity.Game.GameSession.ShakeStrength;
            Vector3 shake = Vector3.down * (bumpLift * motion);
            if (trauma > 0f && motion > 0f)
            {
                float t = Time.time * 19f, k = trauma * trauma * .22f * motion;
                shake += (side * (Mathf.PerlinNoise(t, 1.3f) - .5f) + Vector3.up * (Mathf.PerlinNoise(4.7f, t) - .5f)) * 2f * k;
            }
            chaseCamera.transform.position = next + shake;
            chaseCamera.transform.LookAt(look + shake * .5f);
            if (motion > 0f) chaseCamera.transform.Rotate(0, 0, motion * (horizonRoll + bumpRoll), Space.Self);
            float cruise = course.Tour ? Mathf.Lerp(61f, 67f, Mathf.InverseLerp(8f, 25f, Speed)) : 64f;
            float fov = Mathf.Lerp(64f, Mathf.Min(78f, (Rocket ? 75f : Boosting ? 71f : cruise) + fovKick), cameraMotion);
            chaseCamera.fieldOfView = Mathf.Lerp(chaseCamera.fieldOfView, fov, blend);
        }

        // HUD rendering lives in Course03Drive.Hud.cs.
        public bool showHelp = true;
        string flashText; Color flashColor, hitColor; float flashUntil, flashLength = 1.2f, hitUntil;

        // A big message in the middle of this kart's view for a moment ("스타트 대시!", "물풍선!").
        public void Flash(string text, Color color) => Flash(text, color, 1.2f);
        public void Flash(string text, Color color, float seconds) { flashText = text; flashColor = color; flashLength = seconds; flashUntil = Time.time + seconds; }

        public void TriggerLapBanner(string text, Color color)
        {
            lapBannerText = text;
            lapBannerColor = color;
            lapBannerTime = Time.unscaledTime;
        }
    }
}
