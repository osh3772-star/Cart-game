using KartUnity.Courses;
using UnityEngine;

namespace KartUnity.ItemBoxes
{
    /// <summary>
    /// ScriptableObject defining a single kart racing item for the item box roulette & inventory.
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemData", menuName = "Kart/Item Data", order = 1)]
    public class ItemData : ScriptableObject
    {
        [Header("Core Item Data")]
        [Tooltip("Unique identifier for this item (e.g. star_candy_boost).")]
        public string itemId = "item_id";

        [Tooltip("Localized display name shown on the HUD.")]
        public string displayName = "아이템";

        [Tooltip("Icon sprite displayed inside the roulette and item slots.")]
        public Sprite icon;

        [Tooltip("Probability weight for weighted random selection. Higher = more frequent.")]
        [Min(0f)]
        public float weight = 10f;

        [Header("Visual & Course Integration")]
        [Tooltip("Accent color used for subtle HUD tinting and procedural fallback icons.")]
        public Color accentColor = new Color(1f, 0.898f, 0.498f, 1f);

        [Tooltip("Optional mapping into Cart-game's Course03Drive item gameplay effect.")]
        public Course03Item mappedCourseItem = Course03Item.Dash;

        [TextArea(1, 3)]
        public string description = "";

        [System.NonSerialized]
        private Sprite _fallbackSprite;

        /// <summary>
        /// Returns the assigned icon Sprite, or generates a cached Chiikawa-styled fallback Sprite at runtime.
        /// </summary>
        public Sprite GetDisplaySprite()
        {
            if (icon != null)
            {
                return icon;
            }

            if (_fallbackSprite == null)
            {
                _fallbackSprite = CreateFallbackIcon(itemId, accentColor);
            }

            return _fallbackSprite;
        }

        /// <summary>
        /// Creates a runtime ScriptableObject instance for fallback/testing when no assets are assigned.
        /// </summary>
        public static ItemData CreateRuntimeInstance(
            string id,
            string title,
            float itemWeight,
            Color tint,
            Course03Item courseItem,
            string desc)
        {
            var data = CreateInstance<ItemData>();
            data.name = "Runtime_" + id;
            data.itemId = id;
            data.displayName = title;
            data.weight = Mathf.Max(0f, itemWeight);
            data.accentColor = tint;
            data.mappedCourseItem = courseItem;
            data.description = desc;
            return data;
        }

        private static Sprite CreateFallbackIcon(string id, Color accent)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FallbackIcon_" + (string.IsNullOrEmpty(id) ? "item" : id),
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outline = new Color32(82, 58, 40, 255);      // #523A28 Cocoa Brown
            Color32 cream = new Color32(255, 253, 245, 255);     // #FFFDF5 Cream
            Color32 mainCol = accent;
            Color32 hiCol = Color.Lerp(accent, Color.white, 0.45f);
            Color32 darkCol = Color.Lerp(accent, new Color(0.32f, 0.22f, 0.15f, 1f), 0.35f);

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            string key = (id ?? string.Empty).ToLowerInvariant();
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / (half * 0.82f);
                    float ny = (y - half) / (half * 0.82f);
                    Color32 c = clear;

