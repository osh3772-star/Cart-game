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
        foreach(string id in new[]{"course01","course02","course04","course05","course06","course07","course08","course09","course10","course11"})
        {
            var entry=CourseCatalog.Find(id);
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var t=race.course;
            Require(t.CourseId==id && Abs(t.Length-entry.lengthMetres)<.01f && entry.scene==t.gameObject.scene.name,"Route "+id);
            Require(t.transform.Find("Grid").childCount==4 && t.transform.Find("Checkpoints").childCount==12,"Grid / gates");
            Require(race.items.course==t && race.items.pods.Count==(id=="course06" || id=="course10" || id=="course11"?16:12) && race.items.pods.All(p=>p.visual),"Pickups");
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
                   r.name=="Lantern bloom" || r.name=="Circuit markings" || r.name=="Drop markings" || r.transform.IsChildOf(race.items.transform)) continue;
                var proxy=new GameObject("Probe "+r.name){layer=probeLayer};
                proxy.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            }
            Physics.SyncTransforms();
            int hits=0,blocks=0,cameras=0;
            float worst=0;
            // The underside of the bridge is the first surface hit by a two-sided upward probe.
            float ceiling=float.PositiveInfinity;
            bool underpass=id!="course02" && id!="course09" && id!="course10" && id!="course11";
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
                    float extent=t.HalfWidth(s)-1;
                    foreach(float x in new[]{-extent,-extent*.7f,0f,extent*.7f,extent})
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
                        var bounds=new V(.76f,.86f,1.09f);
                        if(Physics.CheckBox(p+V.up*.92f,bounds,rot,1<<probeLayer))
                        {
                            if(blocks<10)
                                foreach(var prop in Physics.OverlapBox(p+V.up*.92f,bounds,rot,1<<probeLayer))
                                    Debug.LogWarning($"Obstruction {id} at {s:F2} lateral {x:F2} {p} in {prop.name}");
                            blocks++;
                        }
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
                    Require(t.transform.Find("Oak and rope swing") && t.transform.Find("Orchard flowers") &&
                        !t.transform.Find("Rolled hay") && !t.transform.Find("Split rail pasture") &&
                        !t.transform.Find("Red barns"),"Meadow props");
                }
            }
            if(id=="course11")
                Require(t.Sample(164).y < -5 && t.Sample(432).y>8 && t.Sample(0).y>2,"Island channel and headland");
            if(id=="course02")
                Require(Abs(t.Sample(185).y-TravelProfile.For(2).Bed)<.01f,"Moonlit lake");
            if(id=="course04")
                Require(Abs(t.Sample(0).y-3.6f)<.01f && Abs(t.Sample(116).y-TravelProfile.For(4).Bed)<.01f &&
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
            int crossed=0,landings=0;
            float air=0;
            if(id=="course10")
            {
                Require(t.HasLedges && t.transform.Find("Open trunk lodge") && t.transform.Find("Lily hollow"),"Woodland props");
                Require(Abs(t.HalfWidth(102)-4.2f)<.01f && Abs(t.HalfWidth(370)-4.71f)<.01f &&
                    Abs(t.Sample(129).y-4)<.01f && Abs(t.Sample(223).y-8)<.01f &&
                    Abs(t.Sample(258).y-12)<.01f && Abs(t.Sample(339).y-3)<.01f &&
                    Abs(t.Sample(417).y)<.01f,"Forest profile");
                int lips=0;
                for(int i=1;i<t.Count;i++)
                {
                    float change=t.Point(i-1).y-t.Point(i).y;
                    if(change<1) continue;
                    Require(Abs(change-3)<.001f,"Step size");
                    float lip=t.Length*i/t.Count;
                    float origin=lip+.81f;
                    V dir=t.Forward(origin);
                    kart.Adopt(t.Sample(origin)+V.up*.015f,Atan2(dir.x,dir.z)*Rad2Deg,-4,origin,0,true,1);
                    for(int j=0;j<90;j++) kart.Drive(-1,0,1/60f);
                    Require(kart.Distance>=lip-.001f && kart.Distance<lip+.12f && !kart.Airborne,"Reverse climb");
                    kart.UpdateCamera(1);
                    V focus=kart.transform.position+V.up*.92f;
                    V view=kart.chaseCamera.transform.position-focus;
                    Require(!road.Raycast(new Ray(focus,view),out _,view.magnitude),"Camera behind lip");
                    lips++;
                }
                Require(lips==3,"Ledge count");
                foreach(float s in new[]{100f,369f})
                {
                    foreach(int side in new[]{-1,1})
                    {
                        V dir=t.Forward(s);
                        kart.Adopt(t.Sample(s)+V.up*.015f,Atan2(dir.x,dir.z)*Rad2Deg+side*90,15,s,0,true,1);
                        for(int j=0;j<36;j++) kart.Drive(1,0,1f/60);
                        Require(Abs(kart.Lateral*side-(t.HalfWidth(kart.Distance)-.85f))<.04f,"Pinch point");
                    }
                }
                kart.ResetRun();
            }
            for(int step=0;step<4800 && kart.CompletedLaps==0;step++)
            {
                float u=kart.Distance/t.Length;
                float lane=id=="course02" && u>.67f && u<.806f?-3.6f:0;
                float aim=kart.Distance+6;
                V delta=t.Sample(aim)+V.Cross(V.up,t.Forward(aim)).normalized*lane-kart.transform.position;
                V forward=V.ProjectOnPlane(kart.transform.forward,V.up);
                float steer=Clamp(V.SignedAngle(forward,V.ProjectOnPlane(delta,V.up),V.up)/26,-1,1);
                kart.Drive(kart.Speed<14?1:0,steer,1f/60);
                if(kart.Airborne) air+=1f/60;
                else if(air>0)
                {
                    Debug.Log($"AUDIT {id} landing={kart.Distance:F2} flight={air:F3}s");
                    Require(air>.52f && air<.62f,"Flight time");
                    landings++;
                    air=0;
                }
                kart.UpdateCamera(1f);
                var eye=kart.chaseCamera.transform.position;
                var lift=eye.y-kart.transform.position.y;
                if(lift>=2.6f)
                {
                    // The camera trails the kart by 4.8 m. At the island's steep entry
                    // its floor rises above the kart. Only permit clearance over that slope.
                    bool onSlope=race.cameraFloor.Any(f=>f && f.Raycast(new Ray(eye+V.up,V.down),out var h,2.12f)
                        && Abs(h.point.y+1.1f-eye.y)<.02f && h.normal.y>.83f && h.normal.y<.97f);
                    Require(id=="course11" && onSlope && lift<3.2f,"Unexpected camera elevation "+id);
                }
                maxLift=Max(maxLift,lift);
                maxOffset=Max(maxOffset,Abs(kart.Lateral));
                crossed=Max(crossed,kart.NextCheckpoint-1);
            }
            Debug.Log($"AUDIT {id} lap={kart.LastLap:F2} gates={crossed} padHits={kart.BoostCount} maxLateral={maxOffset:F2} cameraLift={maxLift:F2}");
            if(id=="course10")
            {
                Require(landings==3,"Three landings");
                Debug.Log("AUDIT course10 ledges=3 reverseBlocked=3 minimumWidth=8.4 relief=12");
            }
            Require(kart.CompletedLaps==1 && crossed==11 && maxOffset<5.3f,"Drive "+id);
            Require(kart.BoostCount==(id=="course02"?2:0),"Boost pads "+id);
            Require(hits==5*t.Count && worst<.035f && blocks==0 && cameras==0 && buried==0,"Clearance "+id);
        }
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
    }
}
