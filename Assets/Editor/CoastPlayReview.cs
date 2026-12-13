using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using KartUnity.Game;
using KartUnity.Courses;
using Object = UnityEngine.Object;

// Runs in a separate batch-mode Editor without -quit. Render the actual Game view (including
// IMGUI) to an off-screen target. The Windows player skips backbuffer draws when minimised.
public static class CoastPlayReview
{
    const string Key="coast.preview", Folder="Builds/ScreenReview";
    static readonly MethodInfo render=typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal",BindingFlags.Static|BindingFlags.NonPublic);
    static RenderTexture rt,world;
    static int index,hold;
    static double start;
    static readonly int[] order={11,2,4,9,7,10,6,5,8,1,3};
    static int[] marks;
    static string suffix;
    static bool race;

    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use batch mode");
        Directory.CreateDirectory(Folder);
        EditorSceneManager.OpenScene(MenuAuthor.ScenePath);
        SessionState.SetBool(Key,true);
        // Let startup indexing and its delayed callbacks finish before the domain reload.
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=Enter;
    }

    static void Enter()
    {
        Setup();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Setup()
    {
        if(!SessionState.GetBool(Key,false)) return;
        EditorApplication.update-=Frame;
        EditorApplication.update+=Frame;
        start=EditorApplication.timeSinceStartup;
        var args=Environment.GetCommandLineArgs();
        bool local=Array.IndexOf(args,"-kart-local")>=0;
        race=local || Array.IndexOf(args,"-kart-solo")>=0;
        suffix=local?"-split":"";
        int request=Array.IndexOf(args,"-review-stations");
        string route=request<0?"83,136,165,185,445,469,492,532":args[request+1];
        marks=Array.ConvertAll(route.Split(','),int.Parse);
    }

    static void End(int code)
    {
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Frame;
        if(rt) Object.DestroyImmediate(rt);
        if(world) Object.DestroyImmediate(world);
        EditorApplication.Exit(code);
    }

    static void Frame()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-start>85) throw new TimeoutException("Review timeout");
            if(!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount<5) return;
            if(!rt)
            {
                var args=Environment.GetCommandLineArgs();
                int wi=Array.IndexOf(args,"-review-width");
                int width=wi<0?1440:int.Parse(args[wi+1]);
                int height=wi<0?810:int.Parse(args[wi+2]);
                rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
                if(race) world=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
                rt.Create();
                Debug.Log($"GAMEVIEW start {Screen.width}x{Screen.height} api={render}");
            }
            if(!race)
            {
                int n=order[index];
                if(hold++==0) GameSession.Course=$"course{n:00}";
                if(hold<5)
                {
                    if(hold>1) Draw();
                    return;
                }
                Capture($"menu{n:00}");
                index++;
                hold=0;
                if(index==order.Length) End(0);
                return;
            }
            Course03Drive kart=null;
            foreach(var k in Object.FindObjectsByType<Course03Drive>(FindObjectsSortMode.None))
            {
                if(!k.showHud || !k.chaseCamera) continue;
                k.chaseCamera.targetTexture=world;
                if(!kart || k.slot<kart.slot) kart=k;
            }
            if(!kart || !kart.LapStarted || kart.Distance<marks[index]) { if(hold++<5) Draw(); return; }
            Capture($"{kart.course.CourseId}-{marks[index]:000}{suffix}");
            if(++index==marks.Length) End(0);
        }
        catch(Exception e) { Debug.LogException(e); End(1); }
    }

    // Unity renders the full target texture regardless of a split camera's rect.
    // Reassemble the individual frusta before the Game View renders their HUDs.
    static void DrawWorld()
    {
        RenderTexture.active=rt;
        GL.Clear(true,true,Color.black);
        foreach(var camera in Camera.allCameras)
        {
            if(camera.targetTexture!=world) continue;
            Rect r=camera.rect;
            int w=Mathf.RoundToInt(rt.width*r.width),h=Mathf.RoundToInt(rt.height*r.height);
            var view=RenderTexture.GetTemporary(w,h,24,rt.format,RenderTextureReadWrite.Default,4);
            var resolved=RenderTexture.GetTemporary(w,h,0,rt.format);
            try
            {
                camera.rect=new Rect(0,0,1,1);
                camera.targetTexture=view;
                camera.aspect=w/(float)h;
                camera.Render();
                if(SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(view,resolved,new Vector2(1,-1),new Vector2(0,1));
                else Graphics.Blit(view,resolved);
                int y=Mathf.RoundToInt((SystemInfo.graphicsUVStartsAtTop?1-r.yMax:r.y)*rt.height);
                Graphics.CopyTexture(resolved,0,0,0,0,w,h,rt,0,0,Mathf.RoundToInt(r.x*rt.width),y);
            }
            finally
            {
                camera.targetTexture=world;
                camera.rect=r;
                camera.ResetAspect();
                RenderTexture.ReleaseTemporary(resolved);
                RenderTexture.ReleaseTemporary(view);
            }
        }
    }

    static void Draw()
    {
        // Warm up the font atlas before the first readback.
        var old=RenderTexture.active;
        try
        {
            if(race) DrawWorld();
            render.Invoke(null,new object[]{rt,0,Vector2.zero,false,true});
        }
        finally { RenderTexture.active=old; }
    }

    static void Capture(string name)
    {
        var old=RenderTexture.active;
        var pic=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var buffer=RenderTexture.GetTemporary(rt.width,rt.height,0,RenderTextureFormat.ARGB32);
        try
        {
            Draw();
            if(SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(rt,buffer,new Vector2(1,-1),new Vector2(0,1));
            else Graphics.Blit(rt,buffer);
            RenderTexture.active=buffer;
            pic.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            pic.Apply();
            File.WriteAllBytes($"{Folder}/{name}.png",pic.EncodeToPNG());
            Debug.Log($"GAMEVIEW {name} {rt.width}x{rt.height}");
        }
        finally
        {
            RenderTexture.active=old;
            Object.DestroyImmediate(pic);
            RenderTexture.ReleaseTemporary(buffer);
        }
    }
}
