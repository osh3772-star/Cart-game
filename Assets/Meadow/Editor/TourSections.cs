using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Sections()
        {
            var m=new InkMesh();
            const int timber=0x743B30,cream=0xFFF0C4;
            V P(float s,float x,float y)=>At(s,x,y);
            void Line(V a,V b,float w,int c)=>m.Beam(a,b,w,w,c);
            void Bloom(V p,float r,int c,int count=6)
            {
                for(int j=0;j<count;j++)
                {
                    float a=2*PI*j/count;
                    m.Oval(p+new V(Cos(a),.25f,Sin(a))*r*.68f,new V(.52f,.4f,.52f)*r,c,6,4);
                }
                m.Oval(p+up*r*.54f,V.one*(r*.49f),gold,7,4);
            }
            switch(n)
            {
                case 1:
                    // Curved rows of tulips and the mill's white paddock.
                    foreach(int side in new[]{-1,1})
                    for(int i=0;i<88;i++)
                    {
                        float s=339+i*1.03f;
                        for(int j=0;j<5;j++)
                        {
                            V p=P(s,side*(9.6f+j*.88f+.41f*Sin(s*.23f)),.08f+j*.13f);
                            m.Rod(p-up*1.2f,p,.084f,.08f,0x428442,5);
                            m.Oval(p-up*.4f+Right(s)*.18f,new V(.28f,.2f,.11f),0x76AD48,6,4);
                            m.Rod(p,p+up*.49f,.16f,.34f,j<2?0xFF5455:j==2?0xFFF5A3:0xAF79EB,7);
                        }
                        if(i%4!=0) continue;
                        V a=P(s,side*9.14f,1.04f),b=P(s+4.12f,side*9.14f,1.04f);
                        Line(a-up*2,a+up*.26f,.22f,white);
                        Line(a,b,.13f,white);
                        Line(a-up*.61f,b-up*.61f,.13f,white);
                    }
                    break;
                case 2:
                    // A slatted pier. Boat rails, wrapped piles and life rings on the lakeside.
                    for(int i=0;i<90;i++)
                    {
                        float s=67+i*.68f;
                        m.finish=211;
                        m.Face(P(s,-5.36f,.015f),P(s+.659f,-5.36f,.015f),P(s+.659f,5.36f,.015f),P(s,5.36f,.015f),
                            i%4==0?0x885D4A:i%2==0?0x976354:0xA47055);
                        m.finish=255;
                        foreach(int sign in new[]{-1,1})
                        {
                            float edge=sign*5.19f,inner=sign*4.78f;
                            m.Face(P(s,inner,.022f),P(s+.679f,inner,.022f),P(s+.679f,edge,.022f),P(s,edge,.022f),0x64413B);
                            m.finish=54;
                            m.Face(P(s,inner,.026f),P(s+.678f,inner,.026f),P(s+.678f,inner+.049f*sign,.026f),P(s,inner+.049f*sign,.026f),0xFFC85B);
                            m.finish=255;
                            m.Oval(P(s+.34f,sign*4.99f,.025f),new V(.062f,.004f,.062f),0xF5C588,7,3);
                        }
                        foreach(int side in new[]{-1,1})
                        {
                            var p=P(s,side*9.3f,1.72f);
                            if(i%9!=0) continue;
                            m.Rod(p-up*3,p,.24f,.25f,timber);
                            m.Rod(p-up*.52f,p-up*.23f,.26f,.26f,cream);
                            var q=P(s+6.12f,side*9.3f,1.72f);
                            V mid=(p+q)*.5f-up*.74f;
                            Line(p-up*.3f,mid,.11f,cream);
                            Line(mid,q-up*.3f,.11f,cream);
                            if(i%18==0)
                            for(int k=0;k<16;k++)
                            {
                                V Rim(float a)=>p+up*.41f+(Right(s)*Cos(a)+up*Sin(a))*.71f;
                                Line(Rim(k*PI/8),Rim((k+1)*PI/8),.28f,k%4==0?white:0xFB4B38);
                            }
                        }
                    }
                    break;
                case 3:
                    // Amber canopy over the bend, with leaves gathered at the curbs.
                    for(int i=0;i<27;i++)
                    {
                        float s=88+i*2.53f;
                        int side=i%2==0?1:-1;
                        V crown=P(s,side*(7.45f+Sin(i)),8+1.36f*Cos(i*2));
                        V knee=P(s,side*10.2f,4.3f);
                        m.Rod(P(s,side*10.5f,-3),knee,.84f,.46f,timber);
                        m.Rod(knee,crown,.46f,.26f,timber);
                        m.finish=209;
                        for(int j=0;j<6;j++)
                        {
                            V p=crown+Right(s)*((j-3)*1.26f)+up*Cos(i+j);
                            m.Oval(p,new V(2.71f,1.78f,3.52f),(i+j)%4==0?0xF4B033:i%3==0?0xDF3C21:0xFA7424,11,6);
                        }
                        m.finish=255;
                        // Irregular leaf drifts catch against the fence. Keep
                        // the stems off the painted line even on the inside turn.
                        for(int k=0;k<14;k++)
                        {
                            float station=s+.332f*k+.219f*Cos(i*24.1f+k*3.25f);
                            float offset=side*(6.77f+.64f*Sin(k*9.324f+i*.79f));
                            float yaw=k*2.399f+s;
                            float size=.116f+.037f*Sin(i*8.1f+k*2.2f);
                            V Tip(int h)
                            {
                                float a=h*PI*.2f+yaw;
                                float r=h%2==0?size:size*.51f;
                                return P(station+r*Sin(a),offset+r*Cos(a),.034f);
                            }
                            V p=P(station,offset,.039f);
                            for(int l=0;l<10;l++) m.Triangle(p,Tip(l),Tip(l+1),k%3==0?0xF6C440:0xE47532);
                        }
                    }
                    break;
                case 4:
                    BrookBank(m);
                    break;
                case 5:
                    for(int i=0;i<12;i++)
                    {
                        float s=48+4.74f*i;
                        V top=P(s,0,9.82f);
                        foreach(int side in new[]{-1,1})
                        {
                            bool overPit=Courses.CourseDrop.Open(t.CourseId,s,side,2);
                            V a=P(s,side*(overPit?11.53f:8),5.7f);
                            m.Rod(a-up*(overPit?12:8),a,.40f,.31f,0x45384B);
                            Line(a,top,.45f,0x725269);
                            for(int j=1;j<7;j++)
                            {
                                V p=V.Lerp(top,a,j/7f);
                                m.Rod(p,p-up*(.56f+.54f*Sin(i*3.8f+j)),.51f,.025f,
                                    (i+j)%3==1?0x3DBEEB:0x8161DF,5);
                            }
                        }
                    }
                    break;
                case 6:
                    // A garden walk woven around a curved willow trellis.
                    for(int i=0;i<8;i++)
                    {
                        float s=219+i*6.43f;
                        V Arch(float a)=>P(s,9.6f*Cos(a),2.62f+5.18f*Sin(a));
                        for(int k=0;k<24;k++)
                        {
                            float a=k*PI/24;
                            var p=Arch(a);
                            m.Rod(p,Arch(a+PI/24),.27f,.27f,0x569650);
                            m.Oval(p+up*.2f,new V(.95f,.64f,.96f),0x83BF46,7,4);
                            if(k%2==0) Bloom(p-t.Forward(s)*.61f,.62f,(k+i)%3==0?0xFFF9DB:0xFA7FAE);
                            if(k%4==0) Line(p, P(s+6.42f,9.6f*Cos(a),2.62f+5.18f*Sin(a)),.15f,0x68A544);
                        }
                        foreach(int side in new[]{-1,1})
                        {
                            V p=P(s,side*9.6f,2.68f);
                            m.Rod(p-up*4,p,.36f,.24f,cream);
                            for(int k=0;k<9;k++)
                            {
                                var flower=P(s+.76f*k,side*(9.8f+.46f*Cos(k)),.65f+.35f*Sin(k));
                                m.Oval(flower-up*.76f,new V(1.08f,1.1f,.81f),0x85BB44);
                                Bloom(flower,.81f,k%3==0?0xFF825C:k%2==0?0xFFC053:white);
                            }
                        }
                    }
                    break;
                case 7:
                    // Festival light trail above the banked stand.
                    m.finish=16;
                    for(int row=0;row<5;row++)
                    for(int j=0;j<40;j++)
                    {
                        float s=68+j*1.48f;
                        V Lantern(float d)=>P(d,(row-2)*3.35f,7.84f+.71f*Cos((d-68)*.25f)+.43f*Cos(row*2.47f));
                        V p=Lantern(s);
                        Line(p,Lantern(s+1.48f),.046f,ink);
                        if(j%2==0)
                        {
                            int c=(j+row)%3==1?0xFF4C21:(j+row)%3==2?0xFFE68A:0xF87BA0;
                            m.Oval(p-up*.58f,new V(.52f,.665f,.52f),c,10,6);
                            m.Rod(p-up*1.26f,p-up*1.14f,.26f,.26f,ink);
                            m.Rod(p-up*1.26f,p-up*1.59f,.086f,.141f,gold);
                        }
                        if(row==0 && j%8==0)
                        {
                            V a=P(s,-9.2f,8.9f),b=P(s,9.2f,8.9f);
                            Line(a,b,.16f,ink);
                            Line(a,a-up*10,.19f,ink);
                            Line(b,b-up*10,.19f,ink);
                        }
                    }
                    break;
                case 8:
                    // Crossing from the observatory through a tilted orbital plane.
                    m.finish=15;
                    for(int i=0;i<4;i++)
                    {
                        float s=450+i*15;
                        Q frame=Face(s)*Q.Euler(18,i%2==0?14:-14,0);
                        V Orbit(float a)=>P(s,0,1.6f)+frame*Rad(a)*11.36f;
                        for(int k=0;k<41;k++)
                        {
                            V p=Orbit(k*PI/40);
                            if(k<40) Line(p,Orbit((k+1)*PI/40),.126f,i%2==0?gold:0x76EEFF);
                            if((k+i*3)%12==1)
                            {
                                m.Oval(p,V.one*1.22f,i%2==0?0xF698B6:0x9786FF,16,9);
                                for(int j=0;j<16;j++)
                                {
                                    V Belt(float a)=>p+frame*Q.Euler(71,0,17)*Rad(a)*1.83f;
                                    Line(Belt(j*PI/8),Belt((j+1)*PI/8),.15f,white);
                                }
                            }
                        }
                    }
                    break;
                case 9:
                    // Keep the open sightline across the rolling meadow.
                    return;
                case 10:
                    // Giant fern fronds, looping vines and orchid clusters.
                    for(int i=0;i<22;i++)
                    {
                        float s=128+3.63f*i;
                        int side=i%2==0?1:-1;
                        if(Courses.CourseDrop.Open(t.CourseId,s,side,4)) continue;
                        V root=P(s,side*9.87f,-1);
                        V Fern(float u)=>root+up*(12*u-4.52f*u*u)-Right(s)*side*(7.71f*u*u);
                        for(int k=0;k<12;k++)
                        {
                            V p=Fern(k/12f),q=Fern((k+1)/12f);
                            m.Rod(p,q,.20f-.013f*k,.19f-.013f*k,0x4A8133,6);
                            if(k<3) continue;
                            V leaf=t.Forward(s)*(2.2f*Sin(k*.24f));
                            foreach(int j in new[]{-1,1})
                                m.Triangle(p,q,q+leaf*j-Right(s)*side*.88f-up*.46f,(i+k)%2==0?0x3A9350:0x7BB547);
                            if(k==7 && i%3==0)
                            {
                                Line(p,p-up*2,.082f,0x19613B);
                                for(int j=0;j<4;j++) Bloom(p-up*(.66f+j*.44f),.42f,j%2==0?0xF77294:cream);
                            }
                        }
                    }
                    break;
            }
            StaticScenery(n==2?"Pier":"Trackside architecture",m);
        }
    }
}
