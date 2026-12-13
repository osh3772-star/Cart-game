using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    // The summer and autumn trees share a silhouette, bark and light model. Use
    // scalloped rings with continuous normals instead of stacks of cones/spheres.
    static class PaintedWood
    {
        static readonly V up=V.up;
        static V Rim(float a)=>new V(Cos(a),0,Sin(a));
        const byte Leaf=209,Bark=208;

        static int Mix(int a,int b,float f)
        {
            int Channel(int k)=>RoundToInt(Lerp((a>>k)&255,(b>>k)&255,f))<<k;
            return Channel(16)|Channel(8)|Channel(0);
        }

        static void Crown(InkMesh m,V p,V radii,float seed,int shade,int sun,int sides,int rings,int lobes)
        {
            byte before=m.finish;
            m.finish=Leaf;
            int low=m.Add(p-up*radii.y,shade),row=0;
            for(int i=1;i<rings;i++)
            {
                float u=i*PI/rings;
                float rise=-Cos(u);
                float belt=Pow(Sin(u),.83f);
                int prev=row;
                row=m.Count;
                for(int j=0;j<sides;j++)
                {
                    float a=j*2*PI/sides;
                    float fold=Cos(a*lobes+seed+.43f*Sin(u*4+seed));
                    float polyp=.043f*Cos(3*a+u*2.1f+seed)+.085f*fold+.024f*Sin(a*5+seed);
                    float body=belt*(1+polyp)*(1-rise*.068f);
                    float y=rise+(.095f*Sin(a*3+seed)+.053f*fold)*belt;
                    V v=p+V.Scale(radii,Rim(a)*body+up*y);
                    float value=SmoothStep(0,1,.53f+.64f*rise+.085f*fold+.088f*Cos(a));
                    m.Add(v,Mix(shade,sun,value));
                }
                if(i==1) for(int j=0;j<sides;j++) m.Tri(low,row+j,row+(j+1)%sides);
                else m.Join(prev,row,sides);
            }
            int cap=m.Add(p+up*radii.y,sun);
            for(int j=0;j<sides;j++) m.Tri(cap,row+(j+1)%sides,row+j);
            m.finish=before;
        }

        // Painted leaf pairs and glints along the edge break up the canopy at kart height.
        static void Sprig(InkMesh m,V p,float a,float size,int tint)
        {
            var f=Rim(a);
            var r=V.Cross(f,up);
            V Axis(float u)=>p+(f*u+up*(.167f*Sin(PI*u)+.208f*u))*size;
            V left=Axis(.39f)+r*.286f*size;
            V end=Axis(.76f)+r*.221f*size;
            V tip=Axis(.94f);
            V mid=Axis(.49f)+up*.071f*size;
            int light=Mix(tint,0xFFF1AA,.19f);
            m.Triangle(p,mid,left,tint);
            m.Triangle(left,mid,end,tint);
            m.Triangle(mid,tip,end,tint);
            left-=r*.572f*size;
            end-=r*.442f*size;
            m.Triangle(p,left,mid,light);
            m.Triangle(left,end,mid,light);
            m.Triangle(mid,end,tip,light);
        }

        static void Trunk(InkMesh m,V p,float scale,float phase, int light,int shadow)
        {
            m.finish=Bark;
            V Point(float h)=>p+up*(h*scale)+Rim(phase)*(.17f*h*Sin(h*.89f)*scale);
            const int sides=15;
            int prev=0;
            for(int i=0;i<7;i++)
            {
                float h=i==0?-.59f:i==1?.12f:i==2?.47f:i==3?1.56f:i==4?2.42f:i==5?3.2f:4.31f;
                int row=m.Count;
                V c=Point(h);
                for(int j=0;j<sides;j++)
                {
                    float a=j*(2*PI/sides)+i*.045f;
                    float foot=Max(0,1-h*1.25f)*(.32f+.21f*Cos(5*a));
                    float r=(.49f-.054f*h+foot+.025f*Sin(7*a+phase))*scale;
                    m.Add(c+Rim(a)*r,Mix(shadow,light,Clamp01(.51f+.22f*Sin(a*5+phase)+.24f*Cos(a))
                        *SmoothStep(.18f,1,h*.87f)));
                }
                if(i>0) m.Join(prev,row,sides);
                prev=row;
            }
            for(int j=0;j<5;j++)
            {
                V arm=Rim(phase+1.257f*j);
                float h=1.49f+.47f*Sin(j*4.39f+phase);
                var a=Point(h+.43f);
                var b=a+(arm*.86f+up*.92f)*scale;
                var d=p+(arm*2.09f+up*(4.21f+Cos(j*1.8f)*.31f))*scale;
                int color=Mix(shadow,light,j%2==0?.57f:.83f);
                m.Rod(a,b,.237f*scale,.165f*scale,color,7);
                m.Rod(b-up*.054f*scale,d,.18f*scale,.071f*scale,color,7);
                if(j%2==0) m.Rod(b,b+up*(1.27f*scale),.136f*scale,.068f*scale,light,6);
            }
        }

        public static void Tree(InkMesh m,V p,float size,float seed,int theme,bool near)
        {
            byte prior=m.finish;
            Trunk(m,p,size,seed,0xE0AB83,0x935644);
            int low=theme switch {1=>0x427C56,2=>0x508853,3=>0x964840,4=>0xAC6736,5=>0x346D57,_=>0x317C62};
            int lit=theme switch {1=>0xC1DA7B,2=>0xB5DD8A,3=>0xFF9653,4=>0xFFCF63,5=>0xA9D5A4,_=>0x85D5A2};
            int mid=Mix(low,lit,.55f);
            V centre=p+up*(4.82f*size);
            Crown(m,centre,new V(2.81f,1.86f,2.63f)*size,seed,low,mid,near?30:18,near?10:7,6);
            int clusters=near?9:6;
            for(int i=0;i<clusters;i++)
            {
                float a=seed+i*2*PI/clusters;
                float b=Sin(i*4.05f+seed);
                V knot=centre+(Rim(a)*(2.06f+.23f*b)+up*(.51f*b-.17f))*size;
                float r=size*(1.15f+.165f*Cos(seed+i*4.06f));
                int top=Mix(mid,lit,.44f+.23f*b);
                Crown(m,knot,new V(1.09f,1.05f,1.11f)*r,a,low,top,near?15:10,near?7:5,5);
                if(near)
                {
                    m.finish=Leaf;
                    var lip=knot+(Rim(a)*.893f+up*.135f)*r;
                    for(int k=-2;k<=2;k++)
                    {
                        V sprout=lip+Rim(a-PI*.5f)*k*.145f*r+up*(Sin(4*k+a)*.286f*r);
                        Sprig(m,sprout,a+k*.48f,r*(.24f+.088f*Sin(7*a+k)),k%3==0?top:mid);
                    }
                }
            }
            for(int j=0;j<3;j++)
            {
                float a=seed+.83f+2*PI*j/3;
                V top=centre+(Rim(a)*1.26f+up*(1.05f+.32f*Sin(a)))*size;
                Crown(m,top,new V(1.42f,1.39f,1.63f)*size,a+.57f,Mix(low,mid,.72f),lit,
                    near?18:11,near?8:5,4);
            }
            Crown(m,centre+up*size*1.81f,new V(1.83f,1.36f,1.87f)*size,seed,mid,lit,near?21:13,near?8:5,5);
            m.finish=prior;
        }

        public static void Hedge(InkMesh m,V p,float size,float seed,bool amber=false)
        {
            int shade=amber?0x855039:0x397D53,sun=amber?0xEDAD55:0xA6D971;
            var prior=m.finish;
            Crown(m,p+up*size*.44f,new V(1.11f,.93f,1.01f)*size,seed,shade,sun,16,7,5);
            for(int i=0;i<5;i++)
            {
                float a=seed+i*PI*.4f;
                var d=Rim(a);
                V b=p+(d*.84f+up*(.34f+.085f*Sin(a*3)))*size;
                Crown(m,b,new V(.62f,.66f,.65f)*size,a,shade,Mix(sun,shade,.18f),10,5,4);
                m.finish=Leaf;
                for(int j=0;j<4;j++)
                {
                    float dir=a+j*.31f-.48f;
                    Sprig(m,b+(Rim(dir)*.48f+up*.37f)*size,dir,.32f*size,j%2==0?sun:Mix(sun,shade,.5f));
                }
                if(Cos(i*43f+seed)>.44f)
                {
                    m.finish=255;
                    V c=b+(d*.46f+up*.498f)*size;
                    V side=V.Cross(up,d);
                    for(int j=0;j<5;j++)
                    {
                        float z=j*PI*.4f;
                        var pos=c+.116f*size*(side*Cos(z)+(up*.75f-d*.71f)*Sin(z));
                        m.Oval(pos,V.one*.109f*size,i%2==0?0xFFF4D8:0xFFA4B7,6,3);
                    }
                    m.Oval(c+(d+up)*.055f*size,V.one*.089f*size,0xFFD158,6,3);
                }
            }
            m.finish=prior;
        }
    }
}
