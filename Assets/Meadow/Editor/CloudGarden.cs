using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        const float Upper=159.7f, Lower=43.1f;
        static float Grade(float a,float b,float x)
        {
       float blend=0.03f;
            float u=Clamp01(InverseLerp(a,b,x));
            float raw=u<blend?u*u/(2*blend):u>1-blend?(1-blend)-(1-u)*(1-u)/(2*blend):u-0.5f*blend;
            return raw/(1-blend);
        }

        static float SkyHeight(float s)
        {
            float deck=3.6f*(1-Ease(16,53,Abs(s-Upper)));
            float climb=Ease(203,355,s);
            float swell=1.58f*Sin((s-203)*PI/76)*Sin(PI*climb);
            return deck+10*climb+swell+5*Grade(355,390,s)-15*Grade(404,520,s);
        }

        static readonly int[] spectrum={0xFF8598,0xFFC36A,0xFFF3A1,0x7BF2BA,0x67E4FA,0xAFA0FF,0xFF9CEA};
        // Cloud tones recombine only colours already used by the cloud sea, banks and shoulders below.
        static readonly int[] cloudSea={0xB3ADEE,0xC9EDF4,0xAFA0FF,0xFFF5EF};
        static readonly int[] cloudBase={0xC9EDF4,0xFFF9F5,0xB3ADEE};
        static readonly int[] cloudTop={0xFFF5EF,0xFFE6EC,0xFFF9F5};
        // Deck underside tones recombine the rail beam, gate post and road surface purples already in use.
        static readonly int[] skyUnderside={0x5D4587,0x504483,0x635976};
        static bool NearCrossing(float s) => Abs(s-Upper)<19 || Abs(s-Lower)<19;

        void StarInlays(InkMesh m)
        {
            // Thin paired threads stay outside the central racing line.
            m.finish=86;
            for(int i=0;i<N;i++)
            {
                float a=len*i/N,b=len*(i+1)/N;
                if(a<1 || b>len-9) continue;
                for(int side=-1;side<=1;side+=2)
                {
                    V P(float s,float x) => At(s,side*4.91f+x,.024f);
                    int rgb=spectrum[(i/40)%7];
                    m.Face(P(a,-.034f),P(b,-.034f),P(b,.034f),P(a,.034f),rgb);
                    if(i%20!=0) continue;
                    m.Face(P(a-.69f,0),P(a,-.29f),P(a+.69f,0),P(a,.29f),cream);
                }
            }
            m.finish=255;
        }

        void SkyRail(InkMesh m)
        {
            // Keep the bottom surface thin where the two ribbons meet.
            var puffs=new InkMesh{finish=25};
            int bays=RoundToInt(len/3);
            for(int i=0;i<bays;i++)
            {
                float a=len*i/bays,b=len*(i+1)/bays;
                for(int j=0;j<3;j++)
                {
                    float s=Lerp(a,b,j/3f),e=Lerp(a,b,(j+1)/3f);
                    m.Face(At(s,-6.3f,-.21f),At(s,6.3f,-.21f),At(e,6.3f,-.21f),At(e,-6.3f,-.21f),skyUnderside[(i/2+j)%3]);
                }
                for(int sign=-1;sign<=1;sign+=2)
                {
                    V p=At(a,sign*6.34f),q=At(b,sign*6.34f);
                    m.Beam(p-up*.106f,q-up*.106f,.41f,.31f,(i/3)%2==0?0x4B386E:0x5C458D);
                    if(Gap((a+b)*.5f,sign,1.4f))
                    {
                        // Keep the seeded arrangement of clouds beyond the open rail.
                        if(!NearCrossing(a))
                        {
                            R(.59f,1.22f);
                            if(i%2==1) R(.76f,1.57f);
                        }
                        continue;
                    }
                    m.finish=86;
                    m.Beam(p+up*.24f,q+up*.24f,.113f,.092f,0x75F1FF);
                    m.Beam(p+up*.66f,q+up*.66f,.161f,.119f,spectrum[(i/3)%7]);
                    m.finish=255;
                    m.Rod(p-up*.082f,p+up*.79f,.126f,.081f,0x5C458D,7);
                    m.Oval(p+up*.78f,V.one*.14f,gold);
                    if(!NearCrossing(a))
                    {
                        V cloud=At(a,sign*7.73f,-.46f);
                        int shoulder=(i/6)+(sign>0?1:0);
                        puffs.Oval(cloud,new V(1.61f,R(.59f,1.22f),1.73f),cloudBase[shoulder%3],10,6);
                        puffs.Oval(At((a+b)*.5f,sign*7.64f,-.33f),new V(1.43f,.83f,1.52f),0xFFF9F5);
                        if(i%2==1)
                            puffs.Oval(At(a,sign*8.69f,-.23f),new V(2.02f,R(.76f,1.57f),1.97f),cloudTop[shoulder%3]);
                        if(i%5==0 && Abs(a-390)>5 && a>5 && a<len-5)
                        {
                            m.Rod(p+up*.79f,p+up*1.58f,.064f,.051f,0x4D3A74);
                            Lantern(m,p+up*1.89f,.76f,true);
                        }
                    }
                }
            }
            Layer("Cloud shoulders",puffs,false,false);
            // Nested gilded stars at the start of the climb and the high arc.
            OrbitGate(m,210,false);
            OrbitGate(m,390,false);
        }

        void OrbitGate(InkMesh m,float s,bool start)
        {
            var rot=Quaternion.LookRotation(Flat(route.Forward(s)));
            V P(float x,float y,float z=0)=>route.Sample(s)+rot*new V(x,y,z);
            float span=start?7.23f:7.81f;
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=span*sign;
                V foot=P(x,-.21f);
                m.Rod(foot,P(x,3.29f),.38f,.23f,0x504483,12);
                m.Rod(P(x,.07f),P(x,1.09f),.693f,.53f,0xA899FA,12);
                m.Rod(P(x,1.07f),P(x,1.22f),.62f,.62f,gold,12);
                Lantern(m,P(x-sign*.41f,2.92f),1,true);
            }
            for(int j=0;j<7;j++)
            {
                m.finish=86;
                V Point(int i)
                {
                    float a=i*PI/40;
                    return P((span-.124f*j)*Cos(a),3.22f+(5.39f-j*.124f)*Sin(a),.062f*j);
                }
                for(int i=0;i<40;i++) m.Beam(Point(i),Point(i+1),.19f,.16f,spectrum[j]);
            }
            m.finish=84;
            Model(m,"Sugarwing",P(0,6.18f,-.63f),rot,start?1.06f:1.51f);
            m.finish=255;
            if(!start) return;
            for(int i=-12;i<12;i++) for(int j=0;j<2;j++)
                m.Box(P((i+.5f)*.47f,4.66f+.46f*j),new V(.47f,.46f,.31f),(i+j)%2==0?cream:ink,rot);
        }

        void CloudGarden()
        {
            var sea=new InkMesh{finish=25};
            V Low(float x,float z)=>new V(x,-45,z);
            // 47.5m cells over the same 760m span. A local seeded random tones them
            // without consuming the shared placement sequence used by the banks below.
            var seaRng=new System.Random(plan.seed);
            for(int ix=0;ix<16;ix++)
                for(int iz=0;iz<16;iz++)
                {
                    float x=-380+ix*47.5f,z=-380+iz*47.5f;
                    sea.Face(Low(x,z),Low(x,z+47.5f),Low(x+47.5f,z+47.5f),Low(x+47.5f,z),
                        cloudSea[seaRng.Next(cloudSea.Length)]);
                }
            Layer("Ground",sea,true,false);
            var banks=new InkMesh{finish=25};
            for(int j=0;j<5;j++)
                for(int k=0;k<26;k++)
                {
                    float radius=j==0?R(18,82):j*76+R(24,58);
                    float size=j==0?R(8,13):R(14,22)+j*2.47f;
                    // Even the tallest puff in an inner bank must stay below the lowest deck.
                    float height=j<=2? -size*1.63f-R(3,9):R(-23,37);
                    V p=Rad(PI*(k+j*.454f)/13)*radius+up*height;
                    banks.Oval(p,new V(2.61f,.48f,1.73f)*size,cloudBase[(j+k)%3],14,7);
                    for(int a=-2;a<=2;a++)
                    {
                        V c=p+new V(a*.85f,.29f,Sin(k+a*.93f)*.49f)*size;
                        int tint=cloudTop[((j+k+a)%3+3)%3];
                        banks.Oval(c,new V(1.09f,R(.63f,1.31f),1.13f)*size,tint,13,8);
                    }
                }
            Layer("Cloud sea",banks,false,false);
            var sugar=new InkMesh{finish=84};
            // The lower star at 244 reached into the returning lane at 353 m.
            // The wider bend at 221 clears both decks and the rescue arc.
            foreach(float s in new[]{78f,125f,221f,308f,348f,427f,482f})
            {
                int side=V.SignedAngle(Flat(route.Forward(s-9)),Flat(route.Forward(s+9)),up)>0?-1:1;
                V center=At(s,side*15,4.2f);
                var rot=Quaternion.LookRotation(Flat(center-route.Sample(s-24)));
                Model(sugar,"Sugarwing",center,rot,1.65f);
                for(int i=0;i<9;i++)
                {
                    float a=i*2*PI/9;
                    V p=center+rot*new V(5.33f*Cos(a),2.7f+4.34f*Sin(a),.73f*Cos(a));
                    sugar.Box(p,V.one*.57f,spectrum[i%7],rot*Quaternion.Euler(0,15,45));
                }
            }
            Layer("Sugar constellations",sugar,false,false);
            var dust=new InkMesh{finish=86};
            for(int i=0;i<190;i++)
            {
                float s=R(0,len);
                if(NearCrossing(s)) continue;
                V p=At(s,(i%2==0?1:-1)*R(10,23),R(1.8f,11));
                if(Distance(p)<9) continue;
                var rot=Quaternion.LookRotation(Flat(route.Forward(s-14)));
                float w=R(.064f,.27f);
                dust.Box(p,new V(w,2.17f*w,w),i%2==0?cream:gold,rot*Quaternion.Euler(0,0,45));
                dust.Box(p,new V(w,2.17f*w,w),cream,rot*Quaternion.Euler(0,0,-45));
            }
            Layer("Glints",dust,false,false);
            Halos();
        }
    }
}
