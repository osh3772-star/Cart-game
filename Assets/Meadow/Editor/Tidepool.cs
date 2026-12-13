using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Seafront(InkMesh m)
        {
            // Outside the loop, sails drift on the ocean plane. Face the long sections
            // so sails read as silhouettes before the dive and on the exposed headland.
            Boat(new V(108,.13f,43),-56,1.31f);
            Boat(new V(119,.13f,27),-87,1.04f);
            Boat(new V(102,.13f,-46),-31,1.42f);
            Boat(new V(-121,.13f,69),35,1.29f);
            Boat(new V(-166,.13f,4),-20,2.12f);
            Boat(new V(-133,.13f,-62),25,1.62f);
            Boat(new V(-109,.13f,-76),5,1.09f);
            Boat(new V(-121,.13f,-87),12,.82f);
            Boat(new V(-48,.13f,-116),38,1.55f);
            // The shore inn is followed by three pairs of fluttering carp pennants
            // pointing out to sea. Maintain a clear window on the lagoon's reliefs.
            int id=0;
            foreach(float s in new[]{100f,213,335,366,382,409,424,529})
            {
                int sign=id++%2==0?-1:1;
                V pole=At(s,8.24f*sign);
                V top=pole+up*(s==409?8.45f:6.48f);
                m.Rod(pole-up*14,top,.138f,.105f,0x90512D);
                m.Rod(top-up*.47f,top,.143f,.151f,0xF7E1A1);
                m.Oval(top+up*.1f,V.one*.217f,gold);
                for(int j=0;j<2;j++)
                {
                    V origin=top-up*(.93f+j*1.72f);
                    Q q=Q.LookRotation(sign*Right(s)+t.Forward(s)*.47f,up);
                    int swatch=j==0?0xDE3F57:0x148ABB;
                    int light=j==0?0xFF9F67:0x7FDCE9;
                    var sock=Motion("Streamers",origin,q,up*.093f);
                    sock.localScale=V.one*(1.27f-j*.29f);
                    var kite=new InkMesh();
                    V Axis(float z)=>V.forward*z+up*(.18f*Sin(z*2+s)-.19f*z);
                    V Ring(int k,float z,float radius)
                    {
                        float a=2*PI*k/12;
                        return Axis(z)+Rad(a)*radius;
                    }
                    kite.finish=161;
                    for(int r=0;r<7;r++)
                    {
                        float x=r*.426f;
                        float a=.499f-.039f*r,b=a-.039f;
                        for(int k=0;k<12;k++)
                        {
                            int c=r==0?white:k%3==0 && r>=3?light:swatch;
                            kite.Face(Ring(k,x,a),Ring(k+1,x,a),Ring(k+1,x+.426f,b),Ring(k,x+.426f,b),c);
                            if(r==0) kite.Rod(Ring(k,0,a),Ring(k+1,0,a),.033f,.033f,gold,5);
                        }
                    }
                    for(int k=-1;k<=1;k+=2)
                    {
                        V p=Axis(.61f)+V.right*k*.455f;
                        kite.Oval(p,new V(.023f,.221f,.207f),white);
                        kite.Oval(p+V.right*k*.029f,new V(.026f,.124f,.121f),ink);
                        kite.Triangle(Axis(2.44f),Axis(2.99f)+up*k*.21f,Axis(3.8f)+up*k*.63f,light);
                    }
                    Part("Carp "+id+" "+j,kite,sock);
                }
            }
            // A lookout deck before the flight, with striped beach umbrellas.
            foreach(float s in new[]{303f,323,348,360,377})
            {
                int side=s==323 || s==360?1:-1;
                V foot=At(s,side*11.59f);
                foot.y=GroundY(foot)-.37f;
                if(!Open(foot,2.84f)) continue;
                V cap=foot+up*4.57f;
                m.Rod(foot-up*.9f,cap,.124f,.08f,0xFFE7AC);
                V Rim(int i)=>cap+Around(PI*i/6)*2.7f-up*1.24f;
                for(int i=0;i<12;i++)
                {
                    var a=Rim(i); var b=Rim(i+1);
                    int tint=i%2==0?white:side==1?0xFB5546:0x0997B0;
                    m.Triangle(cap,a,b,tint);
                    m.Rod(a,b,.037f,.032f,gold,5);
                    m.Rod(a,cap,.039f,.018f,white,5);
                    m.Oval((a+b)*.5f,new V(.711f,.28f,.713f),tint);
                }
                m.Oval(cap+up*.071f,V.one*.166f,gold);
                m.Rod(foot+up*.12f,foot+up*1.35f,.223f,.243f,0xA46441);
                m.Rod(foot+up*1.35f,foot+up*1.53f,1.13f,1.17f,0xF4AE55,16);
                V cup=foot+up*1.8f+Right(s)*.54f;
                m.Oval(cup,V.one*.278f,0x96542B,10,6);
                m.Rod(cup+up*.14f,cup+up*.19f,.257f,.25f,white,10);
                m.Rod(cup+up*.2f,cup+up*.54f+t.Forward(s)*.19f,.026f,.027f,0xFF452E,6);
            }
            foreach(int side in new[]{-1,1})
            {
                for(int k=0;k<14;k++)
                {
                    float s=308+k*6.04f;
                    V p=At(s,side*8.43f);
                    p.y=GroundY(p)-.16f;
                    if(!Open(p,.07f)) continue;
                    for(int i=0;i<9;i++)
                    {
                        V a=Around(i*2.39f);
                        var q=p+a*(.83f+Sin(s+i)*.27f)+up*(.99f+.67f*Cos(i));
                        m.Rod(p,q,.264f,.046f,i%2==0?0x7DCE36:0x14935C,5);
                    }
                    for(int i=0;i<3;i++)
                    {
                        V centre=p+Around(i*2.06f)*.36f+up*(1.01f+.34f*Sin(i+s));
                        for(int j=0;j<5;j++)
                        {
                            var end=centre+Face(s)*Rad(j*PI*.4f)*.26f;
                            m.Oval(end,V.one*.194f,i==0?0xFC3145:i==1?0xFFC712:white,7,4);
                        }
                        m.Oval(centre-t.Forward(s)*.063f,V.one*.142f,0xF2822E);
                    }
                }
                V start=At(0,side*6.42f,5.32f);
                for(int j=0;j<5;j++)
                {
                    float r=1-j*.161f;
                    V mid=start+new V(0,.07f,0)+Right(0)*(2*r*side);
                    V end=mid+Right(0)*(1.77f*side*r)+up*(r*1.86f-j*.42f);
                    m.Rod(start,mid,.41f,.43f,0x11ABD5);
                    m.Rod(mid,end,.432f,.216f,j%2==0?white:0x8DF3E7);
                    m.Oval(end,V.one*.221f,0xFFCF65);
                }
            }
            var crest=Motion("Shell crown",At(0,0,5.38f),Face(0),V.zero);
            var seal=new InkMesh();
            Scallop(seal,V.zero,2.91f);
            Part("Tide crown",seal,crest);
            // The old ocean boardwalk needs a fascia below its narrow road shoulder.
            for(float s=404;s<513;s+=1)
                foreach(int side in new[]{-1,1})
                {
                    V p=At(s,side*7.42f),q=At(s+1,side*7.42f);
                    m.Face(p,q,q-up, p-up,0x7D432F);
                    if((int)s%6==0)
                    {
                        V bed=p;
                        bed.y=-3;
                        m.Rod(bed,p,.408f,.354f,0x803C2D,9);
                        m.Rod(p-up*1.67f,p-up*1.38f,.423f,.411f,gold,9);
                    }
                }
        }
    }
}
