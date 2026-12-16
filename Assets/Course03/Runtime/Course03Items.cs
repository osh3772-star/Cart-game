using System.Collections.Generic;
using UnityEngine;

namespace KartUnity.Courses
{
    // Dash: speed burst. Bubble: shield against one hit. Honey: sticky puddle dropped behind.
    // Balloon: water balloon that chases the kart just ahead. Rocket: 4 s of speed that rams karts aside, immune to hits.
    // Cloud: a rain cloud over every kart ahead (3 s slow). TripleDash: three dashes.
    public enum Course03Item { None, Dash, Bubble, Honey, Balloon, Rocket, Cloud, TripleDash, Sasumata }

    // What hit a kart (Course03Drive.TakeHit). A bubble shield blocks one hit; a rocket is immune to all of them.
    public enum Course03Hit { Honey, Balloon, Rocket, Cloud, Sasumata }

    // Online races route item decisions through the host (KartUnity.Online.OnlineRace implements this).
    public interface ICourse03ItemNet
    {
        void ClaimPod(Course03Drive kart, int pod);                                // a kart touched a visible pod
        void RequestHoney(Course03Drive kart, float station, float lateral);       // a kart used Honey
        void ReportHoneyHit(Course03Drive kart, int puddle, bool blocked);         // a kart drove into a puddle
        void RequestBalloon(Course03Drive kart, float station, float lateral);     // a kart threw a water balloon
        void ReportBalloonHit(Course03Drive kart, int balloon);                    // a balloon burst on a kart
        void RequestSasumata(Course03Drive kart, bool backwards);
        bool CheckSasumata(SasumataFlight flight, Vector3 from);
        void RequestCloud(Course03Drive kart);                                     // a kart sent a rain cloud ahead
    }

    // Item pods across the road, honey puddles dropped on it, and the pick-up / hit rules.
    // Pods vanish when collected and come back after a few seconds. Offline the karts decide everything here;
    // online (net set) the host decides pods and puddles and every peer applies the same results.
    public partial class Course03Items : MonoBehaviour
    {
        public Course03Track course;
        public Mesh honeyMesh;
        public Material material;
        public float respawnSeconds = 4f;
        public const float PodReach = 1.7f, HoneyRadius = 1.75f;
        public const int MaxHoneyPuddles = 1;
        [System.NonSerialized] public float now;            // race clock
        [System.NonSerialized] public bool externalClock;   // online: the race sets `now` from the host clock
        public ICourse03ItemNet net;

        [System.Serializable]
        public class Pod { public Transform visual; public float station, lateral, hiddenUntil; [System.NonSerialized] public float claimLock, shownSince, gleamNext; [System.NonSerialized] public Vector3 baseScale; [System.NonSerialized] public Transform shade; }
        public List<Pod> pods = new List<Pod>();

        public class Puddle { public int id; public Transform visual; public float station, lateral, armedAt; }
        readonly List<Puddle> puddles = new List<Puddle>();
        int nextPuddle = 1;
        public int PuddleCount => puddles.Count;
        public IEnumerable<Puddle> Puddles => puddles;

        // Water balloons: they fly along the road faster than any kart, drift to the target's lane and home in on it
        // for the last few metres. Every peer flies them from the same start (host clock); the kart that gets hit
        // decides the hit on its own PC.
        public class Balloon { public int id, shooter, target; public float station, lateral, launchedAt; public Vector3 position; public bool homing; public Transform visual; }
        readonly List<Balloon> balloons = new List<Balloon>();
        int nextBalloon = 1;
        public Mesh balloonMesh;
        public Material balloonMaterial;
        public const float BalloonSpeed = 38f, BalloonLife = 9f, BalloonReach = 1.35f;
        public int BalloonCount => balloons.Count;
        public IEnumerable<Vector3> BalloonPositions { get { foreach (var b in balloons) yield return b.position; } }

        // Reports the nearest homing water balloon currently chasing `raceSlot` (for HUD rear-threat warning!).
        public bool HasBalloonTargeting(int raceSlot, Vector3 myPos, out float distMetres)
        {
            distMetres = float.PositiveInfinity;
            if (raceSlot < 0) return false;
            bool found = false;
            foreach (var b in balloons)
            {
                if (b.target != raceSlot) continue;
                float d = Vector3.Distance(b.position, myPos);
                if (d < distMetres) { distMetres = d; found = true; }
            }
            return found;
        }

