using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using KartUnity.Online;
using KartUnity.Courses;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

public static class TourAudit
{
    public static void Run()
    {
        MeadowAudit.Run();
        bool backfaces=Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces=true;
        try
        {
            int errors=0;
            for(int n=1;n<=KartUnity.Game.CourseCatalog.Courses.Length;n++) errors+=Inspect(n);
            if(errors!=0) throw new System.Exception("Tour failed "+errors+" checks");
            Debug.Log("TOUR VERIFIED");
        }
        finally
        {
            Physics.queriesHitBackfaces=backfaces;
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }

    static int Inspect(int n)
    {
        string id="course"+n.ToString("00");
        EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
        var race=Object.FindFirstObjectByType<OnlineRace>();
        var t=race.course;
        var stage=TourStage.Mount(t);
        int errors=0;
        if(!stage || stage.number!=n || !Resources.Load<Texture2D>("Symbols/"+id) || !Resources.Load<Texture2D>("Scenery/"+id) ||
           !stage.grade || ShaderUtil.ShaderHasError(stage.grade) || !stage.horizon.mainTexture || ShaderUtil.ShaderHasError(stage.horizon.shader))
            throw new System.Exception("Art missing "+id);
        StoryReview.Check(stage);
        var properties=new MaterialPropertyBlock();
        foreach(var renderer in t.GetComponentsInChildren<MeshRenderer>())
        {
            if(renderer.name.StartsWith("Clouds and folds") || renderer.name.StartsWith("DistantHills") ||
               renderer.name.StartsWith("Faint ridges"))
                throw new System.Exception("Duplicate skyline "+id+" "+renderer.name);
            var mat=renderer.sharedMaterial;
            if(!mat) continue;
            renderer.GetPropertyBlock(properties);
            if(n==5 && mat.HasProperty("_BounceField") &&
               (!t.cavernBounce || properties.GetTexture("_BounceField")!=t.cavernBounce ||
                (Vector3)properties.GetVector("_FieldExtent")!=t.cavernExtent))
                throw new System.Exception("Cavern lighting lost on "+renderer.name);
            if(mat.HasProperty("_Course") && Abs(properties.GetFloat("_Course")-n)>.001f)
                throw new System.Exception("Stage palette "+id+" "+renderer.name);
            if(renderer.name.StartsWith("Pickup "))
            {
                bool hoop=false;
                foreach(var target in CourseChallenges.For(n))
                    if(target.Air && renderer.name.StartsWith("Pickup "+target.kind+" ")) hoop=true;
                if(properties.GetFloat("_Pickup")!=(hoop?2:1))
                    throw new System.Exception("Pickup fade "+id+" "+renderer.name+" "+mat.name);
            }
        }
        foreach(var r in stage.GetComponentsInChildren<MeshRenderer>())
            if(!r.sharedMaterial || ShaderUtil.ShaderHasError(r.sharedMaterial.shader))
                throw new System.Exception("Shader on "+r.name);
        var road=t.transform.Find("Road").GetComponent<MeshCollider>();
        // Parent the probes to the rendered meshes, including every rotating sail and gondola.
        // Ground paint, sparks and the two intentional hazards are checked separately from scenery.
        foreach(var mf in t.GetComponentsInChildren<MeshFilter>())
        {
            // Water and takeoff paint are the travel surfaces. Passable rewards have
            // their own reach checks and must remain visible for the other racers.
            if((mf.name=="Waterline" || mf.name=="Glide ramp") && mf.transform.parent.GetComponent<SkyTideCourse>()) continue;
            // DropBanks bakes the chevrons as non-colliding road paint (same as MeadowAudit).
            // Keep probing the physical Drop warnings and Safety rails.
            if(mf.name=="Drop markings") continue;
            if(mf.name=="Shortcut deck" || mf.name=="Trail inlay") continue;
            if(mf.name=="Wing marks" || mf.name=="Leaf paint" || mf.name=="Challenge paint" || mf.name.StartsWith("Pickup ")) continue;
            if(mf.name=="Road" || mf.name=="Verge" || mf.name=="Ground" || mf.name=="Circuit markings" ||
               mf.name=="Lantern bloom" || mf.name=="BoostPads" || mf.name=="RoadPaint" || mf.name=="Striping" ||
               mf.name=="Course cues" || mf.name=="Ramp inlay" || mf.name=="Jump ramp" || mf.name=="Quartz" || mf.name=="Lanterns" ||
               mf.name=="Weather particles" || mf.name.StartsWith("Motes ") || mf.transform.IsChildOf(race.items.transform)) continue;
            var go=new GameObject(mf.name){layer=30};
            go.transform.SetParent(mf.transform,false);
            go.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
        }
        Physics.SyncTransforms();
        var buf=new Collider[16];
        var seen=new HashSet<string>();
        int blocks=0,cameras=0;
        void Check(V pos,Quaternion rot,V camera,float s)
        {
            void Record(string type,int cnt)
            {
                for(int j=0;j<cnt;j++)
                    if(seen.Add(type+" "+buf[j].name+" "+FloorToInt(s/12)))
                        Debug.Log($"OBSTACLE {id} {type} {buf[j].name} at {s:F1} {pos}");
            }
            int body=Physics.OverlapBoxNonAlloc(pos+rot*V.up*.92f,new V(.76f,.86f,1.09f),buf,rot,1<<30);
            if(body>0){ blocks++; Record("body",body); }
            V front=V.ProjectOnPlane(rot*V.forward,V.up).normalized;
            void View(V target)
            {
                int count=Physics.OverlapCapsuleNonAlloc(pos+V.up*.92f,target,.13f,buf,1<<30);
                if(count>0){ cameras++; Record("lens",count); }
            }
            View(camera);
            View(pos+V.up*2+front*3.6f);
        }
        int contacts=0,attempts=0;
        float gap=0;
        for(int i=0;i<800;i++)
        {
            float s=(i+.5f)*t.Length/800;
            V f=t.Forward(s),r=V.Cross(V.up,f).normalized;
            float w=t.HalfWidth(s)-1;
            float edge=t.HasFork?HillFork.Clearance(s):0;
            // Probe both inside boundaries as well as the outer lanes at the fork.
            var lanes=edge>0 ? new[]{-w,-.7f*w,-edge,edge,.7f*w,w}:new[]{-w,-.7f*w,0,.7f*w,w};
            foreach(float x in lanes)
            {
                attempts++;
                V p=t.Sample(s)+r*x;
                p.y=t.RoadHeight(s,x);
                if(road.Raycast(new Ray(p+V.up*.75f,V.down),out var hit,1.5f))
                {
                    contacts++;
                    gap=Max(gap,Abs(hit.point.y-p.y));
                }
                p.y+=stage.Cut.Height(s,x)+stage.Jump.Height(s,x);
                p.y+=stage.Travel.Ramp(s,x);
                Check(p,Quaternion.LookRotation(f,t.SurfaceNormal(s,x)),p+V.up*2.45f-V.ProjectOnPlane(f,V.up).normalized*4.8f,s);
            }
        }
        if(stage.Cut.Enabled)
        {
            var path=stage.Cut;
            var surface=stage.transform.Find("Shortcut deck").GetComponent<MeshCollider>();
            int count=0,miss=0;
            float deviation=0;
            for(float s=path.Start+.21f;s<path.End;s+=.45f)
            for(int i=-1;i<=1;i++)
            {
                float x=path.X(s)+i*(path.Half-.94f);
                V f=t.Forward(s),r=V.Cross(V.up,f).normalized;
                V pos=t.Sample(s)+r*x;
                pos.y=t.SurfaceHeight(s,x);
                count++;
                if(surface.Raycast(new Ray(pos+V.up,V.down),out var hit,2))
                    deviation=Max(deviation,Abs(hit.point.y-pos.y-.029f));
                else miss++;
                Check(pos,Quaternion.LookRotation(f,t.SurfaceNormal(s,x)),pos+V.up*2.45f-V.ProjectOnPlane(f,V.up).normalized*4.8f,s);
            }
            Debug.Log($"TRAIL {id} probes={count} misses={miss} gap={deviation:F4}");
            if(miss>0 || deviation>.055f) errors++;
        }
        if(stage.Jump.Active || stage.Travel.Flight)
        {
            // Check the actual baked boards and the procedural wing strip,
            // including the bevel. The latter needs a temporary test collider.
            var jump=stage.Jump;
            var flight=stage.Travel;
            MeshCollider surface;
            if(jump.Active) surface=stage.transform.Find("Jump ramp").GetComponent<MeshCollider>();
            else
            {
                var ribbon=stage.GetComponentInChildren<SkyTideCourse>().transform.Find("Glide ramp");
                surface=ribbon.gameObject.AddComponent<MeshCollider>();
                surface.sharedMesh=ribbon.GetComponent<MeshFilter>().sharedMesh;
            }
            Physics.SyncTransforms();
            float run=jump.Active?JumpProfile.Run:TravelProfile.Run;
            float end=jump.Active?jump.Lip:flight.Lip;
            float centre=jump.Active?jump.Centre:flight.Centre;
            float half=jump.Active?JumpProfile.Half:flight.Half;
            float overlay=jump.Active?.029f:.051f;
            float deviation=0;
            int misses=0, probes=0;
            for(float s=end-run+.125f;s<end;s+=.25f)
            foreach(float offset in new[]{0f,half-.98f,.98f-half,half-.25f,.25f-half})
            {
                float x=centre+offset;
                V r=V.Cross(V.up,t.Forward(s)).normalized;
                V pos=t.Sample(s)+r*x;
                pos.y=t.SurfaceHeight(s,x)+jump.Height(s,x)+flight.Ramp(s,x)+overlay;
                probes++;
                if(surface.Raycast(new Ray(pos+V.up,V.down),out var hit,2))
                    deviation=Max(deviation,Abs(hit.point.y-pos.y));
                else misses++;
            }
            if(!jump.Active) Object.DestroyImmediate(surface);
            Debug.Log($"TAKEOFF {id} probes={probes} misses={misses} gap={deviation:F4}");
            if(misses>0 || deviation>.055f) errors++;
        }
        Debug.Log($"PROBE {id} hits={contacts} gap={gap:F4} body={blocks} camera={cameras}");
        if(contacts!=attempts || gap>.045f || blocks+cameras>0) errors++;
        blocks=cameras=0;
        var pilot=typeof(OnlineRace).GetMethod("Autopilot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        Course03Drive Kart(int slot)
        {
            var k=new GameObject("Drive").AddComponent<Course03Drive>();
            k.course=t; k.wheels=k.frontSteering=new Transform[0];
            k.spawn=t.transform.Find("Grid/P"+(slot+1));
            k.chaseCamera=race.chaseCamera; k.cameraFloor=race.cameraFloor;
            k.ResetRun();
            return k;
        }
        if(n==5 || n==7)
        {
            float s=n==5?TourStage.Rock:TourStage.Pivot;
            var f=t.Forward(s);
            foreach(bool hit in new[]{true,false})
            {
                var k=Kart(0);
                float x=hit?(n==5?0:3):-4;
                k.Adopt(t.Sample(s)+V.Cross(V.up,f).normalized*x,Atan2(f.x,f.z)*Rad2Deg,15,s,0,true,1);
                k.Drive(1,0,1f/60);
                if((n==5?k.Slowed:k.Spinning)!=hit || k.CourseHits!=(hit?1:0)) errors++;
                Object.DestroyImmediate(k.gameObject);
            }
        }
        int frames=0,tricks=0,stars=0;
        for(int slot=0;slot<4;slot++)
        {
            var k=Kart(slot);
            var bot=(System.Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{slot,slot==0?17f:18.2f+slot*.4f});
            int hz=slot==1?30:slot==2?120:60;
            int step=0,gates=0,flights=0;
            float turning=0,coast=0,longestCoast=0;
            for(;step<hz*240 && k.CompletedLaps<3;step++)
            {
                int prior=k.NextCheckpoint;
                bool flying=k.Airborne;
                var input=bot(k);
                k.Drive(input,1f/hz);
                if(k.LapStarted && k.CompletedLaps==0)
                {
                    if(Abs(input.steer)>.35f) turning+=1f/hz;
                    if(Abs(input.steer)<.13f && Abs(t.Forward(k.Distance).y)<.032f && !k.Airborne) coast+=1f/hz;
                    else coast=0;
                    longestCoast=Max(longestCoast,coast);
                }
                if(k.NextCheckpoint>prior) gates++;
                if(flying && !k.Airborne) flights++;
                stage.Pose(k.SimTime);
                Physics.SyncTransforms();
                k.UpdateCamera(1-Exp(-8f/hz));
                Check(k.transform.position,k.transform.rotation,k.chaseCamera.transform.position,k.Distance);
                frames++;
            }
            Debug.Log($"RHYTHM {id} P{slot+1} steering={turning:F2} longestFlatStraight={longestCoast:F2}");
            Debug.Log($"RUN {id} hz={hz} P{slot+1} laps={k.CompletedLaps} gates={gates} landed={flights} trick={k.CleanLandings} stars={k.StarGates} prizes={k.RouteRewards} reached={k.TargetsReached} hazard={k.CourseHits} time={step/(float)hz:F2}");
            if(gates!=33 || k.CompletedLaps!=3 || (n==10 && flights!=9)) errors++;
            tricks+=k.CleanLandings;
            stars+=k.StarGates;
            Object.DestroyImmediate(k.gameObject);
        }
        Debug.Log($"MOTION {id} props={stage.moving.Length} crew={stage.crew?.number ?? 0} frames={frames} body={blocks} camera={cameras} errors={errors}");
        if(blocks+cameras>0 || ((stage.Jump.Active || stage.Travel.Flight || n==10) && tricks==0) || (n==8 && stars==0)) errors++;
        return errors;
    }
}
