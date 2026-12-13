using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Courses
{
    // Loads hand-painted watercolor item icons from Resources/UiArt/ (with procedural 128x128 SDF fallback
    // so icons never break even in minimal scenes) and supplies Korean Item Guide descriptions.
    public static class Course03ItemIcons
    {
        const int Size = 128;
        static readonly Color Outline = new Color(.420f, .290f, .227f, 1f); // #6B4A3A warm cocoa outline
        static readonly Texture2D[] Cache = new Texture2D[9];               // 0..7 Course03Item, 8 = Mystery star

        static readonly string[] ResourceNames =
        {
            null,                    // None -> subtle dashed star ring
            "UiArt/item_dash",       // Dash
            "UiArt/item_bubble",     // Bubble
            "UiArt/item_honey",      // Honey
            "UiArt/item_balloon",    // Balloon
            "UiArt/item_rocket",     // Rocket
            "UiArt/item_cloud",      // Cloud
            "UiArt/item_triple_dash",// TripleDash
            "UiArt/item_mystery"     // Mystery ?
        };

        public static Texture2D Get(Course03Item item) => GetIndex(Mathf.Clamp((int)item, 0, 7));
        public static Texture2D Mystery() => GetIndex(8);

        public static string Describe(Course03Item item) => item switch
        {
            Course03Item.Dash => GameLoc.T("별사탕 파워로 1.5초 동안 강력한 순간 가속!\n코너 탈출이나 지름길 돌파에 좋아요.", "こんぺいとうパワーで1.5秒間強力な瞬間加速！\nコーナー脱出やショートカットに最適です。"),
            Course03Item.TripleDash => GameLoc.T("작은 별사탕 3개를 차례대로 사용해\n3번 연속 가속할 수 있어요!", "小さなこんぺいとうを3つ順番に使って\n3回連続で加速できます！"),
            Course03Item.Bubble => GameLoc.T("반짝이는 비눗방울 보호막이 8초간\n꿀·물풍선·먹구름 공격을 1회 막아줘요.", "キラキラのシャボン玉バリアが8秒間\nハチミツ・水風船・雨雲の攻撃を1回防ぎます。"),
            Course03Item.Honey => GameLoc.T("뒤쪽에 달콤끈적한 꿀 웅덩이를 떨어뜨려\n뒤따르는 라이벌을 빙글빙글 돌게 해요.", "後ろに甘くてネバネバなハチミツの水たまりを落とし\n後続のライバルをスピンさせます。"),
            Course03Item.Balloon => GameLoc.T("앞선 라이벌을 자동으로 추적해\n펑! 터지는 유도 물풍선을 발사해요.", "前方のライバルを自動追尾して\nパシャッ！と割れる誘導水風船を発射します。"),
            Course03Item.Rocket => GameLoc.T("4초간 무적 로켓 질주! 부딪히는 상대를\n모두 튕겨내는 최강 역전 아이템이에요!", "4秒間無敵のロケット疾走！ぶつかる相手を\nみんな弾き飛ばす最強の逆転アイテムです！"),
            Course03Item.Cloud => GameLoc.T("내 앞을 달리는 모든 라이벌 머리 위에\n3초간 감속 먹구름을 띄워요!", "自分より前を走る全ライバルの頭上に\n3秒間減速の雨雲を浮かべます！"),
            _ => GameLoc.T("별사탕 아이템 박스를 통과하면 순위에 맞춘 아이템이 룰렛으로 뽑혀요.", "こんぺいとうアイテムボックスを通過すると順位に応じたアイテムがルーレットで出ます。")
        };

        public static string DropBand(Course03Item item) => item switch
        {
            Course03Item.Bubble => GameLoc.T("선두 · 방어", "上位 · 防御"),
            Course03Item.Honey => GameLoc.T("선두 · 함정", "上位 · 罠"),
            Course03Item.Dash => GameLoc.T("전 순위", "全順位"),
            Course03Item.Balloon => GameLoc.T("중위 · 추격", "中位 · 追撃"),
            Course03Item.TripleDash => GameLoc.T("중·하위 역전", "中・下位逆転"),
            Course03Item.Cloud => GameLoc.T("하위 · 광역", "下位 · 全体"),
            Course03Item.Rocket => GameLoc.T("하위 · 필살기", "下位 · 必殺技"),
            _ => ""
        };

        public static Color DropColor(Course03Item item) => item switch
        {
            Course03Item.Bubble => GameUi.SkyTop,
            Course03Item.Honey => GameUi.Sun,
            Course03Item.Dash => GameUi.Mint,
            Course03Item.Balloon => GameUi.Berry,
            Course03Item.TripleDash => GameUi.Apricot,
            Course03Item.Cloud => GameUi.Lavender,
            Course03Item.Rocket => GameUi.Coral,
            _ => GameUi.Card
        };

        static Texture2D GetIndex(int idx)
        {
            if (Cache[idx]) return Cache[idx];
            if (idx >= 0 && idx < ResourceNames.Length && !string.IsNullOrEmpty(ResourceNames[idx]))
            {
                var art = Resources.Load<Texture2D>(ResourceNames[idx]);
                if (art) { Cache[idx] = art; return art; }
            }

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

        // ------------------------------------------------------------------ SDF fallback canvas helpers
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

        static float SdStar5(Vector2 p, Vector2 center, float outerR, float innerRatio, float rotDeg, float roundness = 0.06f)
        {
            Vector2 q = Rot(p - center, rotDeg);
            float a = Mathf.Atan2(q.y, q.x) - Mathf.PI * 0.5f;
            float sector = Mathf.PI * 2f / 5f;
            float local = Mathf.Repeat(a + sector * 0.5f, sector) - sector * 0.5f;
            float t = Mathf.Abs(local) / (sector * 0.5f);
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

        // Empty slot watermark: soft warm cocoa star silhouette outline (harmonizes on Cream HUD slots)
        static void DrawEmpty(Color[] px)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = Coord(x, y);
                    float d = Mathf.Abs(SdStar5(p, Vector2.zero, 0.54f, 0.50f, 0f)) - 0.042f;
                    float a = Cov(d) * 0.30f;
                    if (a > 0.001f) Blend(px, x, y, new Color(Outline.r, Outline.g, Outline.b, a));
                }
        }

        static void DrawDash(Color[] px)
        {
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.06f, 0.0f), 0.72f, 0.50f, -8f),
                new Color(1f, .92f, .54f), new Color(1f, .76f, .34f), 0.075f, new Vector2(-0.10f, 0.22f), 0.14f);
        }

        static void DrawTripleDash(Color[] px)
        {
            PaintOutlined(px, p => SdStar5(p, new Vector2(-0.34f, 0.16f), 0.48f, 0.50f, 14f),
                new Color(1f, .74f, .80f), new Color(.96f, .54f, .64f), 0.065f, new Vector2(-0.42f, 0.28f), 0.09f);
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.36f, 0.14f), 0.48f, 0.50f, -16f),
                new Color(.64f, .86f, 1f), new Color(.42f, .72f, .96f), 0.065f, new Vector2(0.28f, 0.26f), 0.09f);
            PaintOutlined(px, p => SdStar5(p, new Vector2(0.0f, -0.18f), 0.56f, 0.50f, 0f),
                new Color(1f, .92f, .54f), new Color(1f, .76f, .34f), 0.070f, new Vector2(-0.10f, -0.04f), 0.11f);
        }

        static void DrawBubble(Color[] px)
        {
            PaintOutlined(px, p => SdCircle(p, Vector2.zero, 0.70f),
                new Color(.82f, .96f, 1f), new Color(.56f, .82f, .96f), 0.065f, new Vector2(-0.24f, 0.28f), 0.18f);
        }

        static void DrawHoney(Color[] px)
        {
            PaintOutlined(px, p => Mathf.Min(SdEllipse(p, new Vector2(0f, -0.10f), 0.62f, 0.56f), SdRoundBox(p, new Vector2(0f, 0.44f), new Vector2(0.46f, 0.14f), 0.12f)),
                new Color(1f, .86f, .38f), new Color(.94f, .62f, .20f), 0.075f, new Vector2(-0.22f, 0.08f), 0.14f);
        }

        static void DrawBalloon(Color[] px)
        {
            PaintOutlined(px, p => SdEllipse(Rot(p - new Vector2(0.02f, 0.08f), -16f), Vector2.zero, 0.54f, 0.64f),
                new Color(.98f, .74f, .78f), new Color(.94f, .56f, .62f), 0.075f, new Vector2(-0.16f, 0.30f), 0.15f);
        }

        static void DrawRocket(Color[] px)
        {
            PaintOutlined(px, p => SdEllipse(Rot(p, -45f), Vector2.zero, 0.32f, 0.68f),
                new Color(1f, .98f, .94f), new Color(.95f, .52f, .48f), 0.075f, new Vector2(-0.12f, 0.18f), 0.11f);
        }

        static void DrawCloud(Color[] px)
        {
            PaintOutlined(px, p =>
            {
                float c1 = SdCircle(p, new Vector2(-0.38f, 0.08f), 0.34f);
                float c2 = SdCircle(p, new Vector2(0.02f, 0.24f), 0.42f);
                float c3 = SdCircle(p, new Vector2(0.42f, 0.08f), 0.32f);
                return Mathf.Min(c1, Mathf.Min(c2, c3));
            }, new Color(.84f, .92f, .98f), new Color(.64f, .74f, .86f), 0.07f);
        }

        static void DrawMystery(Color[] px)
        {
            PaintOutlined(px, p => SdStar5(p, Vector2.zero, 0.72f, 0.52f, 0f),
                new Color(1f, .92f, .54f), new Color(.86f, .94f, .76f), 0.075f, new Vector2(-0.14f, 0.22f), 0.14f);
        }
    }
}
