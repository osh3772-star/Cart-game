using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Local z- faces the road. Sewn canvas, piping, scallops and tassels.
        static void Awning(InkMesh m,V origin,Q q,int stripe,int edge)
        {
            const float pitch=.84f;
            V P(float x,float y,float z)=>origin+q*new V(x,y,z);
            foreach(int side in new[]{-1,1})
            {
                V foot=P(side*3.24f,-1,.97f);
                m.Rod(foot,P(side*3.24f,4.93f,.97f),.15f,.109f,0x8E513B);
                m.Rod(P(side*3.24f,3.13f,.97f),P(side*3.24f,4.17f,-1.76f),.089f,.076f,0xA26240);
                m.Oval(P(side*3.24f,5.07f,.97f),V.one*.209f,gold,10,5);
            }
            m.Beam(P(-3.81f,4.24f,-1.95f),P(3.81f,4.24f,-1.95f),.146f,.182f,0x8D4637);
            for(int panel=-4;panel<=4;panel++)
            {
                int hue=panel%2==0?stripe:0xFFF4D7;
                float x=panel*pitch;
                V Sail(float u,float v)=>P(x+u*pitch,4.92f-.65f*v+.22f*Sin(PI*v),1.15f-3.18f*v);
                for(int k=0;k<8;k++)
                {
                    float v=k*.125f;
                    m.Face(Sail(-.5f,v),Sail(.5f,v),Sail(.5f,v+.125f),Sail(-.5f,v+.125f),hue);
                    m.Rod(Sail(-.5f,v),Sail(-.5f,v+.125f),.026f,.026f,0xFFD39A,5);
                    float a=PI*k/8,b=PI*(k+1)/8;
                    V Hem(float r)=>P(x-pitch*.5f*Cos(r),4-.34f*Sin(r),-2.083f-.06f*Sin(r));
                    m.Face(Sail(-Cos(a)*.5f,1),Sail(-Cos(b)*.5f,1),Hem(b),Hem(a),hue);
                    m.Rod(Hem(a),Hem(b),.037f,.037f,edge,5);
                }
                if(panel%2==0)
                {
                    m.Oval(P(x,3.58f,-2.15f),V.one*.104f,gold,8,5);
                    m.Rod(P(x,3.56f,-2.15f),P(x,3.29f,-2.15f),.045f,.106f,stripe,8);
                }
            }
        }

        void Bookshop(InkMesh m,float s,int side,int tint)
        {
            V basePoint=Soil(s,side*12.48f,.11f);
            if(!Open(basePoint,3.33f)) return;
            Q q=Face(s)*Q.Euler(0,side*58,0);
            V P(float x,float y,float z)=>basePoint+q*new V(x,y,z);
            Awning(m,basePoint,q,tint,0xD57A41);
            m.Box(P(0,.45f,.02f),new V(6.08f,1.44f,1.85f),0x97553E,q);
            m.Box(P(0,1.24f,.02f),new V(6.24f,.184f,2),0xF6C171,q);
            m.Box(P(0,.63f,-.93f),new V(5.71f,.89f,.08f),0xFFDBA6,q);
            m.Box(P(0,.63f,-.982f),new V(5.56f,.74f,.048f),tint,q);
            for(int j=-3;j<=3;j++)
            {
                var place=P(j*.76f,.62f,-1.021f);
                m.Rod(place,place+q*V.back*.059f,.17f,.161f,0xFFF0C5,6);
            }
            foreach(int col in new[]{-1,1})
            {
                for(int j=0;j<5;j++)
                {
                    var angle=q*Q.Euler(0,8*Sin(2.73f*j+col),0);
                    Book(m,P(col*2.06f,1.47f+j*.236f,0),new V(1.41f,.232f,1.15f),angle,bindings[(j+(int)s+col)%5]);
                }
                var seat=P(col*3.85f,.871f,-1.034f);
                m.Rod(seat-up*.94f,seat,.417f,.29f,0xA97445);
                m.Rod(seat,seat+up*.173f,.712f,.685f,tint,14);
                m.Rod(seat+up*.177f,seat+up*.214f,.64f,.64f,white,14);
            }
            // Open book on a stand, with lines of print and a ribbon.
            var hinge=P(0,1.92f,-.223f);
            foreach(int leaf in new[]{-1,1})
            {
                V Page(float u,float v)=>hinge+q*new V(1.28f*leaf*u,.714f*v+.184f*Sin(u*3),.427f*v-.17f*Sin(u*PI));
                var color=leaf==1?0xE85F68:0x428CA1;
                for(int k=0;k<8;k++)
                {
                    float a=k/8f,b=a+.125f;
                    m.Face(Page(a,-1),Page(b,-1),Page(b,1),Page(a,1),0xFFEDBA);
                    m.Rod(Page(a,-1),Page(b,-1),.05f,.05f,color,6);
                    m.Rod(Page(a,1),Page(b,1),.05f,.05f,color,6);
                    if(k>0 && k<7)
                        for(int j=-2;j<=2;j++)
                        {
                            V off=q*V.back*.019f;
                            if(j==-2 && k>4) continue;
                            m.Rod(Page(a,j*.249f)+off,Page(b,j*.249f)+off,.025f,.025f,j==2?color:0x975332,5);
                        }
                }
                m.Rod(Page(1,-1),Page(1,1),.05f,.05f,color);
            }
            m.Beam(P(.31f,1.39f,-.59f),P(.31f,.85f,-1.166f),.139f,.061f,0xCA394C);
            Festoon(m,P(-3.39f,3.77f,.69f),P(3.39f,3.77f,.69f),.41f,11,false,0xFC795F,0x3EBDBD);
            var medallion=Motion("Bookseller",P(0,5.17f,-.84f),q,V.zero);
            var sign=new InkMesh();
            sign.Rod(V.zero,V.back*.17f,1.21f,1.16f,0x97513D,20);
            sign.Rod(V.back*.17f,V.back*.24f,1.13f,1.1f,gold,20);
            sign.Rod(V.back*.24f,V.back*.26f,1.01f,1.01f,tint,20);
            foreach(int dir in new[]{-1,1})
            {
                V a=V.right*dir*.381f+V.back*.308f;
                var angle=Q.Euler(0,0,dir*9);
                sign.Box(a,new V(.742f,.906f,.091f),white,angle);
                for(int k=-1;k<=1;k++)
                    sign.Box(a+angle*up*(k*.19f)+V.back*.071f,new V(.47f,.057f,.054f),0xC77642,angle);
            }
            Part("Books in bloom "+s,sign,medallion);
            foreach(int dir in new[]{-1,1})
                Plant("ConfettiHedge",s+dir*5.71f,side*10.58f,.93f,dir*17);
        }

        void Soffit(InkMesh m,float upper,float lower,bool concert)
        {
            // The trim follows the upper deck, including its bank. The inlays
            // follow the lower edge of the girders, leaving the lower camera clear.
            V P(float a,float x,float h)=>At(upper+a,x,h);
            int wine=concert?0x421D49:0x893F43;
            for(int j=-12;j<=12;j++)
            {
                float a=j*.95f;
                int light=concert?j%2==0?0xFF4C75:0xFFAA39:j%2==0?0x6CCDC4:0xFBC66B;
                m.Face(P(a-.455f,-6.31f,-.391f),P(a+.455f,-6.31f,-.391f),
                    P(a+.455f,6.31f,-.391f),P(a-.455f,6.31f,-.391f),j%2==0?wine:concert?0x351F45:0x9E554A);
                foreach(int side in new[]{-1,1})
                {
                    float x=side*6.48f;
                    m.finish=(byte)(concert?185+Abs(j)%6:12);
                    m.Face(P(a-.385f,x,-.205f),P(a+.385f,x,-.205f),P(a+.385f,x,.037f),P(a-.385f,x,.037f),light);
                    m.Rod(P(a,side*.52f,-.428f),P(a,side*5.53f,-.428f),.044f,.044f,light,6);
                    m.finish=255;
                    if(j%3!=0) continue;
                    Glow(P(a,x,-.131f),concert?1.39f:.81f,light,concert?(byte)117:(byte)73);
                }
            }
            foreach(int side in new[]{-1,1})
            {
                for(int k=-5;k<=5;k++)
                {
                    float s=lower+1.36f*k;
                    V point=At(s,side*7.38f,.23f);
                    var q=Face(s)*Q.Euler(0,90,0);
                    if(concert)
                    {
                        const int navy=0x302049;
                        m.Box(point+up*1.04f,new V(1.34f,2.87f,.36f),navy,q);
                        for(int bar=-1;bar<=1;bar++)
                        for(int level=0;level<8;level++)
                        {
                            m.finish=(byte)(level+185);
                            var light=level>5?0xFF5487:level>2?0xFFCF63:0x61EED3;
                            m.Box(point+q*new V(.407f*bar,level*.292f,-.223f*side),
                                new V(.319f,.214f,.11f),light,q);
                        }
                        m.finish=255;
                        Glow(point+up+Right(s)*(-side*.51f),1.91f,k%2==0?0xE82F5D:0xFF9C45,109);
                    }
                    else
                    {
                        float angle=k%4==0?7:k%3==0?-5:0;
                        var lean=q*Q.Euler(0,0,angle);
                        var h=1.99f+.394f*Cos(3.72f*k);
                        int binding=bindings[(k+5)%5];
                        V Spine(float x,float y,float z)=>point+lean*new V(x,y,-side*z);
                        m.Box(Spine(0,h*.5f-.17f,-.043f),new V(1.04f,h+.49f,.722f),binding,lean);
                        m.Box(Spine(0,h*.5f-.25f,-.055f),new V(1.063f,h+.508f,.675f),0xFFF0CF,lean);
                        m.Rod(Spine(0,-.39f,.322f),Spine(0,h+.09f,.322f),.475f,.474f,binding,14);
                        foreach(float y in new[]{.07f,.192f,h-.24f,h-.13f})
                            m.Rod(Spine(0,y,.322f),Spine(0,y+.065f,.322f),.497f,.497f,gold,14);
                        m.Box(Spine(0,h*.557f,.763f),new V(.677f,.631f,.118f),gold,lean);
                        m.Box(Spine(0,h*.557f,.834f),new V(.599f,.566f,.04f),paper,lean);
                        for(int j=-1;j<=1;j++)
                            m.Box(Spine(0,h*.557f+.126f*j,.865f),new V(j==1?.295f:.417f,.05f,.037f),binding,lean);
                    }
                }
            }
        }
    }
}
