using UnityEngine;

namespace KartUnity.Courses
{
    // Crisp 128x128 procedural storybook item icons (warm cocoa #6B4A3A outline, pastel 2-tone shading, soft gloss).
    // Generated lazily once per session — zero external assets required, works identically in Editor and Windows player.
    public static class Course03ItemIcons
    {
        const int Size = 128;
        static readonly Color Outline = new Color(.36f, .24f, .19f, 1f); // #5C3D30 warm storybook cocoa outline
        static readonly Texture2D[] Cache = new Texture2D[9];            // 0..7 Course03Item, 8 = Mystery star

        public static Texture2D Get(Course03Item item) => GetIndex(Mathf.Clamp((int)item, 0, 7));
        public static Texture2D Mystery() => GetIndex(8);

        static Texture2D GetIndex(int idx)
        {
            if (Cache[idx]) return Cache[idx];
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ItemIcon_" + idx
            };
            var px = new Color[Size * Size];
            switch (idx)
            {
                case (int)Course03Item.None: DrawEmpty(px); break;
                case (int)Course03Item.Dash: DrawDash(px); break;
                case (int)Course03Item.Bubble: DrawBubble(px); break;
                case (int)Course03Item.Honey: DrawHoney(px); break;
                case (int)Course03Item.Balloon: DrawBalloon(px); break;
                case (int)Course03Item.Rocket: DrawRocket(px); break;
                case (int)Course03Item.Cloud: DrawCloud(px); break;
                case (int)Course03Item.TripleDash: DrawTripleDash(px); break;
                default: DrawMystery(px); break;
            }
            tex.SetPixels(px);
            tex.Apply();
            Cache[idx] = tex;
            return tex;
        }

        // ------------------------------------------------------------------ SDF canvas helpers ([-1, 1] space, +y up)
        static void Blend(Color[] px, int x, int y, Color src)
        {
            if (src.a <= 0.001f) return;
            int i = y * Size + x;
            Color dst = px[i];
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) { px[i] = Color.clear; return; }
            px[i] = new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        static Vector2 Coord(int x, int y) => new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
        static float Cov(float d) => Mathf.Clamp01(0.5f - d * Size * 0.45f);

        static Vector2 Rot(Vector2 p, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        static float SdCircle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float SdEllipse(Vector2 p, Vector2 c, float rx, float ry)
        {
            Vector2 d = p - c;
            float k0 = new Vector2(d.x / rx, d.y / ry).magnitude;
            float k1 = new Vector2(d.x / (rx * rx), d.y / (ry * ry)).magnitude;
            return k0 < 1e-4f ? -Mathf.Min(rx, ry) : k0 * (k0 - 1f) / Mathf.Max(k1, 1e-4f);
        }

        static float SdRoundBox(Vector2 p, Vector2 c, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - b + Vector2.one * r;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float SdSegment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(ba.sqrMagnitude, 1e-5f));
            return (pa - ba * h).magnitude - r;
        }

        // Smooth 5-pointed rounded star candy (konpeito / storybook star).
        static float SdStar5(Vector2 p, Vector2 center, float outerR, float innerRatio, float rotDeg, float roundness = 0.06f)
        {
            Vector2 q = Rot(p - center, rotDeg);
            float a = Mathf.Atan2(q.y, q.x) - Mathf.PI * 0.5f;
            float sector = Mathf.PI * 2f / 5f;
            float local = Mathf.Repeat(a + sector * 0.5f, sector) - sector * 0.5f;
            float t = Mathf.Abs(local) / (sector * 0.5f); // 0 at tip, 1 at valley
            // Smooth sinusoidal star contour with rounded tips
            float rProfile = Mathf.Lerp(outerR, outerR * innerRatio, Mathf.SmoothStep(0f, 1f, Mathf.Pow(t, 0.85f)));
            return q.magnitude - rProfile - roundness * 0.15f;
        }