        // Item odds by progress gap to the leader (percent of course length):
        // band A g<5, B 5<=g<12, C 12<=g<25, D g>=25. Each band column sums to 100.
        static readonly Course03Item[] Pool = { Course03Item.Dash, Course03Item.Bubble, Course03Item.Honey, Course03Item.Balloon, Course03Item.TripleDash, Course03Item.Cloud, Course03Item.Rocket, Course03Item.Sasumata };
        static readonly float[,] BandOdds =
        {   // A, B, C, D
            { 10, 25, 30, 20 },   // Dash
            { 30, 20, 10,  5 },   // Bubble
            { 20, 10,  5,  2 },   // Honey
            { 20, 30, 35, 30 },   // Balloon
            {  0,  0,  5, 20 },   // TripleDash
            {  5,  5,  5,  5 },   // Cloud
            {  0,  0,  5, 15 },   // Rocket
            { 15, 10,  5,  3 },   // Sasumata (from Honey's old share)
        };

        public static int BandIndex(float gapPercent)
        {
            if (gapPercent < 5f) return 0;
            if (gapPercent < 12f) return 1;
            if (gapPercent < 25f) return 2;
            return 3;
        }

        public static float Weight(Course03Item item, int band)
        {
            int i = System.Array.IndexOf(Pool, item);
            if (i < 0) return 0f;
            band = Mathf.Clamp(band, 0, 3);
            return BandOdds[i, band];
        }

        // Host grant records (online): a Rocket the host granted but no relayed state has shown yet.
        // Set by OnlineRace; null offline.
        public static System.Func<bool> RocketGrantHeld;

        // At most one Rocket (rainbow star-candy) may exist on the field, held or active.
        public static bool RocketFielded()
        {
            foreach (var body in KartField.All)
            {
                if (body == null) continue;
                if (body.Rocket) return true;
                if (body is Course03Drive drive && (drive.CurrentItem == Course03Item.Rocket || drive.ReserveItem == Course03Item.Rocket
                    || drive.PendingItem == Course03Item.Rocket || drive.PendingReserveItem == Course03Item.Rocket)) return true;
                // A remote kart's held/rolling fields are self-reported in its state packets:
                // the host stores and relays the item bytes unvalidated, so trusting them here
                // let one modified client pin RocketFielded forever and suppress Rocket grants
                // for every player. Remote holds count through the host grant record below
                // (the same ownership evidence CPU takeover adopts from), and a remote active
                // Rocket still counts via body.Rocket above, whose FxRocket bit the host
                // validates before relaying.
            }
            // A just-granted remote Rocket is invisible above until the client's next state packet
            // (~RTT + tick): the host grant record closes that window so no second Rocket is rolled.
            if (RocketGrantHeld != null && RocketGrantHeld()) return true;
            return false;
        }

        public static Course03Item Roll(float gapPercent, System.Random dice, Course03Item exclude = Course03Item.None, bool allowSasumata = true)
        {
            int band = BandIndex(gapPercent);
            // Both grant paths measure distance to the furthest kart. Exact ties share the lead.
            float Odds(Course03Item item)
            {
                if (gapPercent == 0f && (item == Course03Item.Balloon || item == Course03Item.Cloud)) return 0;
                // In mixed-version rooms keep the full original distribution.
                if (!allowSasumata && item == Course03Item.Sasumata) return 0;
                if (!allowSasumata && item == Course03Item.Honey) return Weight(item,band) + Weight(Course03Item.Sasumata,band);
                return Weight(item, band);
            }
            float total = 0f;
            foreach (var item in Pool) total += item == exclude ? 0f : Odds(item);
            if (total <= 0f)
            {
                exclude = Course03Item.None;
                foreach (var item in Pool) total += Odds(item);
            }
            double pick = dice.NextDouble() * total;
            Course03Item result = Course03Item.Dash;
            bool picked = false;
            foreach (var item in Pool)
            {
                pick -= item == exclude ? 0f : Odds(item);
                if (pick < 0) { result = item; picked = true; break; }
            }
            if (!picked)
            {
                foreach (var item in Pool) if (item != exclude) { result = item; break; }
            }
            if (result == Course03Item.Rocket && RocketFielded())
            {
                if (exclude != Course03Item.Dash) return Course03Item.Dash;
                // Dash is the excluded previous grant: use the same first-non-excluded
                // fallback as the !picked path, skipping Rocket while one is fielded.
                foreach (var item in Pool)
                    if (item != exclude && item != Course03Item.Rocket) { result = item; break; }
            }
            return result;
        }

        static readonly Color[] PodBurstColors =
        {
            new Color(1f, .86f, .34f),   // warm gold
            new Color(.42f, .92f, .86f), // cheerful mint
            new Color(1f, .62f, .80f),   // flower pink
            new Color(.62f, .88f, 1f),   // sky blue
        };

