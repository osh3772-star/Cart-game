using System;
using System.IO;
using System.Collections.Generic;
using KartUnity.Courses;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace KartUnity.Meadow
{
    // Keep the expensive construction in the editor, including the legacy third course.
    [ScriptedImporter(64,"tour",500)]
    public sealed class TourImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context) => new TourBuilder().Build(context);
    }

    partial class TourBuilder
    {
        AssetImportContext ctx;
        TourStage stage;
        Course03Track t;
        [Serializable] class Palette {public int paint,trim; public Stop[] stops;}
        Material enamel;
        int n,accent,trim;
        const int white=0xFFF5CE,ink=0x283451,gold=0xFFBB32;
        static readonly V up=V.up;
        readonly List<Transform> moving=new List<Transform>();
        readonly List<V> motion=new List<V>();

        T Source<T>(string path) where T:UnityEngine.Object
        {
            ctx.DependsOnArtifact(path);
            T obj=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!obj) throw new InvalidDataException("Missing tour source "+path);
            return obj;
        }

        public void Build(AssetImportContext context)
        {
            ctx=context;
            string key=Path.GetFileNameWithoutExtension(ctx.assetPath);
            n=int.Parse(key.Substring(6));
            var root=new GameObject("Tour "+key);
            ctx.AddObjectToAsset("Tour",root);
            ctx.SetMainObject(root);
            stage=root.AddComponent<TourStage>();
            stage.number=n;
            stage.performance=root.AddComponent<TourMotion>();
            var footprint=new InkMesh();
            footprint.Face(new V(-1.26f,0,-1.62f),new V(-1.26f,0,1.62f),new V(1.26f,0,1.62f),new V(1.26f,0,-1.62f),white);
            stage.tyreFootprint=footprint.Bake("Tyre footprint");
            stage.tyreShade=new Material(Source<Shader>("Assets/Tour/Contact.shader")){name="Tyre shade"};
            ctx.AddObjectToAsset("contact",stage.tyreFootprint);
            ctx.AddObjectToAsset("shade",stage.tyreShade);
            var palette=JsonUtility.FromJson<Palette>(File.ReadAllText(ctx.assetPath));
            accent=palette.paint;
            trim=palette.trim;
            string map=n==3?"Assets/Course03/Prefabs/course03.prefab":"Assets/Meadow/"+key+".kartmap";
            t=Source<GameObject>(map).GetComponent<Course03Track>();
            var panorama=Source<Texture2D>("Assets/Tour/Art/"+(n==11?"course01":key)+"-sky.png");
            var sky=new Material(Source<Shader>("Assets/Tour/Panorama.shader")){name="Illustrated sky",mainTexture=panorama};
            var dir=t.Forward(0);
            sky.SetFloat("_Yaw",.62f-Atan2(dir.x,dir.z)/PI);
            sky.SetFloat("_Base",n==11?.454f:n==8?.29f:n==4?.282f:n==3?.338f:.26f);
            if(n==11) sky.SetFloat("_Lagoon",1);
            sky.SetFloat("_Scale",n==11?.88f:n==8?1.18f:n==4?.89f:n==3?1.09f:1.47f);
            if(n==2 || n==10)
            {
                sky.SetFloat("_Night",n==2?1:2);
                float sight=n==2?97:288;
                var moon=(t.Forward(sight)+Right(sight)*(n==2?-.29f:.26f)).normalized;
                sky.SetVector("_Moon",new Vector4(moon.x,n==2?.275f:.39f,moon.z,0));
            }
            stage.horizon=sky;
            ctx.AddObjectToAsset("horizon",sky);
            enamel=new Material(Source<Shader>("Assets/Tour/Enamel.shader")){name="Enamel"};
            if(n==5 || n==8) enamel.SetColor("_Sun",new Color(.88f,.86f,1f));

            ctx.AddObjectToAsset("enamel",enamel);
            if(n==11) IslandScenery();
            else Vistas(key);
            Story(palette.stops);
            Weather();
            Specialties();
            Events();
            SidePath();
            if(n==4) ValleyRailway();
            Sections();
            Landmarks(panorama);
            Challenges();
            LocalScenes();
            Wildlife();
            FinishLights();
            stage.moving=moving.ToArray();
            stage.motion=motion.ToArray();
        }

        V Right(float s)=>V.Cross(up,t.Forward(s)).normalized;
        Quaternion Face(float s)=>Quaternion.LookRotation(V.ProjectOnPlane(t.Forward(s),up));
        V At(float s,float x,float h=0)
        {
            V p=t.Sample(s)+Right(s)*x;
            p.y=t.SurfaceHeight(s,x)+h;
            return p;
        }

        Transform Node(string key,Transform parent=null)
        {
            var obj=new GameObject(key);
            obj.transform.SetParent(parent?parent:stage.transform,false);
            return obj.transform;
        }

        Transform Layer(string key,Mesh mesh,Material material,Transform parent=null,bool casts=true)
        {
            ctx.AddObjectToAsset(key,mesh);
            var obj=Node(key,parent);
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var render=obj.gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=material;
            if(!casts) render.shadowCastingMode=ShadowCastingMode.Off;
            return obj;
        }

        void StaticScenery(string key,InkMesh m)
        {
            foreach(var piece in m.Scenery(key)) Layer(piece.name,piece,enamel);
        }

        Transform Part(string key,InkMesh m,Transform parent=null)=>Layer(key,m.Bake(key),enamel,parent);
        Transform Motion(string key,V pos,Quaternion rot,V speed)
        {
            var pivot=Node(key+" "+moving.Count);
            pivot.SetPositionAndRotation(pos,rot);
            var child=Node("Moving",pivot);
            moving.Add(child);
            motion.Add(speed);
            return child;
        }
    }
}
