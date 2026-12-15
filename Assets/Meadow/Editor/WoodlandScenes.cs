using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void AmberGrove(InkMesh m)
        {
            int[] leaves={0xD44625,0xD86B21,0xF6AE29,0xFFCB4C,0xE04D31};
            var seed=new System.Random(701);
            float R(float a,float b)=>Lerp(a,b,(float)seed.NextDouble());

            // The low arch at the entrance gives way to a high gold arch at the orchard.
            foreach(int at in new[]{178,278,348,450,503})
            {
                for(int j=0;j<4;j++)
                {
                    float s=at+j*5.9f;
                    foreach(int side in new[]{-1,1})
                    {
                        V foot=At(s,side*R(8.82f,9.96f),-1.58f);
                        if(!Open(foot,.54f)) continue;
                        V right=Right(s)*side;
                        V stem=foot+up*R(6.1f,7.9f)+right*.33f;
                        V fork=stem+up*R(2.52f,3.05f)-right*R(1.29f,2.71f);
                        m.Rod(foot,stem,.72f,.42f,0x864B36,10);
                        m.Rod(stem,fork,.467f,.318f,0x945338);
                        for(int k=-1;k<=1;k++)
                        {
                            V tip=fork+up*R(1.34f,2.47f)+right*(k*2.35f-1.42f)+t.Forward(s)*R(-2.13f,2.13f);
                            m.Rod(fork,tip,.279f,.106f,0x8B4B31);
                            V crown=tip+up*.92f;
                            int c=(at+j+side+k)%leaves.Length;
                            m.finish=209;
                            m.Oval(crown,new V(3.17f,2.17f,3.22f),leaves[c],16,10);
                            for(int u=0;u<4;u++)
                            {
                                V sprig=crown+Around(u*1.58f+at)*1.85f+up*R(-.8f,.97f);
                                m.Oval(sprig,new V(1.72f,1.49f,1.86f),leaves[(c+1)%leaves.Length],12,7);
                            }
                            m.finish=255;
                        }
                        if(j%2==0)
                        {
                            V p=fork-right*1.67f;
                            V light=p-up*1.51f;
                            m.Rod(fork,p,.13f,.083f,cedar);
                            m.Rod(p,light,.033f,.03f,coffee,5);
                            m.finish=14;
                            m.Oval(light,new V(.34f,.46f,.349f),0xFFBF57);
                            m.finish=255;
                            m.Rod(light+up*.39f,light+up*.52f,.247f,.16f,coffee);
                            Glow(light,1.89f,0xFF9E23,90);
                            Glow(light,1.56f,0xFFC968,53,up*-4.21f+right*-1.25f);
                        }
                        V roots=foot+up*1.31f;
                        for(int k=-2;k<=2;k++)
                        {
                            V end=roots+t.Forward(s)*k*.79f-right*.94f;
                            m.Rod(roots+up*.85f,end,.29f,.085f,0xAC693F,6);
                        }
                    }
                }
            }

            // Small islands of flowers and saffron milk caps on the outside of bends.
            // Leave the gaps in the canopy for a clear view of the next key.
            int bed=0;
            foreach(int centre in new[]{29,48,97,123,142,215,234,249,296,315,339,376,396,429,477,491,532,557,577})
            {
                int side=bed++%2==0?-1:1;
                if(centre>270 && centre<345) side=-1;
                if(centre>360 && centre<422) side=1;
                for(int k=-1;k<=1;k++)
                {
                    float s=centre+3.16f*k;
                    Plant("ConfettiHedge",s,side*(k==0?10.3f:9.76f),k==0?1.09f:.78f,12*k);
                    if(k!=0) continue;
                    V p=Soil(s,8.72f*side,.12f);
                    if(!Open(p,.59f)) continue;
                    for(int i=-1;i<=1;i++)
                    {
                        V root=p+t.Forward(s)*(.83f*i)-Right(s)*(.21f*Abs(i)*side);
                        float h=i==0?1.27f:i==1?.72f:.54f;
                        V cap=root+up*h;
                        m.Rod(root-up*.24f,cap,.22f*h,.13f*h,0xFFE39A,8);
                        m.Oval(cap-up*(.062f*h),new V(.562f,.19f,.562f)*h,0xFFECC4,10,4);
                        m.Oval(cap+up*(.087f*h),new V(.611f,.352f,.611f)*h,i==0?0xDA4834:0xFFAA2E,10,6);
                        for(int j=0;j<6;j++)
                        {
                            V fleck=cap+(Around(j*PI/3+centre)*.392f+up*.346f)*h;
                            m.Oval(fleck,V.one*(.078f*h),0xFFF9D6,6,3);
                        }
                    }
                }
            }

            var flecks=new InkMesh();
            foreach(int centre in new[]{65,184,243,311,329,385,400,459,523,558})
            for(int i=0;i<56;i++)
            {
                int side=i%2==0?1:-1;
                float s=centre+R(-17,17);
                V p=At(s,side*R(4.36f,5.92f),.041f);
                Q rot=Q.AngleAxis(R(0,360),up);
                int c=leaves[seed.Next(leaves.Length)];
                float r=R(.09f,.24f);
                for(int j=0;j<10;j++)
                {
                    V Petal(int k)=>p+rot*Around(k*PI/5)*(k%2==0?r:r*.49f);
                    flecks.Triangle(p+up*.033f,Petal(j),Petal(j+1),c);
                }
            }
            Layer("Leaf paint",flecks.Bake("Autumn scatter"),enamel,null,false);
            // The same two brass keys hang over the end of each drift zone.
            for(int j=0;j<2;j++)
            {
                int sign=j==0?-1:1;
                for(int k=0;k<6;k++)
                {
                    float s=(j==0?302:382)+k*7;
                    V foot=At(s,sign*8.42f,-2.17f);
                    if(!Open(foot,.037f)) continue;
                    V cap=foot+up*(k==5?5.16f:3.76f);
                    m.Rod(foot,cap,.172f,.108f,cedar,10);
                    V mount=cap+up*.89f;
                    V hook=mount-Right(s)*sign*.63f;
                    m.Rod(cap,mount+up*.13f,.129f,.101f,0x975333);
                    m.Rod(mount+Right(s)*sign*.21f,hook,.091f,.059f,0x69383F);
                    m.Rod(cap+up*.449f,V.Lerp(hook,mount,.32f),.066f,.065f,0xAD5737);
                    m.Oval(cap,V.one*.199f,0xF79639,9,5);
                    m.Oval(mount+up*.16f,V.one*.118f,gold,9,5);
                    Pendulum(m,hook,k==5?1.14f:.938f,k%2==1?0xFFC569:0xFF9A49);
                }
            }
        }

        void MoonGrove(InkMesh m)
        {
            int[] caps={0x05ABDD,0xED5894,0x957AFF,0x41E0CC};
            foreach(int side in new[]{-1,1})
            for(int j=0;j<35;j++)
            {
                float s=j*13.4f+(side+1)*2.54f;
                if(Courses.CourseDrop.Open(t.CourseId,s,side,3)) continue;
                float x=side*(t.HalfWidth(s)+2.37f+.32f*Sin(3.6f*j));
                V root=At(s,x,-1.6f);
                if(!Open(root,.061f)) continue;
                for(int i=-1;i<=1;i++)
                {
                    int which=(j*17+i+5)%4;
                    int c=caps[which];
                    V foot=root+t.Forward(s)*1.14f*i;
                    float h=2.38f+(i==0?1.04f:.17f)+.49f*Sin(s);
                    float r=i==0?1.1f:.62f;
                    V crown=foot+up*h;
                    m.Rod(foot,crown,.21f*r,.15f*r,0x8E9FC8);
                    m.Oval(crown,new V(r,.64f*r,r),c,12,6);
                    m.finish=15;
                    m.Oval(crown-up*.18f*r,new V(r*1.016f,.121f*r,r*1.016f),0xA6F5E6);
                    for(int spot=0;spot<7;spot++)
                    {
                        V p=crown+(Around(spot*.898f)*.61f+up*.491f)*r;
                        m.Oval(p,new V(.16f,.084f,.134f)*r,0xFFF6CB,6,4);
                    }
                    m.finish=255;
                    Glow(crown-up*.23f,r*2.84f,c,168);
                }
            }
            // Find each real lip directly in the imported trail instead of relying on a
            // second list of launch points. The lamp count previews the combo step.
            int level=0;
            for(int j=1;j<t.Count;j++)
            {
                if(t.Point(j-1).y-t.Point(j).y<1) continue;
                level++;
                float s=t.Length*j/t.Count-3.06f;
                V a=At(s,-7.55f,6.63f),b=At(s,7.55f,6.63f);
                m.Rod(a,b,.25f,.25f,0x6B453C);
                for(int side=-1;side<=1;side+=2)
                {
                    V top=side==1?b:a;
                    m.Rod(top-up*8,top+up*.45f,.37f,.26f,0x694038);
                    for(int k=0;k<8;k++)
                    {
                        V p=top-Right(s)*side*(k*.74f)+up*.53f;
                        m.Oval(p,new V(1.27f,.75f,.94f),k%2==0?0x357455:0x39AC78);
                    }
                }
                for(int i=0;i<level;i++)
                {
                    V p=(a+b)*.5f+Right(s)*(i-(level-1)*.5f)*1.64f;
                    V lantern=p-up*1.41f;
                    m.Rod(p,lantern,.074f,.063f,0xF0C940);
                    m.finish=14;
                    m.Oval(lantern,new V(.52f,.66f,.52f),0xFFD46B,11,7);
                    m.finish=255;
                    Glow(lantern,2.65f,0xFFAB53,187);
                    m.Rod(lantern-up*.68f,lantern-up*.54f,.28f,.37f,0x923B35);
                    m.Rod(lantern+up*.56f,lantern+up*.68f,.33f,.27f,0x923B35);
                }
            }
            foreach(float s in new[]{18f,65,109,144,175,231,368,417,462})
            {
                V p=At(s,4.46f,13.91f);
                Glow(p,5.1f,0x7DD3FF,57,new V(-5.17f,-15.39f,2.33f));
                for(int j=0;j<22;j++)
                {
                    V light=At(s+Sin(j*5f)*12,Sin(j*3.71f)*6.41f,1.19f+4.56f*Abs(Cos(j*4.1f)));
                    Glow(light,.37f+.41f*Abs(Sin(j)),j%2==0?0xD9FF65:0x5EFFF4,180);
                }
            }
        }
    }
}