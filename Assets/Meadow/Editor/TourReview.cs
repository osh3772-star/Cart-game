using System;
using System.IO;
using System.Linq;
using KartUnity.Courses;
using KartUnity.Online;
using UnityEditor.SceneManagement;
using UnityEngine;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

public static class TourReview
{
    static readonly float[] viewpoints={152,155,292,99,269,82,158,420,105,253,452};

    public static void VerifyAndCapture()
    {
        TourAudit.Run();
        Capture();
    }

    public static void Capture()
    {
        string folder="Builds/Tour/";
        Directory.CreateDirectory(folder);
        for(int n=1;n<=viewpoints.Length;n++)
        {
            string id="course"+n.ToString("00");
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            var stage=TourStage.Mount(t);
            if(!stage) throw new Exception("Tour missing "+id);
            var cam=race.chaseCamera;
            TourLens.Attach(cam,stage);
            if(n==10) stage.SetMist(true);
            var mount=new GameObject("Preview").transform;
            race.catalog.Spawn(0,0,mount).SetBodyColor(new Color32(240,140,120,255));
            var rows=Enumerable.Range(0,800).Select(j=>{
                float s=t.Length*j/800;
                V p=t.Sample(s);
                return FormattableString.Invariant($"{s:F4},{p.x:F4},{p.y:F4},{p.z:F4},{t.Bank(s):F3},{t.HalfWidth(s):F2},{t.Fenced(s)}");
            }).ToArray();
            File.WriteAllLines(folder+id+".csv",rows);
            Debug.Log($"TOUR {id} {t.Length} samples {t.Count} {cam.farClipPlane} {RenderSettings.skybox.name}");
            for(int j=0;j<21;j++)
            {
                float s=j==0?-4:j<15?t.Length*j/15:viewpoints[n-1]+(j-15)*8;
                if(j==18 && n==10) {s=viewpoints[9]; stage.SetMist(false);}
                if(j>=19 && stage.crew) s=TracksideCrew.Stations[n-1]-(j==19?20:12);
                stage.Pose(j==18 && n==10?15*.86f:j*.86f);
                V p=t.Sample(s),f=t.Forward(s);
                if(j==0) p+=V.Cross(V.up,f).normalized*2.45f;
                p.y+=.015f;
                mount.SetPositionAndRotation(p,Quaternion.LookRotation(f,t.SurfaceNormal(s,0)));
                MeadowAuthor.Chase(cam,p,f);
                MeadowAuthor.Shoot(cam,folder+id+"-"+j+".png");
                if(j==20 && stage.crew)
                {
                    var actor=stage.crew.transform;
                    V look=actor.position+V.up*actor.localScale.y;
                    cam.transform.position=look+(-actor.forward*4.5f+V.up*.40f)*actor.localScale.y;
                    cam.transform.LookAt(look);
                    cam.fieldOfView=32;
                    MeadowAuthor.Shoot(cam,folder+id+"-crew.png");
                }
            }
        }
    }
}
