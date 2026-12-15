using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        void RaceLine()
        {
            var road=new InkMesh{finish=215};
            var verge=new InkMesh();
            var details=new InkMesh();
            var timber=new InkMesh();
            void Strip(InkMesh m,float s,float e,float left,float right,int rgb,float y=0)
            {
                m.Face(At(s,left,y),At(e,left,y),At(e,right,y),At(s,right,y),rgb);
            }
            int surface=Island?0xECB879:Sky?0x505695:Ranch?0x966E63:Picnic?0xAD8978:Festival?0x635976:
                Hollow?0x737594:Valley?0x877E79:Lake?0x637791:0x827D88;
            int curb=Island?0x11BDBB:Sky?0x55E7FA:Ranch?0xED984D:Picnic?0xE95F87:Festival?0xEB765C:
                Hollow?0xDE8745:Valley?0xD75945:Lake?0x35B4B6:0xED7659;
            // Sky bands reuse the Festival and Hollow road tones from the surface palette above.
            int[] skySurface={0x505695,0x635976,0x737594};
            // Subdivide across the width on graded bends. This limits the gap between
            // the two triangles of a twisted road panel and the interpolated driving plane.
            int width=2;
            for(int i=0;i<N;i++)
            {
                float s=len*i/N,e=len*(i+1)/N;
                road.RoadUV(road.Count,s,e,route.HalfWidth(s),route.HalfWidth(e));
                if(Forest)
                {
                    ForestPanel(i,s,e,road,verge,details,timber);
                    continue;
                }
                float d=Min(s,len-e);
                bool bridge=Island || Sky || Hollow || (Outing ? OnDeck((s+e)*.5f) : !Lake && !Ranch && d<55);
                float extra=route.HalfWidth(s)-6,next=route.HalfWidth(e)-6;
                bool fork=extra>0 || next>0;
                int tone=Sky?skySurface[(i/4)%3]:surface;
                for(int x=-6;x<6;x+=width)
                {
                    if(!fork) Strip(road,s,e,x,x+width,tone);
                    else
                    {
                        float a=1+extra/6,b=1+next/6;
                        road.Face(At(s,x*a),At(e,x*b),At(e,(x+width)*b),At(s,(x+width)*a),tone);
                    }
                }
                for(int sign=-1;sign<=1;sign+=2)
                {
                    void Edge(InkMesh m,float a,float b,int color,float y=0)
                    {
                        float l=sign<0?-b:a,r=sign<0?-a:b;
                        if(!fork) Strip(m,s,e,l,r,color,y);
                        else m.Face(At(s,l+sign*extra,y),At(e,l+sign*next,y),
                                    At(e,r+sign*next,y),At(s,r+sign*extra,y),color);
                    }
                    Edge(details,5.25f,5.4f,cream,.012f);
                    Edge(details,5.45f,5.96f,((i/4)%2)==0?cream:curb,.017f);
                    var lake=Courses.TravelProfile.For(Lake?2:Valley?4:0);
                    float water=lake.Basin((s+e)*.5f);
                    if(Gap((s+e)*.5f,sign))
                    {
                        CutBank(verge,s,e,sign);
                        continue;
                    }
                    Edge(verge,6,7.45f,water>.06f?Lake?0x88ABB7:0x7ECAAE:Island?0xF5D390:Sky?0x7864AB:Hollow?0xB89A80:bridge?0xB38160:0xE9CF99);
                    if(!bridge)
                    {
                        V a=At(s,sign*(7.45f+extra)), b=At(e,sign*(7.45f+next));
                        V c=At(e,sign*(9.8f+next)), f=At(s,sign*(9.8f+extra));
                        c.y=Floor(c); f.y=Floor(f);
                        int paint=water>.45f?(Lake?0x326C88:0x378F86):water>.04f?0x70AEA0:0xB5D687;
                        if(water>.05f) verge.finish=216;
                        if(sign>0) verge.Face(a,b,c,f,paint);
                        else verge.Face(b,a,f,c,paint);
                        verge.finish=255;
                    }
                }
            }
            for(int j=0;j<2;j++)
                for(int i=0;i<22;i++)
                    Strip(details,j*.52f-.52f,j*.52f,-5.5f+i*.5f,-5+i*.5f,(j+i)%2==0?cream:ink,.032f);
            for(int i=0;i<4;i++)
            {
                float s=-4-(i/2)*3,x=(i%2==0?1:-1)*2.45f;
                Strip(details,s+1,s+1.14f,x-1.14f,x+1.14f,cream,.022f);
                foreach(int side in new[]{-1,1})
                    Strip(details,s+.37f,s+1,x+side*1.07f-.07f,x+side*1.07f+.07f,cream,.022f);
            }
            int marks=RoundToInt(len/7);
            for(int i=1;i<marks;i++)
            {
                float s=i*len/marks;
                if((Ranch && Courses.HillFork.Active(s)) || (Forest && OnTerrace(s)) || (Lake && s>159 && s<228) || (Festival && Courses.CourseChallenges.OnKeys(s))) continue;
                Strip(details,s-1,s+1,-.065f,.065f,0xFCE2BA,.02f);
            }
            foreach(float u in plan.pads)
            {
                float s=u*len;
                for(int j=0;j<10;j++)
                {
                    float a=s-2.65f+.53f*j;
                    Strip(details,a,a+.53f,-5.1f,-1.75f,0xF58137,.044f);
                }
                details.finish=60;
                for(int j=-1;j<=1;j++)
                    foreach(int sign in new[]{-1,1})
                    {
                        float a=s+j*1.5f,x=-3.425f,b=x+sign*1.42f;
                        V p=At(a-.32f,x,.064f),q=At(a+.54f,x,.064f);
                        V r=At(a-.25f,b,.064f),t=At(a-1.05f,b,.064f);
                        if(sign==1) details.Face(p,q,r,t,0xFFF09C);
                        else details.Face(q,p,t,r,0xFFF09C);
                    }
                details.finish=255;
            }
            Layer("Road",road,true);
            Layer("Verge",verge,true);
            if(Outing) VergePattern(details);
            if(Sky) StarInlays(details);
            DropProtection(timber);
            Layer("Circuit markings",details,false,false);
            if(Valley) BridgeTrim(timber);
            if(Sky) SkyRail(timber);
            else if(Outing) Crossings(timber);
            else if(!Island && !Lake && !Hollow && !Ranch && !Forest) Viaduct(timber);
            if(Forest) ForestGate(timber);
            else if(Festival) FinishLanterns(timber);
            else if(Sky) OrbitGate(timber,0,true);
            else StartGate(timber);
            Signs(timber);
            Layer("Joinery",timber);
        }

        void Viaduct(InkMesh m)
        {
            for(int j=-55;j<55;j++)
            {
                if(Valley)
                {
                    // Follow the crossfall on the hillside. A level beam would pierce the road.
                    V a=At(j,-6,-.275f), b=At(j,6,-.275f);
                    V c=At(j+1,6,-.275f), d=At(j+1,-6,-.275f);
                    m.Face(a,b,c,d,bark);
                    m.Face(a,d,c,b,bark);
                }
                else m.Beam(At(j,0,-.15f),At(j+1,0,-.15f),13,.25f,bark);
                foreach(int sign in new[]{-1,1})
                {
                    V a=At(j,sign*6.21f),b=At(j+1,sign*6.21f);
                    m.Beam(a-up*.035f,b-up*.035f,.52f,.31f,0xAB6752);
                    m.Beam(a+up*.92f,b+up*.92f,.22f,.17f,0xCA805B);
                    m.Beam(a+up*.48f,b+up*.48f,.14f,.13f,cream);
                    if(j%3!=0) continue;
                    m.Rod(a-up*.15f,a+up*1.14f,.15f,.138f,teal);
                    m.Oval(a+up*1.15f,new V(.21f,.12f,.21f),gold);
                    if(Abs(j)==12 || Abs(j)==24 || Abs(j)==39)
                    {
                        V foot=new V(a.x,ground,a.z);
                        m.Rod(foot,a,.46f,.34f,bark);
                        m.Rod(foot,foot+up*.55f,.63f,.54f,0xAD9D91);
                        for(int k=-1;k<=1;k+=2)
                            m.Beam(a-up*1.65f,At(j+2.6f*k,sign*6.21f,-.2f),.32f,.36f,bark);
                    }
                }
            }
        }

        void StartGate(InkMesh m)
        {
            var q=Quaternion.LookRotation(Flat(route.Forward(0)));
            V P(float x,float y,float z=0) => nodes[0]+q*new V(x,y,z);
            void Block(float x,float y,float z,float w,float h,float d,int c) =>
                m.Box(P(x,y,z),new V(w,h,d),c,q);
            int theme=Ranch?0xAF493D:Picnic?0xBA4F70:Hollow?0x833D3A:Valley?0xAD4F51:Lake?0x295B84:0x257B70;
            foreach(int side in new[]{-1,1})
            {
                float x=side*(Lake || Ranch?9.6f:Picnic?9.8f:6.56f);
                Block(x,2.18f,0,.51f,5.25f,.59f,bark);
                Block(x,.32f,0,.76f,1.35f,.82f,theme);
                Block(x,1.06f,0,.8f,.15f,.84f,gold);
                m.Beam(P(x,2.99f),P(x-1.6f*side,4.51f),.31f,.35f,bark);
                m.Oval(P(x,5.62f),new V(.41f,.38f,.41f),gold,12,7);
                for(int i=0;i<3;i++)
                {
                    float u=((Picnic || Ranch?7.8f:4.65f)+i*.72f)*side;
                    float h=3.96f-.21f*Sin(i*1.6f);
                    m.Rod(P(u,h),P(u,4.7f),.03f,.03f,bark);
                    if(Hollow)
                    {
                        m.finish=60;
                        m.Rod(P(u,h-.32f),P(u,h+.24f),.22f,.26f,0xFFDB72,8);
                        m.finish=255;
                        m.Rod(P(u,h+.24f),P(u,h+.38f),.35f,.17f,0x974D36,8);
                    }
                    else m.Oval(P(u,h),new V(.29f,.36f,.29f),Lake?0xF16948:i==1?gold:pink,12,7);
                    m.Rod(P(u,h-.38f),P(u,h-.29f),.14f,.14f,bark);
                }
            }
            float width=Lake || Picnic || Ranch?20.5f:14.6f;
            Block(0,4.98f,0,width,1.38f,.62f,theme);
            Block(0,5.7f,0,width+.4f,.16f,.85f,gold);
            Block(0,4.29f,0,width,.11f,.71f,cream);
            for(int i=0;i<8;i++) for(int j=0;j<3;j++)
                foreach(int sign in new[]{-1,1})
                    Block((3.07f+i*.397f)*sign,4.59f+j*.397f,-.316f,.397f,.397f,.05f,(i+j)%2==0?cream:ink);
            if(Lake || Picnic || Ranch)
                foreach(int sign in new[]{-1,1})
                {
                    V center=P(sign*(Picnic?6.59f:8.03f),4.98f,-.35f);
                    for(int petal=0;petal<5;petal++)
                    {
                        float a=petal*PI*.4f;
                        m.Oval(center+q*new V(Cos(a),Sin(a),0)*.34f,V.one*.225f,pink);
                    }
                    m.Oval(center-q*V.forward*.13f,V.one*.24f,gold);
                }
            // Stroke lettering, viewed from the grid.
            for(int i=0;i<5;i++)
            {
                V Point(int j) => P((i-2)*1.02f+((j%3)-1)*.34f,4.53f+(j/3)*.465f,-.4f);
                void Line(int a,int b) => m.Beam(Point(a),Point(b),.135f,.135f,cream);
                if(i==0){Line(8,6);Line(6,3);Line(3,5);Line(5,2);Line(2,0);}
                else if(i==1 || i==4){Line(6,8);Line(7,1);}
                else if(i==2){Line(0,7);Line(7,2);Line(3,5);}
                else {Line(0,6);Line(6,8);Line(8,5);Line(5,3);Line(4,2);}
            }
        }

        void Signs(InkMesh m)
        {
            float last=-30;
            for(float s=20;s<len-14;s+=3)
            {
                float angle=V.SignedAngle(Flat(route.Forward(s-6)),Flat(route.Forward(s+7)),up);
                if(Abs(angle)<21 || s-last<17) continue;
                if(Forest && s>=193 && s<=207) continue;
                int sign=angle>0?1:-1;
                if(Gap(s,-sign,8)) continue;
                V post=At(s,-10.6f*sign); post.y=Hollow?route.Sample(s).y+ground:Floor(post);
                if(Sky || Island) post=At(s,-8.23f*sign,-.8f);
                if(Distance(post)<(Sky || Island?7.95f:10) || (Sky && (Abs(s-43)<18 || Abs(s-160)<18)) || (Festival && (s<80 || s>len-22))) continue;
                last=s;
                var rot=Quaternion.LookRotation(Flat(route.Forward(s-7)));
                V p=post+up*(Picnic?2.88f:1.91f);
                if(Festival || Sky || Forest || Island) p.y=Max(p.y,route.Sample(s).y+1.72f);
                m.Rod(post,p+up*.09f,.125f,.125f,bark);
                m.Box(p,new V(3.3f,1.55f,.28f),cream,rot);
                m.Box(p,new V(3.14f,1.4f,.31f),Forest?0x255859:Sky?0x433585:Festival?0x6B355A:Picnic?0x9E415D:Hollow?0x442F44:Lake?0x295B84:teal,rot);
                if(Festival)
                    for(int k=-2;k<=2;k++)
                    {
                        V cap=p+rot*new V(k*.51f,0,.172f);
                        m.Box(cap,new V(.31f,.31f,.052f),k%2==0?gold:cream,rot*Quaternion.Euler(0,0,45));
                    }
                for(int a=-1;a<=1;a++)
                    for(int b=-1;b<=1;b+=2)
                        m.Beam(p+rot*new V(a*.92f-.31f*sign,b*.48f,-.19f),
                               p+rot*new V(a*.92f+.27f*sign,0,-.19f),.21f,.18f,gold);
            }
        }
    }
}
