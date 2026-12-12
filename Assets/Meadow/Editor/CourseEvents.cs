using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Events()
        {
            var m=new InkMesh();
            void Lane(float a,float b,float left,float right,int tint,float height=.062f)
            {
                for(float s=a;s<b;s+=.5f)
                {
                    float e=Min(b,s+.5f);
                    m.Face(At(s,left,height),At(e,left,height),At(e,right,height),At(s,right,height),tint);
                }
            }
            switch(n)
            {
                case 1:
                    // A short inside line on grass. Its normal off-road drag makes it a dash decision.
                    for(int i=0;i<66;i++)
                    {
                        float s=92+i*.5f;
                        float u=Sin(PI*i/66);
                        Lane(s,s+.5f,5.97f,7.37f,i%8<4?0xA2C75A:0xADD06B,.052f);
                        Lane(s,s+.5f,7.37f,8.32f,0x9AC15B,.052f);
                        if(i%10==0)
                        {
                            V p=At(s,6.66f+.45f*u,.084f);
                            m.Triangle(p-Right(s)*.42f,p+t.Forward(s)*1.2f,p+Right(s)*.42f,white);
                        }
                    }
                    break;
                case 2:
                    // White water points to the original outside panels. Pink petals lead to the inside items.
                    for(int k=0;k<9;k++)
                    {
                        float s=337+2.67f*k;
                        V p=At(s,3.1f,.07f);
                        for(int j=0;j<5;j++)
                            m.Oval(p+new V(Sin(j*1.257f),0,Cos(j*1.257f))*.25f,new V(.22f,.019f,.21f),0xFFB7CD);
                        m.Oval(p+up*.016f,new V(.17f,.032f,.17f),white);
                    }
                    break;
                case 3:
                    for(int i=0;i<2;i++)
                    {
                        int side=2*i-1;
                        float a=i==0?304:384,b=i==0?343:418;
                        Lane(a,b,side*2.6f,side*5.1f,0x9B5136,.074f);
                        for(float s=a;s<b;s+=3.1f)
                        {
                            var f=t.Forward(s);
                            V r=Right(s),p=At(s,side*3.85f,.12f);
                            for(int j=-2;j<=2;j++)
                            {
                                V d=f*Cos(j*.65f)+r*Sin(j*.65f);
                                m.Triangle(p-r*.31f,p+d*(1.32f-Abs(j)*.19f),p+r*.31f,gold);
                            }
                        }
                    }
                    break;
                case 4:
                    const float end=TourStage.Takeoff;
                    V Ramp(float s,float x)=>At(s,x,.042f+TourStage.Launch(s,x));
                    var ramp=new InkMesh();
                    float[] sides={.9f,1.7f,3.2f,4.65f,5.45f};
                    for(int i=0;i<40;i++)
                    {
                        float s=end-10+i*.25f;
                        for(int j=1;j<5;j++)
                        {
                            float a=sides[j-1],b=sides[j];
                            ramp.Face(Ramp(s,a),Ramp(s+.25f,a),Ramp(s+.25f,b),Ramp(s,b),
                                j==1 || j==4?(i%8<4?white:trim):i%5==0?0x99634A:0xC6824B);
                        }
                    }
                    var board=Part("Jump ramp",ramp);
                    board.gameObject.AddComponent<MeshCollider>().sharedMesh=board.GetComponent<MeshFilter>().sharedMesh;
                    for(int j=0;j<3;j++)
                    {
                        float s=end-7+j*2.38f;
                        for(int k=-1;k<=1;k+=2)
                            m.Face(Ramp(s,3.2f)+up*.04f,Ramp(s+.72f,3.2f)+up*.04f,
                                Ramp(s-.24f,3.2f+1.38f*k)+up*.04f,Ramp(s-1,3.2f+1.38f*k)+up*.04f,white);
                    }
                    m.Face(Ramp(end,1.7f),Ramp(end,4.65f),At(end,4.65f),At(end,1.7f),ink);
                    break;
                case 5:
                    var track=Node("Rock crossing");
                    track.SetPositionAndRotation(At(TourStage.Rock,0),Face(TourStage.Rock));
                    stage.boulder=Node("Rolling stone",track);
                    var stone=new InkMesh();
                    stone.Oval(V.zero,V.one*1.07f,0x735377,12,8);
                    stone.finish=12;
                    for(int k=0;k<6;k++)
                        stone.Rod(Rad(k*PI/3)*.87f,Rad(k*PI/3)*1.14f,.29f,.08f,0x77E7FD,5);
                    Part("Quartz",stone,stage.boulder);
                    for(int k=-6;k<6;k++)
                    {
                        Lane(288,288.44f,k,k+.68f,gold);
                        Lane(293.56f,294,k,k+.68f,gold);
                    }
                    break;
                case 6:
                    for(int row=0;row<2;row++)
                        for(int j=0;j<=18;j++)
                        {
                            float s=t.Length*(row==0?.312f:.565f)+j-9;
                            float x=(row==0?1:-1)*3.25f*Cos((j-18)*PI/18);
                            V p=At(s,x,.06f);
                            for(int l=0;l<4;l++)
                                m.Disk(p+new V(Sin(1.57f*l),0,Cos(1.57f*l))*.19f,.16f,.16f,
                                    j%2==0?0xFFF3BA:0xFFB0C8,7);
                            m.Disk(p+up*.014f,.13f,.13f,gold);
                        }
                    break;
                case 7:
                    Transform pivot=Node("Festival pivot");
                    pivot.SetPositionAndRotation(At(TourStage.Pivot,5.84f),Face(TourStage.Pivot));
                    stage.arm=Node("Lantern arm",pivot);
                    var lanterns=new InkMesh();
                    lanterns.Rod(-up,up*1.76f,.32f,.23f,ink);
                    lanterns.Beam(up*1.39f,up*1.39f-V.right*4.5f,.15f,.18f,gold);
                    for(int i=1;i<=5;i++)
                    {
                        V p=-V.right*.90f*i+up;
                        lanterns.finish=12;
                        lanterns.Oval(p,new V(.36f,.46f,.36f),i%2==0?gold:0xFF463F);
                        lanterns.finish=255;
                        lanterns.Rod(p-up*.41f,p-up*.5f,.21f,.21f,ink);
                    }
                    Part("Lanterns",lanterns,stage.arm);
                    for(int j=0;j<20;j++)
                    {
                        float a=PI*j/20,b=a+.10f;
                        V Line(float angle,float radius)=>At(TourStage.Pivot+Cos(angle)*radius,5.84f-Sin(angle)*radius,.084f);
                        m.Face(Line(a,4.37f),Line(a,4.57f),Line(b,4.57f),Line(b,4.37f),gold);
                    }
                    break;
                case 8:
                    m.finish=20;
                    foreach(Vector2 g in TourStage.Gates)
                    {
                        V p=At(g.x,g.y);
                        V Ring(float a)=>p+Right(g.x)*2.5f*Cos(a)+up*(1.65f+2.55f*Sin(a));
                        for(int j=3;j<17;j++)
                        {
                            V a=Ring(PI*j/20),b=Ring(PI*(j+1)/20);
                            m.Rod(a,b,.115f,.115f,j%2==0?0x90E8FF:0xFFFBCB);
                        }
                        V q=p+up*4.2f;
                        for(int j=0;j<10;j++)
                        {
                            V Tip(int k)=>q+Face(g.x)*Rad(PI*k/5+PI*.5f)*(k%2==0?.96f:.43f);
                            m.Triangle(q,Tip(j),Tip(j+1),gold);
                        }
                        Lane(g.x-.34f,g.x+.34f,g.y-2.5f,g.y+2.5f,0x70DBFC);
                    }
                    break;
                default: return;
            }
            Layer("Course cues",m.Bake("Course cues"),enamel,null,false);
        }
    }
}
