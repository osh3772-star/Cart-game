using System.Collections.Generic;
using UnityEngine;
using KartUnity.Courses;

namespace KartUnity.Online
{
    // One kart's state as sent 30 times a second by the PC that drives it. Time is on the host clock.
    public struct KartNetState
    {
        public byte slot;
        public double time;
        public Vector3 position;
        public float heading, speed, distance, lateral, slide;
        public byte laps, nextCheckpoint, flags;
        public sbyte steer;
        public short rescueClock;
        public bool Rescuing => RescueView.InFlight(rescueClock);
        public byte posture, contact, contactPhase;       // KartReactions.Motion, KartImpact.Code and Phase
        public byte posePhase;                            // normalized spin (FxTrick) or suspension recovery
        public byte fx;                                   // item effects other PCs draw (rocket, rain cloud, slipstream)
        // Remaining buff/item/timer state, so a host CPU takeover adopts the kart as-is instead of a fresh one (B4).
        public float boostLeft, boostCap, spinLeft, shieldLeft, rocketLeft, cloudLeft, stallLeft, lapTime, driftCharge, invulnLeft, ramGuardLeft;
        public byte item, reserveItem, dashCharges;
        // Item still rolling (CurrentItem reads None until the roll locks): a CPU takeover must
        // adopt the pending grant and its remaining roll time, not lose the item entirely.
        public byte pendingItem, pendingReserveItem;
        public float rollLeft, reserveRollLeft;
        public sbyte driftDir;
        public const byte LapStarted = 1, Drifting = 2, Boosting = 16, Spinning = 32, Shield = 64, BehindStart = 128;
        public const byte FxRocket = 1, FxCloud = 2, FxDraft = 4, FxGlide = 8, FxDive = 16;
        public const byte FxTrick = 32, FxTrickRoll = 64, FxTrickRight = 128;   // a jump trick is playing: roll or flat spin, which way
        public int DriftTier => (flags >> 2) & 3;
        // The host only relays a non-driving state inside a real opening.
        // A return guard can count down only after an observed rescue.
        public bool ValidRescue(Course03Track track, KartNetState previous)
        {
            if (rescueClock == 0) return true;
            if (!track || !track.FallsEnabled) return false;
            if (!Rescuing)
                return rescueClock > RescueView.EndMs && rescueClock <= RescueView.EndMs + RescueView.GraceMs &&
                    (previous.Rescuing || previous.rescueClock >= rescueClock);
            if (Mathf.Abs(speed) > .01f ||
                !CourseDrop.Open(track.CourseId,distance,rescueClock < 0 ? -1 : 1,-CourseDrop.PostClearance))
                return false;
            return !previous.Rescuing ||
                (Mathf.Sign(rescueClock) == Mathf.Sign(previous.rescueClock) &&
                 Mathf.Abs((int)rescueClock) >= Mathf.Abs((int)previous.rescueClock) &&
                 Mathf.Abs(distance-previous.distance) < .05f);
        }

        public bool Has(byte flag) => (flags & flag) != 0;
        public bool HasFx(byte f) => (fx & f) != 0;
    }

    // A kart driven on another PC: interpolates the received states 100 ms late so it moves smoothly, then draws that pose
    // moved ahead by the delay so it sits where its own PC has it now (bumps and slipstream use it).
    // Late packets are bridged by extrapolating up to 0.2 s more; large errors snap.
    // It is also a body in KartField, so local karts bump into it, draft behind it and aim balloons at it.
    public class RemoteKart : MonoBehaviour, IKartBody
    {
        public Transform body;
        public Transform bubble;
        public Transform[] wheels;
        public TextMesh nameTag;
        public Course03Track course;
        public KartUnity.Garage.GarageRig rig;
        public int raceSlot = -1;
        public float weight = 1f;
        public Material propMaterial;                     // pastel vertex-colour material (Course03Items.material); null = no props
        public const double Delay = .1, MaxExtrapolation = .2;
        readonly List<KartNetState> buffer = new List<KartNetState>();
        Quaternion[] wheelRest;
        Quaternion bodyRest;
        Vector3 bodyRestPos, bodyRestScale = Vector3.one;
        float roll;
        public KartNetState Latest { get; private set; }
        public int Received { get; private set; }
        public int GlidePackets { get; private set; }
        public int DivePackets { get; private set; }
        public int RescuePackets { get; private set; }
        public double LargestGap { get; private set; }

