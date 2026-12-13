using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    // Vertex colours carry the paint swatch. Alpha selects the surface treatment.
    internal sealed class InkMesh
    {
        readonly List<V> points = new List<V>();
        readonly List<Color32> paint = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        public byte finish = 255;
        readonly List<Vector2> stations=new List<Vector2>();
        public int Count=>points.Count;
        public void RoadUV(int first,float a,float b,float leftWidth,float rightWidth)
        {
            // Six quads per road panel. Vertical ledge walls have no tyre grooves.
            while(stations.Count<first) stations.Add(Vector2.zero);
            for(int j=-3;j<3;j++)
            {
                stations.Add(new Vector2(a,leftWidth*j/3));
                stations.Add(new Vector2(b,rightWidth*j/3));
                stations.Add(new Vector2(b,rightWidth*(j+1)/3));
                stations.Add(new Vector2(a,leftWidth*(j+1)/3));
            }
        }

        public int Add(V p, int rgb)
        {
            points.Add(p);
            paint.Add(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, finish));
            return points.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }
        public void TwoSided(int a,int b,int c)
        {
            // Give the reverse side its own vertices so normals do not cancel.
            Tri(a,b,c);
            int Copy(int i)
            {
                points.Add(points[i]); paint.Add(paint[i]); return points.Count-1;
            }
            Tri(Copy(a),Copy(c),Copy(b));
        }

        public void Triangle(V a,V b,V c,int rgb)
        {
            Tri(Add(a,rgb),Add(b,rgb),Add(c,rgb));
        }

        public void Face(V a, V b, V c, V d, int rgb)
        {
            int i = Add(a,rgb); Add(b,rgb); Add(c,rgb); Add(d,rgb);
            Tri(i,i+1,i+2); Tri(i,i+2,i+3);
        }

        // Keep the wind weights on shared vertices continuous across each joint.
        public void Frond(V a,V b,V c,V d,int rgb,byte root,byte tip)
        {
            int start=Count;
            finish=root; Add(a,rgb);
            finish=tip; Add(b,rgb);
            if(b!=c) Add(c,rgb);
            finish=root; Add(d,rgb);
            Tri(start,start+1,start+2);
            if(b!=c) Tri(start,start+2,start+3);
            finish=255;
        }

        public void Box(V p, V size, int rgb, Quaternion q)
        {
            V x=q*V.right*(size.x*.5f), y=q*V.up*(size.y*.5f), z=q*V.forward*(size.z*.5f);
            Face(p-x+y-z,p-x+y+z,p+x+y+z,p+x+y-z,rgb);
            Face(p-x-y-z,p+x-y-z,p+x-y+z,p-x-y+z,rgb);
            Face(p-x-y-z,p-x+y-z,p+x+y-z,p+x-y-z,rgb);
            Face(p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z,rgb);
            Face(p+x-y-z,p+x+y-z,p+x+y+z,p+x-y+z,rgb);
            Face(p-x-y-z,p-x-y+z,p-x+y+z,p-x+y-z,rgb);
        }

        public void Beam(V a, V b, float width, float height, int rgb)
        {
            var d=b-a;
            Box((a+b)*.5f, new V(width,height,d.magnitude), rgb,
                Quaternion.LookRotation(d,Abs(d.normalized.y)>.98f?V.forward:V.up));
        }

        // A turned profile. Each ring has its own height, X radius, Z radius and colour.
        public void Join(int a, int b, int n)
        {
            for(int j=0;j<n;j++)
            {
                int k=(j+1)%n;
                Tri(a+j,b+j,b+k); Tri(a+j,b+k,a+k);
            }
        }

        public void Oval(V p, V radii, int rgb, int n=9, int rings=5)
        {
            int bottom=Add(p-V.up*radii.y,rgb), prev=0;
            for(int i=1;i<rings;i++)
            {
                float phi=PI*i/rings;
                int row=points.Count;
                for(int j=0;j<n;j++)
                {
                    float a=2*PI*j/n;
                    Add(p+new V(Cos(a)*Sin(phi)*radii.x,-Cos(phi)*radii.y,Sin(a)*Sin(phi)*radii.z),rgb);
                }
                if(i==1) for(int j=0;j<n;j++) Tri(bottom,row+j,row+(j+1)%n);
                else Join(prev,row,n);
                prev=row;
            }
            int top=Add(p+V.up*radii.y,rgb);
            for(int j=0;j<n;j++) Tri(top,prev+(j+1)%n,prev+j);
        }

        public void Rod(V a, V b, float r, float end, int rgb, int n=8)
        {
            var up=(b-a).normalized;
            V x=V.Cross(up,Abs(up.z)<.95f?V.forward:V.right).normalized, z=V.Cross(x,up);
            int start=points.Count;
            for(int i=0;i<2;i++)
                for(int j=0;j<n;j++)
                {
                    float theta=j*PI*2/n;
                    Add((i==0?a:b)+(Cos(theta)*x+Sin(theta)*z)*(i==0?r:end),rgb);
                }
            Join(start,start+n,n);
            for(int j=1;j<n-1;j++)
            {
                Tri(start,start+j,start+j+1);
                Tri(start+n,start+n+j+1,start+n+j);
            }
        }

        public void Disk(V p, float x, float z, int color, int n=14, float angle=0, float gap=0)
        {
            int c=Add(p,color);
            for(int i=0;i<=n;i++)
            {
                float a=angle+(2*PI-gap)*i/n;
                Add(p+new V(x*Cos(a),0,z*Sin(a)),color);
                if(i>0) Tri(c,c+i+1,c+i);
            }
        }

        // Partition only static scenery. Whole-course batches used to keep every
        // tree in the draw whenever one branch was visible. Copy the original
        // normals across cell boundaries, never weld or resample the triangle soup.
        public IEnumerable<Mesh> Scenery(string name)
        {
            Mesh source=Bake(name);
            var bounds=source.bounds.size;
            if(triangles.Count<115000 || stations.Count>0 || Max(bounds.x,bounds.z)<43)
            {
                yield return source;
                yield break;
            }
            float cellSize=Clamp(Max(bounds.x,bounds.z)/7.7f,33,122);
            var cells=new Dictionary<Vector2Int,List<int>>();
            for(int j=0;j<triangles.Count;j+=3)
            {
                var p=(points[triangles[j]]+points[triangles[j+1]]+points[triangles[j+2]])/(3*cellSize);
                var cell=new Vector2Int(FloorToInt(p.x),FloorToInt(p.z));
                if(!cells.TryGetValue(cell,out var list)) cells.Add(cell,list=new List<int>());
                list.Add(j);
            }
            var normals=source.normals;
            var lookup=new Dictionary<int,int>();
            var vertices=new List<V>();
            var shades=new List<Color32>();
            var directions=new List<V>();
            var faces=new List<int>();
            Object.DestroyImmediate(source);
            int count=0;
            foreach(var cell in cells.Values)
            {
                lookup.Clear(); vertices.Clear(); shades.Clear(); directions.Clear(); faces.Clear();
                foreach(var tri in cell)
                for(int k=0;k<3;k++)
                {
                    int id=triangles[tri+k];
                    if(!lookup.TryGetValue(id,out int index))
                    {
                        index=vertices.Count;
                        lookup[id]=index;
                        vertices.Add(points[id]);
                        shades.Add(paint[id]);
                        directions.Add(normals[id]);
                    }
                    faces.Add(index);
                }
                var piece=new Mesh
                {
                    name=count==0?name:name+" ["+count+"]",
                    indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16
                };
                piece.SetVertices(vertices);
                piece.SetColors(shades);
                piece.SetNormals(directions);
                piece.SetTriangles(faces,0);
                var box=piece.bounds;
                box.Expand(2.1f); // breeze in crowns, vines, and reeds
                piece.bounds=box;
                yield return piece;
                count++;
            }
        }

        public Mesh Bake(string name)
        {
            var m=new Mesh {name=name, indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(points);
            if(stations.Count>0)
            {
                while(stations.Count<points.Count) stations.Add(Vector2.zero);
                m.SetUVs(0,stations);
            }
            m.SetColors(paint);
            m.SetTriangles(triangles,0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
