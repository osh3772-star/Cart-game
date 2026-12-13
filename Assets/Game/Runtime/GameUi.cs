using UnityEngine;

namespace KartUnity.Game
{
    // Unscaled-time easing helpers (craft-game-floors: game-feel).
    public static class UiEase
    {
        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t);
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f || t >= 1f) return t;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }

        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * Mathf.Clamp01(t)) - 1f) * 0.5f;
    }

    // Storybook pastel design system shared across Title, Garage Menu, Lobby, Race HUD, Pause & Results.
    // Grounded in PALETTE_AND_STYLE.md & the phone controller palette (warm cream, cocoa outline, pastel accents).
    public static class GameUi
    {
        // Primary Art Bible Palette
        public static readonly Color Ink = new Color(.15f, .20f, .28f);               // #263348 deep storybook navy-ink (high legibility)
        public static readonly Color Cocoa = new Color(.42f, .29f, .23f);             // #6B4A3A warm storybook outline brown
        public static readonly Color SkyTop = new Color(.47f, .76f, .98f);            // #79C3FB sunny morning sky
        public static readonly Color Sky = new Color(.84f, .94f, .98f);               // #D6F0FA soft cloud horizon
        public static readonly Color Cream = new Color(1f, .984f, .949f);             // #FFFBF2 warm paper cream panel
        public static readonly Color Card = new Color(.953f, .929f, .878f);           // #F3EDE0 warm oat card
        public static readonly Color CardBorder = new Color(.86f, .81f, .73f);        // subtle warm card rim
        public static readonly Color Mint = new Color(.145f, .785f, .690f);           // #25C8B0 cheerful mint
        public static readonly Color MintSoft = new Color(.855f, .969f, .945f);       // #DAF7F1 soft highlight fill
        public static readonly Color Sun = new Color(1f, .784f, .240f);               // #FFC83D golden honey CTA
        public static readonly Color SunSoft = new Color(1f, .953f, .808f);           // #FFF3CE soft sun tint
        public static readonly Color Coral = new Color(.949f, .482f, .427f);          // #F27B6D pastel coral
        public static readonly Color Berry = new Color(.961f, .561f, .698f);          // #F58FB2 flower pink
        public static readonly Color Lavender = new Color(.604f, .522f, .886f);       // #9A85E2 lavender accent
        public static readonly Color Muted = new Color(.40f, .46f, .54f);             // #66758A readable warm slate
        public static readonly Color HudGlass = new Color(.102f, .149f, .235f, .84f); // translucent dark navy HUD card
        public static readonly Color HudRim = new Color(1f, .984f, .949f, .24f);      // crisp cream hairline
        public static readonly Color Scrim = new Color(.11f, .16f, .25f, .52f);       // palette-derived dim (never pure black)

        // Placement Medal Colors
        public static readonly Color Gold = new Color(1f, .80f, .24f);
        public static readonly Color Silver = new Color(.78f, .86f, .94f);
        public static readonly Color Bronze = new Color(.90f, .58f, .38f);

        static Font font;
        static GUIStyle labelStyle, wrapStyle;
        static Texture2D skyGrad, radialGlow, vignette;

        public static Font Font
        {
            get
            {
                if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
                return font;
            }
        }

        public static Texture2D SkyGradient
        {
            get
            {
                if (skyGrad) return skyGrad;
                skyGrad = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var cTop = new Color(.60f, .84f, .99f);
                var cMid = new Color(.84f, .94f, .98f);
                var cBot = new Color(.94f, .97f, .91f);
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f; // 0 bottom .. 1 top in Texture2D
                    Color c = t < 0.35f ? Color.Lerp(cBot, cMid, t / 0.35f) : Color.Lerp(cMid, cTop, (t - 0.35f) / 0.65f);
                    skyGrad.SetPixel(0, y, c); skyGrad.SetPixel(1, y, c);
                }
                skyGrad.Apply();
                return skyGrad;
            }
        }

        public static Texture2D RadialGlow
        {
            get
            {
                if (radialGlow) return radialGlow;
                const int N = 64;
                radialGlow = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = new Vector2((x - (N - 1) * 0.5f) / (N * 0.5f), (y - (N - 1) * 0.5f) / (N * 0.5f)).magnitude;
                        float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.1f);
                        radialGlow.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                radialGlow.Apply();
                return radialGlow;
            }
        }

        public static Texture2D SoftVignette
        {
            get
            {
                if (vignette) return vignette;
                const int N = 64;
                vignette = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x - (N - 1) * 0.5f) / (N * 0.5f);
                        float dy = (y - (N - 1) * 0.5f) / (N * 0.5f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.SmoothStep(0.92f, 1.48f, d) * 0.28f;
                        vignette.SetPixel(x, y, new Color(Ink.r, Ink.g, Ink.b, a));
                    }
                vignette.Apply();
                return vignette;
            }
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(a));
        public static Color Darken(Color c, float amount) => new Color(c.r * (1f - amount), c.g * (1f - amount), c.b * (1f - amount), c.a);
        public static Color Lighten(Color c, float amount) => new Color(Mathf.Lerp(c.r, 1f, amount), Mathf.Lerp(c.g, 1f, amount), Mathf.Lerp(c.b, 1f, amount), c.a);

        public static void Fill(Rect r, Color c, float radius = 0f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        public static void Outline(Rect r, Color c, float thickness = 2f, float radius = 12f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, thickness, radius);

        public static void DrawBackdrop(float w, float h)
        {
            GUI.DrawTexture(new Rect(-600, -400, w + 1200, h + 800), SkyGradient, ScaleMode.StretchToFill, false);
        }

        // Storybook Cream Card with grounded warm shadow and subtle outline.
        public static void CardBox(Rect r, Color? fill = null, float radius = 20f, Color? border = null, float shadowY = 6f)
        {
            Fill(new Rect(r.x, r.y + shadowY, r.width, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .14f), radius);
            Fill(r, fill ?? Cream, radius);
            Outline(r, border ?? CardBorder, 1.5f, radius);
        }

        // Translucent dark-navy glass HUD container with subtle cream rim & top highlight.
        public static void HudBox(Rect r, float radius = 16f, Color? accentRim = null)
        {
            Fill(new Rect(r.x, r.y + 3f, r.width, r.height), new Color(.03f, .06f, .12f, .28f), radius);
            Fill(r, HudGlass, radius);
            Outline(r, accentRim ?? HudRim, 1.5f, radius);
        }

        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label) { font = Font, wordWrap = false, clipping = TextClipping.Overflow };
            labelStyle.fontSize = size;
            labelStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            labelStyle.alignment = anchor;
            labelStyle.normal.textColor = color;
            GUI.Label(r, text, labelStyle);
        }

        public static void WrappedText(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            if (wrapStyle == null) wrapStyle = new GUIStyle(GUI.skin.label) { font = Font, wordWrap = true, clipping = TextClipping.Clip };
            wrapStyle.fontSize = size;
            wrapStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            wrapStyle.alignment = anchor;
            wrapStyle.normal.textColor = color;
            GUI.Label(r, text, wrapStyle);
        }

        public static void ShadowText(Rect r, string text, int size, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter, float offset = 2f, Color? shadowColor = null)
        {
            var sc = shadowColor ?? new Color(Ink.r, Ink.g, Ink.b, .55f * color.a);
            Text(new Rect(r.x, r.y + offset, r.width, r.height), text, size, sc, bold, anchor);
            Text(r, text, size, color, bold, anchor);
        }

        // Tactile storybook button with grounded 3D bottom lip, smooth hover highlight, active press sink, and optional focus ring.
        public static bool Button(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 12f)
            => ButtonEx(r, text, fill, ink, size, bold, radius, false);

        public static bool ButtonEx(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 12f, bool focused = false)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            float lip = r.height >= 36f ? 3f : 2f;
            float sink = down ? lip * 0.7f : 0f;

            if (focused)
                Outline(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f + lip * 0.4f), Sun, 3f, radius + 3f);

            // Grounded darker lip beneath the button (matches phone controller tactile feel)
            if (fill.a > 0.45f)
            {
                Color lipCol = Darken(fill, 0.22f);
                Fill(new Rect(r.x, r.y + lip, r.width, r.height), lipCol, radius);
            }

            var face = new Rect(r.x, r.y + sink, r.width, r.height);
            Color body = !GUI.enabled ? WithAlpha(fill, 0.55f) : down ? Darken(fill, 0.06f) : hover ? Lighten(fill, 0.14f) : fill;
            Fill(face, body, radius);

            // Subtle glossy top highlight strip on opaque buttons
            if (fill.a > 0.65f && face.height >= 26f)
                Fill(new Rect(face.x + 6f, face.y + 2f, face.width - 12f, Mathf.Min(5f, face.height * 0.16f)), new Color(1f, 1f, 1f, hover ? 0.28f : 0.18f), 3f);

            Text(face, text, size, GUI.enabled ? ink : WithAlpha(ink, 0.55f), bold, TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static void Chip(Rect r, string text, Color fill, Color ink, int size = 12, bool bold = true)
        {
            Fill(r, fill, r.height * 0.5f);
            Text(r, text, size, ink, bold, TextAnchor.MiddleCenter);
        }

        public static void Bar(Rect r, float value, Color color)
        {
            float rad = r.height * 0.5f;
            Fill(r, new Color(Cocoa.r, Cocoa.g, Cocoa.b, .12f), rad);
            float v = Mathf.Clamp01(value);
            if (v > 0.001f)
            {
                float fillW = Mathf.Max(r.height, r.width * v);
                Fill(new Rect(r.x, r.y, fillW, r.height), color, rad);
                Fill(new Rect(r.x + 2f, r.y + 1.5f, Mathf.Max(0f, fillW - 4f), Mathf.Max(2f, r.height * 0.32f)), new Color(1f, 1f, 1f, .32f), rad * 0.5f);
            }
        }

        public static string Time(float seconds) => seconds <= 0f ? "--:--.--" : $"{(int)(seconds / 60)}:{seconds % 60:00.00}";
    }
}
