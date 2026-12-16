using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEditor.SceneManagement;
using KartUnity.Courses;
using KartUnity.Online;
using KartUnity.Game;
using Object=UnityEngine.Object;

// Run in batch mode with -executeMethod RouteTrials.Run. Reuse the real catalog,
// steering assist, camera, movement and equipment. No player preference writes.
public static class RouteTrials
{
    const string folder="Builds/RouteTrials";
    static readonly MethodInfo pilot=typeof(OnlineRace).GetMethod("Autopilot",BindingFlags.Instance|BindingFlags.NonPublic);
    static readonly MethodInfo awake=typeof(Course03Drive).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic);

    // Check the near miss, the two-key combo, a hit and deliberately missed targets
    // using regular drive inputs. Adopt starts a real kart just before each feature.
    static void VerifyDecisions(OnlineRace race,TourStage stage)
    {
        Course03Drive Enter(float station,float lane)
        {
            var kart=new GameObject("Course event").AddComponent<Course03Drive>();
            var track=kart.course=race.course;
            kart.humanInput=kart.showHud=false;
            kart.spawn=track.transform.Find("Grid/P1");
            kart.wheels=kart.frontSteering=Array.Empty<Transform>();
            kart.ResetRun();
            Vector3 forward=track.Forward(station);
            var p=track.Sample(station)+Vector3.Cross(Vector3.up,forward).normalized*lane;
            p.y=track.SurfaceHeight(station,lane)+.015f;
            kart.Adopt(p,Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg,15,station,0,true,1);
            return kart;
        }
        void Expect(Course03Drive kart,string name,bool valid)
        {
            string msg=$"DECISION {name} s={kart.Distance:F2} x={kart.Lateral:F2} tickets={kart.RouteRewards} hits={kart.CourseHits}";
            Object.DestroyImmediate(kart.gameObject);
            if(!valid) throw new InvalidOperationException(msg);
            Debug.Log(msg);
        }
        const float step=1/60f;
        var cut=stage.Cut;
        if(cut.Enabled)
        {
            // These are crossed at speed with the same projection and boundary
            // constraints used in play. A mid-trail spawn cannot claim the prize.
            float s=cut.Gate(1)-1;
            foreach(bool onPath in new[]{false,true})
            {
                float lane=onPath?cut.X(s):cut.Side*(cut.Median(s)-1.03f);
                var probe=Enter(s,lane);
                var p=probe.transform.position;
                float yaw=probe.transform.eulerAngles.y+(onPath?-1:1)*cut.Side*87;
                probe.Adopt(p,yaw,18,s,0,true,1);
                bool kept=!probe.Airborne;
                for(int i=0;i<12;i++)
                {
                    probe.Drive(1,0,step);
                    kept &= cut.Divided(probe.Distance) && cut.Inside(probe.Distance,probe.Lateral)==onPath;
                }
                Expect(probe,onPath?"inside-barrier":"outside-barrier",kept && probe.Shortcuts==0 && probe.TrailMarks==0);
            }
            var late=Enter(cut.Gate(2)-1,cut.X(cut.Gate(2)-1));
            for(int j=0;j<11;j++) late.Drive(1,0,step);
            Expect(late,"late-entry",late.Distance>cut.Gate(2) && late.Shortcuts==0 && late.TrailMarks==0);
        }
        if(stage.Jump.Active || stage.Travel.Flight) VerifyTakeoff(race.course,stage);
        if(stage.Travel.Flight)
        {
            var wing=stage.Travel;
            var kart=Enter(race.course.Length-.12f,wing.Centre);
            for(int i=0;i<3;i++) kart.Drive(1,0,step);
            Expect(kart,"forward-start-wrap",kart.Distance<2 && kart.Speed>0 && !kart.Gliding);
            kart=Enter(wing.Lip+.12f,wing.Centre);
            kart.Adopt(kart.Position,kart.Heading+180,15,kart.Distance,0,true,1);
            kart.Drive(1,0,step);
            Expect(kart,"glider-back-face",kart.Distance>wing.Lip && !kart.Gliding && kart.Speed==0);
        }
        if(stage.Jump.Active)
        {
            var jump=stage.Jump;
            // A kart in the ramp lane must pass the start line both on launch
            // and at the end of a lap, but cannot climb the vertical back face.
            var wrap=Enter(race.course.Length-.12f,jump.Centre);
            wrap.Adopt(wrap.Position,wrap.Heading,15,wrap.Distance,0,true,Course03Drive.CheckpointCount);
            for(int j=0;j<3;j++) wrap.Drive(1,0,step);
            Expect(wrap,"jump-forward-wrap",wrap.Distance<2 && wrap.Speed>0 && wrap.CompletedLaps==1);
            var back=Enter(jump.Lip+.12f,jump.Centre);
            back.Adopt(back.Position,back.Heading+180,15,back.Distance,0,true,1);
            back.Drive(1,0,step);
            Expect(back,"jump-back-face",back.Distance>jump.Lip && !back.Airborne && back.Speed==0);
            var handoff=Enter(jump.Lip-.94f,jump.Centre);
            for(int j=0;j<13;j++) handoff.Drive(1,0,step);
            bool leftLip=handoff.Airborne;
            Vector3 pos=handoff.transform.position;
            handoff.Adopt(pos,handoff.Heading,handoff.Speed,handoff.Distance,0,true,1);
            bool resumed=handoff.Airborne;
            handoff.Drive(1,0,step);
            bool continuous=Mathf.Abs(handoff.transform.position.y-pos.y)<.145f;
            for(int j=0;j<62;j++) handoff.Drive(1,0,step);
            Expect(handoff,$"jump-transfer takeoff={leftLip} resume={resumed} steady={continuous} tricks={handoff.Tricks}",
                leftLip && resumed && continuous && !handoff.Airborne && handoff.Tricks==0 && handoff.CleanLandings==0);
            var normal=Enter(jump.Lip-.96f,-jump.Centre*.88f);
            for(int j=0;j<9;j++) normal.Drive(1,0,step);
            Expect(normal,"bypass",normal.Distance>jump.Lip && !normal.Airborne);
        }
        switch(stage.number)
        {
            case 1:
                var miss=Enter(224,-2.36f);
                for(int j=0;j<25;j++) miss.Drive(1,0,step);
                Expect(miss,"no-letter",miss.Distance>227 && miss.RouteRewards==0);
                break;
            case 3:
                var keys=Enter(310,-3.84f);
                var bot=(Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{0,17f});
                for(int j=0;j<1200 && keys.Distance<421;j++) keys.Drive(bot(keys),step);
                stage.PoseTreasure(0,1);
                bool firstGone=!stage.firstKey.enabled && stage.secondKey.enabled;
                stage.PoseTreasure(keys.TreasureAge,3);
                bool opened=firstGone && !stage.secondKey.enabled && keys.RouteRewards==2 && stage.treasureStars.localScale.x>.99f && stage.treasureLid.localEulerAngles.x>68f;
                keys.ResetRun();
                stage.PoseTreasure(keys.TreasureAge);
                Expect(keys,"treasure-reset",opened && stage.firstKey.enabled && stage.secondKey.enabled &&
                    stage.treasureStars.localScale==Vector3.zero &&
                    stage.treasureLid.localRotation==Quaternion.identity && keys.RouteRewards==0);
                break;
            case 4:
                var shield=Enter(111,2.48f);
                for(int j=0;j<24;j++) shield.Drive(1,0,step);
                Expect(shield,"shield",shield.ShieldTime>5 && shield.Submerged);
                break;
            case 5:
                foreach(int choice in new[]{-1,0,1})
                {
                    var rock=Enter(TourStage.Rock-.58f,choice<0?-4.52f:choice==0?0:3.07f);
                    for(int j=0;j<26;j++) rock.Drive(1,0,step);
                    Expect(rock,"rock-"+choice,rock.Distance>TourStage.Rock+4 &&
                           rock.CourseHits==(choice==0?1:0) && rock.RouteRewards==(choice==1?1:0) &&
                           (choice!=1 || rock.BoostTime>2f));
                }
                break;
            case 7:
                var held=Enter(64,-1);
                for(int j=0;j<110 && held.Distance<81;j++)
                    held.Drive(new KartSlotInput{throttle=held.Speed<15?1:0,steer=j==0?.61f:-.09f,drift=true},step);
                Expect(held,"holding-through-key",held.Distance>79 && held.RouteRewards==0);
                break;
            case 9:
                foreach(int sign in new[]{-1,1})
                {
                    var kart=Enter(125,sign*3.43f);
                    Vector3 p=kart.transform.position;
                    float heading=kart.transform.eulerAngles.y;
                    kart.Adopt(p,heading-90*sign,14,125,0,true,1);
                    for(int j=0;j<28;j++) kart.Drive(1,0,step);
                    Expect(kart,"median-"+sign,sign*kart.Lateral>=HillFork.Clearance(kart.Distance)-.001f);
                }
                break;
            case 11:
                var road=Enter(474,1.5f);
                for(int j=0;j<21;j++) road.Drive(1,0,step);
                Expect(road,"no-glider",road.Distance>477 && road.RouteRewards==0);
                break;
        }
    }

    // The remote kart is rendered ahead of the received packet. Ascending
    // at the old height buries the tyres, and lifting too early loses the shade.
    static void VerifyTakeoff(Course03Track track,TourStage stage)
    {
        var jump=stage.Jump;
        var wing=stage.Travel;
        float lip=jump.Active?jump.Lip:wing.Lip;
        float x=jump.Active?jump.Centre:wing.Centre;
        float Height(float s)=>jump.Height(s,x)+wing.Ramp(s,x);
        var peer=new GameObject("Takeoff prediction").AddComponent<RemoteKart>();
        peer.course=track;
        peer.body=new GameObject("Body").transform;
        peer.body.SetParent(peer.transform,false);
        typeof(RemoteKart).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(peer,null);
        float worst=0;
        bool contact=true;
        int packets=0;
        foreach(float before in new[]{5.7f,3.6f,2.07f,.79f})
        {
            float s=lip-before;
            var f=track.Forward(s);
            var p=track.Sample(s)+Vector3.Cross(Vector3.up,f).normalized*x;
            p.y=track.SurfaceHeight(s,x)+.015f+Height(s);
            var state=new KartNetState{time=++packets,position=p,speed=18,distance=s,lateral=x,
                heading=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg,flags=KartNetState.LapStarted};
            peer.Push(state);
            foreach(float late in new[]{0f,.08f})
            {
                // Force a fresh pose rather than testing the smoothing filter.
                peer.transform.position=p+Vector3.up*10;
                peer.Show(state.time+RemoteKart.Delay+late,1/60f);
                float target=s+state.speed*((float)RemoteKart.Delay+late);
                float floor=track.SurfaceHeight(target,x)+.015f+Height(Mathf.Min(lip,target));
                worst=Mathf.Max(worst,Mathf.Abs(peer.transform.position.y-floor));
                contact &= peer.transform.Find("Tyre shade").GetComponent<MeshRenderer>().enabled;
            }
        }
        Object.DestroyImmediate(peer.gameObject);
        if(worst>.008f || !contact) throw new InvalidOperationException($"Off ramp {track.CourseId} gap={worst} contact={contact}");
        Debug.Log($"REMOTE TAKEOFF {track.CourseId} gap={worst:F4} contact={contact}");
    }

    // Run real received-state presentation and CPU takeover using a snapshot in the
    // middle of a glide or a dive, with the same course and equipment as the player.
    static void VerifyRemote(Course03Drive k,bool dive)
    {
        var pose=k.transform;
        float s=k.Distance,x=k.Lateral,yaw=pose.eulerAngles.y;
        var state=new KartNetState {
            position=pose.position, heading=yaw, speed=k.Speed, distance=s, lateral=x,
            time=8d, flags=KartNetState.LapStarted, fx=dive?KartNetState.FxDive:KartNetState.FxGlide
        };
        var other=new GameObject("Remote presentation").AddComponent<RemoteKart>();
        other.course=k.course;
        other.body=new GameObject("Shell").transform;
        other.body.SetParent(other.transform,false);
        typeof(RemoteKart).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(other,null);
        other.transform.position=state.position+Vector3.up*10;
        other.Push(state);
        other.Show(state.time+RemoteKart.Delay,1f/60);
        float lift=pose.position.y-k.course.SurfaceHeight(s,x);
        float ahead=s+k.Speed*(float)RemoteKart.Delay;
        float after=other.transform.position.y-k.course.SurfaceHeight(ahead,x);
        var equipment=SkyTideRig.Equipment(other.body,dive?"BubbleTug(Clone)":"Sunray(Clone)");
        if(!equipment || !equipment.gameObject.activeInHierarchy || Mathf.Abs(lift-after)>.02f || (!dive && lift<.65f))
            throw new InvalidOperationException($"Remote pose mismatch on {k.course.CourseId} gear={equipment} lift={lift:F2} predicted={after:F2}");
        Object.DestroyImmediate(other.gameObject);
        k.Adopt(state.position,yaw,state.speed,s,0,true,k.NextCheckpoint);
        if(k.Submerged!=dive || k.Gliding==dive)
            throw new InvalidOperationException("CPU takeover missed equipment on "+k.course.CourseId);
        Debug.Log($"REMOTE POSE {k.course.CourseId} dive={dive} s={s:F2} lift={lift:F2} predicted={after:F2}");
    }

    public static void Balance()
    {
        KartFeelAudit.Run();
        Pace();
    }

    // Same line and optional drift inputs as hard, but no CPU pace or corner-speed policy.
    // Estimate a turn radius from the next ten metres of horizontal tangent change.
    static Func<Course03Drive,KartSlotInput> HumanProxy(OnlineRace race, Course03Drive kart, bool drift)
    {
        var follow = race.RacePilot(0, kart.topSpeed, 2, drift);
        return k =>
        {
            var input = follow(k);
            Vector3 a = k.course.Forward(k.Distance + 5), b = k.course.Forward(k.Distance + 15);
            a.y = b.y = 0;
            float radians = Vector3.Angle(a,b) * Mathf.Deg2Rad;
            float radius = 10f / Mathf.Max(.001f,radians) + 3f;
            float limit = 88f * Mathf.Deg2Rad * k.steering * radius;
            input.throttle = k.Speed < Mathf.Min(k.topSpeed,limit) ? 1 : 0;
            return input;
        };
    }

    static (int ticks, int turbos, float rough, int rewards) Measure(OnlineRace race, int level, int combo = 0,
        bool drift = true, int[] splits = null)
    {
        var k = new GameObject("Pace trial").AddComponent<Course03Drive>();
        try
        {
            k.course = race.course;
            k.wheels = k.frontSteering = Array.Empty<Transform>();
            k.spawn = k.course.transform.Find("Grid/P1");
            k.humanInput = k.showHud = false;
            KartRoster.Apply(k, combo / KartRoster.VehicleNames.Length, combo % KartRoster.VehicleNames.Length);
            awake.Invoke(k, null);
            var drive = level < 3 ? race.CpuPilot(0,k.topSpeed,level) : HumanProxy(race,k,drift);
            int ticks = 0;
            int total = splits?.Length ?? 3;
            k.raceLaps = total;
            while (ticks < total * 4000 && k.CompletedLaps < total)
            {
                var input = drive(k);
                int prior = k.CompletedLaps;
                k.Drive(input,1f/60f);
                ticks++;
                if (splits != null && prior < k.CompletedLaps) splits[prior] = ticks;
            }
            if (k.CompletedLaps != total || k.Falls != 0)
                throw new InvalidOperationException($"{k.course.CourseId} level={level} combo={combo} drift={drift} laps={k.CompletedLaps} falls={k.Falls} s={k.Distance:F2}");
            return (ticks,k.MiniBoostCount,k.OffRoadTime,k.RouteRewards);
        }
        finally { Object.DestroyImmediate(k.gameObject); }
    }

    // Explicit authoring step. Normal audits never rewrite shipped medal times.
    public static void BakeMedals()
    {
        const string path = "Assets/Game/Resources/TrialTimes.csv";
        var rows = new StringBuilder();
        rows.AppendLine("course,lap1,lap2,lap3,lap4,lap5,lap6,lap7,lap8,lap9");
        try
        {
            foreach (var entry in CourseCatalog.Courses)
            {
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(entry.id));
                var race = Object.FindFirstObjectByType<OnlineRace>();
                TourStage.Mount(race.course);
                var splits = new int[9];
                Measure(race,3,splits:splits);
                rows.AppendLine(entry.id + "," + string.Join(",",splits));
            }
        }
        finally { EditorSceneManager.OpenScene(MenuAuthor.ScenePath); }
        File.WriteAllText(path,rows.ToString().Replace("\r\n","\n"));
        UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("BAKED MEDAL REFERENCE 60 Hz\n" + rows);
    }

    // Three laps per level. No other racers or item boxes. Only ordinary drift is
    // toggled: the same jump tricks, treasure and rhythm inputs remain available.
    public static void Pace()
    {
        int failures = 0;
        float[] lower = { 1.20f, 1.10f, 1.03f }, upper = { 1.30f, 1.18f, 1.08f };
        var rows = new StringBuilder("course,easy,normal,hard,HumanProxy,noDrift,miniTurbos,comboCount,fastest,slowest\n");
        try
        {
            foreach (var entry in CourseCatalog.Courses)
            {
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(entry.id));
                var race = Object.FindFirstObjectByType<OnlineRace>();
                TourStage.Mount(race.course);
                var reference = Measure(race,3);
                if (Mathf.Abs(TimeTrial.Target(entry.id,3,TimeTrial.Medal.Gold) * 60 - reference.ticks) > 1)
                    throw new InvalidOperationException("Medal reference out of date on " + entry.id + ". Run RouteTrials.BakeMedals after reviewing the handling change.");
                var off = Measure(race,3,drift:false);
                int[] laps = new int[3];
                for (int level = 0; level < 3; level++)
                {
                    var data = Measure(race,level);
                    laps[level] = data.ticks;
                    float ratio = (float)data.ticks / reference.ticks;
                    if (ratio < lower[level] || ratio > upper[level])
                    {
                        Debug.LogWarning($"Difficulty {entry.id} level={level} {ratio:P2}");
                        failures++;
                    }
                    Debug.Log($"PACE {entry.id} {level} {data.ticks} {data.turbos} {data.rough:F2} {data.rewards}");
                }
                float gain = (float)off.ticks / reference.ticks - 1;
                Debug.Log($"PROXY {entry.id} {reference.ticks} {off.ticks} {reference.turbos} {reference.rough:F2} {reference.rewards} gain={gain:P2}");
                if (gain < .02f || (entry.id is "course07" or "course08" or "course10") && gain > .10f ||
                    entry.id == "course01" && reference.turbos < 3) failures++;
                int min = reference.ticks, max = min, count = 1;
                if (entry.id == "course01" || entry.id == "course08")
                {
                    count = KartRoster.DriverNames.Length * KartRoster.VehicleNames.Length;
                    for (int combo = 1; combo < count; combo++)
                    {
                        var data = Measure(race,3,combo);
                        min = Mathf.Min(min,data.ticks);
                        max = Mathf.Max(max,data.ticks);
                        Debug.Log($"COMBO {entry.id} {combo} {data.ticks} {data.turbos} {data.rough:F2}");
                    }
                }
                if (max > min * 1.05f) failures++;
                rows.AppendLine(FormattableString.Invariant($"{entry.id},{laps[0]/60f:F3},{laps[1]/60f:F3},{laps[2]/60f:F3},{reference.ticks/60f:F3},{off.ticks/60f:F3},{reference.turbos},{count},{min/60f:F3},{max/60f:F3}"));
                if (laps[0] <= laps[1] || laps[1] <= laps[2] || laps[2] <= reference.ticks) failures++;
            }
        }
        finally { EditorSceneManager.OpenScene(MenuAuthor.ScenePath); }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"balance.csv"),rows.ToString());
        Debug.Log(rows.ToString());
        if (failures > 0) throw new InvalidOperationException($"Pace failures {failures}");
    }

    public static void Run()
    {
        Directory.CreateDirectory(folder);
        var report=new StringBuilder("course,rider,kart,lane,laps,seconds,waterSeconds,airSeconds,reach,awards,tricks,starGates,collisions,route,shortcuts,falls,passed\n");
        int fails=0,totals=0;
        try
        {
            foreach(var entry in CourseCatalog.Courses)
            {
                var id=entry.id;
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var stage=TourStage.Mount(race.course);
                var route=stage.Travel;
                TourLens.Attach(race.chaseCamera,stage);
                VerifyDecisions(race,stage);
                int count=0,issues=0,high=0,low=0;
                int lanes=2;
                for(int slot=0;slot<lanes;slot++)
                for(int rider=0;rider<KartRoster.DriverNames.Length;rider++)
                for(int kart=0;kart<KartRoster.VehicleNames.Length;kart++)
                {
                    var k=new GameObject("Tour trial").AddComponent<Course03Drive>();
                    k.course=race.course;
                    k.wheels=k.frontSteering=Array.Empty<Transform>();
                    k.spawn=k.course.transform.Find("Grid/P"+(slot+1));
                    k.chaseCamera=race.chaseCamera;
                    k.cameraFloor=race.cameraFloor;
                    k.humanInput=k.showHud=false;
                    var skin=race.catalog.Spawn(rider,kart,k.transform);
                    k.body=skin.transform;
                    k.visualTick=skin.Tick;
                    KartRoster.Apply(k,rider,kart);
                    awake.Invoke(k,null);
                    var steer=(Func<Course03Drive,KartSlotInput>)pilot.Invoke(race,new object[]{slot,19f});
                    bool ok=true;
                    int air=0,wet=0,branch=0,opens=0,lands=0,dives=0,surfaces=0;
                    float seconds=0,dt=1/60f;
                    bool Active(string name)
                    {
                        Transform part=SkyTideRig.Equipment(k.body,name+"(Clone)");
                        return part && part.gameObject.activeInHierarchy;
                    }
                    for(int step=0;step<5100 && k.CompletedLaps==0;step++)
                    {
                        bool wasGliding=k.Gliding,wasWet=k.Submerged;
                        k.Drive(steer(k),dt);
                        if(k.Gliding!=wasGliding) { if(k.Gliding) opens++; else lands++; }
                        if(k.Submerged!=wasWet) { if(k.Submerged) dives++; else surfaces++; }
                        seconds+=dt;
                        if(!k.LapStarted) continue;
                        if(k.Gliding)
                        {
                            air++;
                            ok &= !k.Submerged && Active("Sunray") && route.InAirspace(k.Distance);
                        }
                        if(k.Submerged)
                        {
                            wet++;
                            ok &= Active("BubbleTug") && k.Distance>route.Start && k.Distance<route.End;
                        }
                        if(k.course.HasFork && k.Distance>=116 && k.Distance<165)
                        {
                            int side=k.Lateral>0?1:-1;
                            if(branch==0) branch=side;
                            ok &= side==branch && Mathf.Abs(k.Lateral)+.001f>=HillFork.Clearance(k.Distance);
                        }
                    }
                    bool flies=route.Flight && (route.Centre==0 || slot==0);
                    ok &= k.CompletedLaps==1 && (wet>40)==route.Water && (air>40)==flies;
                    ok &= !Active("Sunray") && !Active("BubbleTug") && !k.Gliding && !k.Submerged;
                    ok &= dives==(route.Water?1:0) && surfaces==dives;
                    ok &= opens==(flies?1:0);
                    if(route.Flight) ok &= lands==opens;
                    int required=stage.number switch
                    {
                        1 or 3 or 8 or 11 => 2,
                        6 => slot==0?1:0,
                        7 => 3,
                        9 => slot==0?3:0,
                        5 => 0,
                        _ => 1
                    };
                    if(slot==0)
                    {
                        ok &= k.RouteRewards>=required;
                        if(stage.number==8) ok &= k.StarGates==5;
                    }
                    // Both bot lanes now perform tricks. The outer lane avoids
                    // the optional jump ramps, but shares the wide lips and ledges.
                    int expectedLandings=stage.number==10 ? 3 : flies || (slot==0 && stage.Jump.Active) ? 1 : 0;
                    ok &= k.CleanLandings==expectedLandings;
                    ok &= k.Falls==0; // Neither normal lane should need a propeller rescue.
                    ok &= k.Shortcuts==(stage.Cut.Chooses(slot)?1:0);
                    if(k.course.HasFork)
                    {
                        ok &= branch==(slot==0?1:-1);
                        if(branch==1) high++;
                        if(branch==-1) low++;
                    }
                    var line=FormattableString.Invariant($"{id},{rider+1},{kart+1},{slot},{k.CompletedLaps},{seconds:F2},{wet*dt:F2},{air*dt:F2},{k.TargetsReached},{k.RouteRewards},{k.CleanLandings},{k.StarGates},{k.CourseHits},{branch},{k.Shortcuts},{k.Falls}");
                    k.ResetRun();
                    ok &= k.Falls==0 && k.Shortcuts==0 && k.TrailMarks==0 && k.RouteRewards==0 && k.TargetsReached==0 && k.CleanLandings==0 && k.StarGates==0;
                    if(rider==0 && kart==0 && slot==0)
                    {
                        foreach(bool dive in new[]{true,false})
                        {
                            if(!(dive?route.Water:route.Flight)) continue;
                            k.ResetRun();
                            for(int j=0;j<4400 && !(dive?k.Submerged:k.Gliding);j++) k.Drive(steer(k),dt);
                            ok &= dive?k.Submerged:k.Gliding;
                            for(int j=0;j<38;j++) k.Drive(steer(k),dt);
                            VerifyRemote(k,dive);
                            k.ResetRun();
                            ok &= !k.Submerged && !k.Gliding && !Active("Sunray") && !Active("BubbleTug");
                        }
                    }
                    if(!ok) { issues++; Debug.LogWarning("TRIAL ERROR "+line); }
                    report.AppendLine(line+","+(ok?"1":"0"));
                    count++;
                    Object.DestroyImmediate(k.gameObject);
                }
                Debug.Log($"TRIAL {id} passed={count-issues}/{count} deck={high} lane={low}");
                fails+=issues;
                totals+=count;
            }
        }
        finally
        {
            File.WriteAllText(folder+"/matrix.csv",report.ToString());
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
        if(fails>0) throw new InvalidOperationException($"Route trials {fails} failures out of {totals}");
        Debug.Log($"TRIALS PASSED {totals}");
    }
}
