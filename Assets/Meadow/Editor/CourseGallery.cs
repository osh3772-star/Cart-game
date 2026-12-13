using System;
using System.IO;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Online;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

// Real lit stages in the garage. Keep the clear lower-left foreground for the spinning kart.
public static class CourseGallery
{
    static readonly int[] chosen={121,86,302,104,348,12,159,247,97,398,381};
    static readonly int[][] proof={
        new[]{121,196,318,330}, new[]{86,123,188,345}, new[]{174,302,401,433}, new[]{79,104,335,343},
        new[]{58,92,266,348}, new[]{12,79,148,330}, new[]{159,165,211,288}, new[]{247,252,348,412},
        new[]{97,113,250,367}, new[]{106,280,398,407}, new[]{90,154,381,482}
    };

    internal static void Frame(Camera cam,Course03Track track,int n,int s)
    {
        V Right(int at)=>V.Cross(V.up,track.Forward(at)).normalized;
        V eye=track.Sample(s);
        var lens=cam.GetComponent<TourLens>();
        lens.immersion=track.Tour.Travel.Depth(s,eye.y)>1.6f?.78f:0;
        cam.transform.position=eye-V.ProjectOnPlane(track.Forward(s),V.up).normalized*5+V.up*(lens.immersion>0?1.76f:3.07f);
        cam.transform.LookAt(track.Sample(s+12)+V.up*(lens.immersion>0?1.83f:2.01f));
        cam.fieldOfView=58;
        if(n==11 && s==482)
        {
            cam.transform.position=eye+V.up*5.6f;
            cam.transform.LookAt(track.Sample(503)+V.up*4.7f-Right(503)*5.6f);
            cam.fieldOfView=57;
        }
        // Leave the spinning silhouette clear of the windmill, crescent, stage and reef.
        float yaw=n switch{1 when s==121=>23,2 when s==86=>23,7 when s<=165=>-22,11 when s==482=>-35,_=>0};
        cam.transform.Rotate(V.up,yaw,Space.World);
        if(n==10 && s==280) cam.transform.rotation*=Quaternion.Euler(-5,0,0);
        if(n==9 && s<=112)
        {
            cam.transform.position+=V.up*1.96f;
            cam.transform.LookAt(track.Sample(s+19)+V.up*2.5f);
        }
    }

    internal static void Cover(Camera cam,Course03Track track,int n)=>Frame(cam,track,n,chosen[n-1]);

    internal static void Write(OnlineRace race)
    {
        var track=race.course;
        int n=track.Tour.number;
        string id=track.CourseId;
        var cam=race.chaseCamera;
        bool shown=race.items.gameObject.activeSelf;
        float before=Shader.GetGlobalFloat("_TourFrame");
        try
        {
            Shader.SetGlobalFloat("_TourFrame",7.4f);
            if(n==10) track.Tour.SetMist(true);
            race.items.gameObject.SetActive(false);
            track.Tour.Pose(7.4f);
            Cover(cam,track,n);
            MeadowAuthor.Shoot(cam,$"Assets/Tour/Resources/Scenery/{id}.png",1344,752);
            MeadowAuthor.Shoot(cam,$"Assets/Game/Art/{id}-card.png",360,264);
            Debug.Log($"GALLERY {id} s={chosen[n-1]}");
        }
        finally
        {
            Shader.SetGlobalFloat("_TourFrame",before);
            race.items.gameObject.SetActive(shown);
        }
    }

    public static void Proof()=>Render(false);
    public static void Publish()=>Render(true);

    static void Render(bool publish)
    {
        const string folder="Builds/Gallery";
        Directory.CreateDirectory(folder);
        const float time=7.4f;
        try
        {
            Shader.SetGlobalFloat("_TourFrame",time);
            foreach(var entry in CourseCatalog.Courses)
            {
                string id=entry.id;
                EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
                var race=Object.FindFirstObjectByType<OnlineRace>();
                var track=race.course;
                var stage=TourStage.Mount(track);
                int n=stage.number;
                var cam=race.chaseCamera;
                TourLens.Attach(cam,stage);
                if(publish) { Write(race); continue; }
                if(n==10) stage.SetMist(true);
                race.items.gameObject.SetActive(false);
                stage.Pose(time);
                foreach(int s in proof[n-1])
                {
                    Frame(cam,track,n,s);
                    MeadowAuthor.Shoot(cam,$"{folder}/{id}-{s:000}.png",784,441);
                }
            }
        }
        finally
        {
            Shader.SetGlobalFloat("_TourFrame",0);
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
        if(publish) AssetDatabase.Refresh();
    }
}
