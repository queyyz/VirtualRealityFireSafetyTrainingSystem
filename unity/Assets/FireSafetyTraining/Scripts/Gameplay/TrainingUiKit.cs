using UnityEngine;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    /// <summary>Small helpers shared by the training panels: Thai font, rounded boxes, colours and labels.</summary>
    public static class TrainingUiKit
    {
        // Palette (dark panel, orange accent)
        public static readonly Color PanelColor = Hex("#0E1621", 0.99f);
        public static readonly Color CardColor = Hex("#172333");
        public static readonly Color ChipColor = Hex("#22324A");
        public static readonly Color Accent = Hex("#FF8A3D");
        public static readonly Color TextMain = Hex("#F2F5F8");
        public static readonly Color TextSoft = Hex("#A9B8C9");
        public static readonly Color TextDark = Hex("#14110F");

        private static Font thaiFont;
        private static Sprite rounded;

        public static Color Hex(string html, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(html, out Color c);
            c.a = alpha;
            return c;
        }

        /// <summary>Resources path of the Thai font shipped with the game (Sarabun, SIL Open Font License).</summary>
        public const string BundledThaiFontPath = "Fonts/Sarabun-ThaiUI";

        /// <summary>The font in use has the raised tone marks <see cref="ThaiText"/> asks for; a system font does not.</summary>
        public static bool HasThaiMarks { get; private set; }

        /// <summary>
        /// Thai-capable font for every training panel. The font shipped in Resources comes first, so the
        /// Quest (Android has no guaranteed Thai system font for Unity) shows the same text as the PC.
        /// OS fonts are only a fallback for when the bundled file is missing.
        /// </summary>
        public static Font ThaiFont()
        {
            if (thaiFont != null)
                return thaiFont;
            Font bundled = Resources.Load<Font>(BundledThaiFontPath);
            if (bundled != null)
            {
                thaiFont = bundled;
                HasThaiMarks = true;
                return thaiFont;
            }
            Debug.LogWarning("Thai font missing at Resources/" + BundledThaiFontPath + ".ttf; Thai text may not show on Quest.");
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string name in new[] { "Leelawadee UI", "Leelawadee", "Tahoma", "Noto Sans Thai", "NotoSansThai", "Noto Sans Thai UI", "Sarabun" })
            {
                if (System.Array.IndexOf(installed, name) >= 0)
                {
                    thaiFont = Font.CreateDynamicFontFromOSFont(name, 32);
                    return thaiFont;
                }
            }
            thaiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return thaiFont;
        }

        /// <summary>A 9-sliced white rounded rectangle generated at runtime (no asset needed).</summary>
        public static Sprite RoundedSprite()
        {
            if (rounded != null)
                return rounded;
            const int size = 64;
            const float radius = 22f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "TrainingRoundedRect"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte alpha = (byte)(Mathf.Clamp01(radius - distance + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return rounded;
        }

        /// <summary>A box placed from the parent's top-left corner, in canvas units.</summary>
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color, bool roundedCorners = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = Place(go.GetComponent<RectTransform>(), x, y, w, h);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (roundedCorners)
            {
                image.sprite = RoundedSprite();
                image.type = Image.Type.Sliced;
            }
            return rect;
        }

        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(ThaiText));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), x, y, w, h);
            Text label = go.GetComponent<Text>();
            label.font = ThaiFont();
            label.text = text;
            label.fontSize = size;
            // The font has one weight; Unity would fake a bold one by smearing it, which blurs Thai letters.
            label.fontStyle = FontStyle.Normal;
            label.color = color;
            label.alignment = align;
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.lineSpacing = 1.1f;
            label.raycastTarget = false;
            return label;
        }

        public static RectTransform Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
