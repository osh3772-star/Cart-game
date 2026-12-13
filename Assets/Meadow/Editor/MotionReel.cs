using System;
using System.IO;
using KartUnity.Courses;
using KartUnity.Online;
using KartUnity.Game;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;
using Species=KartUnity.Courses.TourMotion.Species;

// Inspect articulation, foot contact and silhouette in the imported race scene.
// -executeMethod MotionReel.Run writes contact frames. Add -motion-film for 30 Hz.
public static class MotionReel
{
    public static void Run()
    {
        bool movie=Array.IndexOf(Environment.GetCommandLineArgs(),"-motion-film")>=0;
        var args=Environment.GetCommandLineArgs();
        int opt=Array.IndexOf(args,"-motion-folder");
        string directory=opt>=0 && opt+1<args.Length?"Builds/"+args[opt+1]:movie?"Builds/Matinee":"Builds/Contact";
        Directory.CreateDirectory(directory);
        int width=movie?1536:800,height=width*9/16;
        var before=RenderTexture.active;
        var target=new RenderTexture(width,height,24){antiAliasing=4,hideFlags=HideFlags.HideAndDontSave};
        var canvas=new Texture2D(width,height,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
        try
        {
            foreach(var entry in CourseCatalog.Courses)
            {
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(entry.id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var track=race.course;
                var stage=TourStage.Mount(track);
                var motion=stage.performance;
                var cam=race.chaseCamera;
                TourLens.Attach(cam,stage);
                var lens=cam.GetComponent<TourLens>();
                cam.targetTexture=target;
                cam.nearClipPlane=.09f;
                cam.fieldOfView=34;
                V At(float s,float x,float y)=>track.Sample(s)+V.Cross(V.up,track.Forward(s)).normalized*x+V.up*y;
                void Shoot(string key,float start,Action<float> view,float water=0)
                {
                    lens.immersion=water;
                    int step=movie?1:30;
                    for(int f=0;f<105;f+=step)
                    {
                        float time=start+f/30f;
                        race.items.now=time;
                        stage.Pose(time);
                        Shader.SetGlobalFloat("_TourFrame",time);
                        view(f/104f);
                        cam.Render();
                        RenderTexture.active=target;
                        canvas.ReadPixels(new Rect(0,0,width,height),0,0,false);
                        RenderTexture.active=before;
                        File.WriteAllBytes($"{directory}/{entry.id}-{key}-{f:000}.jpg",canvas.EncodeToJPG(96));
                    }
                }
                // Use the same geometry, road plane and race timers as the
                // pursuit camera, including a real timed respawn in the forest.
                void Parcel(string key, int index, bool showReturn=false, float water=0)
                {
                    var pods=race.items;
                    var pod=pods.pods[index];
                    V at=pods.PodPosition(pod);
                    V forward=V.ProjectOnPlane(track.Forward(pod.station),V.up).normalized;
                    V right=V.Cross(V.up,forward);
                    float start=1.2f;
                    if(showReturn)
                    {
                        pods.Collect(pod.station,pod.lateral,1);
                        start=1+pods.respawnSeconds-.82f;
                    }
                    Shoot(key,start,u=>
                    {
                        float offset=showReturn?1.37f:0;
                        float distance=showReturn?6.15f:4.8f-1.1f*u;
                        var focus=at+right*offset+V.up*.065f;
                        cam.transform.position=focus-forward*distance+right*(1.75f-2.58f*u)+V.up*(.99f-.54f*u);
                        cam.transform.LookAt(focus);
                    },water);
                    if(showReturn) pods.ClearHazards();
                }
                if(stage.number==1) Parcel("pouch",1);
                if(stage.number==3) Parcel("return",1,true);
                if(stage.number==5) Parcel("supply",6);
                if(stage.number==11) Parcel("reef",5,water:1);
                if(stage.number==4)
                {
                    var bridge=motion.express.train.parent;
                    Shoot("viaduct",TourMotion.Railway.Crossing-1.74f,u=>
                    {
                        cam.transform.position=At(348+u*10,-4+u*2.3f,5.7f+2*u);
                        cam.transform.LookAt(bridge.position+V.up*1.45f+bridge.right*(u-.5f)*14);
                    });
                }
                if(stage.number==5)
                {
                    var truck=motion.lines[2].carts[1];
                    Shoot("ore",22,u=>
                    {
                        cam.transform.position=At(351+u*8,-1.2f,2.69f);
                        cam.transform.LookAt(truck.position+V.up*1.63f);
                    });
                }
                if(stage.number==7)
                {
                    var wheel=motion.gondolas[0].parent;
                    Shoot("wheel",7,u=>
                    {
                        cam.transform.position=wheel.position+new V(-24+u*13,-7+u*6,-64);
                        cam.transform.LookAt(wheel.position);
                    });
                }
                if(stage.number==11)
                {
                    var clam=motion.shells[1].fan.parent;
                    Shoot("pearl",10.18f,u=>
                    {
                        cam.transform.position=At(157+u*2,.75f,2.17f);
                        cam.transform.LookAt(clam.position+V.up*.75f);
                    },1);
                }
                foreach(var actor in motion.actors)
                {
                    var root=actor.body.parent;
                    float start=actor.station/17f;
                    float lift=actor.kind switch
                    {
                        Species.DrumCat=>1.08f,Species.SandCrab=>.65f,Species.Mallard=>.33f,
                        Species.Chipmunk or Species.Lamb or Species.Owl=>.996f,_=>0
                    };
                    float distance=actor.kind switch
                    {
                        Species.Swift=>13,Species.Bat=>11,Species.Mallard=>8,
                        Species.Porpoise=>11,Species.SkyWhale=>8.1f,_=>6.1f
                    };
                    if(actor.kind==Species.Porpoise)
                        start=(6.7f-actor.phase)/actor.tempo-.62f;
                    Shoot(actor.kind+actor.station.ToString("0"),start,u=>
                    {
                        V direction=new V(actor.side*.32f+(u-.5f)*.39f,.171f,1);
                        if(actor.kind==Species.Porpoise) direction=new V(actor.side*.89f,.28f,.22f);
                        if(actor.kind==Species.Bat || actor.kind==Species.Swift) direction=new V(.1f,-.226f,1);
                        if(actor.kind==Species.Mallard) direction=new V(actor.side*.7f,.281f,.81f);
                        if(actor.kind==Species.SkyWhale) direction=new V(-.48f+.37f*u,.16f,1);
                        cam.transform.position=root.TransformPoint(V.up*lift+direction.normalized*distance);
                        cam.transform.LookAt(V.Lerp(root.position,actor.body.position,.74f)+V.up*(lift*root.localScale.y));
                    });
                }
                Debug.Log("MOTION CAMERA "+entry.id);
            }
        }
        finally
        {
            RenderTexture.active=before;
            Shader.SetGlobalFloat("_TourFrame",0);
            Object.DestroyImmediate(canvas);
            target.Release(); Object.DestroyImmediate(target);
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }
}
