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
            void Squirrel()
            {
                const int chest=0xBE6538,warm=0xEB964D;
                skin.Oval(new V(0,.591f,0),new V(.492f,.616f,.421f),chest,13,8);
                skin.Oval(new V(0,.558f,.18f),new V(.388f,.511f,.312f),cream,13,8);
                var feet=new InkMesh();
                var tail=new InkMesh();
                for(int i=0;i<10;i++)
                {
                    float t=i/9f;
                    V centre=new V(.23f+.77f*Sin(t*PI*.8f),.031f+1.536f*t,-.3f-.62f*Sin(t*2.45f));
                    float width=.217f+.172f*Sin(t*PI);
                    tail.Oval(centre,new V(width,width*1.02f,width*1.21f),i>7?cream:i>4?warm:chest,11,6);
                    if(i<6) tail.Oval(centre+new V(.184f,0,-.075f),V.one*(width*.71f),chestnut,8,5);
                }
                actor.tail=Bone("plume",new V(0,.254f,-.282f),tail);
                var head=new InkMesh();
                var neck=Head(new V(0,1.298f,.136f));
                head.Oval(V.zero,new V(.669f,.593f,.597f),warm,15,10);
                head.Oval(new V(0,-.198f,.136f),new V(.702f,.408f,.541f),cream,16,8);
                foreach(int side in sides)
                {
                    V ear=new V(side*.421f,.459f,0);
                    head.Oval(ear,new V(.181f,.258f,.131f),chest);
                    head.Oval(ear+V.forward*.087f,new V(.12f,.153f,.081f),rose);
                    head.Oval(new V(.159f*side,.401f,.304f),new V(.068f,.169f,.104f),chestnut,8,5);
                    feet.Oval(new V(.287f*side,0,.207f),new V(.198f,.119f,.309f),chestnut);
                    skin.Oval(new V(.389f*side,.31f,-.049f),new V(.221f,.32f,.304f),warm,11,7);
                    skin.Rod(new V(.37f*side,.781f,.16f),new V(.243f*side,.616f,.575f),.149f,.128f,chest,9);
                    skin.Oval(new V(.227f*side,.605f,.617f),V.one*.143f,warm);
                }
                head.Oval(new V(0,-.093f,.67f),new V(.087f,.064f,.036f),eye);
                Face(head,neck,new V(0,-.046f,.616f),.251f,.091f);
                Bone("mask",V.zero,head,neck);
                actor.feet=Bone("toes",V.up*.113f,feet);
                skin.Oval(new V(0,.561f,.596f),new V(.244f,.301f,.233f),0xDE8C36);
                skin.Rod(new V(0,.715f,.596f),new V(0,.855f,.596f),.297f,.224f,chestnut,10);
                skin.Rod(new V(0,.812f,.596f),new V(.074f,.958f,.59f),.048f,.026f,0x593534);
                skin.Oval(new V(-.16f,.867f,.56f),new V(.181f,.06f,.105f),0x8EC440);
            }

            void Sheep()
            {
                const int milk=0xFFEDD0,socks=0x794736,fur=0xF6C090;
                skin.Oval(new V(0,.943f,0),new V(.72f,.684f,.924f),milk,14,8);
                for(int i=0;i<28;i++)
                {
                    float a=i*2.4f,h=.042f*i-.43f,r=Sqrt(Max(0,1-h*h/.64f));
                    V p=new V(.57f*Cos(a)*r,h+.89f,.72f*Sin(a)*r);
                    skin.Oval(p,V.one*(.225f+.061f*Sin(i*5)),i%3==1?0xFFF9E5:milk,9,6);
                }
                var head=new InkMesh();
                var neck=Head(new V(0,1.26f,.63f));
                head.Oval(V.forward*.392f,new V(.533f,.525f,.555f),fur,14,9);
                head.Oval(new V(0,-.214f,.625f),new V(.492f,.342f,.394f),0xFFE4BD,12,8);
                for(int j=0;j<7;j++)
                    head.Oval(new V((j-3)*.128f,.415f+.059f*Cos(j*2),.56f+.088f*Sin(j*3)),V.one*.223f,cream,9,5);
                foreach(int side in sides)
                {
                    for(int k=-1;k<=1;k+=2)
                    {
                        V p=new V(.378f*side,0,.515f*k);
                        skin.Rod(p+V.up*.085f,p+V.up*.666f,.104f,.185f,fur);
                        skin.Rod(p,p+V.up*.141f,.149f,.116f,socks,9);
                    }
                    var ear=new InkMesh();
                    ear.Oval(new V(.219f*side,-.082f,0),new V(.259f,.152f,.147f),fur);
                    ear.Oval(new V(.264f*side,-.094f,.071f),new V(.179f,.083f,.108f),rose);
                    Arm(side,Bone(side<0?"left ear":"right ear",new V(side*.355f,.127f,.44f),ear,neck));
                    head.Oval(new V(.078f*side,-.191f,1.012f),new V(.029f,.041f,.013f),socks);
                }
                Face(head,neck,new V(0,.011f,.875f),.232f,.09f,false);
                Bone("fleece",V.zero,head,neck);
                var tail=new InkMesh();
                tail.Oval(V.back*.193f,new V(.189f,.211f,.271f),cream);
                actor.tail=Bone("tail",new V(0,1.15f,-.844f),tail);
                skin.Rod(new V(0,1.195f,.614f),new V(0,1.195f,.72f),.491f,.496f,0xB63936,13);
                skin.Oval(new V(0,.705f,.827f),V.one*.154f,honey,10,6);
            }

            void Owl()
            {
                const int plume=0x685488,wing=0x453760,white=0xFFF4CD;
                skin.Oval(V.up*.689f,new V(.579f,.651f,.496f),plume,12,9);
                skin.Oval(new V(0,.577f,.239f),new V(.45f,.534f,.359f),0xFFDAA7,12,8);
                var neck=Head(V.up*1.433f);
                var face=new InkMesh();
                face.Oval(V.zero,new V(.751f,.607f,.646f),plume,15,10);
                foreach(int side in sides)
                {
                    V p=new V(.286f*side,.013f,.456f);
                    face.Rod(new V(.454f*side,.285f,.116f),new V(.721f*side,.739f,.028f),.234f,.014f,wing);
                    face.Oval(p,new V(.374f,.391f,.211f),white,12,8);
                    face.Oval(p+V.forward*.128f,new V(.221f,.249f,.114f),0xFFC453,12,8);
                    skin.Oval(new V(side*.274f,.081f,.156f),new V(.209f,.117f,.215f),0xF8A548);
                    var feathers=new InkMesh();
                    for(int j=0;j<4;j++)
                    {
                        V end=new V((.245f+.044f*j)*side,-.768f+.11f*j,.21f-.146f*j);
                        feathers.Rod(V.zero,end,.209f,.103f,j%2==0?wing:0x8C6DAB,8);
                        feathers.Oval(end,V.one*.115f,0xAA92CE);
                    }
                    Arm(side,Bone(side<0?"left wing":"right wing",new V(side*.427f,.978f,0),feathers));
                    for(int j=0;j<3;j++)
                    {
                        V top=new V(.164f*side,.38f+.189f*j,.555f);
                        skin.Beam(top,top+new V(-.092f*side,-.056f,0),.04f,.04f,0xB38670);
                        skin.Beam(top+new V(-.092f*side,-.056f,0),top+new V(-.197f*side,0,0),.04f,.04f,0xB38670);
                    }
                }
                face.Rod(new V(0,-.089f,.588f),new V(0,-.284f,.809f),.133f,.017f,0xFCA32B,8);
                Face(face,neck,new V(0,.025f,.668f),.278f,.149f,false);
                face.Oval(new V(0,.4f,.51f),new V(.076f,.117f,.036f),honey,7,4);
                Bone("mask",V.zero,face,neck);
            }

            void Drummer()
            {
                const int fur=0xFFE5B2,tabby=0xDD7140,blue=0x246A93;
                var head=new InkMesh();
                var neck=Head(V.up*1.59f);
                skin.Oval(V.up*.747f,new V(.557f,.686f,.524f),blue,12,8);
                skin.Rod(V.up*.54f,V.up*.693f,.561f,.553f,0xD5453C,14);
                head.Oval(V.zero,new V(.732f,.639f,.633f),fur,16,10);
                head.Oval(new V(0,-.114f,.217f),new V(.644f,.456f,.47f),cream,15,9);
                foreach(int side in sides)
                {
                    V ear=new V(.587f*side,.816f,0);
                    head.Rod(new V(.438f*side,.297f,0),ear,.254f,.036f,tabby,7);
                    head.Rod(new V(.453f*side,.365f,.158f),ear+V.forward*.06f,.151f,.017f,rose,7);
                    for(int j=0;j<2;j++)
                        head.Rod(new V(.483f*side,-.132f*j,.514f),new V(.8f*side,-.138f*j,.412f),.023f,.015f,chestnut);
                    skin.Oval(new V(.268f*side,.15f,0),new V(.257f,.17f,.274f),fur);
                    var paw=new InkMesh();
                    paw.Rod(V.zero,new V(.09f*side,.036f,.427f),.199f,.161f,blue,9);
                    paw.Oval(new V(.09f*side,.046f,.472f),V.one*.176f,fur);
                    V tip=new V(-.109f*side,.151f,.947f);
                    paw.Rod(new V(.102f*side,-.081f,.412f),tip,.053f,.064f,0xF0A460);
                    paw.Oval(tip,V.one*.116f,honey);
                    Arm(side,Bone(side<0?"mallet A":"mallet B",new V(.431f*side,.941f,.124f),paw));
                }
                head.Rod(V.up*.31f,V.up*.436f,.688f,.589f,0xCC3937,16);
                head.Rod(V.up*.405f,V.up*.431f,.632f,.612f,0xFFCD70,16);
                head.Oval(new V(0,.363f,.603f),V.one*.108f,honey);
                head.Oval(new V(0,-.068f,.672f),new V(.064f,.046f,.047f),0xB55342);
                Face(head,neck,new V(0,.011f,.636f),.264f,.091f);
                Bone("headband",V.zero,head,neck);
                var tail=new InkMesh();
                for(int j=0;j<9;j++)
                    tail.Oval(new V(.31f+.57f*Sin(j*.28f),j*.112f,-.481f),V.one*.139f,j%3==0?tabby:fur);
                actor.tail=Bone("tail",V.up*.241f,tail);
                var drum=new InkMesh();
                drum.Rod(V.zero,V.up*.684f,.571f,.563f,0xC63238,16);
                drum.Rod(V.up*.684f,V.up*.759f,.595f,.594f,cream,18);
                for(int j=0;j<16;j++)
                {
                    V tip=Q.Euler(0,j*22.5f,0)*V.forward*.564f;
                    drum.Oval(tip+V.up*.598f,V.one*.055f,honey,6,4);
                }
                Bone("drum",V.forward*.885f,drum,anchor);
            }
        }
    }
}
