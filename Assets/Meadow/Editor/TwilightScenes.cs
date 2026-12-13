using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        void Constellations(InkMesh m)
        {
            // Three drifting crescents, each with a hanging jewel. Keep the central
            // silhouette of the star gates clear when looking back along the flight.
            int id=0;
            foreach(float s in new[]{107f,253,511})
            {
                int side=s==253?1:-1;
                V p=At(s,side*18.7f,11.83f);
                Q rotation=Face(s)*Q.Euler(0,side*28,side*19);
                var pivot=Motion("Moon clock",p,rotation,new V(.85f,.71f,0));
                var body=new InkMesh();
                float radius=s==253?8.5f:6.1f;
                V Arc(float u,bool inner,float z)
                {
                    float theta=Lerp(-2.2f,2.2f,u);
                    float r=inner?radius*(1-.51f*Pow(Sin(PI*Clamp01(u)),1.51f)):radius;
                    return new V(side*Cos(theta)*r,Sin(theta)*r,z);
                }
                const int count=48;
                for(int j=0;j<count;j++)
                {
                    float u=j/(float)count,v=(j+1f)/count;
                    V a=Arc(u,false,-.73f), b=Arc(v,false,-.73f);
                    V c=Arc(v,true,-.73f), d=Arc(u,true,-.73f);
                    V depth=V.forward*1.46f;
                    body.Face(a,b,b+depth,a+depth,0xFA8D5D);
                    body.Face(d,c,c+depth,d+depth,0xF5807A);
                    body.Face(a+depth,b+depth,c+depth,d+depth,0xFFCC69);
                    body.Face(a,b,c,d,0xFFE389);
                    body.finish=17;
                    body.Rod(a,b,.104f,.104f,0xFFF1B3,6);
                    body.Rod(c,d,.122f,.122f,0xFFF1AE,6);
                    body.finish=255;
                    if(j%5!=0 || j<5 || j>42) continue;
                    V mid=(a+d)*.5f+V.back*.14f;
                    body.Oval(mid,V.one*.17f,0xFFF5D4);
                }
                V start=Arc(.88f,true,.01f);
                var gem=start-up*(radius*.76f);
                body.Rod(start,gem,.049f,.047f,white);
                JewelStar(body,gem,radius*.313f);
                Part("Moon dial "+id++,body,pivot);
                Glow(p+rotation*gem,4.73f,0xFFD43A,133);
            }
            for(int section=0;section<3;section++)
            {
                float start=section==0?65:section==1?216:426;
                int side=section==1?-1:1;
                V prev=V.zero;
                for(int k=0;k<11;k++)
                {
                    float s=start+k*6.94f;
                    V p=At(s,side*(10.16f+.76f*Cos(.41f*k)),4.2f+2.72f*Sin(k*.88f));
                    if(!Open(p,.92f)){prev=V.zero; continue;}
                    m.finish=13;
                    if(prev!=V.zero && (prev-p).sqrMagnitude<225) m.Rod(prev,p,.044f,.04f,0x83D9FF,5);
                    if(k%4==0)
                    {
                        V a=Right(s), f=t.Forward(s);
                        for(int i=0;i<6;i++)
                        {
                            V Ring(int l)=>p+(a*Cos(PI*l/3)+f*Sin(PI*l/3))*.58f;
                            m.Triangle(p+up,Ring(i),Ring(i+1),i%2==0?0x68D8FF:0xB1ADFF);
                            m.Triangle(p-up,Ring(i+1),Ring(i),i%2==0?0x8F55D1:0x43B9F1);
                        }
                    }
                    else m.Oval(p,V.one*.234f,0xFFEFA8,10);
                    Glow(p,1.83f,0x6BDDFF,129);
                    prev=p;
                }
            }
            m.finish=255;
            // Rising ribbons of stardust outside the dive from the high observatory.
            foreach(int side in new[]{-1,1})
            for(int k=0;k<3;k++)
            {
                V Spark(float u)
                {
                    float s=412+u*95;
                    return At(s,side*(14.7f+k*2.33f+2.83f*Sin(4*PI*u)),7+5.31f*Sin(2*PI*u+.84f*k)+k*1.61f);
                }
                for(int j=0;j<72;j++)
                {
                    float a=j/72f,b=(j+1)/72f;
                    V p=Spark(a),q=Spark(b);
                    if(!Open(p,.45f) || !Open(q,.45f)) continue;
                    float r=.071f+.102f*Sin(PI*a);
                    m.finish=15;
                    m.Rod(p,q,r,r,k==0?0xF070D2:k==1?0x6EDCEC:0xFFCB8C,6);
                    if(j%4==1) m.Oval(p,V.one*.34f,0xFFFCD3,8,4);
                }
            }
            m.finish=255;
        }

        void KiteHill(InkMesh m)
        {
            int id=0;
            foreach(float s in new[]{32f,48,221,251,310,331,352,373,389,412,486})
            {
                int side=id%2==0?-1:1;
                float high=s>326 && s<420?11.05f:7.48f;
                var pivot=Motion("Zephyr",At(s,side*(14.18f+1.36f*Cos(s)),high),Face(s)*Q.Euler(-16,side*17,side*22),new V(.97f,.76f,0));
                var kite=new InkMesh();
                PaperKite(kite,V.zero,2.28f);
                V last=V.down*2.38f;
                int tint=id%2==0?0xFFF5B6:0xED5538;
                for(int i=1;i<=18;i++)
                {
                    V p=V.down*(2.36f+i*.29f)+V.right*(Sin(.63f*i)*.5f)+V.forward*(i*.21f);
                    kite.Rod(last,p,.053f,.051f,tint,5);
                    if(i%4==0)
                        foreach(int k in new[]{-1,1})
                            kite.Triangle(p,p+V.right*k*.51f-up*.21f,p+V.right*k*.48f+up*.17f,i%8==0?0xE94C37:0xFFC449);
                    last=p;
                }
                Part("Red kite "+id++,kite,pivot);
            }
            // Tall seed heads travel in waves. Only the small distance bands need full geometry.
            var rng=new System.Random(59);
            float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            foreach(int side in new[]{-1,1})
            for(int patch=0;patch<8;patch++)
            {
                var wheat=new InkMesh();
                for(int i=0;i<148;i++)
                {
                    float s=patch*66.71f+R(0,66.7f);
                    if(s>107 && s<166 && side>0) continue;
                    float x=(R(10.17f,14.1f)+Courses.HillFork.Extra(s))*side;
                    V foot=Soil(s,x,.1f);
                    if(!Open(foot,.83f)) continue;
                    float h=R(.76f,1.79f);
                    V a=foot+V.right*.19f+up*(h*.72f);
                    V b=a+V.right*(.26f*h)+up*(h*.38f);
                    wheat.Frond(foot-V.forward*.077f,a,a,foot+V.forward*.077f,0xB68A31,164,175);
                    wheat.finish=175;
                    int c=(i%4==0?0xFFF4BE:i%3==0?0xFFB14B:0xFFDE7F);
                    wheat.Rod(a,b,.125f,.026f,c,5);
                    for(int j=0;j<3;j++)
                    {
                        V stem=V.Lerp(a,b,j*.24f);
                        V sprig=stem+up*(h*.19f)+V.forward*(j%2==0?-.12f:.12f);
                        wheat.Triangle(stem-V.right*.075f,sprig,stem+V.right*.078f,c);
                    }
                }
                Layer("Pampas "+side+" "+patch,wheat.Bake("Plumes"),enamel,null,false);
            }
            foreach(float s in new[]{210f,242,306,428,452})
            {
                V p=Soil(s,s==242 || s==428?13.85f:-14.6f,.14f);
                if(!Open(p,3.03f)) continue;
                var q=Face(s)*Q.Euler(0,s%6==0?35:-42,0);
                for(int i=0;i<3;i++)
                {
                    V stem=p+q*V.right*(i-1)*1.44f+up*1.69f;
                    m.Rod(stem-up*2.12f,stem,.071f,.044f,0x415844);
                    var flower=Motion("Poppy",stem,q,V.zero);
                    var petals=new InkMesh();
                    for(int j=0;j<8;j++)
                        petals.Oval(Rad(j*.7854f)*.398f,new V(.251f,.264f,.151f),i==0?0xEE4E4E:i==1?0xFFDD4C:0xFFF5BB);
                    petals.Oval(V.back*.12f,new V(.241f,.241f,.159f),0x934936);
                    Part("Hill poppy "+id++,petals,flower);
                }
            }
        }
    }
}