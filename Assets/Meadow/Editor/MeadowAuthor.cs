using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using KartUnity.Online;
using KartUnity.Courses;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

public static class MeadowAuthor
{
    const string Folder="Assets/Meadow/";
    public static string ScenePath(string id) => "Assets/KartOnline/Scenes/online-"+id+".unity";

    [MenuItem("Kart/Meadow/Rebuild circuits")]
    public static void Build() => Build(All);

    static readonly int[] All={1,2,4,5,6,7,8,9,10,11}, Outings={6,7}, Twilight={8,9}, Forest={10};
    // Build just the new scene without touching earlier tracks or their serialized IDs.
    public static void Coast()
    {
        Integrate(new[]{11});
    }

    static void Build(int[] courses)
    {
        foreach(int n in courses)
        {
            string id="course"+n.ToString("00");
            var scene=EditorSceneManager.OpenScene(KartOnlineAuthor.ScenePath);
            var race=Object.FindFirstObjectByType<OnlineRace>();
            Object.DestroyImmediate(race.course.gameObject);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+id+".kartmap");
            if(!prefab) throw new System.Exception("Cannot import "+id);
            var course=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            race.course=course.GetComponent<Course03Track>();
            race.items=course.GetComponentInChildren<Course03Items>();
            // The camera ray starts 60 m overhead. On the lower road it must ignore the upper deck.
            race.cameraFloor=(n!=2 && n!=10 && n!=11?new[]{"Ground"}:new[]{"Ground","Road","Verge"})
                .Select(name=>(Collider)course.transform.Find(name).GetComponent<MeshCollider>()).ToArray();
            var grid=course.transform.Find("Grid/P1");
            var camera=race.chaseCamera;
            camera.transform.position=grid.position-grid.forward*10+V.up*4.2f-grid.right*3;
            camera.transform.LookAt(grid.position+grid.forward*10);
            camera.farClipPlane=700;

            var sun=Object.FindFirstObjectByType<Light>();
            sun.transform.rotation=Quaternion.Euler(n==4?58:n==1?49:34,n==1?-38:58,0);
            sun.color=new Color(1,.965f,.903f);
            sun.shadowStrength=.82f;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.81f,.9f,.985f);
            RenderSettings.ambientEquatorColor=new Color(.74f,.75f,.72f);
            RenderSettings.ambientGroundColor=new Color(.53f,.44f,.38f);
            RenderSettings.fogColor=new Color(.79f,.93f,.96f);
            RenderSettings.fogStartDistance=n==1?64:45;
            RenderSettings.fogEndDistance=670;
            if(n==5)
            {
                RenderSettings.fog=false;
                RenderSettings.ambientSkyColor=new Color(.58f,.56f,.71f);
                RenderSettings.fogColor=new Color32(48,72,110,255);
                sun.intensity=.75f;
                sun.transform.rotation=Quaternion.Euler(74,24,0);
            }
            if(n==6) sun.transform.rotation=Quaternion.Euler(55,-26,0);
            if(n==7 || n==9)
            {
                RenderSettings.fogColor=new Color32(255,196,175,255);
                RenderSettings.fogStartDistance=32;
                RenderSettings.fogEndDistance=510;
                RenderSettings.ambientSkyColor=new Color(.92f,.73f,.84f);
                sun.transform.rotation=Quaternion.Euler(18,168,0);
                sun.color=new Color32(255,213,155,255);
                sun.shadowStrength=.69f;
            }
            if(n==8 || n==9)
            {
                sun.transform.rotation=n==8?Quaternion.Euler(47,-107,0):Quaternion.Euler(19,109,0);
                sun.shadowStrength=n==8?.52f:.66f;
                RenderSettings.fogColor=n==8?new Color32(186,162,227,255):new Color32(255,195,165,255);
                RenderSettings.fogStartDistance=40;
            }
            if(n==10)
            {
                sun.transform.rotation=Quaternion.Euler(45,-37,0);
                sun.shadowStrength=.58f;
                sun.color=new Color32(255,241,210,255);
                RenderSettings.ambientSkyColor=new Color32(191,223,228,255);
                RenderSettings.fog=true;
                RenderSettings.fogMode=FogMode.Linear;
                RenderSettings.fogColor=new Color32(208,236,229,255);
                RenderSettings.fogStartDistance=24;
                RenderSettings.fogEndDistance=146;
            }
            if(n==11)
            {
                sun.transform.rotation=Quaternion.Euler(53,-38,0);
                sun.shadowStrength=.63f;
                RenderSettings.fog=true;
                RenderSettings.fogMode=FogMode.Linear;
                RenderSettings.fogColor=new Color32(150,223,255,255);
                RenderSettings.fogStartDistance=68;
                RenderSettings.fogEndDistance=340;
            }
            string skyPath=Folder+id+"Sky.mat";
            var sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if(!sky)
            {
                sky=new Material(Shader.Find("KartUnity/Course03 Sky"));
                AssetDatabase.CreateAsset(sky,skyPath);
            }
            if(n==8 || n==9)
                sky.shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Twilight.shader");
            sky.SetColor("_Horizon",RenderSettings.fogColor);
            sky.SetColor("_Zenith",n==5?RenderSettings.fogColor:n==1 || n==4?new Color(.27f,.65f,.98f):new Color(.54f,.80f,.99f));
            sky.SetFloat("_Curve",n==1?.4f:.65f);
            if(n==6) sky.SetColor("_Zenith",new Color32(121,195,251,255));
            if(n==7 || n==9)
            {
                sky.SetColor("_Zenith",new Color32(255,164,159,255));
                sky.SetColor("_Horizon",new Color32(255,213,164,255));
                sky.SetColor("_SunGlow",new Color32(255,248,187,255));
                sky.SetFloat("_Curve",.32f);
            }
            if(n==8 || n==9) sky.SetFloat("_Night",n==8?1:0);
            if(n==10)
            {
                sky.SetColor("_Zenith",new Color32(134,194,219,255));
                sky.SetFloat("_Curve",.48f);
            }
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox=sky;
            if(!EditorSceneManager.SaveScene(scene,ScenePath(id))) throw new IOException(id);
            Debug.Log($"MEADOW {id} length {race.course.Length:F2}");
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Kart/Meadow/Render comparison views")]
    public static void Capture() => RenderViews(false,All);

