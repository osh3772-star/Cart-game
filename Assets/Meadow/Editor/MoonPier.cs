using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void MoonPier(InkMesh m)
        {
            const int rail=0x8D4338,roof=0x234D63,light=0xFFBF4A;
            var site=Soil(357,-19.45f,.12f);
            // Octagonal viewing pavilion with a tiled double roof, timber braces,
            // translucent-looking paper panels and pendants on the upturned eaves.
            if(Open(site,8.74f))
            {
                V Edge(int i,float size,float y)=>site+Around(PI*.25f*i+.13f)*size+up*y;
                m.Rod(site-up*1.39f,site+up*.56f,6.1f,5.99f,0x686779,16);
                m.Rod(site+up*.54f,site+up*.85f,6.25f,6.25f,0xBB6E44,16);
                m.Rod(site+up*.85f,site+up*.93f,6.29f,6.34f,light,16);
                for(int j=0;j<8;j++)
                {
                    V a=Edge(j,4.91f,.91f),b=Edge(j+1,4.91f,.91f);
                    m.Rod(a,a+up*5.09f,.239f,.181f,rail,10);
                    m.Rod(a,a+up*.31f,.385f,.321f,0x464361,10);
                    foreach(float y in new[]{.96f,4.25f,4.53f}) m.Rod(a+up*y,a+up*(y+.144f),.243f,.245f,light,10);
                    foreach(float y in new[]{.35f,1.14f,4.24f,4.85f})
                        m.Beam(a+up*y,b+up*y,.193f,.164f,0xBB533B);
                    for(int k=1;k<8;k++)
                    {
                        V p=V.Lerp(a,b,k/8f);
                        m.Beam(p+up*.28f,p+up*1.12f,.089f,.098f,rail);
                    }
                    var c=Edge(j,3.26f,1.14f);
                    var d=Edge(j+1,3.26f,1.14f);
                    m.finish=35;
                    m.Face(c,d,d+up*3.94f,c+up*3.94f,j%2==0?0xE4A454:0xF8803B);
                    m.finish=255;
                    for(int k=0;k<=5;k++)
                    {
                        V p=V.Lerp(c,d,k*.2f);
                        m.Beam(p,p+up*4,.093f,.094f,roof);
                        m.Beam(c+up*k*.76f,d+up*k*.76f,.068f,.066f,roof);
                    }
                    V h=Edge(j,6.4f,5.95f);
                    Pendulum(m,h,1.42f,j%2==1?0xFF7051:light);
                }
                for(int tier=0;tier<2;tier++)
                {
                    float y=tier==0?5.41f:8.26f,w=tier==0?7.67f:4.61f;
                    V Tile(int s,int r)
                    {
                        float u=r/9f,arc=Pow(Abs(Cos(s*PI/8)),3);
                        return site+Around(s*PI/32+.13f)*w*(1-u*.94f)
                             +up*(y+3.76f*u*u+.64f*arc*(1-u)+u*.54f);
                    }
                    for(int j=0;j<64;j++)
                    {
                        for(int k=0;k<9;k++)
                        {
                            V a=Tile(j,k),b=Tile(j+1,k);
                            m.Face(a,b,Tile(j+1,k+1),Tile(j,k+1),k%2==0?roof:0x31657C);
                            if(k==0 || k%3==2) m.Beam(a,b,.084f,.095f,k==0?light:0x5989A8);
                            if(j%8==0) m.Rod(a,Tile(j,k+1),.129f,.11f,light);
                        }
                    }
                }
                m.Rod(site+up*12,site+up*13.73f,.43f,.044f,light);
                m.Oval(site+up*12.84f,V.one*.39f,0xFFB42A);
                Glow(site+up*12.84f,1.73f,light);
            }
            // Floating lotus lights drift across the actual pond instead of the road.
            for(int j=0;j<114;j++)
            {
                float a=j*2.4f,r=.37f+.53f*Abs(Sin(j*1.43f));
                V p=new V(-3+39*r*Cos(a),-.233f,19+32*r*Sin(a));
                if(!Open(p,1.14f)) continue;
                if(j%3==0) Lotus(m,p,.67f,true);
                m.Rod(p,p+up*.158f,.45f,.49f,0xB87A49,6);
                m.finish=17;
                m.Rod(p+up*.166f,p+up*.649f,.295f,.34f,j%2==0?0xFF7057:0xFFBF55,6);
                m.finish=255;
                Glow(p+up*.429f,1.47f,j%2==0?0xFF8565:0xFFB454,155);
            }
            // Guiding lamps. Their hanging ribbons catch the wind near the last turn.
            foreach(int s in new[]{17,32,112,237,252,266,281,295,312,328,376,404,426})
            {
                int sign=s<120 || s>=300?1:-1;
                V p=Soil(s,sign*10.61f,.51f);
                if(!Open(p,1.63f)) continue;
                V cap=p+up*(5.58f+.61f*Sin(s));
                V arm=Right(s)*-sign;
                m.Rod(p,cap+up*.37f,.154f,.147f,rail,9);
                m.Beam(cap-arm*.47f,cap+arm*1.69f,.14f,.217f,rail);
                m.Beam(cap-up*.71f,cap+arm*.74f,.121f,.123f,rail);
                m.Rod(cap+up*.27f,cap+up*.51f,.168f,.166f,light,10);
                Pendulum(m,cap+arm*1.28f,1.16f,s%2==0?0xFF7843:0xFFB94B);
                Pendulum(m,cap+arm*.421f-up*.148f,.781f,0xFBA148);
            }
            for(int i=0;i<12;i++)
            {
                int s=72+i*5;
                foreach(int side in new[]{-1,1})
                {
                    V eye=At(s,side*6.14f,.13f);
                    V foot=At(s+.72f,side*6.14f,.14f);
                    m.Beam(eye,foot,.206f,.099f,0x5E394B);
                    m.finish=27;
                    m.Beam(eye+up*.07f,foot+up*.07f,.174f,.058f,0xFFBD52);
                    m.finish=255;
                    Glow(eye+up*.12f,1.06f,0xFFBF5F,85);
                }
            }
        }

        void Pendulum(InkMesh m,V hook,float r,int colour)
        {
            V p=hook-up*(.867f*r);
            m.Rod(hook,p,.027f,.028f,0x4C353D,5);
            m.finish=24;
            m.Oval(p,new V(.417f,.498f,.417f)*r,colour,12,8);
            m.finish=255;
            for(int k=-2;k<=2;k++)
            {
                float y=k*.189f;
                float radius=Sqrt(1-y*y*4)*r*.423f;
                m.Rod(p+up*((y-.016f)*r),p+up*((y+.016f)*r),radius,radius,0xBF6039,12);
            }
            foreach(int sign in new[]{-1,1})
            {
                V cap=p+up*(sign*r*.48f);
                m.Rod(cap-up*.053f*r,cap+up*.053f*r,.213f*r,.214f*r,0x483A43,10);
            }
            m.Rod(p-up*.54f*r,p-up*.81f*r,.046f*r,.079f*r,0xDB5845,6);
            Glow(p,r*1.975f,colour,131);
        }
    }
}
