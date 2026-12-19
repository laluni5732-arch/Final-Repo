using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>Shared colours, code-generated sprites and small uGUI factory helpers used by every HUD piece.</summary>
    public static class HUDTheme
    {
        // The meaningful colours come from the player's palette (Options > Accessibility, see GameColors).
        public static Color Accent => GameColors.Accent;      // neon cyan by default
        public static Color Hot => GameColors.Danger;         // hot pink / damage
        public static Color Warn => GameColors.Warning;       // amber
        public static Color Heal => GameColors.Positive;
        // Note: the project renders in Linear colour space, where UI alpha blends in linear light, so
        // semi-transparent darks look much lighter than their alpha suggests. Windows are kept opaque.
        public static readonly Color PanelBg = new Color(0.03f, 0.04f, 0.065f, 1f);
        public static readonly Color SlotBg = new Color(0.07f, 0.085f, 0.12f, 0.9f);
        public static readonly Color SlotBgHover = new Color(0.11f, 0.14f, 0.19f, 0.95f);
        public static readonly Color TrackBg = new Color(0.05f, 0.07f, 0.1f, 0.92f);
        public static readonly Color TextMain = new Color(0.92f, 0.96f, 1f, 1f);
        public static readonly Color TextDim = new Color(0.52f, 0.6f, 0.68f, 1f);

        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }

        public static Color RarityColor(ItemRarity r) => r switch
        {
            ItemRarity.Uncommon => new Color(0.35f, 0.9f, 0.45f),
            ItemRarity.Rare => new Color(0.3f, 0.62f, 1f),
            ItemRarity.Epic => new Color(0.78f, 0.4f, 1f),
            ItemRarity.Legendary => new Color(1f, 0.66f, 0.18f),
            _ => new Color(0.72f, 0.75f, 0.8f),
        };

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---------------------------------------------------------------- font

        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        // ---------------------------------------------------------------- sprites

        static Sprite _panel, _frame, _glow, _vignette;

        /// <summary>Rounded, 9-sliced solid panel.</summary>
        public static Sprite Panel { get { if (_panel == null) _panel = MakeRounded(false); return _panel; } }

        /// <summary>Rounded, 9-sliced 1.6 px outline.</summary>
        public static Sprite Frame { get { if (_frame == null) _frame = MakeRounded(true); return _frame; } }

        /// <summary>Soft radial glow.</summary>
        public static Sprite Glow { get { if (_glow == null) _glow = MakeRadial(64, 0f, 1f, 2f, false); return _glow; } }

        /// <summary>Transparent centre, opaque edges: stretch over the screen for hit flashes.</summary>
        public static Sprite Vignette { get { if (_vignette == null) _vignette = MakeRadial(128, 0.55f, 1.25f, 1.4f, true); return _vignette; } }

        static Texture2D NewTex(int n, string name)
        {
            return new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
        }

        static Sprite MakeRounded(bool frameOnly)
        {
            const int n = 32;
            const float radius = 7f, thickness = 1.6f;
            var tex = NewTex(n, frameOnly ? "HUD_Frame" : "HUD_Panel");
            var px = new Color32[n * n];
            var c = new Vector2(n * 0.5f, n * 0.5f);
            var half = new Vector2(n * 0.5f - 0.5f, n * 0.5f - 0.5f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = SDF.Box(new Vector2(x + 0.5f, y + 0.5f), c, half, 0f, radius);
                float a = Mathf.Clamp01(0.5f - d);
                if (frameOnly) a *= Mathf.Clamp01(0.5f + d + thickness);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        static Sprite MakeRadial(int n, float inner, float outer, float power, bool invert)
        {
            var tex = NewTex(n, invert ? "HUD_Vignette" : "HUD_Glow");
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float t = Mathf.Clamp01((d - inner) / (outer - inner));
                float a = invert ? Mathf.Pow(t, power) : Mathf.Pow(1f - t, power);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        // ---------------------------------------------------------------- uGUI factory helpers

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchors the rect to a single point of its parent.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretches the rect over its parent with an inset (negative = bleed outside).</summary>
        public static RectTransform Fill(this RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color,
                                 TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            UIAccess.Style(t, size);   // Options ▸ Interface: text size / high contrast
            return t;
        }

        /// <summary>Screen pixel → local point in <paramref name="rt"/>, for Overlay and Camera-space canvases alike.</summary>
        public static bool ScreenToLocal(RectTransform rt, Vector2 screenPos, out Vector2 local)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, cam, out local);
        }

        public static Shadow AddShadow(Graphic g, float distance = 1.5f, float alpha = 0.85f)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, alpha);
            s.effectDistance = new Vector2(distance, -distance);
            return s;
        }
    }
}
