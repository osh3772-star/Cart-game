using UnityEngine;
using KartUnity.Audio;

namespace KartUnity.Courses
{
    // Jump trick: a trick input close to a takeoff (springboard, glider lip, forest drop) spins the kart in
    // the air, and landing it gives a landing boost.
    //
    // Trick inputs, all through TriggerJumpTrick(flickDir):
    //   phone shake/flick at least `shakeThreshold` G with gravity removed (controller.html sends it, Course03PhonePad
    //   compares), a quick swipe up on the phone's pedals or background, the drift/jump button (Space / RB / the phone's
    //   drift button), and the online bots, which press drift in the air.
    // Window: an input up to TrickLead s before the takeoff (held over the lip) or up to TrickLate s after it.
    // Anywhere else, flat road included, an input does nothing (a drift press there is only the usual hop).
    //
    // Show: only `body`, the visual pivot, turns and scales. The kart's own transform, which the track, bumps and items
    // use, never does. A sideways flick rolls the kart that way; up, a swipe or a button spins it flat. Both the spin and
    // the landing squash end on exactly the rest pose (KartTrickPose returns identity / one at the end).
    public partial class Course03Drive
    {
        [Header("Jump trick")]
        [Tooltip("Phone shake strength (G, gravity removed) that counts as a trick flick. 1.8-2.2 feels right on most phones.")]
        [Range(1f, 4f)] public float shakeThreshold = 2f;
        [Tooltip("Seconds after a trick input before another one counts (stops one shake from counting twice).")]
        [Range(0f, 1f)] public float trickCooldown = .3f;

        public const float TrickLead = .15f, TrickLate = .35f, LandingBoostSeconds = .8f;

        // A trick started in a jump's window (direction of the flick, screen axes) / was landed (the landing boost is on).
        public event System.Action<Course03Drive, Vector2> TrickStarted;
        public event System.Action<Course03Drive> TrickLanded;

        public int CleanLandings { get; private set; }   // tricks landed (boost paid)
        public int Tricks { get; private set; }          // tricks started in a window
        public int TrickInputs { get; private set; }     // trick inputs that counted (after the cooldown), wherever they came
        // What other PCs draw: 0 none, 1 flat spin, 2 roll; sign +1 right / clockwise from above.
        public int TrickKind => trickPlay >= 0f ? trickKind : 0;
        public int TrickSign => trickSign;
        public float TrickProgress => trickPlay < 0f ? 0f : Mathf.Clamp01(trickPlay / spinDuration);
        public float TouchdownProgress => landPlay < 0f ? 0f : Mathf.Clamp01(landPlay / KartTrickPose.SquashSeconds);
        float spinDuration = KartTrickPose.SpinSeconds;
        // Audits: the trick's part of the body pose right now, and the body's rest pose.
        public Quaternion TrickTurn { get; private set; } = Quaternion.identity;
        public Vector3 TrickScale { get; private set; } = Vector3.one;
        public Quaternion BodyRestRotation => bodyRest;
        public Vector3 BodyRestScale => bodyRestScale;
        public Vector3 BodyRestPosition => bodyRestPos;
        public float BoostTime => boostRemaining;

        bool trick;
        float trickInputAt = -99f, takeoffAt = -99f, trickPlay = -1f, landPlay = -1f, trickPoseSimTime = -99f;
        Vector2 trickInputDir;
        int trickKind, trickSign = 1;
        static readonly Color[] Pastel =
        {
            new Color(1f, .72f, .84f), new Color(.68f, .92f, .82f), new Color(1f, .93f, .55f), new Color(.78f, .74f, 1f), new Color(.66f, .86f, 1f),
        };

        void ClearTrick()
        {
            StopTrick();
            Tricks = TrickInputs = CleanLandings = 0;
        }

