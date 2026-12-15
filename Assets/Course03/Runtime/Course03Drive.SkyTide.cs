using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        public bool Gliding => glideHeight > 0;
        public float GlideTime { get; private set; }
        public float DiveTime { get; private set; }
        public bool Submerged => waterDepth >= 1.35f;
        float glideHeight, lift, waterDepth, bubbleDebt;
        MeshRenderer tyreContact;
        SkyTideRig gear;
        TourLens diveLens;

        void UpdateTravel(float previous, float dt, ref Vector3 pos)
        {
            var route = course.Tour.Travel;
            if (route.Water)
            {
                bool wet = Submerged;
                waterDepth = route.Depth(Distance,pos.y-.015f);
                if (Submerged) DiveTime+=dt;
                if (Submerged != wet && Application.isPlaying)
                    Course03Fx.Burst(pos+Vector3.up*.55f,new Color(.68f,.94f,1),18,3,.29f,.5f,3.5f);
                if (Submerged && Application.isPlaying)
                {
                    bubbleDebt += dt*(5+Abs(Speed)*.6f);
                    while (bubbleDebt >= 1)
                    {
                        bubbleDebt--;
                        foreach (int side in sides)
                            Course03Fx.Emit(transform.TransformPoint(side*1.1f,.55f,-1f),
                                Vector3.up*Random.Range(.4f,1.3f)-transform.forward*2,
                                new Color(.72f,.99f,1),Random.Range(.07f,.18f),.57f,-2.4f);
                    }
                }
            }
            if (!route.Flight) return;
            float lip=route.Lip;
            float launch=route.Ramp(lip,Lateral);
            // Ramp height is discontinuous at the lip (.68*side at it, 0 past it), like Jump.Height:
            // keep the height continuous across the boundary instead of snapping one step.
            if (!Gliding && previous<=lip && Distance>lip && Distance-previous<3 && launch>.23f)
            {
                // Forward flight starts like the Jump path at any speed: fast and not spinning
                // earns the full kick; a slow/spinning crossing leaves the lip at launch height
                // with no lift and settles onto the road through the gravity step below.
                glideHeight=launch;
                lift=(Speed>=8 && !Spinning)?route.Kick:0f;
                Drifting=false;
                driftCharge=hop=0;
                if(lift>0) fovKick=Max(fovKick,4);
            }
            // A forward pass over the start line also wraps from above the lip
            // to below it. Only a local backwards step can hit the back face.
            if (!Gliding && previous>lip && Distance<=lip && previous-Distance<3 && launch>.23f)
            {
                // Grounded kart reaching the lip's back face from the road below: stop at the
                // face (like the Jump path) instead of popping .68m up onto the ramp top.
                Distance=previous;
                Lateral=Vector3.Dot(transform.position-course.Sample(Distance),Vector3.Cross(Vector3.up,course.Forward(Distance)).normalized);
                pos=transform.position;
                Speed=0f;
                return;
            }
            if (!Gliding) { pos.y+=route.Ramp(Distance,Lateral); return; }
            // Height relative to the downhill ribbon keeps landings on the right deck.
            float gravity=Spinning || Speed<7 ? FallGravity : Lerp(5.7f,3.55f,InverseLerp(7,23,Speed));
            // Clearing the last star gives a choice. Banking into the left
            // chute trades the last part of the glide for a short landing line.
            if (route.Number==8 && Distance>477 && Distance<503 && Lateral < -1.7f)
                gravity+=9f*InverseLerp(-1.7f,-3.1f,Lateral);
            glideHeight=Max(0,glideHeight+(lift-.5f*gravity*dt)*dt);
            lift-=gravity*dt;
            // Touchdown behind the lip is judged against the ramp height here (like the Jump
            // path's reverseLip landing), so settling onto the ramp after glide decay does not
            // snap up by Ramp(Distance) in one step when glideHeight reaches 0.
            if(Distance<=lip && glideHeight<=route.Ramp(Distance,Lateral))
            {
                float rampHere=route.Ramp(Distance,Lateral);
                glideHeight=0;
                pos.y+=rampHere;
                return;
            }
            // An exit funnel settles a boosted kart smoothly before the next overhead feature.
            // Reverse-crossing behind the lip keeps the ballistic glideHeight (like the Jump
            // path in Arc): it decays to 0 through the gravity step above instead of snapping
            // to the road in one step and then bouncing off the ramp.
            float remaining=lip+route.Span-Distance;
            glideHeight=Min(glideHeight,6.8f*SmoothStep(0,1,InverseLerp(0,25,remaining)));
            if (Gliding) GlideTime+=dt;
            pos.y+=glideHeight;
        }
        static readonly int[] sides={-1,1};

        void DrawTravel(float steer, float dt)
        {
            if (course && course.Tour && body) course.Tour.Contact(transform,ref tyreContact,Airborne);
            if (body && (gear!=null || Gliding || Submerged))
            {
                if (gear==null) gear=new SkyTideRig(body,bodyRestPos,bodyRest,bodyRestScale);
                gear.Tick(Gliding,Submerged,Speed,steer,dt);
            }
            StepFeedback(steer, dt);
        }
    }
}
