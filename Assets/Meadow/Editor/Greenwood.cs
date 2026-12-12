using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        static readonly V clearing=new V(-13,0,-5), pool=new V(22,0,-1.5f);
        static bool WoodTunnel(float s) => (s>=11 && s<=77) || (s>=115 && s<=158)
            || (s>=224 && s<=247) || (s>=340 && s<=399) || (s>=441 && s<=461);

        void Greenwood()
        {
            var grass=new InkMesh{finish=186};
            const int size=152;
            var row=new V[2*size+1];
            for(int z=-size;z<=size;z+=2)
            {
                V last=default,previous=default;
                for(int x=-size;x<=size;x+=2)
                {
                    V point=PlantAt(x,z)-up*.076f, above=row[x+size];
                    if(z>-size && x>-size) grass.Face(previous,last,point,above,green);
                    row[x+size]=point;
                    previous=above; last=point;
                }
            }
            Layer("Ground",grass,true,false);
            var hills=new InkMesh{finish=25};
            for(int i=-4;i<=4;i++)
            {
                V p=XZ(i*38,165);
                hills.Oval(p,new V(44,29+9*Cos(i*3.39f),35),i%2==0?0x9598B0:0x6FA8B8,19,10);
            }
            for(int j=0;j<4;j++)
            {
                V p=Rad(j*PI*.5f+.36f)*154+up*(46+Cos(j)*9);
                for(int i=-2;i<=2;i++)
                    hills.Oval(p+Rad(j*PI*.5f+1.93f)*i*13,new V(16,12-Abs(i)*3,15),0xF1F8F6,12,7);
            }
            Layer("Faint ridges",hills,false,false);
            Lodge();
            WoodlandWater();
            BeechGrove();
            Understory();
            TrailDetails();
        }

        void Lodge()
        {
            var m=new InkMesh();
            var rot=Quaternion.Euler(0,157,0);
            V p=PlantAt(clearing.x,clearing.z)-up*.11f;
            Model(m,"Hearthwood",p,rot,1);
            V Seat(float x,float z) => p+rot*new V(x,.009f,z);
            Model(m,"LogTable",Seat(.52f,-9.49f),rot*Quaternion.Euler(0,17,0),1);
            Model(m,"Toadstools",Seat(-5.97f,-5.17f),rot,1.18f);
            Model(m,"Toadstools",Seat(6.65f,-3.52f),rot*Quaternion.Euler(0,109,0),1.45f,0x71BEE5);
            Layer("Open trunk lodge",m);
            var rim=new InkMesh();
            for(int i=0;i<20;i++)
            {
                float a=.19f+i*PI*.1f;
                V q=clearing+Rad(a)*R(11.1f,16.5f);
                q.y=Floor(q);
                Shrub(rim,q,R(.61f,1.49f));
                for(int j=0;j<4;j++)
                {
                    V stem=q+Rad(j*2.4f)*1.3f;
                    stem.y=Floor(stem)-.08f;
                    Stem(rim,stem,R(.27f,.51f),petals[(i+j)%4],Rad(a));
                }
            }
            Layer("Lodge border",rim);
        }

        void WoodlandWater()
        {
            var m=new InkMesh();
            V p=pool+up*surface;
            m.Disk(p-up*.041f,12.76f,8.46f,0xEACFA5,72);
            m.finish=102;
            m.Disk(p,12,7.86f,0x8FD0F5,72);
            m.finish=77;
            for(int i=0;i<41;i++)
            {
                float a=i*2.4f,r=R(.11f,.89f);
                V q=p+new V(12*Cos(a)*r,.019f,7.86f*Sin(a)*r);
                m.Disk(q,R(.31f,1.22f),R(.05f,.11f),0xF1FFED,10);
            }
            m.finish=255;
            for(int i=0;i<8;i++)
            {
                float a=i*PI*.25f+.12f;
                V q=p+new V(12*Cos(a),0,7.89f*Sin(a));
                m.Oval(q,new V(1.59f,.87f,1.33f)*R(.7f,1.19f),i%2==0?0xAE9691:0xC5B8A4,12,7);
                for(int j=0;j<12;j++)
                {
                    V root=q+Rad(a)*1.84f+Rad(j)*.87f;
                    m.Rod(root-up*.16f,root+up*R(.74f,1.61f)+Rad(j)*.4f,.11f,.012f,0x6EA368,5);
                }
            }
            for(int i=0;i<4;i++)
            {
                float a=i*PI*.5f+.62f;
                V q=p+new V(7.73f*Cos(a),.054f,4*Sin(a));
                m.Disk(q,1.9f,1.73f,i%2==0?0x99CA71:0x65AF79,28,a,.51f);
                if(i!=0) continue;
                for(int j=0;j<9;j++)
                {
                    V b=q+Rad(j*2*PI/9)*.51f+up*.34f;
                    m.Oval(b,new V(.31f,.54f,.31f),j%2==0?0xFF84A7:0xFFD6C9,9,6);
                }
                m.Oval(q+up*.57f,V.one*.32f,gold);
            }
            Layer("Lily hollow",m);
        }

        void BeechGrove()
        {
            var outer=new InkMesh();
            for(int i=0;i<185;i++)
            {
                V p=Rad(i*2.4f)*R(93,147);
                if(Distance(p)<18) continue;
                p.y=Floor(p)-.21f;
                float h=R(10,27);
                outer.Rod(p-up*3,p+up*h,1.44f,.93f,0xB18A71,7);
                outer.Oval(p+up*h,new V(10,6.4f,9),i%2==0?0x458765:0x599B74);
                outer.Oval(p+up*(h*.48f),new V(5.76f,4.88f,5.21f),0x72A37E);
            }
            Layer("Distant trunks",outer,false,false);
            var planted=new List<V>();
            for(int k=0;k<8;k++)
            {
                var stems=new InkMesh();
                var crowns=new InkMesh{finish=144};
                for(int j=0;j<32;j++)
                {
                    float s=(k+(j/2+R(.08f,.88f))/16f)*len/8;
                    int side=j%2==0?-1:1;
                    bool tunnel=WoodTunnel(s), inner=side<0;
                    if(!tunnel && inner && (s<224 || s>408 || (s>268 && s<340))) continue;
                    if(!tunnel && j%3==0) continue;
                    V p=At(s,side*(tunnel?R(10.8f,14.3f):R(15.5f,23)));
                    if(Distance(p)<10.35f || Flat(p-pool).magnitude<15 ||
                       Flat(p-clearing).magnitude<19 || planted.Exists(q=>Flat(q-p).sqrMagnitude<28)) continue;
                    planted.Add(p);
                    p.y=Floor(p)-.17f;
                    float h=R(11.6f,16.72f),w=R(.91f,1.58f);
                    int c=j%3==0?0xB87C5E:j%3==1?0xCF9475:0xDFB194;
                    V axis=-Right(s)*side;
                    V top=p+up*h+axis*(tunnel?3.2f:1.56f);
                    V elbow=p+up*(h*.56f);
                    stems.Rod(p-up*.68f,elbow,w*1.26f,w*.77f,c,11);
                    stems.Rod(elbow-up*.16f,top,w*.79f,w*.55f,c,9);
                    for(int l=0;l<6;l++)
                    {
                        V dir=Rad(l*PI/3+j);
                        stems.Rod(p+dir*2.3f-up*.2f,p+up*2.78f,.31f,.71f,c,6);
                        V end=top+dir*4.71f-up*.81f;
                        stems.Rod(elbow+up*1.77f,end,.48f,.23f,c,6);
                        crowns.Oval(end,new V(4.21f,3.44f,4.43f),(j+l)%3==0?0x6AB36F:0x4B925F,9,5);
                    }
                    crowns.Oval(top+up*1.8f,new V(6.45f,4.41f,6.23f),0x80BC72,10,6);
                    if(!tunnel) continue;
                    V tip=top+axis*6.73f-up*1.08f;
                    stems.Rod(top-up*2.28f,tip,.61f,.26f,c);
                    for(int l=-1;l<=1;l++)
                        crowns.Oval(tip+Flat(route.Forward(s))*l*3.17f,new V(4.72f,2.8f,4.69f),
                            l==0?0x64A95D:0x458B62);
                    V a=tip;
                    for(int l=1;l<=9;l++)
                    {
                        V b=tip+axis*Sin(l*.59f)*.36f-up*l*.47f;
                        stems.Rod(a,b,.066f,.059f,0x45815B,5);
                        stems.Oval(b+axis*.181f*(l%2==0?1:-1),new V(.29f,.36f,.24f),
                            l%2==0?0x69AE70:0x85C678,7,4);
                        a=b;
                    }
                }
                Layer("Beeches "+k,stems);
                Layer("Canopy "+k,crowns);
            }
        }

        void TrailDetails()
        {
            var m=new InkMesh();
            // Bracken and fallen branches beyond the kerb. The two inward views stay open.
            for(int i=0;i<70;i++)
            {
                float s=(i+.31f)*len/70;
                int side=i%2==0?1:-1;
                if(side<0 && ((s>175 && s<225) || (s>294 && s<338))) continue;
                float edge=side*(TrailWidth(s)+1.93f);
                V p=At(s,edge);
                p.y=Floor(p)-.081f;
                if(i%4==0)
                {
                    V end=At(s+3.52f,edge+.19f);
                    end.y=Floor(end)+.37f;
                    V axis=(end-p).normalized;
                    m.Rod(p+up*.5f,end,.46f,.39f,0x8F5944,10);
                    m.Rod(p+up*.5f-axis*.05f,p+up*.5f,.36f,.36f,0xEFBD7C,10);
                    m.Rod(p+up*.5f-axis*.069f,p+up*.5f-axis*.05f,.18f,.18f,0xC88958,9);
                }
                for(int j=0;j<4;j++)
                {
                    V root=p+Rad(j*1.57f)*.44f;
                    root.y=Floor(root)-.06f;
                    for(int k=0;k<7;k++)
                    {
                        V v=Rad(k*PI*2/7+j*.58f)*R(.49f,1.18f),w=V.Cross(v,up)*.24f;
                        V mid=root+v*.53f+up*.62f,tip=root+v+up*R(.51f,1.46f);
                        V l=mid-w,r=mid+w;
                        m.Face(root,l,tip,r,k%2==0?0x6CBA71:0x469674);
                        m.Face(root,r,tip,l,0x8FCC61);
                    }
                }
                if(i%3==0 || !WoodTunnel(s)) continue;
                for(int j=0;j<4;j++)
                {
                    V a=At(s+j*.52f,edge+.26f*Sin(j));
                    a.y=Floor(a);
                    Stem(m,a,R(.36f,.69f),petals[(i+j/2)%4],-side*Right(s));
                }
            }
            // Paired dots of yellow on both sides of the entry to a choke point.
            foreach(int start in new[]{69,343})
                for(int j=0;j<3;j++)
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float a=start+j*3.81f;
                        V p=At(a,(TrailWidth(a)+.54f)*sign);
                        m.Rod(p,p+up*1.48f,.094f,.079f,edgeWood);
                        Daisy(m,p+up*1.62f,.52f,gold,-route.Forward(a));
                    }
            Layer("Fallen logs and bracken",m);
        }

        void Understory()
        {
            for(int k=0;k<8;k++)
            {
                var m=new InkMesh();
                for(int i=0;i<128;i++)
                {
                    float s=(k+R(0,1))*len/8;
                    int sign=i%2==0?1:-1;
                    float span=TrailWidth(s);
                    V p=At(s,sign*R(span+2.49f,span+7.36f));
                    if(Distance(p)<span+2.32f || Flat(p-pool).magnitude<13) continue;
                    if(sign==-1 && ((s>178 && s<224) || (s>303 && s<335))) continue;
                    p.y=Floor(p)-.13f;
                    if(i%4==0) Shrub(m,p,R(.81f,WoodTunnel(s)?1.47f:1.21f));
                    for(int j=0;j<6;j++)
                    {
                        V a=p+Rad(j*2.39f)*R(.2f,1.27f);
                        a.y=Floor(a)-.11f;
                        float h=R(.35f,1.16f);
                        for(int l=0;l<4;l++)
                        {
                            V dir=Rad(l*PI*.5f+j)*h;
                            V tip=a+dir*.68f+up*h;
                            V mid=a+dir*.41f+up*h*.68f,v=V.Cross(dir,up)*.19f;
                            m.Face(a,mid-v,tip,mid+v,l%2==0?0x78B34F:0x4D9C59);
                            m.Face(a,mid+v,tip,mid-v,0x91BD61);
                        }
                        if(j==1) Daisy(m,a+up*(h*.92f),.29f,petals[i%4],up-Right(s)*sign);
                    }
                }
                Layer("Ferns "+k,m,false,false);
            }
        }
    }
}
