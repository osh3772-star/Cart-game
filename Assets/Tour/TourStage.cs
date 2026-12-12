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
        public Transform[] moving;
        public V[] motion;
        public Transform boulder,arm;
        public const float Rock=291, Pivot=207, Takeoff=342;
        public static readonly Vector2[] Gates={new Vector2(357,-2.45f),new Vector2(385,1.95f),new Vector2(420,-2.4f)};
        public TracksideCrew crew;
        Course03Items clock;
        SkyTideCourse travel;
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
        public static TourStage Mount(Course03Track track)
        {
            if(track.Tour) return track.Tour;
            var source=Resources.Load<TourStage>("Tour/"+track.CourseId);
            if(!source) return null;
            var scene=Instantiate(source,track.transform,false);
            track.Tour=scene;
            scene.track=track;
            SkyTideCourse.Mount(track,scene);
            scene.travel=scene.GetComponentInChildren<SkyTideCourse>();
            if(CourseCatalog.Find(track.CourseId)?.story != true)
                scene.crew=TracksideCrew.Place(track,scene.transform);
            scene.clock=track.GetComponentInChildren<Course03Items>();
            RenderSettings.skybox=scene.horizon;
            foreach(string key in new[]{"Clouds and folds","DistantHills","Faint ridges"})
            {
                var old=track.transform.Find(key);
                if(old) old.gameObject.SetActive(false);
            }
            if(scene.number==10) scene.SetMist(GameSession.ForestMist);
            scene.Pose(0);
            return scene;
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

        void Update()=>Pose(clock && clock.externalClock?clock.now:Time.time);
        public void Pose(float time)
        {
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

        public float Aim(float s,float lane,float time,int slot)
        {
            float Toward(float at,float x,float span)
                => Lerp(lane,x,SmoothStep(1,0,InverseLerp(5,span,Abs(s-at))));
            switch(number)
            {
                case 2: return Toward(363,slot%2==0?-3.36f:3.2f,41);
                case 3: return s<360?Toward(324,-3.3f,30):Toward(400,3.3f,30);
                case 4: return Toward(Takeoff-4,slot%2==0?3.1f:-2.5f,31);
                case 5:
                    float arrival=time+Clamp((Rock-s+7)/16f,0,1.7f);
                    return Toward(Rock,RockX(arrival)>0?-3.45f:3.45f,29);
                case 6: return Toward(310,-2.6f,26);
                case 7: return Toward(Pivot,-3.35f,31);
                case 8:
                    foreach(var gate in Gates)
                        if(Abs(gate.x-s)<14 && slot!=3) return Toward(gate.x,gate.y,14);
                    break;
                case 10: return Toward(366,-1.1f,21);
            }
            return lane;
        }
    }
}
