using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // The low river bank gives way to a wind-bell walk. Shorter ribbons on the
        // left, high flying swallows on the right signal which lane has the jump.
        void Brook(InkMesh m)
        {
            int[] dye={0xE43C52,0x057C92,0xEF793E,0x31ABA3};
            int[] glass={0xFFAC80,0x6CECFF,0xFFE495,0x8AFCBD};
            int group=0;
            foreach(int s in new[]{12,36,175,202,218,242,270,292,326,363,395,431,468,486,534,552,580})
            {
                int side=group++%2==0?1:-1;
                if(s==175 || s==218) side=1;
                V sideDir=Right(s)*side;
                V forward=Face(s)*V.forward;
                V centre=Soil(s,side*12.23f,.24f);
                if(!Open(centre,3.9f)) continue;
                if(s>=169 && s<=290 || s==36 || s==534)
                {
                    V elbow=centre+sideDir*.75f+up*3.62f;
                    m.Rod(centre-up*.72f,elbow,.71f,.48f,0x805336,9);
                    for(int h=0;h<5;h++)
                    {
                        V arm=Around(h*PI*.4f+s);
                        V fork=elbow+arm*1.02f+up*1.72f;
                        V tip=fork+arm*1.69f+up*(.84f+Sin(h+s));
                        m.Rod(elbow,fork,.37f,.19f,0x935B3F,7);
                        m.Rod(fork,tip,.20f,.12f,0x955B3B,6);
                        m.Oval(tip,new V(2.08f,1.47f,2.12f),h%2==0?0x84BC49:0x9FCF4E,10,6);
                        for(int j=0;j<10;j++)
                        {
                            V ray=Around(j*.272f+h*PI*.4f+s-1.24f);
                            V edge=V.Cross(up,ray);
                            V a=tip+ray*1.35f+up*.38f;
                            V b=a+ray*.67f-up*(1.36f+.26f*Sin(j+s));
                            V c=b+ray*.138f-up*(1.96f+.69f*Sin(j*3.57f+s+h));
                            int tint=j%3==0?0xBADE5A:j%3==1?0x87BF3C:0x5EAD47;
                            m.Frond(a-edge*.263f,b-edge*.217f,b+edge*.217f,a+edge*.263f,tint,164,168);
                            m.Frond(b-edge*.217f,c,c,b+edge*.217f,tint,168,176);
                            for(int k=0;k<4;k++)
                            {
                                V start=V.Lerp(b,c,k*.211f);
                                V leaf=start+edge*((k%2==0?1:-1)*.43f)-up*.49f;
                                m.Frond(start,leaf,leaf,start-up*.34f,tint,169,176);
                            }
                        }
                    }
                }
                for(int k=-3;k<=3;k++)
                {
                    float d=s+k*1.04f;
                    V rock=Soil(d,side*(9.46f+Cos(k*3.21f)*.33f),.17f);
                    if(!Open(rock,.98f)) continue;
                    float r=.69f+Sin(k*1.76f+s)*.177f;
                    m.Oval(rock,new V(r,.67f*r,r*1.14f),k%2==0?0xA5B79D:0x90A78C,8,5);
                    for(int j=0;j<4;j++)
                    {
                        V a=rock+forward*(j*.184f-.21f)+sideDir*(k%2==0?.48f:.31f);
                        V b=a+up*(1.32f+.36f*Sin(j*2.16f+s+k))+forward*(j*.231f-.3f);
                        m.Frond(a-sideDir*.095f,b,b,a+sideDir*.095f,j%3==0?0xA5D551:0x67A847,164,176);
                        if((k+j)%4!=1) continue;
                        m.Rod(a-up*.3f,b,.042f,.031f,0x6C912E,5);
                        m.Rod(b-up*.21f,b+up*.182f,.101f,.091f,0xA25D33,6);
                    }
                    if(k==0 || k==2)
                    {
                        V flower=rock+up*.81f-sideDir*.34f;
                        for(int j=0;j<9;j++)
                        {
                            V bud=flower+Around(j*2.322f)*.4f+up*.16f*(j%3);
                            int ink=j%4==0?0xCCE8FA:j%4==1?0x8CCDF9:j%4==2?0x99A7FF:0xD3B6FF;
                            m.Oval(bud,V.one*.267f,ink,7,4);
                            m.Oval(bud-sideDir*.209f+up*.081f,V.one*.071f,white,5,3);
                        }
                    }
                }
            }

            // Ceramic wind bells with hand-painted waves, a striker and two-tone
            // paper tails. Only their tips flutter. Keep the line above the jump.
            int index=0;
            foreach(int s in new[]{41,58,307,319,331,482,510,543})
            {
                bool jump=s>=300 && s<340;
                float height=jump?8.94f:8.27f;
                V a=At(s,-8.51f,height),b=At(s,8.51f,height);
                if(!Open(a,.21f) || !Open(b,.21f)) continue;
                foreach(V p in new[]{a,b})
                {
                    m.Rod(p-up*12,p+up*.52f,.194f,.147f,0x8F4F32,10);
                    for(int k=0;k<3;k++)
                    {
                        V c=p-up*(.73f+.32f*k);
                        m.Rod(c-up*.142f,c,.189f,.188f,k==1?0xD1543F:0xFFF0BF,10);
                    }
                    m.Oval(p+up*.65f,V.one*.27f,0xF6A542);
                }
                V Cord(int i)=>V.Lerp(a,b,i/12f)-up*(Sin(i*PI/12)*.82f);
                for(int j=0;j<12;j++)
                {
                    V p=Cord(j),q=Cord(j+1);
                    m.Rod(p,q,.046f,.046f,0x75402E,6);
                    int swatch=jump?(j>=6?0:1):(j+index)%4;
                    float size=j%2==0?.9f:1.08f;
                    if(jump && j>=6) size=1.24f;
                    WindBell(m,(p+q)*.5f,Face(s),size,glass[swatch],dye[swatch]);
                }
                index++;
            }
            Seabirds(318,-8.94f,6.21f,true);
        }

        static void WindBell(InkMesh m,V anchor,Q q,float size,int wash,int dye)
        {
            V basePoint=anchor-up*.61f*size;
            V B(float x,float y,float z=0)=>basePoint+q*new V(x,y,z)*size;
            m.Rod(anchor,basePoint,.029f,.024f,0x5C3C3F,5);
            m.Oval(basePoint,new V(.308f,.323f,.308f)*size,wash,10,6);
            m.Rod(B(0,-.14f),B(0,-.063f),.312f*size,.3f*size,white,10);
            m.Rod(B(0,-.18f),B(0,-.138f),.324f*size,.322f*size,dye,10);
            m.Oval(B(-.12f,.096f,-.266f),new V(.063f,.104f,.033f)*size,white,6,4);
            m.Oval(B(0,.312f),V.one*.074f*size,gold,6,4);
            m.Rod(B(0,-.27f),B(0,-.61f),.024f,.021f,0x70432A,5);
            m.Oval(B(0,-.42f),V.one*(.077f*size),0xE79239,6,4);
            V L(float y)=>B(-.131f,y,-(y+.63f)*.17f);
            V R(float y)=>B(.131f,y,-(y+.63f)*.17f);
            m.Frond(L(-.61f),L(-1.13f),R(-1.13f),R(-.61f),dye,164,172);
            m.Frond(L(-1.13f),L(-1.22f),R(-1.22f),R(-1.13f),white,172,174);
            m.Frond(L(-1.22f),L(-1.31f),R(-1.31f),R(-1.22f),dye,174,176);
        }
    }
}
