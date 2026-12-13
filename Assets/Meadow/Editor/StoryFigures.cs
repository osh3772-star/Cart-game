using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    partial class TourBuilder
    {
        // Both baked bodies use the project's enamel shader. Rebuild features
        // on the measured front surface, including the tail hidden in the front view.
        Mesh reader;
        void Figure(Transform root,Mesh body,V position,int index=-1)
        {
            var obj=Node(index<0?body.name:body.name+" "+index,root);
            obj.localPosition=position;
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh=body;
            obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=enamel;
        }

        static void Expression(InkMesh m,V origin,bool giant)
        {
            float k=giant?3.12f:1.04f;
            void Spot(V pos,float w,float h,float depth,int rgb) =>
                m.Oval(origin+pos,new V(w,h,depth)*k,rgb,18,10);
            var mouth=origin+(giant?new V(0,5.36f,-2.03f):new V(0,1.71f,-1.17f));
            for(int side=-1;side<=1;side+=2)
            {
                V eye=giant?new V(side*1.1f,5.95f,-1.57f):new V(side*.343f,1.91f,-1.125f);
                if(giant)
                {
                    Spot(eye,.21f,.178f,.144f,coffee);
                    Spot(eye+front*k*.036f,.187f,.158f,.131f,paper);
                    var iris=eye+new V(.007f,-.038f,-.144f)*k;
                    Spot(iris,.119f,.117f,.072f,coffee);
                    Spot(iris+front*k*.019f,.101f,.098f,.063f,0xE8D4B0);
                    Spot(iris+new V(.047f,-.036f,-.062f)*k,.043f,.049f,.035f,coffee);
                }
                else
                {
                    Spot(eye,.109f,.119f,.092f,coffee);
                    Spot(eye+new V(-.015f,.032f,-.088f)*k,.047f,.034f,.015f,paper);
                    Spot(eye+new V(.013f,-.046f,-.082f)*k,.033f,.012f,.01f,paper);
                }
                V cheek=giant?new V(side*1.89f,5.36f,-1.31f):new V(side*.595f,1.734f,-1.018f);
                Spot(cheek,.153f,.084f,.117f,0xFF9BA8);
                for(int j=-1;j<=1;j++)
                {
                    V p=origin+cheek+new V(.059f*j,0,-.113f)*k;
                    m.Rod(p-new V(.015f,.033f,0)*k,p+new V(.015f,.033f,0)*k,.009f*k,.009f*k,coffee);
                }
                V Lip(float u)=>mouth+new V(side*u*.125f,-.062f*Sin(PI*u)-.021f*u,0)*k;
                for(int j=0;j<7;j++) m.Rod(Lip(j/7f),Lip((j+1)/7f),k*.016f,k*.016f,coffee);
            }
        }

        void Guardian(InkMesh m,Transform root)
        {
            Figure(root,Solid("C001"),V.zero);
            Expression(m,V.zero,true);
            m.Rod(new V(0,7.1f,-1.47f),new V(0,8.39f,-2.38f),.442f,.06f,0xF9B66F,24);
            for(int j=-2;j<=2;j++)
            {
                V p=new V(.39f*j,.88f,-2.43f);
                m.Rod(p,p+front*.464f,.195f,.032f,0xF4AE51,10);
            }
            foreach(int i in new[]{-1,1})
            for(int j=-1;j<=1;j++)
            {
                V p=new V(2.29f*i+.327f*j,2.28f,i>0?-2.7f:-2.38f);
                m.Rod(p,p+front*.45f+up*.1f,.164f,.038f,0xF4AE51,10);
            }
            // Curved, banded tail with green dorsal surface and a swept tip.
            V Tail(float u)=>new V(1+5.14f*Sin(u*1.79f),.86f+5.38f*u*u*u,1.3f+2.2f*Sin(u*PI));
            float Width(float u)=>.84f*(1-u*u*u)+.03f;
            for(int j=0;j<22;j++)
            {
                float a=j/22f,b=(j+1)/22f;
                V v=Tail(a),w=Tail(b);
                m.Rod(v,w,Width(a),Width(b),j%2==0?0xF7EFE7:0xEBDCD9,14);
                V D(float u)=>new V(-Sin(u*u*1.84f),Cos(u*u*1.84f),0)*Width(u)*.53f;
                m.Rod(v+D(a),w+D(b),Width(a)*.77f,Width(b)*.77f,0x709D77,14);
                m.Oval(w,V.one*(Width(b)*.98f),0xF8EDE4,12,6);
            }
        }

        void Watchers(InkMesh m,Transform root,float station)
        {
            if(!reader) reader=Solid("C010");
            for(int i=-1;i<=1;i++)
            {
                V p=new V(i*3.16f,.184f,i==0?-.39f:.21f);
                // Project each foot onto the nearest shelf, including sloping runs.
                V world=root.TransformPoint(p);
                float best=float.MaxValue, level=0;
                for(int j=-32;j<=32;j++)
                {
                    float sample=station+.25f*j;
                    var d=V.ProjectOnPlane(t.Sample(sample)-world,up);
                    if(d.sqrMagnitude>=best) continue;
                    best=d.sqrMagnitude;
                    level=t.SurfaceHeight(sample,V.Dot(-d,Right(sample)));
                }
                p.y+=(level-root.position.y)/root.localScale.y;
                Figure(root,reader,p,i+1);
                Expression(m,p,false);
                for(int side=-1;side<=1;side+=2)
                {
                    m.Oval(p+new V(side*.4f,.016f,-.24f),new V(.21f,.213f,.291f),0xBDE484);
                    var q=Quaternion.Euler(0,side*19,0);
                    m.Oval(p+new V(side*.785f,.79f,-.718f),new V(.182f,.205f,.26f),0xBDE484,12,6);
                    V page=p+new V(side*.357f,.647f,-.891f);
                    m.Box(page,new V(.77f,.72f,.066f),paper,q);
                    m.Box(page+q*new V(0,.144f,-.046f),new V(.436f,.044f,.02f),coffee,q);
                    m.Box(page+q*new V(0,.043f,-.046f),new V(.32f,.036f,.02f),coffee,q);
                    m.Oval(page+q*new V(0,-.172f,-.044f),new V(.12f,.091f,.046f),side<0?0xED832F:ink);
                }
            }
        }

        void Gallery(InkMesh m,Transform root)
        {
            Panel(root,"C046 bust",up*3.17f,8.17f,4.98f,0,640,800,495);
            m.Box(up*6.08f,new V(9.6f,.33f,1.16f),ink,flat);
            m.Box(up*.49f,new V(9.6f,1.34f,1.16f),0x514658,flat);
            for(int i=-4;i<=3;i++)
            {
                V foot=new V((i+.5f)*1.32f,1,-.33f);
                m.Rod(foot,foot+up*5,.091f,.091f,0x302D43,9);
            }
        }
    }
}
