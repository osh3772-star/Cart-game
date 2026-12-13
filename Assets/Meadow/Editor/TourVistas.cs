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
        Mesh Solid(string key,bool paletteOnly=false)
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
            if(key.StartsWith("course"))
            {
                stage.bounce=bounce;
                stage.skylight=skylight;
            }
            if(paletteOnly) return null;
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
                if((key=="ConfettiHedge" || key=="SugarLinden") && pigment.g>pigment.r && pigment.g>pigment.b)
                {
                    pigment.a=209;
                    if(n==3)
                    {
                        var tea=new Color32(226,149,69,209);
                        pigment=Color32.Lerp(pigment,tea,.399f);
                    }
                }
                if(key=="ReedInn") pigment.a=211;
                colors[i]=pigment;
            }
            int[] tri=new int[size];
            for(int k=0;k<size;k++) tri[k]=f.ReadUInt16();
            var mesh=new Mesh{name=key,vertices=vertices,colors32=colors,normals=normals,triangles=tri};
            ctx.AddObjectToAsset(key,mesh);
            return mesh;
        }

        void Vistas(string key)
        {
            stage.grade=Source<Shader>("Assets/Tour/Lens.shader");
            // These courses use the existing light palette but replace the repeated
            // mills, viaducts, winches, tents and silos with site-specific scenery.
            bool replace=n==1 || n==3 || n==4 || n==5 || n==7 || n==9;
            Mesh mesh=Solid(key,replace);
            if(replace) return;
            var places=new List<V>();
            void Place(V p,V forward,float scale)
            {
                var obj=Node("Architecture "+places.Count);
                places.Add(p);
                obj.SetPositionAndRotation(p,Quaternion.LookRotation(V.ProjectOnPlane(forward,up)));
                obj.localScale=V.one*scale;
                obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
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
                case 2:
                    // A single lit inn marks the turn from the pier into the lake.
                    View(129,40,1.42f,11,-1);
                    break;
                case 6:
                    View(158,47,1.59f,11,-.69f);
                    View(301,42,1.29f,11,-.82f);
                    break;
                case 8:
                    View(2,67,1.01f,16,3);
                    View(128,65,1.29f,16,9);
                    break;
                case 10:
                    View(25,37,1.19f,15,1);
                    View(257,33,1.11f,15,5);
                    break;
            }
            if(places.Count==0) throw new InvalidDataException("No vista on "+key);
        }
    }
}
