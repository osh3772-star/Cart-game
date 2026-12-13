using UnityEngine;
using static UnityEngine.Mathf;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Millstream(InkMesh m)
        {
            // A shallow millrace above the stepping stones. Sample the outer and
            // inner banks separately on the climbing road to avoid a floating lip.
            V Pool(float s,float x)
            {
                float width=.32f+2.28f*SmoothStep(0,1,InverseLerp(308,317,s))*
                    (1-SmoothStep(0,1,InverseLerp(361,369,s)));
                return Soil(s,-11.93f+.597f*Sin(s*.23f)+x*width,-.124f);
            }
            var seed=new System.Random(417);
            float R(float a,float b)=>Lerp(a,b,(float)seed.NextDouble());
            for(int j=0;j<122;j++)
            {
                float s=308+j*.5f;
                m.finish=215;
                for(int k=-3;k<3;k++)
                {
                    V a=Pool(s,k/3f),b=Pool(s,(k+1)/3f);
                    m.Face(a,Pool(s+.5f,k/3f),Pool(s+.5f,(k+1)/3f),b,
                        k==-3 || k==2?0x70DFD5:k%2==0?0x21BFC4:0x2ABFCE);
                }
                m.finish=255;
                if(j%2!=0) continue;
                foreach(int side in new[]{-1,1})
                {
                    V bank=Pool(s,side);
                    V end=Pool(s+1,side);
                    m.Beam(bank-up*.183f,end-up*.183f,.51f,.65f,0x839A5B);
                    var p=bank+Right(s)*side*.27f;
                    m.Oval(p,new V(R(.53f,.86f),R(.26f,.63f),R(.61f,.92f)),j%3==0?0xA1A889:0x7FA581,8,4);
                    if(j%6==0 && side==-1 || j%10==2 && side==1)
                    {
                        for(int i=0;i<9;i++)
                        {
                            V ray=Around(2.39f*i+.21f*j);
                            V root=p+Right(s)*side*.39f+ray*R(.08f,.42f);
                            V tip=root+up*R(.61f,1.33f)+ray*.21f;
                            m.Rod(root-up*.16f,tip,.043f,.021f,0x54963D,6);
                            if(i<4) m.Rod(tip-up*.28f,tip+up*.11f,.096f,.069f,0xA95228,7);
                            else m.Oval(tip,new V(.143f,.23f,.124f),i%3==0?0xFDAD3C:0xAA92E8,7,4);
                        }
                    }
                    if(j%22==4) Lotus(m,Pool(s,side*.61f)+up*.078f,.611f,side==1);
                }
            }

            // Bamboo sluice over the upstream paddle. Each joint has a dark rim,
            // a highlight and an open mouth. Spray falls inside the channel.
            V mouth=Pool(355.1f,0)+up*6.78f;
            V source=mouth+Face(355)*new V(-3.69f,.94f,8.47f);
            var direction=(mouth-source).normalized;
            m.Rod(source,mouth,.382f,.366f,0x88A733,12);
            m.Rod(mouth,mouth+direction*.041f,.366f,.344f,0xFFE29A,12);
            m.Rod(mouth,mouth+direction*.059f,.252f,.241f,0x5F4E2E,12);
            for(int i=0;i<7;i++)
            {
                V p=V.Lerp(source,mouth,i/7f);
                m.Rod(p,p+direction*.119f,.419f,.417f,0x517725,12);
                m.Rod(p+direction*.1f,p+direction*.149f,.393f,.382f,0xD6D44B,12);
                if(i%4==0)
                {
                    var support=p-up*.34f;
                    m.Rod(support-up*8,support,.247f,.205f,cedar);
                    m.Rod(support-up*2.09f,support+direction*1.92f,.121f,.119f,cedar);
                    m.Beam(support-Right(355)*.84f,support+Right(355)*.84f,.37f,.29f,0xBF7D38);
                }
            }
            V Pour(float u)=>mouth+direction*(u*2.31f+.044f)-up*(u*u*5.81f);
            m.finish=83;
            for(int i=0;i<12;i++)
            {
                float u=i/12f;
                m.Rod(Pour(u),Pour(u+1/12f),.189f+.15f*u,.202f+.15f*u,0x77E0EF,9);
            }
            m.finish=255;

            // A flower walk leads into the tiled courtyard.
            for(int j=0;j<12;j++)
            {
                float s=427+j*3.31f;
                var plant=Soil(s,-9.76f,.21f);
                if(!Open(plant,1.03f)) continue;
                m.finish=209;
                m.Oval(plant,new V(1.65f,1.1f,1.66f),j%3==0?0x3C9747:0x6CA345,11,6);
                m.finish=255;
                for(int k=0;k<4;k++)
                {
                    V bloom=plant+Around(k*1.65f+j)*.78f+up*R(.71f,1.21f);
                    int c=(k+j)%3==1?0x67BBDD:(k+j)%3==0?0xA27BD6:0xEB8EB6;
                    m.Oval(bloom,new V(.566f,.49f,.55f),c,10,5);
                    for(int i=0;i<11;i++)
                    {
                        float a=i*2.393f;
                        V v=(Around(a)+up*(i*.16f-.47f)).normalized;
                        m.Oval(bloom+v*.452f,V.one*.138f,i%3==0?0xF1C5E9:c,6,4);
                    }
                }
            }
        }
    }
}
