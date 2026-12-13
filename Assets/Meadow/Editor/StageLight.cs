using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        readonly List<V> glowPositions=new List<V>();
        readonly List<Vector4> glowRadii=new List<Vector4>(), glowTips=new List<Vector4>();
        readonly List<Color32> glowColours=new List<Color32>();
        readonly List<int> glowTriangles=new List<int>();

        // An additive glow is always drawn once, even when several cameras share the scene.
        void Glow(V centre,float size,int rgb,byte power=124,V reach=default,float sweep=0)
        {
            int k=glowPositions.Count;
            float phase=Mathf.Repeat(k*.1729f,1);
            for(int i=0;i<4;i++)
            {
                glowPositions.Add(centre);
                glowRadii.Add(new Vector4(i<2?-1:1,i==0 || i==3?-1:1,size,phase));
                glowTips.Add(new Vector4(reach.x,reach.y,reach.z,sweep));
                glowColours.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,power));
            }
            glowTriangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }

        void FinishLights()
        {
            if(glowPositions.Count==0) return;
            var light=new Material(Source<Shader>("Assets/Tour/Halo.shader")){name="Lantern light"};
            ctx.AddObjectToAsset("Lantern light",light);
            var mesh=new Mesh{name="Lantern glow"};
            mesh.SetVertices(glowPositions);
            mesh.SetUVs(0,glowRadii);
            mesh.SetUVs(1,glowTips);
            mesh.SetColors(glowColours);
            mesh.SetTriangles(glowTriangles,0);
            var bounds=mesh.bounds;
            bounds.Expand(48);
            mesh.bounds=bounds;
            Layer("Lantern bloom",mesh,light,null,false);
        }
    }
}
