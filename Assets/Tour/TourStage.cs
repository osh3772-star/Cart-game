using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using KartUnity.Game;

namespace KartUnity.Courses
{
    // The moving prop and its gameplay hit shape use the same race clock on all peers.
    public sealed class TourStage : MonoBehaviour
    {
        public int number;
        public Material horizon;
        public Color bounce,skylight;
        public Shader grade;
        public Material tyreShade;
        public Mesh tyreFootprint;

        public void Contact(Transform kart,ref MeshRenderer pad,bool airborne)
        {
            if(!pad)
            {
                if(!tyreFootprint || !tyreShade) return;
                var obj=new GameObject("Tyre shade");
                obj.transform.SetParent(kart,false);
                obj.transform.localPosition=V.up*.091f;
                obj.AddComponent<MeshFilter>().sharedMesh=tyreFootprint;
                pad=obj.AddComponent<MeshRenderer>();
                pad.sharedMaterial=tyreShade;
                pad.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            pad.enabled=!airborne;
        }
        public TourMotion performance;
        public Transform[] moving;
        public V[] motion;
        public Transform boulder,arm,treasureLid,treasureStars;
        public Renderer firstKey,secondKey;

        // Each split camera poses the chest from its own kart's progress.
        public void PoseTreasure(float age,int keys=0)
        {
            if(firstKey) firstKey.enabled=(keys&1)==0;
            if(secondKey) secondKey.enabled=(keys&2)==0;
            if(!treasureLid || !treasureStars) return;
            float lid=1-Pow(1-Clamp01(age/.38f),3);
            float lift=SmoothStep(0,1,InverseLerp(.08f,.51f,age));
            treasureLid.localRotation=Quaternion.Euler(70*lid,0,0);
            treasureStars.localScale=V.one*lift;
            treasureStars.localPosition=new V(0,1.37f+lift*(2.05f+.17f*Sin(age*5)),-.62f);
            treasureStars.localRotation=Quaternion.Euler(0,18*Sin(age*5),9*Cos(age*4));
        }
        public const float Rock=291, Pivot=207, Takeoff=342;
        public static readonly Vector2[] Gates={new Vector2(357,-2.45f),new Vector2(385,1.95f),new Vector2(420,-2.4f)};
        public TracksideCrew crew;
        Course03Items clock;
        SkyTideCourse travel;
        public TravelProfile Travel {get; private set;}
        Course03Track track;

        public static bool Apex(float s,float x) =>
            (s>=304 && s<=343 && x<=-2.6f && x>=-5.1f) ||
            (s>=384 && s<=418 && x>=2.6f && x<=5.1f);
        public static float RockX(float time)=>4.1f*Sin(time*1.38f);
        public static float Angle(float time)=>time*72f;
        public static float Launch(float s,float x)
        {
            if(s<Takeoff-10 || s>Takeoff || x<.9f || x>5.45f) return 0;
            float f=(s-Takeoff+10)*.1f;
            return f*f*.91f*Clamp01(Min(x-.9f,5.45f-x)/.8f);
        }
        public JumpProfile Jump {get; private set;}
        public SideRoute Cut {get; private set;}
        public static TourStage Mount(Course03Track track)
        {
            if(track.Tour) return track.Tour;
            var source=Resources.Load<TourStage>("Tour/"+track.CourseId);
            if(!source) return null;
            var scene=Instantiate(source,track.transform,false);
            track.Tour=scene;
            scene.track=track;
            scene.Travel=TravelProfile.For(scene.number);
            scene.Jump=JumpProfile.For(scene.number);
            scene.Cut=SideRoute.For(scene.number);
            scene.travel=SkyTideCourse.Mount(track,scene);
            if(CourseCatalog.Find(track.CourseId)?.story != true)
                scene.crew=TracksideCrew.Place(track,scene.transform);
            scene.clock=track.GetComponentInChildren<Course03Items>();
            RenderSettings.skybox=scene.horizon;
            foreach(string key in new[]{"Clouds and folds","DistantHills","Faint ridges"})
            {
                var old=track.transform.Find(key);
                if(old) old.gameObject.SetActive(false);
            }
            if(scene.number==3)
            {
                // The authored forest replaces the original combined placeholders.
                foreach(string layer in new[]{"Trees","Bushes"})
                {
                    var old=track.transform.Find(layer);
                    if(old) old.gameObject.SetActive(false);
                }
            }
            scene.BindPaint();
            if(scene.clock) scene.clock.PlacePickupShadows(scene);
            if(scene.number==10) scene.SetMist(GameSession.ForestMist);
            scene.Pose(0);
            return scene;
        }

        // An imported subasset can reload with the shader defaults. Apply the course
        // parameters per renderer so moving between races never edits shared materials.
        void BindPaint()
        {
            var props=new MaterialPropertyBlock();
            foreach(var r in track.GetComponentsInChildren<MeshRenderer>())
            {
                var mat=r.sharedMaterial;
                if(!mat) continue;
                if(track.cavernBounce && mat.HasProperty("_BounceField"))
                {
                    r.GetPropertyBlock(props);
                    props.SetTexture("_BounceField",track.cavernBounce);
                    props.SetVector("_FieldOrigin",track.cavernOrigin);
                    props.SetVector("_FieldExtent",track.cavernExtent);
                    r.SetPropertyBlock(props);
                }
                else if(mat.HasProperty("_Course"))
                {
                    r.GetPropertyBlock(props);
                    props.SetFloat("_Course",number);
                    if(mat.HasProperty("_Dusk"))
                    {
                        props.SetFloat("_Dusk",number==7?1:number==9?.7f:0);
                        props.SetFloat("_Starlight",number==8?1:0);
                        props.SetFloat("_Woodland",number==10?1:0);
                    }
                    r.SetPropertyBlock(props);
                }
                else if(number==3 && mat.HasProperty("_Amber") && (r.name=="Road" || r.name=="Ground" || r.name=="Verge"))
                {
                    r.GetPropertyBlock(props);
                    props.SetFloat("_Amber",r.name=="Road"?1:r.name=="Ground"?2:3);
                    r.SetPropertyBlock(props);
                }
                else if(mat.HasProperty("_Pickup") && (mat.name==CourseChallenges.SealFinish || mat.name==CourseChallenges.HoopFinish))
                {
                    r.GetPropertyBlock(props);
                    props.SetFloat("_Pickup",mat.name==CourseChallenges.HoopFinish?2:1);
                    r.SetPropertyBlock(props);
                }
            }
        }

        public void SetMist(bool enabledMist)
        {
            if(number!=10) return;
            RenderSettings.fog=enabledMist;
            var props=new MaterialPropertyBlock();
            foreach(var r in track.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.sharedMaterial || !r.sharedMaterial.HasProperty("_Mist")) continue;
                r.GetPropertyBlock(props);
                props.SetFloat("_Mist",enabledMist?1:0);
                r.SetPropertyBlock(props);
            }
        }

