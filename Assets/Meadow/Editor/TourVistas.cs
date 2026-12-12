using System.Collections.Generic;
using System.IO;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Blender Z-up solids arrive with the triangle winding and normals converted.
        Mesh Solid(string key)
        {
            var data=Source<TextAsset>("Assets/Tour/Architecture/"+key+".bytes");
            using var f=new BinaryReader(new MemoryStream(data.bytes));
            if(new string(f.ReadChars(4))!="VUE1") throw new InvalidDataException(key);
            int count=f.ReadInt32(),size=f.ReadInt32();
            Color32 ReadPaint(byte alpha=255)
            {
                var rgb=f.ReadUInt32();
                return new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,alpha);
            }
            var bounce=ReadPaint();
            var skylight=ReadPaint();
            V ReadV()=>new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
            var vertices=new V[count];
            var normals=new V[count];
            var colors=new Color32[count];
            for(int i=0;i<count;i++)
            {
                vertices[i]=ReadV();
                normals[i]=ReadV();
                var pigment=ReadPaint();
                if(f.ReadByte()!=0) pigment.a=11;
                colors[i]=pigment;
            }
            int[] tri=new int[size];
            for(int k=0;k<size;k++) tri[k]=f.ReadUInt16();
            var mesh=new Mesh{name=key,vertices=vertices,colors32=colors,normals=normals,triangles=tri};
            ctx.AddObjectToAsset(key,mesh);
            stage.bounce=bounce;
            stage.skylight=skylight;
            return mesh;
        }

        void Vistas(string key)
        {
            Mesh mesh=Solid(key);
            Mesh vehicle=n==3?Solid("MillRotor"):n==4?Solid("Train"):null;
            stage.grade=Source<Shader>("Assets/Tour/Lens.shader");
            var places=new List<V>();
            void Place(V p,V forward,float scale)
            {
                var obj=Node("Architecture "+places.Count);
                places.Add(p);
                obj.SetPositionAndRotation(p,Quaternion.LookRotation(V.ProjectOnPlane(forward,up)));
                obj.localScale=V.one*scale;
                obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
                if(vehicle)
                {
                    var axle=Node("Mount",obj);
                    axle.localPosition=n==3?new V(0,4.44f,-6.46f):up*16.82f;
                    var prop=Node(vehicle.name,axle);
                    prop.gameObject.AddComponent<MeshFilter>().sharedMesh=vehicle;
                    prop.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
                    moving.Add(prop);
                    motion.Add(n==3?new V(0,0,35):new V(15.6f,0,0));
                }
            }
            // Test the footprint against both arms of each crossing, including roads out
            // of view. Prefer an outside bend with a long view before the braking point.
            void View(float s,float span,float scale,float radius,float floor,int side=0)
            {
                V eye=t.Sample(s),f=Face(s)*V.forward,best=V.zero;
                float score=float.MaxValue;
                for(int j=0;j<9;j++)
                for(int k=-7;k<=7;k++)
                {
                    float distance=span+j*5;
                    if(side!=0 && side*k<1) continue;
                    V p=eye+f*distance+Right(s)*(.081f*k*distance);
                    p.y=floor;
                    if(places.Exists(q=>(q-p).sqrMagnitude<Pow(2*radius*scale+14,2))) continue;
                    float min=(9.8f+radius*scale);
                    bool ok=true;
                    for(int l=0;l<t.Count;l+=3)
                    {
                        var v=t.Point(l)-p;
                        if(v.x*v.x+v.z*v.z<min*min){ok=false;break;}
                    }
                    float cost=Abs(Abs(k)-3)*2.4f+j*1.64f;
                    if(ok && cost<score){best=p;score=cost;}
                }
                if(score<float.MaxValue) Place(best,best-eye,scale);
            }
            switch(n)
            {
                case 1:
                    View(0,68,1.56f,14,-.6f);
                    View(209,61,1.04f,14,-.62f,-1);
                    View(394,61,.92f,14,-.73f,1);
                    break;
                case 2:
                    View(0,42,1.3f,11,-1);
                    View(129,40,1.42f,11,-1);
                    View(218,38,1.14f,11,-1);
                    View(330,48,1.52f,11,-1);
                    break;
                case 3:
                    View(19,52,1.81f,12,-.55f);
                    View(186,47,1.22f,12,0,-1);
                    View(437,52,1.59f,12,0);
                    break;
                case 4:
                    View(0,76,1.32f,33,-1);
                    View(193,66,1.15f,33,0);
                    View(439,70,1.22f,33,2);
                    break;
                case 5:
                    foreach(float s in new[]{26,123,231,332,446})
                    {
                        float x=s<130 || s==332?-9.92f:9.92f;
                        var p=At(s,x,.19f);
                        Place(p,p-t.Sample(s-10),.68f);
                    }
                    break;
                case 6:
                    View(3,54,1.63f,11,-.87f);
                    View(158,47,1.59f,11,-.69f);
                    View(301,42,1.29f,11,-.82f);
                    View(431,48,1.62f,11,-.61f);
                    break;
                case 7:
                    View(5,46,1.32f,12,-.51f);
                    View(126,45,1.39f,12,-.53f);
                    View(271,40,1.06f,12,-.44f);
                    break;
                case 8:
                    View(2,67,1.01f,16,3);
                    View(128,65,1.29f,16,9);
                    View(292,68,1.26f,16,16);
                    View(448,58,.87f,16,5);
                    break;
                case 9:
                    View(34,65,1.44f,18,-.69f);
                    View(221,54,1.25f,18,1.46f);
                    View(348,68,1.36f,18,.18f);
                    break;
                case 10:
                    View(25,37,1.19f,15,1);
                    View(162,32,1.04f,15,6);
                    View(257,33,1.11f,15,5);
                    View(369,29,.87f,15,1);
                    break;
            }
            if(places.Count==0) throw new InvalidDataException("No vista on "+key);
        }
    }
}
