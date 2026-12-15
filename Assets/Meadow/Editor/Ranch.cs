using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        static float HillHeight(float s)
        {
            float t=Ease(55,166,s);
            return 2*t+.83f*Sin(PI*t)*Sin(2*PI*t)+5*Ease(166,258,s)-7*Ease(354,424,s);
        }

        float PastureHeight(V p)
        {
            // Project the shoulder onto the closest segment. Blend out to the hills
            // before the nearest side of the circuit changes inside the paddock.
            float best=float.MaxValue;
            int index=0;
            for(int i=0;i<N;i+=2)
            {
                float x=nodes[i].x-p.x,z=nodes[i].z-p.z;
                if(x*x+z*z>=best) continue;
                best=x*x+z*z;
                index=i;
            }
            V a=nodes[(index+N-2)%N],b=nodes[(index+2)%N];
            V ab=Flat(b-a);
            float y=Lerp(a.y,b.y,V.Dot(Flat(p-a),ab)/ab.sqrMagnitude);
            float r=Flat(p).magnitude;
            float knoll=3*(1-Ease(9,28,r));
            float folds=Sin(p.z*.059f)+1.17f*Cos(p.x*.11f)+1.43f*Sin((p.x-p.z)*.051f);
            float open=knoll+Ease(72,144,r)*(3.81f+folds);
            return Ravine(len*(index-2+4*Clamp01(V.Dot(Flat(p-a),ab)/ab.sqrMagnitude))/N,
                p,ground+Lerp(y,open,Ease(10,30,Sqrt(best))));
        }

        void Hilltop()
        {
            var m=new InkMesh();
            var rot=Quaternion.Euler(0,-47,0);
            m.finish=119;
            Model(m,"HillOak",PlantAt(0,0)-up*.19f,rot,plan.oakScale);
            m.finish=255;
            for(int i=-1;i<=1;i+=2)
            {
                V p=PlantAt(-2,i*6.22f);
                var r=Quaternion.Euler(0,i==1?180:0,0);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    V leg=p+V.right*sign*1.16f;
                    m.Rod(leg-up*.11f,leg+up*.69f,.11f,.124f,bark);
                    m.Rod(leg-r*V.back*.43f,leg-r*V.back*.43f+up*1.37f,.092f,.084f,bark);
                }
                for(int k=-1;k<=1;k++)
                    m.Box(p+up*.67f+r*V.forward*k*.29f,new V(3.01f,.17f,.272f),0xD09852,r);
                m.Box(p+up*1.21f+r*V.forward*.394f,new V(3,.41f,.15f),0xDBA868,r);
            }
            Layer("Oak and rope swing",m);
        }

        void RanchArt()
        {
            var pasture=new InkMesh{finish=186};
            V Point(int x,int z)=>PlantAt(x,z)-up*.053f;
            for(int x=-148;x<148;x+=2)
                for(int z=-148;z<148;z+=2)
                    pasture.Face(Point(x,z),Point(x,z+2),Point(x+2,z+2),Point(x+2,z),green);
            for(int i=0;i<4;i++)
            {
                var turn=Quaternion.Euler(0,i*90,0);
                for(int x=-148;x<148;x+=2)
                {
                    V Outer(int k)=>turn*new V(k*2.1f,-2,310);
                    V Edge(int k)
                    {
                        V p=turn*XZ(k,148);
                        return p+up*(Floor(p)-p.y-.053f);
                    }
                    pasture.Face(Edge(x),Outer(x),Outer(x+2),Edge(x+2),green);
                }
            }
            Layer("Ground",pasture,true,false);
            Horizon();
            Hilltop();
            var field=new InkMesh();
            for(int j=0;j<14;j++)
            {
                V p=PlantAt(27+7*Cos(j*2.41f),-7+6*Sin(j*2.41f));
                Stem(field,p,R(.65f,1.27f),petals[j%4],Rad(j));
            }
            for(int j=0;j<93;j++)
            {
                V p=Rad(j*2.4f)*R(8,16);
                p.y=Floor(p);
                Stem(field,p,R(.31f,.72f),petals[j%4],p.normalized);
            }
            Layer("Orchard flowers",field);
            var trees=new InkMesh();
            for(int j=0;j<120;j++)
            {
                V p=Rad(j*2.39f)*R(96,146);
                if(Distance(p)<19) continue;
                p.y=Floor(p)-.13f;
                Tree(trees,p,R(.88f,1.81f));
            }
            for(int j=0;j<81;j++)
            {
                V p=At(R(0,len),(j%2==0?1:-1)*R(14,19));
                if(Distance(p)<12.75f || Flat(p).magnitude<33) continue;
                p.y=Floor(p);
                Shrub(trees,p,R(.82f,1.95f));
            }
            Layer("Shelter belts",trees);
            for(int k=0;k<8;k++)
            {
                var grain=new InkMesh();
                for(int j=0;j<181;j++)
                {
                    float s=R(k,k+1)*len/8;
                    int sign=j%2==0?1:-1;
                    V p=At(s,(R(9.83f,18)+Courses.HillFork.Extra(s))*sign);
                    if(Distance(p)<9.79f) continue;
                    p.y=Floor(p)-.08f;
                    for(int i=0;i<8;i++)
                    {
                        V a=p+Rad(i*2.4f)*R(.1f,1.53f);
                        a.y=Floor(a)-.12f;
                        V b=a+up*R(.39f,1.21f)+V.right*.18f;
                        V width=Rad(i)*.091f;
                        grain.finish=255;
                        int left=grain.Add(a-width,0x749448),right=grain.Add(a+width,0x97AF60);
                        grain.finish=116;
                        int tip=grain.Add(b,i%2==0?0xFCE38A:0xEBBD67);
                        grain.TwoSided(left,right,tip);
                        if(i%5==0)
                            grain.Oval(b,new V(.085f,.21f,.092f),j%4==0?cream:0xFFD562,5,3);
                    }
                }
                // Low field flowers pick up the colours of the orchard.
                grain.finish=255;
                for(int j=0;j<48;j++)
                {
                    float s=R(k,k+1)*len/8;
                    int side=j%2==0?-1:1;
                    V p=At(s,side*(R(9.78f,12.49f)+Courses.HillFork.Extra(s)));
                    p.y=Floor(p);
                    Stem(grain,p,R(.19f,.43f),j%3==0?pink:cream,-side*Right(s));
                }
                Layer("Wind in wheat "+k,grain,false,false);
            }
        }
    }
}
