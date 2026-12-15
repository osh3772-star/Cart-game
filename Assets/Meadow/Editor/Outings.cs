using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        // Distances are measured along the planar spline from the start grid.
        const float gardenDeck=148.95f, northDeck=97.8f, southDeck=402.7f;
        static float Ease(float a,float b,float x) => SmoothStep(0,1,InverseLerp(a,b,x));
        static float GardenHeight(V p)
        {
            // Keep the upper road only one metre above the plain. Cut the lower approach
            // into the meadow so the roof clears both the kart and its chase camera.
            float r=Flat(p-new V(7,0,12)).magnitude;
            float hollow=-2.6f*(1-Ease(16,49,r));
            float hill=1.84f*(1-Ease(4,21,Flat(p-new V(58,0,21)).magnitude));
            float wave=.45f*Sin((p.x+45)*.123f)*Ease(5,31,-p.z)*Ease(5,28,-p.x)*Ease(93,70,-p.x);
            return hollow+hill+wave;
        }

        float DeckOffset(float s) => Picnic ? Abs(s-gardenDeck) : Min(Abs(s-northDeck),Abs(s-southDeck));
        bool OnDeck(float s) => DeckOffset(s)<(Picnic?48:43);
        void OutingProfile(float s,ref V p,out float bank,out int fence)
        {
            float d=DeckOffset(s);
            bank=0;
            fence=OnDeck(s)?1:0;
            if(Picnic)
            {
                p.y=d<49 ? 1-Ease(13,47,d) : GardenHeight(p);
                return;
            }
            p.y=3.6f*(1-Ease(12,44,d));
            // Raise the left edge of the long clockwise bend, then level it before the ramp.
            float roll=Ease(8,38,s)*(1-Ease(51,74,s));
            p.y+=roll*.74f;
            bank=-.098f*roll;
        }

        void Crossings(InkMesh m)
        {
            foreach(float center in Picnic?new[]{gardenDeck}:new[]{northDeck,southDeck})
            {
                int radius=Picnic?48:43;
                int paint=Picnic?0x52A897:0xA44050;
                for(int i=-radius;i<radius;i++)
                {
                    float a=center+i,b=a+1;
                    V Under(float s,float x) => At(s,x,-.26f);
                    m.Face(Under(a,-6.5f),Under(a,6.5f),Under(b,6.5f),Under(b,-6.5f),edgeWood);
                    foreach(int side in new[]{-1,1})
                    {
                        V p=At(a,side*6.19f),q=At(b,side*6.19f);
                        m.Beam(p-up*.096f,q-up*.096f,.46f,.36f,edgeWood);
                        if(Gap((a+b)*.5f,side)) continue;
                        m.Beam(p+up*.34f,q+up*.34f,.13f,.19f,cream);
                        m.Beam(p+up*.78f,q+up*.78f,.22f,.21f,paint);
                        m.Beam(p+up*.91f,q+up*.91f,.25f,.069f,gold);
                        if(i%3!=0) continue;
                        m.Rod(p-up*.16f,p+up*1.08f,.159f,.133f,paint);
                        m.Oval(p+up*1.1f,new V(.203f,.117f,.203f),gold);
                        if(Festival && i%9==0)
                        {
                            m.Rod(p+up*1.1f,p+up*1.62f,.059f,.045f,edgeWood);
                            Lantern(m,p+up*1.84f,.72f,i%2==0);
                        }
                        else if(Picnic && i%6==0) Daisy(m,p+up*1.2f,.43f,i%4==0?pink:cream,-side*Right(a));
                        if(Abs(i)!=12 && Abs(i)!=24 && Abs(i)!=36) continue;
                        V foot=p; foot.y=Floor(p)-.08f;
                        if(Distance(foot+Right(a)*side*.56f)<6.47f || p.y-foot.y<.34f) continue;
                        m.Rod(foot,p,.48f,.34f,edgeWood,10);
                        m.Rod(foot,foot+up*.51f,.69f,.54f,0xB5998E,10);
                        if(p.y-foot.y<1.9f) continue;
                        for(int j=-1;j<=1;j+=2)
                            m.Beam(p-up*1.89f,At(a+j*2.14f,side*6.2f,-.19f),.28f,.36f,paint);
                    }
                }
            }
        }

        const int edgeWood=0x73463D;
        // Flat inlays on both shoulders mark the interval between item rows.
        void VergePattern(InkMesh m)
        {
            for(int k=0;k<48;k++)
            {
                float s=(k+.5f)*len/48;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    if(OnDeck(s)) continue;
                    V P(float x,float z) => At(s+z,sign*6.71f+x,.027f);
                    if(Festival)
                    {
                        for(int j=0;j<3;j++)
                            m.Face(P(-.39f,j*.48f-.81f),P(-.39f,j*.48f-.45f),
                                   P(.39f,j*.48f-.2f),P(.39f,j*.48f-.56f),j==1?cream:0xDE584A);
                        continue;
                    }
                    for(int j=0;j<5;j++)
                    {
                        float a=j*PI*.4f;
                        V u=Rad(a)*.53f, v=V.Cross(up,u)*.38f;
                        V r=u*.65f+v,l=u*.65f-v;
                        m.Face(P(0,0),P(l.x,l.z),P(u.x,u.z),P(r.x,r.z),cream);
                    }
                    m.Face(P(-.16f,0)+up*.006f,P(0,.16f)+up*.006f,P(.16f,0)+up*.006f,P(0,-.16f)+up*.006f,pink);
                }
            }
        }

        void OutingArt()
        {
            var meadow=new InkMesh{finish=186};
            V Turf(int x,int z)
            {
                V p=XZ(x,z); p.y=Floor(p)-.044f; return p;
            }
            int step=Picnic?2:20;
            int bound=Picnic?130:120;
            for(int i=-bound;i<bound;i+=step)
                for(int j=-bound;j<bound;j+=step)
                    meadow.Face(Turf(i,j),Turf(i,j+step),Turf(i+step,j+step),Turf(i+step,j),green);
            for(int j=0;j<4;j++)
            {
                var rot=Quaternion.Euler(0,j*90,0);
                meadow.Face(rot*Turf(-bound,bound),rot*Turf(-320,320),
                            rot*Turf(320,320),rot*Turf(bound,bound),green);
            }
            Layer("Ground",meadow,true,false);
            Horizon();
            if(Picnic) TeaGarden();
            else Fairground();
            Planting();
        }

        static readonly int[] petals={0xF7A8B8,0xFCE38A,0xB9A7E6,0xFFFCF4};
        // Folded petals around a raised disk, oriented toward the track.
        void Daisy(InkMesh m,V p,float radius,int rgb,V normal)
        {
            V n=normal.normalized;
            V x=V.Cross(n,Abs(n.y)>.98f?V.forward:up).normalized;
            V y=V.Cross(n,x);
            int lobes=radius>.7f?7:5;
            for(int i=0;i<lobes;i++)
            {
                float a=2*PI*i/lobes;
                V u=(x*Cos(a)+y*Sin(a))*radius,v=V.Cross(n,u)*.36f;
                V mid=p+u*.61f,tip=p+u+n*radius*.18f;
                V l=mid-v,r=mid+v;
                V b=tip-v*.69f-u*.092f,c=tip+v*.69f-u*.092f;
                m.Face(p,l,b,tip,rgb); m.Face(p,tip,b,l,rgb);
                m.Face(p,tip,c,r,rgb); m.Face(p,r,c,tip,rgb);
            }
            m.Oval(p+n*radius*.099f,V.one*radius*.291f,0xF9AC43,8,4);
        }

        void Stem(InkMesh m,V p,float size,int color,V facing)
        {
            V tip=p+up*size*2.26f+facing*.24f;
            m.Rod(p-up*.09f,tip,.094f*size,.057f*size,shadow,6);
            for(int i=-1;i<=1;i+=2)
            {
                V leaf=V.Cross(facing,up)*size*i;
                V a=p+up*size*(i==1?.6f:1.1f);
                V b=a+leaf*.82f+up*size*.47f, v=facing*size*.25f;
                m.Face(a,b-v,b+leaf*.41f,b+v,i<0?0x6EBE77:0x87C755);
                m.Face(a,b+v,b+leaf*.41f,b-v,green);
            }
            Daisy(m,tip,size,color,facing+up*.35f);
        }

        V PlantAt(float x,float z)
        {
            V p=XZ(x,z); p.y=Floor(p); return p;
        }

        void Planting()
        {
            // Minimum-spacing scatter. Keep the middle of each loop open for the hero props.
            var trees=new InkMesh();
            var sites=new List<V>();
            for(int i=0;i<(Picnic?470:290);i++)
            {
                V p=PlantAt(R(-143,143),R(-129,129));
                if((Abs(p.x)<(Picnic?102:67) && Abs(p.z)<(Picnic?66:73)) ||
                   Distance(p)<14 || sites.Exists(q=>(p-q).sqrMagnitude<72)) continue;
                sites.Add(p);
                Tree(trees,p,R(.8f,1.82f));
                if(i%3==0) Shrub(trees,p+Rad(i)*2.68f,R(.92f,1.96f));
            }
            Layer("Spring trees",trees);
            var shrubs=new InkMesh();
            var patches=new Dictionary<Vector2Int,InkMesh>();
            for(int i=0;i<(Picnic?1150:295);i++)
            {
                float s=R(0,len);
                int sign=i%2==0?-1:1;
                V p=At(s,sign*R(9.89f,Picnic?21:14));
                if(Picnic && Abs(p.x+51)<34 && Abs(p.z-16)<18) continue;
                if(Festival && (p.x< -46 || (Abs(p.x-25)<14 && Abs(p.z-26)<13))) continue;
                if(Distance(p)<9.75f) continue;
                p.y=Floor(p);
                if(i%8==0) Shrub(shrubs,p,R(.61f,1.63f));
                var cell=new Vector2Int(FloorToInt(p.x/38),FloorToInt(p.z/38));
                if(!patches.TryGetValue(cell,out var m)) patches[cell]=m=new InkMesh();
                int col=petals[(FloorToInt(s/13)+(sign<0?2:0))%4];
                for(int j=0;j<9;j++)
                {
                    V q=p+Rad(j*2.4f)*R(.16f,2.28f);
                    if(Distance(q)<9.43f) continue;
                    q.y=Floor(q)-.08f;
                    float h=R(.34f,.85f), w=h*R(.38f,.66f);
                    V tip=q+up*h;
                    for(int k=0;k<3;k++)
                    {
                        V v=Rad(k*2.094f+j)*w;
                        V a=V.Cross(v,up)*.27f,b=tip+v*.71f;
                        m.Triangle(q-a,q+a,b,0x6EAB58);
                        m.Triangle(q+a,q-a,b,green);
                    }
                    // Two-sided cupped blossoms use a small per-cell mesh for culling.
                    int rgb=j%3==0?petals[rng.Next(4)]:col;
                    V norm=(up-Right(s)*sign*1.24f).normalized;
                    V x=Flat(route.Forward(s)).normalized*w,y=V.Cross(norm,x);
                    for(int k=0;k<5;k++)
                    {
                        float a=k*PI*.4f;
                        V v=x*Cos(a)+y*Sin(a),side=V.Cross(norm,v)*.44f;
                        V l=tip+v*.67f-side, r=tip+v*.67f+side, t=tip+v+norm*w*.21f;
                        m.Face(tip,l,t,r,rgb); m.Face(tip,r,t,l,rgb);
                    }
                    V center=tip+norm*w*.15f;
                    m.Face(center-x*.3f,center-y*.3f,center+x*.3f,center+y*.3f,0xFFA92F);
                }
            }
            Layer("Hedges",shrubs);
            foreach(var patch in patches)
                Layer($"Blossoms {patch.Key.x} {patch.Key.y}",patch.Value,false,false);
        }
    }
}
