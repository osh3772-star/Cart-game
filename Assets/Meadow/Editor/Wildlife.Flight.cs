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
        sealed partial class Creature
        {
            void Flyer()
            {
                bool bee=actor.kind==Species.PostBee,bat=actor.kind==Species.Bat,swift=actor.kind==Species.Swift;
                int ink=bat?0x493160:swift?0x193860:bee?0x653932:0x73405D;
                int coat=bat?0x664693:swift?0x1F5886:bee?0xFFB22A:0x604477;
                skin.Oval(V.zero,new V(.405f,.39f,.661f),coat,14,9);
                skin.Oval(new V(0,-.154f,.084f),new V(.364f,.287f,.54f),cream,12,7);
                if(bee)
                {
                    skin.Rod(V.back*.136f,V.back*.266f,.404f,.378f,ink,16);
                    skin.Rod(V.back*.407f,V.back*.51f,.326f,.264f,ink,14);
                    skin.Rod(V.back*.568f,V.back*.849f,.129f,.021f,ink,9);
                    // Aged paper, folded flap and wax seal on the mail bee.
                    skin.Box(new V(0,-.315f,.605f),new V(.767f,.447f,.067f),0xFFEEC9,Q.identity);
                    skin.Box(new V(0,-.318f,.589f),new V(.811f,.494f,.059f),0x904937,Q.identity);
                    foreach(int side in sides)
                    {
                        V p=new V(.36f*side,-.113f,.645f);
                        skin.Beam(p,new V(0,-.335f,.644f),.029f,.025f,0xBD7442);
                        skin.Beam(p,new V(side*.273f,-.237f,.328f),.123f,.127f,ink);
                    }
                    skin.Rod(new V(0,-.325f,.647f),new V(0,-.325f,.696f),.104f,.093f,0xE84D51,10);
                    skin.Oval(new V(0,-.316f,.698f),V.one*.035f,0xFFCC62);
                }
                var neck=Head(new V(0,.124f,.425f));
                var face=new InkMesh();
                face.Oval(V.zero,new V(.454f,.421f,.418f),bee?0xFFCC52:coat,14,9);
                face.Oval(new V(0,-.083f,.084f),new V(.438f,.334f,.37f),bat?0xC4A8D8:cream,14,9);
                foreach(int side in sides)
                {
                    if(bat)
                    {
                        V tip=new V(.454f*side,.697f,.023f);
                        face.Rod(new V(.258f*side,.249f,0),tip,.207f,.044f,coat,7);
                        face.Rod(new V(.288f*side,.288f,.135f),tip+V.forward*.04f,.116f,.012f,0xE99BAF,6);
                        face.Rod(new V(.093f*side,-.119f,.436f),new V(.1f*side,-.23f,.434f),.033f,.006f,0xFFFFF0,6);
                    }
                    else if(!swift)
                    {
                        V p=new V(.304f*side,.587f,.053f);
                        face.Rod(new V(.156f*side,.283f,0),p,.035f,.022f,ink,7);
                        face.Oval(p,V.one*.081f,bee?ink:honey);
                    }
                }
                if(swift) face.Rod(new V(0,-.093f,.381f),new V(0,-.141f,.658f),.119f,.01f,0xF08A2E,7);
                Face(face,neck,new V(0,0,.413f),.18f,.071f,!swift);
                Bone("brow",V.zero,face,neck);
                if(swift)
                {
                    var feathers=new InkMesh();
                    foreach(int side in sides)
                        feathers.Rod(V.zero,new V(.34f*side,.137f,-.948f),.156f,.015f,ink,7);
                    actor.tail=Bone("streamers",V.back*.48f,feathers);
                }
                foreach(int side in sides)
                {
                    var wing=new InkMesh();
                    V Along(float distance,float lift,float sweep)=>new V(distance*side,lift,sweep);
                    if(bee)
                    {
                        for(int j=0;j<2;j++)
                        {
                            V centre=Along(j==0?.478f:.358f,0,j==0?.063f:-.333f);
                            V radius=new V(j==0?.541f:.397f,.055f,j==0?.226f:.182f);
                            wing.Oval(centre,radius,0x8BD1CC,12,5);
                            wing.Oval(centre+V.up*.019f,radius*.89f,0xF4FFF0,11,5);
                            wing.Beam(V.zero,centre*1.6f+V.up*.064f,.024f,.023f,0xA3DDD7);
                        }
                    }
                    else if(!bat && !swift)
                    {
                        int tint=scene.n==2?0x4CE2F4:actor.side==1?0xFFA447:0xF989BB;
                        for(int j=0;j<2;j++)
                        {
                            V p=Along(j==0?.58f:.45f,0,j==0?.29f:-.39f);
                            V r=new V(.68f,.047f,.47f)*(j==0?1:.84f);
                            wing.Oval(p,r,ink,13,5);
                            for(int sign=-1;sign<=1;sign+=2)
                            {
                                wing.Oval(p+V.up*(sign*.029f),r*.814f,tint,12,5);
                                wing.Oval(p+Along(.22f,.058f*sign,0),new V(.164f,.028f,.17f),cream,9,5);
                                for(int i=0;i<4;i++)
                                    wing.Oval(p+Along(.29f+.091f*Sin(i),sign*.056f,.08f*(i-2)),V.one*.041f,honey,6,4);
                            }
                        }
                        wing.Beam(Along(.02f,.074f,0),Along(1.02f,.074f,.02f),.03f,.04f,ink);
                    }
                    else
                    {
                        V elbow=Along(.767f,.1f,.144f);
                        V back=Along(.735f,.049f,-.38f);
                        wing.Face(Along(0,0,.248f),elbow,back,Along(0,-.03f,-.34f),coat);
                        wing.Rod(Along(0,0,.241f),elbow,.112f,.062f,ink,7);
                        var pivot=Bone(side<0?"left wing":"right wing",new V(side*.27f,.086f,-.01f),wing);
                        Arm(side,pivot);
                        var tip=new InkMesh();
                        if(bat)
                        {
                            V outer=Along(.864f,.093f,-.205f);
                            V P(int i)=>Along(.88f-.221f*i,-.054f,-.198f-.125f*i-.073f*(i%2==0?1:-1));
                            for(int j=0;j<4;j++)
                            {
                                tip.Triangle(V.zero,P(j),P(j+1),j%2==0?0xA969A7:0x995291);
                                tip.Rod(V.zero,P(j),.039f,.011f,ink,6);
                            }
                            tip.Triangle(V.zero,outer,P(0),coat);
                            tip.Rod(V.zero,outer,.06f,.02f,ink,7);
                        }
                        else for(int j=0;j<5;j++)
                        {
                            V origin=Along(.014f,0,-.11f*j),end=Along(1.03f-j*.114f,-.038f,-.334f-j*.062f);
                            tip.Rod(origin,end,.122f,.022f,j>2?0x427BA9:ink,7);
                        }
                        Tip(side,Bone(side<0?"left wrist":"right wrist",elbow,tip,pivot));
                        continue;
                    }
                    Arm(side,Bone(side<0?"port":"starboard",new V(side*.227f,.28f,-.04f),wing));
                }
            }
        }
    }
}
