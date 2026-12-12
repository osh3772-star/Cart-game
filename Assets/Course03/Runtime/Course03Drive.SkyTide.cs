using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    public partial class Course03Drive
    {
        public bool Gliding => glideHeight > 0;
        public bool Submerged => waterDepth >= 1.35f;
        float glideHeight, lift, waterDepth, bubbleDebt;
        SkyTideRig gear;
        TourLens diveLens;

        void UpdateTravel(float previous, float dt, ref Vector3 pos)
        {
            if (course.Tour.number == 4)
            {
                bool wet = Submerged;
                waterDepth = SkyTideCourse.Depth(Distance);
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
                return;
            }
            if (course.Tour.number != 8) return;
            const float lip=SkyTideCourse.Lip;
            if (!Gliding && previous<=lip && Distance>lip && Distance-previous<3 && Speed>=8 && !Spinning)
            {
                glideHeight=SkyTideCourse.Ramp(lip);
                lift=5.2f;
                Drifting=false;
                driftCharge=hop=0;
                fovKick=Max(fovKick,4);
            }
            if (!Gliding) { pos.y+=SkyTideCourse.Ramp(Distance); return; }
            // Height relative to the downhill ribbon keeps landings on the right deck.
            float gravity=Spinning || Speed<7 ? FallGravity : Lerp(5.7f,3.55f,InverseLerp(7,23,Speed));
            glideHeight=Max(0,glideHeight+(lift-.5f*gravity*dt)*dt);
            lift-=gravity*dt;
            pos.y+=glideHeight;
        }
        static readonly int[] sides={-1,1};

        void DrawTravel(float steer, float dt)
        {
            if (body && (gear!=null || Gliding || Submerged))
            {
                if (gear==null) gear=new SkyTideRig(body);
                gear.Tick(Gliding,Submerged,Speed,steer,dt);
            }
        }
    }
}
