using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Online;
using KartUnity.Game;
using Object = UnityEngine.Object;

// Headless check on every launch profile and forest drop. The race bot
// drives while the audit injects TriggerJumpTrick at chosen moments.
//   1. No input: every takeoff is found, no trick happens.
//   2. Flat road: an input every 0.31 s whenever no takeoff is near: no trick (and the drive does not change).
//   3. Window: an input at -0.25 / -0.10 / +0.05 / +0.30 / +0.45 s around each takeoff; a trick happens exactly when the
//      input is inside [-0.15, +0.35] s and the kart is still in the air; a landed trick gives the 0.8 s landing boost.
//   4. Pose: during a trick only `body` turns; after it, body localRotation / localPosition / localScale are bit-for-bit
//      the rest pose, for every vehicle.
//   5. Phone: Course03PhonePad passes a shake on only at or above shakeThreshold, once per shake, and a swipe once.
// Run: Unity -batchmode -projectPath . -executeMethod TrickAudit.Run -quit   (report in Builds/TrickAudit/report.txt)
public static class TrickAudit
{
    const string Folder = "Builds/TrickAudit";
    const float Dt = 1f / 60f;
    static readonly StringBuilder report = new StringBuilder();
    static int failures;

    static void Check(bool ok, string what)
    {
        string line = (ok ? "ok   " : "FAIL ") + what;
        report.AppendLine(line);
        if (!ok) { failures++; Debug.LogError("TRICK_AUDIT " + line); }
    }

    public static void Run()
    {
        bool pass = RunChecks();
        if (Application.isBatchMode) EditorApplication.Exit(pass ? 0 : 1);
    }

    public static bool RunChecks()
    {
        Directory.CreateDirectory(Folder);
        report.Clear(); failures = 0;
        try
        {
            PhoneGestures();
            foreach (int n in new[] { 1, 3, 4, 5, 6, 7, 8, 9, 10, 11 }) Course(n);
        }
        catch (System.Exception e) { failures++; report.AppendLine("FAIL exception " + e); Debug.LogException(e); }
        report.AppendLine(failures == 0 ? "TRICK_AUDIT_PASS" : $"TRICK_AUDIT_FAIL {failures}");
        File.WriteAllText(Folder + "/report.txt", report.ToString());
        Debug.Log(report.ToString());
        return failures == 0;
    }

