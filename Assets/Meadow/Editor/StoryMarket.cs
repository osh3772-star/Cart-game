using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Books(InkMesh m,Transform root)
        {
            // S002: open boxes at ground level, a printed flag and tilted parasol.
            V pole=new V(-.48f,0,1.56f);
            var tilt=Q.Euler(-4,0,-13);
            V crown=pole+tilt*up*5.72f;
            m.Rod(pole-up*.6f,crown+tilt*up*.19f,.094f,.09f,cedar);
            m.Oval(crown+tilt*up*.15f,V.one*.14f,coffee);
            V Rim(float a,float k)=>crown+tilt*new V(Cos(a)*3.82f,-1.34f,Sin(a)*3.82f)*k;
            for(int i=0;i<10;i++)
            {
                float a=i*PI/5,b=a+PI/5;
                m.Triangle(crown,Rim(a,1),Rim(b,1),i%2==0?paper:0xFFF0C9);
                m.Rod(crown,Rim(a,1),.042f,.036f,cedar);
                m.Rod(Rim(a,1),Rim(b,1),.05f,.05f,0xF1AF54);
                V mid=(Rim(a,.66f)+Rim(b,.66f))*.5f;
                for(int j=0;j<5;j++)
                {
                    V r=tilt*Q.Euler(0,-(a+b)*Rad2Deg*.5f,0)*Q.Euler(0,0,-20)*
                        new V(.24f*Cos(j*2*PI/5),0,.24f*Sin(j*2*PI/5));
                    m.Oval(mid+r,V.one*.166f,0xF2B883,8,5);
                }
                m.Oval(mid,V.one*.156f,0xFFE67B);
            }
            int[] covers={0x437B81,0xD47F55,0x9072AA,0x95AC6F,0xE0B052};
            for(int i=-1;i<=1;i++)
            {
                V p=new V(2.27f*i,0,i==0?-1.29f:-.58f);
                m.Box(p+up*.3f,new V(2.16f,.72f,1.74f),0xC6874B,flat);
                m.Box(p+up*.66f,new V(2.16f,.1f,1.74f),0x82512E,flat);
                for(int j=0;j<8;j++)
                {
                    var lean=Q.Euler(0,0,j==7?-13:3*Sin(j));
                    V q=p+new V((j-3.5f)*.23f,.79f+.07f*Cos(i+2*j),-.28f);
                    m.Box(q,new V(.213f,.88f,.94f),covers[(i+1+j)%5],lean);
                    m.Box(q+up*.025f,new V(.167f,.875f,.874f),paper,lean);
                    m.Box(q+up*.216f+front*.477f,new V(.15f,.092f,.021f),paper,lean);
                }
                for(int j=0;j<3;j++)
                {
                    V q=p+new V(.11f*Sin(j),.8f+j*.195f,.48f);
                    m.Box(q,new V(1.18f,.19f,.68f),covers[(i+j+2)%5],flat);
                    m.Box(q+front*.019f,new V(1.151f,.128f,.69f),paper,flat);
                }
            }
            V flag=new V(-4.51f,0,-.99f);
            m.Rod(flag-up,flag+up*5.08f,.081f,.078f,cedar);
            m.Beam(flag+up*4.85f,flag+new V(2.03f,4.85f,0),.095f,.11f,cedar);
            V sign=flag+new V(1,3.11f,0);
            m.Box(sign,new V(1.62f,3.42f,.061f),0xBEE6EE,flat);
            Panel(root,"S002 flag",sign+front*.045f,1.5f,3.1f,1362,656,223,508);
        }

        static void PicnicTable(InkMesh m)
        {
            // S005. Exposed growth rings, roots, glass, drink can and a small tray.
            V top=up*1.32f;
            m.Rod(-up*1.4f,top,2.06f,1.79f,cedar,25);
            for(int j=0;j<19;j++)
            {
                V d=new V(Cos(j*2*PI/19),0,Sin(j*2*PI/19));
                m.Rod(d*2.11f-up*.64f,top+d*1.72f-up*.02f,.34f,.105f,
                    j%3==0?0x80422B:0xB66B42,7);
            }
            for(int j=0;j<9;j++)
                m.Disk(top+up*(.01f*j+.008f),1.72f-.18f*j,1.69f-.18f*j,
                    j%2==0?0xF3B970:0xDB955B,27);
            // The second bottle and open cup remain behind the tin.
            V bottle=top+new V(-.28f,.05f,.876f);
            m.Rod(bottle,bottle+up*1.28f,.341f,.353f,0x853D25,18);
            m.Rod(bottle+up*1.27f,bottle+up*1.56f,.351f,.163f,0x9A4829,18);
            m.Rod(bottle+up*1.55f,bottle+up*2.01f,.161f,.158f,0x633124,18);
            m.Rod(bottle+up*1.94f,bottle+up*2.04f,.193f,.193f,gold,18);
            m.Rod(bottle+up*.55f,bottle+up*.946f,.36f,.36f,0xCA4839,18);
            V p=top+new V(-.82f,.04f,-.17f);
            m.Rod(p,p+up*1.55f,.473f,.473f,0xFFEBCF,24);
            m.Rod(p+up*.08f,p+up*.68f,.48f,.48f,0x342F36,24);
            m.Rod(p+up*.68f,p+up*.86f,.48f,.48f,0xCF463C,24);
            foreach(float y in new[]{.06f,1.51f})
                m.Rod(p+up*y,p+up*(y+.085f),.49f,.49f,0xCDC8C4,24);
            m.Oval(p+up*1.596f+front*.19f,new V(.19f,.018f,.12f),ink);
            m.Oval(p+up*1.603f-front*.09f,new V(.101f,.021f,.173f),paper);
            p=top+new V(.651f,.041f,.491f);
            m.Rod(p,p+up*1.13f,.312f,.42f,0xBCE9F5,18);
            m.Rod(p+up*.04f,p+up*.54f,.33f,.377f,0xF89127,18);
            m.Rod(p+up*1.09f,p+up*1.17f,.434f,.434f,paper,18);
            p=top+new V(.62f,.114f,-.674f);
            m.Box(p,new V(1.25f,.19f,.81f),0xE9DFCC,flat);
            m.Box(p+up*.096f,new V(1.16f,.015f,.73f),0xC07935,flat);
            for(int i=-1;i<=1;i++)
                m.Oval(p+up*.15f+front*i*.215f,new V(.47f,.11f,.101f),0xFFA84B);
        }

        void Booth(InkMesh m,Transform root,bool ice)
        {
            const int red=0xDB3C30;
            V sign=up*4.44f;
            foreach(int i in new[]{-1,1})
            {
                V p=V.right*(i*3.03f);
                m.Rod(p-up*.76f,p+up*5.46f,.105f,.105f,coffee);
                m.Oval(p+up*3.22f,V.one*.31f,0xFFDD7B);
            }
            m.Box(sign,new V(6.33f,1.96f,.23f),ice?paper:red,flat);
            m.Box(sign-up*.94f,new V(6.36f,.19f,.26f),ice?0x359ECB:gold,flat);
            Panel(root,root.name+" sign",sign+front*.146f,6,1.41f,1030,ice?1420:1182,960,229);
            m.Box(up*.72f,new V(6.18f,1.65f,1.31f),red,flat);
            m.Box(up*1.57f,new V(6.4f,.14f,1.4f),0xFFD189,flat);
            if(!ice)
            {
                for(int j=-3;j<=3;j++)
                {
                    V p=up*3.19f+V.right*(j*.804f);
                    m.Oval(p,new V(.36f,.47f,.36f),0xFFF09C,12,7);
                    m.Rod(p-up*.48f,p-up*.411f,.19f,.19f,coffee);
                }
                return;
            }
            for(int i=-1;i<=1;i++)
            {
                V p=V.right*i*1.64f+up*1.64f;
                m.Rod(p,p+up*.68f,.367f,.702f,paper,16);
                m.Rod(p+up*.619f,p+up*.69f,.74f,.74f,0x53ADD8,18);
                m.Oval(p+up*.71f,new V(.676f,.81f,.65f),i==0?0xC1D538:0xF84865,16,10);
                Panel(root,"S014 ice "+i,p+up*.38f+front*.669f,.51f,.47f,1664,766,293,296);
            }
        }

        void Stage(InkMesh m,Transform root)
        {
            m.Box(up*.93f,new V(15.4f,2.21f,5),0xFFF6F4,flat);
            m.Box(up*5.68f+V.forward*1.99f,new V(14.96f,8.21f,.26f),0xFFF1AF,flat);
            for(int i=-1;i<=1;i+=2)
                m.Box(new V(i*7.13f,5.74f,1.44f),new V(1.4f,8.41f,1.56f),0xDA2D35,flat);
            m.Box(new V(0,9.68f,1.44f),new V(15.66f,1.01f,1.56f),0xE43339,flat);
            for(int i=0;i<4;i++)
            {
                bool outer=i==0 || i==3;
                V p=new V((i-1.5f)*3.13f,4.49f,outer?.33f:-1.33f);
                m.Oval(new V(p.x,2.051f,p.z),new V(1.23f,.026f,.52f),0xDAC7C9);
                Panel(root,"C020 "+i,p,4.07f,5.14f,i*512+3,0,506,632);
            }
            for(int i=-1;i<=1;i+=2)
            for(int j=0;j<3;j++)
            {
                V note=new V(7.1f*i,3.3f+1.96f*j,.6f);
                m.Oval(note,new V(.3f,.2f,.085f),gold);
                m.Beam(note+V.right*.23f,note+new V(.23f,.98f,0),.13f,.12f,gold);
                m.Beam(note+new V(.23f,.98f,0),note+new V(.5f,.69f,0),.135f,.12f,gold);
            }
            // C043: only the backs of the crowd seen from the stage.
            var crowd=new InkMesh();
            for(int i=-5;i<=5;i++)
            {
                V p=new V(i*1.43f,1.428f+.064f*Sin(i*1.8f),-3.68f-.61f*Cos(i));
                int c=i%3==0?0xA79FC2:0x8BA5A4;
                crowd.Oval(p+up*.33f,new V(.837f,.823f,.72f),c,14,8);
                crowd.Oval(p-up*.61f,new V(.684f,.78f,.591f),c,14,8);
                foreach(int side in new[]{-1,1})
                {
                    crowd.Oval(p+new V(.36f*side,1.064f,0),new V(.12f,.20f,.12f),c);
                    crowd.Oval(p+new V(.179f*side,-1.266f,0),new V(.169f,.229f,.183f),c);
                }
            }
            Part("C043 crowd",crowd,root);
            FestivalStage(m,root);
        }
    }
}
