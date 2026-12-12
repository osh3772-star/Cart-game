using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        V Meadow(float x,float z) => new V(x,ground+Rise(x),z);

        void Highlands()
        {
            var grass=new InkMesh{finish=186};
            V Point(int x,int z) => Meadow(x,z)-up*.04f;
            for(int x=-300;x<300;x+=2)
                for(int z=-300;z<300;z+=50)
                    grass.Face(Point(x,z),Point(x,z+50),Point(x+2,z+50),Point(x+2,z),green);
            Layer("Ground",grass,true,false);
            Horizon();
            WaterGarden();
            Brook();
            var farm=new InkMesh();
            V house=Meadow(86,-14);
            Cottage(farm,house,-9,false,1.82f);
            foreach(V p in new[]{Meadow(74,0),Meadow(82,6),Meadow(94,4),Meadow(102,-4)})
                Tree(farm,p,R(1.5f,2.2f),true);
            for(int i=0;i<52;i++)
            {
                V p=house+new V((i%2*2-1)*R(4,14),0,R(-13,-8));
                p.y=Floor(p);
                V tip=p+up*R(.39f,.92f);
                farm.Rod(p,tip,.051f,.031f,shadow,5);
                for(int j=0;j<5;j++) farm.Oval(tip+Rad(j*PI*.4f)*.19f,new V(.15f,.13f,.15f),i%3==0?pink:0xFFED72,7,4);
                farm.Oval(tip+up*.08f,V.one*.13f,gold,7,4);
            }
            for(int i=0;i<12;i++)
            {
                V post=Meadow(58+i*4,30);
                farm.Rod(post,post+up*1.46f,.18f,.154f,bark);
                if(i<11)
                    for(int j=0;j<2;j++)
                    {
                        V h=up*(.6f+j*.62f);
                        farm.Beam(post+h,Meadow(62+i*4,30)+h,.14f,.19f,0xCD8A55);
                    }
            }
            Layer("Hill farm",farm);
            var wheat=new InkMesh();
            for(int i=0;i<920;i++)
            {
                V p=Meadow(R(57,102),R(17,29));
                V tip=p+up*R(.95f,1.66f)+V.right*.29f;
                wheat.Rod(p,tip,.046f,.036f,0xD29748,4);
                wheat.finish=144;
                wheat.Oval(tip,new V(.16f,.39f,.16f),i%3==0?0xF1AD30:0xFFDE76,6,4);
                wheat.finish=255;
            }
            Layer("Barley",wheat,false,false);

            var trees=new InkMesh();
            for(int i=0;i<290;i++)
            {
                V p=Meadow(R(-169,171),R(-119,119));
                if(Distance(p)<15 || (Abs(p.x)<126 && Abs(p.z)<47) ||
                   (p.z>20 && p.x>0 && p.x<31)) continue;
                Tree(trees,p,R(.85f,2.1f));
                if(i%3!=0) Shrub(trees,p+Rad(i)*3.6f,R(1.24f,2.47f));
            }
            // Keep the two infields legible from the opposite bank.
            for(int i=0;i<190;i++)
            {
                float s=R(0,len);
                if(s<54 || s>len-54 || Abs(s-272)<53) continue;
                V p=At(s,s<260?-11.8f:11.8f);
                p.y=Floor(p);
                if(Distance(p)>10.8f) Shrub(trees,p,R(.51f,1.79f));
            }
            Layer("Shelter belts",trees);
            var curve=new InkMesh();
            BendFence(curve,72,54,-1,teal);
            BendFence(curve,384,62,1,0xB34C40);
            Layer("Hairpin fences",curve);
        }

        void BendFence(InkMesh m,int start,int count,int side,int paint)
        {
            for(int j=0;j<=count;j++)
            {
                float s=start+j*2.5f;
                V p=At(s,side*10.63f);
                p.y=Floor(p);
                m.Rod(p,p+up*1.55f,.15f,.14f,paint);
                m.Rod(p+up*1.44f,p+up*1.57f,.166f,.166f,cream);
                if(j<count)
                {
                    V next=At(s+2.5f,side*10.63f);
                    next.y=Floor(next);
                    m.Beam(p+up*.82f,next+up*.82f,.13f,.79f,bark);
                    m.Beam(p+up*1.23f,next+up*1.23f,.19f,.13f,gold);
                    V d=(next-p).normalized;
                    V mid=(p+next)*.5f+up*.82f-Right(s)*side*.1f;
                    for(int k=-1;k<=1;k++)
                        for(int v=-1;v<=1;v+=2)
                            m.Beam(mid+d*(k*.66f-.19f)+up*v*.31f,mid+d*(k*.66f+.14f),.096f,.13f,cream);
                }
                if(j%4!=0) continue;
                m.Rod(p+up*1.54f,p+up*3.56f,.066f,.056f,bark);
                V a=p+up*3.48f,b=a+route.Forward(s)*1.46f,c=a-up*.83f;
                m.Triangle(a,b,c,paint);
                m.Triangle(a,c,b,paint);
            }
        }

        void Plume(InkMesh m,V p,float scale)
        {
            for(int i=0;i<8;i++)
            {
                V d=Rad(i*PI/4);
                V tip=p+(up*R(.83f,1.61f)+d*.53f)*scale;
                m.Rod(p,tip,.086f*scale,.016f, i%2==0?0x91B968:0x739D69,4);
                if(i>3) continue;
                m.Rod(tip,tip+up*.43f*scale,.025f,.025f,0xC09357,4);
                m.finish=144;
                m.Oval(tip+up*.47f*scale,new V(.095f,.38f,.12f)*scale,i==1?cream:0xFBE8AD,6,4);
                m.finish=255;
            }
        }

        void Brook()
        {
            var m=new InkMesh();
            V P(float u)
            {
                // Flat water stays below the eastern slope. The last meander runs north.
                float x=-45+65*u;
                float z=x*.83f+16+25*Pow(Max(0,1-u*3),2)+1.26f*Sin(14*u);
                if(u>1){ x=20+2*Sin((u-1)*9); z=32.6f+1.26f*Sin(14)+118*(u-1); }
                return new V(x,surface+.009f,z);
            }
            V Across(float u) => V.Cross(up,P(u+.001f)-P(u-.001f)).normalized;
            V Bank(float u,float sign) => P(u)+Across(u)*sign*(1.96f+.23f*Sin(18*u));
            for(int i=0;i<176;i++)
            {
                float a=i*.01f,b=a+.01f;
                m.finish=102;
                m.Face(Bank(a,-1),Bank(b,-1),Bank(b,1),Bank(a,1),0x8FD0F5);
                m.finish=77;
                m.Disk(P(a)+Across(a)*R(-1.4f,1.4f)+up*.024f,R(.28f,.81f),.079f,0xF4FFFF);
                m.finish=255;
                foreach(int sign in new[]{-1,1})
                {
                    V bank=Bank(a,sign);
                    float r=R(.19f,.62f);
                    if(i%3!=0) m.Oval(bank,new V(r,r*.62f,r*.77f),i%2==0?0xBDAD98:0xEDDCB4);
                    if(i%4==0 && i<128) Plume(m,bank+Across(a)*sign*.46f,R(.6f,1));
                }
            }
            for(int i=0;i<4;i++)
                m.Rod(P(.74f)+Across(.74f)*(i-1.5f)*.97f-up*.1f,
                      P(.74f)+Across(.74f)*(i-1.5f)*.97f+up*.19f,.58f,.49f,0xD3BBA2,9);
            for(int i=0;i<48;i++)
            {
                float a=i*2*PI/48;
                if(i>0 && i<4) continue;
                V p=Pond+new V(26*Cos(a),0,23*Sin(a));
                Plume(m,p,R(.73f,1.42f));
            }
            foreach(V p in new[]{XZ(-89,4),XZ(-56,-21),P(.38f)+V.forward*2.8f})
            {
                m.Rod(p-up*.07f,p+up*.77f,2.16f,1.95f,0xBC9C7E,9);
                m.Rod(p+up*.77f,p+up*1.01f,1.95f,1.53f,0xE6CBA9,9);
            }
            Layer("Reed brook",m);
        }

        void BridgeTrim(InkMesh m)
        {
            foreach(int side in new[]{-1,1})
            {
                for(int j=-48;j<=48;j+=12)
                {
                    V p=At(j,side*6.36f);
                    m.Rod(p,p+up*2.28f,.132f,.104f,0xA74238);
                    m.Rod(p+up*2.24f,p+up*2.39f,.34f,.28f,gold);
                    m.Oval(p+up*2.74f,new V(.34f,.44f,.34f),0xF85E42,12,8);
                    m.Rod(p+up*3.12f,p+up*3.29f,.45f,.07f,teal,10);
                    if(j>=48) continue;
                    V Cable(int k) => At(j+k,side*6.34f,2.27f-.79f*Sin(k*PI/12));
                    for(int k=0;k<12;k++)
                    {
                        m.Beam(Cable(k),Cable(k+1),.054f,.05f,bark);
                        if(k%2==0) continue;
                        V a=Cable(k), b=Cable(k+1), c=(a+b)*.5f-up*.39f;
                        m.Triangle(a,b,c,k%4==1?cream:gold);
                        m.Triangle(b,a,c,k%4==1?cream:gold);
                    }
                }
            }
            foreach(float s in new[]{-49,49,311})
                for(int i=-2;i<=2;i++)
                {
                    float a=s+i*.81f;
                    m.Face(At(a,-5,.027f),At(a+.22f,-5,.027f),At(a+.22f,5,.027f),At(a,5,.027f),0xF2C590);
                }
        }
    }
}
