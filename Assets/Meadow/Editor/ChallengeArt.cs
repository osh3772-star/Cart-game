using UnityEngine;
using KartUnity.Courses;
using static KartUnity.Courses.CourseChallenges;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // The centre stays open. Collected objects belong to one kart even on a shared screen.
        void Challenges()
        {
            var paint=new InkMesh();
            var pickup=new Material(enamel){name=SealFinish};
            pickup.SetFloat("_Pickup",1);
            ctx.AddObjectToAsset(SealFinish,pickup);
            Material hoop=null;
            int index=0;
            foreach(Target target in For(n))
            {
                float s=target.station,x=target.lane;
                if(target.kind==Kind.Music) { Keyboard(paint,s); continue; }
                var hook=Motion("Collectible",At(s,x,target.height),Face(s),up*.12f);
                var m=new InkMesh();
                if(target.kind==Kind.Pinwheel)
                {
                    motion[motion.Count-1]=V.forward*82;
                    WindWheel(m,1.19f,0xF05037,0x36C9C1);
                    DoubleArrow(paint,s-7,x,.83f,0xFFE373);
                }
                else if(target.Air)
                {
                    if(!hoop)
                    {
                        hoop=new Material(enamel){name=HoopFinish};
                        hoop.SetFloat("_Pickup",2);
                        ctx.AddObjectToAsset(HoopFinish,hoop);
                    }
                    int tint=n==6?0xFF5F80:n==8?0x5A29B5:n==9?0xEE5939:0xEC4788;
                    float r=target.reach;
                    Loop(m,V.zero,r,n==8?.199f:.163f,tint,0xFFF4A2);
                    m.finish=16;
                    for(int i=0;i<12;i++)
                    {
                        var axis=Rad(PI*i/6);
                        var p=axis*(r-.27f)+V.back*.03f;
                        m.Triangle(p-V.Cross(axis,V.forward)*.11f,p-axis*.22f,p+V.Cross(axis,V.forward)*.11f,0xFFF6B2);
                    }
                    m.finish=255;
                    for(int j=-1;j<=1;j+=2)
                    {
                        V a=V.right*j*r;
                        for(int k=0;k<3;k++)
                        {
                            V b=a+new V(.64f*j,.5f-k*.27f,0);
                            V c=b+new V(j*(.92f-.19f*k),.49f-.21f*k,0);
                            m.Rod(a,b,.27f,.255f,k==0?white:0xFFF9F3);
                            m.Rod(b,c,.255f,.094f,k==0?white:0xFFE5D5);
                            m.Oval(c,V.one*.093f,white);
                        }
                        m.Oval(a,new V(.23f,.37f,.2f),gold);
                    }
                    V top=up*r;
                    if(n==8) JewelStar(m,top,.86f);
                    if(n==6)
                    {
                        V a=top+new V(1.3f,.84f,-.4f),b=top+new V(-1.14f,.51f,0),c=top+new V(-.3f,-.83f,0);
                        V d=top+new V(-.63f,-.09f,-.38f),e=top+new V(-.39f,-.72f,-.26f);
                        m.Triangle(a,b,d,white);
                        m.Triangle(a,d,e,0x5988B8);
                        m.Triangle(a,c,top+new V(-.39f,-.12f,-.5f),0xFFFAF8);
                        m.Rod(b,a,.048f,.026f,0xE88362);
                    }
                    if(n==9) PaperKite(m,top,1.05f);
                    if(n==11) Scallop(m,top-up*.5f,1.4f);
                }
                else
                {
                    bool post=n==1;
                    float radius=post?1.6f:1.51f;
                    Loop(m,V.zero,radius,.072f,post?0xED4560:0x1FB2CF,post?0xFFE699:0x98FFFB);
                    if(post) Envelope(m,V.zero,target.kind==Kind.Mailbox);
                    else if(n==11) Scallop(m,V.down*.74f,1.62f);
                    else
                    {
                        m.Oval(V.zero,V.one*.83f,0x50DDFF,24,14);
                        m.Oval(new V(-.24f,.34f,-.68f),new V(.23f,.14f,.06f),0xFCFFFF);
                        m.finish=15;
                        m.Oval(new V(.28f,-.46f,-.61f),V.one*.082f,0xFCFFFD);
                        m.Oval(new V(.76f,.67f,0),V.one*.18f,0xAFFFF2);
                        m.Oval(new V(-.68f,-.75f,0),V.one*.16f,0xAFFFF2);
                        JewelStar(m,V.back*.85f,.39f);
                    }
                    for(int i=0;i<3;i++) DoubleArrow(paint,s-12+i*3,x,.98f,post?0xFF7378:0xADFFFF);
                }
                Layer("Pickup "+target.kind+" "+index++,m.Bake("Wing seal"),target.Air?hoop:pickup,hook,false);
            }
            if(n==2) MoonCurrent(paint);
            if(n==9)
                for(int j=0;j<3;j++)
                {
                    float s=96+j*4;
                    DoubleArrow(paint,s,-2.4f-j*.69f,.91f,0x6ED2FF);
                    DoubleArrow(paint,s,2.4f+j*.69f,.91f,0xFFCD5D);
                }
            if(n==3)
                foreach(int side in new[]{-1,1})
                {
                    float s=side<0?323:405;
                    var key=Motion("Autumn",At(s,side*4.1f,2.15f),Face(s),up*.145f);
                    key.localScale=V.one*.69f;
                    var mesh=new InkMesh();
                    Loop(mesh,new V(-.51f,.24f,0),.44f,.12f,0xFBA435,0xFFE373);
                    mesh.Rod(new V(-.1f,0,0),new V(.98f,-.25f,0),.117f,.14f,gold);
                    foreach(float a in new[]{.61f,.93f})
                    {
                        V p=new V(a,-.25f*a,0);
                        mesh.Rod(p,p+new V(-.078f,-.34f,0),.089f,.09f,0xFFCF56);
                    }
                    JewelStar(mesh,new V(-.51f,.24f,0),.228f);
                    var symbol=Layer("Pickup Maple "+side,mesh.Bake("Gold key"),pickup,key,false);
                    if(side<0) stage.firstKey=symbol.GetComponent<Renderer>();
                    else stage.secondKey=symbol.GetComponent<Renderer>();
                }
            if(n==5)
            {
                for(int side=-1;side<=1;side+=2)
                for(int k=0;k<5;k++)
                {
                    float s=TourStage.Rock-15+k*3;
                    float x=side*5.46f;
                    paint.Face(At(s,x,.066f),At(s+1,x,.066f),At(s+1.8f,x-.76f*side,.066f),
                               At(s+.8f,x-.76f*side,.066f),k%2==0?0xFFE259:0xFF8270);
                }
            }
            if(paint.Count>0) Layer("Challenge paint",paint.Bake("Rhythm"),enamel,null,false);
        }

        void MoonCurrent(InkMesh m)
        {
            m.finish=96;
            V Water(float s,float off,float lift)=>At(s,CurrentX(s)+off,lift);
            for(float s=CurrentStart;s<CurrentEnd;s+=.5f)
            {
                float e=s+.5f;
                for(int side=-1;side<=1;side+=2)
                {
                    m.Face(Water(s,1.76f*side,.052f),Water(e,1.76f*side,.052f),Water(e,0,.052f),Water(s,0,.052f),0x1486B9);
                    m.Face(Water(s,1.76f*side,.06f),Water(e,1.76f*side,.06f),Water(e,1.58f*side,.06f),Water(s,1.58f*side,.06f),0x71F9FC);
                    if(((int)(s*2))%5==0) m.Oval(Water(s,1.94f*side,.097f),new V(.118f,.088f,.118f),0xC0FFFF,7,4);
                }
                if((s-CurrentStart)%5==0) DoubleArrow(m,s,CurrentX(s),1.28f,0x8DFCFF);
            }
        }

        void DoubleArrow(InkMesh m,float s,float x,float width,int paint)
        {
            byte previous=m.finish;
            m.finish=12;
            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<2;j++)
            {
                float a=s+.83f*j;
                m.Face(At(a,x+width*side,.09f),At(a+.31f,x+width*side,.09f),
                       At(a+1.02f,x,.09f),At(a+.71f,x,.09f),paint);
            }
            m.finish=previous;
        }

        void Keyboard(InkMesh m,float s)
        {
            for(int i=0;i<14;i++)
            {
                float x=(i-7)*.83f;
                int k=i%7;
                void Key(float from,float to,float l,float r,int c,float h)
                {
                    for(float a=from;a<to;a+=.38f)
                    {
                        float b=Min(a+.38f,to);
                        m.Face(At(a,l,h),At(b,l,h),At(b,r,h),At(a,r,h),c);
                    }
                }
                float d=BeatWindow;
                Key(s-d,s+d,x,x+.79f,i%2==0?0xFFF8D9:0xFFE9CD,.056f);
                if(k!=2 && k!=6) Key(s-.22f,s+d,x+.55f,x+1.07f,0x362857,.094f);
                m.finish=17;
                foreach(float a in new[]{s-d,s+d-.28f}) Key(a,a+.28f,x,x+.79f,0xFF6392,.108f);
                m.finish=255;
            }
            foreach(int side in new[]{-1,1})
            {
                float x=side*6.66f;
                var obj=Motion("Tempo",At(s,x,2.9f),Face(s),up*.55f);
                var note=new InkMesh();
                int color=side==1?0xFF6098:0x50D8EF;
                note.finish=43;
                note.Oval(V.down*.57f,new V(.49f,.32f,.29f),color);
                V p=new V(.35f,-.54f,0);
                note.Rod(p,p+up*1.67f,.092f,.095f,color);
                note.Beam(p+up*1.55f,p+up*1.08f+V.right*.7f,.17f,.31f,color);
                Layer("Melody "+s+" "+side,note.Bake("Note"),enamel,obj,false);
            }
        }

        static void Loop(InkMesh m,V p,float radius,float thickness,int primary,int light)
        {
            byte previous=m.finish;
            const int count=48;
            for(int i=0;i<count;i++)
            {
                float a=2*PI*i/count,b=2*PI*(i+1)/count;
                V v=Rad(a),w=Rad(b);
                m.finish=255;
                m.Rod(p+v*radius,p+w*radius,thickness,thickness,primary);
                m.finish=16;
                float r=radius-thickness;
                m.Rod(p+v*r,p+w*r,thickness*.45f,thickness*.45f,light,6);
                if(i%4==0) m.Oval(p+v*radius+V.back*thickness,V.one*(thickness*.6f),light,6,4);
            }
            m.finish=previous;
        }

        static void JewelStar(InkMesh m,V c,float r)
        {
            V Tip(int i)=>c+Rad(PI*i/5+PI*.5f)*(i%2==0?r:.49f*r);
            for(int i=0;i<10;i++)
            {
                V a=Tip(i),b=Tip(i+1);
                m.Triangle(c+V.back*(.29f*r),a,b,i%2==0?gold:0xFFF898);
                m.Triangle(c+V.forward*(.29f*r),b,a,0xF7943C);
                m.Rod(a,b,r*.045f,.045f*r,0xFFF5BC,6);
            }
        }

        static void PaperKite(InkMesh m,V p,float r)
        {
            V[] poles={up*.84f,V.right*.68f,V.down*1.05f,V.left*.68f};
            for(int i=0;i<4;i++)
            {
                V a=p+poles[i]*r,b=p+poles[(i+1)%4]*r;
                m.Triangle(a,p+V.back*(.27f*r),b,i%2==0?0xFE7059:0xFFD16C);
                m.Rod(a,b,.04f*r,.04f*r,white,6);
            }
            m.Oval(p+V.back*(.28f*r),V.one*(.12f*r),white);
        }

        static void Envelope(InkMesh m,V p,bool post)
        {
            if(post)
            {
                m.Rod(p-up*.96f,p-up*.49f,.1f,.13f,0x82402D);
                m.Rod(p-up*.68f,p+up*.49f,.62f,.66f,0xE8404B,18);
                m.Oval(p+up*.49f,new V(.74f,.47f,.74f),0xFC3E47,18,8);
                m.Rod(p+up*.46f,p+up*.54f,.74f,.74f,0xC12C44,18);
                m.Rod(p+up*.35f,p+up*.42f,.66f,.66f,white,18);
                m.Box(p+new V(0,.12f,-.62f),new V(.78f,.21f,.13f),ink,flat);
                m.Box(p+new V(0,-.26f,-.62f),new V(.43f,.27f,.12f),white,flat);
                m.Oval(p+new V(0,-.26f,-.706f),V.one*.08f,0xFF4456);
            }
            else
            {
                m.Box(p,new V(1.96f,1.19f,.24f),0xDC6363,flat);
                m.Box(p+V.back*.06f,new V(1.84f,1.08f,.23f),0xFFEBD1,flat);
                V l=p+new V(-.92f,.54f,-.18f),r=l+V.right*1.84f,tip=p+new V(0,-.1f,-.21f);
                m.Triangle(l,r,tip,0xFFFFEC);
                m.Rod(l,tip,.022f,.033f,0xC98E5C);
                m.Rod(r,tip,.022f,.033f,0xC98E5C);
                V c=tip+V.back*.096f;
                for(int j=-1;j<=1;j+=2)
                {
                    m.Oval(c+V.right*(j*.12f),V.one*.145f,0xFE4865);
                    m.Triangle(c+V.right*(j*.26f),c+V.down*.273f,c+V.back*.13f,0xFE4865);
                }
            }
        }

        static void ShellFan(InkMesh m,V p,float r)
        {
            for(int i=-4;i<=4;i++)
            {
                V a=Rad(PI*.5f+i*.274f);
                V q=p+a*(r*(.95f-.012f*i*i));
                m.Rod(p,q,.044f*r,.155f*r,i%2==0?0xFF9BAD:0xFF647F,9);
                m.Oval(q,V.one*(r*.155f),i%2==0?0xFFC9A6:0xFF94A1);
                m.Rod(p+V.back*.07f*r,q+V.back*.154f*r,.019f*r,.031f*r,0xFFE6AB,6);
            }
        }

        static void Scallop(InkMesh m,V p,float r)
        {
            ShellFan(m,p,r);
            m.Oval(p+V.up*.06f*r,new V(.61f,.18f,.48f)*r,0xFD7F9D,16);
            ShellPearl(m,p+new V(0,.415f,-.26f)*r,r);
        }

        static void ShellPearl(InkMesh m,V pearl,float r)
        {
            m.finish=21;
            m.Oval(pearl,V.one*(r*.31f),0xCDDEFF,16,10);
            m.Oval(pearl+new V(-.12f,.128f,-.26f)*r,V.one*(r*.066f),0xFFFFFA);
            m.finish=255;
        }
    }
}