        // Shown heading and speed (Velocity), item props and particle debts.
        float shownHeading, shownSpeed, tagY, driftDebt, boostDebt, flameDebt, windDebt, rainDebt, driftFlameDebt;
        KartReactions reactions;
        readonly KartImpactFx accents = new KartImpactFx();
        float hopAge;
        MeshRenderer tyreContact;
        SkyTideRig gear;
        Transform rocketProp, cloudProp;
        static readonly Color[] TierColor = { Color.white, new Color(.45f, .75f, 1f), new Color(1f, .62f, .25f), new Color(1f, .45f, .85f) };

        // IKartBody: position as drawn here, race order from the newest state.
        public int RaceSlot => raceSlot;
        public Vector3 Position => transform.position;
        public Vector3 Velocity => Quaternion.Euler(0, shownHeading, 0) * Vector3.forward * shownSpeed;
        public float Weight => weight;
        public float Progress => Received == 0 ? -1e4f : !course ? Latest.distance
            : Latest.Has(KartNetState.LapStarted) ? Latest.laps * course.Length + Latest.distance - (Latest.Has(KartNetState.BehindStart) ? course.Length : 0f) : Latest.distance - course.Length;
        public float Station => Latest.distance;
        public float Side => Latest.lateral;
        public bool Rocket => Latest.HasFx(KartNetState.FxRocket);
        RescueView rescueView;
        bool showingRescue;
        public bool Protected => showingRescue || Latest.rescueClock != 0;

        void Awake()
        {
            wheelRest = new Quaternion[wheels?.Length ?? 0];
            for (int i = 0; i < wheelRest.Length; i++) wheelRest[i] = wheels[i].localRotation;
            if (body) { bodyRest = body.localRotation; bodyRestPos = body.localPosition; bodyRestScale = body.localScale; }
            if (Application.isPlaying) KartImpactFx.Prepare();
            if (rig) reactions = new KartReactions(rig, this);
            if (body && course && course.FallsEnabled && CourseDrop.For(course.CourseId).Length > 0)
                rescueView = new RescueView(body,rig ? rig.Driver : 0);
            shownHeading = transform.eulerAngles.y;
            if (nameTag) tagY = nameTag.transform.localPosition.y;
            if (propMaterial)
            {
                rocketProp = Prop("Rocket candy", KartProps.Rocket(), new Vector3(0, .5f, -1.25f));   // same spots as Course03Drive
                cloudProp = Prop("Rain cloud", KartProps.Cloud(), new Vector3(0, 2.7f, 0));
            }
        }

        void OnEnable() { if (!KartField.All.Contains(this)) KartField.All.Add(this); }
        void OnDisable()
        {
            accents.Hide();
            rescueView?.Clear();
            showingRescue = false;
            KartField.All.Remove(this);
        }

        Transform Prop(string name, Mesh mesh, Vector3 at)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false); go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = propMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        public void Push(KartNetState s)
        {
            if (buffer.Count > 0)
            {
                var last = buffer[buffer.Count - 1];
                if (s.time <= last.time) return;                       // out of order
                LargestGap = System.Math.Max(LargestGap, s.time - last.time);
            }
            buffer.Add(s); Latest = s; Received++;
            if (s.HasFx(KartNetState.FxGlide)) GlidePackets++;
            if (s.HasFx(KartNetState.FxDive)) DivePackets++;
            if (s.Rescuing) RescuePackets++;
            if (buffer.Count > 40) buffer.RemoveAt(0);
        }

        public void Show(double hostNow) => Show(hostNow, Time.deltaTime);

