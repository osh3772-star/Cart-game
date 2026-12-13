using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Reuse the same baked mesh at every stop. The source files, texture lookup
        // and terrain placement are all editor-only.
        readonly Dictionary<string,Mesh> kit=new Dictionary<string,Mesh>();
        int propCount;
        V[] floorPoints;
        int[] floorIndices;
        readonly Dictionary<Vector2Int,List<int>> floorCells=new Dictionary<Vector2Int,List<int>>();
        static Vector2Int Cell(V p)=>new Vector2Int(FloorToInt(p.x/12),FloorToInt(p.z/12));

        Transform Scenic(string key,V p,Q rotation,V scale)
        {
            if(!kit.TryGetValue(key,out var body))
            {
                body=Solid(key);
                kit.Add(key,body);
            }
            var obj=Node(key+" "+propCount++);
            obj.SetPositionAndRotation(p,rotation);
            obj.localScale=scale;
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh=body;
            obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
            return obj;
        }

        float GroundY(V p)
        {
            if(floorPoints==null)
            {
                var mesh=t.transform.Find("Ground").GetComponent<MeshFilter>().sharedMesh;
                floorPoints=mesh.vertices;
                floorIndices=mesh.triangles;
                // Index triangles by their horizontal bounds once per course import.
                for(int j=0;j<floorIndices.Length;j+=3)
                {
                    V a=floorPoints[floorIndices[j]], b=floorPoints[floorIndices[j+1]], c=floorPoints[floorIndices[j+2]];
                    var min=Cell(V.Min(a,V.Min(b,c)));
                    var max=Cell(V.Max(a,V.Max(b,c)));
                    for(int x=min.x;x<=max.x;x++)
                    for(int y=min.y;y<=max.y;y++)
                    {
                        var key=new Vector2Int(x,y);
                        if(!floorCells.TryGetValue(key,out var tri)) floorCells[key]=tri=new List<int>();
                        tri.Add(j);
                    }
                }
            }
            float height=-999;
            float Cross(V a,V b)=>a.x*b.z-a.z*b.x;
            if(!floorCells.TryGetValue(Cell(p),out var indices)) return p.y;
            foreach(int j in indices)
            {
                V a=floorPoints[floorIndices[j]], b=floorPoints[floorIndices[j+1]], c=floorPoints[floorIndices[j+2]];
                if((p.x<a.x && p.x<b.x && p.x<c.x) || (p.x>a.x && p.x>b.x && p.x>c.x) ||
                   (p.z<a.z && p.z<b.z && p.z<c.z) || (p.z>a.z && p.z>b.z && p.z>c.z)) continue;
                float area=Cross(b-a,c-a);
                if(Abs(area)<.00001f) continue;
                float u=Cross(p-a,c-a)/area,v=Cross(b-a,p-a)/area;
                if(u>=-.0001f && v>=-.0001f && u+v<=1.0001f)
                    height=Max(height,a.y+(b.y-a.y)*u+(c.y-a.y)*v);
            }
            return height> -990?height:p.y;
        }

        V Soil(float s,float x,float depth=0)
        {
            V p=At(s,x);
            p.y=GroundY(p)-depth;
            return p;
        }

        bool Open(V p,float radius)
        {
            for(int i=0;i<t.Count;i+=2)
            {
                var d=t.Point(i)-p;
                if(d.x*d.x+d.z*d.z<(7.9f+radius)*(7.9f+radius)) return false;
            }
            return true;
        }

        void Plant(string name,float s,float x,float size=1,float yaw=0)
        {
            bool tree=name=="SugarLinden", house=name=="ReedInn";
            V p=Soil(s,x,house?.15f:tree?.39f:.22f);
            if(!Open(p,(house?6:tree?2.3f:1.5f)*size)) return;
            var facing=Face(s)*Q.Euler(0,(x>0?76:-76)+yaw,0);
            Scenic(name,p,facing,V.one*size);
        }

        static void Festoon(InkMesh m,V a,V b,float sag,int count,bool bulbs,int tint,int other)
        {
            V Point(float u)=>V.Lerp(a,b,u)-up*(4*u*(1-u)*sag);
            for(int i=0;i<count;i++)
            {
                var p=Point(i/(float)count);
                var q=Point((i+1f)/count);
                m.Rod(p,q,.033f,.033f,0x704037,5);
                var c=(p+q)*.5f;
                int hue=i%3==0?tint:i%3==1?other:0xFFCC49;
                if(bulbs)
                {
                    m.Rod(c,c-up*.15f,.039f,.063f,0x5A3A43,6);
                    m.finish=15;
                    m.Oval(c-up*.25f,new V(.134f,.162f,.134f),hue,8,4);
                    m.finish=255;
                }
                else
                {
                    V point=c-up*.63f;
                    m.Triangle(V.Lerp(p,q,.1f),V.Lerp(p,q,.9f),point,hue);
                    var normal=V.Cross(q-p,up).normalized*.014f;
                    m.Triangle(V.Lerp(p,c,.47f)-up*.103f+normal,V.Lerp(q,c,.47f)-up*.103f+normal,point+up*.14f+normal,0xFFF0CE);
                }
            }
        }

        void RoadLamp(InkMesh m,V p,float size,int light)
        {
            const int wood=0x674438;
            V top=p+up*size*2.72f;
            m.Rod(p,top,.108f*size,.079f*size,wood);
            m.Rod(top-up*size*.24f,top,.32f*size,.41f*size,wood);
            m.finish=12;
            m.Oval(top+up*size*.474f,new V(.42f,.54f,.42f)*size,light,11,6);
            m.finish=255;
            Glow(top+up*size*.48f,2.49f*size,light,168);
            V cap=top+up*size*.93f;
            for(int i=0;i<6;i++)
            {
                V off=Q.Euler(0,60*i,0)*V.right*(.409f*size);
                m.Rod(top+off,cap+off,.025f,.025f,wood,5);
            }
            m.Rod(cap,cap+up*.36f*size,.68f*size,.14f*size,wood,8);
            m.Oval(cap+up*.41f*size,V.one*(.132f*size),gold);
        }

        void LocalScenes()
        {
            WingMarks();
            var m=new InkMesh();
            if(n==1) Village(m);
            if(n==2) MoonPier(m);
            if(n==3) AmberGrove(m);
            if(n==5) { Mine(m); OreGallery(m); }
            if(n==6) Almanac(m);
            if(n==7) { Soffit(m,97.8f,224,true); Soffit(m,402.7f,291,true); }
            if(n==10) MoonGrove(m);
            if(n==11)
            {
                Seafront(m);
                ChowderHouse(m);
                CoralArch(m);
                CapeLight(m);
                Seabirds(60,12,8,false);
                Seabirds(317,-16,9,false);
                Seabirds(422,16,10,false);
            }
            if(n==2 || n==4 || n==11) Underwater(m);
            if(n==2 || n==4) Wetland(m);
            if(n==8) { Constellations(m); StarFerry(m); }
            if(n==9) { Lookout(m); KiteHill(m); HillGardens(m); }
            if(m.Count>0) StaticScenery("Wayside",m);
        }
    }
}
