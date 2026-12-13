using UnityEngine;
using KartUnity.Courses;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // The physical deck and the small painted details are separate. One mesh
        // collider follows the deck, so wood joints and inlaid glass never snag.
        void SidePath()
        {
            var path=SideRoute.For(n);
            if(!path.Enabled) return;
            (int dark,int bed,int rim,int glaze)=n switch
            {
                1=>(0x5A864A,0x95BF55,0xFFF4BB,0xF9924E),
                2=>(0x184870,0x246889,0xACECD6,0xFF96BA),
                3=>(0x6B3931,0xAB6342,0xFFD088,0xE75531),
                4=>(0x366B72,0x58979E,0xF9F5CB,0x4FF9EA),
                5=>(0x353452,0x534769,0xEEB277,0x58EFF5),
                6=>(0xB55268,0xDE7E8B,0xFFF3C5,0xFFC955),
                7=>(0x672F51,0xA14562,0xFFCB75,0xFF7053),
                8=>(0x4A3475,0x7250AE,0xC7EEFF,0xFFCD55),
                9=>(0x7D4336,0xC3784E,0xFFF4B5,0xF09541),
                10=>(0x24394B,0x365B5B,0xA9E6AE,0xBCFF68),
                _=>(0x126878,0x2C9C9C,0xBDF9E3,0xFFB697)
            };
            var deck=new InkMesh();
            var paint=new InkMesh();
            float w=path.Half;
            V P(float s,float across,float extra=0)
            {
                float x=path.X(s)+across;
                return At(s,x,.029f+path.Height(s,x)+extra);
            }
            void Band(InkMesh dst,float a,float b,float u,float v,float h,int colour)
            {
                if(u>v) (u,v)=(v,u);
                dst.Face(P(a,u,h),P(b,u,h),P(b,v,h),P(a,v,h),colour);
            }
            void Petals(float s,float u,float size,int colour)
            {
                for(int j=0;j<6;j++)
                {
                    float angle=j*PI/3;
                    paint.Oval(P(s+Cos(angle)*size,u+Sin(angle)*size,.06f),
                        new V(.65f,.14f,.65f)*size,colour,6,3);
                }
                paint.Oval(P(s,u,.085f),new V(.76f,.25f,.76f)*size,0xFFD35F,7,4);
            }
            bool boards=n==3 || n==5 || n==7 || n==9 || n==10;
            for(int i=0;i<path.Distance*2;i++)
            {
                float s=path.Start+i*.5f,e=s+.5f;
                const int strips=16;
                deck.finish=(byte)(boards?213:n==2 || n==4 || n==11?215:210);
                int tone=boards && i%3==0?dark:bed;
                for(int j=0;j<strips;j++)
                {
                    float u=Lerp(-w,w,j/(float)strips),v=Lerp(-w,w,(j+1f)/strips);
                    Band(deck,s,e,u,v,0,tone);
                    if(boards) Band(paint,s+.014f,s+.05f,u,v,.013f,dark);
                }
                // A soft curb at the diverge becomes a full separator only
                // after there is enough room for a kart on either side.
                for(int side=-1;side<=1;side+=2)
                {
                    float shoulder=side*(w-.14f);
                    Band(paint,s,e,side*w,shoulder,.017f,dark);
                    Band(paint,s,e,shoulder,side*(w-.235f),.026f,rim);
                    float bar=side*(w-.38f);
                    if(n==5 || n==9)
                    {
                        paint.Beam(P(s,bar,.043f),P(e,bar,.043f),.113f,.078f,n==5?0xB5B5D1:0xFFE7A7);
                        if(i%3==0) paint.Oval(P(s,bar,.094f),new V(.067f,.033f,.067f),dark,6,3);
                    }
                    float edge=side*(w-.116f);
                    float m=path.Margin(s+.25f);
                    if(m>0)
                    {
                        int stripe=(i/3)%2==0?glaze:rim;
                        paint.Beam(P(s+.012f,edge,.069f*m),P(e-.012f,edge,.069f*m),.216f,.135f*m,stripe);
                        if(i%7==2 && m>.8f)
                        {
                            V post=P(s+.25f,edge,.11f);
                            paint.Rod(post,post+up*.245f,.1f,.068f,dark);
                            paint.finish=11;
                            paint.Oval(post+up*.26f,new V(.113f,.144f,.113f),glaze);
                            paint.finish=255;
                        }
                    }
                }
                if((n==1 || n==6) && i%4==2)
                    Petals(s,(i%8==2?-1:1)*1.09f,.145f,n==6?0xFFE8F6:rim);
                if(n==3 && i%5==0)
                {
                    float u=(i%10==0?-1:1)*1.14f;
                    for(int j=-2;j<=2;j++)
                        paint.Triangle(P(s,u-.16f,.036f),P(s+.26f+.12f*Cos(j),u+.16f*j,.04f),P(s,u+.16f,.036f),glaze);
                }
                if((n==4 || n==2) && i%4==1)
                {
                    // Faceted stepping stones with a contrasting wet edge.
                    int count=n==4?9:15;
                    for(int j=0;j<count;j++)
                    {
                        V Rim(int k,float f)
                        {
                            float a=2*PI*k/count;
                            return P(s+.8f*Cos(a)*f,Sin(a)*1.22f*f,.033f);
                        }
                        if(n==2 && j==2) continue;
                        paint.Face(Rim(j,.85f),Rim(j,1),Rim(j+1,1),Rim(j+1,.85f),rim);
                        paint.Triangle(P(s,0,.027f),Rim(j,.85f),Rim(j+1,.85f),n==2?0x50B48F:i%8==1?0xA2AAA1:0xBDC5AF);
                    }
                    if(n==2 && i%12==1) Petals(s,.76f,.174f,0xFFADCF);
                }
                if((n==8 || n==11 || n==10) && i%4==1)
                {
                    paint.finish=11;
                    float u=Sin(i*.42f)*.65f;
                    for(int j=0;j<4;j++)
                    {
                        V Ray(int k,float size)=>P(s+Cos(k*PI/4)*size,u+Sin(k*PI/4)*size,.045f);
                        paint.Face(P(s,u,.045f),Ray(j*2-1,.079f),Ray(j*2,.285f),Ray(j*2+1,.079f),rim);
                    }
                    paint.finish=255;
                }
            }
            // Three inlaid brasses on the racing line and a pair of trailhead
            // arrows. All markings are conformal, including the raised corners.
            for(int idx=0;idx<3;idx++)
            {
                float s=path.Gate(idx);
                for(int j=0;j<24;j++)
                {
                    V Arc(int k,float r,float h)=>P(s+Cos(k*PI/12)*r,Sin(k*PI/12)*r,h);
                    void Ring(float a,float b,float h,int rgb)
                    {
                        paint.Face(Arc(j,a,h),Arc(j,b,h),Arc(j+1,b,h),Arc(j+1,a,h),rgb);
                    }
                    Ring(.52f,.976f,.079f,dark);
                    Ring(.61f,.884f,.095f,rim);
                    paint.finish=11;
                    Ring(.67f,.794f,.113f,glaze);
                    paint.finish=255;
                    paint.Triangle(P(s,0,.077f),Arc(j,.53f,.079f),Arc(j+1,.53f,.079f),dark);
                }
                for(int j=0;j<5;j++)
                {
                    V Ray(int k,float radius)=>P(s+Cos(k*PI/5)*radius,Sin(k*PI/5)*radius,.101f);
                    paint.Face(P(s,0,.101f),Ray(2*j-1,.194f),Ray(2*j,.484f),Ray(2*j+1,.194f),0xFFDD74);
                }
            }
            for(int j=0;j<2;j++)
            {
                float s=path.Start+1.47f+j*1.57f;
                for(int dir=-1;dir<=1;dir+=2)
                {
                    paint.Face(P(s-.24f,0,.063f),P(s+.26f,0,.063f),P(s-.42f,dir*1.05f,.063f),
                        P(s-.91f,dir*1.05f,.063f),rim);
                }
            }
            var top=Part("Shortcut deck",deck);
            top.gameObject.AddComponent<MeshCollider>().sharedMesh=top.GetComponent<MeshFilter>().sharedMesh;
            Layer("Trail inlay",paint.Bake("Trail inlay"),enamel,null,false);
        }
    }
}
