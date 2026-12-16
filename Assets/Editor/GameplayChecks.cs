using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// Single batch entry point. Does not regenerate medal references or build a
// player unless the caller explicitly invokes those separate authoring steps.
public static class GameplayChecks
{
    public static void Run()
    {
        var failures = new List<string>();
        void RunOne(string name, Action test)
        {
            try
            {
                Debug.Log("[Gameplay] start " + name);
                test();
                Debug.Log("[Gameplay] pass " + name);
            }
            catch (Exception e)
            {
                failures.Add(name);
                Debug.LogError("[Gameplay] fail " + name + " " + e);
            }
        }

        RunOne("solo", SoloAudit.Run);
        RunOne("throws", SasumataAudit.Run);
        RunOne("handling and balance", RouteTrials.Balance);
        RunOne("route matrix", RouteTrials.Run);
        RunOne("sky and water", SkyTideAudit.Run);
        RunOne("rescue", RescueAudit.Run);
        RunOne("tricks", () => { if (!TrickAudit.RunChecks()) throw new Exception("See Builds/TrickAudit/report.txt"); });
        RunOne("tour", TourAudit.Run);
        if (Array.IndexOf(Environment.GetCommandLineArgs(),"-kart-capture-tour") >= 0)
            RunOne("tour images",TourReview.Capture);
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        if (failures.Count != 0) throw new Exception("[Gameplay] failed checks: " + string.Join(", ",failures));
        Debug.Log("[Gameplay] ALL PASS");
    }
}