        static readonly int TourFrame=Shader.PropertyToID("_TourFrame");
        void Update()
        {
            float time=clock && clock.externalClock?clock.now:Time.time;
            Shader.SetGlobalFloat(TourFrame,Max(.0001f,time));
            Pose(time);
        }
        void OnDisable()
        {
            if(Application.isPlaying) Shader.SetGlobalFloat(TourFrame,0);
        }
        public void Pose(float time)
        {
            if(!Application.isPlaying && clock) clock.PosePickups(time);
            if(performance) performance.Sample(time);
            if(travel) travel.Swim(time);
            for(int i=0;i<moving.Length;i++)
            {
                var t=moving[i];
                V p=motion[i];
                if(p.z!=0) t.localRotation=Quaternion.Euler(0,0,p.z*time);
                else t.localPosition=new V(p.x*Sin(time*.22f+i),p.y*Sin(time*.66f+i*2),0);
            }
            if(crew) crew.Pose(time);
            if(boulder)
            {
                float x=RockX(time);
                boulder.localPosition=new V(x,1.02f,0);
                boulder.localRotation=Quaternion.Euler(0,0,-x*Rad2Deg);
            }
            if(arm) arm.localRotation=Quaternion.Euler(0,Angle(time),0);
        }

        public float Aim(float s,float lane,float time,int slot,float distance,float speed)
            => Cut.Aim(s,ThroughLane(s,lane,time,slot,distance,speed),slot);

        float ThroughLane(float s,float lane,float time,int slot,float distance,float speed)
        {
            float Toward(float at,float x,float span)
                => Lerp(lane,x,SmoothStep(1,0,InverseLerp(5,span,Abs(s-at))));
            if(number==3 && slot%2==0 && s>220 && s<Jump.Lip+10)
                return Jump.Centre-SmoothStep(1.32f,0,InverseLerp(240,254,s));
            if(Jump.Active && s>Jump.Lip-38 && s<Jump.Lip+24)
                return Toward(Jump.Lip-5,slot%2==0?Jump.Centre:-Sign(Jump.Centre)*2.15f,31);
            switch(number)
            {
                case 1: return slot%2!=0?lane:s<193?Toward(163,2.27f,30):Toward(227,-2.36f,32);
                case 2:
                    if(s>143 && s<246 && slot%2==0) return Lerp(lane,CourseChallenges.CurrentX(s),Clamp01(Min(s-143,246-s)/18));
                    return Toward(363,slot%2==0?-3.36f:3.2f,41);
                case 3:
                    // Hold the inside through the first apex even at landing-boost
                    // pace. Aim receives a look-ahead station, not the front axle.
                    return s<360?Lerp(lane,-3.92f,SmoothStep(0,1,Clamp01(Min(s-279,355-s)/22))):
                        Toward(398,3.58f,34);
                case 4: return Toward(115,slot%2==0?2.46f:-2.5f,29);
                case 5:
                    // Two cautious lanes and two that try to skim the moving edge.
                    float arrival=time+Clamp((Rock-distance)/Max(12,speed),0,1.7f);
                    float rock=RockX(arrival);
                    float side=rock>0?-1:1;
                    if(slot%2!=0) return Toward(Rock,side*3.45f,29);
                    return Toward(Rock,rock+side*2.82f,26);
                case 6: return s<150?Toward(92,slot%2==0?2.98f:-2.45f,28):Toward(310,-2.6f,26);
                case 9: return s<201?HillFork.Aim(s,slot,lane):Toward(356,slot%2==0?-2.97f:2.45f,32);
                case 11: return s<300?Toward(166,slot%2==0?-2.2f:2.25f,29):Toward(477,slot%2==0?1.51f:-2.2f,29);
                case 7: return Toward(Pivot,-3.35f,31);
                case 8:
                    // Factor in the glider's outward drift on the first sweeping turn.
                    if(s>429 && s<505 && slot!=3) return s<464?Toward(450,-.24f,21):Toward(477,-1.35f,17);
                    foreach(var gate in Gates)
                    {
                        // The second boost carries fast bikes wide. Aim a little inside
                        // the last opening without changing its size or reward window.
                        bool last=gate==Gates[Gates.Length-1];
                        float span=last?23:14;
                        float inside=last?.64f*InverseLerp(21,27,speed):0;
                        if(Abs(gate.x-s)<span && slot!=3) return Toward(gate.x,gate.y-inside,span);
                    }
                    break;
                case 10: return Toward(366,-1.1f,21);
            }
            return lane;
        }
    }
}
