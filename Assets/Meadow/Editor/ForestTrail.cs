using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        // These values are stations on the new spline, in metres.
        static readonly float[] flights={261,295,329};
        static float TrailHeight(float s)
        {
            float u=InverseLerp(129,223,s);
            float roll=Sin(u*PI*2)*Sin(u*PI);
            float y=4*Ease(28,129,s)+4*Ease(129,223,s)+roll+4*Ease(223,257,s);
            foreach(float lip in flights) if(s>=lip) y-=3;
            return y-3*Ease(339,417,s);
        }

        static bool OnTerrace(float s) => s>253 && s<338;
        static float TrailWidth(float s) => 6-1.8f*(Ease(66,88,s)-Ease(111,136,s))
            -1.29f*(Ease(343,362,s)-Ease(378,405,s));

        float ForestFloor(V p)
        {
            float best=float.MaxValue;
            int sample=0;
            for(int i=0;i<N;i+=2)
            {
                float x=nodes[i].x-p.x,z=nodes[i].z-p.z;
                float d=x*x+z*z;
                if(d>=best) continue;
                best=d;
                sample=i;
            }
            V a=nodes[(sample+N-2)%N], b=nodes[(sample+2)%N], ab=Flat(b-a);
            float t=Clamp01(V.Dot(Flat(p-a),ab)/ab.sqrMagnitude);
            float s=len*(sample-2+4*t)/N;
            float y=Lerp(a.y,b.y,t);
            // Cut the ground away under each landing and close the road sides with stone.
            foreach(float lip in flights)
                if(Abs(s-lip)<11) y=TrailHeight(lip-1)-3*Ease(lip-10,lip-3,s);
            float d0=Sqrt(best);
            float ridge=Ease(80,138,Flat(p).magnitude)*(8+3*Sin(p.x*.099f)+3*Sin(p.z*.147f));
            float margin=Flat(p-pool).magnitude;
            return Ravine(s,p,ground+Lerp(y,ridge,Ease(10,27,d0))*Ease(14,19,margin));
        }

        void ForestPanel(int i,float s,float e,InkMesh road,InkMesh verge,InkMesh marks,InkMesh logs)
        {
            int j=(i+1)%N;
            float h=nodes[i].y, end=nodes[j].y;
            bool ledge=h-end>1;
            float w=TrailWidth(s),z=TrailWidth(e);
            V r=Right(s),t=Right(e);
            V AtA(float x,float y=0) => nodes[i]+r*x+up*y;
            V AtB(float x,float y=0) => nodes[j]+t*x+up*(y+(ledge?h-end:0));
            V Base(float x) => nodes[j]+t*x;
            for(int k=-3;k<3;k++)
                road.Face(AtA(w*k/3),AtB(z*k/3),AtB(z*(k+1)/3),AtA(w*(k+1)/3),0xAF8162);
            if(ledge)
            {
                // A vertical front on the drop, with a flat top extending to the last sample.
                road.Face(AtB(-z),Base(-z),Base(z),AtB(z),0x805E50);
                for(int row=0;row<5;row++)
                {
                    V y=up*(row*.59f+.29f);
                    verge.Beam(Base(-z)+y,Base(z)+y,.09f,.55f,row%2==0?0x81533F:0x885C48);
                }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                V a=AtA(w*sign),b=AtB(z*sign),u=r*sign,v=t*sign;
                void Line(InkMesh m,V p,V q,V c,V d,int color)
                {
                    if(sign>0) m.Face(p,q,c,d,color);
                    else m.Face(d,c,q,p,color);
                }
                V rise=up*.014f;
                Line(marks,a-u*.70f+rise,b-v*.70f+rise,b-v*.57f+rise,a-u*.57f+rise,cream);
                int rgb=i/4%2==0?cream:w<5.6f?0xEB7347:0x379788;
                Line(marks,a-u*.51f+rise,b-v*.51f+rise,b+rise,a+rise,rgb);
                if(Gap((s+e)*.5f,sign))
                {
                    CutBank(verge,s,e,sign);
                    continue;
                }
                V c=a+u*2.28f,d=b+v*2.28f;
                c.y=Floor(c)-.08f;
                d.y=Floor(d)-.08f;
                Line(verge,a,b,b+v*.72f,a+u*.72f,0xCDA36B);
                Line(verge,a+u*.72f,b+v*.72f,d,c,OnTerrace(s)?0x876548:0x9DC16F);
                if(ledge) Line(verge,b,b+v*.72f,Base(sign*z)+v*.72f,Base(sign*z),bark);
                if(!OnTerrace(s) && w>5.95f && i%16>8) continue;
                V pa=a+u*.43f,pb=b+v*.43f;
                logs.Beam(pa+up*.47f,pb+up*.47f,.16f,.19f,0x975C3B);
                logs.Beam(pa+up*.588f,pb+up*.588f,.173f,.074f,0xE3BB77);
                if(i%4==0 || ledge)
                {
                    logs.Rod(pa-up*.18f,pa+up*.81f,.154f,.132f,edgeWood);
                    logs.Rod(pa+up*.77f,pa+up*.86f,.15f,.14f,0xF3C86E);
                }
            }
        }

        void ForestGate(InkMesh m)
        {
            StartGate(m);
            var rot=Quaternion.LookRotation(Flat(route.Forward(0)));
            V P(float x,float y,float z=0) => nodes[0]+rot*new V(x,y,z);
            for(int i=-12;i<=12;i++)
            {
                float x=i*.58f;
                V p=P(x,6.11f+Cos(i*.59f)*.19f);
                m.Oval(p,new V(.88f,.54f,.89f),i%2==0?0x549359:0x84B854);
                if(Abs(i)>5 && i%3==0) Daisy(m,p-rot*V.forward*.87f,.49f,gold,rot*V.back);
            }
            foreach(float lip in flights)
            {
                // Amber chevrons and a pair of striped posts mark each take-off edge.
                float s=Ceil(lip*N/len)*len/N;
                foreach(int side in new[]{-1,1})
                {
                    V p=At(s-.69f,side*6.55f);
                    for(int j=0;j<7;j++)
                        m.Rod(p+up*j*.35f,p+up*(j+1)*.35f,.18f,.18f,j%2==0?edgeWood:gold,8);
                    m.Oval(p+up*2.56f,V.one*.29f,0xF6AA36);
                }
                for(int j=0;j<3;j++)
                    for(int k=-2;k<=2;k++)
                        for(int side=-1;side<=1;side+=2)
                        {
                            float x=k*1.93f,w=side*.86f,a=s-1.4f-j*1.41f;
                            V p=At(a,x,.041f),q=At(a+.39f,x,.041f);
                            V b=At(a-.51f,x+w,.041f),c=At(a-.12f,x+w,.041f);
                            int color=j==1?cream:gold;
                            if(side>0) m.Face(p,q,c,b,color);
                            else m.Face(b,c,q,p,color);
                        }
            }
        }
    }
}
