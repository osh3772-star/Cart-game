using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KartUnity.Game
{
    // Persistent screen transition curtain (0.3 s unscaled palette fade per craft-game-floors: game-shell)
    // and unscaled toast notifications (e.g., join code copied, settings applied).
    public sealed class GameTransition : MonoBehaviour
    {
        public static GameTransition Instance { get; private set; }
        public static bool Busy => Instance && Instance.fadingOut;

        const float FadeDuration = 0.28f;
        float fadeAlpha;
        bool fadingOut;
        Coroutine fadeRoutine;

        string toastText;
        Color toastColor;
        float toastStart = -99f, toastDuration = 2.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance) return;
            var go = new GameObject("GameTransition");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameTransition>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // When arriving via a transition (or non-batch launch), ease out the curtain cleanly.
            if (fadeAlpha > 0.01f)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                fadeRoutine = StartCoroutine(FadeTo(0f, FadeDuration));
            }
            fadingOut = false;
        }

        public static void FadeToScene(string sceneName)
        {
            if (!Instance || Application.isBatchMode)
            {
                SceneManager.LoadScene(sceneName);
                return;
            }
            if (Instance.fadingOut) return;
            if (Instance.fadeRoutine != null) Instance.StopCoroutine(Instance.fadeRoutine);
            Instance.fadeRoutine = Instance.StartCoroutine(Instance.LoadRoutine(sceneName));
        }

        public static void QuickFade(System.Action atPeak)
        {
            if (!Instance || Application.isBatchMode) { atPeak?.Invoke(); return; }
            if (Instance.fadeRoutine != null) Instance.StopCoroutine(Instance.fadeRoutine);
            Instance.fadeRoutine = Instance.StartCoroutine(Instance.QuickRoutine(atPeak));
        }

        public static void Toast(string message, Color? accent = null, float duration = 2.0f)
        {
            if (!Instance || string.IsNullOrEmpty(message)) return;
            Instance.toastText = message;
            Instance.toastColor = accent ?? GameUi.Mint;
            Instance.toastStart = Time.unscaledTime;
            Instance.toastDuration = Mathf.Max(0.8f, duration);
        }

        IEnumerator LoadRoutine(string sceneName)
        {
            fadingOut = true;
            yield return FadeTo(1f, FadeDuration);
            SceneManager.LoadScene(sceneName);
        }

        IEnumerator QuickRoutine(System.Action atPeak)
        {
            fadingOut = true;
            yield return FadeTo(1f, FadeDuration * 0.72f);
            atPeak?.Invoke();
            fadingOut = false;
            yield return FadeTo(0f, FadeDuration * 0.85f);
        }

        IEnumerator FadeTo(float target, float duration)
        {
            float start = fadeAlpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                fadeAlpha = Mathf.Lerp(start, target, UiEase.InOutSine(elapsed / duration));
                yield return null;
            }
            fadeAlpha = target;
            fadeRoutine = null;
        }

        void OnGUI()
        {
            if (Application.isBatchMode) return;
            int prevDepth = GUI.depth;
            var prevMatrix = GUI.matrix;
            var prevColor = GUI.color;
            GUI.depth = -100; // always above menus, HUD and modals

            // Floating toast banner
            float age = Time.unscaledTime - toastStart;
            if (!string.IsNullOrEmpty(toastText) && age >= 0f && age < toastDuration)
            {
                float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280f * scale) * 0.5f, (Screen.height - 720f * scale) * 0.5f, 0), Quaternion.identity, new Vector3(scale, scale, 1f));
                float enter = UiEase.OutBack(Mathf.Clamp01(age / 0.22f));
                float exit = Mathf.Clamp01((toastDuration - age) / 0.28f);
                float alpha = Mathf.Clamp01(age / 0.10f) * exit;
                float w = Mathf.Clamp(toastText.Length * 16f + 68f, 200f, 520f);
                float h = 42f;
                float y = 20f + (1f - enter) * -18f;
                var r = new Rect((1280f - w) * 0.5f, y, w, h);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GameUi.Fill(new Rect(r.x, r.y + 4f, r.width, r.height), new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, 0.24f), 21f);
                GameUi.Fill(r, GameUi.Ink, 21f);
                GameUi.Outline(r, toastColor, 2f, 21f);
                GameUi.Fill(new Rect(r.x + 14f, r.center.y - 5f, 10f, 10f), toastColor, 5f);
                GameUi.Text(new Rect(r.x + 30f, r.y, r.width - 42f, r.height), toastText, 15, GameUi.Cream, true, TextAnchor.MiddleCenter);
                GUI.color = Color.white;
                GUI.matrix = prevMatrix;
            }

            // Fullscreen unscaled palette fade curtain
            if (fadeAlpha > 0.004f)
            {
                GUI.matrix = Matrix4x4.identity;
                GameUi.Fill(new Rect(-10, -10, Screen.width + 20, Screen.height + 20), new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, fadeAlpha));
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
            GUI.depth = prevDepth;
        }
    }
}
