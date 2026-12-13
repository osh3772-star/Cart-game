using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Seabirds(float s,float x,float altitude,bool swallow)
        {
            // An asymmetrical V opens to the driver's left. Each wing has its
            // own elbow and a row of tapered primaries. Alpha stores span weight.
            for(int i=0;i<(swallow?3:5);i++)
            {
                int sign=i%2==1?-1:1;
                int rank=(i+1)/2;
                float station=s+rank*2.74f*sign-i*.606f;
                V p=At(station,x+rank*2.61f,altitude+rank*.76f+.79f*Sin(i*4));
                var t=Motion(swallow?"Swallows":"Gulls",p,Face(s)*Q.Euler(-8,swallow?-36+sign*rank*14:76+sign*rank*6,16*Sin(i*3.74f)),
                    new V(.364f,.33f,0));
                t.localScale=V.one*(swallow?.48f+.08f*Cos(i*2):.81f+.11f*Sin(i+s));
                var m=new InkMesh();
                int plumage=swallow?0x17456C:0xFFFFEA;
                m.Oval(V.zero,new V(.327f,.332f,.819f),plumage,12,7);
                m.Oval(new V(0,-.151f,.164f),new V(.309f,.23f,.661f),0xFFF5CF,12,6);
                V head=new V(0,.169f,.751f);
                m.Oval(head,new V(.316f,.311f,.39f),plumage,12,7);
                m.Oval(head-up*.219f+V.forward*.087f,new V(.254f,.155f,.246f),swallow?0xDD4B3C:0xFFF5CF);
                m.Rod(head+V.forward*.33f,head+V.forward*(swallow?.61f:.75f)-up*.052f,.131f,.019f,swallow?ink:0xFFC331,7);
                foreach(int side in new[]{-1,1})
                {
                    V eye=head+new V(.267f*side,.053f,.141f);
                    m.Oval(eye,V.one*.059f,0x2F2138,8,4);
                    V outer=new V(.55f*side,.16f,swallow?-1.78f:-1.12f);
                    m.Triangle(V.back*.55f,outer,new V(.257f*side,0,-.366f),plumage);
                    m.Triangle(V.back*.55f,V.back*(swallow?1:1.26f),outer,plumage);
                    V Wing(int step,float chord)
                    {
                        float u=step*.1f;
                        float w=(.78f+.27f*Sin(u*PI))*(1-SmoothStep(0,1,InverseLerp(.48f,1.08f,u)));
                        float y=.38f*Sin(u*PI)+.13f*u-.08f*chord;
                        return new V((.193f+2.11f*u)*side,y,.44f-u*u*1.21f-chord*w);
                    }
                    for(int k=0;k<10;k++)
                    {
                        byte a=(byte)(150+k),b=(byte)(151+k);
                        m.Frond(Wing(k,0),Wing(k+1,0),Wing(k+1,.65f),Wing(k,.65f),k<7?plumage:ink,a,b);
                        m.Frond(Wing(k,.65f),Wing(k+1,.65f),Wing(k+1,1.17f),Wing(k,1),
                            k>=6?0x243954:swallow?0x277899:0xE3EDF8,a,b);
                    }
                }
                Part("Wings "+s+" "+i,m,t);
            }
        }
    }
}