using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        // Smooth the cut into the banks. Use a finer grid only around the bath.
        // The old single lawn quad otherwise stretches straight across the submerged road.
        void CutChannel(InkMesh mesh,int tint)
        {
            var water=Courses.TravelProfile.For(Lake?2:4);
            int start=FloorToInt(water.Start*N/len),end=CeilToInt(water.End*N/len);
            Bounds bounds=new Bounds(nodes[start],V.zero);
            for(int i=start;i<=end;i++) bounds.Encapsulate(nodes[i]);
            bounds.Expand(34f);
            int x0=FloorToInt(bounds.min.x),x1=CeilToInt(bounds.max.x);
            int z0=FloorToInt(bounds.min.z),z1=CeilToInt(bounds.max.z);
            V Point(int x,int z)
            {
                var pt=new V(x,ground-.04f+(Valley?Rise(x):0),z);
                if(x<=x0 || x>=x1 || z<=z0 || z>=z1) return pt;
                float nearest=225, floor=pt.y;
                for(int i=start;i<=end;i++)
                {
                    float dx=x-nodes[i].x,dz=z-nodes[i].z;
                    float d=dx*dx+dz*dz;
                    if(d>=nearest) continue;
                    nearest=d;
                    floor=nodes[i].y;
                }
                pt.y=Min(pt.y,Lerp(floor-.97f,pt.y,SmoothStep(0,1,InverseLerp(8.61f,10.7f,Sqrt(nearest)))));
                return pt;
            }
            int Next(int p,int a,int b,int step)=>p<a?Min(p+step,a):p<b?p+1:Min(p+step,300);
            for(int x=-300;x<300;)
            {
                int xx=Next(x,x0,x1,Valley?2:45);
                V p=Point(x,-300),q=Point(xx,-300);
                for(int z=-300;z<300;)
                {
                    int zz=Next(z,z0,z1,48);
                    V a=Point(x,zz),b=Point(xx,zz);
                    mesh.Face(p,a,b,q,tint);
                    p=a; q=b; z=zz;
                }
                x=xx;
            }
        }
    }
}
