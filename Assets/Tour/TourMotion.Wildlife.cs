using System;
using UnityEngine;
using static UnityEngine.Mathf;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;

namespace KartUnity.Courses
{
    public sealed partial class TourMotion
    {
        public enum Species { PostBee, Mallard, Chipmunk, Swift, Bat, Butterfly, DrumCat, SkyWhale, Lamb, Owl, SandCrab, Porpoise }

        [Serializable]
        public sealed class Actor
        {
            public Species kind;
            public float phase, tempo;
            public Transform body, head, eyes, left, right, tail, leftTip, rightTip, feet;
            public Transform takeoffFoam, landingFoam;
            public float station;
            public int side;

            static float Pulse(float t,float width)
            {
                float v=Clamp01(1-Abs(t)/width);
                return v*v*(3-2*v);
            }

            static void Spray(Transform foam,float age)
            {
                float life=Clamp01(age/.61f);
                float radius=SmoothStep(.26f,1.18f,life);
                float arc=4f*life*(1-life);
                foam.localScale=new V(radius,arc,radius);
                foam.localPosition=new V(0,-.43f+.456f*arc,foam.localPosition.z);
            }

            // No incremental rotations. Each clip is a function of absolute race time.
            // Secondary pivots follow the main motion with a small phase lag.
            public void Pose(float time)
            {
                float t=time*tempo+phase, a=Sin(t), b=Cos(t);
                V displacement=V.zero;
                var orientation=Q.identity;
                if(eyes)
                {
                    float lid=Repeat(time+phase,3.81f)-1.1f;
                    float open=1-.945f*Max(Pulse(lid,.108f),phase>3?Pulse(lid-.243f,.083f):0);
                    eyes.localScale=new V(1,open,1);
                }
                switch(kind)
                {
                    case Species.PostBee:
                    case Species.Butterfly:
                    case Species.Bat:
                    case Species.Swift:
                    {
                        bool bat=kind==Species.Bat,swift=kind==Species.Swift,bee=kind==Species.PostBee;
                        float frequency=bee?39f:bat?17.5f:swift?10.2f:14.8f;
                        float beat=frequency*time+phase*3+.31f*Sin(3*t);
                        float flap=Sin(beat);
                        float amplitude=swift?26f:bat?42f:bee?31f:53f;
                        float offset=bee?35f:bat?6f:swift?1f:20f;
                        float sweep=offset+flap*amplitude;
                        left.localRotation=Q.Euler(0,-6*b,-sweep);
                        right.localRotation=Q.Euler(0,6*b,sweep);
                        float tip=Sin(beat-.77f)*(swift?18f:22f);
                        if(leftTip) leftTip.localRotation=Q.Euler(0,0,-tip);
                        if(rightTip) rightTip.localRotation=Q.Euler(0,0,tip);
                        if(head) head.localRotation=Q.Euler(4+8*Sin(t*2),14*b,6*a);
                        if(tail) tail.localRotation=Q.Euler(8+11*Cos(t*3),14*a,0);
                        if(swift || bat)
                        {
                            // Swoop across the roof of the track, then return
                            // on the far side of an ellipse. Face its tangent.
                            float span=swift?6.4f:4.2f, depth=swift?3.2f:2.45f;
                            displacement=new V(span*a,.51f*Cos(2*t)+.066f*flap,depth*b);
                            orientation=Q.LookRotation(new V(span*b,-Sin(2*t),-depth*a),V.up)*Q.Euler(0,0,21);
                        }
                        else
                        {
                            displacement=new V(.61f*a,.36f*Sin(t*2)+.053f*flap,.93f*b);
                            orientation=Q.Euler(7*Sin(2*t),27*b,12*a);
                        }
                        break;
                    }
                    case Species.Mallard:
                    {
                        float swim=t*.56f;
                        displacement=new V(.71f*Sin(swim),.038f*Sin(4*t),1.95f*Cos(swim));
                        orientation=Q.LookRotation(new V(.71f*Cos(swim),0,-1.95f*Sin(swim)))*Q.Euler(3*a,0,4*b);
                        float dip=Pulse(Repeat(t,9)-3,.84f);
                        head.localRotation=Q.Euler(7*Sin(3*t)+48*dip,24*Sin(.91f*t),4*a);
                        tail.localRotation=Q.Euler(13*Sin(5*t),4*b,0);
                        left.localRotation=Q.Euler(35*Sin(t*6),0,0);
                        right.localRotation=Q.Euler(-35*Sin(t*6),0,0);
                        break;
                    }
                    case Species.Chipmunk:
                    {
                        // Paws crouch first, then a ballistic hop and a delayed tail flick.
                        float frame=Repeat(t,4.74f);
                        float u=Clamp01((frame-.42f)/.61f);
                        float hop=4*u*(1-u), down=Pulse(frame-.32f,.21f)+Pulse(frame-1.10f,.16f);
                        displacement=new V(0,.48f*hop-.077f*down,0);
                        orientation=Q.Euler(9*down-6*hop,10*a,4*Sin(2*t));
                        head.localRotation=Q.Euler(8*Sin(6*t)-14*hop,22*Sin(.97f*t),9*b);
                        tail.localRotation=Q.Euler(-14+16*Sin(3*t-.47f)-22*hop,8*Cos(2*t),12*a);
                        feet.localRotation=Q.Euler(-17*hop,0,0);
                        break;
                    }
                    case Species.DrumCat:
                    {
                        float hit=Sin(t*2);
                        displacement=V.up*(.047f+.047f*Cos(4*t));
                        orientation=Q.Euler(5*Cos(t*4),0,6*hit);
                        head.localRotation=Q.Euler(-4+8*Cos(t*4-.44f),19*Sin(t*.75f),-7*hit);
                        left.localRotation=Q.Euler(-1+23*hit,-12,0);
                        right.localRotation=Q.Euler(-1-23*hit,12,0);
                        tail.localRotation=Q.Euler(0,25*a,16*b);
                        break;
                    }
                    case Species.SkyWhale:
                    case Species.Porpoise:
                    {
                        bool sky=kind==Species.SkyWhale;
                        float undulate=Sin(t*2.3f);
                        if(sky)
                        {
                            displacement=new V(.67f*a,.392f*Sin(1.6f*t),.79f*b);
                            orientation=Q.Euler(-8*Cos(1.6f*t),13*a,-7*b);
                        }
                        else
                        {
                            // Breach in a parabola. Return on a submerged cubic
                            // with matching position and velocity at both joins.
                            float clock=Repeat(t,3.35f);
                            float u=Clamp01(clock/1.65f);
                            float y=16.2f*u*(1-u)-1.97f,z=8.5f*(u-.5f);
                            float dy=16.2f*(1-2*u),dz=8.5f;
                            if(clock>1.65f)
                            {
                                float f=(clock-1.65f)/1.7f,w=f*(1-f);
                                float k=1.7f/1.65f;
                                z=4.25f-8.5f*(f*f*(3-2*f)-k*w*(1-2*f));
                                y=-1.97f-16.2f*k*w;
                                dz=8.5f*(k-(6+6*k)*w);
                                dy=-16.2f*k*(1-2*f);
                            }
                            displacement=new V(0,y,z);
                            orientation=Q.LookRotation(new V(0,dy,dz),V.up)*Q.Euler(0,0,9*undulate);
                            Spray(takeoffFoam,clock-.224f);
                            Spray(landingFoam,clock-1.416f);
                        }
                        tail.localRotation=Q.Euler(26*Sin(t*2.3f-.64f),7*b,0);
                        feet.localRotation=Q.Euler(19*Sin(t*2.3f-1.24f),0,0);
                        left.localRotation=Q.Euler(0,-11*a,14+17*undulate);
                        right.localRotation=Q.Euler(0,11*a,-14-17*undulate);
                        break;
                    }
                    case Species.Lamb:
                    {
                        float graze=SmoothStep(0,1,InverseLerp(-.4f,.61f,a));
                        head.localRotation=Q.Euler(51*graze+3*Sin(t*9),22*b*(1-graze),3*Cos(t*5));
                        float flick=Pulse(Repeat(t,3.7f)-2,.37f)*Sin(t*20)*27;
                        left.localRotation=Q.Euler(0,0,-flick);
                        right.localRotation=Q.Euler(0,0,flick);
                        tail.localRotation=Q.Euler(0,27*Sin(t*7),13*a);
                        break;
                    }
                    case Species.Owl:
                    {
                        float turn=SmoothStep(-1,1,InverseLerp(-.64f,.64f,a));
                        head.localRotation=Q.Euler(-6+9*Sin(t*3),58*turn,12*Sin(t*2));
                        float spread=Pulse(Repeat(t,6.3f)-1.15f,.91f)*(.55f+.45f*Cos(11*t));
                        left.localRotation=Q.Euler(0,0,-54*spread);
                        right.localRotation=Q.Euler(0,0,54*spread);
                        break;
                    }
                    case Species.SandCrab:
                    {
                        float stride=Sin(11*t);
                        displacement=new V(a*.76f,.031f*Abs(stride),0);
                        orientation=Q.Euler(0,12*a,4*stride);
                        left.localRotation=Q.Euler(-16+19*b,0,-13+17*Sin(4*t));
                        right.localRotation=Q.Euler(-16-19*b,0,13+17*Sin(4*t));
                        leftTip.localRotation=Q.Euler(0,0,19*Sin(8*t));
                        rightTip.localRotation=Q.Euler(0,0,-19*Sin(8*t));
                        feet.localRotation=Q.Euler(0,9*stride,-4*stride);
                        break;
                    }
                }
                body.SetLocalPositionAndRotation(displacement,orientation);
            }
        }
        public Actor[] actors;
        partial void SampleActors(float time)
        {
            if(actors!=null) foreach(var actor in actors) actor.Pose(time);
        }
    }
}
