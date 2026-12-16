using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KartUnity.Game
{
    public static class TimeTrial
    {
        // Cumulative 60 Hz ticks from a standing start. Loaded once, keyed by
        // stable course ID, independent of the order in the menu.
        static readonly int[,] GoldTicks = new int[12,10];
        static bool loaded;
        static void LoadTargets()
        {
            if (loaded) return;
            var source = Resources.Load<TextAsset>("TrialTimes");
            if (!source) { Debug.LogError("Missing TrialTimes. Run RouteTrials.BakeMedals."); return; }
            foreach (string row in source.text.Split('\n'))
            {
                var fields = row.Split(',');
                if (fields.Length != 10) continue;
                int n = Number(fields[0]);
                if (n == 0) continue;
                for (int i = 1; i <= 9; i++)
                    if (int.TryParse(fields[i], out int ticks)) GoldTicks[n,i] = ticks;
            }
            loaded = true;
        }

        public enum Medal { None, Bronze, Silver, Gold }

        public static int Number(string course)
        {
            if (course == null || course.Length != 8 || !course.StartsWith("course", StringComparison.Ordinal)) return 0;
            int n = (course[6] - '0') * 10 + course[7] - '0';
            return n >= 1 && n < GoldTicks.GetLength(0) && course[6] >= '0' && course[6] <= '9' && course[7] >= '0' && course[7] <= '9' ? n : 0;
        }

        public static float Target(string course, int laps, Medal medal)
        {
            int n = Number(course);
            if (n == 0 || laps < 1 || laps > 9 || medal == Medal.None) return 0f;
            LoadTargets();
            // Convert 60 Hz ticks straight to the displayed centiseconds. For
            // example, a 38.7 s reference has a bronze cutoff of 44.505 s.
            // Avoid computing that half-centisecond twice in floating point.
            int percent = medal == Medal.Gold ? 100 : medal == Medal.Silver ? 106 : 115;
            int cutoff = (GoldTicks[n,laps] * percent + 30) / 60;
            return cutoff / 100f;
        }

        public static Medal Award(string course, int laps, float seconds)
        {
            if (!(seconds > 0)) return Medal.None;
            // Compare at the same precision as the displayed times.
            for (Medal m = Medal.Gold; m >= Medal.Bronze; m--)
            {
                float t = Target(course, laps, m);
                if (t > 0 && GameUi.Centiseconds(seconds) <= GameUi.Centiseconds(t)) return m;
            }
            return Medal.None;
        }

        public static string Label(Medal medal) => medal switch
        {
            Medal.Gold => GameLoc.T("금", "金"),
            Medal.Silver => GameLoc.T("은", "銀"),
            Medal.Bronze => GameLoc.T("동", "銅"),
            _ => GameLoc.T("메달 도전", "メダル挑戦")
        };

        public static string Targets(string course, int laps)
        {
            string Time(Medal m) => Label(m) + "  " + GameUi.Time(Target(course, laps, m));
            return Time(Medal.Gold) + "     " + Time(Medal.Silver) + "     " + Time(Medal.Bronze);
        }

        public static bool ShowGhost
        {
            get => PlayerPrefs.GetInt("kart.trial.ghost", 1) != 0;
            set { PlayerPrefs.SetInt("kart.trial.ghost", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        static string Key(string course, int laps) => $"kart.trial.best.{course}.{laps}";
        public static float Best(string course, int laps) => PlayerPrefs.GetFloat(Key(course, laps), 0);
        static string PathFor(string course, int laps) =>
            Path.Combine(Application.persistentDataPath, "TimeTrials", $"track{Number(course):00}-{laps}.ghost");

        public static bool Record(string course, int laps, float seconds, TrialTape tape, out bool savedGhost)
        {
            savedGhost = false;
            float best = Best(course,laps);
            if (Number(course) == 0 || laps < 1 || laps > 9 || !(seconds > 0 && seconds < float.MaxValue) || (best > 0 && best <= seconds))
                return false;
            PlayerPrefs.SetFloat(Key(course, laps), seconds);
            PlayerPrefs.Save();
            if (tape == null || tape.Duration != seconds) return true;
            string dest = PathFor(course, laps), tmp = dest + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using (var file = File.Create(tmp)) tape.Write(file,Number(course),laps);
                if (File.Exists(dest)) File.Replace(tmp, dest, null);
                else File.Move(tmp, dest);
                savedGhost = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            { Debug.LogWarning("Ghost save: " + e.Message); }
            return true;
        }

        public static TrialTape Load(string course, int laps)
        {
            float best = Best(course,laps);
            if (!ShowGhost || !(best > 0) || Number(course) == 0) return null;
            try
            {
                string path = PathFor(course, laps);
                if (!File.Exists(path)) return null;
                using (var file = File.OpenRead(path)) return TrialTape.Read(file,Number(course),laps,best);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            { Debug.LogWarning("Ghost load: " + e.Message); return null; }
        }
    }

    // A local visual trace. No simulation, race place, collision or network ownership.
    public sealed class TrialTape
    {
        const int Hz = 10, Magic = 0x3147544b, Limit = 3600;
        public readonly int Driver, Vehicle;
        public float Duration { get; private set; }
        public int Count => frames.Count;
        readonly List<Frame> frames = new List<Frame>(1024);
        float previousTime;
        Frame previous;
        bool invalid;

        public readonly struct Frame
        {
            public readonly Vector3 pos;
            public readonly Quaternion rotation;
            public readonly float speed, steer;
            public Frame(Vector3 pos, Quaternion rotation, float speed, float steer)
            { this.pos = pos; this.rotation = rotation; this.speed = speed; this.steer = steer; }
            public bool Valid => pos.sqrMagnitude < 1e8f && Mathf.Abs(Quaternion.Dot(rotation,rotation)-1) < .01f
                && Mathf.Abs(speed) < 80 && Mathf.Abs(steer) <= 1.01f;
            public static Frame Blend(Frame a, Frame b, float t) => new Frame(Vector3.Lerp(a.pos,b.pos,t),
                Quaternion.Slerp(a.rotation,b.rotation,t),Mathf.Lerp(a.speed,b.speed,t),Mathf.Lerp(a.steer,b.steer,t));
        }

        public TrialTape(int driver, int vehicle, Frame initial)
        {
            Driver = driver; Vehicle = vehicle;
            frames.Add(previous = initial);
            invalid = !initial.Valid;
        }

        public void Sample(float time, Frame frame, bool finish)
        {
            if (invalid || Duration > 0) return;
            if (!(time >= previousTime && time <= Limit) || !frame.Valid) { invalid = true; return; }
            while (frames.Count / (float)Hz <= time)
            {
                float t = frames.Count / (float)Hz;
                frames.Add(Frame.Blend(previous,frame,Mathf.InverseLerp(previousTime,time,t)));
            }
            previousTime = time;
            previous = frame;
            if (!finish || time <= 0) return;
            if ((frames.Count - 1)/(float)Hz < time) frames.Add(frame);
            else frames[frames.Count-1] = frame;
            Duration = time;
        }

        public Frame At(float clock)
        {
            if (clock <= 0 || Duration <= 0) return frames[0];
            if (clock >= Duration) return frames[frames.Count-1];
            int i = Mathf.Clamp(Mathf.FloorToInt(clock * Hz),0,frames.Count-2);
            float end = i == frames.Count - 2 ? Duration : (i+1)/(float)Hz;
            return Frame.Blend(frames[i],frames[i+1],Mathf.InverseLerp(i/(float)Hz,end,clock));
        }

        public void Write(Stream stream, int course, int laps)
        {
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                w.Write(Magic); w.Write(course); w.Write(laps); w.Write(Driver); w.Write(Vehicle);
                w.Write(Duration); w.Write(Count);
                foreach (var f in frames)
                {
                    w.Write(f.pos.x); w.Write(f.pos.y); w.Write(f.pos.z);
                    w.Write(f.rotation.x); w.Write(f.rotation.y); w.Write(f.rotation.z); w.Write(f.rotation.w);
                    w.Write(f.speed); w.Write(f.steer);
                }
            }
        }

        public static TrialTape Read(Stream stream, int course, int laps, float best)
        {
            if (stream.Length < 28 || !(best > 0 && best <= Limit)) return null;
            using (var r = new BinaryReader(stream,System.Text.Encoding.UTF8,true))
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != course || r.ReadInt32() != laps) return null;
                int driver = r.ReadInt32(), vehicle = r.ReadInt32();
                // A stale trace can survive a disk error. Never display it as a new record.
                if ((uint)driver >= KartRoster.DriverNames.Length || (uint)vehicle >= KartRoster.VehicleNames.Length || r.ReadSingle() != best) return null;
                int count = r.ReadInt32();
                if (count < 2 || count > Limit*Hz + 1 || stream.Length != 28L + count*36L ||
                    (count-2)/(float)Hz >= best || (count-1)/(float)Hz < best) return null;
                TrialTape tape = null;
                for (int i=0; i<count; i++)
                {
                    var p = new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    var q = new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    var frame = new Frame(p,q,r.ReadSingle(),r.ReadSingle());
                    if (!frame.Valid) return null;
                    if (i == 0) tape = new TrialTape(driver,vehicle,frame) { Duration = best };
                    else tape.frames.Add(frame);
                }
                return tape;
            }
        }
    }
}
