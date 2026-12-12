using System.Collections.Generic;
using UnityEngine;

namespace KartUnity.Online
{
    // One kart's state as sent 30 times a second by the PC that drives it. Time is on the host clock.
    public struct KartNetState
    {
        public byte slot;
        public double time;
        public Vector3 position;
        public float heading, speed, distance, lateral, slide;
        public byte laps, nextCheckpoint, flags;
        public sbyte steer;
        public const byte LapStarted = 1, Drifting = 2, Boosting = 16, Spinning = 32, Shield = 64;
        public int DriftTier => (flags >> 2) & 3;
        public bool Has(byte flag) => (flags & flag) != 0;
    }

    // A kart driven on another PC: shows the received states 100 ms late, interpolated, so it moves smoothly.
    // Late packets are bridged by extrapolating up to 0.2 s; large errors snap.
    public class RemoteKart : MonoBehaviour
    {
        public Transform body;
        public Transform bubble;
        public Transform[] wheels;
        public TextMesh nameTag;
        public KartUnity.Courses.Course03Track course;
        public KartUnity.Garage.GarageRig rig;
        public const double Delay = .1, MaxExtrapolation = .2;
        readonly List<KartNetState> buffer = new List<KartNetState>();
        Quaternion[] wheelRest;
        Quaternion bodyRest;
        float roll;
        public KartNetState Latest { get; private set; }
        public int Received { get; private set; }
        public double LargestGap { get; private set; }

        void Awake()
        {
            wheelRest = new Quaternion[wheels?.Length ?? 0];
            for (int i = 0; i < wheelRest.Length; i++) wheelRest[i] = wheels[i].localRotation;
            if (body) bodyRest = body.localRotation;
        }

        public void Push(KartNetState s)
        {
            if (buffer.Count > 0)
            {
                var last = buffer[buffer.Count - 1];
                if (s.time <= last.time) return;                       // out of order
                LargestGap = System.Math.Max(LargestGap, s.time - last.time);
            }
            buffer.Add(s); Latest = s; Received++;
            if (buffer.Count > 40) buffer.RemoveAt(0);
        }

        public void Show(double hostNow)
        {
            if (buffer.Count == 0) return;
            double t = hostNow - Delay;
            KartNetState a = buffer[0], b = buffer[0];
            float k = 0f;
            if (t <= buffer[0].time) a = b = buffer[0];
            else if (t >= buffer[buffer.Count - 1].time)
            {
                a = b = buffer[buffer.Count - 1];
                float ahead = (float)System.Math.Min(t - a.time, MaxExtrapolation);
                var p = a.position + Quaternion.Euler(0, a.heading, 0) * Vector3.forward * (a.speed * ahead);
                Apply(p, a.heading, a, Time.deltaTime);
                return;
            }
            else
            {
                for (int i = 1; i < buffer.Count; i++)
                    if (buffer[i].time >= t) { a = buffer[i - 1]; b = buffer[i]; k = (float)((t - a.time) / (b.time - a.time)); break; }
            }
            Apply(Vector3.Lerp(a.position, b.position, k), Mathf.LerpAngle(a.heading, b.heading, k), k < .5f ? a : b, Time.deltaTime);
        }

        void Apply(Vector3 target, float heading, KartNetState s, float dt)
        {
            Vector3 now = transform.position;
            float error = Vector3.Distance(now, target);
            Vector3 p = error > 3f ? target : Vector3.Lerp(now, target, 1f - Mathf.Exp(-dt / .05f));
            Vector3 forward = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            Vector3 normal = course ? course.SurfaceNormal(s.distance, s.lateral) : Vector3.up;   // pitch and roll follow the hill road
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal));
            roll += s.speed * dt / .247f * Mathf.Rad2Deg;
            for (int i = 0; i < wheelRest.Length; i++) wheels[i].localRotation = wheelRest[i] * Quaternion.AngleAxis(roll, Vector3.right);
            if (rig) rig.Tick(s.speed, s.steer / 100f, dt);
            float spin = s.Has(KartNetState.Spinning) ? Time.time * 720f : 0f;
            if (body) body.localRotation = Quaternion.Euler(0, s.slide + spin, 0) * bodyRest;
            if (bubble && bubble.gameObject.activeSelf != s.Has(KartNetState.Shield)) bubble.gameObject.SetActive(s.Has(KartNetState.Shield));
            if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
        }
    }
}
