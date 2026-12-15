using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class Landscape
    {
        void PetalWalk()
        {
            var grove=new InkMesh();
            var breeze=new InkMesh{finish=121};
            foreach(var p in new[]{PlantAt(-62,-11),PlantAt(-46,-13),PlantAt(-35,-20),
                            PlantAt(55,-33),PlantAt(68,-32),PlantAt(81,-25),PlantAt(96,-13),
                            PlantAt(-15,58),PlantAt(-36,66),PlantAt(-55,68),PlantAt(-91,72)})
            {
                if(Distance(p)<13.7f) continue;
                float k=R(1,1.54f);
                V crown=p+up*5.9f*k;
                grove.Rod(p-up*.14f,crown,.53f*k,.28f*k,0xAF7558,10);
                for(int i=0;i<7;i++)
                {
                    V d=Rad(i*2*PI/7);
                    V q=crown+(d*2.24f-up*R(.21f,1.26f))*k;
                    grove.Rod(p+up*2.34f*k,q,.26f*k,.115f*k,bark);
                    grove.finish=144;
                    grove.Oval(q,new V(2.2f,1.9f,2.2f)*k,i%2==0?0xFFBACA:0xF7A8B8,13,8);
                    grove.finish=255;
                }
                grove.Oval(crown+up*k,new V(3.23f,2.6f,3.24f)*k,0xFFCFD7,14,9);
                for(int i=0;i<86;i++)
                {
                    V q=p+Rad(i*2.4f)*R(1,9)+up*R(.51f,k*5.44f);
                    V v=Rad(i)*R(.071f,.159f), w=V.Cross(v,up)*.46f+up*R(-.079f,.079f);
                    breeze.Face(q-v,q+w,q+v,q-w,i%2==0?pink:cream);
                    breeze.Face(q-v,q-w,q+v,q+w,i%2==0?pink:cream);
                }
            }
            Layer("Spring canopies",grove);
            Layer("Petals",breeze,false,false);
        }

        void TeaGarden()
        {
            var pond=new InkMesh();
            V water=PlantAt(-47,13)+up*.049f;
            pond.Disk(water-up*.031f,16.8f,12.77f,0xF0D5A1,80);
            pond.finish=102;
            // A deeper apron shows past the surface sheet, then broken
            // ripple rings grade the water from dark centre to bright rim.
            pond.Disk(water-up*.016f,16.45f,12.45f,0x62B6E8,80);
            pond.Disk(water,16,12,0x8FD0F5,80);
            void WaveRing(float r0,float r1,int rgb,int skip)
            {
                for(int j=0;j<48;j++)
                {
                    if(j%7==skip) continue;
                    float a0=j*PI/24, a1=(j+1)*PI/24;
                    V RingP(float r,float a)=>water+up*.015f+new V(16*r*Cos(a),0,12*r*Sin(a));
                    pond.Face(RingP(r0,a0),RingP(r0,a1),RingP(r1,a1),RingP(r1,a0),rgb);
                }
            }
            WaveRing(.24f,.30f,0x55B4E2,3);
            WaveRing(.46f,.52f,0x6FC0E9,5);
            WaveRing(.68f,.74f,0x8CCFEE,2);
            WaveRing(.88f,.95f,0xAEDEF6,4);
            pond.finish=77;
            for(int i=0;i<65;i++)
            {
                float a=i*2.4f,r=R(.07f,.87f);
                pond.Disk(water+new V(16*r*Cos(a),.024f,12*r*Sin(a)),R(.42f,1.57f),.088f,0xF1FFFF);
            }
            pond.finish=255;
            for(int i=0;i<8;i++)
            {
                float a=i*PI/4;
                V p=water+new V(16*Cos(a),0,12*Sin(a));
                pond.Oval(p,new V(1.35f,.79f,1.18f),i%2==0?0xB8A7A5:0xCEC1AA,12,6);
                for(int j=0;j<5;j++) pond.Rod(p+Rad(j)*1.11f,p+Rad(j)*1.47f+up*R(.44f,1.46f),.115f,.014f,0x83AC57,5);
            }
            for(int i=0;i<4;i++)
            {
                float a=i*1.62f+.37f;
                V p=water+new V(10*Cos(a),.065f,7*Sin(a));
                pond.Disk(p,2,1.66f,i%2==0?0x78BC74:0xAFD979,21,a,.46f);
                if(i==1) continue;
                for(int j=0;j<9;j++)
                    pond.Oval(p+Rad(j*PI*2/9)*.58f+up*.33f,new V(.36f,.63f,.31f),j%2==0?0xFF92B6:0xFFD4DE);
                pond.Oval(p+up*.8f,V.one*.38f,gold);
            }
            for(int i=0;i<7;i++)
            {
                float a=PI+i*.194f+.06f;
                V p=water+new V(19.45f*Cos(a),-.09f,15.37f*Sin(a));
                pond.Rod(p,p+up*.19f,1.07f,.98f,0xC6B4A6,10);
            }
            Layer("Four lily pads",pond);
            var picnic=new InkMesh();
            V table=PlantAt(-70,17)-up*.045f;
            var rot=Quaternion.Euler(0,72,0);
            const float scale=1.79f;
            Model(picnic,"Picnic",table,rot,scale);
            // A pair of steam curls over the cup. The shader sways just the wisps.
            picnic.finish=128;
            V Steam(float u,int j) => table+rot*new V(-.81f+Sin(u*7+j)*.046f+j*.11f,.94f+u*.94f+.56f,.52f)*scale;
            for(int j=0;j<2;j++)
                for(int i=0;i<9;i++)
                    picnic.Rod(Steam(i/9f,j),Steam((i+1)/9f,j),.043f,.037f,0xFFF7ED,5);
            picnic.finish=255;
            // The imported mat is one flat pink slab. A woven checker
            // blanket with a bordered, fringed edge covers it.
            V BP(float x,float y,float z) => table+rot*new V(x,y,z)*scale;
            for(int i=0;i<12;i++)
                for(int j=0;j<9;j++)
                {
                    float x0=-3f+i*.5f, z0=-2.25f+j*.5f;
                    picnic.Face(BP(x0,.054f,z0),BP(x0,.054f,z0+.5f),
                                BP(x0+.5f,.054f,z0+.5f),BP(x0+.5f,.054f,z0),
                                (i+j)%2==0?0xE2708F:0xFFF3D6);
                }
            foreach(float w in new[]{2.25f,-2.25f})
            {
                float z0=w>0?2f:-2.25f, z1=w>0?2.25f:-2f;
                picnic.Face(BP(-3f,.06f,z0),BP(-3f,.06f,z1),BP(3f,.06f,z1),BP(3f,.06f,z0),0xC94F76);
            }
            foreach(float w in new[]{3f,-3f})
            {
                float x0=w>0?2.75f:-3f, x1=w>0?3f:-2.75f;
                picnic.Face(BP(x0,.06f,-2f),BP(x0,.06f,2f),BP(x1,.06f,2f),BP(x1,.06f,-2f),0xC94F76);
            }
            foreach(float w in new[]{2.25f,-2.25f})
            {
                float z0=w>0?1.93f:-2f, z1=w>0?2f:-1.93f;
                picnic.Face(BP(-2.68f,.057f,z0),BP(-2.68f,.057f,z1),BP(2.68f,.057f,z1),BP(2.68f,.057f,z0),0xFFF3D6);
            }
            foreach(float w in new[]{2.75f,-2.75f})
            {
                float x0=w>0?2.68f:-2.75f, x1=w>0?2.75f:-2.68f;
                picnic.Face(BP(x0,.057f,-2f),BP(x0,.057f,2f),BP(x1,.057f,2f),BP(x1,.057f,-2f),0xFFF3D6);
            }
            for(int s=-1;s<=1;s+=2)
                for(int j=0;j<15;j++)
                {
                    float z=-2.1f+j*.3f;
                    picnic.Beam(BP(s*3f,.054f,z),BP(s*3.24f,.054f,z),.05f,.03f,0xFFF3D6);
                }
            Tree(picnic,PlantAt(-67,30),1.89f,true);
            Tree(picnic,PlantAt(-40,32),1.16f,true);
            for(int i=0;i<=6;i++)
            {
                V p=PlantAt(-76+i*3,26);
                picnic.Rod(p,p+up*1.49f,.177f,.15f,bark);
                if(i==6) break;
                foreach(float h in new[]{.52f,1.23f})
                    picnic.Beam(p+up*h,p+up*h+V.right*3,.15f,.2f,0xCE9364);
            }
            for(int i=0;i<37;i++)
            {
                V p=PlantAt(R(-76,-66),R(7,10.8f));
                Stem(picnic,p,R(.25f,.61f),i%6==0?0xA2DBFC:petals[i%4],(V.back+V.left).normalized);
            }
            Layer("Pond picnic",picnic);

            var hill=new InkMesh();
            for(int i=0;i<14;i++)
            {
                float a=i*2.4f;
                V p=PlantAt(58+Cos(a)*(6+i*.74f),21+Sin(a)*(6+i*.74f));
                Stem(hill,p,R(1.21f,2.34f),petals[i%3],Rad(a));
            }
            Layer("Fourteen spring blooms",hill);
            var ribbons=new InkMesh();
            foreach(float start in plan.flowerRails)
            {
                int side=start>150 && start<350?1:-1;
                for(int i=0;i<=9;i++)
                {
                    float s=start+i*3.4f;
                    V p=At(s,side*10.21f);
                    p.y=Floor(p);
                    ribbons.Rod(p,p+up*1.33f,.139f,.133f,0xC48854);
                    if(i%3==0) Daisy(ribbons,p+up*1.67f,.69f,petals[(i/3)%4],-Right(s)*side);
                    if(i==9) continue;
                    V q=At(s+3.4f,side*10.21f); q.y=Floor(q);
                    for(int j=0;j<2;j++)
                    {
                        V h=up*(.51f+.61f*j);
                        ribbons.Beam(p+h,q+h,.14f,.19f,0xF0C888);
                    }
                }
            }
            Layer("Flower rails",ribbons);
            PetalWalk();
        }
    }
}
