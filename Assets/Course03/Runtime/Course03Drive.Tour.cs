using UnityEngine;
using KartUnity.Audio;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        public int CleanLandings { get; private set; }
        public int StarGates { get; private set; }
        public int CourseHits { get; private set; }
        public bool Slowed => dragTime>0;
        float flight, launchHeight, trickTime, dragTime, immunity;
        bool trick;
        int passedGates;

        void ClearCourseEffects()
        {
            ResetHandling();
            flight=launchHeight=trickTime=dragTime=immunity=0;
            ClearTrick();
            StarGates=CourseHits=passedGates=0;
        }

        float AdjustForTerrain(float limit,ref float acceleration,float dt)
        {
            dragTime=Max(0,dragTime-dt);
            immunity=Max(0,immunity-dt);
            if(Slowed) return Min(limit,topSpeed*.6f);
            if(course.Tour.number!=9 || Boosting || Speed<0 || limit<topSpeed*.75f) return limit;
            float grade=course.Forward(Distance).y;
            acceleration*=Clamp(1-3*grade,.74f,1.35f);
            return limit*Clamp(1-grade,.91f,1.15f);
        }

        void HitProp(bool spin)
        {
            if(Rocket || immunity>0 || Spinning || Slowed) return;
            if(AbsorbWithBubble()) { immunity=1; return; }
            CourseHits++;
            boostRemaining=0;
            Drifting=false;
            driftCharge=0;
            if(spin) Spin(1.5f,.35f);
            else { dragTime=1.2f; Speed=Min(Speed,topSpeed*.6f); }
            Hit(spin?KartUnity.Game.GameLoc.T("등롱에 걸렸다!","灯籠に当たった！"):KartUnity.Game.GameLoc.T("바위에 부딪혔다!","岩にぶつかった！"),spin?StarColor:CloudColor,.42f);
            if(humanInput)
            {
                KartAudio.PlaySfx(KartAudio.Clips?.propHit, 0.92f);
                if(spin) KartAudio.PlaySfx(KartAudio.Clips?.itemSpinOut, 0.68f);
                KartAudio.PlayDriverVoice(driverIndex, "hit", 1, 1.8f);
            }
            else KartAudio.PlaySfxWorld(KartAudio.Clips?.propHit, transform.position, 0.65f);
            Contact(spin ? KartContact.Lantern : KartContact.Rock, 1, 1f);
            immunity=(spin?1.5f:1.2f)+1;
        }

        void CheckCourse(float prev,float time,ref float lateral)
        {
            int n=course.Tour.number;
            if(n==5)
            {
                float ds=Distance-TourStage.Rock;
                float delta=lateral-TourStage.RockX(time);
                const float radius=1.86f;
                if(!Rocket && ds*ds+delta*delta<radius*radius)
                {
                    HitProp(false);
                    float side=delta<0?-1:1;
                    if(Abs(TourStage.RockX(time)+side*radius)>5.15f) side=-side;
                    lateral=TourStage.RockX(time)+side*Sqrt(Max(0,radius*radius-ds*ds));
                }
            }
            if(n==7)
            {
                V axle=course.Sample(TourStage.Pivot);
                V f=V.ProjectOnPlane(course.Forward(TourStage.Pivot),V.up).normalized;
                V r=V.Cross(V.up,f);
                V v=course.Sample(Distance)+V.Cross(V.up,course.Forward(Distance)).normalized*lateral-(axle+r*5.84f);
                v.y=0;
                if(v.sqrMagnitude<1.25f) lateral=Min(lateral,4.68f);
                V bar=Quaternion.AngleAxis(TourStage.Angle(time),V.up)*(-r);
                float along=V.Dot(v,bar);
                if(along>.6f && (v-bar*Min(along,4.5f)).sqrMagnitude<1.21f) HitProp(true);
            }
            if(course.Tour.Cut.Enabled) lateral=course.Tour.Cut.Contain(Distance,lateral,prev,Lateral);
            if(n!=8 || Distance<prev || Distance-prev>5 || Spinning || Speed<=0) return;
            for(int i=0;i<TourStage.Gates.Length;i++)
            {
                var gate=TourStage.Gates[i];
                if((passedGates&(1<<i))!=0 || prev>=gate.x || Distance<gate.x || Abs(lateral-gate.y)>2.5f) continue;
                passedGates|=1<<i;
                StarGates++;
                Boost(.8f,topSpeed*.2f,topSpeed);
                fovKick=Max(fovKick,3);
                if(humanInput) KartAudio.PlaySfx(KartAudio.Clips?.starGate, 0.90f, 1.0f + i * 0.06f, 0.02f);
            }
        }

        void Arc(float prev,float dt,ref V position)
        {
            var jump=course.Tour.Jump;
            if(!jump.Active) return;
            float h=jump.Height(Distance,Lateral);
            // Jump height is discontinuous at the lip (Rise at/below it, 0 beyond). Crossing it
            // backward must not snap the kart by Rise in one step.
            bool reverseLip=prev>jump.Lip && Distance<=jump.Lip;
            if(flight==0 && prev<=jump.Lip && Distance>jump.Lip && Distance-prev<3f && Speed>0)
            {
                launchHeight=jump.Height(jump.Lip,Lateral);
                if(launchHeight>.24f)
                {
                    flight=.0001f;
                    Drifting=false; driftCharge=hop=0;   // like the SkyTide lip: no drift charge or mini-boost may ride through a jump
                }
            }
            if(flight==0 && reverseLip && jump.Height(jump.Lip,Lateral)>.24f)
            {
                // Grounded kart reaching the lip's vertical back face: stop at the face (like the
                // ledge guard) instead of popping up onto the ramp top.
                Distance=prev;
                Lateral=Vector3.Dot(transform.position-course.Sample(Distance),Vector3.Cross(Vector3.up,course.Forward(Distance)).normalized);
                position=transform.position;
                Speed=0f;
                return;
            }
            if(flight>0)
            {
                flight+=dt;
                h=launchHeight+flight*(jump.Kick-FallGravity*flight*.5f);
                if(reverseLip)
                {
                    // Keep the ballistic height across the discontinuity; landing is judged
                    // against the ramp height here (Jump.Height), not 0, so the height added
                    // on later grounded steps does not snap the kart onto the ramp top.
                    float rampH=jump.Height(Distance,Lateral);
                    if(h<=rampH){flight=0; h=rampH;}
                }
                else if(h<=jump.Height(Distance,Lateral)){flight=0; h=jump.Height(Distance,Lateral);}
            }
            position.y+=h;
        }

        // Jump-trick step (Course03Drive.Trick.cs): every tour step, after Challenge() has read `trick` on a landing.
        // Inputs arm first (a press/gesture just before the lip counts), then the takeoff window decides.
        void Trick(bool wasFlying,bool press,float dt)
        {
            if(press) TriggerJumpTrick(new Vector2(Abs(SteerInput)>.5f?Sign(SteerInput):0,1));
            if(humanInput && phone && phone.TakeTrickGesture(slot,shakeThreshold,out var flick) && !frozen) TriggerJumpTrick(flick);
            if(Airborne)
            {
                trickTime+=dt;
                if(!wasFlying) takeoffAt=SimTime;
                if(!trick && !Spinning && trickInputAt>-90f && trickInputAt>=takeoffAt-TrickLead && trickInputAt<=takeoffAt+TrickLate) StartTrick(trickInputDir);
                AdvanceTrickPose(dt);
                return;
            }
            if(wasFlying)
            {
                if(trick && !Spinning && Speed>0) LandTrick();
                trick=false;
                trickTime=0;
            }
            AdvanceTrickPose(dt);   // landing squash after touchdown; identity/one when idle
        }
    }
}