        void PodPickupBurst(Pod pod)
        {
            if (!Application.isPlaying || !course || !Course03Fx.material) return;
            Vector3 center = PodPosition(pod);
            // Multi-layered storybook konpeito starburst: colorful pastel sparks + expanding shockwave ring + rising star fountain
            for (int i = 0; i < 4; i++)
                Course03Fx.Burst(center, PodBurstColors[i], 5, 5.6f, .46f, .54f, 2.8f, 7.5f);
            const int ringDots = 16;
            for (int i = 0; i < ringDots; i++)
            {
                float a = i * (Mathf.PI * 2f / ringDots);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Course03Fx.Emit(center + radial * 0.25f, radial * 6.2f + Vector3.up * 1.25f,
                    PodBurstColors[i % PodBurstColors.Length], .40f, .42f, 1.5f);
            }
            for (int j = 0; j < 6; j++)
            {
                float a = j * (Mathf.PI / 3f);
                Vector3 off = new Vector3(Mathf.Cos(a) * 0.35f, j * 0.16f, Mathf.Sin(a) * 0.35f);
                Course03Fx.Emit(center + off, Vector3.up * (3.2f + j * 0.35f), Color.white, .28f, .46f, 0.5f);
            }
        }

        void Update()
        {
            FlyBalloons();
            FlySasumatas();
            PosePickups(externalClock ? now : Time.time);
        }

        // Set the footprint on the banked lane once, after the stage's side
        // routes are mounted. It stays level with the road as the bag turns.
        internal void PlacePickupShadows(TourStage stage)
        {
            if (!stage.tyreFootprint || !stage.tyreShade) return;
            var paint = new MaterialPropertyBlock();
            paint.SetFloat("_Hover", 1);
            foreach (var pod in pods)
            {
                if (pod.shade) continue;
                var go = new GameObject("Parcel shade", typeof(MeshFilter), typeof(MeshRenderer));
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = stage.tyreShade;
                r.SetPropertyBlock(paint);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.GetComponent<MeshFilter>().sharedMesh = stage.tyreFootprint;
                pod.shade = go.transform;
                pod.shade.SetParent(transform, false);
                Vector3 normal = course.SurfaceNormal(pod.station, pod.lateral);
                Vector3 along = Vector3.ProjectOnPlane(course.Forward(pod.station), normal);
                pod.shade.SetPositionAndRotation(PodPosition(pod) - Vector3.up * (1.05f - .083f),
                    Quaternion.LookRotation(along, normal));
            }
        }

        // Drive only the artwork. The host still owns availability and the
        // existing respawn deadline. Repeated packets cannot restart the pop.
        public void PosePickups(float t)
        {
            foreach (var pod in pods)
            {
                if (!pod.visual) continue;
                if (pod.baseScale == Vector3.zero) pod.baseScale = pod.visual.localScale;
                bool shown = now >= pod.hiddenUntil;
                if (pod.visual.gameObject.activeSelf != shown)
                {
                    pod.visual.gameObject.SetActive(shown);
                    if (shown) pod.shownSince = t;
                }
                if (pod.shade && pod.shade.gameObject.activeSelf != shown) pod.shade.gameObject.SetActive(shown);
                if (!shown) continue;
                // Keep the bow or the stamp facing approaching racers. Use a
                // bounded turn instead of showing the blank back at pickup.
                float phase = pod.station * .082f + pod.lateral * .45f;
                float bob = Mathf.Sin(t * 2.35f + phase);
                Vector3 pos = PodPosition(pod) + Vector3.up * (.07f + .126f * bob);
                Vector3 along = Vector3.ProjectOnPlane(course.Forward(pod.station), Vector3.up);
                var swivel = Quaternion.Euler(-5f + 3f * bob, 191f + 22f * Mathf.Sin(1.29f * t + phase),
                    6f * Mathf.Sin(t * 2.05f + phase));
                pod.visual.SetPositionAndRotation(pos, Quaternion.LookRotation(along) * swivel);
                float age = now - pod.hiddenUntil;
                pod.visual.localScale = pod.hiddenUntil > 0f && age < .44f
                    ? ItemBoxes.ItemBox.EvaluateChiikawaPopScale(Mathf.Max(.035f, age / .44f))
                    : Vector3.one;
                if (pod.shade)
                {
                    float spread = (.67f - .046f * bob) * pod.visual.localScale.x;
                    pod.shade.localScale = new Vector3(spread, 1, spread * .75f);
                }
                // Subtle pastel ambient glimmer so item pods sparkle invitingly down the track
                if (Application.isPlaying && Course03Fx.material && t >= pod.gleamNext)
                {
                    pod.gleamNext = t + Random.Range(.65f, 1.25f);
                    Course03Fx.Emit(pod.visual.position + Random.insideUnitSphere * .45f, Vector3.up * .75f,
                        PodBurstColors[Random.Range(0, PodBurstColors.Length)], .18f, .42f, -.3f);
                }
            }
        }

