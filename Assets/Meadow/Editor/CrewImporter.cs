using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
using KartUnity.Courses;

// Vertex order, loop winding and pivots come from Tools/Tour/make_crew.py.
[ScriptedImporter(1,"crew")]
public sealed class CrewImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        using var input=new BinaryReader(File.OpenRead(ctx.assetPath));
        if(new string(input.ReadChars(4))!="FAN1") throw new InvalidDataException(ctx.assetPath);
        var key=Path.GetFileNameWithoutExtension(ctx.assetPath);
        var root=new GameObject(key);
        ctx.AddObjectToAsset("Crew",root);
        ctx.SetMainObject(root);
        var rig=root.AddComponent<TracksideCrew>();
        rig.number=int.Parse(key.Substring(6));
        const string shader="Assets/Tour/Enamel.shader";
        ctx.DependsOnArtifact(shader);
        var paint=new Material(AssetDatabase.LoadAssetAtPath<Shader>(shader)){name="Porcelain"};
        ctx.AddObjectToAsset("Paint",paint);
        Vector3 Vector()=>new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        foreach(string part in new[]{"Body","Head","Left","Right"})
        {
            var obj=new GameObject(part);
            obj.transform.SetParent(root.transform,false);
            obj.transform.localPosition=Vector();
            int count=input.ReadInt32(),length=input.ReadInt32();
            if(count<1 || count>65535 || length<3 || length>300000 || length%3!=0) throw new InvalidDataException(part);
            var vertices=new Vector3[count];
            var normals=new Vector3[count];
            var colors=new Color32[count];
            for(int i=0;i<count;i++)
            {
                vertices[i]=Vector();
                normals[i]=Vector();
                uint c=input.ReadUInt32();
                colors[i]=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
            }
            int[] faces=new int[length];
            for(int i=0;i<length;i++) faces[i]=input.ReadUInt16();
            var mesh=new Mesh{name=part,vertices=vertices,normals=normals,colors32=colors,triangles=faces};
            ctx.AddObjectToAsset(part,mesh);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=paint;
        }
    }
}