    static void PhoneGestures()
    {
        report.AppendLine("== phone gestures");
        var pad = new GameObject("Trick audit pad").AddComponent<Course03PhonePad>();
        typeof(Course03PhonePad).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pad, null);
        Vector2 d;
        pad.Handle(1, "{\"type\":\"input\",\"steer\":0,\"shk\":0,\"shkG\":0,\"flick\":0,\"flickX\":0,\"seq\":1}");
        Check(!pad.TakeTrickGesture(1, 2f, out d), "nothing yet");
        pad.Handle(1, "{\"type\":\"input\",\"shk\":1,\"shkG\":1.5,\"shkX\":1,\"shkY\":0,\"flick\":0,\"seq\":2}");
        Check(!pad.TakeTrickGesture(1, 2f, out d), "shake 1.5 G under a 2 G threshold is ignored");
        pad.Handle(1, "{\"type\":\"input\",\"shk\":1,\"shkG\":2.3,\"shkX\":1,\"shkY\":0,\"flick\":0,\"seq\":3}");
        Check(pad.TakeTrickGesture(1, 2f, out d) && d.x > .9f, "same shake rising to 2.3 G counts, direction right");
        Check(!pad.TakeTrickGesture(1, 2f, out d), "and only once");
        pad.Handle(1, "{\"type\":\"input\",\"shk\":2,\"shkG\":1.9,\"shkX\":-1,\"shkY\":0,\"flick\":0,\"seq\":4}");
        Check(pad.TakeTrickGesture(1, 1.8f, out d) && d.x < -.9f, "a 1.9 G shake left counts with a 1.8 G threshold");
        pad.Handle(1, "{\"type\":\"input\",\"shk\":2,\"shkG\":1.9,\"flick\":1,\"flickX\":-0.2,\"seq\":5}");
        Check(pad.TakeTrickGesture(1, 2f, out d) && d.y > .9f, "swipe up counts");
        Check(!pad.TakeTrickGesture(1, 2f, out d), "swipe only once");
        pad.Handle(1, "{\"type\":\"input\",\"shk\":0,\"shkG\":0,\"flick\":0,\"seq\":1}");   // phone reloaded: counters restart
        pad.Handle(1, "{\"type\":\"input\",\"shk\":1,\"shkG\":2.4,\"shkX\":0,\"shkY\":1,\"flick\":0,\"seq\":2}");
        Check(pad.TakeTrickGesture(1, 2f, out d) && d.y > .9f, "after a reload the restarted shake ids still count");
        Object.DestroyImmediate(pad.gameObject);
    }

    struct Flight { public float takeoff, landing; }

    static void Course(int n)
    {
        string id = n < 10 ? "course0" + n : "course" + n;
        report.AppendLine("== " + id);
        EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
        var race = Object.FindFirstObjectByType<OnlineRace>();
        var track = race.course;
        TourStage.Mount(track);
        var pilot = typeof(OnlineRace).GetMethod("Autopilot", BindingFlags.Instance | BindingFlags.NonPublic);
        // Use the racing line that actually takes the launch. DriveLap mutes
        // all drift presses, including the CPU's, before applying the input.
        var bot = (System.Func<Course03Drive, KartSlotInput>)pilot.Invoke(race, new object[] { 0, 19f });

        CheckRemote(race, track, bot);

        // 1. No input.
        var k = Spawn(race, track, 0);
        var flights = new List<Flight>();
        DriveLap(k, bot, null, flights, out _);
        Check(flights.Count > 0, $"{id}: takeoffs found: {flights.Count} ({Describe(flights)})");
        Check(k.Tricks == 0 && k.TrickInputs == 0 && k.CleanLandings == 0, $"{id}: no input, no trick");
        Object.DestroyImmediate(k.gameObject);

        // 2. Flat road (same vehicle, so the same drive unless a trick happened).
        k = Spawn(race, track, 0);
        var again = new List<Flight>();
        float nextShake = 0f;
        DriveLap(k, bot, kart =>
        {
            float t = kart.SimTime;
            bool near = flights.Exists(f => t > f.takeoff - .6f && t < f.landing + .2f);
            if (!kart.Airborne && !near && t >= nextShake) { kart.TriggerJumpTrick(new Vector2(t % 2 < 1 ? 1 : -1, 0)); nextShake = t + .31f; }
        }, again, out _);
        Check(k.TrickInputs > 40, $"{id}: flat-road inputs sent: {k.TrickInputs}");
        Check(k.Tricks == 0 && k.CleanLandings == 0, $"{id}: shaking on flat road starts no trick (tricks {k.Tricks})");
        Check(Describe(again) == Describe(flights), $"{id}: same takeoffs with the flat-road inputs");
        Object.DestroyImmediate(k.gameObject);

        // 3 + 4. Window and pose, at most 4 takeoffs, a different vehicle each run (each timed against its own drive).
        int run = 0;
        var timing = new Dictionary<int, List<Flight>> { [0] = flights };
        for (int i = 0; i < flights.Count && i < 4; i++)
        {
            foreach (float offset in new[] { -.25f, -.10f, .05f, .30f, .45f })
            {
                int vehicle = run++ % 8;
                if (!timing.TryGetValue(vehicle, out var own))
                {
                    var probe = Spawn(race, track, vehicle);
                    own = new List<Flight>();
                    DriveLap(probe, bot, null, own, out _);
                    Object.DestroyImmediate(probe.gameObject);
                    timing[vehicle] = own;
                }
                if (i >= own.Count)
                {
                    Check(false, $"{id} missing takeoff {i+1} for vehicle {vehicle+1}");
                    continue;
                }
                var f = own[i];
                float air = f.landing - f.takeoff;
                bool expect = offset >= -Course03Drive.TrickLead && offset <= Course03Drive.TrickLate && offset < air - Dt;
                k = Spawn(race, track, vehicle);
                bool sent = false;
                var seen = new List<Flight>();
                float spinAt = -1f, worstRoot = 0f;
                DriveLap(k, bot, kart =>
                {
                    if (!sent && kart.SimTime >= f.takeoff + offset) { sent = true; kart.TriggerJumpTrick(new Vector2(offset < 0 ? -1 : offset > .2f ? 1 : 0, 1)); }
                    if (kart.TrickKind != 0 && spinAt < 0) spinAt = kart.SimTime;
                    worstRoot = Mathf.Max(worstRoot, (kart.transform.localScale - Vector3.one).sqrMagnitude);
                }, seen, out float stop, i, 1.2f);
                bool tricked = k.Tricks == 1;
                string tag = $"{id} vehicle {vehicle + 1} takeoff {i + 1} (air {air:0.00}s) input {offset:+0.00;-0.00}s";
                Check(tricked == expect && k.Tricks <= 1, $"{tag}: trick {(tricked ? "yes" : "no")}, expected {(expect ? "yes" : "no")}");
                if (expect)
                {
                    Check(k.CleanLandings == 1, $"{tag}: landed, landing boost given");
                    Check(spinAt >= 0, $"{tag}: body spun");
                }
                Check(worstRoot == 0f, $"{tag}: kart root scale untouched");
                Check(k.TrickKind == 0 && k.TrickTurn == Quaternion.identity && k.TrickScale == Vector3.one, $"{tag}: trick pose finished");
                Pose(k, tag);
                Object.DestroyImmediate(k.gameObject);
            }
        }

        // Landing boost length: input right at the first takeoff, read the boost on the landing step.
        if (flights.Count == 0) return;
        k = Spawn(race, track, 3);
        float boostAtLanding = -1f;
        bool fired = false;
        k.TrickLanded += kart => boostAtLanding = kart.BoostTime;
        DriveLap(k, bot, kart => { if (!fired && kart.Airborne) { fired = true; kart.TriggerJumpTrick(Vector2.up); } }, new List<Flight>(), out _, 0, .3f);
        Check(boostAtLanding >= Course03Drive.LandingBoostSeconds - .001f, $"{id}: landing boost {boostAtLanding:0.00}s (needs {Course03Drive.LandingBoostSeconds}s)");
        Object.DestroyImmediate(k.gameObject);
    }

    delegate void WritePacket(ref FastBufferWriter writer, KartNetState state);
    delegate KartNetState ReadPacket(ref FastBufferReader reader);

    // Use the actual 30 Hz wire codec, including a deliberately dropped pose.
    // Compare only the trick transform. Road pitch and net prediction are independent.
    static void CheckRemote(OnlineRace race, Course03Track track, System.Func<Course03Drive,KartSlotInput> pilot)
    {
        var capture=typeof(OnlineRace).GetMethod("Capture",BindingFlags.NonPublic|BindingFlags.Instance);
        const BindingFlags methods=BindingFlags.NonPublic|BindingFlags.Static;
        var write=typeof(OnlineRace).GetMethod("WriteState",methods).CreateDelegate(typeof(WritePacket)) as WritePacket;
        var read=typeof(OnlineRace).GetMethod("ReadState",methods).CreateDelegate(typeof(ReadPacket)) as ReadPacket;
        var peer=new GameObject("Remote trick inspection").AddComponent<RemoteKart>();
        peer.course=track;
        peer.body=new GameObject("Body").transform;
        peer.body.SetParent(peer.transform,false);
        typeof(RemoteKart).GetMethod("Awake",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(peer,null);
        var kart=Spawn(race,track,1);
        bool sawWing=false,stable=true,contact=false,fired=false;
        float start=-1,turnError=0,wrongScale=0;
        int phases=0,packets=0;
        for(int tick=0;tick<6200 && kart.CompletedLaps==0;tick++)
        {
            var input=pilot(kart);
            input.drift=false;
            if(start>0 && !fired && kart.SimTime-start>=.29f)
            {
                fired=true;
                kart.TriggerJumpTrick(Vector2.left);
            }
            kart.Drive(input,Dt);
            if(kart.Airborne && start<0) start=kart.SimTime;
            if(start<0) continue;
            if(tick%2!=0) continue;
            if(packets++==12) continue;
            var state=(KartNetState)capture.Invoke(race,new object[]{0,kart,(double)kart.SimTime});
            var writer=new FastBufferWriter(128,Allocator.Temp);
            write(ref writer,state);
            var reader=new FastBufferReader(writer,Allocator.Temp);
            KartNetState received=read(ref reader);
            bool exact=reader.Position==writer.Length && state.fx==received.fx && state.posePhase==received.posePhase;
            reader.Dispose();
            writer.Dispose();
            if(!exact) throw new System.Exception("Trick phase lost in transmission");
            peer.Push(received);
            peer.Show(received.time+RemoteKart.Delay,2*Dt);
            var expected=kart.TrickTurn*Quaternion.Euler(0,kart.SlideAngle,0);
            turnError=Mathf.Max(turnError,Quaternion.Angle(expected,peer.body.localRotation));
            wrongScale=Mathf.Max(wrongScale,(peer.body.localScale-kart.TrickScale).magnitude);
            if(kart.TrickKind==2)
            {
                phases++;
                if(kart.Gliding)
                {
                    sawWing=true;
                    var wing=SkyTideRig.Equipment(kart.body,"Sunray(Clone)");
                    var other=SkyTideRig.Equipment(peer.body,"Sunray(Clone)");
                    stable &= wing && other && !wing.IsChildOf(kart.body) && !other.IsChildOf(peer.body)
                        && Vector3.Dot(wing.up,kart.transform.up)>.95f && Vector3.Dot(other.up,peer.transform.up)>.95f;
                }
            }
            if(!kart.Airborne && fired)
            {
                contact=kart.CleanLandings==1 && !received.HasFx(KartNetState.FxTrick);
                break;
            }
        }
        string id=track.CourseId;
        Check(phases>=2 && contact && turnError<2.25f && wrongScale<.016f,
            $"{id} remote touchdown phases={phases} rotationError={turnError:F2} scaleError={wrongScale:F4} grounded={contact}");
        if(track.Tour.Travel.Flight) Check(sawWing && stable,id+" local and remote wings stay upright during barrel roll");
        Object.DestroyImmediate(peer.gameObject);
        Object.DestroyImmediate(kart.gameObject);
    }

    static string Describe(List<Flight> flights) => string.Join(", ", flights.ConvertAll(f => $"{f.takeoff:0.00}-{f.landing:0.00}"));

    // Pose after the trick: exactly the rest pose (the bot does not drift and nothing hit the kart, so nothing else moves it).
    static void Pose(Course03Drive k, string tag)
    {
        var b = k.body;
        Quaternion r = b.localRotation, rest = k.BodyRestRotation;
        bool rotation = r.x == rest.x && r.y == rest.y && r.z == rest.z && r.w == rest.w;
        bool scale = b.localScale == k.BodyRestScale && b.localScale.x == k.BodyRestScale.x && b.localScale.y == k.BodyRestScale.y && b.localScale.z == k.BodyRestScale.z;
        Vector3 p = b.localPosition, home = k.BodyRestPosition;
        bool position = p.x == home.x && p.y == home.y && p.z == home.z;
        Check(rotation && scale && position, $"{tag}: body back to rest exactly (rotation {Fmt(r.eulerAngles)} rest {Fmt(rest.eulerAngles)}, scale {Fmt(b.localScale)} rest {Fmt(k.BodyRestScale)}, position {(position ? "rest" : Fmt(p - home))})");
    }

    static string Fmt(Vector3 v) => $"({v.x:0.######},{v.y:0.######},{v.z:0.######})";

    // Drives until the lap is done, or until `stopAfter` s after the landing of takeoff `until` (when given).
    static void DriveLap(Course03Drive k, System.Func<Course03Drive, KartSlotInput> bot, System.Action<Course03Drive> each,
        List<Flight> flights, out float stopped, int until = -1, float stopAfter = 0f)
    {
        bool air = false;
        float end = float.MaxValue;
        stopped = 0f;
        for (int i = 0; i < 6000 && k.CompletedLaps == 0 && k.SimTime < end; i++)
        {
            each?.Invoke(k);
            var input = bot(k);
            input.drift = false;   // trick inputs come only from the audit
            k.Drive(input, Dt);
            if (k.Airborne && !air) flights.Add(new Flight { takeoff = k.SimTime });
            if (!k.Airborne && air)
            {
                if (k.TrickKind != 0 || k.TrickTurn != Quaternion.identity)
                    throw new System.InvalidOperationException("A rotation survived wheel contact at " + k.Distance);
                var f = flights[flights.Count - 1]; f.landing = k.SimTime; flights[flights.Count - 1] = f;
                if (flights.Count - 1 == until) end = k.SimTime + stopAfter;
            }
            air = k.Airborne;
        }
        stopped = k.SimTime;
    }

    static Course03Drive Spawn(OnlineRace race, Course03Track track, int vehicle)
    {
        var k = new GameObject("Trick audit").AddComponent<Course03Drive>();
        k.course = track;
        k.wheels = k.frontSteering = new Transform[0];
        k.spawn = track.transform.Find("Grid/P1");
        k.cameraFloor = race.cameraFloor;
        k.humanInput = false;
        var skin = race.catalog.Spawn(vehicle % 4, vehicle, k.transform);
        k.body = skin.transform;
        k.visualTick = skin.Tick;
        KartRoster.Apply(k, vehicle % 4, vehicle);
        typeof(Course03Drive).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(k, null);
        return k;
    }
}
