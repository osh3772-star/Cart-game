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

    [MenuItem("Kart/Meadow/Verify imported circuits")]
    public static void Run()
    {
        Require(GraphicsSettings.currentRenderPipeline==null,"Built-in pipeline expected");
        Require(KartCoreSetup.ScenePaths.SequenceEqual(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path)),"Build list");
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        var menu=Object.FindFirstObjectByType<MainMenu>();
        Require(menu.coursePreviews.Length==CourseCatalog.Courses.Length && menu.coursePreviews.All(t=>t),"Course cards");
        foreach(string id in new[]{"course01","course02","course04","course05","course06","course07","course08","course09"})
        {
            var entry=CourseCatalog.Find(id);
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            Require(t.CourseId==id && Abs(t.Length-entry.lengthMetres)<.01f && entry.scene==t.gameObject.scene.name,"Route "+id);
            Require(t.transform.Find("Grid").childCount==4 && t.transform.Find("Checkpoints").childCount==12,"Grid / gates");
            Require(race.items.course==t && race.items.pods.Count==(id=="course06"?16:12) && race.items.pods.All(p=>p.visual),"Pickups");
            Require(RenderSettings.skybox && RenderSettings.skybox.shader.name==
                (id=="course08" || id=="course09"?"KartUnity/Twilight":"KartUnity/Course03 Sky") &&
                RenderSettings.skybox.shader.isSupported && !ShaderUtil.ShaderHasError(RenderSettings.skybox.shader),"Sky");
            var renderers=t.GetComponentsInChildren<MeshRenderer>();
            Require(renderers.All(r=>r.sharedMaterial && r.sharedMaterial.name!="Default-Material" &&
                r.sharedMaterial.shader.isSupported && !ShaderUtil.ShaderHasError(r.sharedMaterial.shader)),"Material");
            int tris=t.GetComponentsInChildren<MeshFilter>().Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3);
            var terrain=t.transform.Find("Ground").GetComponent<MeshCollider>();
            int buried=0;
            var road=t.transform.Find("Road").GetComponent<MeshCollider>();
            // Temporary collision probes in the open editor scene only. Never serialize them.
            const int probeLayer=30;
            foreach(var r in renderers)
            {
                if(r.name=="Road" || r.name=="Verge" || r.name=="Ground" ||
                   r.name=="Lantern bloom" || r.name=="Circuit markings" || r.transform.IsChildOf(race.items.transform)) continue;
                var proxy=new GameObject("Probe "+r.name){layer=probeLayer};
                proxy.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            }
            Physics.SyncTransforms();
            int hits=0,blocks=0,cameras=0;
            float worst=0;
            // The underside of the bridge is the first surface hit by a two-sided upward probe.
            float ceiling=float.PositiveInfinity;
            bool underpass=id!="course02" && id!="course09";
            float crossing=id=="course05"?172:id=="course04"?272:id=="course06"?389f:
                id=="course07"?223.9f:id=="course08"?43.1f:t.Length*.5f;
            float south=float.PositiveInfinity;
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
                        if(terrain.Raycast(new Ray(p+V.up,V.down),out var lawn,1) && lawn.point.y>p.y) buried++;
                        var rot=Quaternion.LookRotation(f,t.SurfaceNormal(s,x));
                        if(Physics.CheckBox(p+V.up*.92f,new V(.76f,.86f,1.09f),rot,1<<probeLayer)) blocks++;
                        V front=V.ProjectOnPlane(f,V.up).normalized;
                        V focus=p+V.up*.92f;
                        if(Physics.CheckCapsule(focus,p+V.up*2.45f-front*4.8f,.13f,1<<probeLayer) ||
                           Physics.CheckCapsule(focus,p+V.up*2+front*3.6f,.13f,1<<probeLayer)) cameras++;
                        if(underpass && Abs(s-crossing)<14 &&
                           Physics.Raycast(p+V.up*.24f,V.up,out var roof,5.5f,1<<probeLayer))
                            ceiling=Min(ceiling,roof.point.y-p.y);
                        if(id=="course07" && Abs(s-290.7f)<14 &&
                           Physics.Raycast(p+V.up*.24f,V.up,out var lower,5.5f,1<<probeLayer))
                            south=Min(south,lower.point.y-p.y);
                    }
                }
            }
            finally { Physics.queriesHitBackfaces=previous; }
            string gap=float.IsInfinity(ceiling)?"n/a":ceiling.ToString("F3");
            Debug.Log($"AUDIT {id} tris={tris} road={hits}/{5*t.Count} maxError={worst:F4} buried={buried} blocks={blocks} cameraObstacles={cameras} headroom={gap}");
            if(underpass) Require(ceiling>3 && ceiling<(id=="course05"?5:3.6f),"Bridge headroom "+id);
            if(id=="course06")
            {
                Require(Abs(t.Sample(148.95f).y-1)<.01f && Abs(t.Sample(389f).y+2.6f)<.01f,"Picnic crossing");
                Require(t.transform.Find("Pond picnic") && t.transform.Find("Fourteen spring blooms"),"Picnic props");
            }
            if(id=="course07")
            {
                Debug.Log($"AUDIT {id} southHeadroom={south:F3} bank={t.Bank(44):F3}");
                Require(south>3 && south<3.6f && t.Bank(44)<-.09f && Abs(t.Sample(97.8f).y-3.6f)<.01f &&
                    Abs(t.Sample(402.7f).y-3.6f)<.01f,"Stadium bridges / banking");
                Require(t.transform.Find("Evening market") && t.transform.Find("Covered stands") &&
                    t.transform.Find("Lantern bloom"),"Festival props");
            }
            if(id=="course08" || id=="course09")
            {
                bool sky=id=="course08";
                var samples=Enumerable.Range(0,t.Count).Select(j=>t.Point(j).y).ToArray();
                float relief=samples.Max()-samples.Min();
                float drop=Enumerable.Range(0,t.Count).Max(j=>(samples[j]-samples[(j+1)%t.Count])*t.Count/t.Length);
                Debug.Log($"AUDIT {id} relief={relief:F3} maxDescent={drop:P1}");
                Require(Abs(relief-(sky?15:7))<.01f && Abs(t.Sample(0).y)<.01f,"Twilight heights");
                if(sky)
                {
                    Require(Abs(t.Sample(159.7f).y-3.6f)<.01f && Abs(t.Sample(43.1f).y)<.01f &&
                        Abs(t.Sample(355).y-10)<.1f && Abs(t.Sample(390).y-15)<.01f &&
                        Enumerable.Range(0,t.Count).All(j=>t.Fenced(t.Length*j/t.Count)),"Ribbon");
                    Require(t.transform.Find("Cloud shoulders") && t.transform.Find("Sugar constellations") &&
                        t.transform.Find("Lantern bloom"),"Sky props");
                }
                else
                {
                    Require(Abs(t.Sample(166).y-2)<.01f && Abs(t.Sample(258).y-7)<.01f &&
                        Abs(t.Sample(354).y-7)<.01f && Abs(t.Sample(424).y)<.01f,"Hill profile");
                    Require(t.transform.Find("Oak and rope swing") && t.transform.Find("Split rail pasture") &&
                        t.transform.Find("Rolled hay"),"Ranch props");
                }
            }
            if(id=="course04")
                Require(Abs(t.Sample(0).y-3.6f)<.01f && Abs(t.Sample(135).y)<.01f &&
                    Abs(t.Sample(440).y-5.2f)<.01f,"Valley relief");
            if(id=="course05")
            {
                Require(Abs(t.Sample(0).y)<.01f && Abs(t.Sample(86).y+2)<.01f &&
                    Abs(t.Sample(130).y+3.5f)<.01f && Abs(t.Sample(172).y+5)<.01f &&
                    Abs(t.Sample(394).y)<.01f,"Cave terraces");
                Require(!RenderSettings.fog && road.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1) &&
                    road.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord2),
                    "Cavern lighting");
            }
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
            Require(kart.BoostCount==(id=="course02"?2:0),"Boost pads "+id);
            Require(hits==5*t.Count && worst<.035f && blocks==0 && cameras==0 && buried==0,"Clearance "+id);
        }
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
    }
}
