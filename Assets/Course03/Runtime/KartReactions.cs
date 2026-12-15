using KartUnity.Garage;
using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public enum KartContact : byte { None, Bump, Rail, Honey, Balloon, Ram, Cloud, Block, Rock, Lantern }

    // This visual state never changes the root transform used for collision or progress.
    // Send the current phase, so losing the first packet doesn't restart a hit at frame zero.
    public readonly struct KartImpact
    {
        public readonly KartContact kind;
        public readonly float age, side, strength;
        public const float Duration = .85f;

        public KartImpact(KartContact kind, float age, float side, float strength = 1)
        {
            this.kind = age < Duration ? kind : KartContact.None;
            this.age = Clamp(age, 0, Duration);
            this.side = Clamp(side, -1, 1);
            this.strength = Clamp01(strength);
        }

        public int Priority => kind == KartContact.None ? 0 : kind <= KartContact.Rail ? 1 :
            kind == KartContact.Cloud || kind == KartContact.Block ? 2 : 3;

        // Four bits for kind, one for direction, three for strength.
        public byte Code => kind == KartContact.None ? (byte)0 :
            (byte)((int)kind | (side < 0 ? 16 : 0) | (RoundToInt(strength * 7) << 5));
        public byte Phase => (byte)RoundToInt(age * 255 / Duration);

        public static KartImpact Decode(byte code, byte phase)
        {
            var kind = (KartContact)(code & 15);
            return kind > KartContact.Lantern ? default :
                new KartImpact(kind, phase * (Duration / 255), (code & 16) != 0 ? -1 : 1, (code >> 5) / 7f);
        }
    }

    // Shared by the simulation and spectators. Garage previews only use GarageRig.Tick.
    public sealed class KartReactions
    {
        [System.Flags]
        public enum Motion : byte
        {
            Throttle = 1, Brake = 2, Air = 4, Rough = 8, RearView = 16, Stalled = 32, Hop = 64, LeftDrift = 128
        }

        public struct Frame
        {
            public Motion motion;
            public float speed, steer;
            public bool boosting, drifting, gliding, wet, trick, landing;
            public int driftTier;
            public KartImpact impact;
            public bool Has(Motion mask) => (motion & mask) != 0;
        }

        readonly GarageRig rig;
        public StarDrive Hover => rig.Hover;
        readonly IKartBody owner;
        readonly Transform pilot;
        readonly Vector3 seat;
        readonly Quaternion sit;
        readonly Vector3[] wheelCentres, wheelOrigins;
        readonly float spring;
        float turn, gaze, load, surface, travel, airborne, boost, splash, rebound;
        bool wasBoosting, wasAir, wasWet;

        public KartReactions(GarageRig rig, IKartBody owner)
        {
            this.rig = rig;
            this.owner = owner;
            pilot = rig.pilot.transform;
            seat = pilot.localPosition;
            sit = pilot.localRotation;
            spring = Clamp(1 / owner.Weight, .78f, 1.14f);
            wheelCentres = new Vector3[rig.Wheels.Length];
            wheelOrigins = new Vector3[rig.Wheels.Length];
            for (int i = 0; i < rig.Wheels.Length; i++)
            {
                wheelOrigins[i] = rig.Wheels[i].localPosition;
                wheelCentres[i] = rig.geometry.InverseTransformPoint(rig.Wheels[i].position);
            }
        }

        public void Reset()
        {
            turn = gaze = load = surface = travel = airborne = boost = splash = rebound = 0;
            wasBoosting = wasAir = wasWet = false;
            rig.ResetPose();
            pilot.SetLocalPositionAndRotation(seat, sit);
            for (int i = 0; i < rig.Wheels.Length; i++) rig.Wheels[i].localPosition = wheelOrigins[i];
        }

        // Glance across at the nearest passing driver. Ignore traffic on an overpass
        // and let braking, cornering, airborne poses and a deliberate look back win.
        float Glance(in Frame f)
        {
            if (f.Has(Motion.RearView)) return 32;
            if (f.speed < 8 || f.Has(Motion.Brake | Motion.Air) || f.drifting || Abs(f.steer) > .35f ||
                f.impact.kind != KartContact.None || KartField.All.Count < 2) return 0;
            float best = 18, yaw = 0;
            Vector3 here = owner.Position;
            var mount = rig.transform.parent;
            foreach (var other in KartField.All)
            {
                if (ReferenceEquals(other, owner) || other.Protected) continue;
                var d = other.Position - here;
                float sq = d.sqrMagnitude;
                if (sq >= best || Abs(d.y) > 1.4f) continue;
                float side = Vector3.Dot(d, mount.right);
                if (Abs(side) < 1.1f || Abs(Vector3.Dot(d, mount.forward)) > 1.9f) continue;
                best = sq;
                yaw = Sign(side) * 22;
            }
            return yaw;
        }

        static float Approach(float from, float to, float rate, float dt)
        {
            float delta = (from - to) * Exp(-rate * dt);
            return Abs(delta) < .0001f ? to : to + delta;
        }

        // Run immediately after GarageRig.Tick has set the bike's bank and steering.
        public void Step(in Frame f, float dt)
        {
            if (dt <= 0) return;
            bool air = f.Has(Motion.Air);
            // The hover rig reads its boost/drift/wet/air state here, so both the local
            // simulation (StepFeedback, before GarageRig.Tick) and remote karts feed it.
            if (Hover) Hover.SetState(f.boosting, f.drifting, f.driftTier, f.wet, air || f.Has(Motion.Hop) || f.gliding || f.trick);
            if (f.boosting && !wasBoosting) boost = 1;
            if (!air && wasAir) rebound = 1;
            if (f.wet != wasWet) splash = f.wet ? 1 : -1;
            wasBoosting = f.boosting;
            wasAir = air;
            wasWet = f.wet;
            boost = Max(0, boost - dt / .39f);
            splash = MoveTowards(splash, 0, dt / .42f);
            rebound = Max(0, rebound - dt / .34f);
            float pace = InverseLerp(2, 18, Abs(f.speed));
            float direction = f.drifting ? (f.Has(Motion.LeftDrift) ? -1 : 1) : f.steer;
            turn = Approach(turn, pace * direction, 12, dt);
            gaze = Approach(gaze, Glance(f), 10, dt);
            float braking = f.Has(Motion.Brake) ? InverseLerp(0, 7, f.speed) : 0;
            float drive = f.Has(Motion.Throttle) ? InverseLerp(17, 2, f.speed) : 0;
            load = Approach(load, air ? 0 : braking - .55f * drive, 14, dt);
            surface = Approach(surface, f.Has(Motion.Rough) && !air && !f.wet ? pace : 0, 17, dt);
            travel = Repeat(travel + (f.Has(Motion.Stalled) ? 8 : Abs(f.speed)) * dt, 20);
            airborne = Approach(airborne, air ? 1 : 0, 14, dt);

            float launch = boost * Sin((1 - boost) * PI * 1.7f);
            float land = rebound * rebound * Cos((1 - rebound) * 2.6f * PI);
            float chop = (surface + (f.Has(Motion.Stalled) ? 1 : 0)) *
                (.72f * Sin(travel * PI) + .28f * Sin(travel * PI * 1.7f));
            float springY = .021f * chop - (f.landing ? .008f : .064f) * land;
            float pitch = 2.3f * load - 3 * launch + 1.6f * splash + (f.trick ? 0 : -2.7f * airborne);
            float bank = rig.Bike ? 0 : turn * (f.gliding ? -6 : f.drifting ? 2.45f : 1.7f);
            float riderPitch = 7 * load - 8 * launch + 8 * land + 5 * splash + (f.boosting ? 4 : 0);
            float riderLean = -turn * (rig.Bike ? 3 : f.drifting ? 12 : 8);
            float riderYaw = gaze + turn * (f.drifting ? -12 : 7);
            float seatY = -.045f * land + (f.Has(Motion.Hop) ? .025f : 0);
            float lift = 0;
            var hit = f.impact;
            if (hit.kind != KartContact.None)
            {
                // Fast compression, slower recovery. The last few tenths are a
                // small follow-through, even if the kart has already straightened.
                float t = hit.age / KartImpact.Duration;
                float wave = hit.strength * (1 - t) * (1 - t);
                float kick = Sin(Min(1, t * 5) * PI) * hit.strength;
                float rock = Sin(t * 4.6f * PI) * wave;
                float across = hit.side * rock;
                switch (hit.kind)
                {
                    case KartContact.Honey:
                        bank += 4 * across;
                        riderYaw -= 25 * across;
                        riderLean += 22 * across;
                        riderPitch -= 9 * rock;
                        break;
                    case KartContact.Balloon:
                        springY -= .064f * kick;
                        pitch += 3 * rock;
                        seatY -= .072f * kick;
                        riderPitch += 19 * rock;
                        riderLean -= 7 * across;
                        break;
                    case KartContact.Ram:
                        // One short pop, then settle back onto the tyres.
                        float u = Clamp01(t * 2.5f);
                        lift = .25f * 4 * u * (1 - u);
                        pitch -= 12 * rock;
                        bank -= 8 * across;
                        riderPitch -= 22 * rock;
                        riderLean += 13 * across;
                        break;
                    case KartContact.Lantern:
                        bank -= 5 * across;
                        riderLean += 23 * across;
                        riderPitch += 14 * kick;
                        seatY -= .055f * kick;
                        break;
                    case KartContact.Rock:
                        pitch += 4 * rock;
                        riderPitch += 20 * rock;
                        riderLean += 12 * across;
                        break;
                    case KartContact.Block:
                        riderPitch -= 10 * rock;
                        seatY += .065f * kick;
                        break;
                    case KartContact.Cloud:
                        riderPitch += 12 * rock;
                        seatY -= .055f * kick;
                        break;
                    default:
                        bank -= 4 * across;
                        riderYaw += 8 * across;
                        riderLean += 17 * across;
                        riderPitch += 6 * rock;
                        break;
                }
            }

            // Turn the imported seated mesh around its seat, preserving its FBX
            // axis conversion and the offset for high rear decks.
            var lean = Quaternion.Euler(Clamp(riderPitch, -21, 18), Clamp(riderYaw, -32, 32), Clamp(riderLean, -20, 20));
            pilot.SetLocalPositionAndRotation(seat + Vector3.up * Clamp(seatY, -.077f, .08f), lean * sit);

            var natural = (rig.Bike || Hover) ? rig.geometry.localRotation : Quaternion.identity;
            var shift = (rig.Bike || Hover) ? rig.geometry.localPosition : Vector3.zero;
            var suspension = Quaternion.Euler(pitch * spring, 0, bank * spring);
            float heave = Clamp(springY * spring, -.07f, .04f);
            rig.geometry.SetLocalPositionAndRotation(shift + Vector3.up * (heave + lift), suspension * natural);

            // Compensate suspension at the individual wheel hubs. Keep the
            // original rolling, steering and rounded bike contact line intact.
            bool free = air || lift > .001f;
            for (int i = 0; i < rig.Wheels.Length; i++)
            {
                var hub = rig.Wheels[i];
                var origin = wheelOrigins[i];
                if (!free)
                {
                    var p = natural * wheelCentres[i];
                    float dy = Clamp(p.y - (suspension * p).y - heave, -.115f, .115f);
                    if (Abs(dy) > .00001f)
                        origin += hub.parent.InverseTransformVector(rig.transform.TransformVector(Vector3.up * dy));
                }
                hub.localPosition = origin;
            }
        }
    }
}
