using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        static void Dispatch(InkMesh m)
        {
            // Open clerk's window, job slips and a hand bell. Keep the notice silhouettes
            // staggered so they read from a moving kart without tiny type or flat lettering.
            const int pine=0xC37B43, plum=0x87404C, canvas=0xFF765C, mint=0x42A898;
            m.Box(up*.18f,new V(10.7f,.43f,6.37f),cedar,flat);
            m.Box(up*2.56f+V.forward*1.96f,new V(9.44f,4.63f,.35f),0xFCE3A1,flat);
            m.Box(up*1.37f+front*1.99f,new V(9.3f,2.42f,1.36f),0xE4A360,flat);
            for(int i=-5;i<=5;i++)
                m.Box(new V(i*.831f,1.47f,-2.71f),new V(.78f,1.91f,.112f),i%2==0?0xD2894E:pine,flat);
            foreach(int sign in new[]{-1,1})
            {
                V side=V.right*4.61f*sign;
                foreach(int j in new[]{-1,1})
                    m.Box(side+up*2.47f+front*j*2.33f,new V(.38f,5.15f,.39f),coffee,flat);
                m.Box(side+up*1.35f,new V(.18f,2.15f,4.77f),pine,flat);
                m.Box(side+up*4.34f,new V(.16f,1.48f,4.68f),mint,flat);
                V a=side+up*4.96f+front*2.39f;
                m.Rod(a,a+up*1.12f,.113f,.13f,0xBE7949);
                m.Oval(a+up*1.25f,V.one*.265f,gold);
                for(int i=0;i<3;i++)
                    m.Box(new V(sign*(2.5f+i*.62f),1.52f,-2.806f),new V(.56f,.85f,.091f),paper,Q.Euler(0,0,sign*(i-1)*6));
            }
            m.Box(up*2.49f+front*2.24f,new V(10,.24f,1.78f),0x753433,flat);
            m.Box(up*2.64f+front*2.24f,new V(10,.08f,1.82f),0xEDB275,flat);
            for(int j=0;j<8;j++)
            {
                V p=new V(-3.66f+j*1.05f,3.73f,1.72f);
                m.Box(p,new V(.91f,1.37f,.11f),j%2==0?paper:0xFFF7B6,Q.Euler(0,0,j%3*4-5));
                m.Oval(p+up*.48f+front*.09f,V.one*.097f,plum);
                for(int k=0;k<3;k++)
                    m.Box(p+front*.08f-up*(.19f*k),new V(.55f,.051f,.043f),0xBB8259,flat);
            }
            for(int i=-5;i<=5;i++)
            {
                V p=new V(i*.98f,5.48f,0);
                int c=i%2==0?canvas:0xFFE9AD;
                foreach(int j in new[]{-1,1})
                {
                    m.Box(p+front*j*1.71f,new V(.982f,.23f,3.58f),c,Q.Euler(-j*14,0,0));
                    V lip=p+front*j*3.42f-up*.49f;
                    m.Oval(lip,new V(.508f,.424f,.273f),c,12,6);
                }
            }
            // Round stamp with wings and the envelope emblem from the delivery.
            V seal=up*5.61f+front*3.54f;
            m.Rod(seal,seal+front*.28f,1.63f,1.55f,plum,24);
            m.Rod(seal+front*.29f,seal+front*.36f,1.41f,1.48f,mint,24);
            Envelope(m,seal+front*.54f,false);
            foreach(int j in new[]{-1,1})
                for(int i=0;i<3;i++)
                {
                    V a=seal+V.right*j*1.24f-up*i*.23f;
                    V b=a+new V((1.67f-.39f*i)*j,.92f-.31f*i,0);
                    m.Rod(a,b,.26f,.133f,white);
                    m.Oval(b,V.one*.136f,white);
                }
            for(int i=0;i<7;i++)
            {
                V p=new V(-3.6f+i*1.19f,4.04f,-2.44f);
                float a=Sin(i*4.23f)*11;
                m.Rod(p,p+up*.91f,.019f,.021f,coffee,5);
                m.Box(p,new V(.64f,.99f,.12f),0xD29C60,Q.Euler(0,0,a));
                m.Oval(p+front*.074f+up*.33f,V.one*.052f,coffee,7,4);
                m.Box(p+front*.084f,new V(.37f,.104f,.05f),i%2==0?plum:mint,Q.Euler(0,0,a));
            }
            V tray=V.right*2.48f+up*2.74f+front*2.55f;
            m.Rod(tray,tray+up*.1f,.49f,.46f,coffee);
            m.Oval(tray+up*.18f,new V(.421f,.373f,.421f),gold);
            m.Oval(tray+up*.59f,V.one*.112f,white);
            for(int j=0;j<5;j++)
                m.Box(new V(-2.89f,2.78f+j*.161f,-2.48f),new V(1.14f,.145f,.89f),j%2==0?white:0xFFDC92,Q.Euler(0,j*11,0));
        }

        void Village(InkMesh m)
        {
            ParcelWalk(m);
            Plant("ReedInn",155,-17,1.1f,18);
            Plant("ReedInn",477,17,1.33f,-21);
            foreach(int s in new[]{34,58,133,178,208,242,292,427,458,489})
            {
                int sign=s>=427?1:-1;
                Plant("SugarLinden",s,sign*13.66f,1.08f+.27f*Sin(s));
                for(int i=-1;i<=1;i++)
                    Plant("ConfettiHedge",s+i*2.22f,sign*10.73f,.78f+.19f*Cos(s+i*23));
            }
            foreach(float s in new[]{64f,139,190,216,236,447,503})
            {
                V a=At(s,-8.74f,7.56f), b=At(s,8.74f,7.56f);
                foreach(V p in new[]{a,b})
                {
                    m.Rod(p-up*12,p,.15f,.132f,0x965138);
                    m.Rod(p-up*.45f,p+up*.21f,.167f,.147f,white);
                    m.Oval(p+up*.33f,V.one*.23f,gold);
                }
                Festoon(m,a,b,1.28f,16,false,0xED5B58,0x28BDAE);
            }
            for(int j=0;j<2;j++)
            {
                float s=j==0?163:227;
                int side=j==0?1:-1;
                V foot=At(s,9.38f*side,-.45f);
                V tip=foot+up*4.62f;
                m.Rod(foot-up*3,tip,.263f,.19f,cedar);
                var seal=Motion("Postal marker",tip,Face(s)*Q.Euler(0,side*25,0),V.zero);
                var badge=new InkMesh();
                Envelope(badge,V.zero,j==1);
                seal.localScale=V.one*(j==0?1.88f:1.33f);
                Part("Post "+j,badge,seal);
                for(int i=0;i<6;i++)
                {
                    V p=At(s+i*2.16f,side*8.76f,.08f);
                    m.Rod(p-up*3,p+up*1.05f,.107f,.129f,white);
                    m.Oval(p+up*1.06f,V.one*.15f,0xDF454F);
                    m.Beam(p+up*.65f,At(s+(i+1)*2.16f,side*8.76f,.73f),.14f,.17f,0xF25756);
                }
            }
        }
    }
}
