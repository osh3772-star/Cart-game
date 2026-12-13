using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        static V Around(float a)=>new V(Cos(a),0,Sin(a));

        void Underwater(InkMesh m)
        {
            var lake=TravelProfile.For(n);
            bool reef=n==11;
            int seed=n*151;
            var rng=new System.Random(seed);
            float R(float low,float high)=>Lerp(low,high,(float)rng.NextDouble());
            int[] stone=reef?new[]{0x135E85,0x2588A5,0x19AAA3}:
                n==2?new[]{0x285489,0x247FA3,0x2898AC}:new[]{0x1D6869,0x4B8994,0x5DA58C};
            int[] coral={0xFF6377,0xFA9660,0xFF9AC2,0xAA76FC,0xFFA456};
            foreach(int side in new[]{-1,1})
            {
                for(float s=lake.Start+9;s<lake.End-8;s+=R(1.43f,2.74f))
                {
                    float depth=lake.Depth(s,t.Sample(s).y);
                    if(depth<.93f) continue;
                    int index=rng.Next(3);
                    V p=At(s,side*R(7.33f,7.96f),-.26f);
                    float h=R(.67f,Min(1.52f,depth*.55f));
                    float r=R(.84f,1.43f);
                    m.Oval(p+up*.11f,new V(r,h,r*.913f),stone[index],10,6);
                    if(rng.NextDouble()<.35)
                    {
                        V a=At(s+.63f,side*7.58f,.48f);
                        Scenic("StreamStone",a,Q.Euler(0,R(-180,180),0),new V(.89f,1.32f,.97f));
                    }
                    float H=Min(depth*.82f,R(1.68f,3.26f));
                    V start=p+up*h*.61f;
                    if(reef && rng.NextDouble()<.71)
                        FanCoral(m,start,Face(s),H*.78f,coral[rng.Next(coral.Length)],rng);
                    else
                        RibbonWeed(m,p-Right(s)*side*.62f,Face(s),H,n==2?0x25CCCF:0x44D982);
                    for(int k=0;k<4;k++)
                    {
                        V pebble=At(s+R(-.6f,.6f),side*R(6.12f,7.01f),R(.019f,.09f));
                        float size=R(.07f,.24f);
                        m.Oval(pebble,new V(size,size*.77f,size*.85f),k==0?0xFFCE99:0xA6D2C1,6,4);
                    }
                    if(depth<2.3f) continue;
                    if(reef)
                    {
                        V outcrop=At(s,side*R(11,14),-1.73f);
                        m.Oval(outcrop,new V(3.03f,2.63f,3.32f),stone[(index+1)%3],10,6);
                        if(index==1)
                            FanCoral(m,outcrop+up*2,Face(s),3.12f,coral[rng.Next(coral.Length)],rng);
                    }
                    else if(index==1)
                    {
                        // Lotus stems reach the underside of the water, visible before surfacing.
                        V basePoint=At(s,side*7.11f,.08f);
                        V dest=At(s+1.3f,side*6.92f);
                        dest.y=lake.Level+.07f;
                        V elbow=(basePoint+dest)*.5f+Right(s)*side*.32f;
                        m.Rod(basePoint,elbow,.067f,.05f,0x5EAE48);
                        m.Rod(elbow,dest,.052f,.04f,0x78CB63);
                        Lotus(m,dest,R(.65f,1.09f),rng.NextDouble()>.38);
                    }
                }
            }
            if(!reef)
            {
                WaterGardens(m,lake);
                return;
            }
            var shells=stage.performance.shells=new TourMotion.Oyster[3];
            for(int i=0;i<shells.Length;i++)
            {
                float s=148+i*15;
                int sign=i==1?1:-1;
                var mount=Node("Pearl bed "+i);
                mount.SetPositionAndRotation(At(s,sign*7.78f,.36f),Face(s)*Q.Euler(0,sign*39,0));
                var top=new InkMesh();
                var basePlate=new InkMesh();
                var pearl=new InkMesh();
                ShellFan(top,V.zero,1.78f);
                ShellFan(basePlate,V.zero,1.69f);
                basePlate.Oval(new V(0,.8f,-.093f),new V(.94f,.76f,.223f),0xFFCEB6,14,7);
                ShellPearl(pearl,V.zero,1.56f);
                var hinge=Part("Shell base "+i,basePlate,mount);
                hinge.localRotation=Q.Euler(-89,0,0);
                shells[i]=new TourMotion.Oyster
                {
                    fan=Part("Shell hinge "+i,top,mount),
                    pearl=Part("Shell pearl "+i,pearl,mount)
                };
            }
            // A coral window rises through the surface. The navigable centre stays wide.
            foreach(float s in new[]{156f,186f})
            {
                V Pole(float a)=>At(s,9.31f*Cos(a),7.9f*Sin(a)-.56f);
                for(int i=0;i<=12;i++)
                {
                    float a=i*PI/12;
                    V centre=Pole(a);
                    float r=i is 0 or 12?2.21f:i is 1 or 11?1.8f:1.36f;
                    m.finish=216;
                    m.Oval(centre,new V(r,r*1.06f,r*1.41f),stone[i%3],12,7);
                    for(int j=0;j<3;j++)
                    {
                        V nub=centre+Face(s)*new V(.61f*Sin(i+j),.79f*Cos(j*2.2f),j-1)*r;
                        m.Oval(nub,new V(.54f,.68f,.75f)*r,stone[(i+j)%3],9,5);
                    }
                    m.finish=255;
                    V tuft=centre+up*r*.73f-t.Forward(s)*1.05f;
                    if(i%2==0)
                        FanCoral(m,tuft,Face(s),R(1.42f,2.4f),coral[rng.Next(coral.Length)],rng);
                    else
                        RibbonWeed(m,tuft,Face(s),1.42f,0x2CD2AE);
                    V pearl=centre-t.Forward(s)*r*1.31f;
                    m.finish=19;
                    m.Oval(pearl,V.one*.189f,i%2==0?0x97FFEE:0xFFE78A);
                    m.finish=255;
                }
            }
        }

        static void RibbonWeed(InkMesh m,V foot,Q q,float h,int hue)
        {
            // The tips sway in the shader, weighted by distance from the roots.
            for(int k=-3;k<=3;k++)
            {
                float size=h*(1-Abs(k)*.15f);
                V P(float u,float side)=>foot+q*new V(k*.174f*u+side*.122f*(1-u*u)+.16f*Sin(u*4.4f+k)*u,
                                                      size*u,.255f*Cos(2*k)*u);
                for(int i=0;i<5;i++)
                {
                    float u=.2f*i,v=u+.2f;
                    m.Frond(P(u,-1),P(v,-1),P(v,1),P(u,1),i>2?hue:0x098D83,
                        (byte)(164+i*2),(byte)(166+i*2));
                }
            }
            m.finish=255;
        }

        static void FanCoral(InkMesh m,V start,Q q,float h,int hue,System.Random rng)
        {
            // Vary forks deterministically. Rounded stalks keep their silhouette in profile.
            void Twig(V a,float length,float angle,int depth)
            {
                V direction=new V(Sin(angle),Cos(angle),(float)rng.NextDouble()*.44f-.22f);
                V b=a+q*direction*length;
                float r=length*.195f;
                m.Rod(a,b,r,r*.72f,hue,7);
                m.Oval(b,V.one*(r*.84f),depth>0?hue:0xFFE0A9,7,4);
                if(depth==0) return;
                Twig(b,length*.73f,angle*.77f+.46f,depth-1);
                Twig(b-q*direction.normalized*length*.23f,length*.64f,angle*.73f-.69f,depth-1);
            }
            Twig(start,h*.426f,-.17f,3);
            Twig(start,h*.322f,.92f,2);
        }

        static void Lotus(InkMesh m,V p,float r,bool flower)
        {
            m.Disk(p,r,r*.89f,0x56C46F,18,r*7,.39f);
            if(!flower) return;
            p+=up*.07f;
            m.Oval(p,V.one*(.21f*r),0xFFD558);
            for(int j=0;j<12;j++)
            {
                V v=Around(j*2.3999f);
                V b=p+(v*(j<7?.39f:.23f)+up*(j<7?.22f:.42f))*r;
                m.Rod(p,b,.168f*r,.031f*r,j<7?0xF685BC:0xFFD5DA,7);
            }
        }

        void Wetland(InkMesh m)
        {
            if(n==2)
            {
                // Pools of light on the long run to the pier and the outer boost line.
                foreach(float s in new[]{57f,77,98,119,255,269,291,312,324,365,385,415,434})
                {
                    int side=Cos(s*.31f)>0?1:-1;
                    RoadLamp(m,At(s,side*8.45f,-.82f),1.36f,0xFFD158);
                    if(s>62 && s<121 || s>375)
                    {
                        V a=At(s,-8.24f,7.1f),b=At(s,8.24f,7.1f);
                        m.Rod(a-up*10,a,.14f,.091f,0x764537);
                        m.Rod(b-up*10,b,.14f,.091f,0x764537);
                        Festoon(m,a,b,1.09f,14,true,0xFF8664,0x47DEFF);
                    }
                }
                for(int j=0;j<14;j++)
                {
                    float s=151+j*6.37f;
                    V p=At(s,(j%2==0?1:-1)*7.98f);
                    p.y=-.17f;
                    Lotus(m,p,1.04f,j%4!=0);
                }
                for(int i=0;i<5;i++)
                {
                    var lights=Motion("Glowflies",At(50+i*86,i%2==0?8:-8,2.16f),Face(50+i*86),new V(.48f,.58f,0));
                    var stars=new InkMesh{finish=13};
                    for(int j=-24;j<=24;j++)
                    {
                        V p=new V(2.1f*Sin(j*4.71f),1.41f*Cos(j*2.461f)+.73f*Sin(j*5.1f),j*.68f);
                        stars.Oval(p,V.one*(.068f+.024f*Sin(j*17)),j%3==0?0xB1FFE2:0xFFDC67,6,3);
                    }
                    Layer("Motes Lake "+i,stars.Bake("Glowflies"),enamel,lights,false);
                }
                return;
            }
            Brook(m);
            Millstream(m);
            Plant("ReedInn",194,-17.7f,1.02f,14);
            Plant("ReedInn",372,18.4f,.88f,-13);
            Plant("ReedInn",500,-16.9f,1.04f,8);
            Plant("ReedInn",516,-22.6f,.94f,21);
            for(int i=0;i<13;i++)
            {
                float s=348+16*i;
                int sign=i%2==0?1:-1;
                if(i%3==0)
                {
                    V p=Soil(s,sign*13.82f,.19f);
                    if(Open(p,4.57f)) PaintedWood.Tree(m,p,1.17f,s,(i/3)%3,true);
                }
                Plant("ConfettiHedge",s,sign*10.35f,.92f);
                Plant("ConfettiHedge",s+2.35f,sign*10.1f,.71f);
            }
            for(int k=0;k<3;k++)
            {
                float s=k==0?91:k==1?141:352.5f;
                V p=At(s,12.4f); p.y=2.45f;
                if(k==2) p=Soil(s,-11.64f,-2.77f);
                Q rotation=Face(s)*Q.Euler(0,k==2?-63:71,0);
                var axle=Motion("Millrace",p,rotation,V.forward*(k==0?23:-26));
                var wheel=new InkMesh();
                for(int i=0;i<18;i++)
                {
                    float a=i*PI/9;
                    V d=Rad(a),e=Rad(a+PI/9);
                    foreach(float z in new[]{-.67f,.67f})
                    {
                        V off=V.forward*z;
                        wheel.Beam(off+2.95f*d,off+2.95f*e,.23f,.26f,0x915035);
                        if(i%2==0) wheel.Rod(off,off+d*2.96f,.138f,.126f,0xBC7039);
                        wheel.Oval(off+2.95f*d+V.forward*z*.17f,V.one*.093f,gold,6,4);
                    }
                    wheel.Box(d*3.03f,new V(.84f,.19f,1.62f),0xF6AC51,Q.Euler(0,0,a*Rad2Deg));
                }
                wheel.Rod(V.back*.93f,V.forward*.93f,.46f,.46f,0x603A31,12);
                wheel.Oval(V.back*.96f,V.one*.24f,gold);
                Part("Waterwheel "+k,wheel,axle);
                V post=p+rotation*V.forward*1.2f;
                m.Beam(post-up*5,post+up*.5f,.68f,.58f,0x653B2F);
                m.Rod(post,p,.28f,.28f,0x753D2B);
                for(int j=0;j<12;j++)
                {
                    V spray=p+rotation*new V(-2+j*.34f,-2.36f,-.74f+Sin(j*1.81f)*.42f);
                    m.Oval(spray,V.one*(.184f+.16f*Sin(j*.32f)),0xCAFFFF);
                }
            }
            for(int j=0;j<36;j++)
            {
                float s=84+j*2.04f;
                V p=At(s,10.28f+Cos(j*3.31f)); p.y=.056f;
                if(j%4==0) Lotus(m,p,.85f,true);
                else
                for(int k=-2;k<=2;k++)
                {
                    V a=p+Right(s)*.13f*k;
                    V b=a+up*(1.36f+.46f*Sin(14*j+k))+t.Forward(s)*.25f*k;
                    m.Rod(a-up*.4f,b,.051f,.033f,0x719337,5);
                    m.Rod(b-up*.36f,b+up*.13f,.091f,.082f,0x986031,6);
                }
            }
        }
    }
}
