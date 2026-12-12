using UnityEngine;

namespace KartUnity.Game
{
    // For checks and store pages: `CartGame.exe -kart-shot C:\path\menu.bmp [-kart-shot-delay 3]` saves one
    // screenshot after the delay and quits. Does nothing without the flag.
    public class ScreenshotOnArg : MonoBehaviour
    {
        string path;
        float at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-kart-shot");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("Screenshot on arg");
            DontDestroyOnLoad(go);
            var shot = go.AddComponent<ScreenshotOnArg>();
            shot.path = args[i + 1];
            int d = System.Array.IndexOf(args, "-kart-shot-delay");
            shot.at = d >= 0 && d + 1 < args.Length && float.TryParse(args[d + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float delay) ? delay : 3f;
        }

        System.Collections.IEnumerator Start()
        {
            while (Time.realtimeSinceStartup < at) yield return null;
            yield return new WaitForEndOfFrame();
            var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            shot.Apply();
            System.IO.File.WriteAllBytes(path, Bmp(shot));
            Debug.Log("[Shot] " + path);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kart-shot-stay") >= 0) yield break;   // keep running (tests)
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit();
        }

        // 24-bit BMP, bottom-up like ReadPixels (the project leaves out the image-encoding module).
        static byte[] Bmp(Texture2D t)
        {
            var px = t.GetPixels32();
            int w = t.width, h = t.height, row = (w * 3 + 3) & ~3, size = 54 + row * h;
            var b = new byte[size];
            void Int(int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24); }
            b[0] = (byte)'B'; b[1] = (byte)'M'; Int(2, size); Int(10, 54); Int(14, 40); Int(18, w); Int(22, h);
            b[26] = 1; b[28] = 24; Int(34, row * h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[y * w + x]; int o = 54 + y * row + x * 3;
                    b[o] = c.b; b[o + 1] = c.g; b[o + 2] = c.r;
                }
            return b;
        }
    }
}
