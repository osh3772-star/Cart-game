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
            void Duck()
            {
                bool young=anchor.localScale.x<.7f;
                int body=young?honey:0xAF8166;
                skin.Oval(V.zero,new V(.488f,.376f,.771f),body,14,8);
                skin.Oval(new V(0,-.093f,.312f),new V(.449f,.307f,.557f),young?cream:0xAA4F3A,12,7);
                var neck=Head(new V(0,.183f,.426f));
                var face=new InkMesh();
                int feather=young?0xFFCD45:0x168881;
                face.Rod(V.zero,V.up*.311f,.25f,.235f,feather,10);
                face.Rod(V.up*.04f,V.up*.105f,.266f,.248f,cream,12);
                face.Oval(new V(0,.422f,.014f),V.one*.394f,feather,14,9);
                face.Oval(new V(0,.311f,.394f),new V(.224f,.086f,.24f),0xFFA038,11,6);
                face.Oval(new V(0,.35f,.429f),new V(.198f,.065f,.218f),0xFFCC38,11,6);
                Face(face,neck,new V(0,.458f,.322f),.198f,.074f,false);
                Bone("bill",V.zero,face,neck);
                var tail=new InkMesh();
                tail.Rod(V.zero,new V(0,.226f,-.451f),.233f,.066f,young?cream:0x50333F);
                actor.tail=Bone("fan",V.back*.54f,tail);
                foreach(int side in sides)
                {
                    var foot=new InkMesh();
                    foot.Rod(V.zero,V.down*.251f,.064f,.047f,0xFF912D);
                    foot.Oval(new V(0,-.245f,.122f),new V(.119f,.043f,.217f),0xFFB338);
                    Arm(side,Bone(side<0?"left paddle":"right paddle",new V(.191f*side,-.208f,-.134f),foot));
                    skin.Oval(new V(.371f*side,.076f,-.162f),new V(.159f,.255f,.521f),young?0xFFE66A:0xD7B692);
                    skin.Oval(new V(.472f*side,.084f,-.216f),new V(.067f,.131f,.32f),young?cream:0x3266AB);
                }
                var ripples=new InkMesh();
                for(int ring=0;ring<2;ring++)
                for(int i=0;i<26;i++)
                {
                    V Rim(int j,float radial)
                    {
                        float a=j*2*PI/26;
                        return new V(.917f*Sin(a),0,1.16f*Cos(a))*(.827f+ring*.26f+radial)-V.up*.084f;
                    }
                    if((i+ring*2)%9<2) continue;
                    ripples.Face(Rim(i,0),Rim(i+1,0),Rim(i+1,.032f),Rim(i,.032f),0xAAF5FF);
                }
                Bone("wake",V.zero,ripples,null,false);
            }

            void Cetacean()
            {
                bool sky=actor.kind==Species.SkyWhale;
                int back=sky?0x5285D9:0x218FB7,fin=sky?0x5272B7:0x247C9F,foam=sky?0xFFEDDA:0xE9FBF5;
                float wide=sky?.891f:.491f,high=sky?.744f:.475f;
                skin.Oval(new V(0,0,.245f),new V(wide,high,1.346f),back,19,13);
                skin.Oval(new V(0,-.276f*high,.361f),new V(.952f*wide,.796f*high,1.248f),foam,18,11);
                skin.Rod(new V(0,.063f,-.32f),new V(0,.066f,-1.21f),wide*.729f,wide*.382f,back,14);
                if(sky)
                {
                    for(int i=0;i<7;i++)
                    {
                        float y=high*(.773f+.161f*Sin(i*1.72f));
                        float u=.18f+.074f*Cos(i);
                        skin.Oval(new V(.282f*Sin(i*2),y,.17f+Cos(i*3)*.57f),new V(u,u*.79f,u),0xAFDEFB,9,6);
                    }
                    for(int k=0;k<3;k++)
                    {
                        float x=.29f*(k-1);
                        V p=new V(0,.641f,.334f);
                        V m=p+new V(x*.47f,.399f-.066f*Abs(k-1),0);
                        V e=p+new V(x,.45f-.098f*Abs(k-1),.032f);
                        skin.Rod(p,m,.058f,.042f,0xB9F4FF,7);
                        skin.Rod(m,e,.043f,.031f,0xCAF4FF,7);
                        skin.Oval(e,V.one*.082f,cream);
                    }
                }
                else
                {
                    for(int splash=0;splash<2;splash++)
                    {
                        var foamMesh=new InkMesh();
                        for(int j=0;j<14;j++)
                        {
                            V dir=Q.Euler(0,360*j/14f,0)*V.forward;
                            V p=dir*(.54f+.161f*Cos(j*1.79f));
                            foamMesh.Oval(p,new V(.24f,.18f,.204f),j%2==0?0x88E4F7:0xE2FCFF,7,4);
                            foamMesh.Oval(p*1.26f+V.up*(.424f+.34f*Cos(j)),V.one*(.063f+.031f*Sin(j*3.7f)),0xFBFFFF,6,4);
                        }
                        var spray=Bone("surf "+splash,V.forward*(splash==0?-3.05f:3.05f),foamMesh,anchor,false);
                        if(splash==0) actor.takeoffFoam=spray; else actor.landingFoam=spray;
                    }
                    skin.Oval(new V(0,-.049f,1.441f),new V(.221f,.136f,.519f),back,12,7);
                    skin.Oval(new V(0,-.136f,1.479f),new V(.214f,.084f,.474f),foam,12,7);
                    skin.Rod(new V(0,.311f,-.17f),new V(0,.836f,-.612f),.208f,.009f,fin,7);
                }
                var eyes=new InkMesh();
                foreach(int side in sides)
                {
                    V centre=new V(wide*.681f*side,-.013f,1.184f);
                    float r=sky?.107f:.073f;
                    eyes.Oval(new V(centre.x,0,centre.z),new V(.975f,1.15f,1)*r,eye,10,6);
                    eyes.Oval(new V(centre.x+side*r*.549f,r*.466f,centre.z+r*.578f),V.one*r*.341f,0xFFFFFA);
                    skin.Oval(centre+new V(.093f*side,-.118f,-.071f),new V(.116f,.06f,.112f),rose);
                    var flipper=new InkMesh();
                    flipper.Rod(V.zero,new V(.649f*side,-.13f,-.47f),.194f,.123f,fin,9);
                    flipper.Oval(new V(.553f*side,-.101f,-.414f),new V(.291f,.136f,.227f),back,10,6);
                    Arm(side,Bone(side<0?"left fin":"right fin",new V(wide*.792f*side,-high*.246f,.134f),flipper));
                    for(int j=0;j<5;j++)
                    {
                        float z=.47f-.212f*j;
                        V p=new V((.887f-.02f*j)*wide*side,high*.42f+.081f*Sin(j*3),z);
                        skin.Oval(p,V.one*(.041f+.017f*(j%2)),0xC1E3FF,7,4);
                    }
                    V mouth=new V(0,-.113f,1.602f);
                    if(sky) skin.Rod(mouth,mouth+new V(.176f*side,.045f,-.028f),.022f,.017f,eye,6);
                }
                actor.eyes=Bone("gaze",V.down*.013f,eyes,null,false);
                var caudal=new InkMesh();
                caudal.Rod(V.zero,V.back*.719f,wide*.431f,wide*.219f,back,12);
                actor.tail=Bone("caudal",new V(0,.068f,-1.05f),caudal);
                var flukes=new InkMesh();
                foreach(int side in sides)
                {
                    flukes.Rod(V.zero,new V(.742f*side,.158f,-.519f),wide*.269f,.042f,fin,10);
                    flukes.Oval(new V(.318f*side,.057f,-.311f),new V(.374f,.087f,.23f),back,12,7);
                }
                actor.feet=Bone("flukes",V.back*.649f,flukes,actor.tail);
            }

            void Crab()
            {
                const int shell=0xEE543B,leg=0xD54D35,tip=0xFF8051;
                skin.Oval(new V(0,.516f,0),new V(.651f,.391f,.454f),shell,14,9);
                skin.Oval(new V(0,.397f,.155f),new V(.544f,.281f,.348f),0xFFD28B,12,8);
                var pupils=new InkMesh();
                var legs=new InkMesh();
                foreach(int side in sides)
                {
                    V eyeAt=new V(.308f*side,.935f,.21f);
                    skin.Rod(new V(.253f*side,.63f,.156f),eyeAt,.074f,.081f,tip);
                    skin.Oval(eyeAt,V.one*.166f,cream);
                    V centre=V.right*.308f*side;
                    pupils.Oval(centre,new V(.088f,.118f,.074f),eye,10,6);
                    pupils.Oval(centre+new V(.023f,.041f,.069f),V.one*.033f,0xFFFFFF);
                    skin.Oval(new V(.322f*side,.566f,.406f),new V(.128f,.065f,.061f),rose);
                    skin.Rod(new V(0,.459f,.501f),new V(.137f*side,.501f,.492f),.022f,.019f,eye);
                    for(int j=-1;j<=1;j++)
                    {
                        V knee=new V((.766f-.068f*Abs(j))*side,.31f,j*.29f);
                        V toe=new V((.914f-.064f*Abs(j))*side,.05f,j*.375f);
                        legs.Rod(new V(.32f*side,.424f,.158f*j),knee,.08f,.063f,leg);
                        legs.Rod(knee,toe,.069f,.028f,tip);
                    }
                    var claw=new InkMesh();
                    V palm=new V(.416f*side,.317f,.288f);
                    claw.Rod(V.zero,palm,.078f,.093f,leg);
                    claw.Oval(palm,new V(.212f,.221f,.154f),shell);
                    claw.Rod(palm+V.right*.089f*side,palm+new V(.163f*side,.354f,0),.125f,.024f,tip,8);
                    var joint=Bone(side<0?"left claw":"right claw",new V(.465f*side,.541f,.132f),claw);
                    Arm(side,joint);
                    var pinch=new InkMesh();
                    pinch.Rod(V.zero,new V(.018f*side,.309f,0),.113f,.021f,tip,8);
                    Tip(side,Bone(side<0?"left pincer":"right pincer",palm+new V(-.102f*side,.064f,.02f),pinch,joint));
                }
                actor.eyes=Bone("stalks",new V(0,.935f,.325f),pupils);
                actor.feet=Bone("feet",V.zero,legs);
            }
        }
    }
}