        static void PaintOutlined(Color[] px, System.Func<Vector2, float> sdf, Color topCol, Color botCol, float border = 0.075f, Vector2? glossCenter = null, float glossR = 0.14f)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float d = sdf(p);
                    if (d > border + 0.05f) continue;
                    float outCov = Cov(d - border);
                    if (outCov <= 0.001f) continue;
                    float fillCov = Cov(d);
                    float grad = Mathf.Clamp01((p.y + 0.7f) / 1.4f);
                    Color fill = Color.Lerp(botCol, topCol, grad);
                    if (glossCenter.HasValue)
                    {
                        float gd = SdCircle(p, glossCenter.Value, glossR);
                        float gc = Cov(gd) * 0.65f;
                        fill = Color.Lerp(fill, Color.white, gc);
                    }
                    Color c = Color.Lerp(Outline, fill, fillCov);
                    c.a = outCov;
                    Blend(px, x, y, c);
                }
        }

        // ------------------------------------------------------------------ Individual icons
        static void DrawEmpty(Color[] px)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float d = Mathf.Abs(SdStar5(p, Vector2.zero, 0.58f, 0.50f, 0f)) - 0.035f;
                    float a = Cov(d) * 0.35f;
                    if (a > 0.001f) Blend(px, x, y, new Color(1f, .98f, .93f, a));
                }
        }

        static void DrawDash(Color[] px)
        {
            // Cheerful mint/white speed trails behind the star candy
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float s1 = SdSegment(p, new Vector2(-0.82f, 0.28f), new Vector2(-0.34f, 0.20f), 0.055f);
                    float s2 = SdSegment(p, new Vector2(-0.88f, -0.02f), new Vector2(-0.38f, -0.02f), 0.065f);
                    float s3 = SdSegment(p, new Vector2(-0.76f, -0.32f), new Vector2(-0.30f, -0.24f), 0.050f);
                    float d = Mathf.Min(s1, Mathf.Min(s2, s3));
                    float c = Cov(d);
                    if (c > 0.001f) Blend(px, x, y, new Color(.45f, .92f, .86f, c * 0.92f));
                }
            // Golden-sun star candy
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.10f, 0.02f), 0.72f, 0.48f, -10f),
                new Color(1f, .90f, .40f), new Color(1f, .62f, .24f), 0.075f, new Vector2(-0.04f, 0.22f), 0.14f);
            // Cute center twinkle
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float eyeL = SdCircle(p, new Vector2(0.01f, 0.06f), 0.052f);
                    float eyeR = SdCircle(p, new Vector2(0.21f, 0.04f), 0.052f);
                    float blushL = SdCircle(p, new Vector2(-0.08f, -0.05f), 0.065f);
                    float blushR = SdCircle(p, new Vector2(0.29f, -0.07f), 0.065f);
                    float eb = Cov(Mathf.Min(blushL, blushR));
                    if (eb > 0.001f) Blend(px, x, y, new Color(1f, .48f, .52f, eb * 0.55f));
                    float ec = Cov(Mathf.Min(eyeL, eyeR));
                    if (ec > 0.001f) Blend(px, x, y, new Color(Outline.r, Outline.g, Outline.b, ec));
                }
        }

        static void DrawTripleDash(Color[] px)
        {
            // Back left coral star, back right mint star, front center golden star
            PaintOutlined(px, p => SdStar5(p, new Vector2(-0.34f, 0.18f), 0.48f, 0.48f, 14f),
                new Color(1f, .70f, .76f), new Color(.95f, .44f, .52f), 0.065f, new Vector2(-0.42f, 0.30f), 0.09f);
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.36f, 0.16f), 0.48f, 0.48f, -16f),
                new Color(.58f, .96f, .86f), new Color(.18f, .78f, .68f), 0.065f, new Vector2(0.28f, 0.28f), 0.09f);
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.0f, -0.18f), 0.56f, 0.48f, 0f),
                new Color(1f, .92f, .44f), new Color(1f, .66f, .22f), 0.070f, new Vector2(-0.10f, -0.04f), 0.11f);
        }

        static void DrawBubble(Color[] px)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float d = SdCircle(p, Vector2.zero, 0.72f);
                    if (d > 0.12f) continue;
                    float outCov = Cov(d - 0.065f);
                    if (outCov <= 0.001f) continue;
                    float fillCov = Cov(d);
                    float r = p.magnitude / 0.72f;
                    float rim = Mathf.Pow(Mathf.Clamp01(r), 2.0f);
                    // Pastel iridescent soap-bubble sheen
                    float hueMix = Mathf.Clamp01((p.x - p.y) * 0.5f + 0.5f);
                    Color rimCol = Color.Lerp(new Color(.52f, .92f, 1f), new Color(1f, .70f, .92f), hueMix);
                    Color centerCol = new Color(.84f, .97f, 1f, 0.52f);
                    Color inner = Color.Lerp(centerCol, new Color(rimCol.r, rimCol.g, rimCol.b, 0.94f), rim);
                    // Glossy crescent highlight
                    float h1 = Cov(SdEllipse(Rot(p - new Vector2(-0.26f, 0.28f), 38f), Vector2.zero, 0.22f, 0.095f));
                    float h2 = Cov(SdCircle(p, new Vector2(0.28f, -0.26f), 0.075f));
                    inner = Color.Lerp(inner, Color.white, Mathf.Clamp01(h1 * 0.92f + h2 * 0.65f));
                    Color rimOutline = Color.Lerp(new Color(.28f, .52f, .68f, 0.95f), Outline, 0.45f);
                    Color finalCol = Color.Lerp(rimOutline, inner, fillCov);
                    finalCol.a = outCov * Mathf.Lerp(1f, inner.a, fillCov);
                    Blend(px, x, y, finalCol);
                }
            // Tiny floating mini-bubble accent
            PaintOutlined(px, p => SdCircle(p, new Vector2(0.58f, 0.56f), 0.14f),
                new Color(.82f, .97f, 1f), new Color(.52f, .86f, 1f), 0.045f, new Vector2(0.54f, 0.60f), 0.045f);
        }

        static void DrawHoney(Color[] px)
        {
            // Puddle / plump honey pot silhouette with rich golden honey glaze
            PaintOutlined(px, p =>
            {
                float pot = SdEllipse(p, new Vector2(0f, -0.10f), 0.62f, 0.56f);
                float lip = SdRoundBox(p, new Vector2(0f, 0.46f), new Vector2(0.46f, 0.14f), 0.12f);
                return Mathf.Min(pot, lip);
            }, new Color(1f, .86f, .34f), new Color(.94f, .58f, .14f), 0.075f, new Vector2(-0.22f, 0.08f), 0.14f);

            // Dripping golden honey rim + glossy drop
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float d1 = SdRoundBox(p, new Vector2(0f, 0.36f), new Vector2(0.42f, 0.12f), 0.10f);
                    float d2 = SdSegment(p, new Vector2(-0.20f, 0.32f), new Vector2(-0.20f, 0.06f), 0.085f);
                    float d3 = SdSegment(p, new Vector2(0.18f, 0.32f), new Vector2(0.18f, -0.06f), 0.095f);
                    float d4 = SdCircle(p, new Vector2(0.18f, -0.34f), 0.085f);
                    float drip = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
                    float c = Cov(drip);
                    if (c > 0.001f)
                    {
                        float shine = Cov(SdCircle(p, new Vector2(0.15f, 0.16f), 0.05f));
                        Color col = Color.Lerp(new Color(1f, .92f, .44f), Color.white, shine * 0.7f);
                        col.a = c * 0.92f;
                        Blend(px, x, y, col);
                    }
                }
        }

        static void DrawBalloon(Color[] px)
        {
            // Small knot at bottom-left
            PaintOutlined(px, p => SdEllipse(Rot(p - new Vector2(-0.44f, -0.44f), 45f), Vector2.zero, 0.13f, 0.09f),
                new Color(.42f, .76f, 1f), new Color(.26f, .56f, .92f), 0.06f);
            // Plump pastel-aqua water balloon body tilted slightly
            PaintOutlined(px, p => SdEllipse(Rot(p - new Vector2(0.04f, 0.06f), -32f), Vector2.zero, 0.56f, 0.66f),
                new Color(.68f, .92f, 1f), new Color(.26f, .64f, .98f), 0.075f, new Vector2(-0.14f, 0.30f), 0.15f);
            // Splash droplets around top-right
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float s1 = SdCircle(p, new Vector2(0.64f, 0.54f), 0.075f);
                    float s2 = SdCircle(p, new Vector2(0.76f, 0.28f), 0.055f);
                    float c = Cov(Mathf.Min(s1, s2));
                    if (c > 0.001f) Blend(px, x, y, new Color(.72f, .94f, 1f, c));
                }
        }

        static void DrawRocket(Color[] px)
        {
            // Flame puff at bottom-left
            PaintOutlined(px, p =>
            {
                Vector2 q = Rot(p - new Vector2(-0.46f, -0.46f), 45f);
                return SdEllipse(q, Vector2.zero, 0.20f, 0.30f);
            }, new Color(1f, .92f, .40f), new Color(1f, .46f, .24f), 0.06f);

            // Striped candy rocket tilted 45 deg pointing top-right
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    Vector2 q = Rot(p - new Vector2(0.04f, 0.04f), 45f); // +y is nose
                    float body = SdRoundBox(q, new Vector2(0f, -0.06f), new Vector2(0.28f, 0.44f), 0.14f);
                    float nose = SdEllipse(q, new Vector2(0f, 0.38f), 0.28f, 0.36f);
                    float finL = SdEllipse(q - new Vector2(-0.28f, -0.34f), Vector2.zero, 0.16f, 0.22f);
                    float finR = SdEllipse(q - new Vector2(0.28f, -0.34f), Vector2.zero, 0.16f, 0.22f);
                    float d = Mathf.Min(Mathf.Min(body, nose), Mathf.Min(finL, finR));
                    float outCov = Cov(d - 0.072f);
                    if (outCov <= 0.001f) continue;
                    float fillCov = Cov(d);
                    bool stripe = Mathf.FloorToInt((q.y + 1f) * 5.2f) % 2 == 0;
                    Color fill = q.y > 0.38f || Mathf.Min(finL, finR) < body
                        ? new Color(.98f, .42f, .62f)
                        : (stripe ? new Color(1f, .52f, .70f) : new Color(1f, .98f, .94f));
                    float hl = Cov(SdEllipse(q - new Vector2(-0.10f, 0.10f), Vector2.zero, 0.07f, 0.32f));
                    fill = Color.Lerp(fill, Color.white, hl * 0.5f);
                    Color c = Color.Lerp(Outline, fill, fillCov);
                    c.a = outCov;
                    Blend(px, x, y, c);
                }
        }

        static void DrawCloud(Color[] px)
        {
            // Raindrops + lightning bolt underneath
            PaintOutlined(px, p =>
            {
                float b1 = SdSegment(p, new Vector2(0.06f, -0.10f), new Vector2(-0.10f, -0.44f), 0.07f);
                float b2 = SdSegment(p, new Vector2(-0.10f, -0.44f), new Vector2(0.10f, -0.44f), 0.065f);
                float b3 = SdSegment(p, new Vector2(0.10f, -0.44f), new Vector2(-0.06f, -0.78f), 0.065f);
                return Mathf.Min(b1, Mathf.Min(b2, b3));
            }, new Color(1f, .92f, .38f), new Color(1f, .72f, .18f), 0.045f);

            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float r1 = SdSegment(p, new Vector2(-0.42f, -0.34f), new Vector2(-0.48f, -0.56f), 0.055f);
                    float r2 = SdSegment(p, new Vector2(0.44f, -0.34f), new Vector2(0.38f, -0.56f), 0.055f);
                    float rc = Cov(Mathf.Min(r1, r2));
                    if (rc > 0.001f) Blend(px, x, y, new Color(.48f, .78f, 1f, rc));
                }

            // Fluffy pastel-slate storm cloud
            PaintOutlined(px, p =>
            {
                float c0 = SdCircle(p, new Vector2(0f, 0.24f), 0.36f);
                float c1 = SdCircle(p, new Vector2(-0.36f, 0.08f), 0.28f);
                float c2 = SdCircle(p, new Vector2(0.36f, 0.08f), 0.28f);
                float baseBar = SdRoundBox(p, new Vector2(0f, -0.02f), new Vector2(0.46f, 0.18f), 0.14f);
                return Mathf.Min(Mathf.Min(c0, c1), Mathf.Min(c2, baseBar));
            }, new Color(.70f, .74f, .88f), new Color(.45f, .49f, .64f), 0.072f, new Vector2(-0.14f, 0.36f), 0.12f);
        }

        static void DrawMystery(Color[] px)
        {
            PaintOutlined(px, p => SdStar5(p, Vector2.zero, 0.74f, 0.52f, 0f),
                new Color(.68f, .94f, 1f), new Color(.64f, .54f, .92f), 0.075f, new Vector2(-0.14f, 0.26f), 0.14f);
            // White "?" mark in the middle
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float arc = Mathf.Abs(SdCircle(p, new Vector2(0f, 0.14f), 0.18f)) - 0.065f;
                    if (p.y < 0.06f && p.x < 0.0f) arc = 1f;
                    float stem = SdSegment(p, new Vector2(0.14f, 0.04f), new Vector2(0f, -0.10f), 0.065f);
                    float dot = SdCircle(p, new Vector2(0f, -0.28f), 0.07f);
                    float d = Mathf.Min(Mathf.Min(arc, stem), dot);
                    float c = Cov(d);
                    if (c > 0.001f) Blend(px, x, y, new Color(1f, 1f, 1f, c));
                }
        }
    }
}
