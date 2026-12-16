using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor.SceneManagement;
using KartUnity.Game;
using KartUnity.Courses;
using KartUnity.Online;
using Object = UnityEngine.Object;

// Repeat the same start, stop, steering pulse, spin-out and rolling-item
// inputs on the first straight. Use the real vehicle stats, camera and shell.
public static class KartFeelAudit
{
    const string Folder = "Builds/Handling";
    static readonly MethodInfo Awake = typeof(Course03Drive).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
    static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Handling: " + label);
    }

    static Course03Drive Create(OnlineRace race,int driver,int vehicle)
    {
        var k=new GameObject("Response car").AddComponent<Course03Drive>();
        k.course=race.course;
        k.wheels=k.frontSteering=Array.Empty<Transform>();
        k.spawn=k.course.transform.Find("Grid/P1");
        k.chaseCamera=race.chaseCamera;
        k.cameraFloor=race.cameraFloor;
        k.humanInput=k.showHud=false;
        var rig=race.catalog.Spawn(driver,vehicle,k.transform);
        k.body=rig.transform;
        k.visualTick=rig.Tick;
        KartRoster.Apply(k,driver,vehicle);
        Awake.Invoke(k,null);
        return k;
    }

    static void Place(Course03Drive k,float speed,float station=12,float lane=0,float angle=0)
    {
        k.ResetRun();
        var t=k.course;
        Vector3 f=t.Forward(station),pos=t.Sample(station)+Vector3.Cross(Vector3.up,f).normalized*lane;
        pos.y=t.SurfaceHeight(station,lane)+.015f;
        k.Adopt(pos,Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg+angle,speed,station,0,true,1);
        k.UpdateCamera(1);
    }

    static KartSlotInput Key(float axis) => new KartSlotInput {throttle=1,steer=axis,digitalSteer=true};

    // Integrate the straight-line speed bonus after releasing each tier, including coast-down.
    static void TurboCurve(Course03Drive k, float dt)
    {
        var charge = typeof(Course03Drive).GetField("driftCharge", Private);
        var remaining = typeof(Course03Drive).GetField("boostRemaining", Private);
        var accelerate = typeof(Course03Drive).GetMethod("Accelerate", Private);
        float previous = 0;
        foreach (float threshold in new[] { .8f, 1.6f, 2.6f })
        {
            Place(k,k.topSpeed);
            k.Drive(new KartSlotInput { throttle=1, steer=1, drift=true },dt);
            charge.SetValue(k,threshold);
            k.Drive(1,0,dt);
            Check(k.MiniBoostCount == 1,"missing release bonus");
            float extra = (k.Speed-k.topSpeed)*dt;
            float left = (float)remaining.GetValue(k);
            for (int step=0; step*dt<3f; step++)
            {
                left = Mathf.Max(0,left-dt);
                remaining.SetValue(k,left);
                accelerate.Invoke(k,new object[]{1f,false,k.Boosting ? k.BoostCap : k.topSpeed,k.acceleration,dt});
                extra += (k.Speed-k.topSpeed)*dt;
            }
            Check(extra/threshold>previous,"turbo efficiency at "+threshold);
            previous=extra/threshold;
        }
    }

    // Isolate the award on a flat straight and integrate extra distance through coast-down.
    static void ChallengeBoost(Course03Drive k, float dt, float seconds)
    {
        Place(k,k.topSpeed);
        typeof(Course03Drive).GetMethod("Award",Private).Invoke(k,new object[]{"",Color.white,seconds,6f});
        var remaining = typeof(Course03Drive).GetField("boostRemaining",Private);
        var accelerate = typeof(Course03Drive).GetMethod("Accelerate",Private);
        float extra = 0;
        for (int i=0; i*dt < 4; i++)
        {
            remaining.SetValue(k,Mathf.Max(0,k.BoostTime-dt));
            accelerate.Invoke(k,new object[]{1f,false,k.Boosting ? k.BoostCap : k.topSpeed,k.acceleration,dt});
            extra += (k.Speed-k.topSpeed)*dt;
        }
        Check(extra/k.topSpeed >= .55f && k.BoostCap < 38f,"challenge reward "+extra/k.topSpeed);
        Debug.Log($"CHALLENGE {seconds:F2}s benefit={extra/k.topSpeed:F3}s cap={k.BoostCap:F2}");
    }

    // Weight has both upsides and downsides in contact. Compare the four monotone stats
    // at their authored precision so round-off cannot hide a tied component.
    static void Roster()
    {
        int count = KartRoster.DriverNames.Length * KartRoster.VehicleNames.Length;
        var stats = new int[count,4];
        for (int i=0; i<count; i++)
        {
            var s = KartRoster.For(i/KartRoster.VehicleNames.Length,i%KartRoster.VehicleNames.Length);
            Check(s.steering >= .93999f && s.topSpeed + 10f < 38f,"course clearance or speed limit "+i);
            stats[i,0] = Mathf.RoundToInt(s.topSpeed * 100);
            stats[i,1] = Mathf.RoundToInt(s.acceleration * 100);
            stats[i,2] = Mathf.RoundToInt(s.steering * 100);
            stats[i,3] = Mathf.RoundToInt(s.driftGrip * 100);
        }
        int dominated = 0;
        for (int i=0; i<count; i++)
        for (int j=0; j<count; j++)
        {
            bool atLeast = true, better = false;
            for (int n=0; n<4; n++)
            {
                atLeast &= stats[j,n] >= stats[i,n];
                better |= stats[j,n] > stats[i,n];
            }
            if (atLeast && better) { dominated++; break; }
        }
        Debug.Log($"ROSTER {dominated}/{count} dominated");
        Check(dominated <= 3,"dominated combinations "+dominated);
    }

    static void Assist(Course03Drive k)
    {
        var seats = (bool[])typeof(GameSession).GetField("assist", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var original = (bool[])seats.Clone();
        try
        {
            k.humanInput = true;
            for (int seat = 0; seat < 4; seat++) seats[seat] = seat == 2;
            for (k.assistSeat = -1; k.assistSeat < 4; k.assistSeat++)
                Check(k.AssistEnabled == (k.assistSeat == 2), "seat assist " + k.assistSeat);
            k.assistSeat = 2;
            k.humanInput = false;
            Check(!k.AssistEnabled, "CPU takeover assist");
            k.humanInput = true;
            foreach (float side in new[] { -1f, 1f })
            {
                float Turn(float x, float steer, float station=12)
                {
                    Place(k, 18, station, x*side, 8*side);
                    float before=k.Heading;
                    k.Drive(1,steer*side,1f/60f);
                    return side * Mathf.DeltaAngle(before,k.Heading);
                }
                Check(Mathf.Abs(Turn(0,0)) < .001f && Turn(0,1)>1, "assist touched middle");
                Check(Turn(4.9f,0) < -.1f && Turn(4.9f,-1)<-1, "assist at verge");
                Check(Mathf.Abs(Turn(4.9f,0,71)) < .001f || side<0, "assist blocked shortcut");
            }
            Place(k,18);
            var drift=new KartSlotInput{throttle=1,steer=1,drift=true};
            k.Drive(drift,1f/60f);
            typeof(Course03Drive).GetMethod("ChargeDrift", Private).Invoke(k,new object[]{3f});
            Check(k.DriftTier==2 && k.DriftCharge==1.6f, "assist charge");
            k.Drive(1,0,1f/60f);
            Check(k.LastMiniTier==2 && k.MiniBoostCount==1, "assist release");
        }
        finally
        {
            Array.Copy(original,seats,4);
            k.assistSeat=-1;
            k.humanInput=false;
            Place(k,0);
        }
    }

    static void Profile(Course03Drive k,int rider,int vehicle,int hz,StringBuilder result)
    {
        float dt=1f/hz;
        if (rider == 0 && vehicle == 0)
        {
            TurboCurve(k,dt);
            ChallengeBoost(k,dt,Course03Drive.NearMissSeconds);
            ChallengeBoost(k,dt,Course03Drive.TripleLandingSeconds);
        }
        Place(k,0,12,Course03Drive.OffRoadLimit-.001f,65);
        for (int step=0; step<2*hz; step++) k.Drive(1,-1,dt);
        Check(k.Speed>2f && k.Lateral<Course03Drive.OffRoadLimit-1,"trapped at rail");

        Place(k,k.topSpeed);
        k.Drive(1,.15f,dt);
        Check(Mathf.Abs(k.Speed-k.topSpeed)<.001f,"small steering loss");
        k.Drive(1,1,dt);
        Check(k.Speed<k.topSpeed && k.SteeringLoss >= .05f,"full turn loss");
        k.Drive(new KartSlotInput { throttle=1, steer=1, drift=true },dt);
        float yaw = k.Heading;
        k.Drive(new KartSlotInput { throttle=1, steer=-1, drift=true },dt);
        Check(k.Drifting && k.SteeringLoss == 0 &&
              Mathf.Abs(Mathf.DeltaAngle(yaw,k.Heading)/(k.steering*dt)-15f) < .03f,"countersteer arc");
        Place(k,0);
        float start=0;
        while(k.Speed<10 && start<4){k.Drive(1,0,dt);start+=dt;}
        Place(k,20);
        float braking=0,distance=0;
        while(k.Speed>0 && braking<3)
        {
            var p=k.Position;
            k.Drive(-1,0,dt); braking+=dt;
            distance+=Vector3.Distance(k.Position,p);
        }
        Place(k,20);
        float baseAngle=k.Heading;
        void Hold(KartSlotInput input,float seconds)
        {
            while(seconds>.000001f){float step=Mathf.Min(dt,seconds);k.Drive(input,step);seconds-=step;}
        }
        Hold(Key(1),.05f);
        float tap=Mathf.DeltaAngle(baseAngle,k.Heading)/k.steering;
        Hold(Key(1),.12f);
        float sustained=k.SteerInput;
        Hold(Key(-1),1f/60);
        float counter=k.SteerInput;
        float release=k.Heading;
        Hold(Key(0),.08f);
        float after=Mathf.DeltaAngle(release,k.Heading);
        Place(k,15);
        k.GrantItem(Course03Item.TripleDash);
        Hold(default,1.05f);
        Hold(new KartSlotInput{item=true},.35f);
        int used=k.ItemsUsed;
        Place(k,15);
        k.TakeHit(Course03Hit.Balloon);
        float spinSnap=0;
        for(int i=0;i<hz*1.5f;i++)
        {
            var old=k.body.localRotation;
            k.Drive(0,0,dt);
            if(i>hz*1.1f)spinSnap=Mathf.Max(spinSnap,Quaternion.Angle(old,k.body.localRotation));
        }
        string id=$"driver={rider}, vehicle={vehicle}, {hz}Hz";
        Check(start<1.18f && start>.64f && distance>7 && distance<7.32f && braking<.76f,id+" start or braking");
        Check(tap>1.9f && tap<2.28f && Mathf.Abs(1-sustained)<.0001f && counter<-.57f && Mathf.Abs(after)<.001f,id+$" steering response tap={tap:R} held={sustained:R} counter={counter:R} released={after:R}");
        Check(used==1 && spinSnap<5f && !k.Spinning,id+" item or spin");
        Place(k,16);
        k.GrantItem(Course03Item.Dash);
        k.GrantItem(Course03Item.Bubble);
        Hold(default,1.05f);
        Hold(new KartSlotInput{item=true},.32f);
        Check(k.ItemsUsed==1 && k.CurrentItem==Course03Item.Bubble && k.ReserveItem==Course03Item.None &&
            !k.Rolling && !k.ReserveRolling && k.ShieldTime==0,id+" buffered press consumed reserve");
        Hold(default,.025f);
        Hold(new KartSlotInput{item=true},.03f);
        Check(k.ItemsUsed==2 && k.ShieldTime>0,id+" reserve unavailable after promotion");
        Place(k,.08f);
        Hold(new KartSlotInput{throttle=-1},.09f);
        Check(k.Speed==0,id+" immediate reverse");
        Hold(new KartSlotInput{throttle=-1},.09f);
        Check(k.Speed<-.4f,id+" no reverse");
        Place(k,1);
        Hold(new KartSlotInput{throttle=-1,stopOnly=true},.3f);
        Check(k.Speed==0,id+" brake with gas");
        Place(k,16);
        k.GrantItem(Course03Item.TripleDash);
        Hold(default,.9f);
        Hold(new KartSlotInput{item=true},.45f);
        Check(k.ItemsUsed==0 && k.DashCharges==3,id+" stale item press");
        Hold(default,.025f);
        Hold(new KartSlotInput{item=true},.3f);
        Check(k.ItemsUsed==1 && k.DashCharges==2,id+" held item repeat");
        Place(k,16);
        k.GrantItem(Course03Item.TripleDash);
        Hold(default,1.07f);
        Hold(new KartSlotInput{item=true},.012f);
        k.frozen=true;
        Hold(default,.2f);
        k.frozen=false;
        Check(k.ItemsUsed==0 && k.DashCharges==3,id+" frozen buffered item");
        Place(k,16);
        Hold(new KartSlotInput{throttle=1,steer=.25f},.01f);
        Check(k.SteerInput==.25f,id+" analogue steering ramp");
        Place(k,16);
        Hold(new KartSlotInput{throttle=1,steer=1,digitalSteer=true,drift=true},.08f);
        Check(k.Drifting && k.DriftCharge>0,id+" drift entry dead frame");
        k.TakeHit(Course03Hit.Honey);
        Hold(Key(-1),.12f);
        Check(!k.Drifting && k.DriftTier==0 && k.MiniBoostCount==0,id+" drift paid while spinning");
        result.AppendLine(FormattableString.Invariant($"{rider},{vehicle},{hz},{start:F5},{braking:F5},{distance:F4},{tap:F4},{sustained:F4},{counter:F4},{after:F4},{used},{spinSnap:F4}"));
    }

    // Optional stills for the side-by-side review. The editor doesn't advance
    // the shared play-mode particle pool, so these isolate pose and contact lines.
    public static void Review()
    {
        const int w=864,h=486;
        const string folder=Folder+"/Contact";
        Directory.CreateDirectory(folder);
        var previous=RenderTexture.active;
        var material=Course03Fx.material;
        var buffer=new RenderTexture(w,h,24) {antiAliasing=4,hideFlags=HideFlags.HideAndDontSave};
        var image=new Texture2D(w,h,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
        try
        {
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath("course01"));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            var stage=TourStage.Mount(race.course);
            var camera=race.chaseCamera;
            KartImpactFx.Prepare();
            Course03Fx.material=race.sparkMaterial;
            Check(Course03Fx.material,"spark shader binding");
            TourLens.Attach(camera,stage);
            camera.targetTexture=buffer;
            foreach(int vehicle in new[]{0,3,5})
            {
                var kart=Create(race,vehicle==0?0:vehicle==3?1:3,vehicle);
                var rig=kart.body.GetComponent<KartUnity.Garage.GarageRig>();
                rig.SetBodyColor(new Color32(240,137,119,255));
                foreach(KartContact type in Enum.GetValues(typeof(KartContact)))
                {
                    Place(kart,17,34);
                    BeginContact(kart,type,1);
                    for(int i=1;i<=14;i++)
                    {
                        kart.Drive(0,0,1/60f);
                        if(i!=6 && i!=14) continue;
                        stage.Pose(kart.SimTime);
                        kart.UpdateCamera(1);
                        if(i==6)
                        {
                            camera.transform.position=kart.transform.TransformPoint(2.5f,1.2f,-3.9f);
                            camera.transform.LookAt(kart.Position+Vector3.up*.79f);
                            camera.fieldOfView=33;
                        }
                        camera.Render();
                        RenderTexture.active=buffer;
                        image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                        RenderTexture.active=previous;
                        File.WriteAllBytes($"{folder}/{vehicle}-{(int)type}-{type}-{i:00}.jpg",image.EncodeToJPG(95));
                    }
                }
                Object.DestroyImmediate(kart.gameObject);
            }
            camera.targetTexture=null;
            Debug.Log("CONTACT REVIEW 60 stills");
        }
        finally
        {
            Course03Fx.material=material;
            RenderTexture.active=previous;
            Object.DestroyImmediate(buffer);
            Object.DestroyImmediate(image);
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }

    static void BeginContact(Course03Drive k,KartContact type,float side)
    {
        switch(type)
        {
            case KartContact.None: return;
            case KartContact.Honey: k.TakeHit(Course03Hit.Honey); break;
            case KartContact.Balloon: k.TakeHit(Course03Hit.Balloon); break;
            case KartContact.Ram: k.TakeHit(Course03Hit.Rocket); break;
            case KartContact.Cloud: k.TakeHit(Course03Hit.Cloud); break;
            case KartContact.Block:
                k.GiveItem(Course03Item.Bubble);
                k.UseItem();
                Check(!k.TakeHit(Course03Hit.Balloon) && !k.Spinning && k.ShieldBlocks==1,"shield consumption");
                break;
            case KartContact.Rock:
            case KartContact.Lantern:
                typeof(Course03Drive).GetMethod("HitProp",Private).Invoke(k,new object[]{type==KartContact.Lantern,side});
                break;
            default:
                typeof(Course03Drive).GetMethod("Contact",Private).Invoke(k,new object[]{type,side,1f});
                break;
        }
        Check(k.Impact.kind==type,"wrong reaction "+type);
    }

    static void Reactions(Course03Drive k,int rider,int vehicle)
    {
        var rig=k.body.GetComponent<KartUnity.Garage.GarageRig>();
        var pilot=rig.pilot.transform;
        k.ResetRun();
        // Measure only the added reaction. The UFO already bobs and pitches
        // in its normal rig tick, even when parked.
        var rest=rig.geometry.localPosition;
        var natural=rest;
        var orientation=rig.geometry.localRotation;
        if(rig.Hover) k.visualTick=(speed,turn,dtStep)=>{
            rig.Tick(speed,turn,dtStep);
            natural=rig.geometry.localPosition;
            orientation=rig.geometry.localRotation;
        };
        var neutral=pilot.localRotation;
        var seat=pilot.localPosition;
        var hubs=Array.ConvertAll(rig.Wheels,w => w.localPosition);
        var ground=Array.ConvertAll(rig.Wheels,w => k.body.InverseTransformPoint(w.position).y);
        const float dt=1/60f;
        foreach(KartContact type in Enum.GetValues(typeof(KartContact)))
        {
            if(type==KartContact.None) continue;
            string id=$"{rider}+{vehicle}/{type}";
            Place(k,17);
            var start=k.Position;
            var direction=k.transform.rotation;
            BeginContact(k,type,1);
            Check((k.Position-start).sqrMagnitude<1e-8f && Quaternion.Angle(direction,k.transform.rotation)<.1f,id+" moved collision body");
            float response=0,peak=0,lift=0,compression=0;
            for(int i=0;i<100;i++)
            {
                var before=k.body.localRotation;
                k.Drive(0,0,dt);
                response=Mathf.Max(response,Quaternion.Angle(neutral,pilot.localRotation));
                peak=Mathf.Max(peak,Quaternion.Angle(before,k.body.localRotation));
                lift=Mathf.Max(lift,rig.geometry.localPosition.y-natural.y);
                compression=Mathf.Min(compression,rig.geometry.localPosition.y-natural.y);
                if(type==KartContact.Ram) continue;
                for(int j=0;j<rig.Wheels.Length;j++)
                {
                    float offset=k.body.InverseTransformPoint(rig.Wheels[j].position).y-ground[j];
                    Check(Mathf.Abs(offset)<.017f,id+" tyre lift "+offset);
                }
            }
            Check(response>5 && response<40 && peak<26,id+$" angle={response} snap={peak}");
            if(type==KartContact.Ram) Check(lift>.18f && lift<.3f,id+" lift");
            if(type==KartContact.Balloon) Check(compression<-.04f,id+" compression");
            Check(k.Impact.kind==KartContact.None && !k.Spinning && Vector3.Distance(seat,pilot.localPosition)<.0001f
                && Quaternion.Angle(neutral,pilot.localRotation)<.1f,id+" unbalanced rider");
            Check(Quaternion.Angle(rig.geometry.localRotation,orientation)<.1f &&
                (rig.geometry.localPosition-natural).sqrMagnitude<1e-8f,id+" unbalanced suspension");
            for(int j=0;j<hubs.Length;j++) Check((rig.Wheels[j].localPosition-hubs[j]).sqrMagnitude<1e-8f,id+" hub drift");
        }
        Place(k,20);
        for(int i=0;i<9;i++) k.Drive(-1,1,dt);
        Check(Quaternion.Angle(neutral,pilot.localRotation)>5,"braking and steering lean");
        k.TakeHit(Course03Hit.Rocket);
        for(int i=0;i<5;i++) k.Drive(0,0,dt);
        k.ResetRun();
        Check(k.Impact.kind==KartContact.None && !k.Spinning && k.VisualYaw==0 &&
            Quaternion.Angle(neutral,pilot.localRotation)<.1f && (pilot.localPosition-seat).sqrMagnitude<1e-8f &&
            rig.Bank==0 && rig.geometry.localPosition==rest,"reset during impact");
    }

    delegate void WritePacket(ref FastBufferWriter writer,KartNetState state);
    delegate KartNetState ReadPacket(ref FastBufferReader reader);

    // Exercise the actual packet codec at 30 Hz. Lose the initial hit and
    // another packet in mid-spin. Inspect poses, including a 360-degree wrap.
    static void Network(OnlineRace race)
    {
        var capture=typeof(OnlineRace).GetMethod("Capture",Private);
        const BindingFlags methods=BindingFlags.NonPublic|BindingFlags.Static;
        var write=(WritePacket)typeof(OnlineRace).GetMethod("WriteState",methods).CreateDelegate(typeof(WritePacket));
        var read=(ReadPacket)typeof(OnlineRace).GetMethod("ReadState",methods).CreateDelegate(typeof(ReadPacket));
        var k=Create(race,0,0);
        var driver=k.body.GetComponent<KartUnity.Garage.GarageRig>().pilot.transform;
        float maxTurn=0,maxPose=0,maxGap=0;
        int packets=0;
        foreach(KartContact type in Enum.GetValues(typeof(KartContact)))
        {
            if(type==KartContact.None) continue;
            Place(k,17);
            var peer=new GameObject("Response remote").AddComponent<RemoteKart>();
            peer.course=k.course;
            peer.rig=race.catalog.Spawn(0,0,peer.transform);
            peer.body=peer.rig.transform;
            typeof(RemoteKart).GetMethod("Awake",Private).Invoke(peer,null);
            BeginContact(k,type,-1);
            double last=0;
            Quaternion missing=Quaternion.identity;
            for(int frame=1;frame<=100;frame++)
            {
                k.Drive(0,0,1/60f);
                if(frame%2!=0 || frame==2) continue;
                if(frame==16){missing=k.body.localRotation;continue;}
                double time=frame/60d;
                var state=(KartNetState)capture.Invoke(race,new object[]{0,k,time});
                KartNetState packet;
                var writer=new FastBufferWriter(128,Allocator.Temp);
                try
                {
                    write(ref writer,state);
                    var reader=new FastBufferReader(writer,Allocator.Temp);
                    try
                    {
                        packet=read(ref reader);
                        Check(reader.Position==writer.Length && packet.contact==k.Impact.Code &&
                            packet.contactPhase==k.Impact.Phase && packet.posture==(byte)k.Posture,"contact packet "+type);
                    }
                    finally{reader.Dispose();}
                }
                finally{writer.Dispose();}
                peer.Push(packet);
                packets++;
                if(frame==18)
                {
                    peer.Show((last+time)*.5+RemoteKart.Delay,1/30f);
                    maxGap=Mathf.Max(maxGap,Quaternion.Angle(peer.body.localRotation,missing));
                }
                peer.Show(time+RemoteKart.Delay,(float)(time-last));
                last=time;
                maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(peer.body.localRotation,k.body.localRotation));
                maxPose=Mathf.Max(maxPose,Quaternion.Angle(peer.rig.pilot.transform.localRotation,driver.localRotation));
            }
            Object.DestroyImmediate(peer.gameObject);
        }
        Object.DestroyImmediate(k.gameObject);
        string status=$"remote packets={packets} rotation={maxTurn:F2} rider={maxPose:F2} dropped={maxGap:F2}";
        Check(maxTurn<.1f && maxPose<1.3f && maxGap<1.5f,status);
        Debug.Log("CONTACT NETWORK "+status);
    }

    static void Controls()
    {
        Check(KartGamepad.Trigger(.099f)==0 && KartGamepad.Trigger(.96f)==1,"trigger span");
        Check(KartGamepad.Steering(new Vector2(.14f,.02f))==0 && KartGamepad.Steering(Vector2.right)==1,"stick dead zone");
        float prior=0;
        for(int i=1;i<=100;i++)
        {
            var point=new Vector2(i/100f,0);
            float x=KartGamepad.Steering(point);
            Check(x>=prior && x<=1 && Mathf.Abs(x+KartGamepad.Steering(-point))<.0001f,"stick curve");
            prior=x;
        }
        var pedal=new KartSlotInput();
        pedal.Pedals(1,.35f);
        Check(pedal.stopOnly && pedal.throttle==-.35f,"trigger overlap");
        var pad=new KartSlotInput {gamepad=2,steer=.84f,drift=true};
        var mixed=KartSlotInput.Merge(Key(0),pad);
        Check(!mixed.digitalSteer && mixed.gamepad==2 && mixed.drift && mixed.steer==pad.steer,"input source");
        Check(KartSlotInput.Merge(Key(1),new KartSlotInput{gamepad=1}).gamepad==0,"inactive controller");
        var server=new GameObject("Phone fixture").AddComponent<Course03PhonePad>();
        var type=typeof(Course03PhonePad);
        type.GetMethod("Awake",Private).Invoke(server,null);
        var claim=type.GetMethod("Claim",Private);
        var readPulse=type.GetMethod("TakePulse",Private);
        for(int slot=1;slot<=4;slot++)
            Check((int)claim.Invoke(server,new object[]{null,null})==slot,"phone slot "+slot);
        string Pulse(int slot) => (string)readPulse.Invoke(server,new object[]{slot});
        server.Handle(2,"{\"type\":\"input\",\"item\":true,\"drift\":true,\"steer\":1,\"digital\":true,\"brake\":true,\"accel\":true}");
        server.Handle(2,"{\"type\":\"input\",\"item\":false,\"drift\":false}");
        Check(server.ReadDrivingFrame(2,out var frame,out bool hop,out bool item) && hop && item &&
            !frame.drift && !frame.item && frame.digitalSteer && frame.stopOnly && frame.throttle==-1,"sub-frame taps");
        server.ReadDrivingFrame(2,out _,out hop,out item);
        Check(!hop && !item,"duplicate phone edges");
        server.ReadDrivingFrame(1,out frame,out hop,out item);
        Check(!hop && !item && !frame.Active,"slot crosstalk");
        server.Pulse(2,140,true,6);
        server.Pulse(2,15,false,1);
        var pulse=Pulse(2);
        Check(Pulse(1)==null && pulse.Contains("\"ms\":75") && pulse.Contains("\"echo\":true") && Pulse(2)==null,"pulse priority");
        server.Handle(2,"{\"type\":\"input\",\"item\":true,\"drift\":true,\"shk\":1,\"shkG\":3}");
        server.Pulse(2,40,true,2);
        server.Handle(2,"{\"type\":\"input\",\"cancel\":true}");
        server.ReadDrivingFrame(2,out frame,out hop,out item);
        Check(!hop && !item && !frame.Active && Pulse(2)==null &&
            !server.TakeTrickGesture(2,2f,out _),"phone blur kept an old gesture");
        Object.DestroyImmediate(server.gameObject);
        Debug.Log("PHONE INPUT 4 slots, short presses, cancellation, pulse isolation and control curves");
    }

    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    public static void Run()
    {
        Roster();
        var dice = new System.Random(456);
        foreach (float gap in new[] { 0f, .001f, 5f, 12f, 25f })
        {
            var counts = new int[256];
            for (int n = 0; n < 100000; n++) counts[(int)Course03Items.Roll(gap, dice)]++;
            foreach (Course03Item item in Enum.GetValues(typeof(Course03Item)))
            {
                float expected = Course03Items.Weight(item, Course03Items.BandIndex(gap));
                if (gap == 0f) expected = item == Course03Item.Balloon || item == Course03Item.Cloud ? 0 : expected / .75f;
                Check(expected == 0 ? counts[(int)item] == 0 : Mathf.Abs(counts[(int)item] / 1000f - expected) < 1f,
                    $"item odds {gap} {item}");
            }
        }
        Debug.Log("ITEM ODDS VERIFIED");
        Directory.CreateDirectory(Folder);
        var data=new StringBuilder("driver,vehicle,hz,zeroToTen,stopTime,stopMetres,tap50DegPerHandling,held170,counter16,releaseDeg,earlyItem,spinLast100MaxDeg\n");
        try
        {
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath("course01"));
            var race=Object.FindFirstObjectByType<OnlineRace>();
            TourStage.Mount(race.course);
            int count=0;
            for(int driver=0;driver<KartRoster.DriverNames.Length;driver++)for(int vehicle=0;vehicle<KartRoster.VehicleNames.Length;vehicle++)
            {
                var k=Create(race,driver,vehicle);
                foreach(int hz in new[]{30,60,120,144}) { Profile(k,driver,vehicle,hz,data); count++; }
                Reactions(k,driver,vehicle);
                if(driver==0 && vehicle==0) Assist(k);
                Object.DestroyImmediate(k.gameObject);
            }
            Network(race);
            Controls();
            Debug.Log("HANDLING VERIFIED "+count+" driving profiles and "+(count/4*9)+" impact poses");
        }
        finally
        {
            File.WriteAllText(Folder+"/handling.csv",data.ToString());
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }
}
