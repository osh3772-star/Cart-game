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

    // Studio-Grade Pastel Watercolor Storybook Design System (25 hand-painted Nano Banana UI assets + 9-slice / 3-slice engine).
    // Strictly grounded in PALETTE_AND_STYLE.md & UI_NOTES.md:
    //  - Eliminates flat whiteTexture boxes in favor of genuine hand-painted stitched parchment panels, glossy jelly pills,
    //    analog tachometer dials, starburst placement crests, waving checkered flags, circular toy icon buttons, and character portraits.
    //  - OFL Korean Storybook Typography: Jua (display/HUD/buttons) + Gowun Dodum (body copy).
    public static class GameUi
    {
        // Primary Storybook Art Bible Palette
        public static readonly Color Ink = new Color(.290f, .188f, .141f);            // #4A3024 deep warm cocoa-espresso (11.5:1 on Cream!)
        public static readonly Color Cocoa = new Color(.420f, .290f, .227f);          // #6B4A3A universal hand-inked outline
        public static readonly Color SkyTop = new Color(.475f, .765f, .984f);         // #79C3FB morning sky blue
        public static readonly Color Sky = new Color(.788f, .929f, .957f);            // #C9EDF4 pale sky & cloud tint
        public static readonly Color Meadow = new Color(.812f, .922f, .729f);         // #CFEBBA sunny meadow base
        public static readonly Color Grass = new Color(.600f, .753f, .529f);          // #99C087 mid meadow green
        public static readonly Color Leaf = new Color(.369f, .612f, .384f);           // #5E9C62 deep foliage green
        public static readonly Color Cream = new Color(1f, .976f, .929f);             // #FFF9ED warm watercolor paper
        public static readonly Color Card = new Color(.984f, .945f, .875f);           // #FBF1DF soft butter-oat subcard
        public static readonly Color CardBorder = new Color(.780f, .655f, .555f);     // #C7A78E warm biscuit inner rim
        public static readonly Color Mint = new Color(.525f, .860f, .745f);           // #86DBBE pastel mint
        public static readonly Color MintSoft = new Color(.875f, .973f, .929f);       // #DFF8ED soft mint tint
        public static readonly Color Sun = new Color(.992f, .855f, .445f);            // #FDDA71 puffy butter-yellow jelly CTA
        public static readonly Color SunDeep = new Color(.945f, .690f, .235f);        // #F1B03C rich honey accent
        public static readonly Color SunSoft = new Color(1f, .965f, .835f);           // #FFF6D5 warm butter tint
        public static readonly Color Coral = new Color(.941f, .514f, .478f);          // #F0837A pastel coral-peach
        public static readonly Color Apricot = new Color(1f, .643f, .624f);           // #FFA49F sunset apricot-pink
        public static readonly Color Berry = new Color(.969f, .659f, .722f);          // #F7A8B8 flower strawberry pink
        public static readonly Color Lavender = new Color(.725f, .655f, .902f);       // #B9A7E6 pastel lavender
        public static readonly Color LavenderSoft = new Color(.925f, .898f, .976f);   // #ECE5F9 soft lavender tint
        public static readonly Color Muted = new Color(.502f, .392f, .337f);          // #806456 roasted-cocoa secondary (5.17:1 on Cream!)
        public static readonly Color HudGlass = new Color(1f, .976f, .925f, .92f);    // warm cream parchment glass
        public static readonly Color HudRim = new Color(.420f, .290f, .227f, .92f);   // warm cocoa border
        public static readonly Color Scrim = new Color(.24f, .18f, .15f, .46f);       // warm cocoa dim

        // Placement Medal Colors (high-contrast arcade hierarchy)
        public static readonly Color Gold = new Color(.992f, .820f, .290f);
        public static readonly Color Silver = new Color(.780f, .886f, .953f);
        public static readonly Color Bronze = new Color(.945f, .667f, .475f);
        public static readonly Color RankFourth = new Color(.565f, .475f, .890f); // vivid periwinkle-violet for instant 4th-place peripheral legibility

        public static readonly Color[] BuntingPalette = { Berry, Sun, SkyTop, Meadow, Lavender, Apricot, Cream };
        public static readonly Color[] DriverPastels = { Berry, SkyTop, Sun, Lavender, Apricot };

        static Font displayFont, bodyFont, jaFont;
        static GUIStyle labelStyle, bodyStyle, wrapStyle;
        static Texture2D skyGrad, radialGlow, vignette, paperGrain, speedLines, headerGrad, pennantFlag, sunburst;
        static Texture2D titleLogo, slotFrame, countdownCloud, crownGold, trophyGold;
        static Texture2D speedoDial, btnCtaGold, btnPillCream, ribbonBanner, panelParchment, rankEmblem, flagCheckered, stampReady;
        static Texture2D iconSound, iconGuide, iconGamepad, iconBack, iconExit, iconPhone, iconKeyboard, iconGlobe;
        static readonly Texture2D[] driverPortraits = new Texture2D[KartRoster.DriverNames.Length];
        static bool artLoaded;

        static Font JaFont
        {
            get
            {
                if (!jaFont) jaFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "BIZ UDPGothic", "Hiragino Maru Gothic ProN", "Hiragino Sans", "Noto Sans CJK JP", "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
                return jaFont;
            }
        }

        public static Font Font => GameLoc.IsJa ? JaFont : KoFont;

        static Font KoFont
        {
            get
            {
                if (!displayFont)
                {
                    displayFont = Resources.Load<Font>("Fonts/Jua-Regular");
                    if (!displayFont) displayFont = Font.CreateDynamicFontFromOSFont(new[] { "Gulim", "굴림", "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
                }
                return displayFont;
            }
        }

        public static Font BodyFont
        {
            get
            {
                if (GameLoc.IsJa) return JaFont;
                if (!bodyFont)
                {
                    bodyFont = Resources.Load<Font>("Fonts/GowunDodum-Regular");
                    if (!bodyFont) bodyFont = Font;
                }
                return bodyFont;
            }
        }

        static void EnsureArt()
        {
            if (artLoaded) return;
            artLoaded = true;
            titleLogo = Resources.Load<Texture2D>("UiArt/title_logo");
            slotFrame = Resources.Load<Texture2D>("UiArt/slot_frame");
            countdownCloud = Resources.Load<Texture2D>("UiArt/countdown_cloud");
            crownGold = Resources.Load<Texture2D>("UiArt/crown_gold");
            trophyGold = Resources.Load<Texture2D>("UiArt/trophy_gold");
            speedoDial = Resources.Load<Texture2D>("UiArt/speedo_dial");
            btnCtaGold = Resources.Load<Texture2D>("UiArt/btn_cta_gold");
            btnPillCream = Resources.Load<Texture2D>("UiArt/btn_pill_cream");
            ribbonBanner = Resources.Load<Texture2D>("UiArt/ribbon_banner");
            panelParchment = Resources.Load<Texture2D>("UiArt/panel_parchment");
            rankEmblem = Resources.Load<Texture2D>("UiArt/rank_emblem");
            flagCheckered = Resources.Load<Texture2D>("UiArt/flag_checkered");
            stampReady = Resources.Load<Texture2D>("UiArt/stamp_ready");
            iconSound = Resources.Load<Texture2D>("UiArt/icon_sound");
            iconGuide = Resources.Load<Texture2D>("UiArt/icon_guide");
            iconGamepad = Resources.Load<Texture2D>("UiArt/icon_gamepad");
            iconBack = Resources.Load<Texture2D>("UiArt/icon_back");
            iconExit = Resources.Load<Texture2D>("UiArt/icon_exit");
            iconPhone = Resources.Load<Texture2D>("UiArt/icon_phone");
            iconKeyboard = Resources.Load<Texture2D>("UiArt/icon_keyboard");
            iconGlobe = Resources.Load<Texture2D>("UiArt/icon_globe");
            for (int i = 0; i < driverPortraits.Length; i++) driverPortraits[i] = Resources.Load<Texture2D>("UiArt/driver_" + i);
        }

        public static Texture2D TitleLogo { get { EnsureArt(); return titleLogo; } }
        public static Texture2D SlotFrame { get { EnsureArt(); return slotFrame; } }
        public static Texture2D CountdownCloud { get { EnsureArt(); return countdownCloud; } }
        public static Texture2D CrownGold { get { EnsureArt(); return crownGold; } }
        public static Texture2D TrophyGold { get { EnsureArt(); return trophyGold; } }
        public static Texture2D SpeedoDial { get { EnsureArt(); return speedoDial; } }
        public static Texture2D BtnCtaGold { get { EnsureArt(); return btnCtaGold; } }
        public static Texture2D BtnPillCream { get { EnsureArt(); return btnPillCream; } }
        public static Texture2D RibbonBanner { get { EnsureArt(); return ribbonBanner; } }
        public static Texture2D PanelParchment { get { EnsureArt(); return panelParchment; } }
        public static Texture2D RankEmblem { get { EnsureArt(); return rankEmblem; } }
        public static Texture2D FlagCheckered { get { EnsureArt(); return flagCheckered; } }
        public static Texture2D StampReady { get { EnsureArt(); return stampReady; } }
        public static Texture2D IconSound { get { EnsureArt(); return iconSound; } }
        public static Texture2D IconGuide { get { EnsureArt(); return iconGuide; } }
        public static Texture2D IconGamepad { get { EnsureArt(); return iconGamepad; } }
        public static Texture2D IconBack { get { EnsureArt(); return iconBack; } }
        public static Texture2D IconExit { get { EnsureArt(); return iconExit; } }
        public static Texture2D IconPhone { get { EnsureArt(); return iconPhone; } }
        public static Texture2D IconKeyboard { get { EnsureArt(); return iconKeyboard; } }
        public static Texture2D IconGlobe { get { EnsureArt(); return iconGlobe; } }
        public static Texture2D DriverPortrait(int idx) { EnsureArt(); return driverPortraits[Mathf.Clamp(idx, 0, driverPortraits.Length - 1)]; }

        // ------------------------------------------------------------------ Procedural Atmospheric & Utility Textures
        public static Texture2D SkyGradient
        {
            get
            {
                if (skyGrad) return skyGrad;
                skyGrad = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var cTop = new Color(.475f, .765f, .984f);
                var cMid = new Color(.808f, .937f, .969f);
                var cBot = new Color(.898f, .953f, .839f);
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f;
                    Color c = t < 0.34f ? Color.Lerp(cBot, cMid, t / 0.34f) : Color.Lerp(cMid, cTop, (t - 0.34f) / 0.66f);
                    skyGrad.SetPixel(0, y, c); skyGrad.SetPixel(1, y, c);
                }
                skyGrad.Apply();
                return skyGrad;
            }
        }

        public static Texture2D HeaderGradient
        {
            get
            {
                if (headerGrad) return headerGrad;
                headerGrad = new Texture2D(2, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var cBot = new Color(1f, .976f, .918f, .94f);
                var cTop = new Color(.895f, .961f, .992f, .94f);
                for (int y = 0; y < 32; y++)
                {
                    Color c = Color.Lerp(cBot, cTop, y / 31f);
                    headerGrad.SetPixel(0, y, c); headerGrad.SetPixel(1, y, c);
                }
                headerGrad.Apply();
                return headerGrad;
            }
        }

        public static Texture2D PaperGrain
        {
            get
            {
                if (paperGrain) return paperGrain;
                const int N = 128;
                paperGrain = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (float)x / N, v = (float)y / N;
                        float n1 = Mathf.Sin(u * Mathf.PI * 8f + Mathf.Cos(v * Mathf.PI * 6f)) * 0.5f + 0.5f;
                        float n2 = Mathf.Sin((u * 19f + v * 13f) * Mathf.PI) * Mathf.Cos((v * 23f - u * 11f) * Mathf.PI) * 0.5f + 0.5f;
                        uint h = (uint)(x * 374761393 + y * 668265263);
                        h = (h ^ (h >> 13)) * 1274126177u;
                        float fine = ((h ^ (h >> 16)) & 255u) / 255f;
                        float grain = n1 * 0.35f + n2 * 0.25f + fine * 0.40f;
                        px[y * N + x] = grain > 0.52f
                            ? new Color(1f, .99f, .95f, (grain - 0.52f) * 0.20f)
                            : new Color(Cocoa.r, Cocoa.g, Cocoa.b, (0.52f - grain) * 0.13f);
                    }
                paperGrain.SetPixels(px);
                paperGrain.Apply();
                return paperGrain;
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
                        radialGlow.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2.1f)));
                    }
                radialGlow.Apply();
                return radialGlow;
            }
        }

        public static Texture2D Sunburst
        {
            get
            {
                if (sunburst) return sunburst;
                const int N = 128;
                sunburst = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float nx = (x + 0.5f) / N * 2f - 1f, ny = (y + 0.5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        if (r >= 1f) { px[y * N + x] = Color.clear; continue; }
                        float ang = Mathf.Atan2(ny, nx);
                        float rays = Mathf.SmoothStep(0.15f, 0.85f, Mathf.Sin(ang * 12f) * 0.5f + 0.5f);
                        float falloff = Mathf.Pow(1f - r, 1.55f);
                        px[y * N + x] = new Color(1f, .98f, .86f, (0.25f + 0.75f * rays) * falloff * 0.75f);
                    }
                sunburst.SetPixels(px);
                sunburst.Apply();
                return sunburst;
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
                        vignette.SetPixel(x, y, new Color(Cocoa.r, Cocoa.g, Cocoa.b, Mathf.SmoothStep(0.95f, 1.50f, d) * 0.22f));
                    }
                vignette.Apply();
                return vignette;
            }
        }

        public static Texture2D SpeedLines
        {
            get
            {
                if (speedLines) return speedLines;
                const int W = 256, H = 144;
                speedLines = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float nx = (x + 0.5f) / W * 2f - 1f, ny = (y + 0.5f) / H * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        if (r < 0.68f) { px[y * W + x] = Color.clear; continue; }
                        float ang = Mathf.Atan2(ny, nx);
                        float s1 = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 28f)), 10f);
                        float s2 = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 43f + 1.3f)), 14f);
                        float ray = Mathf.Clamp01(s1 * 0.85f + s2 * 0.65f);
                        px[y * W + x] = new Color(1f, .98f, .88f, ray * Mathf.SmoothStep(0.68f, 1.18f, r) * 0.72f);
                    }
                speedLines.SetPixels(px);
                speedLines.Apply();
                return speedLines;
            }
        }

        public static Texture2D PennantFlag
        {
            get
            {
                if (pennantFlag) return pennantFlag;
                const int W = 64, H = 48;
                pennantFlag = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[W * H];
                Vector2 a = new Vector2(4f, H - 3f), b = new Vector2(W - 4f, H - 3f), c = new Vector2(W * 0.5f, 4f);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = SdTriangle(p, a, b, c) - 2.2f;
                        float outCov = Mathf.Clamp01(0.5f - (d - 2.6f));
                        if (outCov <= 0.001f) { px[y * W + x] = Color.clear; continue; }
                        float fillCov = Mathf.Clamp01(0.5f - d);
                        float shade = Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01((y / (float)H) * 0.85f + (1f - x / (float)W) * 0.25f));
                        Color col = Color.Lerp(Cocoa, new Color(shade, shade, shade, 1f), fillCov);
                        col.a = outCov;
                        px[y * W + x] = col;
                    }
                pennantFlag.SetPixels(px);
                pennantFlag.Apply();
                return pennantFlag;
            }
        }

        static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        // ------------------------------------------------------------------ Color & Matrix Helpers
        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(a));
        public static Color Darken(Color c, float amount) => new Color(c.r * (1f - amount), c.g * (1f - amount), c.b * (1f - amount), c.a);
        public static Color Lighten(Color c, float amount) => new Color(Mathf.Lerp(c.r, 1f, amount), Mathf.Lerp(c.g, 1f, amount), Mathf.Lerp(c.b, 1f, amount), c.a);

        public static void Fill(Rect r, Color c, float radius = 0f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        public static void Outline(Rect r, Color c, float thickness = 2f, float radius = 12f) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, thickness, radius);

        // Virtual-space rotation helper: post-multiplies GUI.matrix so pivot works at EVERY resolution & aspect ratio (720p, 1080p, 4K, 21:9)!
        static void RotateAroundVirtualPivot(float angleDeg, Vector2 pivot)
        {
            GUI.matrix = GUI.matrix
                * Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0f), Quaternion.Euler(0f, 0f, angleDeg), Vector3.one)
                * Matrix4x4.TRS(new Vector3(-pivot.x, -pivot.y, 0f), Quaternion.identity, Vector3.one);
        }

        public static void DrawRotated(Texture2D tex, Rect r, float angleDeg, Color? tint = null)
        {
            if (!tex) return;
            var prevM = GUI.matrix;
            var prevC = GUI.color;
            RotateAroundVirtualPivot(angleDeg, r.center);
            if (tint.HasValue) GUI.color = new Color(prevC.r * tint.Value.r, prevC.g * tint.Value.g, prevC.b * tint.Value.b, prevC.a * tint.Value.a);
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = prevC;
            GUI.matrix = prevM;
        }

        public static void DrawRotatingSunburst(Vector2 center, float radius, Color tint, float speedDeg = 18f)
        {
            var r = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
            DrawRotated(Sunburst, r, UnityEngine.Time.unscaledTime * speedDeg, tint);
        }

        // ------------------------------------------------------------------ Studio 9-Slice & 3-Slice Watercolor Renderer
        // Renders hand-painted watercolor panels & pills at ANY aspect ratio with zero corner distortion & zero 1px sub-pixel cracks!
        public static void DrawNineSlice(Rect dst, Texture2D tex, float borderFrac = 0.22f, Color? tint = null, float maxCornerPx = 54f)
        {
            if (!tex || dst.width < 2f || dst.height < 2f) return;
            float b = Mathf.Clamp(borderFrac, 0.05f, 0.45f);
            float cw = Mathf.Round(Mathf.Min(dst.width * 0.48f, Mathf.Min(maxCornerPx, dst.height * 0.48f)));
            float ch = cw;
            float mw = Mathf.Max(0f, dst.width - cw * 2f);
            float mh = Mathf.Max(0f, dst.height - ch * 2f);

            var prevC = GUI.color;
            if (tint.HasValue) GUI.color = new Color(prevC.r * tint.Value.r, prevC.g * tint.Value.g, prevC.b * tint.Value.b, prevC.a * tint.Value.a);

            float u0 = 0f, u1 = b, u2 = 1f - b;
            float vTop1 = 1f - b, vBot1 = b, vMid = 1f - 2f * b;
            float pad = 1.0f; // Prevents Unity IMGUI AlignRectToDevice 1px sub-pixel seams at any GUI scale!
            float uPad = mw > 1f ? Mathf.Min(b * 0.4f, (pad / mw) * (u2 - u1)) : 0f;
            float vPad = mh > 1f ? Mathf.Min(b * 0.4f, (pad / mh) * vMid) : 0f;

            // Center fill first (underlaps edges by 1px to guarantee zero cracks)
            if (mw > 0.5f && mh > 0.5f)
                GUI.DrawTextureWithTexCoords(new Rect(dst.x + cw - pad, dst.y + ch - pad, mw + pad * 2f, mh + pad * 2f), tex,
                    new Rect(u1 - uPad, vBot1 - vPad, (u2 - u1) + uPad * 2f, vMid + vPad * 2f));

            // Edges (TM, BM, ML, MR)
            if (mw > 0.5f)
            {
                GUI.DrawTextureWithTexCoords(new Rect(dst.x + cw - pad, dst.y, mw + pad * 2f, ch), tex, new Rect(u1 - uPad, vTop1, (u2 - u1) + uPad * 2f, b));
                GUI.DrawTextureWithTexCoords(new Rect(dst.x + cw - pad, dst.yMax - ch, mw + pad * 2f, ch), tex, new Rect(u1 - uPad, 0f, (u2 - u1) + uPad * 2f, b));
            }
            if (mh > 0.5f)
            {
                GUI.DrawTextureWithTexCoords(new Rect(dst.x, dst.y + ch - pad, cw, mh + pad * 2f), tex, new Rect(u0, vBot1 - vPad, b, vMid + vPad * 2f));
                GUI.DrawTextureWithTexCoords(new Rect(dst.xMax - cw, dst.y + ch - pad, cw, mh + pad * 2f), tex, new Rect(u2, vBot1 - vPad, b, vMid + vPad * 2f));
            }

            // 4 crisp unstretched corners on top
            GUI.DrawTextureWithTexCoords(new Rect(dst.x, dst.y, cw, ch), tex, new Rect(u0, vTop1, b, b));
            GUI.DrawTextureWithTexCoords(new Rect(dst.xMax - cw, dst.y, cw, ch), tex, new Rect(u2, vTop1, b, b));
            GUI.DrawTextureWithTexCoords(new Rect(dst.x, dst.yMax - ch, cw, ch), tex, new Rect(u0, 0f, b, b));
            GUI.DrawTextureWithTexCoords(new Rect(dst.xMax - cw, dst.yMax - ch, cw, ch), tex, new Rect(u2, 0f, b, b));

            GUI.color = prevC;
        }

        // Horizontal 3-slice pill renderer (keeps rounded endcaps perfectly circular with zero 1px seams at ANY width/scale!)
        public static void DrawPillSlice(Rect dst, Texture2D tex, float capFrac = 0.24f, Color? tint = null)
        {
            if (!tex || dst.width < 2f || dst.height < 2f) return;
            float capPx = Mathf.Round(Mathf.Min(dst.width * 0.48f, dst.height * 0.70f));
            float midW = Mathf.Max(0f, dst.width - capPx * 2f);
            var prevC = GUI.color;
            if (tint.HasValue) GUI.color = new Color(prevC.r * tint.Value.r, prevC.g * tint.Value.g, prevC.b * tint.Value.b, prevC.a * tint.Value.a);

            // Middle span drawn first with 1.5px sub-pixel seam overlap and exact UV compensation!
            if (midW > 0.5f)
            {
                float pad = Mathf.Min(1.5f, capPx * 0.35f);
                float uSpan = 1f - 2f * capFrac;
                float uPad = Mathf.Min(capFrac * 0.45f, (pad / Mathf.Max(1f, midW)) * uSpan);
                GUI.DrawTextureWithTexCoords(
                    new Rect(dst.x + capPx - pad, dst.y, midW + pad * 2f, dst.height),
                    tex,
                    new Rect(capFrac - uPad, 0f, uSpan + uPad * 2f, 1f));
            }
            GUI.DrawTextureWithTexCoords(new Rect(dst.x, dst.y, capPx, dst.height), tex, new Rect(0f, 0f, capFrac, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(dst.xMax - capPx, dst.y, capPx, dst.height), tex, new Rect(1f - capFrac, 0f, capFrac, 1f));

            GUI.color = prevC;
        }

        // ------------------------------------------------------------------ Backdrops, Curved Catenary Bunting & Headers
        public static void DrawBackdrop(float w, float h)
        {
            GUI.DrawTexture(new Rect(-800, -400, w + 1600, h + 800), SkyGradient, ScaleMode.StretchToFill, false);
            float t = UnityEngine.Time.unscaledTime;
            Color cloudCol = new Color(1f, .992f, .965f, .52f);
            for (int i = 0; i < 5; i++)
            {
                float cx = Mathf.Repeat(i * 310f + t * (5f + (i % 3) * 2.2f), w + 320f) - 160f;
                float cy = 84f + (i % 3) * 58f;
                Fill(new Rect(cx - 72f, cy, 144f, 44f), cloudCol, 22f);
                Fill(new Rect(cx - 46f, cy - 18f, 92f, 48f), cloudCol, 24f);
            }
            GUI.DrawTextureWithTexCoords(new Rect(-800, 0, w + 1600, h), PaperGrain, new Rect(0, 0, (w + 1600) / 160f, h / 160f));
        }

        public static void DrawHeaderBar(float w, float height = 74f, bool withBunting = true)
        {
            const float bleed = 800f;
            Fill(new Rect(-bleed, 0, w + bleed * 2f, height + 5f), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .14f));
            GUI.DrawTexture(new Rect(-bleed, 0, w + bleed * 2f, height), HeaderGradient, ScaleMode.StretchToFill, true);
            GUI.DrawTextureWithTexCoords(new Rect(-bleed, 0, w + bleed * 2f, height), PaperGrain, new Rect(0, 0, (w + bleed * 2f) / 160f, height / 160f));
            Fill(new Rect(-bleed, height - 3f, w + bleed * 2f, 3f), Cocoa);
            Fill(new Rect(-bleed, height - 6f, w + bleed * 2f, 3f), Sun);
            if (withBunting) DrawBunting(new Rect(-bleed, 0, w + bleed * 2f, 15f), 64, UnityEngine.Time.unscaledTime, 0.90f);
        }

        // Natural drooping Catenary Festival Bunting Garland (curved rope + angled watercolor triangular pennants!).
        public static void DrawCatenaryBunting(Vector2 start, Vector2 end, float sag, int flags, float flagH, float time, float opacity = 0.94f)
        {
            if (flags < 2) return;
            var prevC = GUI.color;
            var prevM = GUI.matrix;
            float span = Vector2.Distance(start, end);
            float fw = (span / flags) * 1.06f;

            // Draw soft hanging cocoa rope segments
            for (int i = 0; i < flags * 2; i++)
            {
                float u = i / (float)(flags * 2);
                Vector2 pt = Vector2.Lerp(start, end, u);
                pt.y += 4f * sag * u * (1f - u);
                Fill(new Rect(pt.x - 1.5f, pt.y - 1.5f, 3f, 3f), WithAlpha(Cocoa, opacity * 0.78f), 1.5f);
            }

            // Draw angled triangular watercolor pennants along the curved catenary!
            for (int i = 0; i < flags; i++)
            {
                float u = (i + 0.5f) / flags;
                Vector2 pt = Vector2.Lerp(start, end, u);
                pt.y += 4f * sag * u * (1f - u);
                Vector2 tangent = (end - start) + new Vector2(0f, 4f * sag * (1f - 2f * u));
                float slopeDeg = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
                float sway = Mathf.Sin(time * 2.3f + i * 0.85f) * 3.2f;
                GUI.matrix = prevM;
                RotateAroundVirtualPivot(slopeDeg + sway, pt);
                GUI.color = WithAlpha(BuntingPalette[i % BuntingPalette.Length], opacity);
                GUI.DrawTexture(new Rect(pt.x - fw * 0.5f, pt.y, fw, flagH), PennantFlag, ScaleMode.StretchToFill, true);
            }
            GUI.matrix = prevM;
            GUI.color = prevC;
        }

        public static void DrawBunting(Rect r, int flags, float time, float opacity = 0.92f)
        {
            if (flags < 2) return;
            float seg = r.width / flags;
            Fill(new Rect(r.x, r.y + 1f, r.width, 2f), WithAlpha(Cocoa, opacity * 0.80f));
            var prev = GUI.color;
            for (int i = 0; i < flags; i++)
            {
                float fx = r.x + i * seg;
                float sway = Mathf.Sin(time * 2.2f + i * 0.75f) * 1.4f;
                float fh = r.height + (i % 2 == 0 ? 2f : -0.5f);
                GUI.color = WithAlpha(BuntingPalette[i % BuntingPalette.Length], opacity);
                GUI.DrawTexture(new Rect(fx + sway * 0.35f, r.y + 1f, seg + 1f, fh), PennantFlag, ScaleMode.StretchToFill, true);
            }
            GUI.color = prev;
        }

        // ------------------------------------------------------------------ Hand-Painted Panels, Cards, Ribbons, Stamps & Portraits
        // Hand-painted Stitched Parchment 9-Slice Card with mathematically proportional corner scaling!
        public static float CardCornerPx(Rect r) => Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.16f, 18f, 44f);

        // Guaranteed optical safe content rect cleanly INSIDE the stitched parchment border on every card size!
        public static Rect CardContentRect(Rect r, float extraPad = 4f)
        {
            float inset = Mathf.Round(CardCornerPx(r) * 0.52f + extraPad);
            return new Rect(r.x + inset, r.y + inset, Mathf.Max(0f, r.width - inset * 2f), Mathf.Max(0f, r.height - inset * 2f));
        }

        public static void CardBox(Rect r, Color? fill = null, float radius = 22f, Color? border = null, float shadowY = 6f)
        {
            Fill(new Rect(r.x + 2f, r.y + shadowY, r.width - 2f, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .20f), Mathf.Min(radius, 26f));
            if (PanelParchment)
            {
                Color tint = fill.HasValue ? Color.Lerp(Color.white, fill.Value, 0.55f) : Color.white;
                DrawNineSlice(r, PanelParchment, 0.20f, tint, CardCornerPx(r));
                return;
            }
            Fill(r, fill ?? Cream, radius);
            Outline(r, border ?? Cocoa, 2.2f, radius);
        }

        // Hand-painted Storybook HUD Container (uses stitched parchment for tall cards, watercolor pill for wide badges!)
        public static void HudBox(Rect r, float radius = 18f, Color? accentRim = null)
        {
            Fill(new Rect(r.x + 1.5f, r.y + 3.5f, r.width - 2f, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .22f), Mathf.Min(radius, r.height * 0.48f));
            bool isWidePill = r.height <= 48f && r.width >= r.height * 2.0f;
            if (isWidePill && BtnPillCream)
            {
                Color tint = accentRim.HasValue ? Color.Lerp(Color.white, accentRim.Value, 0.16f) : Color.white;
                DrawPillSlice(r, BtnPillCream, 0.24f, WithAlpha(tint, 0.96f));
                return;
            }
            if (PanelParchment)
            {
                Color tint = accentRim.HasValue ? Color.Lerp(Color.white, accentRim.Value, 0.12f) : Color.white;
                DrawNineSlice(r, PanelParchment, 0.22f, WithAlpha(tint, 0.95f), 34f);
                return;
            }
            Fill(r, HudGlass, radius);
            Outline(r, Cocoa, 2.2f, radius);
        }

        // Hand-Painted Swallowtail Celebration Ribbon Banner!
        public static void DrawRibbon(Rect r, string text, int fontSize = 18, Color? tint = null, Color? textCol = null)
        {
            if (RibbonBanner)
            {
                var prevC = GUI.color;
                if (tint.HasValue) GUI.color = new Color(prevC.r * tint.Value.r, prevC.g * tint.Value.g, prevC.b * tint.Value.b, prevC.a * tint.Value.a);
                GUI.DrawTexture(r, RibbonBanner, ScaleMode.StretchToFill, true);
                GUI.color = prevC;
                Text(new Rect(r.x + r.width * 0.14f, r.y + r.height * 0.08f, r.width * 0.72f, r.height * 0.68f), text, fontSize, textCol ?? Ink, true, TextAnchor.MiddleCenter);
                return;
            }
            HudBox(r, r.height * 0.5f, Sun);
            Text(r, text, fontSize, textCol ?? Ink, true, TextAnchor.MiddleCenter);
        }

        // Hand-Painted Flower-Scalloped Wax-Seal Stamp (Ready / New Record / Winner!)
        public static void DrawStamp(Rect r, string text, int fontSize = 12, Color? tint = null, float angleDeg = -6f)
        {
            var prevM = GUI.matrix;
            var prevC = GUI.color;
            RotateAroundVirtualPivot(angleDeg, r.center);
            if (StampReady)
            {
                if (tint.HasValue) GUI.color = new Color(prevC.r * tint.Value.r, prevC.g * tint.Value.g, prevC.b * tint.Value.b, prevC.a * tint.Value.a);
                GUI.DrawTexture(r, StampReady, ScaleMode.ScaleToFit, true);
                GUI.color = prevC;
            }
            else
            {
                Fill(r, tint ?? Mint, r.height * 0.5f);
                Outline(r, Cocoa, 2f, r.height * 0.5f);
            }
            Text(r, text, fontSize, Ink, true, TextAnchor.MiddleCenter);
            GUI.matrix = prevM;
            GUI.color = prevC;
        }

        // Per-driver tight square UV crops (trims empty transparent border around driver_0..4.png so faces render 1.35x larger & sharper!)
        static readonly Rect[] DriverPortraitUVs =
        {
            new Rect(0.14f, 0.14f, 0.72f, 0.72f), // driver_0
            new Rect(0.12f, 0.12f, 0.76f, 0.76f), // driver_1
            new Rect(0.08f, 0.16f, 0.80f, 0.80f), // driver_2 (keeps tall bunny ears up to top 0.04!)
            new Rect(0.12f, 0.12f, 0.78f, 0.78f), // driver_3 (keeps fluffy tail!)
            new Rect(0.12f, 0.13f, 0.77f, 0.77f), // driver_4: centre Shisa with the mane inside the crop
        };

        // Expressive Circular Character Face Portrait Medallion!
        public static void DrawDriverPortrait(Rect r, int driverIdx, Color? ringCol = null, bool showShadow = true)
        {
            int idx = Mathf.Clamp(driverIdx, 0, DriverPastels.Length - 1);
            float rad = Mathf.Min(r.width, r.height) * 0.5f;
            if (showShadow)
                Fill(new Rect(r.x + 1f, r.y + 2.5f, r.width, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .24f), rad);
            Fill(r, Color.Lerp(DriverPastels[idx], Color.white, 0.45f), rad);
            var tex = DriverPortrait(idx);
            if (tex)
            {
                float inset = Mathf.Max(1.5f, r.width * 0.06f);
                GUI.DrawTextureWithTexCoords(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f), tex, idx < DriverPortraitUVs.Length ? DriverPortraitUVs[idx] : new Rect(0, 0, 1, 1), true);
            }
            Outline(r, ringCol ?? Cocoa, r.width >= 48f ? 2.4f : r.width >= 26f ? 1.8f : 1.5f, rad);
        }

        // Analog Speedometer Watchmaker Coral Needle with Glossy Hub Cap
        public static void DrawSpeedoNeedle(Vector2 center, float length, float angleDeg)
        {
            var prevM = GUI.matrix;
            RotateAroundVirtualPivot(angleDeg, center);
            // Sleek tapered coral needle pointing UP at 0 deg with soft drop shadow & glossy centerline
            var body = new Rect(center.x - 3.6f, center.y - length, 7.2f, length + 7f);
            Fill(new Rect(body.x + 1.4f, body.y + 1.8f, body.width, body.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .26f), 3.6f);
            Fill(body, Coral, 3.6f);
            Fill(new Rect(center.x - 1.2f, center.y - length + 3.5f, 2.4f, length * 0.68f), new Color(1f, .96f, .90f, .60f), 1.2f);
            Outline(body, Cocoa, 1.5f, 3.6f);
            GUI.matrix = prevM;

            // Glossy honey-gold center hub pin
            var hub = new Rect(center.x - 8.5f, center.y - 8.5f, 17f, 17f);
            Fill(hub, Sun, 8.5f);
            Fill(new Rect(hub.x + 3.5f, hub.y + 2.5f, 5.5f, 3.5f), new Color(1f, 1f, 1f, .68f), 1.8f);
            Outline(hub, Cocoa, 2.0f, 8.5f);
        }

        // Tactile Storybook Keyboard Keycap Badge (3D cocoa base lip + glossy cream key face)
        public static void Keycap(Rect r, string label, Color? fill = null, int fontSize = 12)
        {
            Fill(new Rect(r.x, r.y + 2.5f, r.width, r.height), Cocoa, 7f);
            Fill(r, fill ?? Cream, 7f);
            Fill(new Rect(r.x + 3f, r.y + 2f, Mathf.Max(0f, r.width - 6f), 4f), new Color(1f, 1f, 1f, .55f), 2f);
            Outline(r, Cocoa, 1.5f, 7f);
            Text(new Rect(r.x, r.y - 1f, r.width, r.height), label, fontSize, Ink, true, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ Native-DPI Crisp Korean Text Engine
        // Extracts the exact active GUI.matrix scale (e.g., 1.5x at 1080p, 2.0x at 1440p, 0.75x at 540p),
        // rasterizes FreeType glyphs at TRUE native screen pixel size, and snaps unrotated rects to the pixel grid.
        // Eliminates 100% of bilinear text blur & fractional-scale Hangul jaggedness ("자글자글 / 깨짐")!
        public static float ActiveMatrixScale()
        {
            var m = GUI.matrix;
            float s = new Vector2(m.m01, m.m11).magnitude;
            return Mathf.Clamp(s > 0.01f ? s : 1f, 0.5f, 4.0f);
        }

        static void DrawLabelNative(Rect r, string text, int size, GUIStyle style, Color color, bool bold, TextAnchor anchor)
        {
            float s = ActiveMatrixScale();
            int nativePx = Mathf.Max(11, Mathf.RoundToInt(size * s));
            style.fontSize = nativePx;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.alignment = anchor;
            style.normal.textColor = color;

            if (Mathf.Abs(s - 1f) <= 0.02f)
            {
                GUI.Label(new Rect(Mathf.Round(r.x), Mathf.Round(r.y), r.width, r.height), text, style);
                return;
            }

            var prevM = GUI.matrix;
            bool unrotated = Mathf.Abs(prevM.m01) < 0.001f && Mathf.Abs(prevM.m10) < 0.001f;
            float inv = 1f / s;
            GUI.matrix = prevM * Matrix4x4.Scale(new Vector3(inv, inv, 1f));
            var nr = new Rect(r.x * s, r.y * s, r.width * s, r.height * s);
            if (unrotated) { nr.x = Mathf.Round(nr.x); nr.y = Mathf.Round(nr.y); }
            GUI.Label(nr, text, style);
            GUI.matrix = prevM;
        }

        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label) { font = Font, wordWrap = false, clipping = TextClipping.Overflow };
            // Language buttons must stay readable even with the other locale active.
            labelStyle.font = text == "日本語" ? JaFont : text == "한국어" ? KoFont : Font;
            DrawLabelNative(r, text, size, labelStyle, color, bold, anchor);
        }

        public static void BodyText(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (bodyStyle == null) bodyStyle = new GUIStyle(GUI.skin.label) { font = BodyFont, wordWrap = false, clipping = TextClipping.Overflow };
            bodyStyle.font = BodyFont;
            DrawLabelNative(r, text, size, bodyStyle, color, bold, anchor);
        }

        public static void WrappedText(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            if (wrapStyle == null) wrapStyle = new GUIStyle(GUI.skin.label) { font = BodyFont, wordWrap = true, clipping = TextClipping.Clip };
            wrapStyle.font = BodyFont;
            DrawLabelNative(r, text, size, wrapStyle, color, bold, anchor);
        }

        public static void OutlinedText(Rect r, string text, int size, Color fill, Color? outlineColor = null, TextAnchor anchor = TextAnchor.MiddleCenter, float stroke = 2.2f)
        {
            var oc = outlineColor ?? new Color(Cocoa.r, Cocoa.g, Cocoa.b, fill.a);
            float d = Mathf.Max(1.2f, stroke);
            float diag = d * 0.72f;
            Text(new Rect(r.x - d, r.y, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x + d, r.y, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x, r.y - d, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x, r.y + d, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x - diag, r.y - diag, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x + diag, r.y - diag, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x - diag, r.y + diag, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x + diag, r.y + diag, r.width, r.height), text, size, oc, true, anchor);
            Text(r, text, size, fill, true, anchor);
        }

        public static void ShadowText(Rect r, string text, int size, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter, float offset = 2f, Color? shadowColor = null)
        {
            var sc = shadowColor ?? new Color(Cocoa.r, Cocoa.g, Cocoa.b, .48f * color.a);
            Text(new Rect(r.x, r.y + offset, r.width, r.height), text, size, sc, bold, anchor);
            Text(r, text, size, color, bold, anchor);
        }

        // ------------------------------------------------------------------ Hand-Painted Watercolor Buttons & Circular Toy Icons
        public static bool Button(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 14f)
            => ButtonEx(r, text, fill, ink, size, bold, radius, false);

        public static bool ButtonEx(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 14f, bool focused = false)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            float lip = r.height >= 36f ? 3.5f : 2f;
            float sink = down ? lip * 0.75f : hover ? -1f : 0f;

            // Detect whether this is a golden hero CTA vs cream/pastel secondary pill
            bool isGold = fill.r > 0.92f && fill.g > 0.76f && fill.b < 0.62f;
            Texture2D sprite = isGold ? BtnCtaGold : BtnPillCream;

            if (focused)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(UnityEngine.Time.unscaledTime * 4.5f);
                var prevC = GUI.color;
                GUI.color = WithAlpha(Sun, 0.40f * pulse);
                GUI.DrawTexture(new Rect(r.x - 18f, r.y - 12f, r.width + 36f, r.height + 24f), RadialGlow, ScaleMode.StretchToFill, true);
                GUI.color = prevC;
            }

            // Grounded pillow shadow that contracts on press (UI_NOTES.md tactile feel!)
            Fill(new Rect(r.x + 3f, r.y + lip + (down ? 0.5f : 2.5f), r.width - 6f, r.height - 2f),
                new Color(Cocoa.r, Cocoa.g, Cocoa.b, down ? .18f : .26f), Mathf.Min(radius, r.height * 0.5f));

            var face = new Rect(r.x, r.y + sink, r.width, r.height);
            if (sprite)
            {
                Color tint = isGold ? Color.white : Color.Lerp(Color.white, fill, 0.72f);
                if (!GUI.enabled) tint = WithAlpha(tint, 0.58f);
                else if (down) tint = Darken(tint, 0.06f);
                else if (hover) tint = Lighten(tint, 0.12f);
                DrawPillSlice(face, sprite, 0.24f, tint);
            }
            else
            {
                Color body = !GUI.enabled ? WithAlpha(fill, 0.55f) : down ? Darken(fill, 0.06f) : hover ? Lighten(fill, 0.14f) : fill;
                Fill(face, body, radius);
                Outline(face, Cocoa, 2f, radius);
            }

            Text(new Rect(face.x + 6f, face.y - 1f, face.width - 12f, face.height), text, size, GUI.enabled ? ink : WithAlpha(ink, 0.55f), bold, TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // Tactile Hand-Painted Circular Toy Icon Button (matches btn_item.png & wheel.png!)
        public static bool IconButton(Rect r, Texture2D icon, string caption = null, bool active = false, bool muted = false)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            float scale = down ? 0.93f : hover ? 1.07f : 1f;
            float nw = r.width * scale, nh = r.height * scale;
            var drawR = new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f + (down ? 2.5f : 0f), nw, nh);

            if (active || hover)
            {
                var prevC = GUI.color;
                GUI.color = WithAlpha(active ? Sun : Cream, active ? 0.65f : 0.45f);
                GUI.DrawTexture(new Rect(drawR.x - 10f, drawR.y - 10f, drawR.width + 20f, drawR.height + 20f), RadialGlow);
                GUI.color = prevC;
            }
            Fill(new Rect(drawR.x + 3f, drawR.y + (down ? 2f : 5f), drawR.width - 6f, drawR.height - 4f),
                new Color(Cocoa.r, Cocoa.g, Cocoa.b, .28f), drawR.height * 0.5f);

            var prev = GUI.color;
            if (muted) GUI.color = new Color(.78f, .76f, .74f, .92f);
            else if (hover) GUI.color = new Color(1.06f, 1.06f, 1.06f, 1f);
            if (icon) GUI.DrawTexture(drawR, icon, ScaleMode.ScaleToFit, true);
            else { Fill(drawR, Cream, drawR.height * 0.5f); Outline(drawR, Cocoa, 2f, drawR.height * 0.5f); }
            GUI.color = prev;

            if (active) Outline(new Rect(drawR.x - 2f, drawR.y - 2f, drawR.width + 4f, drawR.height + 4f), SunDeep, 2.6f, drawR.height * 0.5f + 2f);

            if (!string.IsNullOrEmpty(caption))
                OutlinedText(new Rect(r.center.x - 42f, r.yMax + 1f, 84f, 18f), caption, 11, Cream, Cocoa, TextAnchor.MiddleCenter, 1.6f);

            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static void Chip(Rect r, string text, Color fill, Color ink, int size = 12, bool bold = true)
        {
            if (BtnPillCream && r.width >= r.height * 1.8f)
            {
                DrawPillSlice(r, BtnPillCream, 0.24f, Color.Lerp(Color.white, fill, 0.72f));
            }
            else
            {
                float rad = r.height * 0.5f;
                Fill(r, fill, rad);
                Outline(r, WithAlpha(Cocoa, 0.78f), 1.6f, rad);
            }
            Text(r, text, size, ink, bold, TextAnchor.MiddleCenter);
        }

        public static void Bar(Rect r, float value, Color color)
        {
            float rad = r.height * 0.5f;
            Fill(r, Card, rad);
            float v = Mathf.Clamp01(value);
            if (v > 0.001f)
            {
                float fillW = Mathf.Max(r.height, r.width * v);
                Fill(new Rect(r.x, r.y, fillW, r.height), color, rad);
                Fill(new Rect(r.x + 2.5f, r.y + 1.5f, Mathf.Max(0f, fillW - 5f), Mathf.Max(2f, r.height * 0.34f)), new Color(1f, 1f, 1f, .48f), rad * 0.5f);
            }
            Outline(r, WithAlpha(Cocoa, 0.72f), 1.4f, rad);
        }

        // Arcade Kart-Style 5-Tick Stat Comparison Bar (shows live +Mint / -Coral delta on hover!)
        public static void ComparisonBar(Rect r, float current, float compare, Color baseColor)
        {
            float rad = r.height * 0.5f;
            Fill(r, Card, rad);
            float cur = Mathf.Clamp01(current);
            float cmp = Mathf.Clamp01(compare);
            float lo = Mathf.Min(cur, cmp);
            float hi = Mathf.Max(cur, cmp);
            if (hi > 0.001f)
            {
                float hiW = Mathf.Max(r.height, r.width * hi);
                Color deltaCol = cmp > cur ? Leaf : Coral;
                Fill(new Rect(r.x, r.y, hiW, r.height), Mathf.Abs(cmp - cur) > 0.005f ? deltaCol : baseColor, rad);
            }
            if (lo > 0.001f)
            {
                float loW = Mathf.Max(r.height, r.width * lo);
                Fill(new Rect(r.x, r.y, loW, r.height), baseColor, rad);
                Fill(new Rect(r.x + 3f, r.y + 2f, Mathf.Max(0f, loW - 6f), Mathf.Max(2.5f, r.height * 0.34f)), new Color(1f, 1f, 1f, .50f), rad * 0.5f);
            }
            // 4 subtle internal scale ticks (5-bar studio rhythm for instant visual comparison!)
            for (int t = 1; t < 5; t++)
                Fill(new Rect(r.x + r.width * (t * 0.2f), r.y + 2f, 1.3f, r.height - 4f), WithAlpha(Cocoa, 0.28f));
            Outline(r, WithAlpha(Cocoa, 0.78f), 1.5f, rad);
        }

        public static int Centiseconds(float seconds) =>
            !(seconds > 0) ? 0 : seconds >= 21474836 ? int.MaxValue : Mathf.FloorToInt(seconds * 100f + .5f);

        public static string Time(float seconds)
        {
            if (!(seconds > 0)) return "--:--.--";
            int cs = Centiseconds(seconds);
            return $"{cs / 6000}:{cs / 100 % 60:00}.{cs % 100:00}";
        }
    }
}
