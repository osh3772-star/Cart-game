using KartUnity.Courses;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using Species=KartUnity.Courses.TourMotion.Species;
using Actor=KartUnity.Courses.TourMotion.Actor;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // The support reaches into the terrain but the contact plane stays at
        // the sole of the rig. Keep the foreground clear for feet and shadows.
        static InkMesh Habitat(Species kind,float height,int seed)
        {
            var patch=new InkMesh();
            V Up=V.up;
            V Point(float a,float r,float y)=>new V(Cos(a)*r,y,Sin(a)*r);
            void Pad(V p,float x,float z,int colour)
                =>patch.Oval(p,new V(x,.014f,z),colour,12,4);
            void Leaf(V p,float angle,float size,int colour)
            {
                var root=Point(angle,.09f*size,0);
                var shoulder=Point(angle+PI*.5f,.109f*size,0);
                var centre=Point(angle,.224f*size,.16f*size);
                var tip=Point(angle,.361f*size,.374f*size);
                patch.Face(p+root,p+centre+shoulder,p+tip,p+centre-shoulder,colour);
                patch.Rod(p+root,p+tip,.021f,.009f,0xAAD857,5);
            }

            if(kind==Species.SandCrab)
            {
                patch.finish=210;
                patch.Oval(V.down*.59f,new V(1.9f,.608f,1.31f),0xFFD789,13,7);
                patch.Rod(V.down*(height+1.26f),V.down*.29f,1.47f,1.18f,0xC68055,9);
                patch.finish=255;
                // Small sand ripples and a half-buried shell.
                for(int i=0;i<13;i++)
                {
                    float a=seed+i*2.403f;
                    V foot=Point(a,1.44f,-.39f);
                    foot.z*=.71f;
                    patch.Oval(foot,new V(.239f,.139f,.183f),i%2==0?0xFBC685:0xFFE8AA,8,5);
                }
                var star=new V(1.23f,-.117f,.128f);
                for(int i=0;i<5;i++)
                {
                    V tip=star+Point(PI*.4f*i,.315f,-.034f);
                    patch.Rod(star,tip,.117f,.032f,0xFF7C49,7);
                    patch.Oval(V.Lerp(star,tip,.54f)+V.up*.064f,V.one*.034f,0xFFF0B6,6,4);
                }
                for(int j=0;j<6;j++)
                    patch.Rod(new V(-1.35f,-.147f,.17f),new V(-1.35f+.19f*Sin(j*.48f-1.2f),.059f,.17f),
                        .043f,.083f,j%2==0?0xFFF2D2:0xFF9894);
                Pad(V.zero,1.08f,.52f,0xDB9359);
                return patch;
            }
            if(kind==Species.Lamb)
            {
                patch.finish=209;
                patch.Oval(new V(0,-.72f,0),new V(1.65f,.755f,1.61f),0x98BD45,14,7);
                patch.Rod(V.down*(height+1.23f),V.down*.51f,1.58f,1.52f,0x8E8036,12);
                patch.finish=255;
                for(int j=0;j<19;j++)
                {
                    float a=2*PI*j/19;
                    V p=Point(a,1.19f,-.225f+.067f*Cos(j*4.27f));
                    patch.Oval(p,new V(.48f,.241f,.423f),0x91B43C,9,5);
                    for(int k=-1;k<=1;k++) Leaf(p,a+k*.82f,.71f+.25f*Cos(2*j),k>0?0x74BC39:0xC3D64D);
                    if(j%3!=1) continue;
                    V petal=p+Up*.332f;
                    for(int i=0;i<5;i++)
                        patch.Oval(petal+Point(i*PI*.4f,.079f,0),V.one*.067f,j%2==0?0xFFEED8:0xFF9C5F,6,4);
                    patch.Oval(petal+Up*.051f,V.one*.065f,0xFFBC39,6,4);
                }
                Pad(V.zero,.746f,.861f,0x779849);
                return patch;
            }
            if(kind==Species.DrumCat)
            {
                const int red=0xA73546,gold=0xF7BC48,wood=0x71443D;
                patch.Rod(V.down*(height+1.25f),V.down*.249f,1.27f,1.235f,red,16);
                patch.Rod(V.down*.3f,V.down*.171f,1.29f,1.347f,gold,16);
                patch.Rod(V.down*.19f,V.zero,1.368f,1.382f,0xECA463,16);
                for(int j=0;j<16;j++)
                {
                    V a=Point(j*PI/8,1.243f,-.298f), b=Point((j+.5f)*PI/8,1.238f,-.906f);
                    patch.Beam(a,b,.069f,.071f,wood);
                    patch.Beam(b,Point((j+1)*PI/8,1.243f,-.298f),.067f,.072f,wood);
                    patch.Oval(a,V.one*.076f,gold,8,4);
                }
                Pad(Up*.008f,.688f,.637f,0xB36B41);
                return patch;
            }
            bool nest=kind==Species.Owl;
            int bark=nest?0x594044:0x81402E;
            patch.finish=214;
            patch.Rod(V.down*(height+1.2f),V.down*.093f,nest?.61f:1.03f,nest?.466f:.892f,bark,11);
            for(int j=0;j<11;j++)
            {
                float a=j*2*PI/11;
                V p=Point(a,nest?.42f:.844f,-.096f);
                patch.Rod(p+V.down*(height+1),p,.171f,.084f,j%3==0?0x985236:bark,6);
            }
            patch.finish=255;
            if(nest)
            {
                patch.Rod(V.down*.497f,V.up*.004f,.478f,.879f,0x8B563D,12);
                for(int i=0;i<29;i++)
                {
                    float a=i*2.4f;
                    float h=.074f*Sin(1.71f*i);
                    var twig=Point(a,.942f,h);
                    var end=Point(a+.97f,.91f,.08f*Cos(i));
                    patch.Rod(twig,end,.076f,.052f,i%3==0?0xE3AF64:0xA96836,6);
                    if(i%4==0 && twig.z<.36f) Leaf(twig,a,.87f,0x7CB64B);
                }
                Pad(V.zero,.7f,.684f,0x4F3936);
            }
            else
            {
                patch.Rod(V.down*.118f,V.zero,.89f,.91f,0xEDAA62,12);
                for(int j=0;j<18;j++)
                {
                    float a=PI*j/9;
                    patch.Beam(Point(a,.692f,.005f),Point(a+PI/9,.692f,.005f),.038f,.014f,0xBC754A);
                    if(j%4==0) Leaf(Point(a,.855f,-.08f),a,.86f,0xD5732D);
                }
                for(int k=0;k<3;k++)
                {
                    V p=new V(-.778f-.103f*k,-.04f+.137f*k,-.118f-.148f*k);
                    patch.Rod(p-V.up*.33f,p,.067f,.039f,0xFFE7BE);
                    patch.Oval(p,new V(.15f,.113f,.135f),k==0?0xFFAD35:0xF24835,9,5);
                    patch.Oval(p+Up*.101f,V.one*.043f,0xFFFDE8,6,4);
                }
                Pad(V.zero,.568f,.494f,0xC28042);
            }
            return patch;
        }
    }
}
