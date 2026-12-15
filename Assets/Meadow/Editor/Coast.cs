using System.IO;
using System.IO.Compression;
using UnityEngine;
using KartUnity.Courses;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        void CoastPath()
        {
            using var f=new BinaryReader(new MemoryStream(Load<TextAsset>("Assets/Meadow/CoastPath.bytes").bytes));
            if(f.ReadInt32()!=N) throw new InvalidDataException("Island station count");
            len=f.ReadSingle();
            var bank=new float[N];
            var fence=new int[N];
            nodes=new V[N];
            for(int i=0;i<N;i++)
            {
                nodes[i]=new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                bank[i]=f.ReadSingle();
                fence[i]=1;
            }
            route.SetLayout(nodes,len,bank,fence,System.Array.Empty<float>(),root.name);
        }

        // Interpolate from the orthogonal driving ribbon to the radial shoreline.
        // True horizontal sea level is y=0. The channel bottom follows the asphalt.
        void CoastTerrain()
        {
            var groundMesh=new InkMesh();
            var seaBed=new InkMesh();
            var jetty=new InkMesh();
            var plants=new InkMesh();
            Color32 C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            int Mix(int a,int b,float u)
            {
                var c=Color32.Lerp(C(a),C(b),u);
                return (c.r<<16)|(c.g<<8)|c.b;
            }
            float RiseAt(float s,float a,float b,float c,float d)
                =>SmoothStep(0,1,InverseLerp(a,b,s))-SmoothStep(0,1,InverseLerp(c,d,s));
            var widths=new[]{7.45f,8.2f,9.8f,12,14.3f,17,21,24,27,30,35,48};
            var grass=new[]{0xF1D27C,0xCADA51,0x98D54C,0x8ACF50,0x7DC94A,0x79CE5C,0xC5E674,0xFFE790,0xF7BF76,0xD8A366,0x65E2D4};
            var surf=new[]{0xF5D48D,0xF5D290,0xFFE694,0x94DFCD,0x49CDCA,0x31C1C4,0x39D4C9,0x76E3CE,0x49C6BE,0x32B9BA,0x189DB0};
            foreach(int side in new[]{-1,1})
            {
                V Ridge(float s,int j)
                {
                    float r=widths[j];
                    V mid=route.Sample(s), p=At(s,side*r), edge=At(s,side*7.45f);
                    V radial=Flat(mid).normalized;
                    float open=Max(RiseAt(s,108,142,204,242),RiseAt(s,381,410,512,545));
                    float swash=Sin(s*.157f+side)*.7f+Sin(s*.52f)*.32f;
                    float land=edge.y+.13f+swash*.28f;
                    float cliff=0;
                    foreach(var drop in CourseDrop.For(route.CourseId))
                        if(drop.Side==side) cliff=Max(cliff,drop.Exposure(s));
                    if(j==0) return edge-up*cliff*(Max(0,edge.y)+2);
                    float beach=side>0?1:.91f;
                    V bank=mid+radial*(side*beach*(r+swash*.62f));
                    p=V.Lerp(p,bank,SmoothStep(0,1,InverseLerp(8,17,r)));
                    float crest=1.14f+1.5f*RiseAt(s,200,264,305,352);
                    float high=j switch {
                        1=>edge.y+.17f, 2=>land+.32f, 3=>land+.62f,4=>land+crest,
                        5=>land+crest*.76f,6=>land*.62f,7=>.81f+swash*.26f,
                        8=>.21f+swash*.15f,9=>-.68f,10=>-2.65f,_=>-9.6f
                    };
                    float depth=Min(edge.y-.23f,-1.5f);
                    float low=j==1?edge.y-.24f:j==2?edge.y-.48f:j<7?depth-j*.41f+swash*.26f:-8.5f;
                    p.y=Lerp(high,low,open);
                    // The first inlet is narrow: keep the bank carrying the palms.
                    float channel=s<108?1-Ease(1,3,j):1-Ease(6,10,j);
                    if(j<10) p.y=Lerp(p.y,-2-.45f*j,cliff*channel);
                    return p;
                }
                for(int i=0;i<N;i++)
                {
                    float s=len*i/N,e=len*(i+1)/N;
                    float open=Max(RiseAt(s,108,141,203,235),RiseAt(s,382,411,512,545));
                    V a=Ridge(s,0),b=Ridge(e,0);
                    for(int j=1;j<widths.Length;j++)
                    {
                        V c=Ridge(s,j),d=Ridge(e,j);
                        int paint=Mix(grass[j-1],surf[j-1],open);
                        if(side>0) groundMesh.Face(a,b,d,c,paint);
                        else groundMesh.Face(b,a,c,d,paint);
                        a=c; b=d;
                    }
                }
                // The boardwalk remains a safe landing surface below the flight line.
                for(int i=0;i<34;i++)
                {
                    float s=420+i*2.45f;
                    V p=At(s,6.46f*side,-.27f);
                    V q=At(s+2.45f,6.46f*side,-.27f);
                    jetty.Beam(p,q,.36f,.57f,0x924B32);
                    if(i%2==0)
                    {
                        jetty.Rod(p-up*(Max(0,p.y)+1.2f),p+up*1.32f,.22f,.26f,0x8A5342);
                        jetty.Rod(p+up*.89f,p+up*1.16f,.274f,.274f,cream);
                        jetty.Rod(p+up*1.16f,p+up*1.41f,.3f,.26f,0xE65A49);
                        V dst=At(s+4.9f,6.46f*side,.65f);
                        if(i<32)
                        {
                            var mid=(p+up*.92f+dst)*.5f-up*.37f;
                            jetty.Rod(p+up*.92f,mid,.065f,.065f,0xFFE0A2,6);
                            jetty.Rod(mid,dst,.065f,.065f,0xFFE0A2,6);
                        }
                    }
                }
                for(int j=0;j<7;j++)
                {
                    float s=303+j*12.9f+side*2.25f;
                    V p=Ridge(s,j%3==0?4:3)-up*.56f;
                    if(Distance(p)>10.37f && (j%3!=0 || side==1))
                        Palm(plants,p,R(6.89f,11.61f),side);
                }
                for(int i=0;i<20;i++)
                {
                    float s=232+i*5.39f;
                    V p=Ridge(s,3)-up*.41f;
                    if(Distance(p)<10) continue;
                    float size=R(1.3f,2.51f);
                    plants.Oval(p,V.one*size,0x429E53);
                    plants.Oval(p+up*size*.47f,V.one*(size*.8f),0x81CF45);
                    if(i%3==0) Palm(plants,p,R(6,12),side);
                    else if(i%2==0)
                        for(int j=0;j<6;j++)
                        {
                            V point=p+up*size*1.12f+Rad(j)*size*.59f;
                            plants.Oval(point,new V(.43f,.29f,.45f),j%2==0?0xFF695C:0xFFE854,7,4);
                        }
                }
            }
            seaBed.Disk(-up*10,320,320,0x0980A4,80);
            Layer("Ground",groundMesh,true,false);
            Layer("Lagoon floor",seaBed,false,false);
            Layer("Jetty ropes",jetty);
            Layer("Tropical ridge",plants);
        }

        void Palm(InkMesh m,V foot,float h,int sign)
        {
            var bend=V.right*(h*.2f*sign);
            V top=foot+up*h+bend;
            V Trunk(float u)=>foot+up*h*u+bend*Sin(u*1.76f);
            for(int i=0;i<12;i++)
                m.Rod(Trunk(i/12f),Trunk((i+1)/12f),.46f-.012f*i,.38f-.012f*i,i%2==0?0xA66A39:0xC88B49,8);
            for(int i=0;i<11;i++)
            {
                float a=i*2.4f;
                V d=Rad(a), r=Rad(a+PI*.5f);
                int greenTone=new[]{0x76CB40,0x4CAB4D,0xA9DD29}[i%3];
                V Crown(float u)=>top+d*(u*4.2f)+up*(Sin(PI*u)*1.37f+u*(i%3-1)*1.43f);
                for(int j=0;j<8;j++)
                {
                    float u=j/8f,v=(j+1)/8f;
                    foreach(int side in new[]{1,-1})
                    {
                        var axis=r*(side*.84f)-up*.36f;
                        V p=Crown(u),q=Crown(v);
                        m.Face(p,q,Crown(v-.024f)+axis*Sin(PI*v),p+axis*Sin(PI*u),greenTone);
                    }
                }
            }
            for(int i=0;i<3;i++) m.Oval(top+Rad(i*2.1f)*.39f-up*.43f,V.one*.44f,0x996132);
        }
    }

    partial class TourBuilder
    {
        // Blender decorations have already been transformed and colour-converted
        // by Tools/Island/pack_coast.py. No file IO or mesh uploads during a race.
        void IslandScenery()
        {
            stage.grade=Source<Shader>("Assets/Tour/Lens.shader");
            stage.bounce=new Color32(255,210,155,255);
            stage.skylight=new Color32(169,239,255,255);
            using var stream=new MemoryStream(Source<TextAsset>("Assets/Meadow/CoastArt.bytes").bytes);
            using var zipped=new GZipStream(stream,CompressionMode.Decompress);
            using var f=new BinaryReader(zipped);
            if(new string(f.ReadChars(4))!="BAY1") throw new InvalidDataException("Island kit");
            int count=f.ReadInt32();
            for(int i=0;i<count;i++)
            {
                string name=new string(f.ReadChars(f.ReadByte()));
                var v=new V[f.ReadInt32()];
                var tri=new int[f.ReadInt32()];
                var col=new Color32[v.Length];
                var nor=new V[v.Length];
                for(int k=0;k<v.Length;k++) v[k]=new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                for(int k=0;k<v.Length;k++) nor[k]=new V(f.ReadSByte(),f.ReadSByte(),f.ReadSByte()).normalized;
                for(int k=0;k<v.Length;k++) col[k]=new Color32(f.ReadByte(),f.ReadByte(),f.ReadByte(),255);
                for(int k=0;k<tri.Length;k++) tri[k]=f.ReadUInt16();
                Layer(name,new Mesh{name=name,vertices=v,normals=nor,colors32=col,triangles=tri},enamel);
            }
        }
    }
}
