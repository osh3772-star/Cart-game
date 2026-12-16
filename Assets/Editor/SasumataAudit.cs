using System;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Online;
using Object = UnityEngine.Object;

// Run without PlayerPrefs writes. The first straight on 03 has room to check
// both launch directions and a perpendicular return off a rail.
public static class SasumataAudit
{
    static void Check(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException("Sasumata: " + why);
    }

    public static void Run()
    {
        var dice = new System.Random(792);
        for (int i = 0; i < 5000; i++)
        {
            float gap = i%40;
            Check(Course03Items.Roll(gap,dice,allowSasumata:false) != Course03Item.Sasumata,"mixed room");
            Check(Course03Items.Roll(gap,dice,Course03Item.Sasumata) != Course03Item.Sasumata,"repeat grant");
        }
        for (int d=0; d<KartRoster.DriverNames.Length; d++)
        {
            var model = SasumataModels.ForDriver(d);
            Check(model && model.GetComponentsInChildren<MeshRenderer>().Length == 2, "model " + d);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
                Check(part.GetComponent<MeshFilter>().sharedMesh && part.sharedMaterial && part.sharedMaterial.shader, "material");
            var icon = Course03ItemIcons.Get(Course03Item.Sasumata,d);
            Check(icon && icon != Course03ItemIcons.Mystery(),"icon " + d);
        }

        EditorSceneManager.OpenScene(MeadowAuthor.ScenePath("course03"));
        var race = Object.FindFirstObjectByType<OnlineRace>();
        var track = race.course;
        TourStage.Mount(track);
        var k = new GameObject("Item test").AddComponent<Course03Drive>();
        try
        {
            const float s = 18;
            Vector3 f = track.Forward(s); f.y=0; f.Normalize();
            float heading = Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
            var a = new SasumataFlight(track,1,0,0,s,0,heading,0);
            var b = new SasumataFlight(track,2,1,1,s,0,heading+180,0);
            var origin = a.Position;
            for (int tick = 0; tick < 18; tick++)
            {
                Check(a.Step() && b.Step(),"premature expiry");
                Check(a.Contact(0,a.Position-Vector3.up*.6f,a.Position)==float.PositiveInfinity,"self launch");
            }
            Check(Vector3.Dot(a.Position-origin,f)>7 && Vector3.Dot(b.Position-origin,f)<-7, "forward/back");
            Check(a.Contact(2,a.Position-Vector3.up*.6f,a.Position) == 0 && float.IsInfinity(a.Contact(2,a.Position+Vector3.up*5,a.Position)),"hit volume");
            var bounce = new SasumataFlight(track,3,0,0,s,0,heading+90,0);
            bool self = false;
            while (true)
            {
                Vector3 from = bounce.Position;
                if (!bounce.Step()) break;
                if (bounce.Returned && !float.IsInfinity(bounce.Contact(0,origin-Vector3.up*.69f,from))) self = true;
                Check(bounce.Bounces <= SasumataFlight.MaxBounces, "excess rebounds");
            }
            Check(self && bounce.Bounces>0,"return bounce");

            k.course=track; k.items=race.items;
            k.wheels=k.frontSteering=Array.Empty<Transform>();
            k.spawn=track.transform.Find("Grid/P1");
            k.humanInput=k.showHud=false;
            typeof(Course03Drive).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(k,null);
            k.GiveItem(Course03Item.Sasumata);
            k.GiveReserveItem(Course03Item.Bubble);
            k.UseItem();
            Check(k.items.SasumataCount==1 && k.CurrentItem==Course03Item.Bubble && k.ItemsUsed==1,"reserve");
            k.UseItem();
            Check(!k.TakeHit(Course03Hit.Sasumata) && k.ShieldBlocks==1 && !k.Spinning,"bubble");
            Check(k.TakeHit(Course03Hit.Sasumata) && k.Spinning && k.SasumataHits==1,"spin");
            k.ResetRun();
            k.GiveItem(Course03Item.Rocket); k.UseItem();
            Check(!k.TakeHit(Course03Hit.Sasumata) && k.SasumataHits==0,"rocket immunity");
            k.items.ClearHazards();
            Check(k.items.SasumataCount==0,"reset");
            Debug.Log("SASUMATA_AUDIT_PASS models, mixed room, flight, throw back, return, shield, spin, rocket, reset");
        }
        finally
        {
            Object.DestroyImmediate(k.gameObject);
            EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        }
    }
}
