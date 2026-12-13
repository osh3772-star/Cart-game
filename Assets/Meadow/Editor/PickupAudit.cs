using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Meadow;
using KartUnity.Online;
using KartUnity.ItemBoxes;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

// The race owns pickup decisions. Exercise local collection and the host
// visibility message independently, including a replayed message.
public static class PickupAudit
{
    static void Require(bool pass,string context)
    {
        if(!pass) throw new InvalidOperationException(context);
    }

    public static void Run()
    {
        int count=0;
        try
        {
            foreach(var entry in CourseCatalog.Courses)
            {
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(entry.id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var items=race.items;
                var stage=TourStage.Mount(race.course);
                Require(stage && items && items.course==race.course,entry.id+" pickup bindings");
                Require(items.GetComponentsInChildren<ItemBox>(true).Length==0,
                    "Duplicate inventory trigger on "+entry.id);
                int expected=stage.number switch { 3=>8, 6 or 10 or 11=>16, _=>12 };
                Require(items.pods.Count==expected,entry.id+" incomplete pickup group");
                int bags=0,crates=0;
                float clearance=float.MaxValue;
                for(int i=0;i<items.pods.Count;i++)
                {
                    var pod=items.pods[i];
                    var visual=pod.visual;
                    string address=entry.id+" pickup "+i;
                    var mesh=visual.GetComponent<MeshFilter>().sharedMesh;
                    var renderer=visual.GetComponent<MeshRenderer>();
                    var paint=renderer.sharedMaterial;
                    string style=CoursePickups.Style(stage.number,i);
                    string path="Assets/Tour/Pickups/"+style;
                    Require(AssetDatabase.GetAssetPath(mesh)==path+".fbx" && mesh.GetIndexCount(0)<=3*4200,address+" geometry");
                    Require(AssetDatabase.GetAssetPath(paint)==path+".mat" && paint.mainTexture &&
                        AssetDatabase.GetAssetPath(paint.mainTexture)==path+".png" &&
                        paint.mainTexture.width==512 && paint.FindPass("ShadowCaster")>=0 &&
                        !ShaderUtil.ShaderHasError(paint.shader),address+" paint");
                    Require(!visual.GetComponent<Collider>() && !visual.GetComponent<Rigidbody>(),address+" extra physics");
                    if(style=="RewardPouch") bags++; else crates++;

                    Require(pod.shade && V.Dot(pod.shade.up,race.course.SurfaceNormal(pod.station,pod.lateral))>.999f,
                        address+" misaligned footprint");
                    items.now=1;
                    items.PosePickups(1);
                    V start=visual.position;
                    var rotation=visual.rotation;
                    V at=items.PodPosition(pod);
                    float travel=0,turn=0;
                    for(int j=0;j<18;j++)
                    {
                        float t=1+j*.29f;
                        items.now=t;
                        items.PosePickups(t);
                        V delta=visual.position-at;
                        clearance=Mathf.Min(clearance,renderer.bounds.min.y-at.y+1.05f);
                        travel=Mathf.Max(travel,Mathf.Abs(start.y-visual.position.y));
                        turn=Mathf.Max(turn,Quaternion.Angle(rotation,visual.rotation));
                        Require(Mathf.Abs(delta.x)+Mathf.Abs(delta.z)<.003f &&
                            Mathf.Abs(delta.y-.07f)<.128f,address+" moved out of its lane");
                        V road=V.ProjectOnPlane(race.course.Forward(pod.station),V.up).normalized;
                        Require(V.Dot(visual.forward,-road)>.8f,address+" back faces players");
                    }
                    Require(travel>.1f && turn>15,address+" no floating animation");

                    void Present(float atTime,bool visible)
                    {
                        items.now=atTime;
                        items.PosePickups(atTime);
                        Require(items.PodVisible(i,atTime)==visible && visual.gameObject.activeSelf==visible &&
                            pod.shade.gameObject.activeSelf==visible,
                            address+" availability mismatch at "+atTime);
                    }

                    items.now=10;
                    Require(items.Collect(pod.station,pod.lateral,10)==1 &&
                        items.Collect(pod.station,pod.lateral,10)==0,address+" local award");
                    float until=10+items.respawnSeconds;
                    Present(10,false);
                    Present(until-.001f,false);
                    Present(until,true);
                    Require(visual.localScale.x<.45f,address+" pop start");
                    Present(until+.225f,true);
                    Require(visual.localScale.x>1.15f,address+" pop overshoot");
                    Present(until+.45f,true);
                    Require(visual.localScale==V.one,address+" pop settle");

                    var claims=items.Touch(pod.station,pod.lateral,20);
                    Require(claims.Count==1 && claims[0]==i && items.Touch(pod.station,pod.lateral,20).Count==0,
                        address+" claim lock");
                    items.HidePod(i,24);
                    Present(23.9f,false);
                    items.HidePod(i,24);
                    Present(24.5f,true);
                    Require(visual.localScale==V.one,address+" repeated message");
                    items.HidePod(i,35);
                    Present(25,false);
                    items.ClearHazards();
                    Present(0,true);
                    Require(visual.localScale==V.one,address+" race reset");
                    count++;
                }
                Require(bags>0 && crates>0 && clearance>0,entry.id+" missing skins or clipping");
                Debug.Log($"PICKUPS {entry.id} pouches={bags} crates={crates} ground={clearance:F3}");
            }
            Debug.Log("PICKUPS VERIFIED "+count);
        }
        finally { EditorSceneManager.OpenScene(MenuAuthor.ScenePath); }
    }
}
