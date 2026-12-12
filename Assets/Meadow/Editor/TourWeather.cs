using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Weather()
        {
            var verts=new List<V>();
            var phase=new List<Vector4>();
            var path=new List<Vector4>();
            var colours=new List<Color32>();
            var triangles=new List<int>();
            var seed=new System.Random(73*n+11);
            float Next()=> (float)seed.NextDouble();
            void Quad(V p,V v,float scale,int color,float start,float tail=0)
            {
                int k=verts.Count;
                for(int j=0;j<4;j++)
                {
                    verts.Add(p);
                    phase.Add(new Vector4(j<2?-1:1,j==0 || j==3?-1:1,scale,start));
                    path.Add(new Vector4(v.x,v.y,v.z,tail));
                    colours.Add(new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));
                }
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k+2);
                triangles.Add(k);triangles.Add(k+2);triangles.Add(k+3);
            }
            if(n==7)
            {
                for(int shell=0;shell<15;shell++)
                {
                    float s=t.Length*shell/15;
                    V p=At(s,0,24+Next()*10)+t.Forward(s)*85+Right(s)*(Next()-.5f)*40;
                    int color=new[]{0xFFCC57,0x82F7FF,0xFF649E,0xFF9647,0xB49FFF}[shell%5];
                    for(int j=0;j<76;j++)
                    {
                        float a=j*2.4f;
                        float y=j/38f-1;
                        float r=Sqrt(1-y*y);
                        V dir=new V(r*Sin(a),y,r*Cos(a));
                        float reach=(13+Next()*4)*(j%3==0?.62f:1);
                        for(int k=0;k<5;k++) Quad(p,dir*reach,.39f-k*.054f,k==0?white:color,shell*.276f,k*.026f);
                    }
                }
            }
            else if(n==8)
            {
                for(int j=0;j<36;j++)
                {
                    float a=j*2.4f;
                    V p=new V(99*Sin(a),34+Next()*45,102*Cos(a));
                    V v=new V(Cos(a),-.61f,-Sin(a))*58;
                    for(int k=0;k<34;k++) Quad(p,v,.68f*(1-k/35f),k<3?white:0x83E7FF,j*.147f,k*.006f);
                }
            }
            else if(n==4)
            {
                for(int j=0;j<710;j++)
                    Quad(At((j%2==0?106:143)+Next()*13,9.39f,.19f),new V(Next()-.5f,1+Next()*2,Next()-.5f),.13f+.51f*Next(),0xC5F9FF,Next());
            }
            else if(n==5)
            {
                foreach(float s in new[]{27,77,123,231,290,332,446})
                    for(int j=0;j<81;j++)
                        Quad(At(s+Next()*9-4,(j%2==0?1:-1)*(6+Next()*3),.3f),new V(Next()*2,3+Next()*4,Next()),.04f+.09f*Next(),j%2==0?0x91F9FF:0xC8A0FF,Next());
            }
            else if(n==3 || n==6)
            {
                for(int i=0;i<815;i++)
                {
                    float s=n==3?(i%2==0?81+Next()*80:294+Next()*130):(i%2==0?138+Next()*138:413+Next()*89);
                    float x=Next()*20-10;
                    int color=n==3?(i%3==0?0xFFC453:0xEE6523):(i%3==0?0xFFF4E3:0xFF9ABD);
                    Quad(At(s,x,.28f),new V(3+Next()*2,4+Next()*6,Next()*2),.081f+Next()*(n==3?.14f:.071f),color,Next());
                }
            }
            else return;
            var material=new Material(Source<Shader>("Assets/Tour/InAir.shader")){name="Air"};
            material.SetFloat("_Course",n);
            ctx.AddObjectToAsset("Air",material);
            var mesh=new Mesh{name="Air"};
            mesh.SetVertices(verts);
            mesh.SetUVs(0,phase);
            mesh.SetUVs(1,path);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles,0);
            var bounds=mesh.bounds;
            bounds.Expand(130);
            mesh.bounds=bounds;
            Layer("Weather particles",mesh,material,null,false);
        }
    }
}
