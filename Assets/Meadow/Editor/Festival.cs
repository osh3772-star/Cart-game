using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        readonly List<V> lights=new List<V>();
        const int vermilion=0xEA5642, plum=0x613A5A;

        void Lantern(InkMesh m,V p,float size,bool lemon)
        {
            m.finish=91;
            m.Oval(p,new V(.43f,.525f,.43f)*size,lemon?0xFFE498:0xFF6744,12,7);
            m.finish=255;
            foreach(int sign in new[]{-1,1})
            {
                V tip=p+up*size*.47f*sign;
                m.Rod(tip-up*size*.072f,tip+up*size*.072f,.24f*size,.24f*size,plum,10);
                V band=p+up*size*.232f*sign;
                m.Rod(band,band+up*size*.028f,.391f*size,.391f*size,0xD34B35,12);
            }
            m.Rod(p-up*.51f*size,p-up*.78f*size,.055f*size,.108f*size,gold,7);
            lights.Add(p);
        }

        void StringLights(InkMesh m,V a,V b,int count,float dip)
        {
            V P(int j) => V.Lerp(a,b,j/(float)count)-up*(dip*Sin(PI*j/count));
            for(int i=0;i<count;i++)
            {
                V p=P(i),q=P(i+1);
                m.Beam(p,q,.052f,.059f,plum);
                if(i>0) Lantern(m,p-up*.48f,1,i%3!=1);
            }
        }

        void Feather(InkMesh m,V p,V across,int rgb,float height)
        {
            m.Rod(p,p+up*height,.075f,.047f,plum,8);
            m.Rod(p,p+up*.47f,.28f,.21f,edgeWood);
            m.finish=133;
            V E(int i) => p+up*((.28f+i*.06f)*height);
            V F(int i) => E(i)+across*1.16f*Sqrt(1-Pow(i/12f,5))+up*.25f*(1-i/12f);
            for(int j=0;j<12;j++)
            {
                V a=E(j),b=E(j+1),c=F(j+1),d=F(j);
                int color=j==1 || j==8?cream:rgb;
                if(j==11)
                {
                    m.Triangle(a,b,d,color); m.Triangle(a,d,b,color);
                }
                else
                {
                    m.Face(a,b,c,d,color); m.Face(b,a,d,c,color);
                }
            }
            m.finish=255;
        }

        void FinishLanterns(InkMesh m)
        {
            var rot=Quaternion.LookRotation(Flat(route.Forward(0)));
            foreach(int side in new[]{-1,1})
            {
                for(int j=-2;j<=5;j++)
                {
                    if(j==0) continue;
                    V p=At(j*5.6f,side*10.12f);
                    p.y=ground;
                    Feather(m,p,Right(j*5.6f)*side,j%2==0?teal:vermilion,5.9f-.17f*Abs(j));
                }
                V post=At(0,side*9.8f);
                m.Rod(post,post+up*6.72f,.214f,.157f,plum);
                m.Rod(post,post+up*1.35f,.33f,.29f,vermilion);
                m.Oval(post+up*6.78f,V.one*.33f,gold);
                for(int i=0;i<3;i++) for(int j=0;j<4;j++)
                {
                    V p=post+rot*new V((i+1)*side*.44f,3.1f+j*.44f,0);
                    m.Box(p,new V(.442f,.442f,.11f),(i+j)%2==0?cream:ink,rot);
                }
            }
            StringLights(m,At(0,-9.8f,6.14f),At(0,9.8f,6.14f),14,1.18f);
            foreach(float s in new[]{42,166,330,450})
            {
                V a=At(s,-10.3f),b=At(s,10.3f);
                a.y=b.y=ground;
                if(Min(Distance(a),Distance(b))<9.6f) continue;
                foreach(V p in new[]{a,b}) m.Rod(p,p+up*7.6f,.149f,.12f,edgeWood);
                StringLights(m,a+up*7.5f,b+up*7.5f,12,1.06f);
            }
            LanternLights();
        }

        // The custom road shader cannot receive dynamic lights, so the road
        // pooling is baked into Gouache; these warm points let the kart's
        // standard materials still pick up the same lantern spill overhead.
        void LanternLights()
        {
            foreach(float s in new[]{0f,42f,166f,330f,450f})
            {
                var go=Child("Lantern light "+s);
                go.transform.SetPositionAndRotation(At(s,0,s==0?4.6f:5.6f),Quaternion.identity);
                var lamp=go.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.color=new Color(1f,.62f,.3f);
                lamp.intensity=s==0?1.1f:1.3f;
                lamp.range=18f;
                lamp.shadows=LightShadows.None;
            }
            foreach(float s in new[]{97.8f,402.7f})
            {
                var go=Child("Deck lantern light "+s);
                go.transform.SetPositionAndRotation(At(s,0,2.4f),Quaternion.identity);
                var lamp=go.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.color=new Color(1f,.66f,.34f);
                lamp.intensity=.9f;
                lamp.range=15f;
                lamp.shadows=LightShadows.None;
            }
        }

        void Fairground()
        {
            var shops=new InkMesh();
            Cottage(shops,XZ(24,32),0,false,1.04f);
            Model(shops,"Market",XZ(17,27),Quaternion.Euler(0,-21,0),1);
            Model(shops,"Market",XZ(31,27),Quaternion.Euler(0,21,0),1,0x50AB9B);
            StringLights(shops,XZ(13.9f,24)+up*4.82f,XZ(33.2f,24)+up*4.82f,13,.62f);
            foreach(float x in new[]{13.9f,33.2f}) shops.Rod(XZ(x,24),XZ(x,24)+up*4.95f,.125f,.118f,edgeWood);
            foreach(int side in new[]{-1,1})
            {
                V a=XZ(24+side*3.19f,23.61f);
                for(int j=0;j<4;j++) Stem(shops,a+V.right*side*j*.74f,.48f,petals[j],V.back);
            }
            Layer("Evening market",shops);
            var flowers=new InkMesh();
            for(int i=0;i<11;i++)
            {
                V p=XZ(-25+3.7f*Cos(i*2.4f),23+3.7f*Sin(i*2.4f));
                Stem(flowers,p,R(.91f,1.61f),petals[i%4],Rad(i*2.4f));
            }
            Tree(flowers,XZ(24,-26),1.43f,true);
            for(int i=0;i<8;i++) Shrub(flowers,XZ(24,-26)+Rad(i*PI/4)*4.8f,R(1.13f,1.97f));
            Layer("Festival gardens",flowers);
            var stands=new InkMesh();
            var audience=new InkMesh();
            for(int i=0;i<9;i++)
            {
                V p=i<6?XZ(-60,12.2f*i-30):XZ(60,(i-7)*12.3f);
                var facing=Quaternion.Euler(0,i<6?-90:90,0);
                Model(stands,"Gallery",p,facing,1);
                Crowd(audience,p,facing);
                StringLights(stands,p+facing*new V(-5.8f,5.93f,-3.76f),
                                    p+facing*new V(5.8f,5.93f,-3.76f),8,.45f);
            }
            Layer("Covered stands",stands);
            Layer("Spectators",audience,false,false);
            Halos();
        }

        void Crowd(InkMesh m,V origin,Quaternion rot)
        {
            int[] swatches={0x6DD6BE,pink,0xEF714C,0xFDE096,0xA996D4,0x95D8F5};
            for(int row=0;row<6;row++)
                for(int i=0;i<11;i++)
                {
                    if(rng.Next(8)==0) continue;
                    V p=origin+rot*new V((i-5)*1.02f,1.05f+.61f*row,(row-2.5f)*.966f);
                    int c=swatches[rng.Next(swatches.Length)];
                    m.finish=139;
                    m.Rod(p,p+up*.53f,.26f,.19f,c,7);
                    V head=p+up*.74f;
                    m.Oval(head,V.one*.32f,cream,7,5);
                    m.Oval(head+up*.21f,new V(.37f,.167f,.37f),c,7,4);
                    for(int side=-1;side<=1;side+=2)
                    {
                        m.Oval(head+rot*new V(.113f*side,.014f,-.284f),V.one*.041f,plum,5,3);
                        if((row+i)%4!=1) continue;
                        V hand=p+rot*new V(side*.24f,.33f,-.09f);
                        m.Rod(hand,hand+rot*new V(.17f*side,.64f,-.08f),.058f,.086f,side<0?vermilion:gold,5);
                    }
                }
            m.finish=255;
        }

        void Halos()
        {
            var mesh=new Mesh{name="Lantern bloom"};
            var pos=new List<V>();
            var uv=new List<Vector2>();
            var tris=new List<int>();
            foreach(V p in lights)
            {
                int i=pos.Count;
                for(int j=0;j<4;j++)
                {
                    pos.Add(p);
                    uv.Add(new Vector2(j<2?-1:1,j==0 || j==3?-1:1));
                }
                tris.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            mesh.SetVertices(pos);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(tris,0);
            Bounds bounds=mesh.bounds; bounds.Expand(5); mesh.bounds=bounds;
            var glow=new Material(Load<Shader>("Assets/Meadow/Halo.shader")){name="Paper glow"};
            ctx.AddObjectToAsset("glow",glow);
            ctx.AddObjectToAsset("halos",mesh);
            var go=Child("Lantern bloom");
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=glow;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
