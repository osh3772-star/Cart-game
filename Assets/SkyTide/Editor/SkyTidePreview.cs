using UnityEngine;
using UnityEditor;
using KartUnity.Courses;
using KartUnity.Garage;

public sealed class SkyTidePreview : EditorWindow
{
    [MenuItem("Kart/SkyTide Preview")]
    static void Open() => GetWindow<SkyTidePreview>("SkyTide").minSize = new Vector2(490,370);

    PreviewRenderUtility preview;
    GarageRig rider;
    SkyTideRig kit;
    GarageCatalog catalog;
    int mode=1, vehicle, driver;
    float yaw=158, pitch=18;
    double previous;
    readonly string[] modes={"도로","햇살 글라이더","방울 잠수정"};

    void OnDisable()
    {
        preview?.Cleanup();
        preview=null;
        kit=null;
    }

    void Rebuild()
    {
        OnDisable();
        preview=new PreviewRenderUtility();
        var root=new GameObject("Equipment display");
        preview.AddSingleGO(root);
        rider=catalog.Spawn(driver,vehicle,root.transform);
        rider.SetBodyColor(new Color32(240,115,112,255));
        kit=new SkyTideRig(rider.transform);
        preview.camera.clearFlags=CameraClearFlags.SolidColor;
        preview.camera.backgroundColor=new Color(.11f,.21f,.34f);
        preview.camera.nearClipPlane=.06f;
        preview.camera.farClipPlane=35;
        preview.camera.orthographic=true;
        previous=EditorApplication.timeSinceStartup;
    }

    void OnInspectorUpdate() => Repaint();
    void OnGUI()
    {
        if (!catalog) catalog=AssetDatabase.LoadAssetAtPath<GarageCatalog>("Assets/KartGarage/GarageCatalog.asset");
        if (!catalog) { EditorGUILayout.HelpBox("GarageCatalog.asset을 찾을 수 없습니다.",MessageType.Warning); return; }
        mode=GUILayout.Toolbar(mode,modes,GUILayout.Height(28));
        EditorGUI.BeginChangeCheck();
        driver=EditorGUILayout.IntSlider("캐릭터",driver+1,1,4)-1;
        vehicle=EditorGUILayout.IntSlider("탈것",vehicle+1,1,catalog.vehicles.Length)-1;
        if (EditorGUI.EndChangeCheck() || preview==null) Rebuild();
        yaw=EditorGUILayout.Slider("회전",yaw,-180,180);
        pitch=EditorGUILayout.Slider("높이",pitch,0,80);
        Rect area=GUILayoutUtility.GetRect(1,1,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
        if (Event.current.type!=EventType.Repaint || area.width<4 || area.height<4) return;
        double time=EditorApplication.timeSinceStartup;
        float dt=Mathf.Clamp((float)(time-previous),0,.1f);
        previous=time;
        kit.Tick(mode==1,mode==2,9,0,dt);
        var cam=preview.camera;
        var focus=new Vector3(0,1+.45f*kit.Open,0);
        cam.orthographicSize=Mathf.Max(1.58f+.48f*kit.Open,(2.05f+1.2f*kit.Open)*area.height/area.width);
        cam.transform.position=focus+Quaternion.Euler(-pitch,yaw,0)*Vector3.forward*9;
        cam.transform.LookAt(focus);
        preview.BeginPreview(area,GUIStyle.none);
        preview.Render();
        GUI.DrawTexture(area,preview.EndPreview(),ScaleMode.StretchToFill,false);
        if (mode!=0 || kit.Open+kit.Dive>0) Repaint();
    }
}