        // Drops a trick in progress (also when a CPU takes over a kart mid-race); the counters stay.
        void StopTrick()
        {
            trick = false;
            trickInputAt = takeoffAt = -99f;
            trickPlay = landPlay = -1f;
            TrickTurn = Quaternion.identity; TrickScale = Vector3.one;
        }

        // Any trick input. It only arms: the window at a takeoff decides (see the top of this file).
        public void TriggerJumpTrick(Vector2 flickDir)
        {
            if (Rescuing || SimTime - trickInputAt < trickCooldown) return;
            trickInputAt = SimTime;
            trickInputDir = flickDir;
            TrickInputs++;
        }

        // Called every step after the kart moved. `press` is a fresh drift/jump press, `steer` leans its direction.
        void Trick(bool wasFlying, bool press, float steer)
        {
            if (press) TriggerJumpTrick(new Vector2(Mathf.Abs(steer) > .5f ? Mathf.Sign(steer) : 0f, 1f));
            if (Airborne)
            {
                if (!wasFlying) takeoffAt = SimTime;
                // A handoff can start mid-flight with both timestamps unset.
                // The two sentinel values must never count as a matched input.
                if (!trick && !Spinning && takeoffAt >= 0f && trickInputAt >= 0f &&
                    trickInputAt >= takeoffAt - TrickLead && trickInputAt <= takeoffAt + TrickLate)
                    StartTrick(trickInputDir);
                return;
            }
            if (wasFlying)
            {
                trickPlay = -1f;
                TrickTurn = Quaternion.identity;
                if (trick && !Spinning && Speed > 0f) LandTrick();
            }
            trick = false;
        }

        void StartTrick(Vector2 dir)
        {
            trick = true;
            Tricks++;
            Cue(KartCue.Trick);
            bool roll = Mathf.Abs(dir.x) > .2f && Mathf.Abs(dir.x) > .6f * Mathf.Abs(dir.y);
            trickKind = roll ? 2 : 1;
            trickSign = dir.x < 0f ? -1 : 1;
            // Preserve the input window even on short jumps. Finish a late
            // roll before tyre contact, including a 30 Hz presentation frame.
            float remaining = 1f;
            if (flight > 0f)
            {
                float v = course.Tour.Jump.Kick;
                remaining = (v + Mathf.Sqrt(v*v + 2f*FallGravity*launchHeight)) / FallGravity - flight;
            }
            else if (fallSpeed > 0f) remaining = Mathf.Sqrt(6f/FallGravity) - fallSpeed/FallGravity;
            spinDuration = Mathf.Clamp(remaining - 1f/30f, .09f, KartTrickPose.SpinSeconds);
            trickPlay = 0f;
            Vector3 at = transform.position + Vector3.up * .9f;
            foreach (var color in Pastel) Course03Fx.Burst(at, color, 5, 3.4f, .3f, .55f, 1.6f, 2.5f);
            if (humanInput)
            {
                KartAudio.PlaySfx(KartAudio.Clips?.kartTrick, 0.80f, 1.04f, 0.04f);
                stateSent = -1f;   // refresh the counter for older phone clients
            }
            else KartAudio.PlaySfxWorld(KartAudio.Clips?.kartTrick, transform.position, 0.5f);
            TrickStarted?.Invoke(this, dir);
        }

        void LandTrick()
        {
            CleanLandings++;
            trickPlay = -1f;   // the spin never survives wheel contact; only the squash plays from here
            Boost(LandingBoostSeconds, topSpeed * .2f, 4f);
            fovKick = Mathf.Max(fovKick, 6f);
            landPlay = 0f;
            Course03Fx.Burst(transform.position + Vector3.up * .3f, StarColor, 10, 3f, .3f, .4f, 1.5f, 6f);
            if (humanInput)
            {
                if (forestChain != 3 && flashUntil <= Time.time) Flash(KartUnity.Game.GameLoc.T("착지 부스트!", "着地ブースト！"), StarColor, .65f);   // course10's third landing in a row shows its own award
                KartAudio.PlaySfx(KartAudio.Clips?.boostMini, 0.85f, 1.08f, 0.03f);
            }
            TrickLanded?.Invoke(this);
        }