        public Vector3 PodPosition(Pod pod)
        {
            Vector3 right = Vector3.Cross(Vector3.up, course.Forward(pod.station)).normalized;
            Vector3 p = course.Sample(pod.station) + right * pod.lateral;
            p.y = course.SurfaceHeight(pod.station, pod.lateral) + 1.05f;
            return p;
        }

        float Gap(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a * 360f / course.Length, b * 360f / course.Length)) * course.Length / 360f;

        public bool PodVisible(int index, float time) => index >= 0 && index < pods.Count && time >= pods[index].hiddenUntil;

        // Visible pods within reach of a kart that this peer has not just asked for (online claims).
        public List<int> Touch(float station, float lateral, float time)
        {
            var hits = new List<int>();
            for (int i = 0; i < pods.Count; i++)
            {
                var pod = pods[i];
                if (time < pod.hiddenUntil || time < pod.claimLock) continue;
                if (Gap(station, pod.station) < PodReach && Mathf.Abs(lateral - pod.lateral) < PodReach) { pod.claimLock = time + .6f; hits.Add(i); }
            }
            return hits;
        }

        // Offline: a kart collects visible pods within reach, at most maxPods of them.
        // Returns how many it touched (and hid). Callers that roll one item per touched pod
        // pass their free-slot count so a pod is never hidden without a roll.
        public int Collect(float station, float lateral, float time, int maxPods = int.MaxValue)
        {
            int touched = 0;
            foreach (var pod in pods)
            {
                if (touched >= maxPods) break;
                if (time < pod.hiddenUntil) continue;
                if (Gap(station, pod.station) < PodReach && Mathf.Abs(lateral - pod.lateral) < PodReach)
                {
                    pod.hiddenUntil = time + respawnSeconds;
                    PodPickupBurst(pod);
                    touched++;
                }
            }
            return touched;
        }

        public void HidePod(int index, float until)
        {
            if (index < 0 || index >= pods.Count) return;
            bool wasVisible = now >= pods[index].hiddenUntil && until > now;
            pods[index].hiddenUntil = until;
            if (wasVisible) PodPickupBurst(pods[index]);
        }

        // Offline drop; returns the new puddle id.
        public int DropHoney(float station, float lateral, float time)
        {
            int id = nextPuddle++;
            SpawnHoney(id, station, lateral, time + .6f);
            return id;
        }

