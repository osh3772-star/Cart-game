using UnityEngine;

namespace KartUnity.Courses
{
    // Call once per simulation tick on the visual (yaw/hop) mount, outside bike lean.
    public sealed class SkyTideRig
    {
        static Material enamel;
        internal static Material Enamel => enamel ? enamel :
            enamel = new Material(Resources.Load<Shader>("SkyTide/Enamel")) { hideFlags = HideFlags.HideAndDontSave };
        Quaternion wingRest;
        readonly Transform mount, wingMount;
        Transform wing, sub, left, right;
        Quaternion l0, r0;
        float sky, sea, spin, bank;
        public float Open => sky;
        public float Dive => sea;

        public SkyTideRig(Transform mount) { this.mount = wingMount = mount; }

        // The wing banks with steering, independently of the rider's barrel roll.
        // Keep the underwater propeller on the original suspension pivot.
        const string Hanger = "Glider mount";
        public SkyTideRig(Transform body, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            mount = body;
            wingMount = new GameObject(Hanger).transform;
            wingMount.SetParent(body.parent, false);
            wingMount.SetLocalPositionAndRotation(position, rotation);
            wingMount.localScale = scale;
        }

        public static Transform Equipment(Transform body, string name) =>
            name == "Sunray(Clone)" && body.parent ? body.parent.Find(Hanger + "/" + name) : body.Find(name);

        Transform Model(string id, string rear)
        {
            var prefab = Resources.Load<GameObject>("SkyTide/" + id);
            var model = Object.Instantiate(prefab, id=="Sunray" ? wingMount : mount, false).transform;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = Enamel;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // The FBX authoring axis is -Y. Check the actual imported rear pivot.
            if (model.Find(rear).localPosition.z > 0) model.localRotation = Quaternion.Euler(0,180,0);
            return model;
        }

        public void Tick(bool gliding, bool submerged, float speed, float steer, float dt)
        {
            if (dt <= 0) { sky = sea = spin = bank = 0; }
            sky = Mathf.MoveTowards(sky, gliding && !submerged ? 1 : 0, dt * (gliding ? 3.7f : 6f));
            sea = Mathf.MoveTowards(sea, submerged ? 1 : 0, dt * 4.6f);
            if (sky > 0)
            {
                if (!wing) { wing = Model("Sunray","Cloud_keel"); wingRest = wing.localRotation; }
                if (!wing.gameObject.activeSelf) wing.gameObject.SetActive(true);
                float k = Mathf.SmoothStep(0,1,sky);
                float height = Mathf.SmoothStep(0,1,Mathf.Min(1,sky*1.65f));
                wing.localScale = new Vector3(.035f + .965f*k, height, .25f+.75f*k);
                wing.localPosition = new Vector3(0,.42f*(1-height),-.7f*(1-wing.localScale.z));
                bank = Mathf.Lerp(bank, steer * -9f, 1-Mathf.Exp(-7*dt));
                wing.localRotation = Quaternion.AngleAxis(bank*k,Vector3.forward)*wingRest;
            }
            else if (wing && wing.gameObject.activeSelf) { wing.gameObject.SetActive(false); bank=0; }
            if (sea > 0)
            {
                if (!sub)
                {
                    sub = Model("BubbleTug","Screw_L");
                    left = sub.Find("Screw_L"); right = sub.Find("Screw_R");
                    l0 = left.localRotation; r0 = right.localRotation;
                }
                if (!sub.gameObject.activeSelf) sub.gameObject.SetActive(true);
                float k = Mathf.SmoothStep(0,1,sea);
                sub.localScale = Vector3.one*k;
                sub.localPosition = new Vector3(0,.48f,-.48f)*(1-k);
                spin = Mathf.Repeat(spin + (140 + 42*speed)*dt,360);
                left.localRotation = Quaternion.AngleAxis(spin,Vector3.forward)*l0;
                right.localRotation = Quaternion.AngleAxis(-spin,Vector3.forward)*r0;
            }
            else if (sub && sub.gameObject.activeSelf) sub.gameObject.SetActive(false);
        }
    }
}
