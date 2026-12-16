using UnityEngine;
using UnityEngine.Rendering;
using KartUnity.Game;
using KartUnity.Courses;
using KartUnity.Garage;

namespace KartUnity.Online
{
    // RemoteKart also registers a target and a solid body in KartField. Spawn
    // just the recorded garage rig so a personal best can never affect physics.
    sealed class TrialGhost
    {
        readonly TrialTape tape;
        readonly GameObject root;
        readonly GarageRig rig;
        readonly Material material;
        static readonly int Visibility = Shader.PropertyToID("_Visibility");

        public static TrialGhost Create(TrialTape tape, GarageCatalog catalog)
        {
            if (tape == null || !catalog) return null;
            var shader = Resources.Load<Shader>("TrialGhost");
            return shader && shader.isSupported ? new TrialGhost(tape,catalog,shader) : null;
        }

        TrialGhost(TrialTape tape, GarageCatalog catalog, Shader shader)
        {
            this.tape = tape;
            root = new GameObject("Personal best");
            root.SetActive(false);
            rig = catalog.Spawn(tape.Driver,tape.Vehicle,root.transform);
            material = new Material(shader);
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) { r.enabled = false; continue; }
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                r.sharedMaterials = materials;
                r.receiveShadows = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public void Show(float clock, Vector3 player)
        {
            if (clock < 0 || clock > tape.Duration) { root.SetActive(false); return; }
            var f = tape.At(clock);
            // Yield the view to the live player when both lines coincide.
            float opacity = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.2f,3.2f,Vector3.Distance(player,f.pos)));
            root.transform.SetPositionAndRotation(f.pos,f.rotation);
            root.SetActive(opacity > .01f);
            material.SetFloat(Visibility,opacity);
            rig.Tick(f.speed,f.steer,Time.deltaTime);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (material) Object.Destroy(material);
        }
    }

    public partial class OnlineRace
    {
        TrialGhost ghost;
        TrialTape recording;
        bool ghostSaved;

        static TrialTape.Frame TrialFrame(Course03Drive k)
        {
            var body = k.body ? k.body : k.transform;
            return new TrialTape.Frame(body.position,body.rotation,k.Speed,k.SteerInput);
        }

        void BeginTrial()
        {
            var s = slots[localSlot];
            ghostSaved = false;
            if (!s.kart || !s.kart.humanInput) return;
            recording = new TrialTape(s.driver,s.vehicle,TrialFrame(s.kart));
            ghost = TrialGhost.Create(TimeTrial.Load(CourseId,laps),catalog);
        }

        void TickTrial(float clock)
        {
            if (recording == null || State != Phase.Racing || localSlot < 0) return;
            var s = slots[localSlot];
            if (!s.kart) return;
            bool crossed = s.crossAt >= 0;
            // Use the host's first lap-complete observation, not the later results poll.
            float t = crossed ? (float)(s.crossAt - startHostTime) : clock;
            recording.Sample(t,TrialFrame(s.kart),crossed);
            ghost?.Show(t,s.kart.Position);
        }

        void EndTrial()
        {
            ghost?.Dispose();
            ghost = null;
            recording = null;
        }

        void DrawTrialTimes(Rect r, float seconds)
        {
            float best = TimeTrial.Best(CourseId,laps);
            string medal = TimeTrial.Label(TimeTrial.Award(CourseId,laps,seconds));
            string line = GameLoc.T($"이번 기록   {GameUi.Time(seconds)}   ·   {medal}      개인 최고   {GameUi.Time(best)}",
                $"今回   {GameUi.Time(seconds)}   ·   {medal}      自己ベスト   {GameUi.Time(best)}");
            GameUi.Fill(r, GameUi.MintSoft, 18);
            GameUi.Text(new Rect(r.x, r.y+7, r.width, 30), line, 18, GameUi.Ink, true, TextAnchor.MiddleCenter);
            GameUi.BodyText(new Rect(r.x, r.y+40, r.width, 28), TimeTrial.Targets(CourseId,laps), 16, GameUi.Ink, true, TextAnchor.MiddleCenter);
            string details = newRecord ? ghostSaved ? GameLoc.T("새 고스트 저장 완료", "ゴーストを更新しました")
                : GameLoc.T("기록은 저장했지만 고스트를 저장하지 못했어요.", "記録を保存しましたがゴーストを保存できませんでした。")
                : GameLoc.T("개인 최고 기록을 갱신하면 고스트가 바뀌어요.", "自己ベスト更新でゴーストが入れ替わります。");
            GameUi.BodyText(new Rect(r.x, r.y+70, r.width, 24), details, 14, GameUi.Muted, true, TextAnchor.MiddleCenter);
        }
    }
}