        public void SpawnHoney(int id, float station, float lateral, float armedAt)
        {
            if (puddles.Exists(p => p.id == id)) return;
            nextPuddle = Mathf.Max(nextPuddle, id + 1);
            var go = new GameObject("Honey puddle " + id, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = honeyMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector3 right = Vector3.Cross(Vector3.up, course.Forward(station)).normalized;
            Vector3 p = course.Sample(station) + right * lateral; p.y = course.SurfaceHeight(station, lateral) + .005f;
            go.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, course.SurfaceNormal(station, lateral)) * Quaternion.Euler(0, station * 37f, 0));
            puddles.Add(new Puddle { id = id, visual = go.transform, station = station, lateral = lateral, armedAt = armedAt });
            if (puddles.Count > MaxHoneyPuddles) { Destroy(puddles[0].visual.gameObject); puddles.RemoveAt(0); }
        }

        public void RemoveHoney(int id)
        {
            int i = puddles.FindIndex(p => p.id == id);
            if (i < 0) return;
            if (puddles[i].visual) Destroy(puddles[i].visual.gameObject);
            puddles.RemoveAt(i);
        }

        // Id of the armed puddle the kart drove into (removed here), or -1.
        public int HitHoneyId(float station, float lateral, float time)
        {
            for (int i = 0; i < puddles.Count; i++)
            {
                var p = puddles[i];
                if (time < p.armedAt) continue;
                float ds = Gap(station, p.station);
                if (ds * ds + (lateral - p.lateral) * (lateral - p.lateral) > HoneyRadius * HoneyRadius) continue;
                int id = p.id;
                Destroy(p.visual.gameObject); puddles.RemoveAt(i);
                return id;
            }
            return -1;
        }

        public bool HitHoney(float station, float lateral, float time) => HitHoneyId(station, lateral, time) >= 0;

        // ------------------------------------------------------------------ water balloons
        public int LaunchBalloon(int shooter, int target, float station, float lateral, float time)
        {
            int id = nextBalloon++;
            SpawnBalloon(id, shooter, target, station, lateral, time);
            return id;
        }

        public void SpawnBalloon(int id, int shooter, int target, float station, float lateral, float launchedAt)
        {
            if (balloons.Exists(b => b.id == id)) return;
            nextBalloon = Mathf.Max(nextBalloon, id + 1);
            var b = new Balloon { id = id, shooter = shooter, target = target, station = station, lateral = lateral, launchedAt = launchedAt };
            b.position = BalloonTrackPoint(station, lateral, 0f);
            if (balloonMesh && balloonMaterial)
            {
                var go = new GameObject("Water balloon " + id, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = balloonMesh;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = balloonMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.localScale = Vector3.one * .48f;
                go.transform.position = b.position;
                b.visual = go.transform;
            }
            balloons.Add(b);
        }

        Vector3 BalloonTrackPoint(float station, float lateral, float age)
        {
            Vector3 right = Vector3.Cross(Vector3.up, course.Forward(station)).normalized;
            Vector3 p = course.Sample(station) + right * lateral;
            p.y = course.SurfaceHeight(station, lateral) + .75f + .12f * Mathf.Sin(age * 9f);
            return p;
        }

        void FlyBalloons()
        {
            float dt = Time.deltaTime;
            for (int i = balloons.Count - 1; i >= 0; i--)
            {
                var b = balloons[i];
                float age = now - b.launchedAt;
                if (age > BalloonLife) { Pop(b, false); balloons.RemoveAt(i); continue; }
                if (age < 0f) continue;
                var target = b.target >= 0 ? KartField.Slot(b.target) : null;
                if (target != null && !b.homing)
                {
                    float gap = Mathf.DeltaAngle((b.station + BalloonSpeed * age) * 360f / course.Length, target.Station * 360f / course.Length) * course.Length / 360f;
                    if (gap < 8f && gap > -4f) b.homing = true;
                    else b.lateral = Mathf.MoveTowards(b.lateral, Mathf.Clamp(target.Side, -6f, 6f), 3.5f * dt);
                }
                if (b.homing && target != null) b.position = Vector3.MoveTowards(b.position, target.Position + Vector3.up * .6f, (BalloonSpeed + 6f) * dt);
                else b.position = BalloonTrackPoint(b.station + BalloonSpeed * age, b.lateral, age);
                if (b.visual)
                {
                    b.visual.position = b.position;
                    float wobble = 1f + .08f * Mathf.Sin(age * 14f);
                    b.visual.localScale = new Vector3(.48f * wobble, .48f / wobble, .48f * wobble);
                }
                if (dt > 0f && Random.value < .5f) Course03Fx.Emit(b.position + Random.insideUnitSphere * .2f, Vector3.up * .4f, new Color(.55f, .8f, 1f), .22f, .3f, 2f);
            }
        }

        void Pop(Balloon b, bool hit)
        {
            if (b.visual) Destroy(b.visual.gameObject);
            Course03Fx.Burst(b.position, new Color(.5f, .78f, 1f), hit ? 22 : 10, hit ? 6f : 3.5f, .42f, .55f, 2.5f, 9f);
        }

        // Id of a balloon (not thrown by `slot`) that reached the kart at `position`, removed here, or -1.
        public int HitBalloon(int slot, Vector3 position)
        {
            for (int i = 0; i < balloons.Count; i++)
            {
                var b = balloons[i];
                if (b.shooter == slot && now - b.launchedAt < 3f) continue;   // never your own throw, unless it came round again
                if (now < b.launchedAt) continue;
                if ((b.position - (position + Vector3.up * .6f)).sqrMagnitude > BalloonReach * BalloonReach) continue;
                Pop(b, true); balloons.RemoveAt(i);
                return b.id;
            }
            return -1;
        }

        // The live balloon with this id, or null (host-side hit plausibility checks).
        public Balloon GetBalloon(int id)
        {
            foreach (var b in balloons) if (b.id == id) return b;
            return null;
        }

        public void RemoveBalloon(int id)
        {
            int i = balloons.FindIndex(b => b.id == id);
            if (i < 0) return;
            Pop(balloons[i], true); balloons.RemoveAt(i);
        }

        public void ClearHazards()
        {
            ClearSasumatas();
            foreach (var b in balloons) if (b.visual) Destroy(b.visual.gameObject);
            balloons.Clear();
            foreach (var p in puddles) if (p.visual) Destroy(p.visual.gameObject);
            puddles.Clear();
            foreach (var pod in pods) { pod.hiddenUntil = 0f; pod.claimLock = 0f; }
        }
    }
}