        public void Show(double hostNow, float dt)
        {
            if (buffer.Count == 0) return;
            double t = hostNow - Delay;
            KartNetState a = buffer[0], b = buffer[0];
            float k = 0f;
            if (t <= buffer[0].time) a = b = buffer[0];
            else if (t >= buffer[buffer.Count - 1].time)
            {
                a = b = buffer[buffer.Count - 1];
                float ahead = (float)System.Math.Min(t - a.time, MaxExtrapolation);
                Apply(a.Rescuing ? a.position : Present(a.position, a.heading, a.speed, a.distance, a.lateral, ahead), a.heading, a, dt);
                return;
            }
            else
            {
                for (int i = 1; i < buffer.Count; i++)
                    if (buffer[i].time >= t) { a = buffer[i - 1]; b = buffer[i]; k = (float)((t - a.time) / (b.time - a.time)); break; }
            }
            float heading = Mathf.LerpAngle(a.heading, b.heading, k), speed = Mathf.Lerp(a.speed, b.speed, k);
            var shown = k < .5f ? a : b;
            // Prediction onto the road plane would erase the actual fall.
            if (shown.Rescuing)
            {
                if (a.Rescuing && b.Rescuing && Mathf.Sign(a.rescueClock) == Mathf.Sign(b.rescueClock))
                    shown.rescueClock = (short)Mathf.RoundToInt(Mathf.Lerp(a.rescueClock, b.rescueClock, k));
                Apply(Vector3.Lerp(a.position,b.position,k),heading,shown,dt);
                return;
            }
            // The sender supplies drift, spin and bounce yaw. Never synthesize
            // yaw from the spectator's wall clock at the end of a spin.
            shown.slide = Mathf.LerpAngle(a.slide, b.slide, k);
            if (a.contact == b.contact && b.contactPhase >= a.contactPhase)
                shown.contactPhase = (byte)Mathf.RoundToInt(Mathf.Lerp(a.contactPhase, b.contactPhase, k));
            // Interpolate progress, never Euler angles across a 360-degree wrap.
            if (a.HasFx(KartNetState.FxTrick) == b.HasFx(KartNetState.FxTrick) && b.posePhase >= a.posePhase)
                shown.posePhase = (byte)Mathf.RoundToInt(Mathf.Lerp(a.posePhase, b.posePhase, k));
            // A segment spanning a respawn teleport is a snap, not a slide: past 3 m the
            // endpoints are discontinuous, so show the nearer one instead of lerping in a
            // straight line across the infield (Apply's own snap never fires on a sweep).
            bool snapSeg = Vector3.Distance(a.position, b.position) > 3f;
            Vector3 pos = snapSeg ? (k < .5f ? a.position : b.position) : Vector3.Lerp(a.position, b.position, k);
            float shownDist = snapSeg || Mathf.Abs(b.distance - a.distance) >= 50f ? (k < .5f ? a.distance : b.distance) : Mathf.Lerp(a.distance, b.distance, k);
            float shownLat = snapSeg ? (k < .5f ? a.lateral : b.lateral) : Mathf.Lerp(a.lateral, b.lateral, k);
            Apply(Present(pos, heading, speed, shownDist, shownLat, 0f), heading, shown, dt);
        }

        // The smooth pose is 100 ms old; move it ahead along its heading by that delay (plus any extrapolation) so the kart is
        // drawn, bumped and drafted where its own PC has it now. Height follows the road at the new spot.
        Vector3 Present(Vector3 position, float heading, float speed, float distance, float lateral, float extra)
        {
            float lead = (float)Delay + extra;
            Vector3 p = position + Quaternion.Euler(0, heading, 0) * Vector3.forward * (speed * lead);
            if (course)
            {
                float projected = distance + speed * lead;
                float lift = Mathf.Clamp(position.y - course.SurfaceHeight(distance, lateral) - .015f, 0f, 12f);   // match the host height band: never draw a kart kilometres above the road
                // An approaching kart climbs the slope at its predicted station.
                // Hold the lip across the last packet interval, then carry the
                // measured height through the actual jump, glide or drop.
                if (course.Tour && speed > 0)
                {
                    var jump = course.Tour.Jump;
                    var wing = course.Tour.Travel;
                    if (jump.Active && distance <= jump.Lip && projected > jump.Lip - JumpProfile.Run)
                        lift = jump.Height(Mathf.Min(projected, jump.Lip), lateral);
                    if (wing.Flight && distance <= wing.Lip && projected > wing.Lip - TravelProfile.Run)
                        lift = wing.Ramp(Mathf.Min(projected, wing.Lip), lateral);
                }
                p.y = course.SurfaceHeight(projected, lateral) + .015f + lift;
            }
            return p;
        }

