using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Curved sails, clusters of cosmos and a tree-shaded picnic stop divide
        // the long sightlines without putting fences across the meadows.
        void HillGardens(InkMesh m)
        {
            var rng=new System.Random(951);
            float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            int[] petals={0xFFC476,0xFFF3C2,0xF79795,0xEB5765,0xFFF7EB,0xD08EC1};
            int group=0;
            foreach(int middle in new[]{23,55,86,182,209,239,259,284,317,350,379,405,431,454,480,507})
            {
                int side=group++%2==1?1:-1;
                if(middle==284 || middle==259) side=1;
                float extent=middle>379?16:10;
                var patch=new InkMesh();
                for(int i=0;i<108;i++)
                {
                    float s=middle+R(-extent,extent);
                    float distance=Abs(s-middle)/extent;
                    float x=side*(R(8.94f,12.8f)+1.96f*distance);
                    V p=Soil(s,x,.18f);
                    if(!Open(p,.68f)) continue;
                    V f=V.ProjectOnPlane(-t.Forward(s)-side*Right(s)*.97f,up).normalized;
                    var k=i%3==0?group%3+3:(i/8+group)%3;
                    float h=R(.71f,1.64f)*(1-.17f*distance);
                    Cosmos(patch,p,f,h,R(.17f,.33f),petals[k],i*2.4f);
                }
                if(patch.Count>0) Layer("Cosmos bank "+middle,patch.Bake("Cosmos"),enamel,null,false);
            }

            foreach(int s in new[]{53,182,203,234,281,314,378,448,472,494})
            {
                int side=s==53 || s==203 || s==448 || s==494?1:-1;
                var p=Soil(s==281?271:s,side*(s==281?21.7f:17.6f),.23f);
                if(!Open(p,6.39f)) continue;
                PaintedWood.Tree(m,p,s==281?2.91f:R(1.29f,1.91f),s,s==281?4:1,true);
            }
            // The picnic cloth and S005 share the outside of the rising bend.
            V stop=Soil(263,-13.41f,.06f);
            if(Open(stop,4.11f))
            {
                Q facing=Q.LookRotation(V.ProjectOnPlane(stop-t.Sample(243),up));
                var scene=Node("Sunset picnic");
                scene.SetPositionAndRotation(stop,facing);
                scene.localScale=V.one*1.51f;
                var tea=new InkMesh();
                V postStart=Soil(257,-11.62f,.64f),postEnd=Soil(285,-12.42f,.64f);
                V tree=Soil(271,-21.7f)+up*9.4f;
                foreach(V foot in new[]{postStart,postEnd})
                {
                    V top=foot+up*5.78f;
                    m.Rod(foot,top,.157f,.123f,0xA1512D);
                    m.Oval(top,V.one*.237f,gold);
                    Festoon(m,top,tree,1.51f,16,false,0xF6634A,0xFCE1AD);
                    Festoon(m,top-up*.17f,tree-up*.27f,2.38f,13,true,0xFFD97A,0xFF9862);
                }
                for(int j=-4;j<=4;j++)
                for(int k=-3;k<=3;k++)
                {
                    int colour=j%2==0?(k%2==0?0xFFEFCE:0xEF9175):(k%2==0?0xEFA477:0xC34E42);
                    tea.Box(new V(j*.72f,.15f,k*.72f),new V(.719f,.096f,.719f),colour,Q.identity);
                }
                V c=new V(.82f,1.02f,.41f);
                tea.Oval(c,new V(.972f,.8f,.92f),0xC25132,18,11);
                tea.Rod(c+up*.57f,c+up*.79f,.82f,.46f,gold,16);
                tea.Oval(c+up*.81f,V.one*.22f,0x794228);
                V spout=c+new V(-.67f,-.09f,-.18f), tip=c+new V(-1.63f,.74f,-.21f);
                V elbow=spout+new V(-.69f,.29f,-.04f);
                tea.Rod(spout,elbow,.329f,.22f,0xF08C48);
                tea.Rod(elbow,tip,.244f,.168f,0xFD9E4F);
                tea.Rod(tip-up*.06f,tip+up*.07f,.182f,.218f,0xFFE2AA);
                V Handle(int j)=>c+new V(.66f+.62f*Sin(j*PI/12),.58f*Cos(j*PI/12),0);
                for(int j=0;j<12;j++) tea.Rod(Handle(j),Handle(j+1),.093f,.093f,0x723E35);
                for(int j=-1;j<=1;j+=2)
                {
                    V cup=new V(1.99f*j,.21f,-1.3f);
                    tea.Oval(cup,new V(.69f,.118f,.66f),white,14,5);
                    tea.Rod(cup,cup+up*.67f,.29f,.43f,0x6BABB6,14);
                    tea.Rod(cup+up*.59f,cup+up*.698f,.43f,.447f,0xFFF5CD,14);
                    tea.Rod(cup+up*.69f,cup+up*.706f,.381f,.38f,0x843E25,14);
                }
                for(int i=0;i<5;i++) tea.Oval(new V(-1.87f+Cos(i)*.46f,.44f+i*.10f,.63f+Sin(i)*.5f),
                    new V(.45f,.32f,.47f),i%2==0?0xFFD778:0xE89252);
                Part("Tea on gingham",tea,scene);
                var rising=Motion("Tea steam",stop+facing*tip*1.24f,facing,new V(.07f,.167f,0));
                var curls=new InkMesh();
                for(int i=0;i<7;i++)
                {
                    V point=new V(.106f*Sin(i*.91f),.36f+i*.168f,0);
                    curls.Oval(point,V.one*(.046f+.014f*i),0xFFEBC1,7,4);
                }
                Layer("Steam",curls.Bake("Steam"),enamel,rising,false);
            }

            // Asymmetric lines of folded-paper wind wheels by the first rise and
            // final S-bend. Three sail sizes pick up the wind at different rates.
            int id=0;
            foreach(int s in new[]{37,46,52,58,192,199,206,213,220,227,438,446,452,461,469,477,485,493})
            {
                int side=s<=58?-1:s<=227?1:s<463?-1:1;
                V foot=Soil(s,side*9.66f,.37f);
                if(!Open(foot,1.12f)) continue;
                float h=2.46f+.63f*(1+Cos(id*1.43f));
                V cap=foot+up*h;
                m.Rod(foot,cap,.097f,.072f,0x8C482D);
                int body=id%3==0?0xFA665D:id%3==1?0x49B7B1:0xFFB64C;
                m.Rod(cap-up*.58f,cap-up*.24f,.106f,.11f,white);
                Q q=Face(s)*Q.Euler(0,side*35,0);
                var pin=Motion("Meadow breeze",cap-q*V.forward*.17f,q,V.forward*(32+7*(id%3)));
                var folded=new InkMesh();
                WindWheel(folded,.75f+.107f*(id%3),body,0xFFE9B6);
                Part("Meadow wheel "+id++,folded,pin);
            }
            foreach(int s in new[]{194,213,309,456,486})
            {
                V foot=Soil(s,s==194 || s==456?-16.17f:14.81f,.41f);
                if(!Open(foot,4.9f)) continue;
                // Spherical dandelion clocks carry the field theme against the sky.
                float h=s==309?6.51f:4.77f;
                V head=foot+up*h+Right(s)*1.19f;
                V neck=V.Lerp(foot,head,.59f)-Right(s)*.68f;
                m.Rod(foot,neck,.137f,.087f,0x879142);
                m.Rod(neck,head,.094f,.062f,0xB3AA5C);
                m.Oval(head,V.one*.371f,0xFBBA50);
                for(int j=0;j<60;j++)
                {
                    float y=2*(j+.5f)/60-1;
                    V d=Around(j*2.4f)*Sqrt(1-y*y)+up*y;
                    V seed=head+d*R(1.33f,1.63f);
                    m.Rod(head+d*.32f,seed,.029f,.017f,0xFFE0A2,4);
                    m.Oval(seed,V.one*R(.136f,.231f),j%3==0?0xFFE9AF:0xFFF4D9,6,4);
                }
            }
        }

        static void Cosmos(InkMesh m,V root,V gaze,float h,float r,int hue,float phase)
        {
            V end=root+up*h+V.right*Sin(phase)*.19f;
            V face=(gaze*.81f+up*(.76f+.29f*Sin(phase))).normalized;
            V side=V.Cross(face,up).normalized;
            V high=V.Cross(side,face);
            V tip=end+face*.014f;
            m.Frond(root-side*.021f,end-side*.021f,end+side*.021f,root+side*.021f,0x86AC52,164,173);
            m.finish=173;
            for(int j=0;j<6;j++)
            {
                float a=phase+j*PI/3;
                V d=(Cos(a)*side+Sin(a)*high)*r;
                V cut=V.Cross(d,face)*.32f;
                V lip=end+d+face*.044f;
                m.Face(tip,end+d*.56f-cut,lip-cut*.62f,lip+cut*.62f,hue);
                m.Triangle(tip,lip+cut*.62f,end+d*.56f+cut,hue);
            }
            m.Oval(tip+face*.04f,V.one*(r*.26f),0xFFBD37,5,3);
            m.finish=255;
        }
    }
}
