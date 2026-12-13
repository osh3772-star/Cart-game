using System;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Courses
{
    // Baked joints are driven from the same clock as the traversable hazards.
    // There is no simulation history to reset for a replay, remote peer or seek.
    public sealed partial class TourMotion : MonoBehaviour
    {
        [Serializable]
        public sealed class Railway
        {
            public Transform train, rod;
            public Transform[] wheels, smoke;
            public const float Scale=1.08f;
            public const float Crossing=22.82f, Period=18.2f;
            public static float Position(float t) => 34f*Sin((t-Crossing)*2*PI/Period);

            public void Sample(float time)
            {
                float x=Position(time);
                train.localPosition=V.right*x;
                float angle=-x/(.75f*Scale);
                var rotation=Q.AngleAxis(angle*Rad2Deg,V.forward);
                foreach(var wheel in wheels) wheel.localRotation=rotation;
                rod.localPosition=rotation*(V.right*.325f);
                // Place puffs at the chimney's previous world position. They rise,
                // expand and dissipate in the valley breeze as the cab moves on.
                const float life=2.24f;
                for(int i=0;i<smoke.Length;i++)
                {
                    float u=Repeat(time/life+(float)i/smoke.Length,1);
                    float origin=Position(time-u*life);
                    var puff=smoke[i];
                    float drift=u*(1.65f+.41f*Sin(i*5.4f));
                    puff.localPosition=new V(origin+Scale*8.69f-drift,Scale*4.98f+u*(6.7f-u*1.05f),drift*.35f+u*.27f*Cos(i*2));
                    float size=(.69f+.134f*Sin(i*3.75f)+u*1.63f)*(1-SmoothStep(0,1,InverseLerp(.59f,1,u)));
                    puff.localScale=new V(size*1.16f,size,size);
                    puff.localRotation=Q.Euler(u*38,i*141,u*34);
                }
            }
        }

        [Serializable]
        public sealed class OreLine
        {
            // Samples are spaced by arc length on the *offset* rail, so the
            // turning radius does not stretch the train or skid the wheels.
            public V[] rail;
            public float length, phase;
            public Transform[] carts, axles;

            V Point(float distance)
            {
                float v=Clamp01(distance/length)*(rail.Length-1);
                int i=Min(rail.Length-2,FloorToInt(v));
                return V.LerpUnclamped(rail[i],rail[i+1],v-i);
            }
            public void Sample(float time)
            {
                const float pitch=5.15f;
                float span=pitch*(carts.Length-1);
                float swing=(length-span)*.5f-2.08f;
                float head=(length-span)*.5f+swing*Sin(time*Min(.92f,5.3f/Max(1,swing))+phase);
                for(int i=0;i<carts.Length;i++)
                {
                    float d=head+pitch*i;
                    V rear=Point(d-1.06f),front=Point(d+1.06f);
                    var q=Q.LookRotation(front-rear,V.up);
                    carts[i].SetLocalPositionAndRotation((rear+front)*.5f,q);
                    var spin=Q.AngleAxis(d*Rad2Deg/.431f,V.right);
                    axles[i*2].localRotation=spin;
                    axles[i*2+1].localRotation=spin;
                }
            }
        }

        [Serializable]
        public sealed class Oyster
        {
            public Transform fan, pearl;
            public void Sample(float t)
            {
                float u=Repeat(t,5.7f);
                float open=SmoothStep(0,1,Clamp01(Min(u,5.7f-u)/1.07f));
                // Lower the pearl before the shell closes, then raise it after
                // the moving rim clears the hinge.
                float reveal=SmoothStep(0,1,Clamp01((Min(u,5.7f-u)-.36f)/1.19f));
                fan.localRotation=Q.Euler(Lerp(-65,8+4*Sin(2.7f*t),open),0,0);
                pearl.localPosition=new V(0,Lerp(.202f,1.06f+.144f*Sin(t*3),reveal),-.764f);
                pearl.localScale=V.one*Lerp(.19f,1,reveal);
            }
        }

        public Transform[] gondolas;
        public Oyster[] shells;
        public Railway express;
        public OreLine[] lines;
        public void Sample(float time)
        {
            if(express!=null && express.train) express.Sample(time);
            if(lines!=null) foreach(var line in lines) line.Sample(time);
            if(shells!=null) for(int i=0;i<shells.Length;i++) shells[i].Sample(time+1.84f-i*.85f);
            SampleActors(time);
        }
        partial void SampleActors(float time);
    }
}
