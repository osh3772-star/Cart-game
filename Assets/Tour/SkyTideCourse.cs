using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Courses
{
    // Both the surface mesh and the driving state sample these same stations.
    public sealed class SkyTideCourse : MonoBehaviour
    {
        public const float Lip = 432, Run = 7, Pool = 81, End = 151;
        public static float Depth(float s) => 4.5f * SmoothStep(0,1,Clamp01(Min(s-Pool,End-s)/14));
        public static float Ramp(float s) => s > Lip ? 0 : .68f*Pow(InverseLerp(Lip-Run,Lip,s),2);
        Mesh ribbon;
        Material water;

        public static void Mount(Course03Track track, TourStage stage)
        {
            if (stage.number != 4 && stage.number != 8) return;
            var go = new GameObject(stage.number==4 ? "Bubble channel" : "Glide ramp");
            go.transform.SetParent(stage.transform,false);
            go.AddComponent<SkyTideCourse>().Build(track,stage.number==4);
        }

        void Build(Course03Track track, bool pool)
        {
            int count = pool ? 140 : 20;
            int width = pool ? 21 : 2;
            var vertices = new V[(count+1)*width];
            var uv = new Vector2[vertices.Length];
            var indices = new int[count*(width-1)*6];
            int p=0;
            for(int i=0;i<=count;i++)
            {
                float u=i/(float)count;
                float s=pool ? Lerp(Pool,End,u) : Lip-Run+Run*u;
                V side=V.Cross(V.up,track.Forward(s)).normalized;
                for(int j=0;j<width;j++)
                {
                    float theta = (j/(width-1f)-.5f)*PI;
                    float x=Sin(theta)*(pool ? 11.5f : 5.84f);
                    V point=track.Sample(s)+side*x;
                    float waterY=(Depth(s)+.5f)*Pow(Max(0,Cos(theta)),.67f)-.45f;
                    point.y=track.Sample(s).y+(pool ? waterY : x*track.Bank(s)+Ramp(s)+.052f);
                    int a=i*width+j;
                    vertices[a]=transform.InverseTransformPoint(point);
                    uv[a]=new Vector2(x,u);
                    if(i==count || j==width-1) continue;
                    indices[p++]=a; indices[p++]=a+width; indices[p++]=a+1;
                    indices[p++]=a+1; indices[p++]=a+width; indices[p++]=a+width+1;
                }
            }
            ribbon=new Mesh{name=gameObject.name,vertices=vertices,uv=uv,triangles=indices};
            gameObject.AddComponent<MeshFilter>().sharedMesh=ribbon;
            water=new Material(Resources.Load<Shader>("SkyTide/Surface"));
            water.SetFloat("_Pool",pool ? 1:0);
            var r=gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=water;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(pool) PlaceSchool(track);
        }

        Transform[] school;
        Vector3[] anchors;
        Quaternion[] bearings;
        void PlaceSchool(Course03Track track)
        {
            var fish=Resources.Load<GameObject>("SkyTide/Tangerine");
            school=new Transform[18];
            anchors=new Vector3[school.Length];
            bearings=new Quaternion[school.Length];
            for(int i=0;i<school.Length;i++)
            {
                int shoal=i/3, member=i%3;
                float s=96+shoal*7+member*1.23f;
                V f=track.Forward(s);
                float x=(shoal%2==0 ? 1 : -1)*(6.26f+.8f*member);
                var a=school[i]=Instantiate(fish,transform,false).transform;
                a.GetComponentInChildren<MeshRenderer>().sharedMaterial=SkyTideRig.Enamel;
                anchors[i]=track.Sample(s)+V.Cross(V.up,f).normalized*x+V.up*(1.84f+.57f*Sin(1.45f*i));
                bearings[i]=Quaternion.LookRotation(f)*Quaternion.Euler(0,shoal%3==0 ? 180 : 0,0);
                a.localScale=V.one*(member==0 ? 1.09f : .71f);
            }
            Swim(0);
        }

        public void Swim(float time)
        {
            if(school==null) return;
            for(int i=0;i<school.Length;i++)
            {
                float a=time*2+i;
                school[i].SetPositionAndRotation(anchors[i]+V.up*(.21f*Sin(a))+
                    bearings[i]*V.forward*(.7f*Sin(a*.45f)),bearings[i]*Quaternion.Euler(6*Cos(a),12*Sin(a*3),0));
            }
        }
        void OnDestroy()
        {
            if(Application.isPlaying) { Destroy(ribbon); Destroy(water); }
            else { DestroyImmediate(ribbon); DestroyImmediate(water); }
        }
    }
}
