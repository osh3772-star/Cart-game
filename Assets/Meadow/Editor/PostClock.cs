using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Opposite the windmill, the tower marks the approach to the tulip beds.
        void PostClock(V p)
        {
            const int tile=0xDB4743,mint=0x189787,plum=0x733847;
            var q=Q.LookRotation(V.ProjectOnPlane(p-t.Sample(310),up));
            var root=Motion("Post clock",p,q,V.zero);
            var m=new InkMesh();
            m.Box(up*8.49f,new V(12.64f,17.57f,9.53f),0xFFCF89,flat);
            m.Box(up*1.26f,new V(13.66f,3.02f,10.29f),0xCD7552,flat);
            foreach(int side in new[]{-1,1})
            {
                m.Box(new V(6.09f*side,9.73f,-4.78f),new V(.752f,17.57f,.66f),0xAC5940,flat);
                var porch=new V(side*9.65f,0,0);
                m.Box(porch+up*3.14f,new V(6.74f,7.69f,9.22f),0xEDA75E,flat);
                var top=porch+up*8.56f;
                foreach(int face in new[]{-1,1})
                {
                    var ridge=V.right*4.02f;
                    var edge=top-up*1.72f+V.forward*face*5.62f;
                    m.Face(top-ridge,top+ridge,edge+ridge,edge-ridge,tile);
                    for(int k=0;k<=18;k++)
                    {
                        var x=V.right*(k-9)*.451f;
                        m.Rod(top+x,edge+x,.183f,.183f,0xEF6853,8);
                    }
                }
                for(int j=0;j<3;j++)
                {
                    V a=porch+front*4.69f+up*3.93f+V.right*(j-1)*1.83f;
                    m.Box(a,new V(1.43f,2.74f,.31f),plum,flat);
                    m.Box(a+front*.16f,new V(1.18f,2.46f,.16f),0x8FDBD5,flat);
                    m.Box(a+front*.23f,new V(1.28f,.12f,.13f),plum,flat);
                    m.Box(a+front*.23f,new V(.09f,2.61f,.13f),plum,flat);
                }
                m.Box(new V(side*9.61f,2.59f,-4.96f),new V(5.83f,.55f,1.13f),white,flat);
                for(int j=0;j<17;j++)
                {
                    V a=porch+new V((j-8)*.321f,2.94f,-5.53f);
                    m.Oval(a,V.one*.329f,0x4EAA55,8,5);
                    m.Oval(a+up*.19f+front*.22f,V.one*.19f,j%3==0?white:0xFF6B52,7,4);
                }
            }
            V hub=new V(0,12.28f,-4.6f);
            m.Rod(hub,hub+front*.73f,5.08f,5.11f,plum,40);
            m.Rod(hub+front*.72f,hub+front*.91f,4.88f,4.83f,gold,40);
            m.Rod(hub+front*.91f,hub+front,4.54f,4.54f,white,40);
            for(int j=0;j<12;j++)
            {
                V dot=hub+front*1.036f+Rad(j*PI/6)*3.891f;
                m.Box(dot,new V(j%3==0?.789f:.422f,.371f,.155f),mint,Q.Euler(0,0,j*30));
            }
            m.Rod(hub+front,hub+front*1.86f,.496f,.35f,tile,14);
            for(int j=0;j<2;j++)
            {
                V anchor=hub+front*(1.18f+.31f*j);
                var pin=Motion("Clock hand",root.TransformPoint(anchor),q,V.forward*(j==0?-1.2f:-14.4f));
                var hand=new InkMesh();
                var end=Rad(j==0?2.5f:.618f)*(j==0?2.46f:3.31f);
                hand.Rod(-end*.2f,end,.242f,.193f,plum,8);
                hand.Oval(end,V.one*.29f,tile);
                Part("Clock hand "+j,hand,pin);
            }
            m.Box(up*17.65f,new V(14.8f,.51f,11.5f),mint,flat);
            for(int j=0;j<8;j++)
            {
                float a=PI*j/4,b=a+PI/4;
                V Tip(float u,int k)=>V.Scale(Around(u),new V(8.93f,0,7.93f))*
                    (.14f+.86f*Pow(1-k/9f,1.49f))+up*(17.96f+k*.898f);
                for(int k=0;k<9;k++)
                {
                    m.Face(Tip(a,k),Tip(b,k),Tip(b,k+1),Tip(a,k+1),k%2==0?0x239983:0x28897D);
                    m.Rod(Tip(a,k),Tip(a,k+1),.147f,.168f,gold,6);
                }
            }
            m.Oval(up*26.2f,V.one*1.25f,gold,14,9);
            m.Rod(up*26,up*30.38f,.146f,.154f,plum);
            m.Triangle(up*30.24f,up*27.91f,new V(5,28.68f,0),tile);
            m.Box(new V(0,3.23f,-4.96f),new V(4.92f,6.61f,.63f),plum,flat);
            m.Box(new V(0,3.13f,-5.29f),new V(4.4f,6.24f,.28f),mint,flat);
            m.Box(new V(0,3.13f,-5.45f),new V(.22f,6.24f,.19f),gold,flat);
            Envelope(m,new V(0,5.19f,-5.71f),false);
            Part("Clocktower",m,root);
        }

        static void Parcel(InkMesh m,V p,Q q,float size,int tint,int ribbon)
        {
            var box=new V(1.16f,.81f,1)*size;
            m.Box(p,box,tint,q);
            m.Box(p,new V(.177f,.839f,1.024f)*size,ribbon,q);
            m.Box(p,new V(1.176f,.851f,.158f)*size,ribbon,q);
            m.Box(p+up*size*.368f,new V(1.214f,.128f,1.062f)*size,tint,q);
            var knot=p+up*size*.476f;
            m.Oval(knot,V.one*(size*.105f),ribbon,8,4);
            foreach(int sign in new[]{-1,1})
            {
                V Loop(float a)=>knot+q*new V(sign*(.21f-.21f*Cos(a)),.136f*Sin(a)+.122f*(1-Cos(a)),0)*size;
                for(int k=0;k<10;k++) m.Rod(Loop(k*PI*.2f),Loop((k+1)*PI*.2f),.046f*size,.046f*size,ribbon,5);
            }
        }

        void ParcelWalk(InkMesh m)
        {
            const int tide=0x1FA698,rose=0xD8434C;
            // A timber mail trolley with parcels and spoked wheels on the outside
            // of the short approach, well beyond the grass shortcut on the right.
            foreach(int s in new[]{121,433})
            {
                int side=s==121?-1:1;
                V p=Soil(s,side*(s==121?13.84f:12.06f));
                Q q=Face(s)*Q.Euler(0,side*51,0);
                if(!Open(p,3.21f)) continue;
                V P(float x,float y,float z)=>p+q*new V(x,y,z);
                if(s==433) Awning(m,p,q,rose,0x8F4F34);
                foreach(int x in new[]{-1,1})
                foreach(int z in new[]{-1,1})
                {
                    V c=P(x*1.97f,.873f,z*1.45f);
                    V Rim(int k)=>c+q*Rad(k*PI/9)*.942f;
                    for(int k=0;k<18;k++)
                    {
                        m.Rod(Rim(k),Rim(k+1),.139f,.137f,coffee,7);
                        if(k%2==0) m.Rod(c,Rim(k),.05f,.07f,0xD79048,6);
                    }
                    m.Oval(c,V.one*.23f,gold);
                    m.Rod(c,c+up*.43f,.101f,.128f,cedar);
                }
                m.Box(P(0,1.42f,0),new V(6.04f,.663f,2.799f),tide,q);
                m.Box(P(0,1.81f,0),new V(6.26f,.174f,2.891f),gold,q);
                for(int x=-1;x<=1;x++)
                {
                    Parcel(m,P(x*1.83f,2.49f,.16f),q,1.46f,x==0?rose:0xF79C45,x==0?white:rose);
                    EnvelopeBadge(m,P(x*1.83f,1.44f,-1.419f),q,.44f);
                }
                for(int k=-1;k<=1;k++) Parcel(m,P(k*1.21f,3.57f,.47f),q,.89f,tide,white);
            }

            // The bridge soffit is a postmark. Its stripes repeat the blue/red
            // edging on the wall-mounted letters and the parcel wrappers.
            for(int j=-13;j<13;j++)
            {
                int c=j%2==0?0xD34D46:0x197B89;
                for(int side=-1;side<=1;side+=2)
                {
                    V Strip(float a,float x)=>At(a,side*x,-.398f);
                    m.Face(Strip(j,6.52f),Strip(j+1,6.52f),Strip(j+.62f,5.83f),Strip(j-.38f,5.83f),c);
                    m.Face(Strip(j-.38f,5.83f),Strip(j+.62f,5.83f),Strip(j+.62f,5.54f),Strip(j-.38f,5.54f),white);
                    m.Rod(Strip(j,5.52f),Strip(j,.32f),.067f,.062f,0xCE814B,6);
                    m.finish=13;
                    m.Oval(Strip(j,5.51f),V.one*.128f,0xFFCF75,8,5);
                    m.finish=255;
                }
            }
            for(int j=-1;j<=1;j+=2)
            for(int i=0;i<5;i++)
            {
                float s=260.5f+4.4f*i;
                var p=At(s,8.39f*j,.627f);
                Q q=Face(s)*Q.Euler(0,j*66,0);
                Parcel(m,p,q,1.78f,i%2==0?rose:tide,0xFFF3B5);
                if((i+j)%2==0) Parcel(m,p+up*1.37f,q*Q.Euler(0,j*13,0),1.34f,0xFFC254,rose);
            }
        }

        static void EnvelopeBadge(InkMesh m,V c,Q q,float scale)
        {
            m.Box(c,new V(1.69f,.969f,.146f)*scale,white,q);
            V Point(float x,float y)=>c+q*new V(x,y,-.09f)*scale;
            foreach(int dir in new[]{-1,1})
                m.Rod(Point(.84f*dir,.43f),Point(0,-.137f),.053f*scale,.053f*scale,0x9C603B,6);
            m.Oval(Point(0,-.112f),V.one*(.147f*scale),0xDE4146,8,5);
        }
    }
}
