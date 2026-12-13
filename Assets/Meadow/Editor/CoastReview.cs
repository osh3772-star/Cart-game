using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Game;
using KartUnity.Courses;
using KartUnity.Online;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

// Editor-only. Capture the same pursuit camera, kart and AI as a race, at repeatable stations.
public static class CoastReview
{
    static string Option(string name,string fallback)
    {
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,name);
        return i>=0 && i+1<args.Length ? args[i+1] : fallback;
    }

    public static void Run()
    {
        string folder="Builds/"+Option("-album","Journey");
        Directory.CreateDirectory(folder);
        int first=int.Parse(Option("-first","1")), last=int.Parse(Option("-last",CourseCatalog.Courses.Length.ToString()));
        int width=int.Parse(Option("-pixels","704")),height=width*9/16;
        int interval=int.Parse(Option("-interval","25"));
        int slot=int.Parse(Option("-lane","0"));
        int vehicle=int.Parse(Option("-vehicle","0")), driver=int.Parse(Option("-driver","0"));
        int fps=int.Parse(Option("-film","0"));
        bool rotate=Array.IndexOf(Environment.GetCommandLineArgs(),"-cast")>=0;
        int[] displayVehicles={0,6,2,1,5,4,3,6,1,7,0};
        if(interval<=0 || width<16 || width>7680 || fps<0 || fps>60 || (fps!=0 && 60%fps!=0))
            throw new ArgumentException("Pick a positive interval and an integer divisor of 60 fps");
        int[] marks=Array.ConvertAll(Option("-marks","-1").Split(','),s=>int.Parse(s));
        var pilot=typeof(OnlineRace).GetMethod("Autopilot",BindingFlags.Instance|BindingFlags.NonPublic);
        var awake=typeof(Course03Drive).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic);
        var previous=RenderTexture.active;
        var screen=new RenderTexture(width,height,24){antiAliasing=width>=1000?4:2,hideFlags=HideFlags.HideAndDontSave};
        var tex=new Texture2D(width,height,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
        try
        {
            for(int n=first;n<=last;n++)
            {
                string id="course"+n.ToString("00");
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var t=race.course;
                var stage=TourStage.Mount(t);
                var culling=Array.IndexOf(Environment.GetCommandLineArgs(),"-measure")>=0
                    ?new CourseVisibility(id,t.transform):null;
                var cam=race.chaseCamera;
                TourLens.Attach(cam,stage);
                if(n==10) stage.SetMist(true);
                cam.targetTexture=screen;
                var k=new GameObject("Runner").AddComponent<Course03Drive>();
                k.course=t; k.wheels=k.frontSteering=new Transform[0];
                k.spawn=t.transform.Find("Grid/P"+(slot+1));
                k.chaseCamera=cam; k.cameraFloor=race.cameraFloor;
                if(rotate)
                {
                    driver=n==5?2:(n-1)%KartRoster.DriverNames.Length;
                    vehicle=displayVehicles[(n-1)%displayVehicles.Length];
                }
                var skin=race.catalog.Spawn(driver,vehicle,k.transform);
                k.body=skin.transform;
                skin.SetBodyColor(new Color32(240,137,119,255));
                k.visualTick=skin.Tick;
                KartRoster.Apply(k,driver,vehicle);
                awake.Invoke(k,null);
                var bot=(Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{slot,19f});
                var path=new StringBuilder("s,x,y,z,rx,rz,half,bank,fenced,turn\n");
                for(int s=0;s<t.Length;s++)
                {
                    V p=t.Sample(s),r=V.Cross(V.up,t.Forward(s)).normalized;
                    path.AppendLine(FormattableString.Invariant($"{s},{p.x:F3},{p.y:F3},{p.z:F3},{r.x:F4},{r.z:F4},{t.HalfWidth(s):F2},{t.Bank(s):F3},{(t.Fenced(s)?1:0)},{V.SignedAngle(t.Forward(s-6),t.Forward(s+6),V.up):F2}"));
                }
                File.WriteAllText($"{folder}/{id}.csv",path.ToString());
                var frames=new StringBuilder("tick,s,x,y,speed,air,dive,roll,viewY,rewards,targets,landings,gates,hits\n");
                int count=0,mark=0;
                for(int i=0;i<5700 && k.CompletedLaps==0;i++)
                {
                    k.Drive(bot(k),1f/60);
                    k.UpdateCamera(1-Mathf.Exp(-8f/60));
                    if(!k.LapStarted || k.CompletedLaps>0) continue;
                    // Show collection on the real race clock, without rolling
                    // a random item into this repeatable driving rehearsal.
                    race.items.now=k.SimTime;
                    if(!k.Airborne) race.items.Collect(k.Distance,k.Lateral,k.SimTime);
                    frames.AppendLine(FormattableString.Invariant($"{i},{k.Distance:F2},{k.Lateral:F2},{k.transform.position.y:F2},{k.Speed:F2},{(k.Gliding?1:0)},{(k.Submerged?1:0)},{k.transform.eulerAngles.z:F2},{cam.transform.position.y:F2},{k.RouteRewards},{k.TargetsReached},{k.CleanLandings},{k.StarGates},{k.CourseHits}"));
                    int station=marks[0]<0?mark*interval:mark<marks.Length?marks[mark]:int.MaxValue;
                    if(fps>0 ? i%(60/fps)!=0 : k.Distance<station) continue;
                    stage.Pose(k.SimTime);
                    Shader.SetGlobalFloat("_TourFrame",k.SimTime);
                    if(culling!=null)
                    {
                        culling.Sample(cam);
                        count++; mark++;
                        continue;
                    }
                    cam.Render();
                    RenderTexture.active=screen;
                    tex.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    RenderTexture.active=previous;
                    string key=fps>0 ? $"frame{count:0000}" : $"{station:000}";
                    File.WriteAllBytes($"{folder}/{id}-{key}.jpg",tex.EncodeToJPG(width>=1000?95:88));
                    count++; mark++;
                }
                culling?.Report();
                cam.targetTexture=null;
                File.WriteAllText($"{folder}/{id}-drive.csv",frames.ToString());
                Debug.Log($"COAST album {id} frames={count} lap={k.CompletedLaps} prizes={k.RouteRewards} reached={k.TargetsReached} in {k.LastLap:F2}s");
                if(k.CompletedLaps!=1) throw new Exception("Lap not completed "+id);
            }
        }
        finally
        {
            RenderTexture.active=previous;
            Shader.SetGlobalFloat("_TourFrame",0);
            Object.DestroyImmediate(screen); Object.DestroyImmediate(tex);
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }
}