        void Apply(Vector3 target, float heading, KartNetState s, float dt)
        {
            if (s.Rescuing)
            {
                float age = RescueView.Age(s.rescueClock);
                if (!showingRescue)
                {
                    accents.Hide();
                    hopAge = 0;
                    reactions?.Reset();
                    if (rig) rig.ResetPose();
                    if (body)
                    {
                        body.SetLocalPositionAndRotation(bodyRestPos,bodyRest);
                        body.localScale = bodyRestScale;
                        rescueView ??= new RescueView(body,rig ? rig.Driver : 0);
                    }
                    gear?.Tick(false,false,0,0,0);
                    if (bubble) bubble.gameObject.SetActive(false);
                    if (rocketProp) rocketProp.gameObject.SetActive(false);
                    if (cloudProp) cloudProp.gameObject.SetActive(false);
                }
                showingRescue = true;
                shownHeading = heading;
                shownSpeed = 0;
                transform.SetPositionAndRotation(target,Quaternion.Euler(0,heading,0));
                rescueView?.Pose(age,s.rescueClock < 0 ? -1 : 1);
                if (course && course.Tour && body) course.Tour.Contact(transform,ref tyreContact,age < RescueView.Seat);
                return;
            }
            if (showingRescue) { rescueView?.Clear(); showingRescue = false; }
            Vector3 now = transform.position;
            float error = Vector3.Distance(now, target);
            Vector3 p = error > 3f ? target : Vector3.Lerp(now, target, 1f - Mathf.Exp(-dt / .035f));
            Vector3 forward = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            Vector3 normal = course ? course.SurfaceNormal(s.distance, s.lateral) : Vector3.up;   // pitch and roll follow the hill road
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal));
            if(course && course.Tour && body)
            {
                // Compare the original packet with its own road section. The
                // predicted point may already be uphill of that section.
                float surface=course.SurfaceHeight(s.distance,s.lateral)+course.Tour.Jump.Height(s.distance,s.lateral)
                    +course.Tour.Travel.Ramp(s.distance,s.lateral);
                course.Tour.Contact(transform,ref tyreContact,s.HasFx(KartNetState.FxGlide) || s.position.y>surface+.41f);
            }
            shownHeading = heading; shownSpeed = s.speed;
            roll += s.speed * dt / .247f * Mathf.Rad2Deg;
            for (int i = 0; i < wheelRest.Length; i++) wheels[i].localRotation = wheelRest[i] * Quaternion.AngleAxis(roll, Vector3.right);
            var motion = (KartReactions.Motion)s.posture;
            var impact = KartImpact.Decode(s.contact, s.contactPhase);
            if (rig)
            {
                if (rig.Hover)
                    rig.Hover.SetState(s.Has(KartNetState.Boosting), s.Has(KartNetState.Drifting), s.DriftTier,
                        s.HasFx(KartNetState.FxDive), (motion & (KartReactions.Motion.Air | KartReactions.Motion.Hop)) != 0 ||
                        s.HasFx(KartNetState.FxGlide | KartNetState.FxTrick));
                rig.Tick((motion & KartReactions.Motion.Stalled) != 0 ? 6 : s.speed, s.steer / 100f, dt);
                reactions.Step(new KartReactions.Frame {
                    motion = motion, speed = s.speed, steer = s.steer / 100f, boosting = s.Has(KartNetState.Boosting),
                    drifting = s.Has(KartNetState.Drifting), driftTier = s.DriftTier, gliding = s.HasFx(KartNetState.FxGlide),
                    wet = s.HasFx(KartNetState.FxDive), trick = s.HasFx(KartNetState.FxTrick),
                    landing = !s.HasFx(KartNetState.FxTrick) && s.posePhase != 0, impact = impact
                }, dt);
            }
            accents.Show(transform, impact);
            if (body && (gear!=null || s.HasFx(KartNetState.FxGlide | KartNetState.FxDive)))
            {
                if (gear==null) gear=new SkyTideRig(body,bodyRestPos,bodyRest,bodyRestScale);
                gear.Tick(s.HasFx(KartNetState.FxGlide),s.HasFx(KartNetState.FxDive),s.speed,s.steer/100f,dt);
            }
            hopAge = (motion & KartReactions.Motion.Hop) != 0 ? Mathf.Min(.2f, hopAge + dt) : 0;
            Quaternion turn = Quaternion.identity;
            Vector3 scale = Vector3.one;
            if (s.HasFx(KartNetState.FxTrick))
                KartTrickPose.Spin(s.HasFx(KartNetState.FxTrickRoll) ? 2 : 1, s.HasFx(KartNetState.FxTrickRight) ? 1 : -1, s.posePhase / 255f, out turn, out scale);
            else if (s.posePhase != 0) scale = KartTrickPose.Squash(s.posePhase / 255f);
            if (body)
            {
                body.localRotation = turn * Quaternion.Euler(0, s.slide, 0) * bodyRest;
                var at = bodyRestPos + Vector3.up * (.22f * Mathf.Sin(hopAge / .2f * Mathf.PI));
                body.localPosition = at + KartTrickPose.PivotOffset(turn, at);
                body.localScale = Vector3.Scale(bodyRestScale, scale);
            }
            if (bubble && bubble.gameObject.activeSelf != s.Has(KartNetState.Shield)) bubble.gameObject.SetActive(s.Has(KartNetState.Shield));
            Effects(s, dt);
            if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
        }

        // Props and particles from the shown state: rocket candy + flame, rain cloud + rain, drift sparks by tier,
        // boost puffs and slipstream wind. Contact strokes follow the sender's impact phase.
        void Effects(KartNetState s, float dt)
        {
            bool rocket = s.HasFx(KartNetState.FxRocket), cloud = s.HasFx(KartNetState.FxCloud);
            if (rocketProp && rocketProp.gameObject.activeSelf != rocket) rocketProp.gameObject.SetActive(rocket);
            if (cloudProp)
            {
                if (cloudProp.gameObject.activeSelf != cloud) cloudProp.gameObject.SetActive(cloud);
                if (cloud) cloudProp.localPosition = new Vector3(0, 2.7f + .1f * Mathf.Sin(Time.time * 3f), 0);
                if (nameTag) { var t = nameTag.transform.localPosition; t.y = tagY + (cloud ? 1.1f : 0f); nameTag.transform.localPosition = t; }   // keep the tag above the cloud
            }
            if (dt <= 0f || !Course03Fx.material) return;

            Vector3 fwd = transform.forward, right = transform.right, vel = Velocity;
            bool drifting = s.Has(KartNetState.Drifting);
            int tier = drifting ? s.DriftTier : 0;
            for (int n = Due(ref driftDebt, drifting && !rig?.Hover ? (tier > 0 ? 90f : 30f) : 0f, dt); n > 0; n--)
            {
                float side = Random.value < .5f ? -1f : 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f)),
                    -fwd * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + right * side * Random.Range(.2f, 1.2f),
                    TierColor[tier], tier > 0 ? .34f + .06f * tier : .16f, tier > 0 ? .3f : .2f);
            }
            // Drift flames at tier 2+ (orange) / tier 3 (pink), matching the local kart.
            for (int n2 = Due(ref driftFlameDebt, drifting && tier >= 2 && !rig?.Hover ? (tier >= 3 ? 54f : 36f) : 0f, dt); n2 > 0; n2--)
            {
                float side = Random.value < .5f ? -1f : 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .14f, -.88f)),
                    vel * .55f - fwd * Random.Range(5f, 9f) + Vector3.up * Random.Range(.5f, 1.5f) + right * side * Random.Range(.2f, .8f),
                    TierColor[tier], Random.Range(.42f, tier >= 3 ? .68f : .54f), tier >= 3 ? .52f : .44f, -0.5f);
            }
            for (int n = Due(ref boostDebt, s.Has(KartNetState.Boosting) && !drifting && !rocket && !rig?.Hover ? 40f : 0f, dt); n > 0; n--)
            {
                float side = Random.value < .5f ? -1f : 1f;
                Course03Fx.Emit(transform.TransformPoint(new Vector3(side * .55f, .12f, -.85f)),
                    -fwd * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(.8f, 2.2f) + right * side * Random.Range(.2f, 1.2f),
                    new Color(1f, .78f, .35f), .5f, .32f);
            }
            for (int n = Due(ref flameDebt, rocket ? 55f : 0f, dt); n > 0; n--)   // short flame: the dots keep most of the kart's speed
                Course03Fx.Emit(transform.TransformPoint(new Vector3(Random.Range(-.1f, .1f), .5f, -1.85f)), vel * .65f - fwd * Random.Range(2f, 4f) + Random.insideUnitSphere * .6f,
                    Random.value < .5f ? new Color(1f, .45f, .66f) : new Color(1f, .7f, .3f), Random.Range(.28f, .42f), .24f, -1f);
            for (int n = Due(ref windDebt, s.HasFx(KartNetState.FxDraft) ? 25f : 0f, dt); n > 0; n--)
                Course03Fx.Emit(transform.TransformPoint(new Vector3(Random.Range(-1f, 1f), Random.Range(.3f, 1.3f), 2.2f)), vel - fwd * Random.Range(14f, 20f),
                    new Color(.8f, .9f, 1f, .6f), .12f, .25f, 0f);
            for (int n = Due(ref rainDebt, cloud ? 40f : 0f, dt); n > 0; n--)   // drops keep up with the kart so the rain stays under the cloud
                Course03Fx.Emit(transform.position + new Vector3(Random.Range(-.8f, .8f), 2.45f, Random.Range(-.6f, .6f)), vel + Vector3.down * 5f, new Color(.55f, .7f, 1f), .14f, .4f, 4f);
        }

        // Whole particles due this frame at `rate` per second; the fraction carries over.
        static int Due(ref float debt, float rate, float dt)
        {
            if (rate <= 0f) { debt = 0f; return 0; }
            debt += rate * dt;
            int n = (int)debt; debt -= n;
            return Mathf.Min(n, 6);
        }
    }
}
