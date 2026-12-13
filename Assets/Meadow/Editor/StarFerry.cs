using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // A drifting mail boat in the cloud bank. Its figurehead points into
        // the left-hand turn, away from the optional air rings on the home run.
        void StarFerry(InkMesh sky)
        {
            V p=At(286.5f,21.7f,7.04f);
            Q q=Q.LookRotation(V.ProjectOnPlane(p-At(252,0),up))*Q.Euler(0,19,4);
            var pivot=Motion("Star ferry",p,q,new V(.73f,.82f,0));
            var m=new InkMesh();
            const int indigo=0x343B89, lapis=0x5861B4, brass=0xF6A64C, cream=0xFFF0BB;
            V Hull(float a,float t)
            {
                float ca=Cos(a);
                float w=.29f+.71f*Sin(t*1.67f);
                return new V(9.24f*w*ca,3.21f*t-2.87f+2.06f*ca*ca*t,3.68f*w*Sin(a));
            }
            m.Oval(-up*2.49f,new V(3.12f,.791f,1.33f),indigo,18,7);
            for(int k=0;k<48;k++)
            {
                float a=PI*k/24,b=PI*(k+1)/24;
                for(int j=0;j<7;j++)
                {
                    float t=j/7f,u=(j+1)/7f;
                    int tint=j==1 || j==6?brass:(j==3?lapis:indigo);
                    m.Face(Hull(a,t),Hull(b,t),Hull(b,u),Hull(a,u),tint);
                }
                V x=Hull(a,1),y=Hull(b,1);
                m.Triangle(x,y,V.zero,0xCA6743);
                m.Rod(x,y,.17f,.172f,cream);
                m.Rod(x+up*.78f,y+up*.78f,.081f,.081f,brass,7);
                if(k%2==0) m.Rod(x,x+up*.83f,.08f,.085f,brass,6);
                if(k%3==0)
                {
                    var position=Hull(a,.674f);
                    m.Oval(position,new V(.431f,.463f,.416f),brass,12,7);
                    m.finish=18;
                    var light=position+new V(Cos(a),0,Sin(a))*.139f;
                    m.Oval(light,V.one*.359f,0xFFF3B6,12,6);
                    m.finish=255;
                }
            }
            foreach(int mast in new[]{-1,1})
            {
                var foot=V.right*(mast<0?-2.81f:3.23f);
                float h=mast<0?12.26f:9.77f;
                float w=mast<0?3.61f:2.36f;
                V top=foot+up*h;
                m.Rod(foot,top,.203f,.137f,brass,10);
                m.Oval(top,V.one*.362f,cream,12,6);
                V Start(float k)=>top-up*(1.72f+.96f*k);
                m.Triangle(Start(0),Start(1),Start(1)+V.right*2.82f,mast<0?0xF36081:0x51CED8);
                V Canvas(float u,float v)=>foot+new V((u*2-1)*w*(1-.26f*v)-1.46f*v,
                    1.87f+v*(h-4.72f)+.65f*Sin(u*PI),-1.14f-1.68f*Sin(v*PI)*Sin(u*PI));
                for(int i=0;i<12;i++)
                {
                    float a=i/12f,b=(i+1)/12f;
                    for(int j=0;j<10;j++)
                    {
                        float t=j*.1f;
                        int hue=j==0 || j==9?brass:i==0 || i==11?0xCF547A:
                            mast<0?(i%3==0?0xFFBCA7:0xFFD9BE):(i%3==0?0x74D7E1:0x9DECE9);
                        m.Face(Canvas(a,t),Canvas(b,t),Canvas(b,t+.1f),Canvas(a,t+.1f),hue);
                    }
                    m.Rod(Canvas(a,0),Canvas(b,0),.124f,.131f,cream,7);
                    m.Rod(Canvas(a,1),Canvas(b,1),.119f,.125f,brass,7);
                }
                V emblem=Canvas(.5f,.49f)+V.back*.171f;
                var r=mast<0?1.939f:1.17f;
                m.Rod(emblem,emblem+V.back*.15f,r,r*.94f,mast<0?0xAF3C72:indigo,24);
                JewelStar(m,emblem+V.back*.25f,r*.946f);
                Festoon(m,top-up*.61f,new V(8.76f*mast,2.68f,.163f),.83f,9,false,0xF06B92,0x4FE6E7);
            }
            V bow=new V(-9.23f,2.29f,0);
            m.Rod(bow,bow+new V(-2.37f,2.24f,0),.244f,.147f,brass);
            JewelStar(m,bow+new V(-2.5f,2.26f,-.16f),1.29f);
            Part("Cloud mail",m,pivot);
            // Threads of stardust and small trailing stars, behind the stern.
            for(int tail=0;tail<3;tail++)
            {
                V Wake(float a)=>p+q*new V(6.73f+20*a,(tail-1)*1.15f+Sin(a*6.81f+tail*.8f)-2.7f*a,2.46f*a);
                sky.finish=12;
                int color=tail==0?0x66E7FA:tail==1?0xFF98C6:0xFFCF5A;
                for(int j=0;j<32;j++)
                {
                    V a=Wake(j/32f),b=Wake((j+1)/32f);
                    sky.Rod(a,b,.097f-.002f*j,.095f-.002f*j,color,6);
                    if(j%5==1) { sky.Oval(a,V.one*.22f,color,8,5); Glow(a,1.62f,color,116); }
                }
                sky.finish=255;
            }
        }
    }
}
