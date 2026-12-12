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
                        m.Face(P(s,-5.36f,.022f),P(s+.659f,-5.36f,.022f),P(s+.659f,5.36f,.022f),P(s,5.36f,.022f),
                            i%4==0?0xCE8851:i%2==0?0xD9935A:0xE8A368);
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
                        for(int j=0;j<6;j++)
                        {
                            V p=crown+Right(s)*((j-3)*1.26f)+up*Cos(i+j);
                            m.Oval(p,new V(2.71f,1.78f,3.52f),(i+j)%4==0?0xF4B033:i%3==0?0xDF3C21:0xFA7424,8,5);
                        }
                        for(int k=0;k<24;k++)
                        {
                            V p=P(s+.19f*k,side*(6.91f+.39f*Sin(k*12.9f+i)),.026f);
                            // Paint each leaf on the banked asphalt plane.
                            for(int l=0;l<5;l++)
                            {
                                V Tip(int h)
                                {
                                    float a=h*2*PI/5+k;
                                    return P(s+.19f*k+.21f*Sin(a),side*(6.91f+.39f*Sin(k*12.9f+i))+.13f*Cos(a),.026f);
                                }
                                m.Triangle(p,Tip(l),Tip(l+1),k%2==0?gold:0xED5A19);
                            }
                        }
                    }
                    break;
                case 4:
                    // A recessed rock face broken by two veils of falling water.
                    for(int i=0;i<29;i++)
                    {
                        float s=92+i*2.86f;
                        bool wet=(i>4 && i<10) || (i>17 && i<22);
                        float h=16+3*Sin(.51f*i);
                        V p=P(s,15.1f,0);
                        m.Rod(p-up*4,p+up*h,5.28f,4.9f,i%2==0?0x72727C:0x938078,7);
                        m.Oval(p+up*h,new V(5.6f,1.24f,4.69f),0x68BB55);
                        if(!wet)
                        {
                            for(int j=0;j<4;j++)
                            {
                                float y=1.42f+j*4.21f+1.04f*Sin(i*.66f+j);
                                V ledge=P(s,11.83f+.65f*Cos(i*2.21f+j),y);
                                m.Oval(ledge,new V(2.28f,1.81f,2.86f),j%2==0?0x867872:0x746F7A,7,4);
                                if((i+j)%3!=1)
                                {
                                    m.Oval(ledge+up*1.16f,new V(2.46f,.69f,2.96f),i%2==0?0x69AB42:0x89BE47,8,4);
                                    if(j>0 && i%3==0)
                                        m.Rod(ledge+up*1.45f,ledge+up*5.54f,1.42f,.08f,0x287759,7);
                                }
                            }
                            continue;
                        }
                        for(int j=0;j<6;j++)
                        {
                            V b=P(s+.49f*j,9.85f+.23f*Cos(j),0);
                            m.finish=82;
                            m.Beam(b,b+up*(h+.7f),.76f,.72f,j==1?white:j%2==0?0x5DDDF2:0x96F3FF);
                            m.finish=255;
                            m.Oval(b+up*.36f,new V(1.47f,.8f+.38f*Cos(i+j),1.45f),0xCEFFFF);
                        }
                    }
                    break;
                case 5:
                    for(int i=0;i<12;i++)
                    {
                        float s=48+4.74f*i;
                        V top=P(s,0,9.82f);
                        foreach(int side in new[]{-1,1})
                        {
                            V a=P(s,side*8,5.7f);
                            m.Rod(a-up*8,a,.40f,.31f,0x45384B);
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
                    // The barn follows the bend so every bay stays outside both verges.
                    for(int i=0;i<=8;i++)
                    {
                        float s=183+i*4.5f;
                        foreach(int side in new[]{-1,1})
                        {
                            V foot=P(s,9.74f*side,-1.86f),a=P(s,9.74f*side,6.45f),b=P(s,0,11.5f);
                            Line(foot,a,.44f,cream);
                            Line(a,b,.48f,timber);
                            if(i==0 || i==8)
                            {
                                V nose=P(s,0,6.45f);
                                m.Triangle(nose,a,b,0xC83D29);
                                Line(a,nose,.52f,white);
                                Line(a,b,.64f,white);
                                Line(nose,b,.48f,cream);
                                Line(nose,(a+b)*.5f,.27f,cream);
                            }
                            if(i==8) continue;
                            V d=P(s+4.5f,9.74f*side,6.45f);
                            m.Face(a,b,P(s+4.5f,0,11.5f),d,0x354559);
                            if(i==3 || i==5) continue;
                            for(int k=0;k<6;k++)
                            {
                                V q=V.Lerp(a,d,k/6f),e=V.Lerp(a,d,(k+1)/6f);
                                m.Face(q,e,e-up*8,q-up*8,k%2==0?0xB63923:0xCF472E);
                            }
                            Line(a-up*.42f,d-up*5.6f,.23f,cream);
                            Line(d-up*.42f,a-up*5.6f,.23f,cream);
                        }
                        Line(P(s,-9.7f,6.4f),P(s,9.7f,6.4f),.31f,timber);
                        if(i>0 && i<8 && i%2==0)
                        {
                            V p=P(s,0,5.52f);
                            Line(p,p+up*.86f,.08f,ink);
                            m.Oval(p,V.one*.43f,0xFFE690);
                            m.Rod(p,p+up*.41f,.77f,.16f,ink);
                        }
                    }
                    break;
                case 10:
                    // Giant fern fronds, looping vines and orchid clusters.
                    for(int i=0;i<22;i++)
                    {
                        float s=128+3.63f*i;
                        int side=i%2==0?1:-1;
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
            Part(n==2?"Pier":"Trackside architecture",m);
        }
    }
}
