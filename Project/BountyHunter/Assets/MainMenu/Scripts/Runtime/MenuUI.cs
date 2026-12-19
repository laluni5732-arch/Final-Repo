using System;
using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>Colours, fonts, sprites and small builders shared by the main menu, options, pause and loading screens.</summary>
    public static class MenuTheme
    {
        public static Color Accent => HUDTheme.Accent;
        public static Color Hot => HUDTheme.Hot;
        public static readonly Color Text = new Color(0.92f, 0.96f, 1f, 1f);
        public static readonly Color Dim = new Color(0.62f, 0.70f, 0.79f, 1f);
        public static readonly Color Faint = new Color(0.34f, 0.41f, 0.49f, 1f);
        public static readonly Color PanelBg = new Color(0.02f, 0.03f, 0.05f, 0.95f);
        public static readonly Color RowBg = new Color(1f, 1f, 1f, 0.015f);
        public static readonly Color Track = new Color(0.1f, 0.14f, 0.19f, 1f);

        public static Font Title => DeviceFonts.Heavy;
        public static Font Display => DeviceFonts.Display;
        public static Font Body => DeviceFonts.Body;
        public static Font BodyBold => DeviceFonts.BodyBold;

        /// <summary>Screen-space overlay canvas scaled for 1920x1080.</summary>
        public static Canvas MakeCanvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();
        }

        // Main menu and pause menu buttons are silent (no click or hover blips).
        public static void HoverSound() { }
        public static void ClickSound() { }

        // ================================================================== sprites

        static Sprite _fadeRight, _fadeUp, _chevron, _pill;

        /// <summary>Opaque on the left 40%, then fading out to the right. (Steep on purpose: in the project's Linear
        /// colour space a soft dark fade barely darkens a bright picture.)</summary>
        public static Sprite FadeRight => _fadeRight != null ? _fadeRight : (_fadeRight = Paint("FadeRight", 256, 4, (x, y) => Smooth(Mathf.Clamp01((1f - x) * 1.7f))));
        /// <summary>Opaque at the bottom, fading out upwards.</summary>
        public static Sprite FadeUp => _fadeUp != null ? _fadeUp : (_fadeUp = Paint("FadeUp", 4, 256, (x, y) => Smooth(1f - y)));
        /// <summary>Small arrow pointing right (flip with a negative X scale).</summary>
        public static Sprite Chevron => _chevron != null ? _chevron : (_chevron = Paint("Chevron", 32, 32, ChevronAlpha));
        /// <summary>Fully rounded pill (9-sliced).</summary>
        public static Sprite Pill => _pill != null ? _pill : (_pill = Paint("Pill", 64, 32, PillAlpha, new Vector4(16, 16, 16, 16)));

        static float Smooth(float t) => t * t * (3f - 2f * t);

        static float ChevronAlpha(float x, float y)
        {
            // Filled triangle: left edge at x=0.3, tip at x=0.72.
            var p = new Vector2(x, y);
            float d = Mathf.Max(0.3f - p.x, Mathf.Abs(p.y - 0.5f) - (0.72f - p.x) * 0.62f);
            return Mathf.Clamp01(0.5f - d * 32f);
        }

        static float PillAlpha(float x, float y)
        {
            var p = new Vector2(x * 64f, y * 32f);
            float cx = Mathf.Clamp(p.x, 16f, 48f);
            float d = Vector2.Distance(p, new Vector2(cx, 16f)) - 15f;
            return Mathf.Clamp01(0.5f - d);
        }

        static Sprite Paint(string name, int w, int h, Func<float, float, float> alpha, Vector4 border = default)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Menu_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = tex.name;
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        // ================================================================== small builders

        /// <summary>Thin horizontal accent line.</summary>
        public static Image Line(Transform parent, Color color, string name = "Line")
        {
            var img = DeviceUI.Img(parent, color, null, name);
            return img;
        }

        /// <summary>Sizes a RawImage to cover its parent (cropping the overflow), keeping the picture's aspect.</summary>
        public static void Cover(RawImage img, Texture tex)
        {
            img.texture = tex;
            var fit = img.GetComponent<AspectRatioFitter>();
            if (fit == null) fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = tex != null && tex.height > 0 ? tex.width / (float)tex.height : 16f / 9f;
        }
    }

    // ======================================================================================================
    //  Big menu entries (main menu / pause menu)
    // ======================================================================================================

    /// <summary>A large text menu entry with an optional sub-line, an accent bar on hover, and a disabled state.</summary>
    public class MenuEntry : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public Text label, sub;
        public Image bar, glow;
        public Action onClick;
        public MenuList list;

        bool _interactable = true;
        float _t;
        float _labelX;

        public bool Highlighted => list != null && list.Current == this;

        public bool Interactable
        {
            get => _interactable;
            set
            {
                _interactable = value;
                Refresh(true);
            }
        }

        public static MenuEntry Create(Transform parent, string text, string subText, Action onClick, int size = 32, float width = 560f)
        {
            bool hasSub = subText != null;
            var rt = DeviceUI.Rect(parent, "Menu Entry " + text);
            rt.Layout(Mathf.Round(size * (hasSub ? 2.45f : 1.85f)), width);
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            var item = rt.gameObject.AddComponent<MenuEntry>();
            item.onClick = onClick;

            item.glow = DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0f), MenuTheme.FadeRight, "Glow");
            item.glow.rectTransform.FillParent(0f, 4f, 0f, 4f);

            item.bar = DeviceUI.Img(rt, MenuTheme.Accent, null, "Bar");
            item.bar.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            item.bar.rectTransform.anchorMax = new Vector2(0f, 0.82f);
            item.bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            item.bar.rectTransform.sizeDelta = new Vector2(4f, 0f);
            item.bar.rectTransform.anchoredPosition = Vector2.zero;

            item._labelX = 26f;
            item.label = DeviceUI.Text(rt, text, MenuTheme.Display, size, MenuTheme.Text, TextAnchor.MiddleLeft, false, "Label");
            item.label.rectTransform.anchorMin = new Vector2(0f, hasSub ? 0.42f : 0f);
            item.label.rectTransform.anchorMax = new Vector2(1f, 1f);
            item.label.rectTransform.pivot = new Vector2(0f, 0.5f);
            item.label.rectTransform.offsetMin = new Vector2(item._labelX, 0f);
            item.label.rectTransform.offsetMax = Vector2.zero;
            DeviceUI.Shadow(item.label, 2f, 0.6f);

            if (hasSub)
            {
                item.sub = DeviceUI.Text(rt, subText, MenuTheme.BodyBold, 21, MenuTheme.Dim, TextAnchor.UpperLeft, false, "Sub");
                item.sub.rectTransform.anchorMin = new Vector2(0f, 0f);
                item.sub.rectTransform.anchorMax = new Vector2(1f, 0.42f);
                item.sub.rectTransform.pivot = new Vector2(0f, 1f);
                item.sub.rectTransform.offsetMin = new Vector2(item._labelX + 2f, 0f);
                item.sub.rectTransform.offsetMax = new Vector2(0f, -2f);
                DeviceUI.Shadow(item.sub, 1.5f, 0.6f);
            }
            item.Refresh(true);
            return item;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (list != null && list.InputEnabled) list.Highlight(this, true);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Activate();
        }

        public void Activate()
        {
            if (list != null && !list.InputEnabled) return;
            if (!_interactable) { DeviceSounds.Deny(); return; }
            MenuTheme.ClickSound();
            onClick?.Invoke();
        }

        void Update() => Refresh(false);

        void Refresh(bool snap)
        {
            float target = Highlighted && _interactable ? 1f : 0f;
            _t = snap ? target : Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime * 7f);
            float e = 1f - (1f - _t) * (1f - _t);
            if (bar != null)
            {
                bar.color = MenuTheme.Accent.Alpha(e);
                bar.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(0.3f, 1f, e), 1f);
            }
            if (glow != null) glow.color = MenuTheme.Accent.Alpha(0.16f * e);
            if (label != null)
            {
                var c = _interactable ? Color.Lerp(MenuTheme.Text, Color.Lerp(MenuTheme.Accent, Color.white, 0.25f), e) : MenuTheme.Faint.Alpha(0.75f);
                label.color = c;
                label.rectTransform.offsetMin = new Vector2(_labelX + 14f * e, 0f);
            }
            if (sub != null)
            {
                sub.color = _interactable ? MenuTheme.Dim : MenuTheme.Faint.Alpha(0.6f);
                sub.rectTransform.offsetMin = new Vector2(_labelX + 2f + 14f * e, 0f);
            }
        }
    }

    /// <summary>Vertical list of <see cref="MenuEntry"/>s with mouse and keyboard navigation (Up/Down or W/S, Enter/Space).</summary>
    public class MenuList : MonoBehaviour
    {
        readonly List<MenuEntry> _items = new List<MenuEntry>();
        int _index = -1;

        /// <summary>False while a dialog or the options screen is on top.</summary>
        public bool InputEnabled = true;

        public MenuEntry Current => _index >= 0 && _index < _items.Count ? _items[_index] : null;

        public static MenuList Create(Transform parent, string name = "Menu")
        {
            var rt = DeviceUI.Rect(parent, name);
            DeviceUI.VStack(rt, 4f);
            DeviceUI.FitHeight(rt);
            return rt.gameObject.AddComponent<MenuList>();
        }

        public MenuEntry Add(string text, string sub, Action onClick, int size = 32, float width = 560f)
        {
            var item = MenuEntry.Create(transform, text, sub, onClick, size, width);
            item.list = this;
            _items.Add(item);
            return item;
        }

        public void Highlight(MenuEntry item, bool sound)
        {
            int i = _items.IndexOf(item);
            if (i < 0 || i == _index) return;
            _index = i;
            if (sound) MenuTheme.HoverSound();
        }

        /// <summary>Highlights the first interactable item from <paramref name="preferred"/> on.</summary>
        public void Select(int preferred)
        {
            _index = -1;
            for (int k = 0; k < _items.Count; k++)
            {
                int i = (preferred + k) % _items.Count;
                if (_items[i].Interactable) { _index = i; return; }
            }
        }

        void Update()
        {
            if (!InputEnabled || _items.Count == 0) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Step(1);
            else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Step(-1);
            else if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) && Current != null)
                Current.Activate();
        }

        void Step(int dir)
        {
            int start = _index < 0 ? (dir > 0 ? -1 : 0) : _index;
            for (int k = 1; k <= _items.Count; k++)
            {
                int i = ((start + dir * k) % _items.Count + _items.Count) % _items.Count;
                if (!_items[i].Interactable) continue;
                if (i != _index) { _index = i; MenuTheme.HoverSound(); }
                return;
            }
        }
    }

    /// <summary>A full-screen panel shown over a menu (Options, Social...): the menu closes it on Esc.</summary>
    public interface IMenuPanel
    {
        bool IsOpen { get; }
        void Open();
        void Close();
    }

    /// <summary>Calls back when the pointer enters (used for option descriptions).</summary>
    public class PointerEnterCallback : MonoBehaviour, IPointerEnterHandler
    {
        public Action onEnter;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
    }
}
