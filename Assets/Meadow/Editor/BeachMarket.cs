using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // The board and shopkeeper in the supplied island are a single facade.
        // Continue its actual wall line. Leave the carved lettering and menu clear.
        static void ChowderHouse(InkMesh m)
        {
            var q=Q.Euler(0,90,0);
            V P(float x,float y,float z)=>new V(76.12f,4.62f,-35.94f)+q*new V(x,y,z);
            const int wood=0x864633,red=0xD94439,clay=0xFC8352,turquoise=0x167D84;
            m.Box(P(0,3.56f,4.19f),new V(12.46f,10.31f,6.64f),0xAE6846,q);
            m.Box(P(.33f,-.21f,-.57f),new V(14.6f,.589f,4.23f),wood,q);
            for(int k=0;k<8;k++) m.Box(P(.28f,.106f,-2.51f+k*.495f),new V(14.5f,.137f,.47f),k%3==0?0xCD8549:0xE49D58,q);
            foreach(int side in new[]{-1,1})
            {
                for(int j=0;j<13;j++)
                {
                    float z=1+j*.483f;
                    m.Box(P(side*6.263f,3.29f,z),new V(.189f,9.94f,.47f),j%2==0?0xD68A45:0xD49455,q);
                }
                m.Box(P(side*6.24f,3.91f,6.96f),new V(.482f,10.26f,.462f),wood,q);
                V ridge=P(0,11.55f,3.31f);
                m.Triangle(P(-6.25f,8.74f,3.31f+side*3.54f),P(6.25f,8.74f,3.31f+side*3.54f),ridge+q*V.forward*(side*3.54f),wood);
                // Overlapping clay tiles, rounded ridge caps and turned eaves.
                for(int row=0;row<9;row++)
                {
                    V Row(float r,float z)=>P(side*r*.854f,11.64f-.321f*r+.374f*Pow(r/9,6),z);
                    m.Face(Row(row,-1.61f),Row(row,8.76f),Row(row+1,8.76f),Row(row+1,-1.61f),row%2==0?0xE05B41:0xF5764D);
                    m.Rod(Row(row+1,-1.61f),Row(row+1,8.76f),.128f,.161f,red);
                    for(int j=0;j<16;j++)
                    {
                        float z=-1.66f+j*.69f;
                        m.Rod(Row(row,z),Row(row+1,z),.149f,.18f,j%3==0?0xFC9555:clay);
                    }
                }
                m.Beam(P(0,11.34f,-1.44f),P(side*7.69f,8.88f,-1.44f),.353f,.46f,wood);
                m.Rod(P(6.04f*side,-1,-.546f),P(6.04f*side,8.74f,-.546f),.226f,.208f,wood);
                m.Rod(P(side*6.04f,6.86f,-.55f),P(side*4.69f,8.55f,-.55f),.146f,.126f,wood);
            }
            m.Rod(P(0,11.83f,-1.87f),P(0,11.83f,9.02f),.3f,.3f,red,12);
            m.Box(P(.43f,3.94f,-.55f),new V(8.27f,3.22f,.36f),0x503238,q);
            m.Box(P(.43f,1.04f,-.92f),new V(8.32f,2.09f,1.04f),0x9D5537,q);
            for(int i=0;i<15;i++)
                m.Box(P(-3.45f+i*.547f,1.07f,-1.49f),new V(.515f,2.04f,.137f),i%3==0?0xD38343:0xC57940,q);
            m.Box(P(.43f,2.19f,-1.03f),new V(8.92f,.27f,1.94f),0xF7C370,q);
            for(int i=-2;i<=2;i++)
            {
                float x=.31f+i*1.645f;
                var c=i%2==0?turquoise:0x229FA1;
                m.Box(P(x,4.539f,-.94f),new V(1.57f,1.31f,.098f),c,q);
                for(int k=-2;k<=2;k++)
                {
                    var a=P(x,4.239f,-1.021f);
                    float angle=.43f*k;
                    m.Rod(a,a+q*new V(Sin(angle)*.67f,Cos(angle)*.65f,0),.046f,.112f,white,6);
                }
                V bowl=P(x,2.39f,-1.251f);
                m.Rod(bowl,bowl+up*.44f,.252f,.517f,0xCB433E,12);
                m.Rod(bowl+up*.44f,bowl+up*.52f,.531f,.52f,white,12);
                m.Rod(bowl+up*.517f,bowl+up*.526f,.463f,.462f,0xE2994B,12);
                for(int j=0;j<3;j++)
                {
                    V a=bowl+up*.55f+Around(j*2.09f)*.212f;
                    m.Oval(a,new V(.147f,.086f,.134f),j==0?0x468448:0xFFE3AE,8,4);
                }
                for(int j=0;j<2;j++)
                    m.Rod(bowl+up*.51f+V.forward*(j*.148f),bowl+up*1.34f+V.forward*(.73f+j*.217f),.026f,.041f,0x6E442C,6);
            }
        }

        // A warm layer of limestone holding a pocket of green and a pearl.
        void CoralArch(InkMesh m)
        {
            const float station=242;
            Q q=Face(station);
            V Block(float theta,float d,float h,float z=0)=>At(station,0)+q*new V(d*Cos(theta),h+d*.774f*Sin(theta),z);
            for(int j=0;j<15;j++)
            {
                float a=j*PI/15,b=(j+1)*PI/15;
                for(int layer=0;layer<2;layer++)
                {
                    float depth=layer==1?2.31f:-1.77f;
                    var a1=Block(a,8.75f,1.654f,depth);
                    var b1=Block(b,8.75f,1.654f,depth);
                    var a2=Block(a,12.41f,1.654f,depth);
                    var b2=Block(b,12.41f,1.654f,depth);
                    int tone=(j+layer)%3==0?0xDF956B:0xF5C78B;
                    m.Face(a1,b1,b2,a2,tone);
                    m.Face(a1,b1,b1+q*V.forward*(1-layer*2)*4.08f,a1+q*V.forward*(1-layer*2)*4.08f,0xD98865);
                    V stone=(a1+b1+a2+b2)*.25f;
                    m.Oval(stone,new V(2.32f,1.95f,2.066f),tone,9,5);
                    if(j<2 || j>12) continue;
                    V turf=Block(a,12.09f,1.79f,depth);
                    m.Oval(turf,new V(2.23f,.818f,2.16f),j%2==0?0x6AA240:0x88BC40);
                    for(int k=0;k<3;k++)
                    {
                        V stem=turf+Around(k*2.1f)*1.02f;
                        V leaf=stem+Around(k*2.1f)*.88f+up*(1.37f+.609f*Sin(j+k));
                        m.Rod(stem,leaf,.37f,.047f,k%2==0?0x42AE56:0xB7D637,6);
                    }
                }
            }
            foreach(int side in new[]{-1,1})
            {
                V foot=At(station,10.71f*side,-.863f);
                m.Rod(foot-up*1.8f,foot+up*4,3.18f,2.668f,0xD79774,9);
                for(int j=-2;j<=2;j++)
                {
                    var stone=foot+q*V.forward*j*2.18f;
                    m.Oval(stone,new V(2.456f,2.1f+.74f*Cos(j*2),2.6f),0xF6B375,10,6);
                }
                for(int i=0;i<7;i++)
                {
                    V a=At(station,side*(5.71f+i*.52f),9.9f-i*.34f)-q*V.forward*3.3f;
                    for(int j=0;j<5;j++)
                    {
                        var b=a-up*(j*.43f)+q*V.right*.11f*Sin(i*2+j);
                        m.Oval(b,new V(.183f,.3f,.242f),j%2==0?0x63B13E:0x89C53E,7,4);
                    }
                }
            }
            var pivot=Motion("Tidal crest",At(station,0,8.04f)-q*V.forward*4.03f,q,V.zero);
            var badge=new InkMesh();
            Scallop(badge,V.zero,3.842f);
            Part("Coral crown",badge,pivot);
        }

        void CapeLight(InkMesh m)
        {
            var foot=new V(-135,4.07f,11);
            const int red=0xEB5042,slate=0x254D68;
            for(int i=0;i<12;i++)
            {
                float h=3.13f+1.69f*Sin(i*2.59f);
                var p=foot+Around(i*PI/6)*(7.56f+1.7f*Sin(i*3.12f))-up*4;
                m.Oval(p,new V(5.49f,h,4.46f),i%2==0?0xA87B75:0xDDA574,10,6);
                if(i%2==1) m.Oval(p+up*h*.66f,new V(3.61f,.521f,3.53f),0x65AE51,9,5);
            }
            m.Rod(foot-up*5.37f,foot,9.87f,7.59f,0xDEA075,20);
            m.Rod(foot,foot+up*.64f,7.61f,7.44f,0x8BC94D,20);
            m.Rod(foot+up*.64f,foot+up*2.21f,5.78f,5.39f,slate,24);
            for(int i=0;i<6;i++)
            {
                float y=2.21f+i*3.18f;
                m.Rod(foot+up*y,foot+up*(y+3.18f),5-i*.28f,5-(i+1)*.28f,i%2==0?white:red,24);
                if(i%2==1) continue;
                for(int j=0;j<6;j++)
                {
                    V d=Around(PI*j/3);
                    var w=foot+up*(y+1.61f)+d*(4.88f-.28f*i);
                    m.Rod(w-d*.22f,w+d*.14f,.78f,.721f,slate,14);
                    m.Rod(w+d*.148f,w+d*.195f,.573f,.55f,0x55C9D9,14);
                    m.Rod(w+d*.207f-up*.55f,w+d*.207f+up*.55f,.063f,.063f,white,6);
                }
            }
            V basePt=foot+up*21.29f;
            m.Rod(basePt,basePt+up,3.65f,4.71f,slate,24);
            m.Rod(basePt+up,basePt+up*1.28f,4.87f,4.87f,white,24);
            m.Rod(basePt+up,basePt+up*5.65f,2.97f,2.97f,0xF7B246,20);
            for(int i=0;i<24;i++)
            {
                V Pt(int j,float r,float y)=>basePt+Around(j*PI/12)*r+up*y;
                m.Rod(Pt(i,4.56f,1.28f),Pt(i,4.56f,2.72f),.092f,.092f,slate);
                m.Rod(Pt(i,4.56f,2.72f),Pt(i+1,4.56f,2.72f),.139f,.139f,red);
                if(i%3==0) m.Rod(Pt(i,3.13f,1.21f),Pt(i,3.13f,5.67f),.168f,.178f,slate);
            }
            m.Rod(basePt+up*5.67f,basePt+up*6.07f,4.21f,4.21f,slate,24);
            m.Rod(basePt+up*6.07f,basePt+up*9.28f,4.25f,.43f,red,24);
            m.Oval(basePt+up*9.54f,V.one*.611f,gold,12,6);
            Glow(basePt+up*3.6f+new V(2,0,1.88f),6.81f,0xFFE98C,155);

            // A cliffside rope walk frames the climb, opening onto the runway.
            foreach(int sign in new[]{-1,1})
            {
                V previous=V.zero;
                for(int i=0;i<23;i++)
                {
                    float s=340+3.62f*i;
                    if(Courses.CourseDrop.Open(t.CourseId,s,sign,1)) { previous=V.zero; continue; }
                    V top=At(s,sign*8.06f,1.89f);
                    m.Rod(top-up*(s<390?3:17),top,.221f,.19f,0xB16236,9);
                    m.Rod(top-up*.43f,top-up*.18f,.21f,.21f,white,9);
                    m.Rod(top-up*.17f,top+up*.03f,.24f,.21f,sign<0?red:0x148C9B,9);
                    if(previous!=V.zero)
                    {
                        V Rope(float u)=>V.Lerp(previous,top,u)-up*(.33f+Sin(PI*u)*.36f);
                        for(int k=0;k<5;k++) m.Rod(Rope(k*.2f),Rope((k+1)*.2f),.078f,.078f,0xFFE2AA,6);
                    }
                    previous=top;
                    if(i%5!=0) continue;
                    V a=top-up*.44f-Right(s)*sign*.36f;
                    for(int j=0;j<16;j++)
                    {
                        V Ring(int k)=>a+Face(s)*Rad(PI*k/8)*.675f;
                        m.Rod(Ring(j),Ring(j+1),.18f,.188f,(j/2)%2==0?white:red,7);
                    }
                }
                for(int j=0;j<3;j++)
                {
                    var p=At(415+j*8,sign*7.97f,6.01f);
                    m.Rod(p-up*7,p,.129f,.119f,0x944632);
                    m.Oval(p,V.one*.29f,0xFFD268);
                    if(j!=0) Festoon(m,At(407+j*8,sign*7.97f,6.01f),p,.91f,9,false,0xF04C41,0x0C9FB5);
                }
            }
        }
    }
}
