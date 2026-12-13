using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        static V Rad(float angle)=>new V(Cos(angle),Sin(angle),0);
        static readonly Q flat=Q.identity;

        void Landmarks(Texture2D panorama)
        {
            var m=new InkMesh();
            switch(n)
            {
                case 1:
                    Mill(m,new V(113,-.5f,-31),44,false);
                    PostClock(new V(-83,-.5f,72));
                    break;
                case 2:
                    Boat(new V(13,.04f,24),19,1.3f);
                    Boat(new V(-24,.05f,14),-51,.94f);
                    Boat(new V(-6,.05f,42),61,.73f);
                    Lighthouse(m,new V(41,-.6f,-53));
                    break;
                case 3:
                    AmberWoods(m);
                    break;
                case 5:
                    Crystals(m,panorama);
                    break;
                case 6:
                    Balloon(new V(-23,14,61),1.1f,0xFC8CA2);
                    Balloon(new V(95,17,-22),1.35f,0xFFAB42);
                    Balloon(new V(70,22,-46),.69f,0x8169CF);
                    Balloon(new V(45,13,88),.9f,0x54BBD0);
                    Balloon(new V(-103,9,-49),.78f,0xEC6E62);
                    break;
                case 7:
                    Wheel(m,new V(-21,22,72),20);
                    break;
                case 8:
                    Orrery(m,new V(17,13,-86),159);
                    Orrery(m,new V(-73,28,63),-58);
                    break;
                case 10:
                    Grove(m);
                    break;
            }
            if(n==1)
            {
                V p=KartUnity.Courses.TracksideCrew.Anchor(t,n);
                m.Rod(p-up*4,p-up*.18f,1.18f,1.24f,0x99572E,14);
                m.Rod(p-up*.65f,p-up*.54f,1.25f,1.25f,ink,14);
                m.Rod(p-up*.22f,p,1.38f,1.34f,0xF4BF73,14);
            }
            if(m.Count>0) StaticScenery("Landmarks",m);
        }

        void Mill(InkMesh m,V p,float angle,bool ranch)
        {
            float h=ranch?23:17;
            var rot=Q.Euler(0,angle,0);
            V top=p+up*h;
            if(ranch)
            {
                V Foot(int i)=>rot*new V(i%2==0?1:-1,0,i<2?1:-1);
                foreach(int j in new[]{0,1,2,3})
                {
                    V at(int k,float y)=>p+up*y+Foot(k)*(3.2f-2.5f*y/h);
                    m.Beam(at(j,0),at(j,h),.29f,.29f,ink);
                    for(int k=0;k<5;k++)
                    {
                        int adjacent=j^(j%3==0?1:2);
                        m.Beam(at(j,h*k/5),at(adjacent,h*(k+1)/5),.16f,.16f,0xA75C43);
                        m.Beam(at(j,h*k/5),at(adjacent,h*k/5),.16f,.16f,ink);
                    }
                }
                m.Box(top-up*1.9f,new V(3.8f,.48f,3.8f),accent,rot);
            }
            else
            {
                m.Rod(p-up*2,top,6.6f,3.7f,white,14);
                m.Rod(p,up*2+p,6.7f,6.5f,0x906145,14);
                m.Rod(top-up*1.85f,top+up*4.5f,5.1f,.38f,0xE66340,14);
                m.Rod(top-up*2,top-up*1.51f,5.2f,5.17f,0xA74134,14);
                for(int i=0;i<10;i++)
                {
                    var r=Q.Euler(0,36*i,0);
                    m.Box(p+up*8+r*V.forward*5.23f,new V(1.35f,2.4f,.21f),ink,r);
                }
            }
            float z=ranch?-2.2f:-5.12f;
            V hub=top+rot*V.forward*z;
            m.Rod(top,hub,.61f,.61f,ink);
            var mount=Motion("Rotor",hub,rot,V.forward*(ranch?36:18));
            var wings=new InkMesh();
            int count=ranch?14:4;
            for(int j=0;j<count;j++)
            {
                V d=Rad(2*PI*j/count),e=new V(-d.y,d.x,0);
                float r=ranch?7:11.5f;
                wings.Beam(V.zero,d*r,.25f,.25f,0x6A4333);
                wings.Face(d*2,d*r,d*r+e*2,d*2+e*(ranch?.4f:1.4f),ranch&&j%3==1?0xE85F48:white);
                if(!ranch)
                    for(int k=0;k<6;k++) wings.Beam(d*(3+k*1.5f),d*(3+k*1.5f)+e*(1.5f+.098f*k),.11f,.11f,0xA26743);
            }
            wings.Oval(-V.forward*.37f,V.one*1.19f,trim);
            Part("Sails "+moving.Count,wings,mount);
        }

        void Boat(V pos,float yaw,float scale)
        {
            var obj=Motion("Marsh skiff",pos,Q.Euler(0,yaw,0),new V(1.6f,.09f,0));
            obj.localScale=V.one*scale;
            var m=new InkMesh();
            m.Oval(V.zero,new V(4.7f,1.13f,1.61f),0xBB5348,16,6);
            m.Oval(up*.56f,new V(4.46f,.71f,1.5f),white,16,5);
            m.Rod(up,up*10,.14f,.105f,ink);
            m.Triangle(new V(.22f,1.84f,0),new V(.22f,9.78f,0),new V(3.91f,1.84f,0),trim);
            m.Triangle(new V(-.23f,1.64f,0),new V(-.23f,8.42f,0),new V(-3.49f,1.64f,0),white);
            m.Triangle(up*10,up*9.09f,new V(-2.15f,9.41f,0),gold);
            Part("Sailboat "+moving.Count,m,obj);
        }

        void Lighthouse(InkMesh m,V p)
        {
            for(int i=0;i<6;i++)
                m.Rod(p+up*i*3,p+up*(i+1)*3,4-.32f*i,4-.32f*(i+1),i%2==0?0xF26351:white,16);
            m.Rod(p+up*18,p+up*18.75f,3.61f,3.61f,ink,16);
            m.Rod(p+up*18.75f,p+up*21.7f,2.2f,2.2f,0xFFE995,16);
            m.Rod(p+up*21.7f,p+up*24.7f,3.22f,.04f,0xD83323,16);
        }

        void AmberWoods(InkMesh m)
        {
            var random=new System.Random(913);
            float R(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
            V chest=At(413,-14.5f),clearing=At(75,18);
            bool Gap(V p)=>V.ProjectOnPlane(p-chest,up).sqrMagnitude<145 ||
                V.ProjectOnPlane(p-clearing,up).sqrMagnitude<169;
            // Unequal spacing preserves the views across the stream and the chest.
            foreach(int side in new[]{-1,1})
            {
                for(float s=R(4,14);s<t.Length;s+=R(9.7f,16.4f))
                {
                    if(side<0 && s>384 && s<441 || side>0 && s>38 && s<103 || s>523 && s<567) continue;
                    float x=side*R(12.6f,16.5f);
                    V p=Soil(s,x,.23f);
                    float k=R(.89f,1.52f);
                    if(Gap(p) || !Open(p,k*3.22f) || p.y<t.Sample(s).y-3.6f) continue;
                    int tone=random.Next(6);
                    PaintedWood.Tree(m,p,k,R(0,12),tone<3?3:tone==5?5:4,true);
                    V rim=Soil(s+R(1.2f,4f),x*.83f,.17f);
                    if(!Gap(rim) && Open(rim,1.85f))
                        PaintedWood.Hedge(m,rim,R(.86f,1.22f),s,tone==3);
                }
                for(float s=R(3,15);s<t.Length;s+=R(11,21))
                {
                    if(side<0 && s>385 && s<440 || side>0 && s>44 && s<98) continue;
                    V p=Soil(s,side*R(21,32),.33f);
                    if(Gap(p) || !Open(p,6.48f)) continue;
                    PaintedWood.Tree(m,p,R(1.17f,2.1f),R(0,7),random.Next(3,6),false);
                }
            }
        }

        void Crystals(InkMesh m,Texture2D landscape)
        {
            // Curved backlit views into the deep gallery, set between projecting crystals.
            var light=new Material(Source<Shader>("Assets/Tour/Gallery.shader")){name="Crystal gallery",mainTexture=landscape};
            ctx.AddObjectToAsset("gallery",light);
            foreach(float s in new[]{44,93,193,251,308,454})
            {
                int sign=(s==44 || s==93 || s==454)?-1:1;
                var v=new V[42];
                var uv=new Vector2[42];
                var indices=new int[120];
                for(int j=0;j<=20;j++)
                {
                    float u=j/20f;
                    float st=s+sign*(u-.5f)*22;
                    V p=At(st,sign*10.4f,-.62f);
                    v[2*j]=p;
                    v[2*j+1]=p+up*9.8f;
                    uv[2*j]=new Vector2(u,0);
                    uv[2*j+1]=new Vector2(u,1);
                    if(j==20) continue;
                    if(j%2==0)
                    {
                        V foot=At(st,sign*10.06f,-.24f);
                        m.Rod(foot,foot+up*9.21f,.128f,.128f,0x242439,10);
                    }
                    int k=j*2;
                    int[] ix={k,k+1,k+2,k+2,k+1,k+3};
                    ix.CopyTo(indices,6*j);
                    m.Beam(p+up*9.75f,At(st+sign*1.1f,sign*10.4f,9.13f),.75f,.69f,ink);
                }
                var mesh=new Mesh{name="Crystal window",vertices=v,uv=uv,triangles=indices};
                mesh.RecalculateNormals();
                Layer("Window "+s,mesh,light,null,false);
                for(int k=-1;k<=1;k+=2)
                {
                    var p=At(s+k*11,sign*10.35f,-1);
                    for(int j=0;j<7;j++)
                    {
                        V a=p+Right(s)*(.85f*Sin(j*1.53f))+t.Forward(s)*(j-3)*.82f;
                        V b=a+up*(4+6*Sin(j*PI/6))+t.Forward(s)*(j-3)*.48f;
                        Spar(m,a,b-a+up*1.51f,.73f+Sin(j*2)*.126f,j%3==1,j*17);
                        if(j%2==1) Glow(b-up,2.23f,j%3==1?0xDF86FD:0x80FACF,113);
                    }
                }
            }
        }

        void Balloon(V p,float scale,int tint)
        {
            var obj=Motion("Paper aerostat",p,flat,new V(1.22f,1.7f,0));
            obj.localScale=V.one*scale;
            var m=new InkMesh();
            for(int j=0;j<32;j++)
            {
                V Point(int i,int k)
                {
                    float a=i*PI/16,f=k*PI/16;
                    float r=5.4f*Sin(f)*(1-.27f*Cos(f));
                    return new V(Cos(a)*r,7.35f*(1-Cos(f)),Sin(a)*r);
                }
                for(int k=2;k<16;k++)
                    m.Face(Point(j,k),Point(j,k+1),Point(j+1,k+1),Point(j+1,k),j%8<4?tint:white);
            }
            m.Rod(up*1.32f,up*.38f,1.75f,1.14f,tint,16);
            for(int i=0;i<4;i++)
            {
                var d=new V(i%2==0?1:-1,0,i<2?1:-1);
                m.Rod(d*1.24f+up,d-up*2.5f,.055f,.055f,ink);
            }
            m.Box(-up*3,new V(2.3f,1.61f,2.3f),0xBB704A,flat);
            m.Box(-up*2.25f,new V(2.41f,.24f,2.41f),gold,flat);
            Part("Balloon "+moving.Count,m,obj);
        }

        void Wheel(InkMesh supports,V p,float yaw)
        {
            Q rot=Q.Euler(0,yaw,0);
            for(int k=-1;k<=1;k+=2)
                supports.Beam(p,p+rot*new V(k*13,-24,0),1.65f,1.65f,0x614884);
            const float spin=6.8f;
            var wheel=Motion("Lantern wheel",p,rot,V.forward*spin);
            var pods=stage.performance.gondolas=new Transform[12];
            var m=new InkMesh();
            for(int j=0;j<48;j++)
            {
                V a=Rad(j*PI/24),b=Rad((j+1)*PI/24);
                m.Beam(15*a,15*b,.57f,.57f,0xD75376);
                m.Beam(13*a,13*b,.29f,.29f,gold);
                m.finish=15;
                m.Oval(a*15-V.forward*.44f,V.one*.34f,0xFFF7C8);
                m.finish=255;
                if(j%4!=0) continue;
                m.Rod(V.zero,15*a,.16f,.24f,white);
                // Independent suspension at each pin. The rim rotates and
                // the lantern cabins counter-rotate to keep the floor level.
                int index=j/4;
                m.Rod(a*15,a*16,.151f,.134f,gold);
                m.Rod(a*16,a*16+V.back*.93f,.217f,.19f,0x844255);
                var cabin=new InkMesh();
                int paint=index%3==0?0xEB4E69:index%3==1?0x109999:0xFD9832;
                V top=V.down*.296f,foot=V.down*2.709f;
                cabin.Rod(V.zero,top,.254f,.117f,0x6F3852,10);
                cabin.Rod(top,top-up*.612f,.49f,1.633f,paint,12);
                cabin.Rod(top-up*.588f,top-up*.73f,1.658f,1.643f,0xFFD286,12);
                cabin.finish=28;
                cabin.Rod(top-up*.687f,foot+up*.459f,1.48f,1.439f,0xFFE7AA,12);
                cabin.finish=255;
                cabin.Rod(foot+up*.469f,foot-up*.198f,1.536f,1.391f,paint,12);
                cabin.Rod(foot-up*.198f,foot-up*.377f,1.434f,1.089f,gold,12);
                for(int k=0;k<6;k++)
                {
                    V rim=Q.Euler(0,60*k,0)*V.forward;
                    cabin.Rod(top-up*.631f+rim*1.469f,foot+up*.406f+rim*1.428f,.078f,.077f,paint,7);
                    cabin.Oval(foot+up*.127f+rim*1.475f,V.one*.095f,white,6,4);
                }
                var pin=pods[index]=Part("Festival gondola "+index,cabin,wheel);
                pin.localPosition=a*16+V.back*.91f;
                moving.Add(pin);
                motion.Add(V.back*spin);
            }
            m.Oval(V.zero,V.one*3.65f,gold);
            Part("Wheel",m,wheel);
        }

        void Orrery(InkMesh m,V p,float yaw)
        {
            m.Oval(p,V.one*8.41f,0xBC81EF,26,17);
            var obj=Motion("Star dial",p,Q.Euler(0,yaw,0),V.forward*9f);
            var rings=new InkMesh{finish=20};
            V Point(int j,float r)=>Q.Euler(68,15,0)*Rad(j*PI/36)*r;
            for(int j=0;j<72;j++)
            {
                rings.Face(Point(j,12),Point(j,15),Point(j+1,15),Point(j+1,12),0xFFBB76);
                rings.Beam(Point(j,16),Point(j+1,16),.31f,.31f,white);
                if(j%18==0) rings.Oval(Point(j,19),V.one*1.6f,0x9EF3FF);
            }
            Part("Satellites "+moving.Count,rings,obj);
        }

        void Grove(InkMesh m)
        {
            for(int i=0;i<15;i++)
            {
                float s=9+29*i;
                if(s>119 && s<240) continue;
                for(int k=-1;k<=1;k+=2)
                {
                    V p=At(s,k*9.46f,-.97f);
                    float h=3.4f+Sin(i*2+k);
                    m.Rod(p,p+up*h,.32f,.19f,white);
                    m.Oval(p+up*h,new V(1.78f,.81f,1.78f),k>0?0xDF6735:0x488BCB,14,6);
                    for(int j=0;j<6;j++)
                        m.Oval(p+up*(h+.595f)+new V(Cos(j*PI/3),0,Sin(j*PI/3)),new V(.23f,.13f,.23f),white);
                }
            }
            for(int j=0;j<5;j++)
            {
                var obj=Motion("Seed lights",At(j*82+39,0,0),Face(j*82+39),new V(.32f,.48f,0));
                var glints=new InkMesh{finish=10};
                for(int k=0;k<42;k++)
                {
                    var a=new V(Sin(k*46.4f)*8,3.84f+2.53f*Cos(k*.84f),Sin(k*7)*13);
                    glints.Oval(a,V.one*.061f,0xFFF394,6,4);
                }
                Part("Motes "+j,glints,obj);
            }
        }
    }
}
