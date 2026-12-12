using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        V Pond => Valley?XZ(-65,0):Lake?XZ(-3,19):XZ(60,2);
        float Rx => Valley?25:Lake?41:23;
        float Rz => Valley?22:Lake?34:19;
        const float surface=-.291f;

        void LandscapeArt()
        {
            var grass=new InkMesh{finish=186};
            for(int x=-300;x<300;x+=60)
                for(int z=-300;z<300;z+=60)
                    grass.Face(XZ(x,z)-up*.037f,XZ(x,z+60)-up*.037f,XZ(x+60,z+60)-up*.037f,
                               XZ(x+60,z)-up*.037f,0xC0DF93);
            Layer("Ground",grass,true,false);
            Horizon();
            var houses=new InkMesh();
            if(Lake)
            {
                Cottage(houses,XZ(-73,23),-90,true);
                Cottage(houses,XZ(-73,4),-90,false);
                Cottage(houses,XZ(-73,-15),-90,true);
            }
            else Cottage(houses,XZ(-64,8),-18,false,1.45f);
            Layer("Village",houses);
            WaterGarden();
            Grove();
            if(!Lake) Harvest();
        }

        void Cottage(InkMesh art,V origin,float angle,bool tiled,float scale=1.13f)
        {
            origin.y-=.045f;
            var rot=Quaternion.Euler(0,angle,0);
            Model(art,tiled?"Apricot":"Straw",origin,rot,scale);
            for(int i=0;i<(Festival?3:Valley?5:Lake?4:9);i++)
            {
                V p=origin+rot*new V(.48f*Sin(i*1.7f),.037f,-3.9f*scale-1.18f*i);
                art.Oval(p,new V(R(.8f,1.05f),.096f,.49f),i%2==0?0xE7CEB2:0xC8B7AA);
            }
            if(Festival) return; // The two stalls flank the path instead of shrubs.
            for(int sign=-1;sign<=1;sign+=2)
                for(int i=0;i<3;i++) Shrub(art,origin+rot*new V(sign*(4.7f*scale+i),0,-3.7f),1.42f);
        }

        void Model(InkMesh art,string asset,V origin,Quaternion rot,float scale,int tint=0)
        {
            string path="Assets/Meadow/"+asset+".bytes";
            ctx.DependsOnSourceAsset(path);
            using(var f=new BinaryReader(File.OpenRead(path)))
            {
                var v=new V[f.ReadInt32()];
                int count=f.ReadInt32();
                for(int i=0;i<v.Length;i++) v[i]=origin+rot*new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle())*scale;
                for(int i=0;i<count;i++)
                {
                    int a=f.ReadUInt16(),b=f.ReadUInt16(),c=f.ReadUInt16(),rgb=f.ReadInt32();
                    art.Triangle(v[a],v[b],v[c],tint!=0 && (rgb==0xF58482 || (asset=="Toadstools" && rgb==0xF7A8B8))?tint:rgb);
                }
            }
        }

        // Planted rows and split rails distinguish the two straight runs in the west.
        void Harvest()
        {
            var fence=new InkMesh();
            var grain=new InkMesh();
            for(int k=0;k<2;k++)
            {
                float start=len*(k==0?.56f:.79f);
                float end=start+(k==0?45:42);
                V Edge(float s,float x)
                {
                    V p=At(s,-x); p.y=ground-.05f; return p;
                }
                for(float s=start;s<end;s+=3)
                {
                    V a=Edge(s,11), b=Edge(s+3,11);
                    fence.Rod(a,a+up*1.42f,.16f,.14f,bark);
                    fence.Rod(a+up*1.33f,a+up*1.49f,.18f,.11f,cream);
                    for(int j=0;j<2;j++)
                    {
                        V h=up*(.54f+.55f*j);
                        fence.Beam(a+h,b+h,.14f,.21f,0xC18B60);
                    }
                    for(int j=0;j<40;j++)
                    {
                        V stalk=Edge(s+R(0,3),R(11.7f,20));
                        V tip=stalk+up*R(.58f,1.18f)+V.right*.21f;
                        grain.Rod(stalk,tip,.032f,.023f,0xD3A04B,4);
                        grain.Oval(tip,new V(.109f,.24f,.102f),j%3==0?0xF4B238:0xFADA74,6,4);
                    }
                }
                V last=Edge(end,11);
                fence.Rod(last,last+up*1.42f,.16f,.14f,bark);
            }
            Layer("Paddock",fence);
            Layer("Golden fields",grain,false,false);
        }

        void Horizon()
        {
            bool evening=Festival || Ranch;
            var art=new InkMesh{finish=25};
            // Overlapping rounded ridges. Snow follows the high peak, never the foothills.
            for(int j=0;j<3;j++)
                for(int i=0;i<21;i++)
                {
                    V p=Rad((i+j*.46f)*2*PI/21)*(300-j*45);
                    float h=j==0?R(52,79):j==1?R(27,47):R(11,22);
                    int c=evening?(j==0?0xA481AB:j==1?0x966D92:0x826583):
                        j==0?0x9598B0:j==1?0x6FA8B8:0x88BEA1;
                    if(j==0 && i==(evening?8:4)) h=101;
                    if(evening && j>0) h*=.77f;
                    art.Oval(p-up*8,new V(R(53,75),h,R(48,68)),c,24,16);
                    if(h>90) art.Oval(p+up*76,new V(32,18,32),cream,22,12);
                }
            for(int j=0;j<26;j++)
            {
                V p=Rad(j*2*PI/26)*360+up*(evening?R(70,125):R(77,176));
                float w=evening?R(12,24):R(16,37);
                art.Oval(p,new V(w*2.3f,w*.39f,w*1.75f),evening?0xF4B3B8:0xE1F5F9,16,8);
                for(int k=0;k<6;k++)
                    art.Oval(p+Rad(k*PI/3)*w*1.1f+up*w*.32f,new V(w,w*R(.48f,1.1f),w),evening?0xFEE3E1:0xFFFEF4,14,9);
                art.Oval(p+up*w*.91f,new V(w*1.04f,w*.94f,w),evening?0xFEE3E1:0xFFFFFC,14,8);
            }
            Layer("Clouds and folds",art,false,false);
        }

        void WaterGarden()
        {
            var m=new InkMesh();
            V p=Pond; p.y=surface;
            if(Lake) m.Disk(p+new V(22,-.018f,-2),22,29,0xF5DCAB,64);
            m.finish=102;
            m.Disk(p,Rx,Rz,0x8FD0F5,112);
            m.finish=255;
            for(int i=0;i<130;i++)
            {
                float a=i*PI/65;
                V edge=p+new V(Rx*Cos(a),0,Rz*Sin(a));
                if(Lake && i>=103)
                {
                    m.Oval(edge+Rad(a)*1.42f,new V(.87f,.135f,.67f),i%2==0?0xDBBB9C:0xF0D6B4,14,6);
                    continue;
                }
                if(i%4==0 || (Valley && i<6)) continue;
                float k=R(.32f,1.14f);
                m.Oval(edge,new V(k,k*.47f,k*.89f),i%3==0?0xB0A6A3:0xDED0B4,9);
                if(i%3==0)
                    for(int j=0;j<6;j++)
                    {
                        V root=edge+Rad(j)*.73f;
                        m.Rod(root,root+Rad(j)*.26f+up*R(.35f,1.35f),.09f,.016f,0x81B374,5);
                    }
            }
            for(int i=0;i<(Lake?160:64);i++)
            {
                float a=R(0,PI*2),r=R(.52f,.96f);
                V pad=p+new V(Rx*Cos(a)*r,.038f,Rz*Sin(a)*r);
                float w=R(.43f,1.18f);
                m.Disk(pad,w,w*.91f,i%2==0?0x84BB78:0xA7D581,16,a,.49f);
                if(i%4>0) continue;
                for(int j=0;j<7;j++)
                {
                    V tip=pad+Rad(j*2*PI/7)*.31f+up*.21f;
                    m.Oval(tip,new V(.19f,.26f+.084f*Sin(j),.18f),j%2==0?0xFF92B0:0xFFD4DA,7);
                }
                m.Oval(pad+up*.38f,new V(.18f,.17f,.18f),gold);
            }
            m.finish=77;
            for(int i=0;i<(Lake?180:62);i++)
            {
                float a=R(0,PI*2),r=R(.05f,.91f);
                V glint=p+new V(Rx*Cos(a)*r,.021f,Rz*Sin(a)*r);
                m.Disk(glint,R(.43f,1.78f),R(.04f,.17f),0xF3FFFF);
            }
            m.finish=255;
            if(Lake)
            {
                m.Oval(p-up*.82f,new V(11.8f,1.39f,11.8f),0xF8DC9B,36,14);
                m.Oval(p-up*.42f,new V(10.27f,1.65f,10.27f),0xB9D67C,36,14);
                Tree(m,p+up*1.04f,2.35f,true);
                for(int i=0;i<19;i++) Shrub(m,p+Rad(i*2.4f)*R(5,8)+up*.47f,R(.65f,1.52f));
            }
            Layer("Lotus garden",m);
        }

        void Tree(InkMesh m,V p,float k,bool hero=false)
        {
            m.finish=255;
            if(!hero)
            {
                V shade=p-up*.014f;
                m.Disk(shade,2.3f*k,1.7f*k,0x9CC67D,16);
                m.Disk(shade+up*.009f,1.4f*k,1.2f*k,0x85B270,14);
            }
            m.Rod(p-up*.07f,p+up*(4.6f*k),.59f*k,.34f*k,0xC88F68,10);
            for(int j=0;j<4;j++)
            {
                V r=Rad(j*1.57f+.68f);
                m.Rod(p+up*2.31f*k,p+(up*4.6f+r*1.82f)*k,.25f*k,.14f*k,0xC88F68);
                m.Rod(p+up*.91f*k,p+r*.89f*k-up*.05f,.28f*k,.14f*k,0xC88F68);
            }
            int leaves=rng.Next(3);
            int light=leaves==0?0xB4D875:leaves==1?0x8BD89E:0x9CD888;
            int mid=leaves==0?0x87BD6C:leaves==1?0x68BF96:0x77B96D;
            V top=p+up*5.3f*k;
            m.finish=144;
            for(int i=0;i<7;i++)
            {
                V d=Rad(i*PI*2/7);
                m.Oval(top+(d*1.66f-up*R(.23f,.83f))*k,new V(1.7f,1.54f,1.7f)*k,mid,hero?14:8,hero?9:5);
            }
            for(int j=0;j<4;j++)
                m.Oval(top+(Rad(j*1.57f)*1.13f+up*.73f)*k,new V(1.88f,1.78f,1.88f)*k,light,hero?16:9,hero?10:6);
            m.Oval(top+up*k*1.73f,new V(1.97f,1.54f,1.95f)*k,light,12,7);
            m.finish=255;
        }

        void Shrub(InkMesh m,V p,float size)
        {
            m.Oval(p+up*.49f*size,new V(size,.89f*size,size),0x72AE69);
            for(int i=0;i<4;i++)
                m.Oval(p+(Rad(i*1.57f)*.67f+up*.32f)*size,new V(.71f,.63f,.71f)*size,green,7,4);
        }

        bool Reserved(V p)
        {
            V d=p-Pond;
            bool house=Lake?(p.x< -60 && p.x> -83 && Abs(p.z-3)<32):
                (Abs(p.x+64)<18 && Abs(p.z)<19);
            return house || Pow(d.x/(Rx+3),2)+Pow(d.z/(Rz+3),2)<1;
        }

        void Grove()
        {
            var trees=new InkMesh();
            var cells=new Dictionary<Vector2Int,InkMesh>();
            InkMesh Patch(V p)
            {
                var cell=new Vector2Int(FloorToInt(p.x/44),FloorToInt(p.z/44));
                if(!cells.TryGetValue(cell,out var patch)) cells[cell]=patch=new InkMesh();
                return patch;
            }
            var bloom=new[]{pink,0xFFF9EB,0xFCE38A,0xB9A7E6};
            // Leave a driveable shoulder. Trees have a wider setback than groundcover.
            for(int i=0;i<340;i++)
            {
                V p=XZ(R(-138,138),R(-129,129));
                if(p.sqrMagnitude>138*138) continue;
                if(Reserved(p)) continue;
                float d=Distance(p);
                if(d<14 || (d>46 && i%2==0)) continue;
                Tree(trees,p,R(.69f,1.62f));
                if(i%2==0) Shrub(trees,p+Rad(i)*2.6f,R(.89f,1.9f));
            }
            if(!Lake) Tree(trees,XZ(-40,9),1.86f,true);
            if(Lake)
            {
                for(int i=-2;i<=3;i++)
                {
                    V p=XZ(-67.6f,i*11+3);
                    trees.Rod(p-up*.05f,p+up*3.3f,.115f,.096f,bark);
                    trees.Beam(p+up*3.22f,p+up*3.22f+V.right*1.16f,.12f,.13f,bark);
                    V bulb=p+V.right*.87f+up*2.58f;
                    trees.Rod(bulb,bulb+up*.65f,.048f,.048f,bark);
                    trees.Oval(bulb,new V(.43f,.54f,.43f),0xEE5940,12,8);
                    trees.Rod(bulb-up*.58f,bulb-up*.46f,.24f,.24f,ink);
                    trees.Rod(bulb-up*.88f,bulb-up*.5f,.068f,.065f,gold);
                }
            }
            for(int i=0;i<710;i++)
            {
                float s=R(0,len);
                V p=At(s,(i%2==0?1:-1)*R(9.9f,19.7f)); p.y=ground;
                if(Reserved(p) || Distance(p)<9.8f) continue;
                if(i%6==0) Shrub(trees,p,R(.61f,1.57f));
                var field=Patch(p);
                int c=bloom[rng.Next(4)];
                for(int j=0;j<8;j++)
                {
                    V a=p+Rad(R(0,6.28f))*R(.1f,1.5f)-up*.048f;
                    float h=R(.16f,.52f);
                    V tip=a+up*h;
                    // A folded leaf and a cupped corolla, with no buried sphere faces.
                    for(int leaf=0;leaf<3;leaf++)
                    {
                        V edge=Rad(i+j+leaf*2.0944f)*.071f;
                        V end=leaf==0?tip:tip+edge*3.6f;
                        V across=V.Cross(edge,up);
                        field.Triangle(a-across,a+across,end,0x75AF5B);
                        field.Triangle(a+across,a-across,end,0x8AB957);
                    }
                    if(j>3) continue;
                    for(int b=0;b<5;b++)
                    {
                        V d=Rad(b*PI*.4f);
                        V center=tip+d*.145f+up*.064f;
                        V edge=V.Cross(d,up)*.084f;
                        V end=center+d*.069f+up*.035f;
                        field.Face(tip,center-edge,end,center+edge,c);
                        field.Face(tip,center+edge,end,center-edge,c);
                    }
                    field.Oval(tip+up*.044f,new V(.074f,.055f,.074f),gold,5,3);
                }
            }
            Layer("Orchard",trees);
            foreach(var pair in cells)
                Layer($"Wildflowers {pair.Key.x} {pair.Key.y}",pair.Value,false,false);
        }
    }
}
