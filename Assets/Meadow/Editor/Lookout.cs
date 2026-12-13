using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        static void WindWheel(InkMesh m,float radius,int red,int blue)
        {
            for(int j=0;j<4;j++)
            {
                var a=Rad(PI*.5f*j)*radius;
                var b=Rad(PI*.5f*(j+1))*radius;
                var p=a*.74f+b*.64f;
                var q=a*.55f-b*.5f;
                var fold=a*.56f+b*.14f+V.back*.17f*radius;
                m.Triangle(V.zero,q,p,j%2==0?red:blue);
                m.Triangle(p,V.back*.09f*radius,fold,j%2==0?0xFFAA58:0x91F2EF);
                m.Triangle(q,fold,V.back*.152f*radius,white);
                m.Rod(q,p,.022f*radius,.024f*radius,0xFFE5AB,5);
            }
            m.Oval(V.back*.19f*radius,V.one*(.18f*radius),gold);
            m.Oval(V.back*.31f*radius,V.one*(.089f*radius),white);
        }

        void Lookout(InkMesh m)
        {
            // Edge-dressed, two-level split. Everything at the ends of the divider
            // shrinks to the road plane where the two routes meet.
            V Ridge(float s,float ratio)
            {
                V p=At(s,ratio*HillFork.Median(s));
                float nose=SmoothStep(0,1,InverseLerp(0,6,Min(s-111,170-s)));
                p.y=Lerp(p.y+.022f,t.Sample(s).y+HillFork.Deck(s)+.32f,nose);
                return p;
            }
            for(float s=HillFork.Divide;s<HillFork.Join;s+=.5f)
            {
                float e=s+.5f;
                if(s>=111 && e<=170)
                {
                    m.Face(Ridge(s,-1),Ridge(e,-1),Ridge(e,1),Ridge(s,1),0xCDB350);
                    foreach(int side in new[]{-1,1})
                    {
                        V a=Ridge(s,side),b=Ridge(e,side);
                        V foot=At(s,side*HillFork.Median(s),.018f);
                        V toe=At(e,side*HillFork.Median(e),.018f);
                        m.Face(foot,toe,b,a,(int)(s*2)%5==0?0x985039:0xAA683A);
                        if(s>=114 && e<=167) m.Beam(a,b,.086f,.095f,0xFFE6A0);
                        if(s%2==0 && s>=118 && s<=164)
                        {
                            m.Beam(foot,a+up*.14f,.11f,.11f,0x79432A);
                            m.Oval(a+up*.18f,V.one*.138f,gold);
                        }
                    }
                }
                if(s%1==0 && (s>=115 && s<=120 || s>=162 && s<=166))
                {
                    float size=SmoothStep(.3f,1,InverseLerp(0,5,Min(s-115,166-s)));
                    var leaf=Ridge(s,0);
                    m.Oval(leaf,new V(1.02f,.66f,.97f)*size,0x83AD34,9,5);
                    for(int j=-1;j<=1;j++)
                    {
                        V tip=leaf+(Around(s+j*1.41f)*.43f+up*.58f)*size;
                        m.Oval(tip,V.one*(.17f*size),j==0?0xFF6A4F:0xFFF29A,8,4);
                    }
                }
                if(s%3==0 && s>120 && s<161)
                {
                    V p=Ridge(s,0);
                    m.Oval(p,new V(1.28f,.84f,1.32f),0x8CBA3C);
                    m.Oval(p+up*.31f,new V(1.09f,.79f,1.02f),0xCDCC39);
                    for(int k=0;k<7;k++)
                    {
                        var v=Around(2.4f*k);
                        var tip=p+v*.94f+up*(.78f+.14f*Sin(k*6.3f+s));
                        m.Oval(tip,V.one*.18f,k%3==0?0xFF615D:0xFFF0A3,7,4);
                    }
                }
                if(s%4==0)
                {
                    var a=At(s,t.HalfWidth(s)+.48f);
                    var b=At(s+4,t.HalfWidth(s+4)+.48f);
                    m.Rod(a-up*3,a+up*.97f,.143f,.109f,0x814130);
                    m.Beam(a+up*.76f,b+up*.76f,.131f,.16f,0xD78447);
                }
            }
            RunoutMarkings();
            foreach(float s in new[]{122f,140,158})
            {
                V p=Ridge(s,0), hub=p+up*3.25f;
                m.Rod(p,hub,.124f,.075f,0x994A2E);
                var pivot=Motion("Weathercock",hub-Face(s)*V.forward*.22f,Face(s),V.forward*(s-69));
                var mill=new InkMesh();
                WindWheel(mill,1.16f,0xFF7E56,0xFAE365);
                Layer("Kinetic blossom "+s,mill.Bake("Breeze"),enamel,pivot,false);
            }
            // A pair of clean silhouettes introduces the two routes before the fan-out.
            foreach(int side in new[]{-1,1})
            {
                const float s=107;
                V p=At(s,side*9.31f,4.27f);
                m.Rod(p-up*6,p,.18f,.173f,0x593E39);
                V f=Face(s)*V.forward;
                m.Rod(p,p+f*.28f,1.66f,1.62f,white,24);
                m.Rod(p-f*.046f,p,1.54f,1.54f,side>0?0xAD4635:0x29658A,24);
                var icon=Motion("Lookout",p-f*.21f,Face(s),V.forward*(side==1?52:0));
                var sign=new InkMesh();
                if(side==1) WindWheel(sign,1.2f,0xFFF189,0x82E6A9);
                else JewelStar(sign,V.zero,1.26f);
                Part("Fork trail "+side,sign,icon);
            }
        }

        void RunoutMarkings()
        {
            var m=new InkMesh();
            // Two-tone downhill insert, clear of the item row at 136 m.
            for(int j=-6;j<6;j++)
            {
                float a=HillFork.Runout+j*.5f,b=a+.5f,x=HillFork.DraftX;
                for(int side=-1;side<=1;side+=2)
                {
                    float edge=HillFork.DraftHalf*side;
                    m.Face(At(a,x,.044f),At(b,x,.044f),At(b,x+edge,.044f),At(a,x+edge,.044f),0x217E94);
                    m.Face(At(a,x+edge,.044f),At(b,x+edge,.044f),At(b,x+edge+side*.17f,.044f),
                        At(a,x+edge+side*.17f,.044f),j%4==0?0xFFC95E:0xFFF3BD);
                    if(j%4!=0) continue;
                    float s=a;
                    m.finish=30;
                    m.Face(At(s-.21f,x,.079f),At(s+.36f,x,.079f),At(s-.28f,x+side*1.13f,.079f),
                           At(s-.86f,x+side*1.13f,.079f),0xABFFED);
                    m.finish=255;
                }
            }
            Layer("BoostPads",m.Bake("Meadow wind"),enamel,null,false);
        }
    }
}
