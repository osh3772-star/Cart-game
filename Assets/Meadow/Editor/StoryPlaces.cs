using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Clearing(InkMesh m)
        {
            if(n==10)
            {
                // Anchor the forest clearing on the opposite bank of the cut.
                m.Rod(-up*10,-up*1.46f,6.62f,4.96f,0x534858,13);
                for(int rock=0;rock<13;rock++)
                {
                    float a=rock*2*PI/13;
                    var foot=new V(5.29f*Sin(a),-4.14f,4.11f*Cos(a));
                    m.Oval(foot,new V(1.85f,3.09f,1.62f),rock%2==0?0x645663:0x827171,8,6);
                    m.Oval(foot+up*2.45f,new V(1.86f,.75f,1.65f),rock%2==0?0x689258:0x66904F,9,6);
                }
            }
            // A scalloped hedge framing the open gap between broadleaf trunks.
            m.Oval(-up*1.36f,new V(8.21f,1.44f,6.35f),0xB3CF7C,27,10);
            for(int i=-7;i<=7;i++)
            {
                float u=i*.18f;
                V p=new V(10.4f*Sin(u),0,7.64f*Cos(u));
                if(i%3==0)
                {
                    m.Rod(p-up*5,p+up*15,1.23f,.71f,0xB38361,12);
                    for(int j=-1;j<=1;j+=2)
                    {
                        V tip=p+new V(j*3.71f,13.56f+Sin(i+j),0);
                        m.Rod(p+up*8,tip,.78f,.51f,0xCD9775,10);
                        m.Oval(tip,new V(4.81f,3.42f,4.25f),0x679D5E,14,9);
                        m.Oval(tip+up*2.32f,new V(4.15f,2.91f,4.3f),0x91BC69,14,7);
                    }
                }
                for(int j=0;j<5;j++)
                {
                    V b=p+new V(Sin(i+j),.36f+Cos(j*1.45f+i),-1.14f);
                    m.Oval(b,new V(1.47f,1.72f,1.53f),j%2==0?0x6CA666:0x85B76A,11,7);
                }
            }
        }

        void Treasure(InkMesh m,Transform root)
        {
            const int brass=0xFFD153, boards=0xBA6842;
            V p=up*.76f;
            m.Box(p,new V(4.34f,1.58f,2.54f),coffee,flat);
            for(int i=0;i<3;i++)
                m.Box(up*(.272f+i*.491f),new V(4.36f,.451f,2.57f),boards,flat);
            // A real hollow half barrel. Its mesh has the origin on the back hinge,
            // leaving room for the treasure when the lid swings up.
            var lid=new InkMesh();
            const int segments=10;
            V Cap(int j,float x,float r=1.29f)=>new V(x,r*Sin(PI*j/segments),r*Cos(PI*j/segments)-1.29f);
            for(int i=0;i<segments;i++)
            {
                lid.Face(Cap(i,-2.15f),Cap(i,2.15f),Cap(i+1,2.15f),Cap(i+1,-2.15f),
                    i%2==0?boards:0xD3824A);
                lid.Beam(Cap(i,-2.15f),Cap(i,2.15f),.041f,.052f,cedar);
                foreach(int side in new[]{-1,1})
                {
                    float x=side*2.1f;
                    lid.Triangle(new V(x,0,-1.29f),Cap(i,x),Cap(i+1,x),boards);
                }
                for(int k=-1;k<=1;k++)
                {
                    float x=k*2.09f;
                    lid.Face(Cap(i,x-.123f,1.331f),Cap(i,x+.123f,1.331f),
                             Cap(i+1,x+.123f,1.331f),Cap(i+1,x-.123f,1.331f),brass);
                    if(i%2==1) lid.Oval(Cap(i,x,1.344f),V.one*.059f,white,6,3);
                }
            }
            lid.Box(new V(0,0,-2.57f),new V(4.46f,.128f,.17f),brass,flat);
            lid.Box(new V(0,0,-1.29f),new V(4.21f,.057f,2.4f),0x7B3427,flat);
            stage.treasureLid=Part("S010 lid",lid,root);
            stage.treasureLid.localPosition=new V(0,1.54f,1.29f);
            for(int i=-1;i<=1;i++)
            {
                V axis=V.right*i*2.109f;
                m.Box(axis+up*.74f,new V(.215f,1.51f,2.651f),brass,flat);
                m.Rod(axis*.75f+new V(-.22f,1.54f,1.29f),axis*.75f+new V(.22f,1.54f,1.29f),.121f,.121f,cedar);
            }
            var gems=new InkMesh{finish=18};
            JewelStar(gems,V.zero,1.11f);
            foreach(int side in new[]{-1,1})
            {
                JewelStar(gems,new V(side*1.49f,-.52f,-.1f),.52f);
                for(int i=0;i<6;i++)
                {
                    V coin=new V(side*(.48f+.37f*i),1.45f*Sin(i*2.4f)-.26f,.23f*Cos(i*1.31f));
                    gems.Oval(coin,V.one*(i%2==0?.119f:.074f),i%3==0?0x69FAEA:0xFFF1A3,7,4);
                }
            }
            stage.treasureStars=Part("S010 find",gems,root);
            stage.PoseTreasure(0);
            foreach(float h in new[]{.12f,1.48f})
                m.Box(up*h,new V(4.52f,.157f,2.74f),brass,flat);
            m.Box(up*1.473f+front*1.39f,new V(4.38f,.073f,.044f),coffee,flat);
            m.Box(up*1.419f+front*1.43f,new V(.71f,.61f,.17f),brass,flat);
            m.Oval(up*1.438f+front*1.52f,new V(.123f,.138f,.046f),coffee);
            foreach(int j in new[]{-1,1})
            {
                V post=new V(j*4.63f,0,1.58f);
                float h=j<0?3.39f:3.51f;
                m.Rod(post-up*1.76f,post+up*h,.166f,.16f,cedar);
                V sign=post+up*h;
                float height=j<0?1.29f:1.73f;
                m.Box(sign,new V(4.64f,height+.17f,.31f),0x8F4F37,flat);
                m.Box(sign+front*.048f,new V(4.46f,height,.28f),0xFAD79A,flat);
                for(int j2=-1;j2<=1;j2+=2)
                {
                    V end=sign+V.right*j2*2.24f;
                    m.Beam(end-up*(height*.5f),end+up*(height*.5f),.15f,.41f,0xA4613B);
                    m.Oval(end+up*(height*.5f),V.one*.11f,brass,8,4);
                }
                for(int k=-1;k<=1;k+=2)
                    m.Oval(sign+new V(k*2.046f,0,-.198f),V.one*.078f,cedar);
                if(j<0) Panel(root,"S010 approach",sign+front*.216f,3.82f,.939f,0,1189,995,207);
                else Panel(root,"S010 chest",sign+front*.216f,3.82f,1.42f,0,1401,995,385);
            }
        }

        static void TileHouse(InkMesh m)
        {
            // S015: salmon plaster, vertical wood siding, tiled hip and hanging bell.
            m.Box(up*2,new V(11.4f,4.27f,7.4f),0xF39A79,flat);
            m.Box(up*3.07f,new V(11.51f,2.24f,7.53f),0xFFE3B2,flat);
            for(int i=-11;i<=11;i++)
                m.Box(new V(i*.48f,3.07f,-3.79f),new V(.087f,2.25f,.14f),0xBC855B,flat);
            m.Box(up*2,new V(11.61f,.166f,7.72f),paper,flat);
            for(int i=-1;i<=1;i+=2)
            {
                m.Box(new V(i*5.66f,2.09f,-3.78f),new V(.24f,4.24f,.24f),cedar,flat);
                m.Box(new V(i*1.55f,1.79f,-3.86f),new V(.23f,3.65f,.24f),cedar,flat);
            }
            m.Box(new V(0,1.8f,-3.88f),new V(2.88f,3.72f,.17f),0x613F3E,flat);
            m.Box(new V(-.76f,1.85f,-4.01f),new V(1.34f,3.63f,.14f),0xBEE2D9,flat);
            for(int j=0;j<4;j++)
                m.Box(new V(-.76f,j*.91f+.44f,-4.1f),new V(1.36f,.074f,.102f),cedar,flat);
            m.Box(up*4.24f,new V(13.67f,.44f,9.5f),0xAA6340,flat);
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<9;j++)
                {
                    float t=j/9f;
                    V R(float x,float z,float k)=>new V(x*(7-4.99f*k),4.47f+2.44f*k,z*4.94f*(1-k));
                    void Tiles(V a,V b,V c,V d,int count)
                    {
                        if(c==d) m.Triangle(a,b,c,0xDC855F);
                        else m.Face(a,b,c,d,0xDC855F);
                        for(int i=0;i<=count;i++)
                        {
                            float u=(float)i/count;
                            m.Rod(V.Lerp(a,b,u),V.Lerp(d,c,u),.104f,.084f,0xF3A578);
                        }
                        m.Rod(a,b,.081f,.081f,0xB46143);
                    }
                    float k=t+1/9f;
                    Tiles(R(-1,side,t),R(1,side,t),R(1,side,k),R(-1,side,k),32);
                    Tiles(R(side,-1,t),R(side,1,t),R(side,1,k),R(side,-1,k),19);
                }
            }
            m.Rod(new V(-2.1f,6.96f,0),new V(2.1f,6.96f,0),.18f,.18f,0xBB6843);
            V bell=new V(3.72f,3.14f,-4.61f);
            m.Rod(bell-up*.82f,bell+up*1.14f,.038f,.038f,coffee);
            m.Oval(bell,V.one*.429f,0xD54539,16,9);
            m.Rod(bell-up*.154f,bell-up*.048f,.444f,.444f,paper,16);
        }

        void BrookBank(InkMesh m)
        {
            // West loop, alongside the existing pond. Keep the far bank low.
            V P(float s,float x)=>At(s,x)+up*(.06f-t.SurfaceHeight(s,x));
            for(int i=0;i<64;i++)
            {
                float s=83+i*1.24f;
                float Width(float d)=>17+1.31f*Sin(d*.19f);
                float next=s+1.24f;
                m.Face(P(s,9),P(next,9),P(next,Width(next)),P(s,Width(s)),0x69C9D9);
                for(int j=0;j<2;j++)
                {
                    V p=P(s,j==0?9.08f:Width(s));
                    m.Oval(p,new V(.97f,.43f,.86f),i%3==0?0xD5C599:0xB4B6A0,9,5);
                    if(j==1) m.Oval(p+Right(s)*1.52f,new V(1.93f,.97f,2.23f),0x83AF63);
                }
                if(i%13<5) m.Oval(P(s,10.36f+1.23f*(i%13)),new V(.96f,.26f,1.11f),0xEBD5A9,11,5);
                else m.Disk(P(s,12+Sin(i)*1.51f)+up*.02f,.67f,.15f,0xADFFFF);
            }
        }

        static void LampTable(InkMesh m)
        {
            m.Box(up*.65f,new V(3.11f,1.38f,2.26f),0xEDC99C,flat);
            m.Box(up*1.345f,new V(3.16f,.092f,2.32f),0xFFE3BA,flat);
            m.Box(up*1.396f,new V(3.14f,.022f,.046f),cedar,flat);
            m.Box(up*1.418f,new V(.29f,.04f,2.29f),0xD29F70,flat);
            V p=new V(-.91f,1.41f,-.33f);
            m.Rod(p,p+up*.13f,.43f,.36f,0xBD873A);
            m.finish=12;
            m.Oval(p+up*.55f,new V(.36f,.55f,.36f),0xFFDB58,16,9);
            m.finish=255;
            m.Rod(p+up*.98f,p+up*1.11f,.36f,.26f,cedar);
            for(int i=0;i<12;i++)
                m.Beam(p+up*1.11f+Rad(i*PI/12)*.26f,p+up*1.11f+Rad((i+1)*PI/12)*.26f,.055f,.055f,coffee);
            m.Rod(new V(.89f,1.39f,-.28f),new V(.89f,1.81f,-.28f),.17f,.22f,paper,14);
        }
    }
}
