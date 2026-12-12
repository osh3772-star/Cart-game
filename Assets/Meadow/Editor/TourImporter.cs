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
    [ScriptedImporter(14,"tour",500)]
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
            var palette=JsonUtility.FromJson<Palette>(File.ReadAllText(ctx.assetPath));
            accent=palette.paint;
            trim=palette.trim;
            string map=n==3?"Assets/Course03/Prefabs/course03.prefab":"Assets/Meadow/"+key+".kartmap";
            t=Source<GameObject>(map).GetComponent<Course03Track>();
            var panorama=Source<Texture2D>("Assets/Tour/Art/"+key+"-sky.png");
            var sky=new Material(Source<Shader>("Assets/Tour/Panorama.shader")){name="Illustrated sky",mainTexture=panorama};
            var dir=t.Forward(0);
            sky.SetFloat("_Yaw",.62f-Atan2(dir.x,dir.z)/PI);
            sky.SetFloat("_Base",n==8?.29f:n==4?.52f:n==3?.46f:.26f);
            sky.SetFloat("_Scale",n==8?1.18f:1.47f);
            stage.horizon=sky;
            ctx.AddObjectToAsset("horizon",sky);
            enamel=new Material(Source<Shader>("Assets/Tour/Enamel.shader")){name="Enamel"};
            if(n==5 || n==8) enamel.SetColor("_Sun",new Color(.88f,.86f,1f));

            ctx.AddObjectToAsset("enamel",enamel);
            Vistas(key);
            Story(palette.stops);
            Weather();
            Specialties();
            Events();
            Sections();
            Landmarks(panorama);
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
