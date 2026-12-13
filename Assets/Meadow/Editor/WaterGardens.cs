using UnityEngine;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void WaterGardens(InkMesh m,TravelProfile water)
        {
            var rand=new System.Random(40521+n);
            float R(float a,float b)=>Lerp(a,b,(float)rand.NextDouble());
            bool moon=n==2;
            foreach(int side in new[]{-1,1})
            {
                // The lake has suspended seed pods. The stream has slate shelves,
                // fronds and long, split willow roots which hang into the water.
                for(float s=water.Start+13;s<water.End-10;s+=R(1.81f,3.33f))
                {
                    float depth=water.Depth(s,t.Sample(s).y);
                    if(depth<1.18f) continue;
                    float h=R(.59f,.84f)*depth;
                    V rim=At(s,side*8.84f,h);
                    V bed=At(s,side*8.42f,.075f);
                    var q=Face(s);
                    int rock=moon?0x206597:0x417B80;
                    float phi=R(0,2*PI);
                    if(moon || Cos(s*2)<.54f)
                    {
                        m.finish=216;
                        m.Oval(bed+up*(h*.38f),new V(1.37f,h*.69f,1.71f),rock,10,5);
                        m.Oval(rim,new V(1.18f,.613f,1.38f),moon?0x417AAD:0x599889,9,5);
                        m.finish=255;
                    }
                    if(moon)
                    {
                        V seed=At(s,side*7.38f,R(.51f,.83f)*depth);
                        m.Rod(bed,seed,.057f,.033f,0x439982,6);
                        var c=rand.Next(2)==0?0xFFABCB:0xFFDA75;
                        V jewel=seed+up*.29f;
                        m.finish=11;
                        m.Oval(jewel,new V(.179f,.264f,.17f),c,9,5);
                        m.finish=255;
                        for(int j=0;j<6;j++)
                        {
                            V p=seed+Around(j*PI/3+phi)*.291f+up*.284f;
                            m.Rod(seed,p,.091f,.039f,j%2==0?0x57D6BC:0x86F1E0,6);
                        }
                        Glow(jewel,1.96f,c,147);
                        if(depth>3 && Cos(s)>.45f)
                        {
                            // At the exit the camera rises through the surface before
                            // the rear axle. Keep pads on the banks of that slope.
                            float bank=SmoothStep(5.27f,7.87f,InverseLerp(water.End-36,water.End-25,s));
                            V end=At(s+1.84f,side*bank);
                            end.y=water.Level-.139f;
                            var r=R(1.04f,1.53f);
                            Lotus(m,end+up*.17f,r,true);
                            for(int j=0;j<16;j++)
                            {
                                V edge=end+Around(j*PI/8)*r*.922f;
                                m.Triangle(end,edge,end+Around((j+1)*PI/8)*r*.922f,j%3==0?0x47A995:0x327C84);
                                if(j%2==0) m.Rod(end-up*.042f,edge,.046f,.006f,0x59B69A,5);
                            }
                            Glow(end-up*.19f,1.413f,0xBCFDF8,113,q*new V(-side*2.44f,-3.99f,1.91f),.57f);
                        }
                    }
                    else
                    {
                        V basePt=At(s,side*9.46f,depth+.351f);
                        int leaves=rand.Next(3,9);
                        for(int k=0;k<leaves;k++)
                        {
                            V dir=Around(phi+k*2.39f);
                            V knee=basePt+dir*.61f-q*V.right*(side*1.57f)-up*R(.76f,1.39f);
                            V end=knee+dir*.28f-up*R(.53f,1.56f);
                            m.Rod(basePt,knee,.116f,.081f,0x766A4C,6);
                            m.Rod(knee,end,.082f,.029f,0x9E7F56,6);
                            for(int j=0;j<4;j++)
                            {
                                V a=V.Lerp(knee,end,j*.218f);
                                V b=a+dir*(j%2==0?.31f:-.33f)-up*.48f;
                                m.Frond(a,b,b,a-up*.22f,j%2==0?0x7BC651:0x2D9971,164,176);
                            }
                        }
                        if(depth>3.41f && Sin(s)>.2f)
                        {
                            V eye=At(s,side*3.29f);
                            eye.y=water.Level-.08f;
                            Glow(eye,1.79f,0x9FF3EB,102,q*new V(-1.67f,-4.31f,.57f),.49f);
                            for(int j=0;j<19;j++)
                            {
                                var p=At(s+R(-1.08f,1.31f),side*R(6.15f,7.43f),R(.64f,depth));
                                m.finish=31;
                                m.Oval(p,V.one*R(.041f,.11f),0x99F5FC,6,4);
                                m.finish=255;
                            }
                        }
                    }
                }
            }
        }
    }
}