    static void RenderViews(bool cards,int[] courses)
    {
        Directory.CreateDirectory("Builds/Views");
        foreach(int n in courses)
        {
            string id="course"+n.ToString("00");
            EditorSceneManager.OpenScene(ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            KartUnity.Courses.TourLens.Attach(race.chaseCamera,KartUnity.Courses.TourStage.Mount(t));
            var cam=race.chaseCamera;
            var mount=new GameObject("Picture kart").transform;
            race.catalog.Spawn(0,0,mount).SetBodyColor(new Color32(240,140,120,255));
            for(int j=0;j<5;j++)
            {
                float s=j==0?-4:j==4?-22:t.Length*j/4;
                V p=t.Sample(s), f=t.Forward(s);
                if(j==0) p+=V.Cross(V.up,f).normalized*2.45f;
                p.y+=.015f;
                mount.SetPositionAndRotation(p,Quaternion.LookRotation(f,t.SurfaceNormal(s,0)));
                Chase(cam,p,f);
                Shoot(cam,$"Builds/Views/{id}-{j}.png");
            }
            if(n==10)
                foreach(int s in new[]{25,84,194,314,349})
                {
                    V p=t.Sample(s), f=t.Forward(s);
                    mount.SetPositionAndRotation(p+V.up*.015f,Quaternion.LookRotation(f,t.SurfaceNormal(s,0)));
                    Chase(cam,p,f);
                    Shoot(cam,$"Builds/Views/{id}-at{s}.png");
                }
            if(n==10)
            {
                cam.transform.position=new V(-47,22,28);
                cam.transform.LookAt(new V(-68,6,34));
                cam.fieldOfView=61;
                Shoot(cam,$"Builds/Views/{id}-steps.png");
                cam.transform.position=new V(-30,10,28);
                cam.transform.LookAt(new V(-10,9,-5));
                cam.fieldOfView=45;
                Shoot(cam,$"Builds/Views/{id}-clearing.png");
            }
            float highlight=n==11?482:n==10?314:n==9?351:n==8?27:n==7?202:n==6?360:n==4?249:n==5?106:n==1?t.Length*.5f-17:t.Length*.728f;
            V pos=t.Sample(highlight), dir=t.Forward(highlight);
            float side=n!=2?0:-3.4f;
            pos+=V.Cross(V.up,dir).normalized*side;
            pos.y=t.SurfaceHeight(highlight,side)+.015f;
            mount.SetPositionAndRotation(pos,Quaternion.LookRotation(dir,t.SurfaceNormal(highlight,side)));
            Chase(cam,pos,dir);
            Shoot(cam,$"Builds/Views/{id}-highlight.png");
            cam.transform.position=pos-dir*2.4f+V.Cross(V.up,dir).normalized*2.2f+V.up*1.4f;
            cam.transform.LookAt(pos+V.up*.77f);
            cam.fieldOfView=42;
            Shoot(cam,$"Builds/Views/{id}-kart.png");
            if(n>=4)
            {
                float bend=n==11?152:n==10?257:n==9?178:n==8?395:n==7?266:n==6?251:n==4?63:146;
                V car=t.Sample(bend), f=t.Forward(bend);
                mount.SetPositionAndRotation(car+V.up*.015f,Quaternion.LookRotation(f,t.SurfaceNormal(bend,0)));
                Chase(cam,car,f);
                Shoot(cam,$"Builds/Views/{id}-bend.png");
                cam.transform.position=n==4?new V(-18,13,3):new V(-72,3.4f,12);
                cam.transform.LookAt(n==4?new V(-58,0,3):new V(-90,2.53f,8));
                if(n==6) { cam.transform.position=new V(78,10,-1); cam.transform.LookAt(new V(57,2.5f,22)); }
                if(n==7) { cam.transform.position=new V(24,4.6f,15.6f); cam.transform.LookAt(new V(24,2.6f,28)); }
                if(n==8) { cam.transform.position=new V(-4,9,-58); cam.transform.LookAt(new V(-2,2,-29)); }
                if(n==9) { cam.transform.position=new V(-37,6,19); cam.transform.LookAt(new V(-33,5,-10)); }
                if(n==10) { cam.transform.position=new V(39,4.8f,9); cam.transform.LookAt(new V(17,1,-2)); }
                if(n==11) { cam.transform.position=t.Sample(471)+V.up*7; cam.transform.LookAt(t.Sample(490)+V.up*3); }
                cam.fieldOfView=n>=7?56:44;
                Shoot(cam,$"Builds/Views/{id}-detail.png");
            }
            Object.DestroyImmediate(mount.gameObject);
            if(n==5)
                foreach(string mesh in new[]{"Vault","Slate"}) t.transform.Find(mesh).gameObject.SetActive(false);
            bool mist=RenderSettings.fog;
            if(n==10)
            {
                RenderSettings.fog=false;
                foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
                    if(r.name.StartsWith("Canopy ")) r.enabled=false;
            }
            cam.orthographic=true;
            cam.orthographicSize=n==10?80:n==9?90:n==8?70:n==7?74:n==6?75:n==5?72:n==4?90:110;
            cam.transform.position=new V(0,265,-124);
            cam.transform.LookAt(V.zero);
            Shoot(cam,$"Builds/Views/{id}-map.png");
            if(n==5)
                foreach(string mesh in new[]{"Vault","Slate"}) t.transform.Find(mesh).gameObject.SetActive(true);
            if(n==10)
            {
                RenderSettings.fog=mist;
                foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
                    if(r.name.StartsWith("Canopy ")) r.enabled=true;
            }
            cam.orthographic=false;
            cam.fieldOfView=49;
            cam.transform.position=n==5?new V(-80,4.2f,11):n==4?new V(68,14,-43):n==1?new V(-54,7,-14):new V(-48,8,32);
            cam.transform.LookAt(n==5?new V(-52,4,3):n==4?new V(86,10,-14):n==1?new V(-64,3,8):new V(-4,5,18));
            if(n==6) { cam.transform.position=new V(-82,6,10); cam.transform.LookAt(new V(-68,1.62f,17)); }
            if(n==7) { cam.transform.position=new V(-37,4.2f,-34); cam.transform.LookAt(new V(-48,2.99f,-15)); }
            if(n==8) { cam.transform.position=t.Sample(367)+V.up*4; cam.transform.LookAt(t.Sample(390)+V.up*5); }
            if(n==9) { cam.transform.position=new V(24,7,-30); cam.transform.LookAt(new V(1,11,-1)); }
            if(n==10) { cam.transform.position=new V(-23,5,17); cam.transform.LookAt(new V(-13,5.27f,-5)); }
            if(n==11)
            {
                cam.transform.position=t.Sample(482)+V.up*5.6f;
                cam.transform.LookAt(t.Sample(503)+V.up*4.7f-V.Cross(V.up,t.Forward(503)).normalized*5.6f);
                cam.fieldOfView=57;
            }
            Shoot(cam,$"Builds/Views/{id}-feature.png");
            if(cards) CourseGallery.Write(race);
        }
    }

    public static void VerifyOutings()
    {
        Integrate(Outings);
        MeadowAudit.Run();
    }

    public static void PreviewLatest(){ Build(Forest); RenderViews(false,Forest); }

    public static void Preview(){ Build(); Capture(); }

    public static void VerifyAndBuild()
    {
        Integrate();
        MeadowAudit.Run();
        GameBuild.Build();
    }

    public static void Integrate() => Integrate(All);
    public static void IntegrateLatest() => Integrate(Forest);
    public static void VerifyForest(){ IntegrateLatest(); MeadowAudit.Run(); }
    public static void VerifyTwilight(){ Integrate(Twilight); MeadowAudit.Run(); }

    static void Integrate(int[] courses)
    {
        Build(courses); RenderViews(true,courses);
        AssetDatabase.Refresh();
        MenuAuthor.Build();
        EditorBuildSettings.scenes=KartCoreSetup.ScenePaths
            .Select(p=>new EditorBuildSettingsScene(p,true)).ToArray();
        AssetDatabase.SaveAssets();
    }

    internal static void Shoot(Camera cam, string path, int width=1280, int height=720)
    {
        var target = new RenderTexture(width,height,24){antiAliasing=4};
        var previous = RenderTexture.active;
        cam.targetTexture=target;
        cam.Render(); cam.Render();
        RenderTexture.active=target;
        var tex = new Texture2D(width,height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,width,height),0,0);
        tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());
        cam.targetTexture=null;
        RenderTexture.active=previous;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(target);
    }
    internal static void Chase(Camera cam, Vector3 p, Vector3 dir)
    {
        dir.y=0; dir.Normalize();
        cam.transform.position=p-dir*4.8f+Vector3.up*2.45f;
        cam.transform.LookAt(p+dir*3.7f+Vector3.up*.92f);
        cam.fieldOfView=64;
    }
}
