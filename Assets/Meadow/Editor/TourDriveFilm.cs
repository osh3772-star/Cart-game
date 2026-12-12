using System.IO;
using System.Reflection;
using KartUnity.Courses;
using KartUnity.Online;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Offline render of the game's 60 Hz driver. No HUD, phones, opponents or network.
public static class TourDriveFilm
{
    static readonly int[] approach={295,37,15,40,232,142,33,321,130,363};
    public static void Run()
    {
        const string folder="Builds/Film";
        Directory.CreateDirectory(folder);
        RenderTexture target=null;
        Texture2D image=null;
        var pilot=typeof(OnlineRace).GetMethod("Autopilot",BindingFlags.Instance|BindingFlags.NonPublic);
        try
        {
            for(int n=1;n<=10;n++)
            {
                string id="course"+n.ToString("00");
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var t=race.course;
                var stage=TourStage.Mount(t);
                var cam=race.chaseCamera;
                TourLens.Attach(cam,stage);
                if(n==10)stage.SetMist(true);
                target=new RenderTexture(960,540,24){antiAliasing=2};
                image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                cam.targetTexture=target;
                var k=new GameObject("Pilot").AddComponent<Course03Drive>();
                k.course=t;
                k.wheels=k.frontSteering=new Transform[0];
                k.spawn=t.transform.Find("Grid/P1");
                k.chaseCamera=cam;
                k.cameraFloor=race.cameraFloor;
                var skin=race.catalog.Spawn(0,0,k.transform);
                skin.SetBodyColor(new Color32(240,140,120,255));
                k.ResetRun();
                var bot=(System.Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{0,19f});
                int count=0;
                for(int i=0;i<5400 && count<120;i++)
                {
                    var input=bot(k);
                    k.Drive(input,1f/60);
                    k.UpdateCamera(1-Mathf.Exp(-8f/60));
                    skin.Tick(k.Speed,input.steer,1f/60);
                    if(i%3!=0 || (count==0 && (!k.LapStarted || k.Distance<approach[n-1])))continue;
                    stage.Pose(k.SimTime);
                    Shader.SetGlobalFloat("_TourFrame",k.SimTime);
                    cam.Render();
                    var previous=RenderTexture.active;
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                    RenderTexture.active=previous;
                    File.WriteAllBytes($"{folder}/{id}-{count:000}.jpg",image.EncodeToJPG(90));
                    count++;
                }
                if(count!=120)throw new System.Exception("Short sequence "+id);
                Debug.Log("FILM "+id+" "+count);
                cam.targetTexture=null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }
        finally
        {
            Shader.SetGlobalFloat("_TourFrame",0);
            if(target) Object.DestroyImmediate(target);
            if(image) Object.DestroyImmediate(image);
        }
    }
}
