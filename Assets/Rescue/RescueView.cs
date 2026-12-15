using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace KartUnity.Courses
{
    public enum RescuePhase : byte { Driving, Falling, Grab, CarryLoop, Drop }

    // Sample the authored rig on the simulation clock. Split-screen, pausing,
    // network interpolation and packets arriving mid-clip need no Animator events.
    public sealed class RescueView
    {
        public const float Fall = .48f, Carry = Fall + .8f, Drop = Carry + 1.6f;
        public const float Seat = Drop + 17f/30f, End = Drop + 1, Grace = 1.15f;
        public const float Latch = Fall + 11f/30f;
        // One short carries signed animation time. Positive values beyond
        // EndMs encode the remaining protection after the propeller leaves.
        public const int EndMs = (int)(End * 1000 + .5f), GraceMs = (int)(Grace * 1000 + .5f);
        public static bool InFlight(short clock) => clock != 0 && Abs((int)clock) <= EndMs;
        public static float Age(short clock) => (Abs((int)clock) - 1) * .001f;
        public static RescuePhase Phase(float age) =>
            age < 0 || age >= End ? RescuePhase.Driving :
            age < Fall ? RescuePhase.Falling : age < Carry ? RescuePhase.Grab :
            age < Drop ? RescuePhase.CarryLoop : RescuePhase.Drop;

        readonly Transform body;
        readonly GameObject model;
        readonly SkinnedMeshRenderer passenger;
        readonly AnimationClip grab, carry, drop;
        readonly Quaternion rest;
        readonly V scale, origin;
        readonly float saddle;
        float previous = -1;

        public RescueView(Transform kart, int driver)
        {
            body = kart;
            rest = body.localRotation;
            scale = body.localScale;
            origin = body.localPosition;
            saddle = .46f;
            if (body.TryGetComponent(out KartUnity.Garage.GarageRig rig))
            {
                driver = rig.Driver;
                saddle = .06f + rig.pilot.transform.localPosition.y;
            }
            string path = "Rescue/Pilot" + (driver + 1);
            foreach (var clip in Resources.LoadAll<AnimationClip>(path))
            {
                if (clip.name == "Grab") grab = clip;
                if (clip.name == "CarryLoop") carry = clip;
                if (clip.name == "Drop") drop = clip;
            }
            var source = Resources.Load<GameObject>(path);
            if (!source || !grab || !carry || !drop)
            {
                Debug.LogError("Incomplete propeller rig: " + path);
                return;
            }
            model = Object.Instantiate(source, body.parent, false);
            model.name = "Rescue " + (driver + 1);
            // Generic clips require an Animator on the sampled root in a player.
            // The Editor also samples without one, which can hide a frozen rig.
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // Imported bounds describe Grab's first frame, not the lifted pilot.
                skin.updateWhenOffscreen = true;
                if (skin.name == "Passenger") passenger = skin;
            }
            model.SetActive(false);
        }

        public void Clear()
        {
            if (previous < 0) return;
            previous = -1;
            if (model) model.SetActive(false);
            if (!body) return;
            body.gameObject.SetActive(true);
            body.SetLocalPositionAndRotation(origin,rest);
            body.localScale = scale;
        }

        public void Pose(float age, int side)
        {
            var phase = Phase(age);
            if (phase == RescuePhase.Driving) { Clear(); return; }
            bool fall = phase == RescuePhase.Falling;
            bool seated = age >= Seat;
            bool visible = fall || seated || !model || !passenger;
            if (body.gameObject.activeSelf != visible) body.gameObject.SetActive(visible);
            if (model && model.activeSelf == fall) model.SetActive(!fall);

            if (fall)
            {
                float u = age / Fall;
                body.localRotation = Quaternion.Euler(28*u,0,-side*(8*u + 42*u*u)) * rest;
                body.localPosition = origin + V.up*(.2f*u);
                body.localScale = scale;
            }
            else if (model)
            {
                AnimationClip clip = age < Carry ? grab : age < Drop ? carry : drop;
                float start = age < Carry ? Fall : age < Drop ? Carry : Drop;
                clip.SampleAnimation(model, age - start);
                if (passenger) passenger.enabled = !seated;
                // Face back towards the road until turning to sit in the original vehicle.
                float turn = SmoothStep(0,1,InverseLerp(Carry+.7f,Drop+.24f,age));
                // The pilot is seated before the open claw accelerates clear of the camera.
                float leave = InverseLerp(Seat+.03f,End,age);
                var position = V.up * (saddle + 4.4f*leave*leave);
                model.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0,-side*166*(1-turn),0));
                if (seated)
                {
                    float u = InverseLerp(Seat,Seat+.32f,age);
                    float spring = Sin(u*PI*2)*(1-u);
                    body.localPosition = origin + V.up*(.095f*(1-u));
                    body.localRotation = rest;
                    body.localScale = V.Scale(scale,new V(1+.055f*spring,1-.115f*spring,1+.055f*spring));
                }
            }
            if (Application.isPlaying && Course03Fx.material && previous >= 0)
            {
                if (previous < Fall && age >= Fall)
                    Course03Fx.Burst(body.parent.position+V.up*.46f,new Color(.78f,.94f,1),13,2.35f,.35f,.35f);
                if (previous < Latch && age >= Latch)
                    Course03Fx.Burst(body.parent.position+V.up*1.18f,new Color(1,.92f,.41f),7,1.72f,.17f,.24f);
                if (previous < Seat && seated)
                    Course03Fx.Burst(body.parent.position+V.up*.24f,new Color(1,.96f,.74f),18,3.5f,.31f,.32f,.95f);
            }
            previous = age;
        }
    }
}
