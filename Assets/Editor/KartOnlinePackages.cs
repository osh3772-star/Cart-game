using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// Batch-mode helper: installs the online multiplayer packages at the versions the package manager picks for
// this editor (Netcode for GameObjects; Multiplayer Services, which brings Relay, sessions and authentication).
public static class KartOnlinePackages
{
    static AddAndRemoveRequest request;

    public static void Install()
    {
        request = Client.AddAndRemove(new[] { "com.unity.netcode.gameobjects", "com.unity.services.multiplayer" }, null);
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (!request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Success)
        {
            foreach (var p in request.Result)
                if (p.name.StartsWith("com.unity.netcode") || p.name.StartsWith("com.unity.services") || p.name.StartsWith("com.unity.transport"))
                    Debug.Log($"KART_PKG {p.name} {p.version}");
            EditorApplication.Exit(0);
        }
        else { Debug.LogError("KART_PKG_FAIL " + request.Error.message); EditorApplication.Exit(1); }
    }
}
