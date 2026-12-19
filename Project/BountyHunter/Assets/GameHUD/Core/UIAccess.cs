using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// Readability settings for every on-screen interface (Options ▸ Interface): HUD size, text size, a plain
    /// font instead of the wide techno one, and high-contrast text. Text made by the shared helpers
    /// (<c>Devices.DeviceUI.Text</c>, <see cref="HUDTheme.Label"/>) follows them as it's created; changing a setting
    /// also updates text that's already on screen. Signs and screens in the 3D world are left alone.
    /// </summary>
    public static class UIAccess
    {
        /// <summary>Size of the in-game HUD (canvas scale), 0.8-1.25. Windows and full-screen pages keep their
        /// designed size (they fill the screen already): their text follows <see cref="TextSize"/>.</summary>
        public static float InterfaceScale { get; private set; } = 1f;
        /// <summary>0 Normal, 1 Large, 2 Extra Large.</summary>
        public static int TextSize { get; private set; }
        /// <summary>Plain letters (Rajdhani) instead of the wide techno font (Orbitron), and no letter-spaced labels.</summary>
        public static bool ReadableFont { get; private set; }
        /// <summary>Dark outlines on text.</summary>
        public static bool HighContrast { get; private set; }
        /// <summary>Bumped on every change.</summary>
        public static int Version { get; private set; }

        public static readonly string[] TextSizeNames = { "Normal", "Large", "Extra Large" };
        static readonly float[] Factors = { 1f, 1.15f, 1.3f };
        static readonly int[] Floors = { 0, 13, 15 };

        public const float MinScale = 0.8f, MaxScale = 1.25f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            InterfaceScale = 1f;
            TextSize = 0;
            ReadableFont = false;
            HighContrast = false;
            _scalers.Clear();
        }

        /// <summary>Applies the settings (called by the game's settings whenever they change).</summary>
        public static void Apply(float interfaceScale, int textSize, bool readableFont, bool highContrast)
        {
            interfaceScale = Mathf.Clamp(interfaceScale <= 0f ? 1f : interfaceScale, MinScale, MaxScale);
            textSize = Mathf.Clamp(textSize, 0, Factors.Length - 1);
            bool textChanged = textSize != TextSize || highContrast != HighContrast;
            bool changed = textChanged || readableFont != ReadableFont || !Mathf.Approximately(interfaceScale, InterfaceScale);
            InterfaceScale = interfaceScale;
            TextSize = textSize;
            ReadableFont = readableFont;
            HighContrast = highContrast;
            if (!changed) return;
            Version++;
            UIAccessRuntime.Ensure();
            ScaleCanvases();
            if (textChanged && Application.isPlaying) RefreshAllText();
        }

        // ------------------------------------------------------------------ text

        /// <summary>The font size to use for text asked for at <paramref name="size"/> (small labels grow the most).</summary>
        public static int Size(int size)
        {
            if (TextSize <= 0 || size <= 0) return size;
            float f = Factors[TextSize];
            // Big headings grow less than body text and labels.
            float grown = size <= 20 ? size * f : 20f * f + (size - 20) * (1f + (f - 1f) * 0.4f);
            return Mathf.Max(Mathf.RoundToInt(grown), Mathf.Min(Floors[TextSize], size + 6));
        }

        /// <summary>True when <paramref name="t"/> sits on an on-screen canvas (not a sign or screen in the 3D world).</summary>
        public static bool OnScreen(Component t)
        {
            if (t == null) return false;
            var c = t.GetComponentInParent<Canvas>(true);
            if (c == null) return false;
            c = c.rootCanvas;
            if (c.renderMode == RenderMode.WorldSpace) return false;
            if (c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera != null && c.worldCamera.targetTexture != null) return false;
            return true;
        }

        /// <summary>Called by the text helpers right after they make a Text: applies size and contrast.</summary>
        public static void Style(Text t, int requestedSize)
        {
            if (t == null || (TextSize == 0 && !HighContrast)) return;
            if (!OnScreen(t)) return;
            var a = t.gameObject.AddComponent<AccessibleText>();
            a.baseSize = requestedSize;
            a.Apply();
        }

        /// <summary>Re-applies text size and outlines to every on-screen Text (a setting changed).</summary>
        static void RefreshAllText()
        {
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null || !OnScreen(t)) continue;
                var a = t.GetComponent<AccessibleText>();
                if (a == null)
                {
                    if (TextSize == 0 && !HighContrast) continue;
                    a = t.gameObject.AddComponent<AccessibleText>();
                    a.baseSize = t.fontSize;   // made while everything was at the defaults
                }
                a.Apply();
            }
        }

        /// <summary>"W A N T E D" letter spacing for labels, unless the plain font is on (spaced letters are harder to read).</summary>
        public static bool SpaceLetters => !ReadableFont;

        // ------------------------------------------------------------------ canvases

        static readonly Dictionary<CanvasScaler, (CanvasScaler scaler, Vector2 res, float factor)> _scalers = new Dictionary<CanvasScaler, (CanvasScaler, Vector2, float)>();

        /// <summary>
        /// Marks a HUD canvas (health, hotbar, minimap, trackers, waypoints, hints): <see cref="InterfaceScale"/> scales it.
        /// Call it once the canvas scaler is set up.
        /// </summary>
        public static void MarkHud(CanvasScaler scaler)
        {
            if (scaler == null) return;
            if (scaler.GetComponent<HudCanvas>() == null) scaler.gameObject.AddComponent<HudCanvas>();
            if (!Application.isPlaying) return;
            if (!Mathf.Approximately(InterfaceScale, 1f)) UIAccessRuntime.Ensure();
            ScaleOne(scaler);
        }

        /// <summary>Scales the HUD canvases by <see cref="InterfaceScale"/> (new ones are picked up by the runtime).</summary>
        public static void ScaleCanvases()
        {
            if (!Application.isPlaying) return;
            foreach (var s in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ScaleOne(s);
            // Forget destroyed ones.
            List<CanvasScaler> dead = null;
            foreach (var kv in _scalers) if (kv.Value.scaler == null) (dead ??= new List<CanvasScaler>()).Add(kv.Key);
            if (dead != null) foreach (var k in dead) _scalers.Remove(k);
        }

        static void ScaleOne(CanvasScaler s)
        {
            if (s == null) return;
            var c = s.GetComponent<Canvas>();
            if (c == null || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) return;
            if (c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera != null && c.worldCamera.targetTexture != null) return;
            if (!_scalers.TryGetValue(s, out var rec))
            {
                rec = (s, s.referenceResolution, s.scaleFactor);
                _scalers[s] = rec;
            }
            float k = s.GetComponent<HudCanvas>() != null ? InterfaceScale : 1f;
            if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                var want = rec.res / k;
                if ((s.referenceResolution - want).sqrMagnitude > 0.01f) s.referenceResolution = want;
            }
            else if (s.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
            {
                float want = rec.factor * k;
                if (Mathf.Abs(s.scaleFactor - want) > 0.0001f) s.scaleFactor = want;
            }
        }
    }

    /// <summary>Marks a HUD canvas for <see cref="UIAccess.InterfaceScale"/> (see <see cref="UIAccess.MarkHud"/>).</summary>
    [DisallowMultipleComponent]
    public class HudCanvas : MonoBehaviour { }

    /// <summary>
    /// Remembers a Text's own size so text-size changes can be re-applied (and undone) later. Grown text is fitted
    /// to its box: it gets as big as the setting asks while it still fits, and never smaller than it was made, so big
    /// text doesn't run off a panel or over the line below. Text sized by a layout (its box follows the text) just grows.
    /// </summary>
    [DisallowMultipleComponent]
    public class AccessibleText : MonoBehaviour
    {
        public int baseSize;
        Outline _outline;
        Text _t;
        int _want, _set = -1;
        bool _external;
        // What the last fit was done for.
        string _fitText;
        Vector2 _fitRect;
        float _fitScale;
        int _fitWant = -1;

        public void Apply()
        {
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null) return;
            _want = UIAccess.Size(baseSize);
            _t.fontSize = _set = _want;
            _external = false;
            _fitWant = -1;   // fit again
            if (UIAccess.HighContrast)
            {
                if (_outline == null) _outline = gameObject.AddComponent<Outline>();
                _outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                _outline.effectDistance = new Vector2(1.2f, -1.2f);
                _outline.enabled = true;
            }
            else if (_outline != null) _outline.enabled = false;
        }

        void LateUpdate()
        {
            if (_t == null || _external || _want <= baseSize) return;   // nothing grown: nothing to fit
            if (_t.fontSize != _set) { _external = true; return; }        // the game sized it itself: leave it be
            var size = _t.rectTransform.rect.size;
            string text = _t.text;
            float scale = _t.pixelsPerUnit;   // the canvas scale: text measures a little differently at each
            if (_fitWant == _want && size == _fitRect && text == _fitText && Mathf.Approximately(scale, _fitScale)) return;
            _fitWant = _want;
            _fitRect = size;
            _fitText = text;
            _fitScale = scale;
            // As big as asked while it fits its box; a box that's tight already keeps the size it was made at
            // (growing it would run over the line below).
            int f = _want;
            if (size.x > 1f && size.y > 1f && !string.IsNullOrEmpty(text) && !LayoutDriven())
                while (f > baseSize && !Fits(f, size, text)) f--;
            if (f != _t.fontSize) _t.fontSize = f;
            _set = f;
        }

        bool LayoutDriven()
        {
            if (GetComponent<ILayoutSelfController>() != null) return true;
            var p = transform.parent;
            return p != null && p.GetComponent<ILayoutGroup>() != null;
        }

        /// <summary>Does the text fit its box at font size <paramref name="f"/>? (a little spill is fine). Measured
        /// the way the text itself lays out (its own preferred size at that font size).</summary>
        bool Fits(int f, Vector2 box, string text)
        {
            _t.fontSize = f;
            if (_t.horizontalOverflow == HorizontalWrapMode.Overflow && _t.preferredWidth > box.x * 1.04f + 2f) return false;
            return _t.preferredHeight <= box.y * 1.12f + 2f;
        }
    }

    /// <summary>Keeps new HUD canvases at the chosen HUD size.</summary>
    public class UIAccessRuntime : MonoBehaviour
    {
        static UIAccessRuntime _instance;
        float _next;

        public static void Ensure()
        {
            if (_instance != null || !Application.isPlaying) return;
            var go = new GameObject("[UI Access]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UIAccessRuntime>();
        }

        void Update()
        {
            // At 100% new canvases are already the right size (going back to 100% resets the rest in Apply).
            if (Mathf.Approximately(UIAccess.InterfaceScale, 1f) || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            UIAccess.ScaleCanvases();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
