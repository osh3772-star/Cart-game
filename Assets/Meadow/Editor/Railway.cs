using KartUnity.Courses;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void ValleyRailway()
        {
            const float station=378, height=7.84f;
            const int granite=0xA06651,tile=0xD08763,sand=0xFFE3AE,shade=0x78423D,green=0x1D6766,sea=0x328C82;
            var bridge=Node("Willow Valley viaduct");
            bridge.SetPositionAndRotation(At(station,0,height),Face(station));
            var m=new InkMesh();
            void Block(float x,float y,float z,float w,float h,float d,int paint) =>
                m.Box(new V(x,y,z),new V(w,h,d),paint,Q.identity);

            // A central arch frames the road. The four smaller spans land on
            // stone piers on the banks, never on the racing surface.
            Block(0,-1.09f,0,107,.84f,4.16f,granite);
            Block(0,-.64f,0,107,.28f,4.72f,sand);
            Block(0,-.41f,0,107,.21f,4.53f,green);
            for(int i=-2;i<=2;i++)
            {
                float x=i*21;
                for(int j=0;j<18;j++)
                {
                    V Rim(int k,float r,float z)
                    {
                        float a=k*PI/18;
                        return new V(x+Cos(a)*(8.96f+r),-8.15f+Sin(a)*(5.78f+r),z);
                    }
                    V Cap(int k,float z)
                    {
                        var p=Rim(k,1,z);
                        return new V(p.x,-1.19f,z);
                    }
                    m.Face(Rim(j,0,-1.89f),Rim(j,0,1.89f),Rim(j+1,0,1.89f),Rim(j+1,0,-1.89f),shade);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float z=1.89f*side;
                        m.Face(Rim(j,0,z),Rim(j,.84f,z),Rim(j+1,.84f,z),Rim(j+1,0,z),
                            j%2==0?0xE9AB78:0xF6C996);
                        m.Face(Rim(j,.84f,z),Rim(j+1,.84f,z),Cap(j+1,z),Cap(j,z),tile);
                        m.Beam(Rim(j,0,z),Rim(j+1,0,z),.176f,.147f,sand);
                    }
                }
                Block(x,-1.95f,-1.92f,1.31f,1.5f,.45f,sand);
                m.Rod(new V(x,-1.95f,-2.13f),new V(x,-1.95f,-2.33f),.55f,.49f,green,12);
                for(int j=0;j<10;j++)
                {
                    V Star(int k)
                    {
                        float a=k*PI/5;
                        return new V(x,-1.95f,-2.34f)+new V(Sin(a),Cos(a),0)*(k%2==0?.437f:.197f);
                    }
                    m.Triangle(new V(x,-1.95f,-2.34f),Star(j),Star(j+1),0xFFCE6D);
                }
            }
            for(int i=-3;i<=2;i++)
            {
                float x=(i+.5f)*21;
                Block(x,-9.61f,0,3.1f,16.8f,3.78f,granite);
                Block(x,-5.28f,0,1.61f,7.82f,4.08f,tile);
                Block(x,-7.66f,0,3.56f,.465f,4.36f,sand);
                for(int j=0;j<4;j++) Block(x,-8.17f-.89f*j,0,3.24f,.18f,3.94f,shade);
                Block(x,-12.5f,0,4.2f,3.24f,4.38f,shade);
            }
            for(int i=-48;i<=48;i++) Block(i*1.08f,-.227f,0,.28f,.17f,3.88f,shade);
            for(int side=-1;side<=1;side+=2)
            {
                Block(0,-.079f,1.5f*side,105,.16f,.205f,0x535269);
                Block(0,.29f,2.16f*side,106,.108f,.117f,green);
                Block(0,.55f,2.16f*side,106,.082f,.112f,sea);
                for(int i=-26;i<=26;i++)
                {
                    float x=i*2f;
                    Block(x,.12f,2.16f*side,.121f,1.02f,.13f,sea);
                    if(i%3!=0) continue;
                    Block(x,.7f,2.16f*side,.25f,.224f,.25f,0xF8B651);
                    m.finish=11;
                    m.Oval(new V(x,.956f,2.16f*side),V.one*.218f,0xFFE7AB,8,4);
                    m.finish=255;
                }
            }
            Part("Five stone arches",m,bridge);

            var line=stage.performance.express=new TourMotion.Railway();
            var train=line.train=Node("Valley local",bridge);
            train.localScale=V.one*TourMotion.Railway.Scale;
            train.gameObject.AddComponent<MeshFilter>().sharedMesh=Solid("Train");
            train.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
            var details=new InkMesh();
            // The source has solid hubs. Add a thin revolving star, crankpin and
            // longitudinal coupling rod as distinct parts of the running gear.
            line.wheels=new Transform[6];
            for(int i=0;i<6;i++)
            {
                float x=7-i/2*7+(i%2==0?1.91f:-1.91f);
                var steel=new InkMesh();
                for(int side=-1;side<=1;side+=2)
                {
                    V normal=V.forward*side;
                    V p=normal*1.716f;
                    steel.Rod(p,p+normal*.038f,.57f,.55f,0xAD5239,14);
                    for(int j=0;j<8;j++)
                    {
                        float a=j*PI*.25f;
                        V end=p+new V(Cos(a),Sin(a),0)*.488f;
                        steel.Beam(p+normal*.058f,end+normal*.058f,.077f,.09f,0xFFCA6D);
                    }
                    steel.Rod(p+normal*.064f,p+normal*.12f,.21f,.174f,0xFFE3AC);
                    steel.Rod(p+V.right*.325f,p+V.right*.325f+normal*.24f,.084f,.092f,0xFFCA69);
                }
                var wheel=line.wheels[i]=Part("Flywheel "+i,steel,train);
                wheel.localPosition=new V(x,.74f,0);
            }
            var crank=new InkMesh();
            foreach(int sign in new[]{-1,1})
            {
                crank.Beam(new V(5.09f,.74f,1.92f*sign),new V(8.91f,.74f,1.92f*sign),.136f,.172f,0xF9C267);
                for(int j=0;j<3;j++)
                {
                    float x=7-j*7;
                    details.Box(new V(x,1.38f,1.36f*sign),new V(6.67f,.097f,.14f),0xFFE4AC,Q.identity);
                    if(j>0)
                    {
                        details.Box(new V(x,4.36f,1.35f*sign),new V(6.65f,.123f,.26f),green,Q.identity);
                        for(int k=-1;k<=1;k++)
                        {
                            details.Box(new V(x+2*k,2.96f,1.417f*sign),new V(.096f,1.32f,.12f),sand,Q.identity);
                            if(sign>0)
                            {
                                details.finish=11;
                                details.Box(new V(x+2*k,2.96f,1.36f),new V(1.53f,1.38f,.029f),0xFFE9AA,Q.identity);
                                details.finish=255;
                            }
                        }
                    }
                }
            }
            details.Rod(new V(8.69f,4.79f,0),new V(8.69f,5,0),.797f,.85f,0xF9BD59,14);
            details.Rod(new V(7,3.42f,0),new V(7,3.99f,0),.35f,.27f,0xFFA848,12);
            details.Oval(new V(7,3.99f,0),new V(.27f,.15f,.27f),sand);
            Part("Sills and brass",details,train);
            line.rod=Part("Connecting rod",crank,train);
            line.smoke=new Transform[17];
            for(int i=0;i<line.smoke.Length;i++)
            {
                var steam=new InkMesh();
                steam.Oval(V.zero,new V(.71f,.73f,.75f),0xFFF6E0,9,6);
                steam.Oval(new V(.44f,.03f,.14f),V.one*.41f,0xFFFBEC);
                steam.Oval(new V(-.35f,.13f,.29f),V.one*.511f,0xF0EDF0);
                line.smoke[i]=Layer("Steam "+i,steam.Bake("Silver steam "+i),enamel,bridge,false);
            }
            line.Sample(0);
        }
    }
}
