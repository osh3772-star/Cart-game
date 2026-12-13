using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // A painted pair of wings, visible a second before the lip even on
        // a convex hill. On a split it only marks the line that actually flies.
        void WingMarks()
        {
            var route=TravelProfile.For(n);
            if(!route.Flight) return;
            var art=new InkMesh();
            float width=route.Centre==0?1.27f:.8f;
            for(int i=0;i<3;i++)
            {
                float s=route.Lip-22.8f+5.46f*i;
                // Let the staggered wing feathers follow the camber individually.
                foreach(int side in new[]{-1,1})
                {
                    V P(float x,float z,float y)=>At(s+z,route.Centre+width*x*side,y);
                    for(int pass=0;pass<2;pass++)
                    {
                        float d=pass==0?.121f:0;
                        float y=.027f+pass*.009f;
                        int main=pass==0?0x164664:0xFFF6CE;
                        for(int j=0;j<3;j++)
                        {
                            float z=.47f-j*.5f;
                            float reach=2.31f-j*.36f;
                            art.Face(P(.637f,z-.28f-d,y),P(.82f,z+d,y),
                                P(reach+d,z+.36f+d,y),P(reach-.28f,z-.069f-d,y),main);
                        }
                        art.Triangle(P(.036f,1.28f+d,y),P(.83f+d,-.42f-d,y),
                            P(.036f,-.13f-d,y),pass==0?main:0xFFC64F);
                    }
                }
            }
            Layer("Wing marks",art.Bake("Glider wing marks"),enamel,null,false);
        }

        // All the paint is sampled on the same banked profile as the wheels. It
        // gets a soft start, sparse edge and hand-cut leaves instead of a hard bar.
        void AutumnDrifts(InkMesh m)
        {
            int[] colours={0xEEAE43,0xE87631,0xE59229,0xE2582B,0xFFBD59,0xAF4533};
            var random=new System.Random(5302);
            float R(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
            for(int i=0;i<2;i++)
            {
                int side=i*2-1;
                float a=i==0?304:384,b=i==0?343:418;
                float x=side*3.85f;
                V Band(float s,float shift)
                {
                    float fade=SmoothStep(0,1,Clamp01(Min(s-a,b-s)*.22f));
                    float spread=fade*(1.13f+.083f*Sin(s*4.9f)+.036f*Cos(s*2.55f));
                    return At(s,x+shift*spread,.044f+.011f*(1-Abs(shift)));
                }
                for(float s=a;s<b;s+=.5f)
                {
                    float e=s+.5f;
                    m.finish=210;
                    for(int k=-2;k<2;k++)
                    {
                        float t=k<0?k==-2?-1:-.888f:k==0?0:.888f;
                        float u=k<0?k==-2?-.888f:0:k==0?.888f:1;
                        m.Face(Band(s,t),Band(e,t),Band(e,u),Band(s,u),k==-2 || k==1?0xBF7948:0xA96441);
                    }
                    m.finish=255;
                }
                void Maple(float s,float lateral,float size,float yaw,int hue,bool detailed)
                {
                    float h=detailed?.099f:R(.065f,.084f);
                    V Local(float dx,float dz,float height=0)
                        =>At(s+(dz*Cos(yaw)-dx*Sin(yaw))*size,lateral+(dx*Cos(yaw)+dz*Sin(yaw))*size,h+height);
                    V origin=Local(0,-.24f,.013f);
                    V Edge(int j)
                    {
                        int k=Abs(j);
                        float angle=j*.412f;
                        float r=k==0?1.12f:k==2?.94f:k==4?.78f:k==6?.51f:k%2==1?.48f:.38f;
                        return Local(Sin(angle)*r,Cos(angle)*r-.13f);
                    }
                    for(int k=-6;k<6;k++) m.Triangle(origin,Edge(k),Edge(k+1),hue);
                    m.Triangle(origin,Edge(6),Edge(-6),hue);
                    if(!detailed) return;
                    m.Beam(Local(.046f,-.83f,.016f),Local(0,.61f,.021f),.027f,.01f,0xDE8743);
                    for(int j=-1;j<=1;j+=2)
                    {
                        m.Beam(Local(0,-.179f,.019f),Local(.49f*j,.324f,.021f),.021f,.011f,0xE8A24C);
                        m.Beam(Local(0,-.24f,.017f),Local(.51f*j,-.12f,.019f),.018f,.012f,0xEDA54C);
                    }
                }
                for(int j=0;j<468;j++)
                {
                    float s=R(a-1.74f,b+1.74f);
                    float offset=R(.713f,1.38f)*(j%2==0?1:-1);
                    if(j%5==0) offset*=.74f;
                    Maple(s,x+offset,R(.079f,.24f),R(0,6.28f),colours[random.Next(colours.Length)],false);
                }
                for(float s=a+3.52f;s<b-1.49f;s+=4.46f)
                    Maple(s,x,.703f,Sin(s)*.19f,0xFFDC80,true);
            }
        }

        void Springboard()
        {
            var profile=JumpProfile.For(n);
            float end=profile.Lip;
            int enamelEdge=n switch {1=>0xE74E65,3=>0xBC392C,5=>0x4164A7,7=>0xC34187,_=>0x069796};
            int trim=n switch {1=>0xBE304D,3=>0x94393A,5=>0x153F6C,7=>0x71286E,_=>0x087D87};
            int cream=n==5?0x78FFF2:n==7?0xFFF3DE:0xFFF1AD;
            // The planking follows the actual curved ramp, with a small bevel on
            // every plank. Keep the collision shell continuous over the joints.
            var art=new InkMesh();
            var deck=new InkMesh();
            // Template x coordinates on the original river ramp. Translate in
            // track space so even the outside rails follow the bank and curve.
            V P(float s,float x,float dh=0)
            {
                x+=profile.Centre-3.175f;
                return At(s,x,.029f+profile.Height(s,x)+dh);
            }
            int[] timber={0xC07740,0xDD9451,0xD08B4B,0xC98243,0xDF9C5B};
            if(n==1) timber=new[]{0xD59061,0xECA777,0xD6956F,0xE9A976,0xF1B086};
            if(n==3) timber=new[]{0x8D432B,0xA3512E,0xB16137,0x9D502B,0xB9693E};
            if(n==5) timber=new[]{0x3D4160,0x474661,0x605675,0x4D4A63,0x635B77};
            if(n==7) timber=new[]{0x732F59,0x9D4677,0xAB517B,0x783260,0x964471};
            float[] xs={.9f,1.3f,1.7f,2.88f,3.38f,4.65f,5.05f,5.45f};
            for(int i=0;i<16;i++)
            {
                float s=end-10+i*.625f,e=s+.625f;
                for(int j=1;j<xs.Length;j++)
                {
                    float a=xs[j-1],b=xs[j];
                    deck.Face(P(s,a),P(e,a),P(e,b),P(s,b),0x744535);
                    if(j<=2 || j>=6) continue;
                    art.finish=(byte)(n==5 || n==7?255:211);
                    int stain=timber[i%5];
                    art.Face(P(s+.013f,a),P(s+.043f,a,.025f),P(s+.043f,b,.025f),P(s+.013f,b),0xF4BB78);
                    art.Face(P(s+.043f,a,.025f),P(e-.049f,a,.025f),P(e-.049f,b,.025f),P(s+.043f,b,.025f),stain);
                    art.Face(P(e-.049f,a,.025f),P(e-.012f,a),P(e-.012f,b),P(e-.049f,b,.025f),0x8C4E2C);
                    art.finish=255;
                }
                foreach(int side in new[]{-1,1})
                {
                    float x=side<0?1.7f:4.65f;
                    void Rail(float l,float r,float h,int c)
                    {
                        float a=x+l*side,b=x+r*side;
                        art.Face(P(s,a,h),P(e,a,h),P(e,b,h),P(s,b,h),c);
                    }
                    Rail(-.053f,.054f,.046f,0x75422D);
                    Rail(.054f,.151f,.045f,0xFFE5A1);
                    Rail(.151f,.683f,.043f,i%4<2?enamelEdge:0xFFF2C5);
                    Rail(.683f,.77f,.028f,0xF2AB44);
                    Rail(.77f,.805f,.012f,0x784630);
                    V peg=P(s+.277f,x-.161f*side,.047f);
                    art.Oval(peg,new V(.069f,.018f,.069f),0x784224,8,4);
                    art.Oval(peg+up*.015f,new V(.041f,.011f,.041f),0xFFE5AE,8,4);
                }
            }
            // Flank the launch line with a local motif, outside the arrowheads.
            for(int j=0;j<6;j++)
            foreach(int side in new[]{-1,1})
            {
                float s=end-9.05f+1.595f*j,x=3.175f+side*1.268f;
                V point=P(s,x,.06f);
                V f=t.Forward(s),r=Right(s);
                if(n==1)
                {
                    for(int petal=0;petal<5;petal++)
                    {
                        float a=petal*PI*.4f;
                        art.Oval(point+(f*Cos(a)+r*Sin(a))*.087f,new V(.075f,.014f,.075f),0xFFF8D8,6,3);
                    }
                    art.Oval(point+up*.016f,new V(.064f,.017f,.064f),0xECA028,7,4);
                }
                if(n==3)
                {
                    art.Beam(P(s-.67f,x,.059f),P(s+.68f,x,.059f),.113f,.079f,0x70382A);
                    art.Rod(point-r*.093f,point+r*.093f,.063f,.063f,0xFFD06C,8);
                }
                if(n==5)
                {
                    art.Beam(P(s-.78f,x,.065f),P(s+.78f,x,.065f),.134f,.065f,0x92B3DD);
                    art.Beam(P(s-.78f,x,.106f),P(s+.78f,x,.106f),.068f,.019f,0xDCF6FF);
                    art.finish=11;
                    art.Oval(point+up*.07f,new V(.10f,.035f,.1f),cream,8,4);
                    art.finish=255;
                }
                if(n==7)
                {
                    art.finish=11;
                    art.Oval(point,new V(.116f,.041f,.116f),j%2==0?0xFFE684:0xFF89BC,8,4);
                    art.finish=255;
                }
            }
            for(int j=0;j<3;j++)
            {
                float mid=end-7.22f+j*2.73f;
                void Chevron(float radius,float depth,float lift,int hue)
                {
                    foreach(int side in new[]{-1,1})
                    for(int k=0;k<5;k++)
                    {
                        V Q(int u,float shift)=>P(mid+.7f-u*.167f+shift,3.175f+u*side*radius/5,lift);
                        art.Face(Q(k,-depth),Q(k,depth),Q(k+1,depth),Q(k+1,-depth),hue);
                    }
                }
                Chevron(1.105f,.452f,.055f,0x79412C);
                Chevron(1.049f,.38f,.073f,trim);
                art.finish=46;
                Chevron(.976f,.209f,.089f,cream);
                art.finish=255;
            }
            for(int j=1;j<xs.Length;j++)
            {
                float a=xs[j-1],b=xs[j];
                deck.Face(P(end,a),P(end,b),P(end,b,-profile.Height(end,b+profile.Centre-3.175f)),P(end,a,-profile.Height(end,a+profile.Centre-3.175f)),0x7B4539);
                if(j>2 && j<6) art.Beam(P(end,a),P(end,b),.088f,.071f,0xFEB955);
            }
            var surface=Part("Jump ramp",deck);
            surface.gameObject.AddComponent<MeshCollider>().sharedMesh=surface.GetComponent<MeshFilter>().sharedMesh;
            Layer("Ramp inlay",art.Bake("Springboard inlay"),enamel,null,false);
        }
    }
}
