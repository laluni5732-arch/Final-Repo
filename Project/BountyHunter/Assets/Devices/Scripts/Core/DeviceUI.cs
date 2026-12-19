using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// Fonts used by the device UI. They live in Devices/Resources/Devices/Fonts (Orbitron + Rajdhani, SIL Open
    /// Font License); if they are missing everything falls back to Unity's built-in font.
    /// </summary>
    public static class DeviceFonts
    {
        static Font _display, _heavy, _body, _bodyBold, _builtin;

        /// <summary>Wide techno headings and labels (Orbitron Bold; plain Rajdhani Bold with Options ▸ Interface ▸ Readable Font).</summary>
        public static Font Display => GameHUD.UIAccess.ReadableFont ? BodyBold : Load(ref _display, "Devices/Fonts/Orbitron-Bold");
        /// <summary>Logos and big numbers (Orbitron Black; Rajdhani Bold with the readable font).</summary>
        public static Font Heavy => GameHUD.UIAccess.ReadableFont ? BodyBold : Load(ref _heavy, "Devices/Fonts/Orbitron-Black");
        /// <summary>Body copy (Rajdhani Medium).</summary>
        public static Font Body => Load(ref _body, "Devices/Fonts/Rajdhani-Medium");
        /// <summary>Bold body copy and values (Rajdhani Bold).</summary>
        public static Font BodyBold => Load(ref _bodyBold, "Devices/Fonts/Rajdhani-Bold");

        static Font Load(ref Font f, string path)
        {
            if (f != null) return f;
            f = Resources.Load<Font>(path);
            if (f == null)
            {
                if (_builtin == null) _builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                f = _builtin;
            }
            return f;
        }
    }

    /// <summary>Colours of a button: background (normal / hover / pressed), border and label.</summary>
    public struct ButtonLook
    {
        public Color bg, bgHover, bgPressed, border, text;
        /// <summary>Background shape: null = square, or <see cref="DeviceUI.Chamfer"/>, <see cref="DeviceUI.Round"/>.</summary>
        public Sprite shape;

        /// <summary>Thin coloured border on a dark background (fills in a little on hover).</summary>
        public static ButtonLook Outline(Color accent, Color dark) => new ButtonLook
        {
            bg = dark, bgHover = Color.Lerp(dark, accent, 0.18f), bgPressed = Color.Lerp(dark, accent, 0.32f),
            border = accent, text = Color.Lerp(accent, Color.white, 0.35f),
        };

        /// <summary>Solid fill.</summary>
        public static ButtonLook Solid(Color fill, Color text) => new ButtonLook
        {
            bg = fill, bgHover = Color.Lerp(fill, Color.white, 0.15f), bgPressed = Color.Lerp(fill, Color.black, 0.2f),
            border = Color.clear, text = text,
        };
    }

    /// <summary>Colours of a text input field.</summary>
    public struct InputLook
    {
        public Color bg, bgFocus, border, text, placeholder, caret;

        public static InputLook Default(Color accent) => new InputLook
        {
            bg = new Color(0.03f, 0.06f, 0.09f), bgFocus = new Color(0.045f, 0.09f, 0.13f),
            border = Color.Lerp(accent, Color.black, 0.55f), text = new Color(0.9f, 0.97f, 1f),
            placeholder = new Color(0.35f, 0.47f, 0.56f), caret = accent,
        };
    }

    /// <summary>
    /// Small uGUI toolkit for device apps: code-generated sprites, text, buttons, input fields, scroll views and
    /// layout helpers. Everything is plain uGUI, so you can also build app UI any other way you like.
    /// </summary>
    public static class DeviceUI
    {
        // ================================================================== sprites

        static Sprite _border, _border2, _chamfer, _chamferBorder, _round, _roundBorder, _circle, _ring, _gradV, _gradH, _glow;

        /// <summary>9-sliced 1 px square outline.</summary>
        public static Sprite Border => _border != null ? _border : (_border = MakeSquareBorder(1));
        /// <summary>9-sliced 2 px square outline.</summary>
        public static Sprite Border2 => _border2 != null ? _border2 : (_border2 = MakeSquareBorder(2));
        /// <summary>9-sliced solid shape with 45 degree cut corners (like the HSC tabs).</summary>
        public static Sprite Chamfer => _chamfer != null ? _chamfer : (_chamfer = MakeShape("Chamfer", 40, 14, ChamferSdf, false));
        public static Sprite ChamferBorder => _chamferBorder != null ? _chamferBorder : (_chamferBorder = MakeShape("ChamferBorder", 40, 14, ChamferSdf, true));
        /// <summary>9-sliced rounded rectangle.</summary>
        public static Sprite Round => _round != null ? _round : (_round = MakeShape("Round", 48, 20, RoundSdf, false));
        public static Sprite RoundBorder => _roundBorder != null ? _roundBorder : (_roundBorder = MakeShape("RoundBorder", 48, 20, RoundSdf, true));
        /// <summary>Filled circle.</summary>
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeShape("Circle", 64, 0, (p, n) => (p - new Vector2(n, n) * 0.5f).magnitude - n * 0.5f + 1f, false));
        /// <summary>Thin circle outline (scale it to any size).</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeShape("Ring", 256, 0, (p, n) => Mathf.Abs((p - new Vector2(n, n) * 0.5f).magnitude - (n * 0.5f - 3f)) - 1.1f, false));
        /// <summary>Vertical gradient: opaque at the top, transparent at the bottom.</summary>
        public static Sprite GradientV => _gradV != null ? _gradV : (_gradV = MakeGradient(true));
        /// <summary>Horizontal glow line: transparent at both ends, opaque in the middle.</summary>
        public static Sprite GradientH => _gradH != null ? _gradH : (_gradH = MakeGradient(false));
        /// <summary>Soft radial glow.</summary>
        public static Sprite Glow => _glow != null ? _glow : (_glow = MakeShape("Glow", 64, 0, (p, n) => 0f, false, (p, n) =>
        {
            float d = (p - new Vector2(n, n) * 0.5f).magnitude / (n * 0.5f);
            return Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
        }));

        static Texture2D NewTex(int w, int h, string name) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "Device_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
        };

        static Sprite ToSprite(Texture2D tex, Vector4 border)
        {
            var s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = tex.name;
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        static Sprite MakeSquareBorder(int px)
        {
            const int n = 8;
            var tex = NewTex(n, n, "Border" + px);
            var c = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool edge = x < px || y < px || x >= n - px || y >= n - px;
                c[y * n + x] = new Color32(255, 255, 255, (byte)(edge ? 255 : 0));
            }
            tex.SetPixels32(c);
            tex.filterMode = FilterMode.Point;
            tex.Apply(false, true);
            return ToSprite(tex, new Vector4(px + 1, px + 1, px + 1, px + 1));
        }

        static float ChamferSdf(Vector2 p, int n)
        {
            var q = new Vector2(Mathf.Abs(p.x - n * 0.5f), Mathf.Abs(p.y - n * 0.5f));
            float h = n * 0.5f - 0.5f, cut = 11f;
            float box = Mathf.Max(q.x - h, q.y - h);
            float diag = (q.x + q.y - (2f * h - cut)) * 0.70710678f;
            return Mathf.Max(box, diag);
        }

        static float RoundSdf(Vector2 p, int n)
        {
            float r = 16f, h = n * 0.5f - 0.5f;
            var q = new Vector2(Mathf.Abs(p.x - n * 0.5f), Mathf.Abs(p.y - n * 0.5f)) - new Vector2(h - r, h - r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static Sprite MakeShape(string name, int n, int border, Func<Vector2, int, float> sdf, bool outline, Func<Vector2, int, float> alphaFn = null)
        {
            var tex = NewTex(n, n, name);
            var c = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float a;
                if (alphaFn != null) a = alphaFn(p, n);
                else
                {
                    float d = sdf(p, n);
                    a = Mathf.Clamp01(0.5f - d);
                    if (outline) a *= Mathf.Clamp01(0.5f + d + 1.5f);
                }
                c[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
            tex.SetPixels32(c);
            tex.Apply(false, true);
            return ToSprite(tex, new Vector4(border, border, border, border));
        }

        static Sprite MakeGradient(bool vertical)
        {
            int w = vertical ? 4 : 128, h = vertical ? 128 : 4;
            var tex = NewTex(w, h, vertical ? "GradV" : "GradH");
            var c = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = vertical ? (y + 0.5f) / h : 1f - Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                if (!vertical) a = Mathf.SmoothStep(0f, 1f, a);
                c[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(c);
            tex.Apply(false, true);
            return ToSprite(tex, Vector4.zero);
        }

        // ================================================================== rects & layout

        public static RectTransform Rect(Transform parent, string name = "Rect")
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchors the rect to one point of its parent (anchor, pivot, position, size).</summary>
        public static RectTransform Anchor(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretches the rect over its parent with insets (left, top, right, bottom).</summary>
        public static RectTransform FillParent(this RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>A strip along the top of the parent, <paramref name="height"/> tall, <paramref name="y"/> down from the top.</summary>
        public static RectTransform TopStrip(this RectTransform rt, float y, float height, float left = 0f, float right = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -y - height);
            rt.offsetMax = new Vector2(-right, -y);
            return rt;
        }

        public static Color Alpha(this Color c, float a) { c.a = a; return c; }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : Color.magenta;

        /// <summary>
        /// Adds (or gets) a LayoutElement. Pass -1 to leave a value unset. Flexible sizes default to 0 (don't
        /// stretch), so rows of buttons etc. never grow just because a nested layout group asked for it;
        /// pass 1 to let an element take up spare space.
        /// </summary>
        public static LayoutElement Layout(this Component c, float preferredHeight = -1f, float preferredWidth = -1f,
                                           float flexibleWidth = 0f, float flexibleHeight = 0f, float minHeight = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.preferredWidth = preferredWidth;
            le.flexibleWidth = flexibleWidth;
            le.flexibleHeight = flexibleHeight;
            le.minHeight = minHeight;
            return le;
        }

        /// <summary>Vertical stack: children fill the width, height from their preferred size.</summary>
        public static VerticalLayoutGroup VStack(Component c, float spacing = 0f, RectOffset padding = null, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset(0, 0, 0, 0);
            v.childAlignment = align;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>Horizontal row: children get their preferred / flexible widths and fill the height.</summary>
        public static HorizontalLayoutGroup HStack(Component c, float spacing = 0f, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = padding ?? new RectOffset(0, 0, 0, 0);
            h.childAlignment = align;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return h;
        }

        /// <summary>Makes a rect grow to fit its layout content vertically.</summary>
        public static void FitHeight(Component c)
        {
            var f = c.gameObject.GetComponent<ContentSizeFitter>();
            if (f == null) f = c.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        // ================================================================== graphics

        public static Image Img(Transform parent, Color color, Sprite sprite = null, string name = "Image", bool raycast = false)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Panel: solid background plus a 1 px border (pass Color.clear for none).</summary>
        public static Image Panel(Transform parent, Color bg, Color border, string name = "Panel", Sprite shape = null)
        {
            var img = Img(parent, bg, shape, name);
            if (border.a > 0f)
            {
                var b = Img(img.transform, border, shape == Chamfer ? ChamferBorder : shape == Round ? RoundBorder : Border, "Border");
                b.rectTransform.FillParent();
                b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            return img;
        }

        public static Text Text(Transform parent, string text, Font font, int size, Color color,
                                TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false, string name = "Text")
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : DeviceFonts.Body;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            GameHUD.UIAccess.Style(t, size);   // Options ▸ Interface: text size / high contrast
            return t;
        }

        /// <summary>"WANTED // CASE" → "W A N T E D   / /   C A S E": fakes the wide letter spacing of small caps labels.</summary>
        public static string Track(string s)
        {
            if (string.IsNullOrEmpty(s) || !GameHUD.UIAccess.SpaceLetters) return s;
            var sb = new StringBuilder(s.Length * 2 + 4);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == ' ') { sb.Append("   "); continue; }
                sb.Append(ch);
                if (i < s.Length - 1 && s[i + 1] != ' ') sb.Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>Soft neon glow around a text (a few outline passes).</summary>
        public static void AddGlow(Graphic g, Color color, float strength = 1f)
        {
            var a = g.gameObject.AddComponent<Outline>();
            a.effectColor = color.Alpha(0.32f * strength);
            a.effectDistance = new Vector2(1.6f, 1.6f);
            var b = g.gameObject.AddComponent<Outline>();
            b.effectColor = color.Alpha(0.14f * strength);
            b.effectDistance = new Vector2(3.6f, 3.6f);
        }

        public static void Shadow(Graphic g, float distance = 2f, float alpha = 0.8f)
        {
            var s = g.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, alpha);
            s.effectDistance = new Vector2(distance, -distance);
        }

        // ================================================================== controls

        public static Button Button(Transform parent, string label, ButtonLook look, Action onClick, Font font = null, int size = 15, string name = null)
        {
            var rt = Rect(parent, name ?? ("Button " + label));
            // Built inactive so the Button starts in its real colours instead of fading in from white.
            rt.gameObject.SetActive(false);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = look.shape;
            bg.type = look.shape != null && look.shape.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = Color.white;
            bg.raycastTarget = true;
            if (look.border.a > 0f)
            {
                var b = Img(rt, look.border, look.shape == Chamfer ? ChamferBorder : look.shape == Round ? RoundBorder : Border, "Border");
                b.rectTransform.FillParent();
                b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            var t = Text(rt, label, font != null ? font : DeviceFonts.Display, size, look.text, TextAnchor.MiddleCenter, false, "Label");
            t.rectTransform.FillParent(8f, 0f, 8f, 0f);
            t.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.colors = Tints(look.bg, look.bgHover, look.bgPressed);
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => { DeviceSounds.Click(); onClick(); });
            rt.gameObject.SetActive(true);
            return btn;
        }

        /// <summary>Makes any rect clickable (transparent hit area), optionally tinting a graphic on hover.</summary>
        public static Button Clickable(RectTransform rt, Action onClick, Graphic hoverTarget = null, Color? normal = null, Color? hover = null)
        {
            var hit = rt.GetComponent<Image>();
            if (hit == null)
            {
                hit = rt.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
            }
            hit.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.targetGraphic = hit;
            if (hoverTarget != null)
            {
                var h = rt.gameObject.AddComponent<UIHover>();
                h.target = hoverTarget;
                h.normal = normal ?? hoverTarget.color;
                h.hover = hover ?? Color.Lerp(hoverTarget.color, Color.white, 0.25f);
            }
            if (onClick != null) btn.onClick.AddListener(() => { DeviceSounds.Click(); onClick(); });
            return btn;
        }

        public static ColorBlock Tints(Color normal, Color hover, Color pressed)
        {
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = normal;
            cb.highlightedColor = hover;
            cb.pressedColor = pressed;
            cb.selectedColor = normal;
            cb.disabledColor = Color.Lerp(normal, Color.black, 0.4f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.06f;
            return cb;
        }

        /// <summary>Single-line text input with a border. Password fields mask their text.</summary>
        public static InputField Input(Transform parent, string placeholder, InputLook look, bool password = false,
                                       int size = 20, int characterLimit = 32, string name = "Input")
        {
            var rt = Rect(parent, name);
            rt.gameObject.SetActive(false);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = Color.white;
            bg.raycastTarget = true;
            var border = Img(rt, look.border, Border, "Border");
            border.rectTransform.FillParent();
            var area = Rect(rt, "Text Area").FillParent(14f, 4f, 14f, 4f);
            area.gameObject.AddComponent<RectMask2D>();

            var ph = Text(area, placeholder, DeviceFonts.Body, size, look.placeholder, TextAnchor.MiddleLeft, false, "Placeholder");
            ph.rectTransform.FillParent();
            ph.horizontalOverflow = HorizontalWrapMode.Wrap;

            var trt = Rect(area, "Text").FillParent();
            var tx = trt.gameObject.AddComponent<Text>();
            tx.font = DeviceFonts.Body;
            tx.fontSize = size;
            tx.color = look.text;
            tx.alignment = TextAnchor.MiddleLeft;
            tx.supportRichText = false;

            var f = rt.gameObject.AddComponent<InputField>();
            f.textComponent = tx;
            f.placeholder = ph;
            f.targetGraphic = bg;
            f.colors = Tints(look.bg, Color.Lerp(look.bg, look.bgFocus, 0.5f), look.bgFocus);
            var cb = f.colors;
            cb.selectedColor = look.bgFocus;
            f.colors = cb;
            f.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Standard;
            f.lineType = InputField.LineType.SingleLine;
            f.characterLimit = characterLimit;
            f.customCaretColor = true;
            f.caretColor = look.caret;
            f.caretWidth = 2;
            f.selectionColor = look.caret.Alpha(0.35f);
            f.navigation = new Navigation { mode = Navigation.Mode.None };
            rt.gameObject.SetActive(true);
            return f;
        }

        /// <summary>
        /// Vertical scroll view. Add children to <paramref name="content"/>; they stack top to bottom
        /// (give them a LayoutElement / <see cref="Layout"/> height).
        /// </summary>
        public static ScrollRect Scroll(Transform parent, out RectTransform content, float spacing = 16f, RectOffset padding = null,
                                        Color? barColor = null, string name = "Scroll")
        {
            var rt = Rect(parent, name);
            rt.gameObject.SetActive(false);
            var sr = rt.gameObject.AddComponent<ScrollRect>();

            var vp = Rect(rt, "Viewport").FillParent(0f, 0f, 12f, 0f);
            vp.gameObject.AddComponent<RectMask2D>();
            var hit = vp.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            content = Rect(vp, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VStack(content, spacing, padding, TextAnchor.UpperCenter);
            FitHeight(content);

            var bar = barColor ?? new Color(0.25f, 0.55f, 0.7f);
            var sbRt = Rect(rt, "Scrollbar");
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.sizeDelta = new Vector2(6f, 0f);
            sbRt.anchoredPosition = Vector2.zero;
            var track = sbRt.gameObject.AddComponent<Image>();
            track.color = Color.Lerp(bar, Color.black, 0.8f);
            var slide = Rect(sbRt, "Sliding Area").FillParent();
            var handle = Rect(slide, "Handle").FillParent();
            var hImg = handle.gameObject.AddComponent<Image>();
            hImg.color = bar;
            var sb = sbRt.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handle;
            sb.targetGraphic = hImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.navigation = new Navigation { mode = Navigation.Mode.None };

            sr.viewport = vp;
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 12f;
            sr.inertia = true;
            sr.decelerationRate = 0.08f;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            rt.gameObject.SetActive(true);
            return sr;
        }

        /// <summary>Selects an input field and puts the caret at the end.</summary>
        public static void Focus(InputField f)
        {
            if (f == null) return;
            f.Select();
            f.ActivateInputField();
        }
    }

    /// <summary>Changes a graphic's colour while the pointer is over this object.</summary>
    public class UIHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Graphic target;
        public Color normal, hover;

        public void OnPointerEnter(PointerEventData e) { if (target != null) target.color = hover; }
        public void OnPointerExit(PointerEventData e) { if (target != null) target.color = normal; }
        void OnDisable() { if (target != null) target.color = normal; }
    }

    /// <summary>UI sounds (reuses the synthesised GameHUD sounds, so no audio files are needed).</summary>
    public static class DeviceSounds
    {
        /// <summary>When this says true, button clicks make no sound (set by the menus: main menu and pause menu are silent).</summary>
        public static Func<bool> Silent;

        public static void Click()
        {
            if (Silent != null && Silent()) return;
            GameHUD.HUDAudio.Play(GameHUD.HUDAudio.UIClick, 0.55f, 1.25f);
        }
        // Windows open and close without a sound (the old "whoosh" was taken out of the game at the player's request).
        public static void Deny() => GameHUD.HUDAudio.Play(GameHUD.HUDAudio.Deny, 0.7f);
        public static void Success() => GameHUD.HUDAudio.Play(GameHUD.HUDAudio.Pickup, 0.8f, 1.1f);
        public static void Cash() => GameHUD.HUDAudio.Play(GameHUD.HUDAudio.HealSound, 0.9f, 1.35f);
    }
}
