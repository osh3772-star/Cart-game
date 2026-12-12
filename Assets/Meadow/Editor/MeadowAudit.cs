using System.Linq;
using KartUnity.Game;
using KartUnity.Online;
using KartUnity.Courses;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

public static class MeadowAudit
{
    static void Require(bool ok,string message)
    {
        if(!ok) throw new System.InvalidOperationException(message);
    }

    [MenuItem("Kart/Meadow/Verify both circuits")]
    public static void Run()
    {
        Require(GraphicsSettings.currentRenderPipeline==null,"Built-in pipeline expected");
        Require(KartCoreSetup.ScenePaths.SequenceEqual(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path)),"Build list");
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        var menu=Object.FindFirstObjectByType<MainMenu>();
        Require(menu.coursePreviews.Length==CourseCatalog.Courses.Length && menu.coursePreviews.All(t=>t),"Course cards");
        foreach(string id in new[]{"course01","course02"})
        {
            var entry=CourseCatalog.Find(id);
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            Require(t.CourseId==id && Abs(t.Length-entry.lengthMetres)<.01f && entry.scene==t.gameObject.scene.name,"Route "+id);
            Require(t.transform.Find("Grid").childCount==4 && t.transform.Find("Checkpoints").childCount==12,"Grid / gates");
            Require(race.items.course==t && race.items.pods.Count==12 && race.items.pods.All(p=>p.visual),"Pickups");
            Require(RenderSettings.skybox && RenderSettings.skybox.shader.name=="KartUnity/Course03 Sky","Sky");
            var renderers=t.GetComponentsInChildren<MeshRenderer>();
            Require(renderers.All(r=>r.sharedMaterial && r.sharedMaterial.name!="Default-Material" &&
                r.sharedMaterial.shader.isSupported && !ShaderUtil.ShaderHasError(r.sharedMaterial.shader)),"Material");
            int tris=t.GetComponentsInChildren<MeshFilter>().Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3);
            var road=t.transform.Find("Road").GetComponent<MeshCollider>();
            // Temporary collision probes in the open editor scene only. Never serialize them.
            const int probeLayer=30;
            foreach(var r in renderers)
            {
                if(r.name=="Road" || r.name=="Verge" || r.name=="Ground" ||
                   r.name=="Circuit markings" || r.transform.IsChildOf(race.items.transform)) continue;
                var proxy=new GameObject("Probe"){layer=probeLayer};
                proxy.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            }
            Physics.SyncTransforms();
            int hits=0,blocks=0,cameras=0;
            float worst=0;
            // The underside of the bridge is the first surface hit by a two-sided upward probe.
            float ceiling=float.PositiveInfinity;
            bool previous=Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces=true;
            try
            {
                for(int i=0;i<t.Count;i++)
                {
                    float s=(i+.5f)*t.Length/t.Count;
                    V f=t.Forward(s), right=V.Cross(V.up,f).normalized;
                    foreach(float x in new[]{-5f,-3.5f,0f,3.5f,5f})
                    {
                        V p=t.Sample(s)+right*x;
                        p.y=t.SurfaceHeight(s,x);
                        if(road.Raycast(new Ray(p+V.up*.75f,V.down),out var hit,1.5f))
                        {
                            hits++;
                            worst=Max(worst,Abs(hit.point.y-p.y));
                        }
                        var rot=Quaternion.LookRotation(f,t.SurfaceNormal(s,x));
                        if(Physics.CheckBox(p+V.up*.92f,new V(.76f,.86f,1.09f),rot,1<<probeLayer)) blocks++;
                        if(Physics.CheckSphere(p+V.up*2.47f,.13f,1<<probeLayer)) cameras++;
                        if(id=="course01" && s>.4f*t.Length && s<.6f*t.Length &&
                           Physics.Raycast(p+V.up*.24f,V.up,out var roof,4,1<<probeLayer))
                            ceiling=Min(ceiling,roof.point.y-p.y);
                    }
                }
            }
            finally { Physics.queriesHitBackfaces=previous; }
            string gap=float.IsInfinity(ceiling)?"n/a":ceiling.ToString("F3");
            Debug.Log($"AUDIT {id} tris={tris} road={hits}/{5*t.Count} maxError={worst:F4} blocks={blocks} cameraObstacles={cameras} headroom={gap}");
            if(id=="course01") Require(ceiling>3 && ceiling<3.6f,"Bridge headroom");
            var kart=new GameObject("Driving probe").AddComponent<Course03Drive>();
            kart.course=t; kart.chaseCamera=race.chaseCamera; kart.cameraFloor=race.cameraFloor;
            kart.wheels=kart.frontSteering=new Transform[0];
            kart.spawn=t.transform.Find("Grid/P1");
            kart.ResetRun();
            float maxOffset=0,maxLift=0;
            int crossed=0;
            for(int step=0;step<4800 && kart.CompletedLaps==0;step++)
            {
                float u=kart.Distance/t.Length;
                float lane=id=="course02" && u>.67f && u<.806f?-3.6f:0;
                float aim=kart.Distance+6;
                V delta=t.Sample(aim)+V.Cross(V.up,t.Forward(aim)).normalized*lane-kart.transform.position;
                V forward=V.ProjectOnPlane(kart.transform.forward,V.up);
                float steer=Clamp(V.SignedAngle(forward,V.ProjectOnPlane(delta,V.up),V.up)/26,-1,1);
                kart.Drive(kart.Speed<14?1:0,steer,1f/60);
                kart.UpdateCamera(1f);
                maxLift=Max(maxLift,kart.chaseCamera.transform.position.y-kart.transform.position.y);
                maxOffset=Max(maxOffset,Abs(kart.Lateral));
                crossed=Max(crossed,kart.NextCheckpoint-1);
            }
            Debug.Log($"AUDIT {id} lap={kart.LastLap:F2} gates={crossed} padHits={kart.BoostCount} maxLateral={maxOffset:F2} cameraLift={maxLift:F2}");
            Require(kart.CompletedLaps==1 && crossed==11 && maxOffset<5.3f && maxLift<2.6f,"Drive "+id);
            Require(kart.BoostCount==(id=="course01"?0:2),"Boost pads "+id);
            Require(hits==5*t.Count && worst<.035f && blocks==0 && cameras==0,"Clearance "+id);
        }
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
    }
}
