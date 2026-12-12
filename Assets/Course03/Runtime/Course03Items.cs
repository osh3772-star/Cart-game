using System.Collections.Generic;
using UnityEngine;

namespace KartUnity.Courses
{
    public enum Course03Item { None, Dash, Bubble, Honey }

    // Online races route item decisions through the host (KartUnity.Online.OnlineRace implements this).
    public interface ICourse03ItemNet
    {
        void ClaimPod(Course03Drive kart, int pod);                                // a kart touched a visible pod
        void RequestHoney(Course03Drive kart, float station, float lateral);       // a kart used Honey
        void ReportHoneyHit(Course03Drive kart, int puddle, bool blocked);         // a kart drove into a puddle
    }

    // Item pods (star candies) across the road, honey puddles dropped on it, and the pick-up / hit rules.
    // Pods vanish when collected and come back after a few seconds. Offline the karts decide everything here;
    // online (net set) the host decides pods and puddles and every peer applies the same results.
    public class Course03Items : MonoBehaviour
    {
        public Course03Track course;
        public Mesh honeyMesh;
        public Material material;
        public float respawnSeconds = 4f;
        public const float PodReach = 1.7f, HoneyRadius = 1.75f;
        [System.NonSerialized] public float now;            // race clock
        [System.NonSerialized] public bool externalClock;   // online: the race sets `now` from the host clock
        public ICourse03ItemNet net;

        [System.Serializable]
        public class Pod { public Transform visual; public float station, lateral, hiddenUntil; [System.NonSerialized] public float claimLock; }
        public List<Pod> pods = new List<Pod>();

        public class Puddle { public int id; public Transform visual; public float station, lateral, armedAt; }
        readonly List<Puddle> puddles = new List<Puddle>();
        int nextPuddle = 1;
        public int PuddleCount => puddles.Count;
        public IEnumerable<Puddle> Puddles => puddles;

        void Update()
        {
            float t = Time.time;
            foreach (var pod in pods)
            {
                bool shown = now >= pod.hiddenUntil;
                if (pod.visual.gameObject.activeSelf != shown) pod.visual.gameObject.SetActive(shown);
                if (!shown) continue;
                Vector3 basePos = PodPosition(pod);
                pod.visual.position = basePos + Vector3.up * (.18f * Mathf.Sin(t * 2.2f + pod.lateral));
                pod.visual.rotation = Quaternion.Euler(18f * Mathf.Sin(t * 1.3f + pod.station), t * 70f + pod.lateral * 40f, 0);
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

        // Offline: a kart collects every visible pod within reach. Returns how many it touched.
        public int Collect(float station, float lateral, float time)
        {
            int touched = 0;
            foreach (var pod in pods)
            {
                if (time < pod.hiddenUntil) continue;
                if (Gap(station, pod.station) < PodReach && Mathf.Abs(lateral - pod.lateral) < PodReach) { pod.hiddenUntil = time + respawnSeconds; touched++; }
            }
            return touched;
        }

        public void HidePod(int index, float until) { if (index >= 0 && index < pods.Count) pods[index].hiddenUntil = until; }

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
            if (puddles.Count > 6) { Destroy(puddles[0].visual.gameObject); puddles.RemoveAt(0); }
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

        public void ClearHazards()
        {
            foreach (var p in puddles) if (p.visual) Destroy(p.visual.gameObject);
            puddles.Clear();
            foreach (var pod in pods) { pod.hiddenUntil = 0f; pod.claimLock = 0f; }
        }
    }
}
