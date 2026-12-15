using System;
using System.IO;
using System.Linq;
using KartUnity.Courses;
using KartUnity.Online;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

public static class StoryReview
{
    public static void Check(TourStage stage)
    {
        string[] required=stage.number switch {
            1=>new[]{"S002","S005","S007","S010","S012","S014-A","S014-B","S015","S016"},
            3=>new[]{"C001","S007","S010"},
            4=>new[]{"S015"},
            5=>new[]{"C010-A","C010-B","C010-C","C045","C046","S005","S010","S012","S014-A","S016"},
            6=>new[]{"S002","C045","S014-A","C046","S007","S010","S016","S005"},
            7=>new[]{"S004","C020","C043","C045","S002","S005","S014-A","S014-B"},
            9=>new[]{"S005"},
            10=>new[]{"C001","S007"},
            11=>new[]{"C018","C019_A","C019_B","C042_A","C042_B","C047","S009","S011"},
            _=>Array.Empty<string>()
        };
        var all=stage.GetComponentsInChildren<MeshFilter>();
        string id=$"course{stage.number:00}";
        // The village keeps the original host on the mill approach alongside the new stops.
        bool hasHost=stage.number==1 || required.Length==0;
        if(hasHost!=(stage.crew!=null) || hasHost==KartUnity.Game.CourseCatalog.Find(id).story)
            throw new Exception("Unexpected spectator setup on "+id);
        foreach(string key in required)
        {
            if(!all.Any(x=>x.name.StartsWith(key,StringComparison.Ordinal) && x.sharedMesh && x.sharedMesh.vertexCount>0))
                throw new Exception("Missing "+key+" on "+id);
        }
        if(required.Length==0 && all.Any(x=>System.Text.RegularExpressions.Regex.IsMatch(x.name,"^[CS][0-9]{3}")))
            throw new Exception("Unexpected decoration on "+id);
        int Count(string key)=>all.Count(x=>x.sharedMesh.name==key);
        if(Count("C001")!=(stage.number==3 || stage.number==10?1:0) ||
           Count("C010")!=(stage.number==5?9:0) ||
           all.Count(x=>x.name.StartsWith("C020 "))!=(stage.number==7?4:0))
            throw new Exception("Unexpected cast on "+id);
        Debug.Log("DECOR VERIFIED "+id+" "+string.Join(" ",required));
    }

    public static void Refresh()
    {
        foreach(int n in new[]{6,9})
            AssetDatabase.ImportAsset($"Assets/Meadow/course{n:00}.kartmap",ImportAssetOptions.ForceUpdate);
        foreach(int n in new[]{3,4,5,6,7,9,10})
            AssetDatabase.ImportAsset($"Assets/Tour/Resources/Tour/course{n:00}.tour",ImportAssetOptions.ForceUpdate);
        Capture();
    }

    public static void Capture()
    {
        const string folder="Builds/Story/";
        Directory.CreateDirectory(folder);
        foreach(int n in new[]{3,4,5,6,7,9,10})
        {
            string id="course"+n.ToString("00");
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            var stage=TourStage.Mount(t);
            if(!stage) throw new Exception("No tour for "+id);
            var cam=race.chaseCamera;
            TourLens.Attach(cam,stage);
            if(n==4)
            {
                MeadowAuthor.Chase(cam,t.Sample(106),t.Forward(106));
                MeadowAuthor.Shoot(cam,folder+"course04-stream.png",960,540);
            }
            var mount=new GameObject("Preview").transform;
            race.catalog.Spawn(0,0,mount).SetBodyColor(new Color32(240,140,120,255));
            Check(stage);
            CourseGallery.Cover(cam,t,n);
            mount.gameObject.SetActive(false);
            bool shown=race.items.gameObject.activeSelf;
            race.items.gameObject.SetActive(false);
            MeadowAuthor.Shoot(cam,$"{folder}{id}-card.png",1280,720);
            race.items.gameObject.SetActive(shown);
            cam.GetComponent<TourLens>().immersion=0;
            mount.gameObject.SetActive(true);
            foreach(Transform obj in stage.transform)
            {
                if(!System.Text.RegularExpressions.Regex.IsMatch(obj.name,"^[CS][0-9]{3}")) continue;
                var s=Enumerable.Range(0,800).Select(i=>i*t.Length/800)
                    .OrderBy(d=>V.ProjectOnPlane(t.Sample(d)-obj.position,V.up).sqrMagnitude).First();
                foreach(var r in obj.GetComponentsInChildren<MeshRenderer>())
                    if(!r.sharedMaterial || r.sharedMaterial.name=="Default-Material" || ShaderUtil.ShaderHasError(r.sharedMaterial.shader))
                        throw new Exception("Invalid material "+id+" "+r.name);
                var ground=t.transform.Find("Ground").GetComponent<MeshCollider>();
                if(ground && ground.Raycast(new Ray(obj.position+V.up*32,V.down),out var hit,70))
                    Debug.Log($"FLOOR {id} {obj.name} ground={hit.point.y:F2} datum={obj.position.y:F2}");
                Debug.Log($"STORY {id} {obj.name} {s:F1} {obj.position} {obj.localScale.x}");
                foreach(int lead in new[]{24,15,9})
                {
                    V p=t.Sample(s-lead)+V.up*.02f,dir=t.Forward(s-lead);
                    mount.SetPositionAndRotation(p,Quaternion.LookRotation(dir,t.SurfaceNormal(s-lead,0)));
                    MeadowAuthor.Chase(cam,p,dir);
                    MeadowAuthor.Shoot(cam,$"{folder}{id}-{obj.name}-{lead:00}.png",960,540);
                }
                var bounds=obj.GetComponentsInChildren<MeshRenderer>().First().bounds;
                foreach(var r in obj.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(r.bounds);
                var look=bounds.center;
                cam.transform.position=look+(-obj.forward+V.up*.21f)*Mathf.Max(bounds.size.y,bounds.size.x*.61f)*1.62f;
                cam.transform.LookAt(look);
                cam.fieldOfView=44;
                MeadowAuthor.Shoot(cam,$"{folder}{id}-{obj.name}-detail.png",960,540);
            }
        }
    }
}
