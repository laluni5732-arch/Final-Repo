using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// A heading strip across the top of the screen: ticks every 5°, the cardinal points and bearings, your heading
    /// in a box under the centre notch, and pins for what matters: the waypoint and tracked bounty (always shown,
    /// pinned to the ends when behind you, with their distance), home, your cars and bounties within a few hundred
    /// metres, and shops, clinics and the like nearby. Built by <see cref="PlayerHUD"/>; pins come from
    /// <see cref="MinimapMarker"/>s.
    /// </summary>
    public class CompassHUD : MonoBehaviour
    {
        const float Width = 640f, StripH = 30f, Span = 160f;   // degrees across the strip
        const int MaxPins = 14;

        RectTransform _root, _ticksRoot, _pinsRoot;
        CanvasGroup _group;
        Text _heading;
        readonly List<(RectTransform rt, Image img, int deg)> _ticks = new List<(RectTransform, Image, int)>();
        readonly List<(Text t, int deg)> _labels = new List<(Text, int)>();
        readonly List<Pin> _pins = new List<Pin>();
        readonly List<(MinimapMarker m, bool important, float dist)> _chosen = new List<(MinimapMarker, bool, float)>();
        CityPlayerController _pc;
        float _nextPick;
        float _lastHdg = -999f;
        int _lastHdgText = -1;
        static Sprite _fade, _diamond;
        static readonly string[] CardinalNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        sealed class Pin
        {
            public RectTransform rt;
            public Image icon, edge;
            public Text glyph, dist;
            public CanvasGroup group;
            public int shownDist = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _fade = _diamond = null; }

        public static CompassHUD Build(RectTransform screen, CityPlayerController pc)
        {
            var rt = HUDTheme.Rect("Compass", screen).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(Width, StripH + 34f));
            var c = rt.gameObject.AddComponent<CompassHUD>();
            c._root = rt;
            c._pc = pc;
            c._group = rt.gameObject.AddComponent<CanvasGroup>();
            c._group.blocksRaycasts = false;
            c._group.interactable = false;
            // Its own canvas: the strip moves every frame you turn, and that should not re-batch the whole HUD.
            var sub = rt.gameObject.AddComponent<Canvas>();
            sub.pixelPerfect = false;
            c.BuildStrip();
            return c;
        }

        /// <summary>Fades the whole strip (the HUD hides it under full-screen windows).</summary>
        public float Alpha { get => _group.alpha; set => _group.alpha = value; }

        void BuildStrip()
        {
            var top = new Vector2(0.5f, 1f);
            var strip = HUDTheme.Rect("Strip", _root).Place(top, top, Vector2.zero, new Vector2(Width, StripH));
            HUDTheme.Img("Back", strip, Fade, HUDTheme.PanelBg.WithAlpha(0.86f)).rectTransform.Fill();
            var line = HUDTheme.Img("Line", strip, Fade, HUDTheme.Accent.WithAlpha(0.55f));
            line.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, 1.5f));
            var topLine = HUDTheme.Img("Top Line", strip, Fade, Color.white.WithAlpha(0.12f));
            topLine.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, 1f));

            _ticksRoot = HUDTheme.Rect("Ticks", strip).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            for (int deg = 0; deg < 360; deg += 5)
            {
                bool cardinal = deg % 45 == 0, mid = deg % 15 == 0;
                if (cardinal) continue;   // letters instead
                var img = HUDTheme.Img("Tick " + deg, _ticksRoot, null, Color.white.WithAlpha(mid ? 0.6f : 0.3f));
                img.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(mid ? 2f : 1.5f, mid ? 9f : 5f));
                _ticks.Add((img.rectTransform, img, deg));
                if (!mid) continue;
                var num = DeviceUI.Text(_ticksRoot, deg.ToString(), DeviceFonts.BodyBold, 13, HUDTheme.TextDim, TextAnchor.LowerCenter, false, "Bearing " + deg);
                num.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(40f, 18f));
                _labels.Add((num, deg));
            }
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < 8; i++)
            {
                bool main = i % 2 == 0;
                var t = DeviceUI.Text(_ticksRoot, names[i], main ? DeviceFonts.Heavy : DeviceFonts.Display, main ? 17 : 13,
                    i == 0 ? HUDTheme.Hot : main ? Color.white : HUDTheme.TextMain, TextAnchor.MiddleCenter, false, names[i]);
                t.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(44f, StripH));
                HUDTheme.AddShadow(t, 1.5f);
                _labels.Add((t, i * 45));
            }

            _pinsRoot = HUDTheme.Rect("Pins", strip).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // The centre notch and the heading box under it.
            var notch = HUDTheme.Img("Notch", strip, Diamond, HUDTheme.Accent);
            notch.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            var box = HUDTheme.Rect("Heading", _root).Place(top, top, new Vector2(0f, -StripH - 6f), new Vector2(78f, 22f));
            DeviceUI.Img(box, new Color(0.02f, 0.03f, 0.05f, 0.88f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            DeviceUI.Img(box, HUDTheme.Accent.WithAlpha(0.7f), DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
            _heading = DeviceUI.Text(box, "000", DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter, false, "Text");
            _heading.rectTransform.FillParent();
        }

        Pin MakePin()
        {
            var rt = HUDTheme.Rect("Pin", _pinsRoot).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            var p = new Pin { rt = rt, group = rt.gameObject.AddComponent<CanvasGroup>() };
            p.edge = HUDTheme.Img("Edge", rt, Diamond, new Color(0f, 0f, 0f, 0.85f));
            p.edge.rectTransform.Fill(-2f);
            p.icon = HUDTheme.Img("Icon", rt, Diamond, Color.white);
            p.icon.rectTransform.Fill();
            p.glyph = DeviceUI.Text(rt, "", DeviceFonts.Heavy, 9, new Color(0.03f, 0.04f, 0.06f), TextAnchor.MiddleCenter, false, "Glyph");
            p.glyph.rectTransform.Fill();
            p.dist = DeviceUI.Text(rt, "", DeviceFonts.BodyBold, 13, Color.white, TextAnchor.UpperCenter, false, "Distance");
            p.dist.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(70f, 16f));
            HUDTheme.AddShadow(p.dist, 1.5f);
            _pins.Add(p);
            return p;
        }

        // ================================================================== update

        void LateUpdate()
        {
            if (_pc == null) _pc = CityPlayerController.Active;
            var cam = _pc != null && _pc.playerCamera != null ? _pc.playerCamera : Camera.main;
            if (cam == null) return;
            var fwd = cam.transform.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float hdg = (yaw % 360f + 360f) % 360f;
            int whole = Mathf.RoundToInt(hdg) % 360;
            if (whole != _lastHdgText)
            {
                _lastHdgText = whole;
                _heading.text = Cardinal(hdg) + "  " + whole.ToString("000");
            }

            // Ticks and bearings only move when the view turns.
            if (Mathf.Abs(Mathf.DeltaAngle(hdg, _lastHdg)) > 0.02f)
            {
                _lastHdg = hdg;
                foreach (var (rt, img, deg) in _ticks)
                {
                    if (!Place(hdg, deg, out float x, out float a)) { if (img.enabled) img.enabled = false; continue; }
                    if (!img.enabled) img.enabled = true;
                    rt.anchoredPosition = new Vector2(x, 2f);
                    var c = img.color; c.a = a * (deg % 15 == 0 ? 0.6f : 0.3f);
                    if (!Mathf.Approximately(c.a, img.color.a)) img.color = c;
                }
                foreach (var (t, deg) in _labels)
                {
                    if (!Place(hdg, deg, out float x, out float a)) { if (t.enabled) t.enabled = false; continue; }
                    if (!t.enabled) t.enabled = true;
                    bool letter = deg % 45 == 0;
                    t.rectTransform.anchoredPosition = new Vector2(x, letter ? 0f : 11f);
                    var c = t.color; c.a = a;
                    if (!Mathf.Approximately(c.a, t.color.a)) t.color = c;
                }
            }

            var me = _pc != null ? _pc.transform.position : cam.transform.position;
            if (Time.unscaledTime >= _nextPick) { _nextPick = Time.unscaledTime + 0.3f; Choose(me); }
            int used = 0;
            foreach (var (m, important, _) in _chosen)
            {
                if (m == null || !m.isActiveAndEnabled) continue;
                var d = m.transform.position - me;
                d.y = 0f;
                float dist = d.magnitude;
                float bearing = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(hdg, bearing);
                float half = Span * 0.5f;
                bool off = Mathf.Abs(delta) > half - 4f;
                if (off && !important) continue;
                var p = used < _pins.Count ? _pins[used] : MakePin();
                used++;
                if (!p.rt.gameObject.activeSelf) p.rt.gameObject.SetActive(true);
                float x = Mathf.Clamp(delta, -half + 4f, half - 4f) / half * (Width * 0.5f);
                p.rt.anchoredPosition = new Vector2(x, StripH * 0.5f);
                float size = important ? 15f : 11f;
                p.rt.sizeDelta = new Vector2(size, size);
                if (p.icon.color != m.color) p.icon.color = m.color;
                p.glyph.text = important || string.IsNullOrEmpty(m.glyph) || m.glyph.Length > 1 ? "" : m.glyph;
                // The distance label only changes when the shown number does (no new string every frame).
                int shown = !important ? -1 : dist >= 1000f ? 100000 + Mathf.RoundToInt(dist / 100f) : Mathf.RoundToInt(dist);
                if (shown != p.shownDist) { p.shownDist = shown; p.dist.text = important ? Distance(dist) : ""; }
                var dc = Color.Lerp(m.color, Color.white, 0.4f);
                if (p.dist.color != dc) p.dist.color = dc;
                // Behind you: dimmer, at the end of the strip it's nearest to.
                p.group.alpha = off ? 0.55f : important ? 1f : 0.8f;
                // Pins are drawn in the order they are used (important ones last, on top); only move one that is out of place.
                if (p.rt.GetSiblingIndex() != used - 1) p.rt.SetSiblingIndex(used - 1);
            }
            for (int i = used; i < _pins.Count; i++) if (_pins[i].rt.gameObject.activeSelf) _pins[i].rt.gameObject.SetActive(false);
        }

        /// <summary>Strip x for a bearing, and its fade towards the ends; false when it's off the strip.</summary>
        static bool Place(float heading, float deg, out float x, out float alpha)
        {
            float delta = Mathf.DeltaAngle(heading, deg);
            float half = Span * 0.5f;
            x = delta / half * (Width * 0.5f);
            alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half * 0.72f, half, Mathf.Abs(delta)));
            return Mathf.Abs(delta) < half;
        }

        void Choose(Vector3 me)
        {
            _chosen.Clear();
            var all = MinimapMarker.All;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                if (m == null || m.mapOnly) continue;
                var d = m.transform.position - me;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 2f) continue;
                if (m.maxDistance > 0f && dist > m.maxDistance) continue;
                bool important = m.clampToEdge;
                float range;
                switch (m.category)
                {
                    case MapCategory.Waypoint: important = true; range = float.MaxValue; break;
                    case MapCategory.Bounty: case MapCategory.Home: case MapCategory.MyCars: range = 450f; break;
                    case MapCategory.Shop: case MapCategory.Hospital: case MapCategory.Police: case MapCategory.Dealership:
                    case MapCategory.Garage: case MapCategory.Hotel: case MapCategory.Casino: range = 130f; break;
                    default: range = 0f; break;
                }
                if (!important && dist > range) continue;
                _chosen.Add((m, important, dist));
            }
            _chosen.Sort((a, b) => a.important != b.important ? (a.important ? -1 : 1) : a.dist.CompareTo(b.dist));
            if (_chosen.Count > MaxPins) _chosen.RemoveRange(MaxPins, _chosen.Count - MaxPins);
            // Draw the important ones last (on top).
            _chosen.Reverse();
        }

        static string Distance(float m) => m >= 1000f ? (m / 1000f).ToString("0.0") + "km" : Mathf.RoundToInt(m) + "m";

        static string Cardinal(float h) => CardinalNames[Mathf.RoundToInt(h / 45f) % 8];

        // ================================================================== sprites

        /// <summary>White, fading out at both ends (for the strip's back and lines).</summary>
        static Sprite Fade
        {
            get
            {
                if (_fade != null) return _fade;
                const int w = 128, h = 4;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Compass Fade", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color32[w * h];
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.22f));
                    for (int y = 0; y < h; y++) px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _fade = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
                _fade.hideFlags = HideFlags.DontSave;
                return _fade;
            }
        }

        /// <summary>An anti-aliased diamond.</summary>
        static Sprite Diamond
        {
            get
            {
                if (_diamond != null) return _diamond;
                const int n = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Compass Diamond", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs(x + 0.5f - n * 0.5f), v = Mathf.Abs(y + 0.5f - n * 0.5f);
                    float d = (u + v) - (n * 0.5f - 1f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d * 0.75f) * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _diamond = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                _diamond.hideFlags = HideFlags.DontSave;
                return _diamond;
            }
        }
    }
}
