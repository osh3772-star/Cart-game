using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Online;
using KartUnity.Game;
using Object=UnityEngine.Object;

public static class SkyTideAudit
{
    const string folder="Builds/SkyTideReview";
    static void Require(bool valid,string what)
    {
        if(!valid) throw new System.Exception("SkyTide audit "+what);
    }
    public static void Run()
    {
        Directory.CreateDirectory(folder);
        bool film=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-skyFilm")>=0;
        var pilot=typeof(OnlineRace).GetMethod("Autopilot",BindingFlags.Instance|BindingFlags.NonPublic);
        var csv=new System.Text.StringBuilder("course,driver,vehicle,seconds,peak,laps,entry,exit\n");
        foreach(int n in new[]{8,4})
        {
            var id="course0"+n;
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            var stage=TourStage.Mount(t);
            var cam=race.chaseCamera;
            TourLens.Attach(cam,stage);
            var target=new RenderTexture(1280,720,24){antiAliasing=2};
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            cam.targetTexture=target;
            for(int run=0;run<32;run++)
            {
                int vehicle=run%8,driver=run/8;
                var k=new GameObject("SkyTide audit").AddComponent<Course03Drive>();
                k.course=t;
                k.wheels=k.frontSteering=new Transform[0];
                k.spawn=t.transform.Find("Grid/P1");
                k.chaseCamera=cam;
                k.cameraFloor=race.cameraFloor;
                var skin=race.catalog.Spawn(driver,vehicle,k.transform);
                k.body=skin.transform;
                skin.SetBodyColor(new Color32(240,115,112,255));
                k.visualTick=skin.Tick;
                KartRoster.Apply(k,driver,vehicle);
                typeof(Course03Drive).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(k,null);
                var bot=(System.Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{0,19f});
                int ticks=0,frames=0;
                float peak=0,enter=0,exit=0;
                bool active=false;
                for(int i=0;i<4800 && k.CompletedLaps==0;i++)
                {
                    var input=bot(k);
                    k.Drive(input,1f/60);
                    bool deployed=n==4?k.Submerged:k.Gliding;
                    if(deployed)
                    {
                        if(!active) enter=k.Distance;
                        ticks++;
                        peak=Mathf.Max(peak,k.transform.position.y-t.SurfaceHeight(k.Distance,k.Lateral));
                        Require(SkyTideRig.Equipment(k.body,n==4?"BubbleTug(Clone)":"Sunray(Clone)").gameObject.activeSelf,"hidden");
                    }
                    if(active&&!deployed) exit=k.Distance;
                    active=deployed;
                    if(run==0)
                    {
                        k.UpdateCamera(1-Mathf.Exp(-8f/60));
                        bool window=k.LapStarted && (n==8 ? k.Distance>=410 && k.Distance<510 : k.Distance>=66 && k.Distance<164);
                        bool still=deployed && (ticks==34 || ticks==73 || ticks==109);
                        if((film&&window&&i%2==0) || still)
                        {
                            stage.Pose(k.SimTime);
                            Shader.SetGlobalFloat("_TourFrame",k.SimTime);
                            cam.Render();
                            var old=RenderTexture.active;
                            RenderTexture.active=target;
                            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                            image.Apply();
                            RenderTexture.active=old;
                            if(still) File.WriteAllBytes($"{folder}/{id}-{ticks}.png",image.EncodeToPNG());
                            if(film && window && i%2==0) File.WriteAllBytes($"{folder}/{id}-frame{frames++:000}.jpg",image.EncodeToJPG(94));
                        }
                    }
                }
                string result=$"{id},{driver+1},{vehicle+1},{ticks/60f:F2},{peak:F2},{k.CompletedLaps},{enter:F2},{exit:F2}";
                Debug.Log("SKYTIDE "+result);
                csv.AppendLine(result);
                Require(ticks>40 && exit>enter && !active && k.CompletedLaps==1,result);
                var equipment=SkyTideRig.Equipment(k.body,n==4?"BubbleTug(Clone)":"Sunray(Clone)");
                Require(!equipment.gameObject.activeSelf,"not retracted");
                k.ResetRun();
                Require(!k.Submerged && !k.Gliding && !equipment.gameObject.activeSelf,"reset");
                if (run==0)
                {
                    for (int step=0; step<3000 && !k.Gliding && !k.Submerged; step++) k.Drive(bot(k),1f/60);
                    Require(equipment.gameObject.activeSelf,"second deployment");
                    k.ResetRun();
                    Require(!equipment.gameObject.activeSelf && !k.Gliding && !k.Submerged,"reset during deployment");
                    Debug.Log("TRAVEL_RESET_PASS "+id);
                }
                Object.DestroyImmediate(k.gameObject);
            }
            cam.targetTexture=null;
            Object.DestroyImmediate(image); Object.DestroyImmediate(target);
        }
        File.WriteAllText(folder+"/runs.csv",csv.ToString());
        Debug.Log("SKYTIDE_PASS");
    }
}
