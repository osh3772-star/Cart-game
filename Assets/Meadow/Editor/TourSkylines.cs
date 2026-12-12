using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Specialties()
        {
            if(n==1)
            {
                for(int i=0;i<7;i++)
                {
                    float s=52+72*i;
                    var kite=Motion("Kite",At(s,i%2==0?13:-13,16+3*(i%3)),Face(s),new V(3.2f,1.32f,0));
                    var fabric=new InkMesh();
                    int c=new[]{0xFC6547,0xECB528,0x169FE3,0xDB4376}[i%4];
                    V low=-up*2.61f;
                    V far=V.forward*.74f;
                    foreach(int j in new[]{-1,1})
                    {
                        V span=V.right*j*1.74f+far;
                        fabric.Triangle(V.zero,span,up*1.65f,j==1?white:c);
                        fabric.Triangle(V.zero,span,low,j==1?c:gold);
                    }
                    V prior=low;
                    for(int k=1;k<=13;k++)
                    {
                        V p=low+new V(Sin(.59f*k)*.79f,-k*.41f,k*.39f);
                        fabric.Beam(prior,p,.065f,.065f,c);
                        if(k%3==1) fabric.Triangle(p,p+V.right*.56f,p-up*.36f,c);
                        prior=p;
                    }
                    Part("Silk "+i,fabric,kite);
                }
            }
            if(n==9)
            {
                for(int i=0;i<4;i++)
                {
                    float s=89+i*120;
                    var flock=Motion("Starlings",At(s,0,16),Face(s),new V(39,1.5f,0));
                    var birds=new InkMesh();
                    for(int j=-5;j<=5;j++)
                    {
                        V p=new V(-Abs(j)*2.4f,Sin(j*2.1f)*1.4f,j*2.4f);
                        birds.Oval(p,new V(.69f,.22f,.24f),0x503145);
                        birds.Rod(p,p+V.right*1.14f,.14f,.065f,0x523543,6);
                        foreach(int side in new[]{-1,1})
                        {
                            V elbow=p+new V(0,1+.47f*Sin(j*1.46f),side*.9f);
                            V tip=p+new V(-.71f,.39f+Sin(j*1.46f),side*2);
                            birds.Triangle(p-V.right*.41f,p+V.right*.35f,elbow,ink);
                            birds.Triangle(p-V.right*.41f,elbow,tip,0x583C42);
                        }
                    }
                    Part("Flight "+i,birds,flock);
                }
            }
            if(n==10)
            {
                // A hollow fig tree spans the last bend. Independent roots enclose the road
                // with hanging bioluminescent fruit growing along the inside of the arch.
                var wood=new InkMesh();
                for(int i=0;i<10;i++)
                {
                    float s=392+i*4.73f;
                    V Root(float a)=>At(s,10.93f*Cos(a),1.52f+7.37f*Sin(a));
                    for(int k=0;k<16;k++)
                    {
                        float a=PI*k/16;
                        V p=Root(a),q=Root(a+PI/16);
                        int tone=i%3==1?0x5B3431:i%3==2?0x80432A:0x653128;
                        wood.Rod(p,q,2.45f,2.61f,tone,10);
                        if(k==0 || k==15)
                        {
                            V basePt=k==0?p:q;
                            wood.Rod(basePt-up*6,basePt,3.2f,2.52f,tone,10);
                        }
                        if(k>=3 && k<=13)
                        {
                            V v=up*(.42f+.8f*Sin(a));
                            wood.Oval(p+v,new V(3.15f,2.17f,3.5f),i%2==0?0x216548:0x368141,9,4);
                        }
                        if(k<4 || k>12 || (k+i)%3!=0)continue;
                        V tip=p-up*(2.82f+.72f*Cos(i*4.22f+k));
                        wood.Rod(p,tip,.074f,.04f,0x42994C,6);
                        wood.finish=12;
                        wood.Oval(tip,new V(.25f,.48f,.26f),k%2==0?0x6FFFFB:0xFFD154);
                        wood.finish=255;
                    }
                    foreach(int j in new[]{-1,1})
                    for(int k=0;k<7;k++)
                    {
                        float h=.45f+2.6f*Abs(Sin(i*5+k*3.546f));
                        V p=At(s+k*.58f,j*(7.56f+.31f*Cos(k)),h);
                        wood.Rod(p-up*h,p,.14f,.092f,white,7);
                        wood.finish=12;
                        wood.Oval(p,new V(.62f,.31f,.54f),k%2==0?0x17D5FF:0x99E764);
                        wood.finish=255;
                    }
                }
                Part("Fig tunnel",wood);
            }
        }
    }
}
