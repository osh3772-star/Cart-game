using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Netcode;
using Unity.Collections;
using KartUnity.Courses;
using KartUnity.Online;
using Object = UnityEngine.Object;
using V = UnityEngine.Vector3;

public static class RescueAudit
{
    const string Folder = "Builds/Rescue/";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Rescue audit " + message);
    }

    static OnlineRace Open(int number)
    {
        EditorSceneManager.OpenScene(MeadowAuthor.ScenePath($"course{number:00}"));
        var race = Object.FindFirstObjectByType<OnlineRace>();
        var stage = TourStage.Mount(race.course);
        TourLens.Attach(race.chaseCamera,stage);
        stage.Pose(2.1f);
        return race;
    }

    // A batch import can render many simulation samples during one editor
    // frame. Bake the current bones for these stills to bypass the once-per-
    // frame skinning cache. Live racers keep their SkinnedMeshRenderers.
    static void PosePhoto(Course03Drive k, string name)
    {
        var skins = k.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled).ToArray();
        var meshes = new Mesh[skins.Length];
        var stills = new GameObject[skins.Length];
        try
        {
            for(int i=0;i<skins.Length;i++)
            {
                var r = skins[i];
                meshes[i] = new Mesh();
                r.BakeMesh(meshes[i]);
                var copy = stills[i] = new GameObject("Current sample");
                copy.transform.SetParent(r.transform,false);
                copy.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                copy.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                r.enabled = false;
            }
            Photo(k.chaseCamera,name);
        }
        finally
        {
            for(int i=0;i<skins.Length;i++)
            {
                skins[i].enabled = true;
                Object.DestroyImmediate(stills[i]);
                Object.DestroyImmediate(meshes[i]);
            }
        }
    }

    static void Photo(Camera cam, string name, int width = 768)
    {
        Directory.CreateDirectory(Folder);
        int height = width * 9 / 16;
        var before = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.Default,RenderTextureReadWrite.Default,2);
        var tex = new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0,0,width,height),0,0);
            tex.Apply();
            File.WriteAllBytes(Folder + name + ".png",tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);
        }
    }

    public static void Banks()
    {
        int total = 0;
        for (int n=5; n<=11; n++)
        {
            var race = Open(n);
            var cam = race.chaseCamera;
            var track = race.course;
            Physics.SyncTransforms();
            foreach (var edge in CourseDrop.For(track.CourseId))
            {
                float s = edge.Middle;
                var fwd = V.ProjectOnPlane(track.Forward(s),V.up).normalized;
                var side = V.Cross(V.up,fwd)*edge.Side;
                var mid = track.Sample(s);
                cam.transform.position = mid - fwd * 12 + side * 2 + V.up * 7.1f;
                cam.transform.LookAt(mid + side * 6);
                Photo(cam,$"bank{n}_{(int)edge.Start}");
                track.SetFallsEnabled(false);
                Photo(cam,$"rail{n}_{(int)edge.Start}");
                track.SetFallsEnabled(true);
                float gap = 999;
                for (float x=edge.Start + 2; x<edge.End - 1; x+=1)
                {
                    var p = track.Sample(x) + V.Cross(V.up,track.Forward(x)).normalized * edge.Side * (track.HalfWidth(x)+1.75f);
                    foreach (var col in track.GetComponentsInChildren<MeshCollider>())
                        if (col.Raycast(new Ray(p + V.up*.4f,V.down),out var hit,15))
                            gap = Mathf.Min(gap,p.y-hit.point.y);
                }
                Require(gap > 2.6f, $"Terrain blocks rescue on {n} at {edge.Start}: {gap:F2} m");
                Debug.Log($"RESCUE_BANK {n} {edge.Start} clearance {gap:F2}");
                total++;
            }
        }
        Debug.Log($"RESCUE_BANKS {total}");
    }

    static Course03Drive Kart(OnlineRace race, int driver, int vehicle)
    {
        var k = new GameObject("Recovery probe").AddComponent<Course03Drive>();
        k.wheels = k.frontSteering = Array.Empty<Transform>();
        k.course = race.course;
        k.spawn = k.course.transform.Find("Grid/P1");
        k.chaseCamera = race.chaseCamera;
        k.cameraFloor = race.cameraFloor;
        k.humanInput = k.showHud = false;
        k.driverIndex = driver;
        var rig = race.catalog.Spawn(driver,vehicle,k.transform);
        k.body = rig.transform;
        k.visualTick = rig.Tick;
        KartUnity.Game.KartRoster.Apply(k,driver,vehicle);
        typeof(Course03Drive).GetMethod("Awake",Private).Invoke(k,null);
        return k;
    }

    static void Place(Course03Drive k, float s, int side, float x = 3.8f, float speed = 17, float angle = 36)
    {
        k.ResetRun();
        var t = k.course;
        var f = t.Forward(s);
        var p = t.Sample(s)+V.Cross(V.up,f).normalized*(side*x);
        p.y = t.SurfaceHeight(s,side*x)+.015f;
        int checkpoint = Mathf.FloorToInt(Course03Drive.CheckpointCount*s/t.Length)+1;
        k.Adopt(p,Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg+angle*side,speed,s,1,true,checkpoint);
        k.UpdateCamera(1);
    }

    static void Depart(Course03Drive k, CourseDrop edge, int hz=60)
    {
        Place(k,edge.Middle-3,edge.Side);
        for(int i=0;i<hz && !k.Rescuing;i++)
        {
            k.Drive(1,0,1f/hz);
            k.UpdateCamera(1-Mathf.Exp(-8f/hz));
        }
        Require(k.Rescue==RescuePhase.Falling && k.Falls==1,$"{k.course.CourseId} {edge.Start} departure {k.Distance} {k.Lateral}");
    }

    public static void Review()
    {
        for(int n=5;n<=11;n++)
        {
            var race = Open(n);
            int j=0;
            foreach(var edge in CourseDrop.For(race.course.CourseId))
            {
                int driver = (n+j++)%5;
                var k = Kart(race,driver,n==8?8:0);
                Depart(k,edge);
                const int hz = 60;
                foreach(int i in Enumerable.Range(1,252))
                {
                    k.Drive(1,0,1f/hz);
                    k.UpdateCamera(1-Mathf.Exp(-8f/hz));
                    if(i==25 || i==51 || i==121 || i==207 || (n==8 && j==2 && (i==32 || i==75 || i==179 || i==202 || i==225 || i==250)))
                        PosePhoto(k,$"pose{n}_{(int)edge.Start}_{i}");
                }
                Object.DestroyImmediate(k.gameObject);
            }
        }
        Debug.Log("RESCUE_REVIEW complete");
    }

    static void CheckSequence(Course03Drive k,CourseDrop edge,int hz)
    {
        float dt = 1f/hz;
        Depart(k,edge,hz);
        var model = k.transform.Find("Rescue " + (k.driverIndex+1));
        Require(model,"driver model");
        Require(model.TryGetComponent(out Animator animator) && animator.enabled && !animator.applyRootMotion,
            "the player needs an active Animator on the clip root");
        var bones = model.GetComponentsInChildren<Transform>(true);
        var head = bones.Single(x=>x.name=="body_head");
        var hub = bones.Single(x=>x.name=="propeller_hub");
        var rotor = bones.Single(x=>x.name=="rotor_spin");
        var paw = bones.Single(x=>x.name=="paw.L");
        var passenger = model.Find("Passenger").GetComponent<SkinnedMeshRenderer>();
        var lift = model.Find("Lift").GetComponent<SkinnedMeshRenderer>();
        Require(lift.sharedMesh && passenger.sharedMesh && passenger.sharedMaterials.All(m=>m && m.shader.name=="Kart Garage/Enamel"),"paint");
        float station = k.Distance, timer = k.Timer, height = k.Position.y, low = height;
        int next = k.NextCheckpoint;
        k.GiveItem(Course03Item.Dash);
        k.GiveReserveItem(Course03Item.Bubble);
        Quaternion blade = rotor.localRotation, arm = paw.localRotation;
        float spun=0, waved=0, approach=0, exit=0;
        int phases = 0;
        for(int i=0;k.Rescuing && i<=5*hz;i++)
        {
            float age=i*dt;
            phases |= 1<<(int)k.Rescue;
            low=Mathf.Min(low,k.Position.y);
            bool fall=k.Rescue==RescuePhase.Falling;
            bool onKart=fall || age>RescueView.Seat;
            if(Mathf.Abs(age-RescueView.Seat)>.002f)
                Require(k.body.gameObject.activeSelf==onKart && (fall || passenger.enabled!=onKart),"duplicate or missing racer");
            Require(model.gameObject.activeSelf!=fall && lift.enabled && k.Protected,"rescue prop");
            if(!fall)
            {
                float gap=V.Distance(head.position,hub.position);
                if(age<RescueView.Latch) approach=Mathf.Max(approach,gap);
                if(age>RescueView.Seat) exit=Mathf.Max(exit,gap);
                if(k.Rescue==RescuePhase.CarryLoop)
                {
                    Require(gap<.04f,"lost passenger");
                    spun += Quaternion.Angle(blade,rotor.localRotation);
                    waved = Mathf.Max(waved,Quaternion.Angle(arm,paw.localRotation));
                }
                blade=rotor.localRotation;
            }
            if(i%10==0)
            {
                Require(!k.TakeHit(Course03Hit.Rocket) && !k.TakeHit(Course03Hit.Balloon),"hit during rescue");
                k.TriggerJumpTrick(Vector2.up);
            }
            k.Drive(new KartSlotInput { throttle=1,steer=edge.Side,item=true,drift=true,lookback=true },dt);
            k.UpdateCamera(1-Mathf.Exp(-8*dt));
            Require(k.NextCheckpoint==next && k.CompletedLaps==1 && Mathf.Abs(k.Distance-station)<.001f,"checkpoint or speed gain");
            Require(!k.Boosting && !k.Drifting && !k.Spinning && k.Tricks==0 && k.TrickInputs==0 && k.CleanLandings==0,"bonus");
        }
        Require(phases==30 && !k.Rescuing && height-low>1.96f,$"phases {phases} drop {height-low}");
        Require(spun>2600 && waved>4 && approach>.45f && exit>1.4f,$"animation {spun} {waved} {approach} {exit}");
        Require(Mathf.Abs(k.Timer-timer-RescueView.End)<dt+.001f,"lap clock");
        Require(k.body.gameObject.activeSelf && !model.gameObject.activeSelf && k.Protected && !k.Airborne,"rejoin");
        Require(k.CurrentItem==Course03Item.Dash && k.ReserveItem==Course03Item.Bubble && k.ItemsUsed==0,"inventory");
        Require(k.Lateral==0 && k.Velocity.magnitude>0 && Mathf.Abs(k.Position.y-k.course.SurfaceHeight(station,0)-.015f)<.001f,"wheel height");
        Require(!k.TakeHit(Course03Hit.Honey) && !k.TakeHit(Course03Hit.Cloud),"grace");
        for(int i=0;i<hz*1.22f;i++)
        {
            var delta=k.course.Sample(k.Distance+4)-k.Position;
            var turn=Mathf.Clamp(V.SignedAngle(k.transform.forward,V.ProjectOnPlane(delta,V.up),V.up)/19,-1,1);
            k.Drive(new KartSlotInput{ throttle=1, steer=turn, item=true },dt);
        }
        Require(k.Distance>station+6 && !k.Protected && k.Falls==1 && k.ItemsUsed==0,"stuck return or held item");
        Require(k.TakeHit(Course03Hit.Honey),"permanent immunity");
    }

    static void SafeRuns(Course03Drive k,CourseDrop edge)
    {
        var track=k.course;
        var warnings=track.transform.Find("Drop warnings");
        var rails=track.transform.Find("Safety rails");
        Require(warnings && rails && warnings.gameObject.activeSelf && !rails.gameObject.activeSelf,"missing edge art");
        track.SetFallsEnabled(false);
        Require(!track.FallsEnabled && !warnings.gameObject.activeSelf && rails.gameObject.activeSelf,"rail switch");
        Place(k,edge.Middle,edge.Side,3.8f,17,84);
        for(int i=0;i<27;i++)
        {
            k.Drive(1,0,1f/60);
            Require(!k.Rescuing && Mathf.Abs(k.Lateral)<=track.HalfWidth(k.Distance)-.69f,"closed rail leaked");
        }
        Require(k.Falls==0 && !k.Protected && k.body.gameObject.activeSelf,"unexpected rescue while off");
        var stale=new KartNetState{rescueClock=(short)(edge.Side*100), distance=edge.Middle};
        k.ResumeRescue(stale.rescueClock);
        Require(!k.Rescuing && !stale.ValidRescue(track,default),"disabled room accepted rescue");
        track.SetFallsEnabled(true);
        Require(track.FallsEnabled && warnings.gameObject.activeSelf && !rails.gameObject.activeSelf,"reopen rail");
        foreach(int sign in new[]{1,-1})
        {
            Place(k,edge.Middle,edge.Side,k.course.HalfWidth(edge.Middle)+.11f,0);
            k.Drive(0,0,1f/60);
            Require(!k.Rescuing,"tyres still supported");
            Place(k,sign<0?edge.Start-3:edge.End+3,edge.Side,3.8f,17,90);
            for(int i=0;i<24;i++) k.Drive(1,0,1f/60);
            Require(k.Falls==0,"closed edge");
        }
        foreach(int stop in new[]{15,51,103,187,219})
        {
            Depart(k,edge);
            for(int i=0;i<stop;i++) k.Drive(0,0,1f/60);
            k.ResetRun();
            Require(!k.Protected && !k.Rescuing && k.body.gameObject.activeSelf &&
                k.GetComponentsInChildren<SkinnedMeshRenderer>().Length==0,"restart during rescue");
        }
    }

    public static void Run()
    {
        int runs=0,openings=0;
        for(int n=1;n<=11;n++)
        {
            string id=$"course{n:00}";
            var gaps=CourseDrop.For(id);
            if(gaps.Length==0) continue;
            var race=Open(n);
            var t=race.course;
            if(n==8) Network(race);
            foreach(var edge in gaps)
            {
                var k=Kart(race,openings%5,openings%9);
                SafeRuns(k,edge);
                for(float s=edge.Start+2;s<edge.End-2;s+=1)
                {
                    float x=edge.Side*(t.HalfWidth(s)+1.75f);
                    var point=t.Sample(s)+V.Cross(V.up,t.Forward(s)).normalized*x;
                    foreach(var col in t.GetComponentsInChildren<MeshCollider>())
                        Require(!col.Raycast(new Ray(point+V.up*.4f,V.down),out _,2.9f),$"closed floor {id} {s}");
                    var travel=t.Tour.Travel;
                    Require(!t.Tour.Cut.Active(s) && !travel.InAirspace(s) &&
                        travel.Depth(s,t.Sample(s).y)==0,"active route overlaps drop");
                }
                foreach(int hz in new[]{30,60,144}) { CheckSequence(k,edge,hz); runs++; }
                Object.DestroyImmediate(k.gameObject);
                openings++;
                Debug.Log($"RESCUE_EDGE_PASS {n} {edge.Start}..{edge.End}");
            }
            if(n==8)
                for(int driver=0;driver<5;driver++)
                    for(int kart=0;kart<9;kart++)
                    {
                        var k=Kart(race,driver,kart);
                        CheckSequence(k,gaps[(driver+kart)%gaps.Length],60);
                        Object.DestroyImmediate(k.gameObject);
                        runs++;
                    }
        }
        Require(openings==12 && runs==81,"matrix");
        Debug.Log($"RESCUE_PASS openings={openings} sequences={runs} roster=45");
    }

    delegate void WritePacket(ref FastBufferWriter writer,KartNetState state);
    delegate KartNetState ReadPacket(ref FastBufferReader reader);

    // Use the actual codec, hold back the first sample of each rescue and
    // skip alternate samples occasionally to exercise interpolation.
    static void Network(OnlineRace race)
    {
        var capture = typeof(OnlineRace).GetMethod("Capture",Private);
        const BindingFlags methods = BindingFlags.NonPublic | BindingFlags.Static;
        var write=(WritePacket)typeof(OnlineRace).GetMethod("WriteState",methods).CreateDelegate(typeof(WritePacket));
        var read=(ReadPacket)typeof(OnlineRace).GetMethod("ReadState",methods).CreateDelegate(typeof(ReadPacket));
        var local=Kart(race,4,8);
        var peer=new GameObject("Rescue remote").AddComponent<RemoteKart>();
        peer.course=race.course;
        peer.rig=race.catalog.Spawn(4,8,peer.transform);
        peer.body=peer.rig.transform;
        typeof(RemoteKart).GetMethod("Awake",Private).Invoke(peer,null);
        Transform Rotor(Transform root)=>root.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="rotor_spin");
        var a=Rotor(local.transform);
        var b=Rotor(peer.transform);
        var edges=CourseDrop.For(race.course.CourseId);
        int count=0;
        foreach(var edge in new[]{edges[0],edges[2]})
        {
            Depart(local,edge);
            int phases=0;
            double start=count*1.0;
            KartNetState previous = default;
            for(int i=1;i<=312;i++)
            {
                local.Drive(0,0,1f/60);
                if(i%2!=0 || i==2 || i%22==0) continue;
                double now=start+i/60d;
                var state=(KartNetState)capture.Invoke(race,new object[]{0,local,now});
                KartNetState packet;
                var writer=new FastBufferWriter(128,Allocator.Temp);
                try
                {
                    write(ref writer,state);
                    var reader=new FastBufferReader(writer,Allocator.Temp);
                    try
                    {
                        packet=read(ref reader);
                        Require(reader.Position==writer.Length && packet.rescueClock==local.RescueClock,"clock codec");
                    }
                    finally { reader.Dispose(); }
                }
                finally { writer.Dispose(); }
                Require(packet.ValidRescue(race.course,previous),"host discarded a valid rescue");
                if (packet.Rescuing)
                {
                    var bad=packet;
                    bad.distance=0;
                    Require(!bad.ValidRescue(race.course,default),"closed edge accepted");
                }
                else if (packet.rescueClock!=0)
                    Require(!packet.ValidRescue(race.course,default),"unearned protection");
                previous=packet;
                count++;
                peer.Push(packet);
                peer.Show(now+RemoteKart.Delay-.01,1/60f);
                peer.Show(now+RemoteKart.Delay,1/60f);
                Require(peer.Protected==local.Protected,"peer protection");
                Require(local.body.gameObject.activeSelf==peer.body.gameObject.activeSelf,"peer body");
                if(i==260)
                {
                    var cpu=Kart(race,4,8);
                    cpu.Adopt(packet.position,packet.heading,packet.speed,packet.distance,packet.laps,true,packet.nextCheckpoint);
                    cpu.ResumeRescue(packet.rescueClock);
                    Require(cpu.Protected && !cpu.Rescuing,"missing guard after handoff");
                    for(int j=i;j<310;j++) cpu.Drive(0,0,1f/60);
                    Require(!cpu.Protected,"extended guard after handoff");
                    Object.DestroyImmediate(cpu.gameObject);
                }
                if(!local.Rescuing) continue;
                phases|=1<<(int)local.Rescue;
                Require(V.Distance(peer.Position,local.Position)<.025f,"remote snapped to ground");
                if(local.Rescue!=RescuePhase.Falling)
                    Require(Quaternion.Angle(a.localRotation,b.localRotation)<1.8f,"rotor out of phase");
                if(i==14 || i==58 || i==118 || i==204)
                {
                    var cpu=Kart(race,4,8);
                    cpu.Adopt(packet.position,packet.heading,packet.speed,packet.distance,packet.laps,true,packet.nextCheckpoint);
                    cpu.ResumeRescue(packet.rescueClock);
                    Require(cpu.Rescue==local.Rescue,"handoff phase");
                    Require(V.Distance(cpu.Position,packet.position)<.025f &&
                        Mathf.Abs(Mathf.DeltaAngle(cpu.Heading,packet.heading))<.1f,"handoff jump");
                    for(int j=i;j<238;j++) cpu.Drive(0,0,1f/60);
                    Require(!cpu.Rescuing && cpu.Protected && cpu.body.gameObject.activeSelf && Mathf.Abs(cpu.Lateral)<.12f,"handoff");
                    Object.DestroyImmediate(cpu.gameObject);
                }
            }
            Require(phases==30 && !peer.Protected,"peer failed to return");
        }
        Object.DestroyImmediate(peer.gameObject);
        Object.DestroyImmediate(local.gameObject);
        Debug.Log($"RESCUE_NET_PASS packets={count} handoffs=10");
    }
}
