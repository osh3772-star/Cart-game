using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Six facets, a darker root, an offset crown and reflected facets.
        // Unshared vertices keep the folded edges sharp without cone-like normals.
        static void Spar(InkMesh m,V basePoint,V axis,float radius,bool violet,float roll)
        {
            Q frame=Q.FromToRotation(up,axis.normalized)*Q.Euler(0,roll,0);
            V Rim(int j,float k,float r)=>basePoint+axis*k+frame*Around(PI*j/3)*r;
            V tip=basePoint+axis+frame*V.right*radius*.31f;
            int root=violet?0x462D72:0x244D72,body=violet?0x9C60CE:0x129FA6;
            int side=violet?0xD090ED:0x5ADCCD,cap=violet?0xFEBAEE:0xABFBE3;
            m.finish=212;
            for(int j=0;j<6;j++)
            {
                float a=.681f+.084f*Sin(j*2.09f+roll),b=.681f+.084f*Sin((j+1)*2.09f+roll);
                V low=Rim(j,0,radius*.83f),next=Rim(j+1,0,radius*.83f);
                V high=Rim(j,a,radius),end=Rim(j+1,b,radius);
                int color=j%3==0?cap:j%3==1?side:body;
                int v=m.Add(low,root);
                m.Add(high,color); m.Add(end,color); m.Add(next,j%3==0?body:root);
                m.Tri(v,v+1,v+2); m.Tri(v,v+2,v+3);
                v=m.Add(high,j%2==0?cap:side);
                m.Add(tip,0xFFFAE2); m.Add(end,j%2==0?side:body);
                m.Tri(v,v+1,v+2);
                if(j==1 || j==4)
                {
                    V p=V.Lerp(low,high,.46f);
                    V off=(high-basePoint-axis*a).normalized*.009f;
                    m.Triangle(p+off,high+off,V.Lerp(high,end,.091f)+off,cap);
                }
            }
            m.finish=255;
        }

        void Grottoes(InkMesh m)
        {
            var seed=new System.Random(2307);
            float R(float a,float b)=>Lerp(a,b,(float)seed.NextDouble());
            var roof=new InkMesh();
            foreach(int site in MineralSeam.Sites)
            {
                int s=Abs(site), side=site<0?-1:1;
                V p=At(s,side*9.64f);
                if(!Open(p,.3f)) continue;
                var q=Face(s);
                bool violet=MineralSeam.Amethyst(site);
                int glow=violet?0xED86FA:0x46F9DA;
                for(int j=-3;j<=3;j++)
                {
                    bool pit=Courses.CourseDrop.Open(t.CourseId,s,side,3);
                    V basePoint=At(s+j*.94f,side*(R(9.68f,10.69f)+(pit?1.61f:0)),pit?-1.2f:-.21f);
                    if(pit) m.Rod(basePoint-up*5,basePoint,.93f,1.17f,0x433E62,7);
                    m.Oval(basePoint,new V(R(.82f,1.58f),R(.59f,1.41f),R(.98f,1.59f)),j%2==0?0x4C4167:0x34375A,9,5);
                    float h=R(1.94f,4.02f)*(1-Abs(j)*.138f);
                    V axis=q*new V(R(-.39f,.31f)*side,h,.39f*j);
                    Spar(m,basePoint+up*.43f,axis,R(.32f,.76f),violet,R(0,120));
                    if(j%2==0)
                        Spar(m,basePoint+q*new V(-.61f*side,.41f,.32f),axis*.58f-V.right*.13f,.27f,!violet,37);
                }
                Glow(p+up*2.37f,4.16f,glow,106);
                Glow(p+up*1.52f-Right(s)*side*.78f,2.44f,glow,77,up*5.41f,3.23f);
            }

            // Vary both the size and the spacing of hanging deposits. The ceiling
            // receives local bounce and does not cast a row of hard sunlight spots.
            foreach(int site in new[]{-23,49,71,-114,137,-212,258,332,-343,355,-361,376,409,-456,491})
            {
                float s=Abs(site);
                int sign=site<0?-1:1;
                bool violet=MineralSeam.Amethyst(site);
                V a=At(s,sign*6.4f,10.67f);
                roof.Oval(a+up*2.6f,new V(4.4f,3.31f,6.74f),0x2F294C,12,6);
                for(int j=-5;j<=5;j++)
                {
                    float h=R(1.81f,4.96f)*(1-Abs(j)*.087f);
                    V root=At(s+.893f*j,sign*R(4.49f,8.05f),R(10.38f,11.6f));
                    V tip=root+Face(s)*new V(R(-.88f,.81f),-h,R(-.76f,.91f));
                    roof.Rod(root+up*2,root+(tip-root)*.56f,R(.98f,1.47f),.49f,j%3==0?0x493668:0x363054,7);
                    Spar(roof,V.Lerp(root,tip,.27f),(tip-root)*.73f,R(.28f,.69f),j%4==0?!violet:violet,j*19);
                    if(j%3==0) Glow(tip+up*.61f,2.16f,violet?0xFF92F1:0x67EDFF,95);
                }
            }
            Layer("Pendant quartz",roof.Bake("Pendant quartz"),enamel,null,false);
        }

        // The gallery's crane wheels turn above the roadway. Leave the warning
        // arch and its approach free of machinery so the sliding rock reads first.
        void OreGallery(InkMesh m)
        {
            const int metal=0x415179,bronze=0xD5783D,brass=0xF9BB51;
            int id=0;
            foreach(int s in MineralSeam.Lifts)
            {
                V left=At(s,-7.71f,6.5f),right=At(s,7.71f,6.5f);
                V side=Right(s),back=Face(s)*V.back;
                V high=At(s,0,8.16f);
                foreach(int sign in new[]{-1,1})
                {
                    V p=sign<0?left:right;
                    V join=high+side*sign*4.14f;
                    m.Beam(p-up*7.21f,p,.63f,.97f,metal);
                    m.Beam(p,join,.69f,.86f,0x633C48);
                    m.Beam(p-up*2.09f,join,.36f,.49f,bronze);
                    for(int j=0;j<4;j++)
                    {
                        V pos=p-up*j*1.63f;
                        m.Rod(pos-up*.23f,pos,.59f,.59f,bronze,8);
                        m.Oval(pos+back*.544f-up*.11f,V.one*.104f,brass,6,4);
                    }
                    // Hammered brass gussets, ties and a pendant lamp.
                    V frontFace=back*.528f;
                    V corner=p+frontFace;
                    m.Triangle(corner+side*sign*.28f,corner-side*sign*1.62f+up*.707f,corner-up*1.39f,0xAE5E38);
                    m.Beam(corner-up*1.37f,corner-side*sign*1.62f+up*.68f,.12f,.092f,brass);
                    foreach(float h in new[]{.058f,-.71f})
                        m.Oval(corner+up*h+back*.036f,V.one*.119f,brass,8,4);
                    V lamp=p-sign*side*1.38f-up*.11f;
                    m.Rod(lamp,lamp+up*.77f,.038f,.038f,metal,5);
                    m.finish=14;
                    m.Oval(lamp-up*.463f,new V(.33f,.574f,.33f),0xFFAB39,9,6);
                    m.finish=255;
                    foreach(float h in new[]{-.087f,-.88f})
                        m.Rod(lamp+up*h,lamp+up*(h+.128f),.395f,.326f,metal,8);
                    Glow(lamp-up*.47f,2.87f,0xFFAC59,189);
                    Glow(lamp-up,1.16f,0xFF9932,104,side*sign*.56f-up*5.81f,2.94f);
                }
                m.Beam(high+side*4.31f,high-side*4.31f,.69f,1.47f,0x573952);
                for(int k=-1;k<=1;k++)
                {
                    V hub=high+side*2.731f*k+back*.75f;
                    float size=k==0?1.59f:1.047f;
                    var wheel=Motion("Lift gears",hub,Face(s),V.forward*(k==0?13:-19.5f));
                    var gear=new InkMesh();
                    int teeth=k==0?18:12;
                    gear.Rod(V.back*.139f,V.forward*.29f,.309f,.375f,metal,12);
                    for(int j=0;j<teeth;j++)
                    {
                        float a=2*PI*j/teeth;
                        V d=Rad(a);
                        V rim=d*size;
                        gear.Beam(rim,Rad(a+2*PI/teeth)*size,.28f,.191f,bronze);
                        gear.Box(d*(size+.129f),new V(.34f,.261f,.245f),brass,Q.Euler(0,0,a*Rad2Deg));
                        if(j%3==0)
                        {
                            gear.Beam(V.zero,rim,.147f,.168f,brass);
                            gear.Oval(rim+V.back*.15f,V.one*.082f,white,6,4);
                        }
                    }
                    gear.finish=23;
                    gear.Rod(V.back*.14f,V.back*.19f,.163f,.158f,0xFFBF5D,10);
                    Part("Copper lift "+id++,gear,wheel);
                }
            }
            var lines=stage.performance.lines=new KartUnity.Courses.TourMotion.OreLine[4];
            int index=0;
            foreach(int start in new[]{10,131,349,457})
            {
                int sign=start==10 || start==349?-1:1;
                V Rail(float s,float offset,float h)=>At(s,sign*(8.21f+offset),h);
                int span=start==131?14:start==349?36:29;
                for(int s=start;s<start+span;s++)
                {
                    V a=Rail(s,-.94f,.25f),b=Rail(s,.94f,.25f);
                    m.Beam(a,b,.21f,.22f,0x894D3C);
                    foreach(float x in new[]{-.59f,.59f})
                    {
                        m.Beam(Rail(s,x,.42f),Rail(s+1,x,.42f),.142f,.155f,metal);
                        m.Beam(Rail(s,x,.511f),Rail(s+1,x,.511f),.092f,.04f,0xADAED4);
                    }
                }
                // Resample the authored rail, not the road axis. A single
                // timetable keeps adjacent trucks spaced even on the bends.
                var line=lines[index++]=new KartUnity.Courses.TourMotion.OreLine();
                var points=new V[span+1];
                var lengths=new float[points.Length];
                for(int i=0;i<=span;i++)
                {
                    points[i]=Rail(start+i,0,.53f);
                    if(i>0) lengths[i]=lengths[i-1]+V.Distance(points[i-1],points[i]);
                }
                line.length=lengths[span];
                line.rail=new V[span*8+1];
                line.phase=start==349?1.26f:start*.412f;
                int segment=1;
                for(int i=0;i<line.rail.Length;i++)
                {
                    float distance=i*line.length/(line.rail.Length-1);
                    while(segment<span && lengths[segment]<distance) segment++;
                    float u=InverseLerp(lengths[segment-1],lengths[segment],distance);
                    line.rail[i]=V.Lerp(points[segment-1],points[segment],u);
                }
                int count=Min(start==131?1:start==349?3:2,Max(1,FloorToInt((line.length-8)/5.15f)+1));
                line.carts=new Transform[count];
                line.axles=new Transform[count*2];
                for(int i=0;i<count;i++)
                {
                    int s=start+4+i*6;
                    string label="Ore truck "+start+"."+i;
                    var truck=line.carts[i]=Node(label);
                    var q=Q.identity;
                    V P(float x,float y,float z)=>new V(x,y,z);
                    for(int k=0;k<2;k++)
                    {
                        var wheels=new InkMesh();
                        foreach(int side in new[]{-1,1})
                        {
                            V c=V.right*side*.59f;
                            wheels.Rod(c-V.right*.112f,c+V.right*.112f,.431f,.431f,0x293553,12);
                            wheels.Rod(c+V.right*.12f*side,c+V.right*.162f*side,.293f,.286f,0xB06135,10);
                            wheels.Oval(c+V.right*.175f*side,V.one*.108f,gold,6,4);
                            for(int j=0;j<5;j++)
                            {
                                float a=j*PI*.4f;
                                V hub=c+V.right*.172f*side;
                                wheels.Beam(hub,hub+new V(0,Cos(a),Sin(a))*.257f,.051f,.044f,brass);
                            }
                        }
                        var axle=line.axles[2*i+k]=Part(label+" axle "+k,wheels,truck);
                        axle.localPosition=new V(0,.432f,k==0?-1.06f:1.06f);
                    }
                    var shell=new InkMesh();
                    shell.Box(P(0,.796f,0),new V(1.67f,.235f,3.19f),metal,q);
                    for(int row=0;row<4;row++)
                    {
                        shell.finish=213;
                        shell.Box(P(0,1.05f+row*.348f,0),new V(1.639f+row*.083f,.318f,3.01f+row*.137f),
                            row==3?0xD98854:row%2==0?0xAA5D4D:0x894447,q);
                        shell.finish=255;
                    }
                    foreach(int side in new[]{-1,1})
                    {
                        V stripe=P(side*.878f,1.563f,0);
                        shell.Box(stripe,new V(.098f,.132f,3.51f),brass,q);
                        for(int k=-1;k<=1;k++)
                        {
                            shell.Beam(P(side*.815f,.91f,k*1.29f),P(side*.975f,2.256f,k*1.41f),.131f,.173f,metal);
                            shell.Oval(P(side*1.016f,1.56f,k*1.36f),V.one*.101f,brass,6,4);
                        }
                    }
                    // Enamel insignia on the end of the skip.
                    shell.Rod(P(0,1.61f,-1.658f),P(0,1.61f,-1.727f),.529f,.507f,0xF5B455,12);
                    shell.Rod(P(0,1.61f,-1.727f),P(0,1.61f,-1.759f),.446f,.462f,0x284453,12);
                    for(int j=0;j<8;j++)
                    {
                        V Point(int i)=>P(0,1.61f,-1.768f)+q*Rad(i*PI/4)*(i%2==1?.144f:.38f);
                        shell.Triangle(P(0,1.61f,-1.768f),Point(j),Point(j+1),j%2==0?0xFFEDAA:0xFFAE38);
                    }
                    for(int k=0;k<7;k++)
                    {
                        var basePoint=P(.43f*Sin(k*2.3f),2.18f,(k-3)*.395f);
                        var spike=q*new V(.171f*Cos(s+k),.743f+.39f*Cos(k*2.31f+s),.22f*Sin(k*3.18f));
                        Spar(shell,basePoint,spike*(1.34f+.28f*Cos(s)),.28f,(s+k)%3==0,s+32*k);
                    }
                    Part(label+" hopper",shell,truck);
                }
                line.Sample(0);
            }

            Grottoes(m);
        }
    }
}
