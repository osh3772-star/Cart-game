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

    // Cozy Pastel Watercolor Storybook Design System shared across Title, Garage, Waiting Rooms, Race HUD, Pause & Results.
    // Strictly grounded in PALETTE_AND_STYLE.md & UI_NOTES.md:
    //  - Warm cocoa-espresso text (#4A3024) & hand-inked cocoa outlines (#6B4A3A) — zero cold corporate navy slabs!
    //  - Bundled OFL Korean rounded storybook typography: Jua (display/HUD/buttons) + Gowun Dodum (body copy).
    //  - Cold-press watercolor paper grain overlay, glossy puffy jelly buttons, fluttering festival bunting, and Nano Banana art.
    public static class GameUi
    {
        // Primary Storybook Art Bible Palette (PALETTE_AND_STYLE.md)
        public static readonly Color Ink = new Color(.290f, .188f, .141f);            // #4A3024 deep warm cocoa-espresso (11.4:1 contrast on Cream!)
        public static readonly Color Cocoa = new Color(.420f, .290f, .227f);          // #6B4A3A universal hand-inked warm brown outline
        public static readonly Color SkyTop = new Color(.475f, .765f, .984f);         // #79C3FB clear morning sky blue
        public static readonly Color Sky = new Color(.788f, .929f, .957f);            // #C9EDF4 pale sky & cloud tint
        public static readonly Color Meadow = new Color(.812f, .922f, .729f);         // #CFEBBA sunny meadow base
        public static readonly Color Grass = new Color(.600f, .753f, .529f);          // #99C087 mid meadow green
        public static readonly Color Leaf = new Color(.369f, .612f, .384f);           // #5E9C62 deep foliage green
        public static readonly Color Cream = new Color(1f, .976f, .929f);             // #FFF9ED warm watercolor cream paper
        public static readonly Color Card = new Color(.984f, .945f, .875f);           // #FBF1DF soft butter-oat subcard
        public static readonly Color CardBorder = new Color(.780f, .655f, .555f);     // #C7A78E warm biscuit inner rim
        public static readonly Color Mint = new Color(.525f, .860f, .745f);           // #86DBBE soft pastel mint
        public static readonly Color MintSoft = new Color(.875f, .973f, .929f);       // #DFF8ED soft mint tint
        public static readonly Color Sun = new Color(.992f, .855f, .445f);            // #FDDA71 puffy butter-yellow jelly CTA (#FCE38A family)
        public static readonly Color SunDeep = new Color(.945f, .690f, .235f);        // #F1B03C rich honey accent
        public static readonly Color SunSoft = new Color(1f, .965f, .835f);           // #FFF6D5 warm butter tint
        public static readonly Color Coral = new Color(.941f, .514f, .478f);          // #F0837A pastel coral-peach
        public static readonly Color Apricot = new Color(1f, .643f, .624f);           // #FFA49F sunset apricot-pink
        public static readonly Color Berry = new Color(.969f, .659f, .722f);          // #F7A8B8 flower strawberry pink
        public static readonly Color Lavender = new Color(.725f, .655f, .902f);       // #B9A7E6 pastel lavender
        public static readonly Color LavenderSoft = new Color(.925f, .898f, .976f);   // #ECE5F9 soft lavender tint
        public static readonly Color Muted = new Color(.502f, .392f, .337f);          // #806456 warm roasted-cocoa secondary text (5.2:1 on Cream!)
        public static readonly Color HudGlass = new Color(1f, .976f, .925f, .92f);    // warm translucent storybook cream-glass HUD card
        public static readonly Color HudRim = new Color(.420f, .290f, .227f, .92f);   // crisp warm cocoa border on HUD badges
        public static readonly Color Scrim = new Color(.24f, .18f, .15f, .44f);       // warm cocoa dim (never cold black or blue-grey!)

        // Placement Medal Colors (cozy pastel luster)
        public static readonly Color Gold = new Color(.992f, .820f, .290f);           // #FDD14A butter-gold
        public static readonly Color Silver = new Color(.780f, .886f, .953f);         // #C7E2F3 pastel sky-silver
        public static readonly Color Bronze = new Color(.945f, .667f, .475f);         // #F1AA79 warm apricot-bronze

        public static readonly Color[] BuntingPalette =
        {
            Berry, Sun, SkyTop, Meadow, Lavender, Apricot, Cream
        };

        static Font displayFont, bodyFont;
        static GUIStyle labelStyle, bodyStyle, wrapStyle;
        static Texture2D skyGrad, radialGlow, vignette, paperGrain, speedLines, headerGrad, pennantFlag;
        static Texture2D titleLogo, slotFrame, countdownCloud, crownGold, trophyGold;
        static bool artLoaded;

        public static Font Font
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
        }

        public static Texture2D TitleLogo { get { EnsureArt(); return titleLogo; } }
        public static Texture2D SlotFrame { get { EnsureArt(); return slotFrame; } }
        public static Texture2D CountdownCloud { get { EnsureArt(); return countdownCloud; } }
        public static Texture2D CrownGold { get { EnsureArt(); return crownGold; } }
        public static Texture2D TrophyGold { get { EnsureArt(); return trophyGold; } }

        public static Texture2D SkyGradient
        {
            get
            {
                if (skyGrad) return skyGrad;
                skyGrad = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var cTop = new Color(.475f, .765f, .984f); // #79C3FB
                var cMid = new Color(.808f, .937f, .969f); // #CEEFA7 sky-cloud blend
                var cBot = new Color(.898f, .953f, .839f); // #E5F3D6 sunlit pastel meadow glow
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
                var cBot = new Color(1f, .976f, .918f, .97f);
                var cTop = new Color(.895f, .961f, .992f, .97f);
                for (int y = 0; y < 32; y++)
                {
                    Color c = Color.Lerp(cBot, cTop, y / 31f);
                    headerGrad.SetPixel(0, y, c); headerGrad.SetPixel(1, y, c);
                }
                headerGrad.Apply();
                return headerGrad;
            }
        }

        // Tileable warm cold-press watercolor paper grain texture (gives cards & buttons genuine picture-book warmth).
        public static Texture2D PaperGrain
        {
            get
            {
                if (paperGrain) return paperGrain;
                const int N = 128;
                paperGrain = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (float)x / N, v = (float)y / N;
                        // Seamless periodic multi-octave grain (cold-press watercolor paper fibers + subtle pigment mottling)
                        float n1 = Mathf.Sin(u * Mathf.PI * 8f + Mathf.Cos(v * Mathf.PI * 6f)) * 0.5f + 0.5f;
                        float n2 = Mathf.Sin((u * 19f + v * 13f) * Mathf.PI) * Mathf.Cos((v * 23f - u * 11f) * Mathf.PI) * 0.5f + 0.5f;
                        uint h = (uint)(x * 374761393 + y * 668265263);
                        h = (h ^ (h >> 13)) * 1274126177u;
                        float fine = ((h ^ (h >> 16)) & 255u) / 255f;
                        float grain = n1 * 0.35f + n2 * 0.25f + fine * 0.40f;
                        // Warm sepia paper speckle with subtle alpha
                        px[y * N + x] = grain > 0.52f
                            ? new Color(1f, .99f, .95f, (grain - 0.52f) * 0.22f)
                            : new Color(Cocoa.r, Cocoa.g, Cocoa.b, (0.52f - grain) * 0.14f);
                    }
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
                        float a = Mathf.SmoothStep(0.95f, 1.50f, d) * 0.22f;
                        vignette.SetPixel(x, y, new Color(Cocoa.r, Cocoa.g, Cocoa.b, a));
                    }
                vignette.Apply();
                return vignette;
            }
        }

        // Anime/Storybook radial edge speed-lines texture (center 100% transparent so driving visibility stays spotless!).
        public static Texture2D SpeedLines
        {
            get
            {
                if (speedLines) return speedLines;
                const int W = 256, H = 144;
                speedLines = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        float nx = (x + 0.5f) / W * 2f - 1f;
                        float ny = (y + 0.5f) / H * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        if (r < 0.68f) { px[y * W + x] = Color.clear; continue; }
                        float ang = Mathf.Atan2(ny, nx);
                        // Crisp alternating pastel comic rays around perimeter
                        float s1 = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 28f)), 10f);
                        float s2 = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 43f + 1.3f)), 14f);
                        float ray = Mathf.Clamp01(s1 * 0.85f + s2 * 0.65f);
                        float radialMask = Mathf.SmoothStep(0.68f, 1.18f, r);
                        float a = ray * radialMask * 0.72f;
                        px[y * W + x] = new Color(1f, .98f, .88f, a);
                    }
                }
                speedLines.SetPixels(px);
                speedLines.Apply();
                return speedLines;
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
            // Soft storybook drifting cumulus silhouettes along the horizon
            float t = UnityEngine.Time.unscaledTime;
            Color cloudCol = new Color(1f, .992f, .965f, .52f);
            for (int i = 0; i < 5; i++)
            {
                float cx = Mathf.Repeat(i * 310f + t * (5f + (i % 3) * 2.2f), w + 320f) - 160f;
                float cy = 84f + (i % 3) * 58f;
                Fill(new Rect(cx - 72f, cy, 144f, 44f), cloudCol, 22f);
                Fill(new Rect(cx - 46f, cy - 18f, 92f, 48f), cloudCol, 24f);
            }
            // Subtle warm paper tooth over the backdrop
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), PaperGrain, new Rect(0, 0, w / 160f, h / 160f));
        }

        // Crisp anti-aliased triangular storybook pennant flag (white watercolor fill + thick warm cocoa outline),
        // tinted per-flag in BuntingPalette so festival garlands look genuinely hand-painted like the 3D track bunting!
        public static Texture2D PennantFlag
        {
            get
            {
                if (pennantFlag) return pennantFlag;
                const int W = 64, H = 48;
                pennantFlag = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[W * H];
                // Triangle vertices in normalized pixel space (top-left, top-right, bottom-tip; Texture2D y=0 is bottom!)
                Vector2 a = new Vector2(4f, H - 3f);
                Vector2 b = new Vector2(W - 4f, H - 3f);
                Vector2 c = new Vector2(W * 0.5f, 4f);
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = SdTriangle(p, a, b, c) - 2.2f; // rounded tip
                        float outCov = Mathf.Clamp01(0.5f - (d - 2.6f));
                        if (outCov <= 0.001f) { px[y * W + x] = Color.clear; continue; }
                        float fillCov = Mathf.Clamp01(0.5f - d);
                        // Subtle watercolor wash lighter near top-left, warmer near tip
                        float shade = Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01((y / (float)H) * 0.85f + (1f - x / (float)W) * 0.25f));
                        Color fillCol = new Color(shade, shade, shade, 1f);
                        Color col = Color.Lerp(Cocoa, fillCol, fillCov);
                        col.a = outCov;
                        px[y * W + x] = col;
                    }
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

        // Sunlit Storybook Festival Header Ribbon — extends full-bleed on 21:9 ultrawide monitors too!
        public static void DrawHeaderBar(float w, float height = 74f, bool withBunting = true)
        {
            const float bleed = 800f;
            Fill(new Rect(-bleed, 0, w + bleed * 2f, height + 4f), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .14f));
            GUI.DrawTexture(new Rect(-bleed, 0, w + bleed * 2f, height), HeaderGradient, ScaleMode.StretchToFill, true);
            GUI.DrawTextureWithTexCoords(new Rect(-bleed, 0, w + bleed * 2f, height), PaperGrain, new Rect(0, 0, (w + bleed * 2f) / 160f, height / 160f));
            Fill(new Rect(-bleed, height - 3f, w + bleed * 2f, 3f), Cocoa);
            Fill(new Rect(-bleed, height - 6f, w + bleed * 2f, 3f), Sun);
            if (withBunting) DrawBunting(new Rect(-bleed, 0, w + bleed * 2f, 15f), 64, UnityEngine.Time.unscaledTime, 0.90f);
        }

        // Fluttering pastel watercolor triangular festival bunting garland!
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
                Color c = WithAlpha(BuntingPalette[i % BuntingPalette.Length], opacity);
                GUI.color = c;
                GUI.DrawTexture(new Rect(fx + sway * 0.35f, r.y + 1f, seg + 1f, fh), PennantFlag, ScaleMode.StretchToFill, true);
            }
            GUI.color = prev;
        }

        // Storybook Cream Card with warm cocoa outline, grounded pillow shadow, top-left gloss, and paper grain!
        public static void CardBox(Rect r, Color? fill = null, float radius = 22f, Color? border = null, float shadowY = 6f)
        {
            Color baseCol = fill ?? Cream;
            Fill(new Rect(r.x + 1f, r.y + shadowY, r.width, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .18f), radius);
            Fill(r, baseCol, radius);
            // Subtle cold-press paper texture inside cream/pastel cards
            if (baseCol.r + baseCol.g + baseCol.b > 1.6f)
                GUI.DrawTextureWithTexCoords(new Rect(r.x + 4, r.y + 4, Mathf.Max(1, r.width - 8), Mathf.Max(1, r.height - 8)),
                    PaperGrain, new Rect(r.x / 180f, r.y / 180f, r.width / 180f, r.height / 180f));
            // Soft inner cream highlight strip along top
            if (r.height >= 44f)
                Fill(new Rect(r.x + radius * 0.6f, r.y + 3f, Mathf.Max(0, r.width - radius * 1.2f), 4f), new Color(1f, 1f, 1f, .42f), 2f);
            Outline(r, border ?? Cocoa, 2.2f, radius);
        }

        // Cozy Translucent Cream-Glass HUD Badge (high readability over BOTH sunny sky and forest/cave tracks!).
        public static void HudBox(Rect r, float radius = 18f, Color? accentRim = null)
        {
            Fill(new Rect(r.x + 1f, r.y + 3.5f, r.width, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, .26f), radius);
            Fill(r, HudGlass, radius);
            // Soft glossy jelly sheen along upper edge
            if (r.height >= 26f)
                Fill(new Rect(r.x + 8f, r.y + 3f, Mathf.Max(0, r.width - 16f), Mathf.Min(5f, r.height * 0.16f)), new Color(1f, 1f, 1f, .55f), 2.5f);
            if (accentRim.HasValue && accentRim.Value != HudRim)
            {
                Outline(new Rect(r.x + 2.5f, r.y + 2.5f, r.width - 5f, r.height - 5f), WithAlpha(accentRim.Value, .85f), 2f, Mathf.Max(4f, radius - 2.5f));
            }
            Outline(r, Cocoa, 2.3f, radius);
        }

        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label) { font = Font, wordWrap = false, clipping = TextClipping.Overflow };
            labelStyle.font = Font;
            labelStyle.fontSize = size;
            labelStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            labelStyle.alignment = anchor;
            labelStyle.normal.textColor = color;
            GUI.Label(r, text, labelStyle);
        }

        // Soft picture-book body text using Gowun Dodum for longer tips, instructions, and item descriptions.
        public static void BodyText(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (bodyStyle == null) bodyStyle = new GUIStyle(GUI.skin.label) { font = BodyFont, wordWrap = false, clipping = TextClipping.Overflow };
            bodyStyle.font = BodyFont;
            bodyStyle.fontSize = size;
            bodyStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            bodyStyle.alignment = anchor;
            bodyStyle.normal.textColor = color;
            GUI.Label(r, text, bodyStyle);
        }

        public static void WrappedText(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            if (wrapStyle == null) wrapStyle = new GUIStyle(GUI.skin.label) { font = BodyFont, wordWrap = true, clipping = TextClipping.Clip };
            wrapStyle.font = BodyFont;
            wrapStyle.fontSize = size;
            wrapStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            wrapStyle.alignment = anchor;
            wrapStyle.normal.textColor = color;
            GUI.Label(r, text, wrapStyle);
        }

        // Storybook cocoa-outlined display text (clean 8-direction outline for rank numbers, GO!, FINAL LAP!, titles over scenery).
        public static void OutlinedText(Rect r, string text, int size, Color fill, Color? outlineColor = null, TextAnchor anchor = TextAnchor.MiddleCenter, float stroke = 2.2f)
        {
            var oc = outlineColor ?? new Color(Cocoa.r, Cocoa.g, Cocoa.b, fill.a);
            float d = Mathf.Max(1.2f, stroke);
            Text(new Rect(r.x - d, r.y, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x + d, r.y, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x, r.y - d, r.width, r.height), text, size, oc, true, anchor);
            Text(new Rect(r.x, r.y + d, r.width, r.height), text, size, oc, true, anchor);
            float diag = d * 0.72f;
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

        // Tactile Puffy Storybook Jelly Button (matches btn_item.png / wheel.png: cocoa outline, bottom pillow lip, top gloss, press sink).
        public static bool Button(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 14f)
            => ButtonEx(r, text, fill, ink, size, bold, radius, false);

        public static bool ButtonEx(Rect r, string text, Color fill, Color ink, int size = 18, bool bold = true, float radius = 14f, bool focused = false)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            float lip = r.height >= 36f ? 3.5f : 2.2f;
            float sink = down ? lip * 0.72f : 0f;

            if (focused)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(UnityEngine.Time.unscaledTime * 4.5f);
                Outline(new Rect(r.x - 3.5f, r.y - 3.5f, r.width + 7f, r.height + 7f + lip * 0.4f), WithAlpha(SunDeep, pulse), 3f, radius + 3.5f);
            }

            // Grounded pillow shadow & darker jelly lip underneath (UI_NOTES.md press-sink feel!)
            if (fill.a > 0.45f)
            {
                Fill(new Rect(r.x + 1f, r.y + lip + (down ? 0.5f : 2f), r.width, r.height), new Color(Cocoa.r, Cocoa.g, Cocoa.b, down ? .18f : .22f), radius);
                Color lipCol = Darken(fill, 0.16f);
                Fill(new Rect(r.x, r.y + lip, r.width, r.height), lipCol, radius);
            }

            var face = new Rect(r.x, r.y + sink, r.width, r.height);
            Color body = !GUI.enabled ? WithAlpha(fill, 0.55f) : down ? Darken(fill, 0.05f) : hover ? Lighten(fill, 0.14f) : fill;
            Fill(face, body, radius);

            // Glossy curved jelly highlight strip across top-left of button
            if (fill.a > 0.60f && face.height >= 24f)
                Fill(new Rect(face.x + 8f, face.y + 3f, Mathf.Max(0f, face.width - 16f), Mathf.Min(6f, face.height * 0.20f)),
                    new Color(1f, 1f, 1f, hover ? 0.48f : 0.34f), 3f);

            // Signature thick warm cocoa-brown storybook outline (#6B4A3A)
            Outline(face, GUI.enabled ? Cocoa : WithAlpha(Cocoa, 0.45f), face.height >= 40f ? 2.2f : 1.7f, radius);

            Text(face, text, size, GUI.enabled ? ink : WithAlpha(ink, 0.55f), bold, TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static void Chip(Rect r, string text, Color fill, Color ink, int size = 12, bool bold = true)
        {
            float rad = r.height * 0.5f;
            Fill(r, fill, rad);
            Outline(r, WithAlpha(Cocoa, 0.72f), 1.5f, rad);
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
                Fill(new Rect(r.x + 2.5f, r.y + 1.5f, Mathf.Max(0f, fillW - 5f), Mathf.Max(2f, r.height * 0.34f)), new Color(1f, 1f, 1f, .45f), rad * 0.5f);
            }
            Outline(r, WithAlpha(Cocoa, 0.65f), 1.3f, rad);
        }

        public static string Time(float seconds) => seconds <= 0f ? "--:--.--" : $"{(int)(seconds / 60)}:{seconds % 60:00.00}";
    }
}
