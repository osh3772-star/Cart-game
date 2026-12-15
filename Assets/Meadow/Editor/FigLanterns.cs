using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void FigLanterns(InkMesh m,float s,int section)
        {
            // The overhead vines hang from the inner face of the trunk, clear of the
            // chase camera. A warmer pool marks the way out of the blue interior.
            float hue=InverseLerp(6,9,section);
            foreach(int side in new[]{-1,1})
            {
                V Edge(float a,float depth,float z)
                {
                    var theta=a*PI*.5f;
                    return At(s+z,side*(8.095f-depth)*Cos(theta),1.24f+(4.89f-depth)*Sin(theta));
                }
                if(section%3==0)
                {
                    for(int j=0;j<21;j++)
                    {
                        float u=j/21f;
                        V a=Edge(u,.15f*Sin(j*1.54f),0),b=Edge(u+1/21f,.15f*Sin((j+1)*1.54f),0);
                        m.Rod(a,b,.173f,.182f,0x356055,8);
                        if(j%2==0)
                        {
                            V v=V.Lerp(a,b,.41f);
                            m.Oval(v,new V(.44f,.24f,.48f),j%4==0?0x268169:0x448C51,9,5);
                            if(j>3 && j%4==0)
                            {
                                V candle=v-up*.43f;
                                m.finish=13;
                                m.Oval(candle,new V(.171f,.292f,.178f),0xFFC965,8,5);
                                m.finish=255;
                                Glow(candle,1.42f,0xFFAB4B,119);
                            }
                        }
                    }
                }
                // Three families of shelf fungi. Gills radiate into a scalloped
                // skirt which emits more light than the dotted upper cap.
                for(int j=0;j<4;j++)
                {
                    int idx=section*8+j*2+side+1;
                    float a=.067f+j*.124f+.061f*Cos(idx*2.05f);
                    float r=.52f+.47f*(.5f+.5f*Sin(1.731f*idx));
                    V p=Edge(a,-.358f,j*1.18f-1.22f);
                    var mount=p+Face(s)*new V(side*.92f,.07f,0);
                    m.finish=214;
                    m.Oval(mount,new V(1.287f,.66f,.972f),0x542E4B,10,5);
                    m.finish=255;
                    int body=hue>.55f?0xDE6892:idx%3==0?0x8659B5:0x167592;
                    int lip=hue>.55f?0xFFDC83:idx%3==0?0xF4A0FF:0x54FFE2;
                    V Ring(float f,float w,float h)=>p+r*((Right(s)*(-side*Cos(f)*1.24f)+
                        t.Forward(s)*Sin(f))*(w+.067f*Sin(f*5+idx))+up*(h+.079f*Sin(f*3+idx)));
                    const int cuts=14;
                    for(int k=0;k<cuts;k++)
                    {
                        float u=PI*(k/(float)cuts-.5f),v=u+PI/cuts;
                        V a1=Ring(u,1,0),b1=Ring(v,1,0),a2=Ring(u,.71f,.32f),b2=Ring(v,.71f,.32f);
                        m.Face(a1,b1,b2,a2,body);
                        m.Triangle(a2,b2,p+up*.42f*r,body);
                        m.finish=24;
                        V a0=Ring(u,.98f,-.114f),b0=Ring(v,.98f,-.114f);
                        m.Face(a0,b0,b1,a1,lip);
                        m.Triangle(a0,b0,p-up*.23f*r,k%2==0?lip:body);
                        m.finish=255;
                        if(k%3==1) m.Oval(a2+up*.027f,V.one*(r*.079f),0xFFF4DD,6,4);
                    }
                    Glow(p-Right(s)*side*.76f-up*.09f,r*2.45f,lip,119);
                }

                for(int patch=0;patch<2;patch++)
                {
                    float st=s+1.64f*patch;
                    if(Courses.CourseDrop.Open(t.CourseId,st,side,2)) continue;
                    var bed=At(st,side*7.64f,-.14f);
                    m.Oval(bed,new V(.89f,.5f,1.24f),0x24524A,9,5);
                    for(int j=0;j<4;j++)
                    {
                        var offset=Around(2.39f*j+section)*.43f;
                        var p=bed+offset;
                        var h=.65f+.96f*Abs(Cos(section*4.04f+patch+j*2));
                        var r=j==0?.52f:.294f;
                        V head=p+up*h+offset*.58f;
                        m.Rod(p,head,.121f,.067f,0xCAA9D4,7);
                        m.finish=12;
                        int light=section>=8?0xFFC75D:j%2==0?0x76F5EA:0xB5BDFB;
                        m.Oval(head,new V(.99f,.243f,.99f)*r,light,10,4);
                        m.finish=255;
                        m.Oval(head+up*r*.2f,new V(1,.537f,1)*r,j%2==0?0x2BABC0:0x925CD0,10,5);
                        for(int k=0;k<4;k++) m.Oval(head+(Around(k*1.57f)*.67f+up*.599f)*r,V.one*(.121f*r),0xFFF7B3,6,4);
                        if(j==0) Glow(head,1.49f,light,132);
                    }
                }
            }
        }
    }
}
