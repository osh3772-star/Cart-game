using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    // The same stations drive both light pools and the mineral growth in the tour.
    static class MineralSeam
    {
        internal static readonly int[] Lifts={36,61,369,476};
        internal static readonly int[] Sites={-19,-31,43,-59,78,-90,103,-117,129,-141,
            154,-169,184,-197,-211,224,-232,251,-270,288,
            -307,324,346,364,-378,-395,412,-434,451,-470,
            -487,504};
        internal static bool Amethyst(int station)=>Abs(station)%5<2;
    }

    partial class Landscape
    {
        const int slate=0x767C84, seam=0x6B4A3A, shade=0x47494F;
        readonly List<V> lamps=new List<V>();

        void Caverns()
        {
            var floor=new InkMesh();
            var canopy=new InkMesh{finish=31};
            for(int i=0;i<48;i++)
            {
                V a=Rad(PI*i/24), b=Rad(PI*(i+1)/24);
                floor.Triangle(up*-5.35f,b*170-up*5.35f,a*170-up*5.35f,0xA58C7B);
                canopy.Triangle(up*23,a*160+up*13,b*160+up*13,0x30486E);
                canopy.Face(a*160-up*6,b*160-up*6,b*160+up*13,a*160+up*13,shade);
            }
            Layer("Ground",floor,true,false);
            Layer("Vault",canopy,false,false);
            var walls=new InkMesh{finish=31};
            var rails=new InkMesh();
            var furniture=new InkMesh();
            for(int side=-1;side<=1;side+=2)
            {
                Carve(walls,side);
                Parapet(rails,side);
            }
            // Back wall across the open turning chambers, outside the navigable floor.
            for(int i=0;i<72;i++)
            {
                V Rim(int j) => V.Scale(Rad(2*PI*j/72),new V(140,1,97));
                V a=Rim(i), b=Rim(i+1);
                walls.Face(a-up*6,b-up*6,b+up*22,a+up*22,0x555666);
                walls.Face(b-up*6,a-up*6,a+up*22,b+up*22,0x555666);
            }
            Layer("Slate",walls,false,false);
            Layer("Embankment",rails);
            // One light pool at each of the two steps. Furniture faces into the bend.
            foreach(int s in new[]{7,35,65,90,115,144,201,223,244,269,294,316,342,364,424,450,475,502})
            {
                int side=s<160 || s>400?1:-1;
                if(Gap(s,side,1)) continue;
                V p=At(s,side*9.15f);
                if(Distance(p)<8.6f) continue;
                var rot=Quaternion.LookRotation(Right(s)*side);
                Lamp(furniture,p,rot,1);
                if(s==7)
                {
                    V desk=At(12.3f,10.9f);
                    Model(furniture,"Cabinet",desk,Quaternion.LookRotation(Right(12.3f)),1.31f);
                }
            }
            // Bounce from the lift lamps is baked like the lights in the alcoves.
            foreach(int s in MineralSeam.Lifts)
                foreach(int side in new[]{-1,1}) lamps.Add(At(s,side*6.33f,5.93f));
            House(furniture);
            Layer("Study",furniture);
            BakeLanterns();
        }

        void Lamp(InkMesh m,V p,Quaternion rot,float size)
        {
            Model(m,"Lantern",p,rot,size);
            lamps.Add(p+rot*new V(-.43f,2.06f,0)*size);
        }

        // Bake a continuous light field in local metres. The four channels store
        // lamp, wick, aquamarine and amethyst irradiance. Large faces and ledges
        // meet without a lighting seam when their nearest light changes.
        void BakeBounce(List<Vector4> crystals)
        {
            const int width=128,height=24,depth=96;
            V span=new V(256,36,192),origin=new V(-128,-10,-96);
            V pitch=new V(span.x/width,span.y/height,span.z/depth);
            var field=new Color32[width*height*depth];
            void Illuminate(V p,int channel)
            {
                V cell=p-origin;
                int x0=RoundToInt(cell.x/pitch.x),y0=RoundToInt(cell.y/pitch.y),z0=RoundToInt(cell.z/pitch.z);
                for(int z=Max(0,z0-8);z<Min(depth,z0+9);z++)
                for(int y=Max(0,y0-9);y<Min(height,y0+10);y++)
                for(int x=Max(0,x0-8);x<Min(width,x0+9);x++)
                {
                    int index=(z*height+y)*width+x;
                    V delta=V.Scale(new V(x+.5f,y+.5f,z+.5f),pitch)-cell;
                    float r=delta.magnitude;
                    float Pool(float near,float far)=>1-SmoothStep(0,1,InverseLerp(near,far,r));
                    var c=field[index];
                    if(channel==0)
                    {
                        c.r=(byte)Max(c.r,RoundToInt(255*Pool(.83f,12.21f)));
                        c.g=(byte)Max(c.g,RoundToInt(255*Pool(1.69f,4.72f)));
                    }
                    else
                    {
                        int power=RoundToInt(255*Pool(.97f,11.86f));
                        if(channel==1) c.b=(byte)Max(c.b,power);
                        else c.a=(byte)Max(c.a,power);
                    }
                    field[index]=c;
                }
            }
            foreach(var lamp in lamps) Illuminate(lamp,0);
            foreach(var site in crystals) Illuminate((V)site,site.w<.5f?1:2);
            var light=new Texture3D(width,height,depth,TextureFormat.RGBA32,false)
            {
                name="Cavern bounce",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            light.SetPixels32(field);
            light.Apply(false,false);
            ctx.AddObjectToAsset("Cavern bounce",light);
            route.cavernBounce=light;
            route.cavernOrigin=origin;
            route.cavernExtent=span;
            mat.SetTexture("_BounceField",light);
            mat.SetVector("_FieldOrigin",origin);
            mat.SetVector("_FieldExtent",span);
        }

        // Store the closest two sources of each type for specular detail on the road.
        void BakeLanterns()
        {
            var crystals=new List<Vector4>();
            foreach(int signed in MineralSeam.Sites)
            {
                var p=At(Abs(signed),Sign(signed)*9.64f,1.66f);
                crystals.Add(new Vector4(p.x,p.y,p.z,MineralSeam.Amethyst(signed)?1:0));
            }
            BakeBounce(crystals);
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh=filter.sharedMesh;
                V[] points=mesh.vertices, first=new V[points.Length], second=new V[points.Length];
                var crystal=new Vector4[points.Length];
                var nextCrystal=new Vector4[points.Length];
                for(int i=0;i<points.Length;i++)
                {
                    float a=float.MaxValue,b=float.MaxValue,c=float.MaxValue,e=float.MaxValue;
                    foreach(Vector4 site in crystals)
                    {
                        float d=((V)site-points[i]).sqrMagnitude;
                        if(d<c)
                        {
                            nextCrystal[i]=crystal[i]; e=c;
                            crystal[i]=site; c=d;
                        }
                        else if(d<e) { nextCrystal[i]=site; e=d; }
                    }
                    foreach(V lamp in lamps)
                    {
                        float d=(lamp-points[i]).sqrMagnitude;
                        if(d<a)
                        {
                            second[i]=first[i]; b=a;
                            first[i]=lamp; a=d;
                        }
                        else if(d<b) { second[i]=lamp; b=d; }
                    }
                }
                mesh.SetUVs(1,first);
                mesh.SetUVs(2,second);
                mesh.SetUVs(3,crystal);
                mesh.SetUVs(4,nextCrystal);
            }
        }

        void Parapet(InkMesh m,int side)
        {
            // Retaining walls step down to the foundation, except at the flyover.
            for(int i=0;i<N;i++)
            {
                float s=len*i/N, e=len*(i+1)/N;
                if(Gap((s+e)*.5f,side)) continue;
                bool over=Abs(s-394)<14;
                V a=At(s,side*7.45f), b=At(e,side*7.45f);
                V c=At(s,side*15), d=At(e,side*15);
                if(over)
                {
                    if(side==1) m.Beam(At(s,0,-.46f),At(e,0,-.46f),15,.4f,shade);
                    m.Beam(a,b,.34f,.41f,slate);
                    V trim=up*.12f+Right(s)*side*.23f;
                    m.Beam(a+trim,b+trim,.12f,.13f,0xB58256);
                    if(i%4==0)
                    {
                        m.finish=60;
                        m.Oval(a+trim-up*.19f,V.one*.105f,gold,8,4);
                        m.finish=255;
                    }
                }
                else
                {
                    m.Face(a,b,b-up*5.4f,a-up*5.4f,shade);
                    m.Face(b,a,a-up*5.4f,b-up*5.4f,shade);
                    m.finish=32;
                    if(side==1) m.Face(a,b,d,c,0xC4A57D);
                    else m.Face(b,a,c,d,0xC4A57D);
                    m.finish=255;
                }
                // Give the rear corner of a boosted kart room to swing on the two
                // tight exits. Stay inside the 7.45 m stone shoulder.
                float Rail(float at)=>6.42f+.61f*(1-SmoothStep(0,1,InverseLerp(17,29,Abs(at-341))));
                V p=At(s,side*Rail(s)),q=At(e,side*Rail(e));
                m.Beam(p,q,.48f,.5f,(i/5)%2==0?shade:slate);
                if(i%5==0)
                {
                    m.Rod(p,p+up*.61f,.135f,.118f,0x493B49);
                    m.finish=60;
                    m.Rod(p+up*.49f,p+up*.68f,.123f,.119f,0xFFC35C);
                    m.finish=255;
                }
                if(over)
                    m.Beam(p+up*.35f,q+up*.35f,.23f,.36f,0x603E3D);
                if(over || (s>104 && s<156) || (s>300 && s<375))
                    m.Beam(p+up*.69f,q+up*.69f,.16f,.18f,0xBF7448);
            }
        }

        void Carve(InkMesh m,int side)
        {
            int n=RoundToInt(len/4.6f);
            var ledge=new V[n,5];
            for(int i=0;i<n;i++)
            {
                float s=len*i/n;
                float x=R(12.4f,14.8f);
                V Point(float dx,float h) => At(s,side*(x+dx))+up*h;
                ledge[i,0]=Point(-.8f,-6);
                ledge[i,1]=Point(-.6f,R(.63f,2.14f));
                ledge[i,2]=Point(.3f,R(5.6f,9.1f));
                ledge[i,3]=Point(-1.9f,R(10.2f,13.4f));
                ledge[i,4]=Point(-6,25);
            }
            for(int i=0;i<n;i++)
            {
                float s=len*(i+.5f)/n;
                // Open the dwelling's courtyard on the inside of the large loop.
                if(side<0 && (s<132 || s>439)) continue;
                int k=(i+1)%n;
                if(Distance(ledge[i,1])<9.6f || Distance(ledge[k,1])<9.6f ||
                   Distance((ledge[i,1]+ledge[k,1])*.5f)<9.6f) continue;
                for(int j=0;j<4;j++)
                {
                    V a=ledge[i,j], b=ledge[k,j], c=ledge[k,j+1], d=ledge[i,j+1];
                    int rgb=j==3?0x42475A:j==0?0x625962:i%3==0?0x676F7E:slate;
                    m.Face(a,b,c,d,rgb);
                    m.Face(b,a,d,c,rgb);
                    // An inset broken seam with a short fork follows the face, not the road.
                    if(j!=1 || i%3==0 || i%4==1) continue;
                    V inset=-Right(s)*side*.088f;
                    V On(float u,float v) => a+(c-a)*v+(b-a)*(u-v)+inset;
                    V p=On(R(.76f,1),R(.63f,.79f)),q=On(R(.49f,.74f),R(.32f,.48f)),r=On(R(.38f,.75f),R(.12f,.29f));
                    m.Beam(p,q,.13f,.13f,seam);
                    m.Beam(q,r,.11f,.11f,seam);
                    m.Beam(r,On(R(.11f,.94f),.04f),.09f,.085f,seam);
                    if(i%2==0) m.Beam(q,On(.91f,R(.16f,.59f)),.08f,.08f,seam);
                }
                if(i%3==0) m.Oval(At(s,side*11.8f),new V(1.47f,1.04f,1.32f),0x615A63);
                // Low angular strata embedded in the foot of each panel.
                V inward=-Right(s)*side;
                V pocket=V.Lerp(ledge[i,1],ledge[k,1],.6f)+inward*.7f;
                pocket.y=route.Sample(s).y-.33f;
                if(Distance(pocket)<10.9f || i%5<2) continue;
                for(int j=0;j<4;j++)
                {
                    float size=R(.17f,.61f);
                    V p=pocket+Flat(route.Forward(s))*R(-1.6f,1.6f)+inward*R(0,.7f);
                    m.Oval(p,new V(size*1.6f,size*.78f,size),j%2==0?0x79717A:0x9A887B,7,4);
                }
            }
        }

        void House(InkMesh m)
        {
            V center=new V(-44,-.37f,3);
            Quaternion rot=Quaternion.Euler(0,88,0);
            V P(float x,float y,float z) => center+rot*new V(x,y,z);
            m.Rod(center-up*5.1f,center,30.4f,29.9f,0xE9CE9C,48);
            m.Oval(center,new V(12.2f,13.6f,14.8f),slate,23,12);
            m.Oval(center+up*2.8f,new V(12.7f,4.2f,15.1f),0x73676A,24,9);
            // Recessed portal with a segmented voussoir ring and an inner shadow.
            m.Box(P(0,2.1f,-12.13f),new V(8.6f,4.24f,1.56f),0x282638,rot);
            m.Oval(P(0,4.03f,-12.37f),new V(.69f,4.27f,4.27f),0x282638,32,16);
            for(int i=0;i<15;i++)
            {
                V Arch(float u) => P(4.5f*Cos(u*PI/15),4+4.5f*Sin(u*PI/15),-12.91f);
                m.Beam(Arch(i),Arch(i+1),1.63f,1.37f,i%3==1?0xA66B48:seam);
                V Trim(float u) => P(3.92f*Cos(u*PI/15),4+3.92f*Sin(u*PI/15),-13.83f);
                m.Beam(Trim(i),Trim(i+1),.26f,.27f,0xCD8954);
            }
            foreach(int sign in new[]{-1,1})
            {
                m.Box(P(4.48f*sign,2,-12.91f),new V(1.37f,4.1f,1.59f),seam,rot);
                m.Box(P(3.92f*sign,2,-13.83f),new V(.27f,4.1f,.26f),0xCD8954,rot);
                m.Box(P(4.5f*sign,.4f,-13.1f),new V(1.66f,.8f,1.71f),0x624445,rot);
            }
            for(int i=0;i<5;i++)
                m.Oval(P((i<2?-1:1)*(8+i%3*2),.13f,-12-i%2*2),new V(1.77f,1.36f,1.33f),i%2==0?slate:shade,10,6);
            for(int i=0;i<8;i++)
            {
                float a=i*.77f;
                V Shell(float u,float h) => center+new V(12.28f*Cos(u)*Cos(h),13.71f*Sin(h),14.94f*Sin(u)*Cos(h));
                V p=Shell(a,.48f), q=Shell(a-.026f,.63f), r=Shell(a+.132f,.68f);
                m.Beam(p,q,.17f,.13f,seam);
                m.Beam(q,r,.14f,.11f,seam);
            }
            Lamp(m,P(-5.86f,0,-15),rot,1.4f);
            Lamp(m,P(5.86f,0,-15),rot,1.4f);
            for(int j=0;j<4;j++) m.Oval(P(.27f*Sin(j*3),.04f,-15-j*1.65f),new V(.71f,.145f,1.85f),0xAF8568);
        }
    }
}
