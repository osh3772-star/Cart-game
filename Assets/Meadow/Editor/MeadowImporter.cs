using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using KartUnity.Courses;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    [ScriptedImporter(51,"kartmap",100)]
    public class MeadowImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            new Landscape().Build(ctx);
        }
    }

    // Rebuild in the editor. No file IO, random placement or terrain queries at race time.
    partial class Landscape
    {
        [Serializable] class Plan
        {
            public float[] x, z, itemRows, pads, flowerRails;
            public int seed;
            public float oakScale=1;
            public bool island, lake, valley, hollow, picnic, festival, sky, ranch, forest;
        }
        const int N=800;
        const float ground=-.32f;
        const int cream=0xFFF6DE, bark=0x845235, green=0x99C087, shadow=0x427B56,
                  gold=0xFFCA52, pink=0xF7A8B8, ink=0x35435A, teal=0x248C87;
        static readonly V up=V.up;
        Plan plan;
        bool Island => plan.island;
        bool Lake => plan.lake;
        bool Valley => plan.valley;
        bool Hollow => plan.hollow;
        bool Picnic => plan.picnic;
        bool Festival => plan.festival;
        bool Sky => plan.sky;
        bool Ranch => plan.ranch;
        bool Forest => plan.forest;
        bool SmoothLoop => Outing || Sky || Ranch || Forest;
        bool Outing => Picnic || Festival;
        float Floor(V p) => Forest ? ForestFloor(p) : Ranch ? PastureHeight(p) : Picnic ? ground+GardenHeight(p) : ground+(Valley?Rise(p.x):Hollow?-5:0);
        static float Rise(float x) => SmoothStep(0,5.2f,InverseLerp(24,81,x));
        static float Descent(float s)
        {
            float Ramp(float a,float b) => SmoothStep(0,1,InverseLerp(a,b,s));
            return -2*Ramp(27,74)-1.5f*Ramp(104,126)-1.5f*Ramp(133,155)+5*Ramp(299,375);
        }
        GameObject root;
        AssetImportContext ctx;
        Material mat;
        Course03Track route;
        V[] nodes;
        float len;
        System.Random rng;
        float R(float lo,float hi) => Lerp(lo,hi,(float)rng.NextDouble());
        static V Rad(float a) => new V(Cos(a),0,Sin(a));
        static V XZ(float x,float z) => new V(x,ground,z);
        static V Flat(V v) => new V(v.x,0,v.z);
        V Right(float s) => V.Cross(up,route.Forward(s)).normalized;
        V At(float s,float x,float h=0)
        {
            V p=route.Sample(s)+Right(s)*x;
            p.y=route.SurfaceHeight(s,x)+h;
            return p;
        }
        float Distance(V point)
        {
            float best=float.MaxValue;
            for(int i=0;i<N;i+=2)
            {
                float x=point.x-nodes[i].x,z=point.z-nodes[i].z;
                best=Min(best,x*x+z*z);
            }
            return Sqrt(best);
        }

        public void Build(AssetImportContext context)
        {
            ctx=context;
            plan=JsonUtility.FromJson<Plan>(File.ReadAllText(ctx.assetPath));
            rng=new System.Random(plan.seed);
            root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
            ctx.AddObjectToAsset("course",root);
            ctx.SetMainObject(root);
            string path=Hollow?"Assets/Meadow/Lantern.shader":"Assets/Meadow/Gouache.shader";
            ctx.DependsOnArtifact(path);
            mat=new Material(AssetDatabase.LoadAssetAtPath<Shader>(path)){name="Gouache"};
            if(!Hollow) mat.SetFloat("_Course",int.Parse(root.name.Substring(6)));
            if(Festival || Ranch) mat.SetFloat("_Dusk",Ranch?.7f:1);
            if(Forest) mat.SetFloat("_Woodland",1);
            if(Sky) mat.SetFloat("_Starlight",1);
            route=root.AddComponent<Course03Track>();
            if(Island) CoastPath();
            else SampleLoop();
            RaceLine();
            if(Island) CoastTerrain();
            else if(Forest) Greenwood();
            else if(Sky) CloudGarden();
            else if(Ranch) RanchArt();
            else if(Outing) OutingArt();
            else if(Hollow) Caverns();
            else if(Valley) Highlands();
            else LandscapeArt();
            ctx.AddObjectToAsset("paint",mat);
            RaceObjects();
        }

        GameObject Child(string name,Transform parent=null)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent?parent:root.transform,false);
            return go;
        }

        void Layer(string name, InkMesh art, bool collision=false, bool cast=true)
        {
            // The tour hides the original horizon as a single named layer.
            bool skyline=name=="Clouds and folds" || name=="Faint ridges" || name=="DistantHills";
            if(collision || skyline || name=="Circuit markings" || name=="Verge") Register(art.Bake(name),collision,cast);
            else foreach(var part in art.Scenery(name)) Register(part,false,cast);
        }

        GameObject Register(Mesh mesh,bool collision,bool cast)
        {
            ctx.AddObjectToAsset(mesh.name,mesh);
            var go=Child(mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            if(!cast) renderer.shadowCastingMode=ShadowCastingMode.Off;
            if(collision) go.AddComponent<MeshCollider>().sharedMesh=mesh;
            return go;
        }

        // The later courses use a uniform cubic B-spline. Its continuous curvature
        // keeps the inside verge from folding over at the last hairpin.
        void SampleLoop()
        {
            int n=plan.x.Length;
            V P(int i) => new V(plan.x[(i+n)%n],0,plan.z[(i+n)%n]);
            var raw=new List<V>{SmoothLoop?(P(-1)+4*P(0)+P(1))/6:P(0)};
            var distances=new List<float>{0};
            for(int i=0;i<n;i++)
            {
                V a=P(i-1),b=P(i),c=P(i+1),d=P(i+2);
                for(int j=1;j<=100;j++)
                {
                    float t=j*.01f;
                    float u=1-t;
                    V p=SmoothLoop ? (a*(u*u*u)+b*(4-6*t*t+3*t*t*t)+c*(4-6*u*u+3*u*u*u)+d*(t*t*t))/6 :
                        .5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                    len+=V.Distance(p,raw[raw.Count-1]);
                    raw.Add(p); distances.Add(len);
                }
            }
            nodes=new V[N];
            float[] bank=new float[N];
            int[] fence=new int[N];
            var widths=Forest ? new float[N] : null;
            int k=1;
            for(int i=0;i<N;i++)
            {
                float s=len*i/N;
                while(distances[k]<s) k++;
                V p=V.Lerp(raw[k-1],raw[k],InverseLerp(distances[k-1],distances[k],s));
                if(Forest)
                {
                    p.y=TrailHeight(s);
                    widths[i]=TrailWidth(s);
                    fence[i]=1;
                }
                else if(Sky)
                {
                    p.y=SkyHeight(s);
                    fence[i]=1;
                }
                else if(Ranch) p.y=HillHeight(s);
                else if(Outing)
                {
                    OutingProfile(s,ref p,out bank[i],out fence[i]);
                }
                else if(Hollow)
                {
                    p.y=Descent(s);
                    fence[i]=1;
                }
                else if(Valley)
                {
                    float d=Min(s,len-s);
                    float t=InverseLerp(11,60,d);
                    p.y=Rise(p.x)+1.8f*(1+Cos(PI*t));
                    V right=V.Cross(up,raw[k]-raw[k-1]).normalized;
                    bank[i]=(Rise(p.x+6*right.x)-Rise(p.x-6*right.x))/12;
                    fence[i]=d<58?1:0;
                }
                else if(!Lake)
                {
                    float d=Min(s,len-s);
                    p.y=d<60?1.8f*(1+Cos(PI*d/60)):0;
                    fence[i]=d<58?1:0;
                }
                else
                {
                    float u=s/len;
                    float Bump(float center,float radius) => .5f+.5f*Cos(PI*Clamp01(Abs(u-center)/radius));
                    p.y=.8f*Bump(.34f,.25f)+.45f*Bump(.785f,.112f);
                    bank[i]=-.055f*Bump(.34f,.20f)-.111f*Bump(.785f,.104f);
                }
                Contour(s,raw[k]-raw[k-1],ref p,ref bank[i]);
                if((Lake || Valley) && p.y<-.05f) fence[i]=1;
                nodes[i]=p;
            }
            route.SetLayout(nodes,len,bank,fence,plan.pads.Select(u=>u*len).ToArray(),root.name);
            if(Forest) route.SetLedges(widths);
        }

        T Load<T>(string path) where T:UnityEngine.Object
        {
            ctx.DependsOnArtifact(path);
            var result=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!result) throw new InvalidDataException(path);
            return result;
        }

        void RaceObjects()
        {
            Transform grid=Child("Grid").transform;
            for(int i=0;i<4;i++)
            {
                float s=-4-3*(i/2);
                Child("P"+(i+1),grid).transform.SetPositionAndRotation(
                    At(s,i%2==0?2.45f:-2.45f,.015f),Quaternion.LookRotation(route.Forward(s)));
            }
            var gates=Child("Checkpoints").transform;
            for(int i=0;i<Course03Drive.CheckpointCount;i++)
            {
                float s=len*i/Course03Drive.CheckpointCount;
                var gate=Child(i==0?"StartFinish":$"CP_{i:00}",gates);
                gate.transform.SetPositionAndRotation(At(s,0,.9f),Quaternion.LookRotation(route.Forward(s),route.SurfaceNormal(s,0)));
                var trigger=gate.AddComponent<BoxCollider>();
                trigger.isTrigger=true;
                if(Ranch && HillFork.Active(s))
                {
                    gate.transform.rotation=Quaternion.LookRotation(route.Forward(s),up);
                    trigger.size=new V(2*route.HalfWidth(s),1.8f+HillFork.Deck(s),.42f);
                }
                else trigger.size=new V(12,1.8f,.42f);
            }
            var items=Child("Items").AddComponent<Course03Items>();
            items.course=route;
            const string art="Assets/Course03/Art/";
            items.honeyMesh=Load<Mesh>(art+"Prop_Honey.asset");
            items.material=Load<Material>(art+"course03.mat");
            int courseNumber=int.Parse(root.name.Substring(6));
            foreach(float u in plan.itemRows)
                foreach(float x in new[]{-4.2f,-1.4f,1.4f,4.2f})
                {
                    var g=Child("Pod "+items.pods.Count,items.transform);
                    g.AddComponent<MeshFilter>();
                    g.AddComponent<MeshRenderer>();
                    CoursePickups.Bind(g,courseNumber,items.pods.Count,ctx);
                    var pod=new Course03Items.Pod {visual=g.transform,station=u*len,lateral=x};
                    // Boats mark a choice between the outer boost line and an inside pair of pods.
                    if(Lake && u>.6f && x>0) pod.station=362;
                    // Weave between opposing flower patches rather than clearing one straight row.
                    if(Picnic && u<.10f && x<0) pod.station=114;
                    if(Picnic && u>.2f && u<.7f)
                    {
                        bool leftFirst=u<.4f;
                        pod.station+=(leftFirst==(x<0)?-1:1)*10;
                    }
                    if(Ranch && u>.4f && u<.5f && x<0)
                    {
                        pod.station=136;
                        pod.lateral=x< -2?-6.79f:-4.21f;
                    }
                    items.pods.Add(pod);
                }
            items.PosePickups(0);
        }
    }
}
