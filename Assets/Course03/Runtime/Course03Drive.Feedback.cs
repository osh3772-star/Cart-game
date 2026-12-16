using UnityEngine;
using static UnityEngine.Mathf;
using Motion = KartUnity.Courses.KartReactions.Motion;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        [Header("Driving feedback")]
        [Range(0, 1)] public float rumbleStrength = 1;
        [Range(0, 1)] public float cameraMotion = 1;

        KartReactions reactions;
        readonly KartImpactFx accents = new KartImpactFx();
        KartHaptics haptics;
        int activePad;
        bool runningMotor;
        bool roughLast, brakingLast;
        float throttleNow;
        bool prevAirborne, prevWet;
        float wallUntil, roughUntil, contactAt, brakeUntil, debris;
        float bumpRoll, bumpLift;
        KartImpact lastImpact;
        public KartImpact Impact => new KartImpact(lastImpact.kind, SimTime - contactAt, lastImpact.side, lastImpact.strength);
        public Motion Posture { get; private set; }
        public float VisualYaw { get; private set; }

        void BindFeedback()
        {
            if (Application.isPlaying) KartImpactFx.Prepare();
            if (body && body.TryGetComponent(out KartUnity.Garage.GarageRig rig))
                reactions = new KartReactions(rig, this);
            foreach (var arg in System.Environment.GetCommandLineArgs())
            {
                if (arg == "-kart-no-rumble") rumbleStrength = 0;
                if (arg == "-kart-reduce-motion") cameraMotion = 0;
            }
        }

        void ResetFeedback()
        {
            StopRumble();
            reactions?.Reset();
            accents.Hide();
            wallUntil = roughUntil = brakeUntil = debris = bumpRoll = bumpLift = 0;
            roughLast = brakingLast = false;
            SteeringLoss = throttleNow = 0;
            prevAirborne = prevWet = false;
            Posture = default;
            lastImpact = default;
            VisualYaw = 0;
            LookingBack = wasLookingBack = false;
            trauma = fovKick = wobble = hop = slide = 0;
        }

        bool FeedbackEnabled => humanInput && !frozen && rumbleStrength > 0 && Time.timeScale > 0 &&
                                (Application.isFocused || Application.isBatchMode);

        void SelectDevice(KartSlotInput input)
        {
            throttleNow = input.throttle;
            if (!FeedbackEnabled) { StopRumble(); activePad = 0; return; }
            if (!input.Active || activePad == input.gamepad) return;
            StopRumble();
            activePad = input.gamepad;
        }

        void Cue(KartCue cue, float strength = 1)
        {
            if (!FeedbackEnabled || (activePad == 0 && !PhoneDriving)) return;
            if (haptics.Start(cue, strength * rumbleStrength, out int ms, out bool echo) && PhoneDriving && phone)
                phone.Pulse(PhoneSlot, ms, echo, haptics.Priority);
        }

        void UpdateRumble()
        {
            ApplyTrickPoseToBody();
            if (!FeedbackEnabled) { StopRumble(); return; }
            var amplitude = haptics.Sample(Time.unscaledDeltaTime);
            if (activePad == 0 || (!runningMotor && amplitude == Vector2.zero)) return;
            KartGamepad.Rumble(activePad, amplitude.x, amplitude.y);
            runningMotor = amplitude != Vector2.zero;
        }

        void StopRumble()
        {
            if (runningMotor) KartGamepad.Rumble(activePad, 0, 0);
            if (haptics.Playing && phone && PhoneDriving) phone.ClearPulse(PhoneSlot);
            haptics = default;
            runningMotor = false;
        }

        void OnApplicationFocus(bool focused) { if (!focused) StopRumble(); }
        void OnApplicationPause(bool paused) { if (paused) StopRumble(); }
        void OnApplicationQuit() => StopRumble();

        void Contact(KartContact kind, float side, float strength = 1)
        {
            var impact = new KartImpact(kind, 0, side < 0 ? -1 : 1, strength);
            var prior = Impact;
            // A simultaneous bounce or wall scrape cannot replace a successful block or a ram.
            if (prior.Priority > impact.Priority && prior.age < .34f) return;
            lastImpact = impact;
            contactAt = SimTime;
            bumpRoll = impact.side * strength * (impact.Priority == 3 ? 1.7f : .85f);
            switch (kind)
            {
                case KartContact.Bump: Cue(KartCue.Bump, strength); break;
                case KartContact.Rail: Cue(KartCue.Rail, strength); break;
                case KartContact.Honey: Cue(KartCue.Honey); break;
                case KartContact.Balloon: Cue(KartCue.Balloon); break;
                case KartContact.Ram: Cue(KartCue.Ram); break;
                case KartContact.Cloud: Cue(KartCue.Cloud); break;
                case KartContact.Block: Cue(KartCue.Block); break;
                case KartContact.Rock: Cue(KartCue.Rock); break;
                case KartContact.Lantern: Cue(KartCue.Lantern); break;
            }
        }

        void Rail(float outside, Vector3 right)
        {
            float approach = Abs(Vector3.Dot(stepVelocity, right));
            if (SimTime < wallUntil || approach < 2 || Airborne || Spinning) return;
            wallUntil = SimTime + .42f;
            float strength = Lerp(.34f, 1, InverseLerp(2, 14, approach));
            Contact(KartContact.Rail, -Sign(outside), strength);
            AddTrauma(.19f * strength);
        }

        void DriveFeedback(float throttle, bool rough, bool flew, bool wasWet, float dt)
        {
            bool ground = !Airborne && !Submerged && !Spinning;
            bool gravel = rough && ground && Abs(Speed) > 5;
            bool braking = throttle < -.45f && Speed > 6 && !Spinning;
            Posture = (throttle > 0 ? Motion.Throttle : 0) | (braking ? Motion.Brake : 0) |
                (Airborne ? Motion.Air : 0) | (gravel ? Motion.Rough : 0) | (LookingBack ? Motion.RearView : 0) |
                (Stalled ? Motion.Stalled : 0) | (hop > 0 ? Motion.Hop : 0) |
                (Drifting && driftDir < 0 ? Motion.LeftDrift : 0);
            if (gravel && !roughLast && SimTime >= roughUntil)
            {
                Cue(KartCue.Gravel);
                roughUntil = SimTime + .36f;
            }
            if (braking && !brakingLast && SimTime >= brakeUntil && !Airborne)
            {
                Cue(KartCue.Brake);
                brakeUntil = SimTime + .28f;
            }
            roughLast = gravel;
            brakingLast = braking;
            if (wasWet != Submerged) Cue(Submerged ? KartCue.Dive : KartCue.Surface);
            if (Airborne && !flew) Cue(KartCue.Lift);
            if (!Airborne && flew)
            {
                bool clean = landPlay == 0;
                Cue(clean ? KartCue.CleanLanding : KartCue.Land);
                bumpLift = clean ? .095f : .065f;
                AddTrauma(clean ? .19f : .13f);
                if (!clean) KartImpactFx.Tyres(transform, Submerged ? BalloonColor : new Color(.95f,.9f,.78f), 5, stepVelocity);
            }

            // A light tyre wisp only when pushing against the reduced speed cap.
            bool scrub = SteeringLoss >= .05f && throttle > 0 && !Boosting && !frozen &&
                         Speed >= topSpeed * (1f - SteeringLoss) - .2f;
            if (reactions?.Hover || !ground || (!gravel && !braking && !scrub) || !Course03Fx.material || !Application.isPlaying) return;
            debris += dt * (gravel ? 18 : braking ? 10 : 6);
            if (debris < 1) return;
            debris -= 1;
            KartImpactFx.Tyres(transform, gravel ? new Color(.87f,.75f,.52f) : new Color(.85f,.88f,.92f), 1, stepVelocity);
        }

        // Per-step entry from DrawTravel (ApplyVisuals runs every Drive step): the
        // fence clamp in Drive has already applied, so a kart pinned at the lateral
        // limit while still moving outward is the rail contact Rail() expects. Its
        // own approach/wall/airborne guards filter the rest.
        void StepFeedback(float steer, float dt)
        {
            if (!course) return;
            float maxOffset = course.HasLedges ? course.HalfWidth(Distance) - .85f
                : course.Fenced(Distance) ? FencedLimit : OffRoadLimit;
            if (Abs(Lateral) >= maxOffset - .0001f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, course.Forward(Distance)).normalized;
                if (Vector3.Dot(stepVelocity, right) * Sign(Lateral) > 0f) Rail(Lateral, right);
            }
            float asphalt = course.HasFork ? course.HalfWidth(Distance) - .6f : 5.4f;
            float throttle = frozen || Spinning || stallRemaining > 0f ? 0f : throttleNow;
            DriveFeedback(throttle, Abs(Lateral) > asphalt, prevAirborne, prevWet, dt);
            prevAirborne = Airborne;
            prevWet = Submerged;
            React(steer, dt);
        }

        void React(float steer, float dt)
        {
            accents.Show(transform, Impact);
            reactions?.Step(new KartReactions.Frame {
                motion = Posture, speed = Speed, steer = steer, boosting = Boosting, drifting = Drifting, driftTier = DriftTier,
                gliding = Gliding, wet = Submerged, trick = TrickKind != 0, landing = landPlay >= 0, impact = Impact
            }, dt);
        }
    }
}
