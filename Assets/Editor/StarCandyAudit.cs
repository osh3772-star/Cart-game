using System;
using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Game;
using KartUnity.Online;
using Object = UnityEngine.Object;

// Batch verification: unity run . -- -executeMethod StarCandyAudit.Run
public static class StarCandyAudit
{
    const string Folder = "Builds/StarReview/";
    static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception("Star Candy: " + message);
    }

    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        var menu = Object.FindFirstObjectByType<MainMenu>();
        Check(menu.vehicleIcons.Length == KartRoster.VehicleNames.Length && menu.vehicleIcons[8] &&
            menu.catalog.vehicles.Length == menu.vehicleIcons.Length, "garage icon or slot missing");
        for (int vehicle = 0; vehicle < menu.catalog.vehicles.Length; vehicle++)
        {
            var rig = menu.catalog.Spawn(0, vehicle, null);
            rig.Tick(15, .6f, .02f);
            rig.ResetPose();
            Check(rig.Wheels.Length == (vehicle == 8 ? 0 : rig.Bike ? 2 : 4), "wheel count " + vehicle);
            Object.DestroyImmediate(rig.gameObject);
        }

        var pilot = typeof(OnlineRace).GetMethod("Autopilot", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var id in new[] { "course08", "course04" })
        {
            EditorSceneManager.OpenScene(MeadowAuthor.ScenePath(id));
            var race = Object.FindFirstObjectByType<OnlineRace>();
            var t = race.course;
            var stage = TourStage.Mount(t);
            var cam = race.chaseCamera;
            TourLens.Attach(cam, stage);
            var target = new RenderTexture(1280, 720, 24) { antiAliasing = 2 };
            cam.targetTexture = target;
            for (int driver = 0; driver < 4; driver++)
            {
                var k = new GameObject("Star Candy audit").AddComponent<Course03Drive>();
                k.course = t;
                k.wheels = k.frontSteering = Array.Empty<Transform>();
                k.spawn = t.transform.Find("Grid/P1");
                k.chaseCamera = cam;
                k.cameraFloor = race.cameraFloor;
                var rig = race.catalog.Spawn(driver, 8, k.transform);
                k.body = rig.transform;
                k.visualTick = rig.Tick;
                KartRoster.Apply(k, driver, 8);
                typeof(Course03Drive).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(k, null);
                var bot = (Func<Course03Drive,KartSlotInput>)pilot.Invoke(race, new object[] { 0, 19f });
                int travel = 0, boosts = 0;
                bool dash = false;
                var fx = rig.Hover.transform.Find("Starlight").GetComponent<MeshFilter>().sharedMesh;
                Check(rig.Hover.hum && rig.Hover.chargeLoop && rig.Hover.effect && rig.Hover.effect.shader.isSupported, "missing FX");
                for (int i = 0; i < 6500 && k.CompletedLaps == 0; i++)
                {
                    if (driver == 0 && i == 82)
                    {
                        k.GiveItem(Course03Item.Dash);
                        k.UseItem();
                        dash = true;
                    }
                    k.Drive(bot(k), 1f / 60);
                    bool deployed = id == "course04" ? k.Submerged : k.Gliding;
                    if (deployed) travel++;
                    if (k.Boosting) boosts++;
                    Check(fx.vertexCount > 0 && fx.vertexCount <= 512 && !float.IsNaN(rig.Bank), "invalid hover rig");
                    if (driver != 0) continue;
                    k.UpdateCamera(1 - Mathf.Exp(-8f / 60));
                    bool cruising = i == 66;
                    bool boost = dash && k.Boosting && i == 100;
                    bool gear = deployed && travel == 63;
                    if (cruising || boost || gear)
                    {
                        stage.Pose(k.SimTime);
                        Shader.SetGlobalFloat("_TourFrame", k.SimTime);
                        StarCandyAuthor.Snapshot(cam, Folder + id + (gear ? "-travel" : boost ? "-boost" : "-drive") + ".png");
                    }
                }
                string result = $"{id} driver={driver+1} laps={k.CompletedLaps} travel={travel} boost={boosts}";
                Debug.Log("STAR_RUN " + result);
                Check(k.CompletedLaps == 1 && travel > 40 && (!dash || boosts > 0), result);
                k.ResetRun();
                Check(!k.Gliding && !k.Submerged && Mathf.Abs(rig.Bank) < .001f, "reset");
                Object.DestroyImmediate(k.gameObject);
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(target);
        }
        Debug.Log("STAR_AUDIT_PASS");
    }
}
