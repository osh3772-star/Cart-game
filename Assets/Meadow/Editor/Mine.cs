using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Mine(InkMesh m)
        {
            var rng=new System.Random(361);
            float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            int[] tip={0x87F2FF,0xFF97F4,0x7BE6FF,0x9DFFF4};
            // Thin mineral shelves flank the winding, downhill approach to the tunnel.
            foreach(float start in new[]{94f,192,306,418})
            {
                float end=start+(start==94?48:39);
                foreach(int side in new[]{-1,1})
                {
                    for(float s=start;s<end;s++)
                    {
                        m.finish=83;
                        m.Face(At(s,side*6.65f,.24f),At(s+1,side*6.65f,.24f),
                               At(s+1,side*9.5f,.49f),At(s,side*9.5f,.49f),0x0FA6C3);
                        m.finish=255;
                        if(s%3!=0) continue;
                        V p=At(s,side*R(7.65f,8.64f),.18f);
                        float h=R(1.41f,3.61f);
                        if(!Open(p,.07f)) continue;
                        m.Oval(p,new V(1.07f,.72f,1.01f),0x483C6F);
                        for(int i=-1;i<=1;i++)
                        {
                            int j=rng.Next(4);
                            V line=(up+t.Forward(s)*.26f*i+Right(s)*R(-.16f,.16f)).normalized;
                            V a=p+t.Forward(s)*i*.49f;
                            float size=h*(i==0?1:.57f);
                            V b=a+line*size;
                            Spar(m,a,line*(size+.61f),.381f,j==1,s+i*37);
                            Glow(b,1.96f,tip[j],151);
                        }
                        if(s%4!=0) continue;
                        V pour=At(s,side*9.44f,8.95f);
                        m.finish=83;
                        for(int k=0;k<5;k++)
                        {
                            var v=t.Forward(s)*k*.25f;
                            m.Rod(pour+v,p+v,.174f,.306f,k%2==0?0x2096C9:0x3CB7CE,6);
                        }
                        m.finish=255;
                        for(int k=0;k<12;k++)
                        {
                            V b=p+Around(k*2.39f)*R(.41f,1.04f)+up*R(.12f,.57f);
                            m.Oval(b,V.one*R(.13f,.41f),0x82E6EE,6,4);
                        }
                        Glow(pour,2.48f,0x40DDBE,117,p-pour);
                    }
                }
            }
            // The quartz gate frames the moving rock. Alternating inlaid brass and
            // black bars allow the hazard silhouette to read against a warm backlight.
            foreach(float s in new[]{282f,300})
            {
                V a=At(s,-7.64f,7.12f),b=At(s,7.64f,7.12f);
                m.Beam(a,b,.78f,.98f,0x5B3344);
                m.Beam(a-up*.46f-t.Forward(s)*.4f,b-up*.46f-t.Forward(s)*.4f,.19f,.16f,gold);
                foreach(int side in new[]{-1,1})
                {
                    V p=side<0?a:b;
                    m.Rod(p-up*8,p,.78f,.52f,0x3E304F,8);
                    for(int j=0;j<7;j++)
                    {
                        V v=p-up*j;
                        m.Rod(v,v-up*.24f,.792f,.802f,j%2==0?0xC7864D:0xF7B54A,8);
                    }
                    m.Rod(p-up*2.6f,p-Right(s)*side*2.43f,.31f,.32f,0x714857);
                }
                for(int i=-5;i<=5;i++)
                {
                    V p=At(s,i*1.19f,6.64f);
                    m.Rod(p,p-up*(i%2==0?1.16f:.82f),.26f,.029f,0xB4A6BC,7);
                }
                var sign=Motion("Caution",At(s-.63f,0,6.96f),Face(s),V.zero);
                var lockPlate=new InkMesh();
                lockPlate.Rod(V.zero,V.back*.22f,2.12f,1.97f,0xD8852E,8);
                lockPlate.Rod(V.back*.22f,V.back*.27f,1.78f,1.79f,0x643B55,8);
                lockPlate.finish=18;
                lockPlate.Rod(new V(0,-.34f,-.39f),new V(0,1.28f,-.39f),.14f,.406f,0xFFCD46);
                lockPlate.Oval(new V(0,-.96f,-.39f),V.one*.281f,0xFFFF83);
                Part("Caution "+s,lockPlate,sign);
                Glow(At(s-1.52f,0,6.88f),2.31f,0xFFAB54,129);
            }
            for(int i=0;i<9;i++)
            {
                float s=54+47*i;
                if(Abs(s-172)<21 || Abs(s-291)<21 || Abs(s-394)<22) continue;
                var colony=Motion("Bats",At(s,0,7.85f),Face(s),new V(2.14f,.88f,0));
                var bats=new InkMesh();
                for(int j=0;j<7;j++)
                {
                    var p=new V(R(-3.16f,3.16f),R(-.57f,1.87f),R(-4,4));
                    bats.Oval(p,new V(.166f,.23f,.248f),0x291934,7,4);
                    for(int side=-1;side<=1;side+=2)
                    {
                        V dx=V.right*side;
                        bats.Triangle(p,p+dx*.42f+up*.3f,p+dx*.34f-up*.24f,0x34234A);
                        bats.Triangle(p+dx*.34f-up*.24f,p+dx*.42f+up*.3f,p+dx*.85f+up*.09f,0x2A2146);
                        bats.finish=15;
                        bats.Oval(p+dx*.074f+V.back*.218f,V.one*.037f,0xFFE58D,6,3);
                        bats.finish=255;
                    }
                }
                Part("Wingbeats "+i,bats,colony);
            }
        }
    }
}