                    if (key.Contains("pudding"))
                    {
                        c = EvalPuddingPixel(nx, ny, mainCol, darkCol, hiCol, outline, cream);
                    }
                    else if (key.Contains("sasumata"))
                    {
                        c = EvalSasumataPixel(nx, ny, mainCol, hiCol, outline);
                    }
                    else if (key.Contains("shooting") || key.Contains("invincible") || key.Contains("meteor"))
                    {
                        c = EvalShootingStarPixel(nx, ny, mainCol, hiCol, outline);
                    }
                    else
                    {
                        // Default: Star Candy (Konpeito / 별사탕)
                        c = EvalStarCandyPixel(nx, ny, mainCol, hiCol, outline);
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Color32 EvalStarCandyPixel(float nx, float ny, Color32 mainCol, Color32 hiCol, Color32 outline)
        {
            float r = Mathf.Sqrt(nx * nx + ny * ny);
            float ang = Mathf.Atan2(ny, nx);
            float bumps = 0.62f + 0.19f * Mathf.Cos(ang * 7f);
            float d = r - bumps;
            if (d > 0.10f) return new Color32(0, 0, 0, 0);
            if (d > 0.0f) return outline;

            float highlight = Mathf.Sqrt((nx + 0.22f) * (nx + 0.22f) + (ny - 0.24f) * (ny - 0.24f));
            return highlight < 0.22f ? hiCol : mainCol;
        }

        private static Color32 EvalPuddingPixel(
            float nx,
            float ny,
            Color32 bodyCol,
            Color32 caramelCol,
            Color32 hiCol,
            Color32 outline,
            Color32 plateCol)
        {
            // Plate
            float px = nx / 0.92f;
            float py = (ny + 0.58f) / 0.18f;
            float plateD = px * px + py * py;

            // Trapezoidal pudding dome
            float wAtY = Mathf.Lerp(0.76f, 0.44f, Mathf.InverseLerp(-0.55f, 0.48f, ny));
            bool inY = ny >= -0.58f && ny <= 0.50f;
            float dx = Mathf.Abs(nx) - wAtY;
            float dyTop = ny - 0.48f;
            float dyBot = -0.55f - ny;
            float domeD = Mathf.Max(dx, Mathf.Max(dyTop, dyBot));

            if (inY && domeD <= 0.09f)
            {
                if (domeD > 0f) return outline;
                // Caramel cap with gentle drips
                float drip = 0.16f + 0.09f * Mathf.Sin(nx * 10.5f);
                if (ny > drip) return caramelCol;
                float shine = Mathf.Sqrt((nx + 0.24f) * (nx + 0.24f) + (ny + 0.05f) * (ny + 0.05f));
                return shine < 0.16f ? hiCol : bodyCol;
            }

            if (plateD <= 1.25f)
            {
                return plateD > 0.85f ? outline : plateCol;
            }

            return new Color32(0, 0, 0, 0);
        }

        private static Color32 EvalSasumataPixel(float nx, float ny, Color32 mainCol, Color32 hiCol, Color32 outline)
        {
            // Rotate 45 deg diagonal so the sasumata sits dynamically across the slot
            const float c = 0.70710678f;
            float rx = nx * c + ny * c;
            float ry = -nx * c + ny * c;

            // Shaft along ry from -0.82 to +0.16
            float shaftDist = Mathf.Max(Mathf.Abs(rx) - 0.085f, Mathf.Max(-0.82f - ry, ry - 0.18f));

            // U-shaped fork centered at (0, 0.42), radius 0.34, open at top
            float fx = rx;
            float fy = ry - 0.44f;
            float fr = Mathf.Sqrt(fx * fx + fy * fy);
            float forkDist = 99f;
            if (fy < 0.24f)
            {
                forkDist = Mathf.Abs(fr - 0.32f) - 0.075f;
            }
            else
            {
                // Prong tips
                float tipL = Mathf.Sqrt((fx + 0.32f) * (fx + 0.32f) + (fy - 0.24f) * (fy - 0.24f)) - 0.08f;
                float tipR = Mathf.Sqrt((fx - 0.32f) * (fx - 0.32f) + (fy - 0.24f) * (fy - 0.24f)) - 0.08f;
                forkDist = Mathf.Min(tipL, tipR);
            }

            float d = Mathf.Min(shaftDist, forkDist);
            if (d > 0.085f) return new Color32(0, 0, 0, 0);
            if (d > 0f) return outline;
            return rx < 0f ? hiCol : mainCol;
        }

        private static Color32 EvalShootingStarPixel(float nx, float ny, Color32 mainCol, Color32 hiCol, Color32 outline)
        {
            // Main 5-point star offset upper-right
            float sx = nx - 0.14f;
            float sy = ny - 0.10f;
            float sr = Mathf.Sqrt(sx * sx + sy * sy);
            float ang = Mathf.Atan2(sy, sx) - Mathf.PI * 0.5f;
            float starR = 0.42f + 0.22f * Mathf.Cos(ang * 5f);
            float sd = sr - starR;

            // Trailing ribbon toward bottom-left
            float tx = nx + 0.35f;
            float ty = ny + 0.35f;
            float along = (nx + ny) * 0.7071f;
            float perp = Mathf.Abs(nx - ny) * 0.7071f;
            bool inTail = along < 0.08f && along > -0.92f && perp < Mathf.Lerp(0.05f, 0.24f, Mathf.InverseLerp(-0.92f, 0.08f, along));

            if (sd <= 0.09f)
            {
                if (sd > 0f) return outline;
                return sr < 0.22f ? hiCol : mainCol;
            }

            if (inTail && (tx * tx + ty * ty) < 0.85f)
            {
                return perp > 0.16f ? outline : hiCol;
            }

            return new Color32(0, 0, 0, 0);
        }
    }
}
