using System.Collections.Generic;
using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Courses
{
    // The path is world-space. Only height and boundaries follow the road.
    // Every peer advances the same number of short steps since the host launch.
    public sealed class SasumataFlight
    {
        public const int Hz = 90, MaxBounces = 4;
        public const float Speed = 39f, Life = 5f, Reach = 1.23f;
        public readonly int Id, Owner, Driver;
        public readonly float Start;
        public Vector3 Position { get; private set; }
        public Vector3 Direction { get; private set; }
        public int Bounces { get; private set; }
        public int Steps { get; private set; }
        public float Age => Steps / (float)Hz;
        public bool Returned => Bounces > 0 && Age >= .2f;
        internal Transform visual;
        readonly Course03Track course;
        int segment;
        float station, lateral;

        static Vector3 Right(Course03Track track, float at) =>
            Vector3.Cross(Vector3.up, track.Forward(at)).normalized;

        public SasumataFlight(Course03Track track, int id, int owner, int driver, float distance, float lane, float heading, float time)
        {
            course = track;
            Id = id; Owner = owner; Driver = driver; Start = time;
            station = Mathf.Repeat(distance, track.Length);
            lateral = lane;
            segment = Mathf.FloorToInt(station * track.Count / track.Length) % track.Count;
            Direction = Quaternion.Euler(0,heading,0) * Vector3.forward;
            Vector3 p = track.Sample(station) + Right(track,station) * lane;
            p.y = track.SurfaceHeight(station,lane) + .76f;
            Position = p;
        }

        public bool Step()
        {
            if (++Steps > Hz * Life) return false;
            Vector3 p = Position + Direction * (Speed / Hz);
            float s = course.Project(p,segment,out segment,out float x);
            float raw = x;
            if (course.HasFork && HillFork.Active(s)) x = HillFork.KeepSide(s,x,lateral);
            var cut = course.Tour ? course.Tour.Cut : default;
            if (cut.Divided(s)) x = cut.Contain(s,x,station,lateral);

            float edge = course.HasLedges ? course.HalfWidth(s)-.42f :
                course.Fenced(s) ? Course03Drive.FencedLimit+.27f : Course03Drive.OffRoadLimit;
            if (cut.Inside(s,x)) edge = Mathf.Max(edge,cut.Centre(s)+cut.Half-.25f);
            if (Mathf.Abs(x) > edge)
            {
                if (course.FallsEnabled && CourseDrop.Open(course.CourseId,s,x < 0 ? -1 : 1)) return false;
                x = Mathf.Clamp(x,-edge,edge);
            }

            if (Mathf.Abs(raw-x) > .0001f)
            {
                Vector3 normal = Right(course,s) * Mathf.Sign(raw-x);
                float into = Vector3.Dot(Direction,normal);
                // A narrowing lane can move a rail over a shot that's already
                // leaving the rail. Push clear without a second reflection.
                if (into > 0f)
                {
                    if (++Bounces > MaxBounces) return false;
                    Direction = Vector3.Reflect(Direction,normal);
                    if (into < .13f) Direction = (Direction - normal * (.13f-into)).normalized;
                }
                x -= Mathf.Sign(raw-x) * .055f;
                p = course.Sample(s) + Right(course,s) * x;
            }
            float ground = course.SurfaceHeight(s,x);
            if (Mathf.Abs(ground - course.SurfaceHeight(station,lateral)) > 2f) return false;
            p.y = ground + .69f + .24f * Mathf.Sin(Mathf.Clamp01(Age/.33f)*Mathf.PI);
            station = s; lateral = x;
            Position = p;
            return true;
        }

        // First contact along this segment, including head-on passes and a return to the thrower.
        public float Contact(int slot, Vector3 kartPosition, Vector3 from)
        {
            if (slot == Owner && !Returned) return float.PositiveInfinity;
            Vector3 d = Position - from, delta = kartPosition + Vector3.up * .6f - from;
            float t = Mathf.Clamp01(Vector3.Dot(delta,d) / Mathf.Max(.00001f,d.sqrMagnitude));
            return (delta-d*t).sqrMagnitude <= Reach*Reach ? t : float.PositiveInfinity;
        }
    }

    public partial class Course03Items
    {
        readonly List<SasumataFlight> flights = new List<SasumataFlight>();
        int nextThrow;
        public int SasumataCount => flights.Count;
        float ThrowClock => externalClock ? now : Time.time;

        public int ThrowSasumata(int owner, int driver, float station, float lane, float heading, bool backwards)
        {
            int id = ++nextThrow;
            SpawnSasumata(id,owner,driver,station,lane,heading+(backwards ? 180f : 0),ThrowClock);
            return id;
        }

        public void SpawnSasumata(int id, int owner, int driver, float station, float lane, float heading, float start)
        {
            if (!course || course.Length <= 0 || flights.Exists(f => f.Id == id)) return;
            var flight = new SasumataFlight(course,id,owner,driver,station,lane,heading,start);
            if (Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var prefab = SasumataModels.ForDriver(driver);
                if (prefab)
                {
                    var pivot = new GameObject("Sasumata " + id).transform;
                    pivot.SetParent(transform,false);
                    pivot.position = flight.Position;
                    var model = Instantiate(prefab,pivot,false).transform;
                    model.localRotation = Quaternion.Euler(-90,0,0);
                    model.localPosition = Vector3.forward * .73f;
                    pivot.localScale = Vector3.one * 1.15f;
                    flight.visual = pivot;
                    PoseThrow(flight);
                }
            }
            flights.Add(flight);
        }

        static void PoseThrow(SasumataFlight flight)
        {
            float a = flight.Age;
            var spin = Quaternion.Euler(15 + 7*Mathf.Sin(a*13),a*735,9);
            flight.visual.SetPositionAndRotation(flight.Position,Quaternion.LookRotation(flight.Direction)*spin);
        }

        static bool HitOffline(SasumataFlight flight, Vector3 from)
        {
            Course03Drive victim = null;
            float nearest = float.PositiveInfinity;
            foreach (var body in KartField.All)
            {
                if (!(body is Course03Drive kart) || kart.Protected || kart.frozen) continue;
                float t = flight.Contact(kart.raceSlot,kart.Position,from);
                if (t < nearest) { nearest = t; victim = kart; }
            }
            if (!victim) return false;
            victim.TakeHit(Course03Hit.Sasumata);
            return true;
        }

        void FlySasumatas()
        {
            for (int i = flights.Count-1; i >= 0; i--)
            {
                var f = flights[i];
                float age = ThrowClock - f.Start;
                int until = Mathf.FloorToInt(age*SasumataFlight.Hz);
                if (until <= f.Steps) continue;
                bool gone = age > SasumataFlight.Life + .25f;
                Color color = SasumataModels.Tint(f.Driver);
                while (!gone && f.Steps < until)
                {
                    Vector3 from = f.Position;
                    int count = f.Bounces;
                    if (!f.Step()) { gone = true; break; }
                    if (count != f.Bounces)
                    {
                        Course03Fx.Burst(f.Position,color,9,3f,.22f,.31f,1.2f,5f);
                        if (f.visual) Audio.KartAudio.PlaySfxWorld(Audio.KartAudio.Clips?.kartBump, f.Position, .44f, 1.35f);
                    }
                    gone = net != null ? net.CheckSasumata(f,from) : HitOffline(f,from);
                    if (!gone && f.visual && f.Steps % 3 == 0 && f.Steps >= until-3)
                        Course03Fx.Emit(f.Position,Vector3.up*.28f,color,.28f,.17f,.9f);
                }
                if (gone) RemoveThrowAt(i,true);
                else if (f.visual) PoseThrow(f);
            }
        }

        public bool SasumataApproaching(int slot, Vector3 player, out float distance)
        {
            distance = float.PositiveInfinity;
            foreach (var f in flights)
            {
                if (f.Owner == slot && !f.Returned) continue;
                Vector3 delta = player + Vector3.up*.6f - f.Position;
                float ahead = Vector3.Dot(delta,f.Direction);
                if (ahead <= 0 || ahead >= 24 || (delta-f.Direction*ahead).sqrMagnitude > 6.25f) continue;
                distance = Mathf.Min(distance,ahead);
            }
            return distance < float.PositiveInfinity;
        }

        public void RemoveSasumata(int id)
        {
            for (int i = 0; i < flights.Count; i++)
                if (flights[i].Id == id) { RemoveThrowAt(i,true); return; }
        }

        void RemoveThrowAt(int i, bool pop)
        {
            var f = flights[i];
            if (f.visual) Destroy(f.visual.gameObject);
            if (pop) Course03Fx.Burst(f.Position,SasumataModels.Tint(f.Driver),14,4.2f,.35f,.38f,1.8f,7f);
            flights.RemoveAt(i);
        }

        void ClearSasumatas()
        {
            for (int i = flights.Count-1; i>=0; i--) RemoveThrowAt(i,false);
        }
    }
}
