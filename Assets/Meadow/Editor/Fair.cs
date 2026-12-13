using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void FestivalStage(InkMesh m,Transform root)
        {
            const int red=0xD93851, navy=0x342953;
            m.Box(new V(0,5.75f,1.74f),new V(13.09f,7.45f,.184f),navy,flat);
            foreach(int side in new[]{-1,1})
            {
                V stack=new V(8.81f*side,0,1.91f);
                m.Box(stack+up*3.04f,new V(2.88f,6.01f,2.23f),navy,flat);
                m.Box(stack+up*6.16f,new V(3.09f,.29f,2.44f),gold,flat);
                V bars=stack+up*6.32f+front*.21f;
                for(int i=0;i<6;i++)
                {
                    V p=bars+V.right*(i-2.5f)*.45f;
                    m.Box(p+up*1.74f,new V(.434f,3.47f,.47f),navy,flat);
                    for(int j=0;j<11;j++)
                    {
                        m.finish=(byte)(185+j);
                        m.Box(p+front*.243f+up*(.16f+j*.31f),new V(.37f,.264f,.076f),j<4?0x62E6E4:j<8?0xFFE671:0xFF6B85,flat);
                    }
                    m.finish=255;
                }
                for(int j=0;j<2;j++)
                {
                    V p=stack+up*(1.58f+2.89f*j)+front*1.14f;
                    m.Rod(p,p+front*.09f,1.29f,1.29f,j==0?0xF26053:gold,20);
                    m.Rod(p+front*.09f,p+front*.17f,1.17f,.921f,0x181835,20);
                    m.Rod(p+front*.17f,p+front*.34f,.937f,.47f,0x5D5283,16);
                    m.Oval(p+front*.34f,new V(.48f,.48f,.24f),navy,16,8);
                }
                V top=stack+up*10.31f;
                m.Rod(top-up*.81f,top,.18f,.13f,gold);
                m.Oval(top,V.one*.64f,navy);
                var colour=side==1?0xFF70BC:0x72EDFF;
                m.finish=12;
                m.Rod(top+up*.18f,top+up*.49f,.36f,.63f,colour);
                m.finish=255;
                V lamp=root.TransformPoint(top+up*.52f);
                Glow(lamp,3.27f,colour,171);
                Glow(lamp,5.09f,colour,157,root.TransformVector(new V(side*7,17,2)),6.01f);
                Glow(lamp,4.41f,0xFFD774,122,root.TransformVector(new V(-side*12,16,3)),4.62f);
                for(int i=0;i<10;i++)
                {
                    V spot=new V(side*7.51f,2.08f+i*.75f,.39f);
                    m.finish=18;
                    m.Oval(spot,V.one*.154f,i%2==0?0xFFF1A1:0xFF8F59);
                    m.finish=255;
                }
                V drum=stack+front*3.49f+up*1.7f;
                m.Rod(drum+V.forward*.66f,drum+front*.66f,1.53f,1.53f,red,20);
                m.Rod(drum+front*.66f,drum+front*.71f,1.49f,1.49f,white,20);
                for(int j=0;j<16;j++) m.Oval(drum+front*.72f+Rad(PI*j/8)*1.34f,V.one*.08f,navy,7,4);
                JewelStar(m,drum+front*.79f,.89f);
                m.Box(drum-up*1.36f,new V(2.32f,.73f,1.48f),coffee,flat);
            }
            for(int j=-4;j<=4;j++)
            {
                V p=new V(1.61f*j,9.23f,.47f);
                m.Oval(p-up*.25f,new V(.934f,.831f,.73f),gold);
                m.Oval(p+front*.09f,new V(.958f,.921f,.79f),j%2==0?0xF03750:0xDA264A);
                V high=p+up*1.67f+up*(1.61f*Cos(j*.42f));
                m.Rod(p,high,.091f,.076f,red);
                if(j!=0)
                {
                    m.finish=14;
                    m.Oval(high,V.one*.291f,j%2==0?0xFF84B2:0xFFE059);
                    m.finish=255;
                    Glow(root.TransformPoint(high),2.14f,0xFFD35A,156);
                }
                else
                {
                    JewelStar(m,high,1.92f);
                    Glow(root.TransformPoint(high+front*.52f),3.72f,0xFFE667,124);
                }
                V light=p+front*.74f-up*1.01f;
                m.Rod(light-up*.23f,light,.273f,.27f,navy);
                int colour=j%3==0?0xFFF57D:j%3==1?0xFF77CE:0x50DDEF;
                m.finish=14;
                m.Oval(light-up*.28f,new V(.27f,.15f,.27f),colour);
                m.finish=255;
                Glow(root.TransformPoint(light-up*.29f),1.55f,colour,114);
                Glow(root.TransformPoint(light-up*.29f),1.84f,colour,121,
                     root.TransformVector(new V(Cos(2*j),-5.38f,-1.6f)),1.3f);
            }
            for(int j=-14;j<=14;j++)
            {
                V bulb=new V(j*.517f,1.74f,-2.66f);
                m.finish=14;
                m.Oval(bulb,V.one*.148f,j%2==0?0xFFCB50:0xFF396E,8,5);
                m.finish=255;
            }
        }

        static readonly int[] bindings={0xD85752,0x278D84,0x4978AE,0xFFB448,0xBE5394};
        static void Book(InkMesh m,V centre,V span,Q angle,int colour)
        {
            var dir=angle*up;
            m.Box(centre,span,colour,angle);
            m.Box(centre+angle*front*.068f,new V(span.x*.944f,span.y*.67f,span.z),0xFFEDC5,angle);
            foreach(float x in new[]{-.353f,.353f})
            {
                V bind=centre+angle*new V(span.x*x,0,span.z*.5f);
                m.Box(bind,new V(span.x*.052f,span.y*1.04f,.076f),gold,angle);
            }
            m.Box(centre+dir*(span.y*.5f+.011f),new V(span.x*.483f,.052f,span.z*.46f),white,angle);
        }

        void Almanac(InkMesh m)
        {
            // An open book frames the entrance. The leaves bow at the spine.
            const float gate=32;
            Q q=Face(gate);
            V p=At(gate,0,6.82f);
            foreach(int side in new[]{-1,1})
            {
                V foot=At(gate,side*8.87f,-.52f);
                for(int j=0;j<9;j++)
                {
                    var pose=q*Q.Euler(0,6*Sin(2*j+side),0);
                    Book(m,foot+up*(j*.91f+.42f),new V(3.14f,.9f,3.88f),pose,bindings[(j+2+side)%5]);
                }
                V Page(float u,float v,float thickness)=>p+q*new V(side*9.19f*u,
                    1.22f*Sin(u*PI*.963f)+.94f*u+v*.397f+thickness,v*2.46f);
                for(int j=0;j<18;j++)
                {
                    float a=j/18f,b=(j+1)/18f;
                    m.Face(Page(a,-1,.87f),Page(b,-1,.87f),Page(b,1,.87f),Page(a,1,.87f),white);
                    m.Face(Page(a,-1,-.12f),Page(b,-1,-.12f),Page(b,1,-.12f),Page(a,1,-.12f),0xC34657);
                    for(int k=0;k<6;k++)
                    {
                        float h=k*.166f;
                        m.Face(Page(a,-1,h-.14f),Page(b,-1,h-.14f),Page(b,-1,h+.04f),Page(a,-1,h+.04f),
                               k==0?0xC83854:k%2==1?0xFFF4CF:0xF3C573);
                    }
                    m.Rod(Page(a,-1,.87f),Page(b,-1,.87f),.122f,.124f,gold);
                }
                V bookmark=Page(.53f,-1.02f,.91f);
                V left=q*V.left*.497f;
                V tip=bookmark-up*2.97f;
                m.Face(bookmark+left,bookmark-left,tip-left+up*.76f,tip+left+up*.76f,0x23B6B7);
                m.Triangle(tip-left+up*.76f,tip-left,tip+up*.76f,0x23B6B7);
                m.Triangle(tip+left+up*.76f,tip+left,tip+up*.76f,0x23B6B7);
                m.Oval(bookmark+front*.05f,V.one*.266f,gold);
            }
            var pin=Motion("Bookmark",p+up*.63f-q*V.forward*2.83f,q,V.zero);
            var seal=new InkMesh();
            JewelStar(seal,V.zero,1.37f);
            Part("Bookmark star",seal,pin);

            Bookshop(m,340,1,0xDF5261);
            Bookshop(m,466,-1,0x238F8B);
            Soffit(m,148.95f,389,false);
            foreach(float s in new[]{61f,290,424,523})
            {
                int side=s==61 || s==424?1:-1;
                V shelf=Soil(s,side*11.91f,.42f);
                if(!Open(shelf,2.76f)) continue;
                Q rot=Face(s)*Q.Euler(0,side*63,0);
                V P(float x,float y,float z)=>shelf+rot*new V(x,y,z);
                m.Box(P(0,2.39f,.63f),new V(5.92f,5.57f,.24f),0x8A553A,rot);
                foreach(int col in new[]{-1,1})
                    m.Box(P(col*2.83f,2.36f,0),new V(.246f,5.83f,1.52f),0xAE6633,rot);
                int tint=bindings[(int)s%5];
                for(int row=0;row<4;row++)
                {
                    float y=.42f+1.15f*row;
                    m.Box(P(0,y,0),new V(5.6f,.12f,1.45f),0xE09855,rot);
                    for(int j=0;j<15;j++)
                    {
                        float h=.81f+.18f*Sin(j*4.7f+row);
                        V book=P((j-7)*.349f,y+h*.5f+.068f,-.153f);
                        int c=bindings[(j+row+(int)s)%5];
                        m.Box(book,new V(.31f,h,.984f),c,rot);
                        m.Box(book-rot*V.forward*.496f+up*h*.24f,new V(.222f,.117f,.035f),paper,rot);
                    }
                }
                for(int k=-3;k<=3;k++)
                {
                    V a=P(k*.89f,5.16f,.72f);
                    V b=P(k*.89f,4.76f,-1.64f);
                    int c=k%2==0?tint:0xFFF2C2;
                    m.Beam(a,b,.905f,.14f,c);
                    m.Oval(b,new V(.484f,.437f,.47f),c,10,5);
                }
                for(int k=0;k<4;k++)
                {
                    V origin=P(-1.47f,.26f+k*.46f,-1.59f);
                    Book(m,origin,new V(2.32f,.426f,1.35f),rot*Q.Euler(0,11*Cos(k*3.66f),0),bindings[(int)(s+k)%5]);
                }
            }
            // A flight of folded paper lifts off alongside the upper path.
            for(int k=0;k<7;k++)
            {
                float s=84+k*7;
                var carrier=Motion("Paper flock",At(s,k%2==0?8.56f:-8.12f,5.88f+Sin(2*k)*1.07f),
                    Face(s)*Q.Euler(-14,6,Sin(1.24f*k)*26),new V(.86f,.79f,0));
                var plane=new InkMesh();
                V nose=V.forward*2.03f;
                for(int side=-1;side<=1;side+=2)
                {
                    V l=new V(side*1.69f,.44f,-1.3f);
                    V a=new V(.16f*side,0,-1.21f);
                    plane.Triangle(nose,l,a,k%2==0?0xFFF4D9:0xFFF7FC);
                    plane.Triangle(nose,a,V.back*1.21f-up*.64f,0x6AADCB);
                    plane.Rod(l,nose,.043f,.016f,0xD56564,5);
                }
                Part("Paper plane "+k,plane,carrier);
            }
        }
    }
}