        // The trick's share of the body pose this frame; identity and one when nothing plays.
        void AdvanceTrickPose(float dt)
        {
            Quaternion turn = Quaternion.identity;
            Vector3 scale = Vector3.one;
            if (trickPlay >= 0f)
            {
                trickPlay += dt;
                if (trickPlay >= spinDuration) trickPlay = -1f;
                else KartTrickPose.Spin(trickKind, trickSign, TrickProgress, out turn, out scale);
            }
            if (landPlay >= 0f)
            {
                landPlay += dt;
                if (landPlay >= KartTrickPose.SquashSeconds) landPlay = -1f;
                else scale = Vector3.Scale(scale, KartTrickPose.Squash(landPlay / KartTrickPose.SquashSeconds));
            }
            TrickTurn = turn;
            TrickScale = scale;
        }

        // Applies the trick pose to `body` after the driving step posed it (called from UpdateRumble, the
        // last step of Update). Idle (no spin or squash playing) leaves the body exactly as posed.
        void ApplyTrickPoseToBody()
        {
            if (!body || (trickPlay < 0f && landPlay < 0f)) return;
            if (SimTime == trickPoseSimTime) return;   // no Drive step since the last application (paused)
            trickPoseSimTime = SimTime;
            float shake = wobble * Mathf.Exp(-wobbleTime * 6f) * Mathf.Sin(wobbleTime * 38f);
            VisualYaw = slide + spinAngle + shake;   // keep the sent yaw equal to the yaw just applied
            body.localRotation = TrickTurn * Quaternion.Euler(0f, slide + spinAngle + shake, 0f) * bodyRest;
            Vector3 at = body.localPosition;
            body.localPosition = at + KartTrickPose.PivotOffset(TrickTurn, at);
            body.localScale = Vector3.Scale(body.localScale, TrickScale);
        }
    }

    // The trick's pose curves, shared by local karts and karts drawn from other PCs (RemoteKart).
    public static class KartTrickPose
    {
        public const float SpinSeconds = .45f, SquashSeconds = .3f;
        static readonly Vector3 Pivot = new Vector3(0f, .55f, 0f);   // turn about the middle of kart and driver, not the wheels

        // A Hermite turn with continuous angular velocity and a soft stop.
        // kind 1: flat spin about up; kind 2: barrel roll about forward. sign +1 right.
        public static void Spin(int kind, int sign, float t, out Quaternion turn, out Vector3 scale)
        {
            t = Mathf.Clamp01(t);
            float angle = 360f * t * (1f + t - t * t) * sign;
            turn = kind == 2 ? Quaternion.AngleAxis(-angle, Vector3.forward) : kind == 1 ? Quaternion.AngleAxis(angle, Vector3.up) : Quaternion.identity;
            float pop = Mathf.Sin(t * Mathf.PI);
            scale = new Vector3(1f + .10f * pop, 1f + .18f * pop, 1f + .10f * pop);
        }

        // t 0..1 after touchdown: squashed flat, then springs back and settles on exactly one.
        public static Vector3 Squash(float t)
        {
            t = Mathf.Clamp01(t);
            float wave = Mathf.Cos(t * Mathf.PI * 2.5f) * (1f - t) * (1f - t);
            return new Vector3(1f + .14f * wave, 1f - .24f * wave, 1f + .14f * wave);
        }

        // Move the body so `turn` happens about Pivot instead of the body's own origin.
        // No turn gives exactly zero, so the rest position is not nudged by rounding.
        public static Vector3 PivotOffset(Quaternion turn, Vector3 restPosition) =>
            turn.x == 0f && turn.y == 0f && turn.z == 0f ? Vector3.zero : Pivot + turn * (restPosition - Pivot) - restPosition;
    }
}
