using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        const float ItemBuffer = .14f;
        float keyAge, keyDirection, keyFloor, reverseDelay;
        float spinFrom, spinTarget, spinDurationHit;
        bool waitingToUse;
        int phoneItemPresses;   // queued phone item taps: each tap spends one press in Drive, so two taps in one frame are not collapsed to one

        void ResetHandling()
        {
            ResetFeedback();
            keyAge = keyDirection = reverseDelay = spinAngle = spinDurationHit = spinFrom = spinTarget = 0;
            waitingToUse = driftWasHeld = itemWasHeld = false; phoneItemPresses = 0;
        }

        // Keep the driver's line through forks. Only soften an outward input and
        // add a small return near a boundary, never steer through the next bend.
        float AssistAtEdge(float turn, float asphalt, SideRoute cut)
        {
            if ((course.HasFork && HillFork.Active(Distance)) ||
                (cut.Enabled && cut.Side * Lateral > 0 && Distance >= cut.Start - 7f && Distance <= cut.End + 3f))
                return turn;
            float edge = Min(asphalt, course.HasLedges ? course.HalfWidth(Distance) - .85f :
                course.Fenced(Distance) ? FencedLimit : OffRoadLimit);
            float side = Sign(Lateral), offset = Abs(Lateral);
            if (offset < edge - 1.65f || turn * side <= -.36f) return turn;
            Vector3 forward = course.Forward(Distance);
            Vector3 aim = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            if (Vector3.Dot(forward, aim) < .2f) return turn;
            float outward = side * Vector3.Dot(aim, Vector3.Cross(Vector3.up, forward).normalized) * Speed;
            float risk = InverseLerp(edge - 1.4f, edge, offset + Clamp(outward * .24f, -1.5f, .9f));
            float corrected = Lerp(turn * side, -.36f, risk);
            return side * Min(turn * side, corrected);
        }

        // Average the linear turn-in ramp over this time step. Tapping for 50 ms
        // changes the heading equally at 30 and 144 Hz. The first step still
        // turns, a countersteer bites sooner, and release has no tail.
        float KeyTurn(float steer, bool digital, float dt)
        {
            if (!digital || steer == 0 || dt <= 0)
            {
                keyDirection = keyAge = 0;
                return steer;
            }
            float sign = Sign(steer);
            if (keyDirection != sign)
            {
                keyFloor = keyDirection == 0 ? .30f : .56f;
                keyDirection = sign;
                keyAge = 0;
            }
            float ramp = keyFloor > .5f ? .066f : Lerp(.068f, .112f, InverseLerp(7, 24, Abs(Speed)));
            float left = ramp - keyAge;
            // Keep aging through lock. Otherwise the speed-dependent ramp can
            // catch the frozen timer again while a key is continuously held.
            keyAge = Min(keyAge + dt, .2f);
            if (left <= 0) return steer;
            float moving = Min(left, dt);
            float deficit = (1 - keyFloor) * moving * (left - .5f * moving) / (ramp * dt);
            return steer * (1 - deficit);
        }

        // A press while Slot 1 is rolling stops the roulette at once, as the loading/codex tip
        // promises: the item locks and is used in the same step. A press edge belongs only to
        // the item already rolling or held; a held button cannot consume more charges,
        // nor carry over to the next box.
        void AdvanceItem(bool pressed, float dt)
        {
            bool wasRolling = Rolling;
            // A stall (respawn/start) eats the press like a freeze: consuming Dash/Rocket here would
            // kick Speed through the stall and void its penalty.
            if (frozen || Stalled) waitingToUse = false;
            else if (pressed)
            {
                if (!Rolling) UseItem();
                else if (rollRemaining <= ItemBuffer + .00001f) waitingToUse = true;
                else if (humanInput && rollRemaining < RollDuration * .55f) { rollRemaining = .01f; waitingToUse = true; }   // press stops the roulette and uses the locked item at once (W16-3), on top of the remote fast-forward
            }
            if (!wasRolling) return;
            if (rollRemaining > .00001f && (rollRemaining -= dt) > .00001f) return;
            rollRemaining = 0;
            CurrentItem = pendingItem != Course03Item.None ? pendingItem : OfflineRoll();
            dashCharges = CurrentItem == Course03Item.TripleDash ? 3 : 0;
            pendingItem = Course03Item.None;
            OnSlotLocked(1, CurrentItem);
            if (!waitingToUse) { Cue(KartCue.Ready); return; }
            waitingToUse = false;
            UseItem();
        }

        // Returns the time-averaged speed for displacement while braking.
        // Keep the exact end speed for the velocity seen by the next kart.
        float Accelerate(float throttle, bool stopOnly, float cap, float power, float dt)
        {
            if (throttle >= 0 || Spinning) reverseDelay = 0;
            if (throttle < 0 && !Spinning)
            {
                float pressure = -throttle;
                if (Speed > 0)
                {
                    float before = Speed;
                    float brake = Lerp(5, 28, pressure);
                    float stoppedAfter = before / brake;
                    Speed = Max(0, before - brake * dt);
                    if (Speed == 0) reverseDelay = Max(0, .105f - (dt - stoppedAfter));
                    return .5f * (before + Speed) * (dt > 0 ? Min(1, stoppedAfter / dt) : 1);
                }
                if (stopOnly) { Speed = MoveTowards(Speed, 0, 28 * dt); return Speed; }
                // Holding brake after a stop engages reverse. Starting in
                // reverse from rest is immediate, including after a reset.
                if (reverseDelay > 0)
                {
                    float wait = Min(dt, reverseDelay);
                    reverseDelay -= wait;
                    dt -= wait;
                }
                Speed = MoveTowards(Speed, -4.5f * pressure, power * dt);
                return Speed;
            }
            float target = cap * throttle;
            float accel = throttle > 0 ? power : 5f;
            if (throttle > 0 && Speed >= 0 && Speed < 10f && !Airborne)
                accel *= 1 + .20f * (1 - SmoothStep(0, 1, Speed / 10f));
            if (Boosting && !frozen && (!Clouded || Rocket)) { target = cap; accel = 16f; }   // frozen (paused online / countdown): coast down on inertia, never accelerate on boost
            if (Clouded && Speed > cap) accel = Max(accel, 14f);
            if (Spinning) { target = 0; accel = 14f; }
            if (Stalled) { target = 0; accel = Mathf.Max(accel, 14f); }   // a boost already active must not override the stall target either
            Speed = MoveTowards(Speed, target, accel * dt);
            return Speed;
        }

        // Finish an integral number of turns even when a hit lasts 1.2 s.
        // A second hit continues from the displayed heading, not from zero.
        void StepSpin(float dt)
        {
            spinRemaining = Max(0f, spinRemaining - dt);
            if (spinRemaining < .00001f) { spinRemaining = spinAngle = spinDurationHit = spinFrom = spinTarget = 0; return; }
            if (spinDurationHit <= .00001f)
            {
                // Adopted spin (takeover sets only spinRemaining): aim at the next whole turns
                // from the displayed angle so the finish still lands on an integral rotation.
                spinDurationHit = spinRemaining;
                spinFrom = spinAngle;
                spinTarget = Round((spinFrom + 720f * spinRemaining) / 360f) * 360f;
                if (spinTarget <= spinFrom) spinTarget += 360f;
            }
            float t = 1 - spinRemaining / spinDurationHit;
            spinAngle = Lerp(spinFrom, spinTarget, t * (1 + t * (1 - t)));
        }
    }
}
