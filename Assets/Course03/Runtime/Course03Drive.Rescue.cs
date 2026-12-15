using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        public bool Rescuing => rescueSide != 0;
        public bool Protected => Rescuing || rescueGuard > 0;
        public RescuePhase Rescue => Rescuing ? RescueView.Phase(rescueAge) : RescuePhase.Driving;
        public int Falls { get; private set; }
        // Signed elapsed milliseconds plus one. Zero is normal driving.
        public short RescueClock => Rescuing
            ? (short)(rescueSide * Min(RescueView.EndMs, 1 + RoundToInt(rescueAge * 1000)))
            : rescueGuard > 0 ? (short)(RescueView.EndMs + CeilToInt(rescueGuard * 1000)) : (short)0;
        int rescueSide;
        float rescueAge, rescueGuard, launchYaw, returnYaw;
        V brink, runout, home, along, outward;
        RescueView rescueView;

        void ResetRescue()
        {
            rescueView?.Clear();
            rescueSide = 0;
            rescueAge = rescueGuard = 0;
        }

        // The race sim projects the kart onto a spline and clamps at the rails.
        // Check for loss of support *before* that clamp. The kart's centre
        // must pass the painted lip, not just put an outside tyre on it.
        bool LeaveRoad(float previous, float lateral, ref float limit, float dt)
        {
            int side = lateral < 0 ? -1 : 1;
            foreach (var edge in CourseDrop.For(course.CourseId))
            {
                if (side != edge.Side) continue;
                if (course.HasFork && edge.Contains(Distance,side,12))
                {
                    // The pasture's open grass apron narrows into two fence ends.
                    float past = Max(edge.Start-Distance,Distance-edge.End);
                    limit = Min(limit, FencedLimit + .26f*Max(0,past));
                }
                if (!course.FallsEnabled && edge.Contains(Distance,side,1))
                {
                    limit = Min(limit, course.HalfWidth(Distance) - .7f);
                    return false;
                }
                if (!edge.Contains(Distance,side,-CourseDrop.PostClearance)) continue;
                if (frozen || Protected || Submerged || Airborne) return false;
                float rim = course.HalfWidth(Distance) + CourseDrop.Shoulder;
                limit = rim;
                if (Abs(lateral) <= rim) return false;
                // Real movement may cross both the bevel and an end post in
                // one substep. Only count crossings inside the open interval.
                float fraction = InverseLerp(Lateral*side,lateral*side,rim);
                float crossed = Lerp(previous,Distance,fraction);
                if (!edge.Contains(crossed,side,-CourseDrop.PostClearance)) return false;
                Distance = crossed;
                segment = FloorToInt(Distance / course.Length * course.Count);
                UpdateLap(previous,Distance,dt);
                BeginRescue(edge,stepVelocity);
                return true;
            }
            return false;
        }

        void BeginRescue(CourseDrop edge, V velocity)
        {
            Falls++;
            rescueSide = edge.Side;
            rescueAge = 0;
            along = V.ProjectOnPlane(course.Forward(Distance),V.up).normalized;
            outward = V.Cross(V.up,along) * rescueSide;
            launchYaw = heading;
            returnYaw = Atan2(along.x,along.z)*Rad2Deg;
            Lateral = rescueSide * (course.HalfWidth(Distance) + CourseDrop.Shoulder);
            brink = course.Sample(Distance) + outward*Abs(Lateral);
            brink.y = course.SurfaceHeight(Distance,Lateral)+.015f;
            home = course.Sample(Distance);
            home.y = course.SurfaceHeight(Distance,0)+.015f;
            // Retain momentum, limiting travel near the far post. The fall
            // itself is ballistic with the same gravity as the forest jumps.
            float forward = Clamp(V.Dot(velocity,along)*.16f, Max(-2,edge.Start+1-Distance), Min(3.2f,edge.End-1-Distance));
            runout = along*forward + outward*Clamp(.9f+.13f*V.Dot(velocity,outward),1.5f,2.35f);

            ResetHandling();
            StopTrick();
            fallSpeed = flight = launchHeight = glideHeight = lift = waterDepth = 0;
            boostRemaining = spinRemaining = cloudRemaining = rocketRemaining = shieldRemaining = stallRemaining = dragTime = 0;
            driftCharge = slipCharge = wrongWaySeconds = Speed = SteerInput = steeringVisual = 0;
            Drifting = Drafting = pageDraft = enteredTrail = closeShave = false;
            forestChain = 0;
            stepVelocity = bumpVelocity = V.zero;
            lastPad = -1;
            bendLook = crestLook = horizonRoll = 0;
            if (bubble) bubble.gameObject.SetActive(false);
            Props();
            gear?.Tick(false,false,0,0,0);
            if (tyreContact) tyreContact.enabled = false;
            if (body)
            {
                body.localScale = bodyRestScale;
                body.SetLocalPositionAndRotation(bodyRestPos,bodyRest);
                if (body.TryGetComponent(out KartUnity.Garage.GarageRig garage)) garage.ResetPose();
                rescueView ??= new RescueView(body,driverIndex);
            }
            PoseRescue();
        }

        static float CarryFraction(float t) => SmoothStep(0,1,InverseLerp(RescueView.Latch+.11f,RescueView.Drop,t));

        void PoseRescue()
        {
            float t = rescueAge;
            float u = Clamp01(t/RescueView.Fall);
            float carry = CarryFraction(t);
            V p = V.Lerp(brink+runout*(u*(2-u)),home,carry);
            if (t < RescueView.Fall)
                p.y = brink.y - .5f*FallGravity*t*t;
            else
            {
                float liftOff = SmoothStep(0,1,InverseLerp(RescueView.Latch-.06f,RescueView.Carry+.21f,t));
                float lower = SmoothStep(0,1,InverseLerp(RescueView.Drop-.35f,RescueView.Drop+.34f,t));
                float low = brink.y - .5f*FallGravity*RescueView.Fall*RescueView.Fall;
                // A short follow-through under the claw before it bears weight.
                float catchUp = InverseLerp(RescueView.Fall, RescueView.Latch, t);
                low -= .34f * (1 - Pow(1 - catchUp, 3));
                p.y = Lerp(Lerp(low,home.y+1.19f,liftOff)+.48f*Sin(PI*carry),home.y,lower);
            }
            heading = LerpAngle(launchYaw,returnYaw,SmoothStep(0,1,u));
            var normal = V.Slerp(V.up,course.SurfaceNormal(Distance,0),SmoothStep(0,1,InverseLerp(RescueView.Drop,RescueView.Seat,t)));
            var direction = Quaternion.Euler(0,heading,0)*V.forward;
            transform.SetPositionAndRotation(p,Quaternion.LookRotation(V.ProjectOnPlane(direction,normal),normal));
            Lateral = V.Dot(p-home,outward)*rescueSide;
            rescueView?.Pose(t,rescueSide);
            if (tyreContact) tyreContact.enabled = t >= RescueView.Seat;
        }

        void StepRescue(KartSlotInput input, float dt)
        {
            if (LapStarted) Timer += dt;
            driftWasHeld = input.drift;
            itemWasHeld = input.item;
            float before = rescueAge;
            rescueAge += dt;
            if (before < RescueView.Latch && rescueAge >= RescueView.Latch) Cue(KartCue.Lift);
            if (before < RescueView.Seat && rescueAge >= RescueView.Seat) Cue(KartCue.Land);
            if (rescueAge < RescueView.End) { PoseRescue(); return; }
            ResetRescue();
            rescueGuard = RescueView.Grace;
            immunity = Max(immunity,rescueGuard);
            Lateral = 0;
            heading = returnYaw;
            Speed = frozen ? 0 : 5.5f;
            stepVelocity = along*Speed;
            var normal = course.SurfaceNormal(Distance,0);
            transform.SetPositionAndRotation(home,Quaternion.LookRotation(V.ProjectOnPlane(along,normal),normal));
            ApplyVisuals(0,0);
        }

        // Called when a remote driver disconnects. Never adopt the underwater
        // or airborne transform as a normal grounded CPU spawn.
        public void ResumeRescue(short clock)
        {
            if (clock == 0 || !course.FallsEnabled) return;
            if (!RescueView.InFlight(clock))
            {
                int remaining = clock - RescueView.EndMs;
                if (remaining > 0 && remaining <= RescueView.GraceMs)
                {
                    rescueGuard = remaining * .001f;
                    immunity = Max(immunity,rescueGuard);
                }
                return;
            }
            foreach (var edge in CourseDrop.For(course.CourseId))
            {
                if (!edge.Contains(Distance,clock < 0 ? -1 : 1)) continue;
                var last = transform.position;
                BeginRescue(edge,V.zero);
                rescueAge = RescueView.Age(clock);
                // Reconstruct the sender's horizontal momentum from its last
                // sample. Otherwise a takeover jumps sideways under the claw.
                float u = Clamp01(rescueAge / RescueView.Fall);
                float carry = CarryFraction(rescueAge);
                float weight = u * (2-u) * (1-carry);
                if (weight > .001f)
                {
                    var offset = V.ProjectOnPlane(last - V.Lerp(brink,home,carry),V.up);
                    runout = V.ClampMagnitude(offset / weight,4);
                }
                float yawWeight = 1-SmoothStep(0,1,u);
                if (yawWeight > .001f)
                    launchYaw = returnYaw + DeltaAngle(returnYaw,launchYaw)/yawWeight;
                PoseRescue();
                return;
            }
        }

        void RescueCamera(float blend)
        {
            // Keep the lens just outside the opening while the driver is below
            // deck, then ease back to the standard chase framing before release.
            float u = SmoothStep(0,1,InverseLerp(RescueView.Drop-.11f,RescueView.End,rescueAge));
            float into = SmoothStep(0,1,InverseLerp(0,RescueView.Fall,rescueAge));
            var p = transform.position;
            V target = p - along*Lerp(3.42f,4.8f,u) + outward*((1-u)*.59f*cameraMotion);
            target.y = Max(home.y+1.22f,p.y+Lerp(1.78f,2.45f,u));
            V look = p + V.up*Lerp(1.07f,.92f,u) + along*Lerp(1.1f*(1-into),3.7f,u);
            cameraBase = V.Lerp(cameraBase,target,1-Pow(Clamp01(1-blend),1.85f));
            var cam = chaseCamera.transform;
            cam.position = cameraBase;
            cam.rotation = Quaternion.Slerp(cam.rotation,Quaternion.LookRotation(look-cameraBase),Clamp01(blend*2.45f));
            float lens = Lerp(64, Lerp(53,61,u), cameraMotion);
            chaseCamera.fieldOfView = Lerp(chaseCamera.fieldOfView,lens,blend);
        }
    }
}
