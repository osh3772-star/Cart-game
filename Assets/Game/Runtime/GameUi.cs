using UnityEngine;

namespace KartUnity.Game
{
    // Shared look for the menu and race screens: Korean-capable OS font, rounded panels, text helpers.
    public static class GameUi
    {
        public static readonly Color Ink = new Color(.07f, .14f, .24f);
        public static readonly Color Sky = new Color(.89f, .95f, .97f);
        public static readonly Color Card = new Color(.94f, .96f, .97f);
        public static readonly Color Mint = new Color(.15f, .85f, .78f);
        public static readonly Color Sun = new Color(1f, .80f, .30f);
        public static readonly Color Muted = new Color(.42f, .5f, .58f);
        static Font font;
        static GUIStyle style;

        public static Font Font
        {
            get
            {
                if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Malgun Gothic", "맑은 고딕", "Hiragino Sans", "Apple SD Gothic Neo", "Noto Sans CJK JP", "Noto Sans CJK KR", "Arial" }, 32);
                return font;
            }
        }

        public static void Fill(Rect r, Color c, float radius = 0f) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { font = Font, wordWrap = false, clipping = TextClipping.Overflow };
            style.fontSize = size; style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; style.alignment = anchor;
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        // A flat, rounded button that reacts to the mouse; returns true when clicked.
        public static bool Button(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 12f)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, hover ? Color.Lerp(fill, Color.white, .15f) : fill, radius);
            Text(r, text, size, ink, bold, TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static void Bar(Rect r, float value, Color color)
        {
            Fill(r, new Color(0, 0, 0, .08f), r.height / 2);
            Fill(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * Mathf.Clamp01(value)), r.height), color, r.height / 2);
        }

        public static string Time(float seconds) => seconds <= 0f ? "--:--.--" : $"{(int)(seconds / 60)}:{seconds % 60:00.00}";
    }
}
