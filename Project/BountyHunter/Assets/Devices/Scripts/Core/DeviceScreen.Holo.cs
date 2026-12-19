using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// The armband's hologram: the same OS as the laptop, projected as a see-through panel of light that floats above
    /// the hunter's raised wrist. A beam fans out from the band's projector lens to the bottom edge of the panel, the
    /// panel unfolds out of that edge when it opens and folds back into it when it closes, and it has scanlines, a
    /// slow scan sweep, glowing edges and the odd flicker. The world stays visible behind it (a soft vignette darkens
    /// it so the hologram reads).
    /// </summary>
    public partial class DeviceScreen
    {
        /// <summary>How solid app backgrounds are on the hologram (1 = opaque; lower lets more of the world through).</summary>
        public static float HoloAppOpacity = 0.84f;

        static readonly Color HoloStatusBg = new Color(0.01f, 0.045f, 0.07f, 0.72f);
        static readonly Color HoloGlass = new Color(0.008f, 0.05f, 0.075f, 0.8f);
        static readonly Color HoloEdge = DeviceUI.Hex("#7fe8ff");

        /// <summary>The panel is the tablet-sized OS screen (so apps lay out the same), drawn at this scale.</summary>
        const float HoloScale = 0.9f;
        static readonly Vector2 HoloPanel = new Vector2(1602f, 924f);
        /// <summary>Panel bottom edge above the bottom of the screen (canvas units): room for the raised wrist.</summary>
        const float HoloLift = 206f;
        const float HoloOpenTime = 0.36f, HoloCloseTime = 0.2f;

        RectTransform _root, _sweepRt;
        CanvasGroup _panelGroup;
        HoloBeam _beam;
        Image _emitterGlow, _emitterCore, _baseLine;
        RawImage _scan;
        float _holoT = -0.22f, _closeT = -1f, _nextGlitch, _glitchEnd;
        Vector2 _glitch;

        // ================================================================== building

        void BuildHoloFrame(RectTransform root)
        {
            _root = root;
            var vignette = DeviceUI.Img(root, new Color(0f, 0.012f, 0.025f, 1f), HoloArt.Vignette, "Vignette", true);
            vignette.rectTransform.FillParent();
            DeviceUI.Img(root, ShellAccent.Alpha(0.03f), null, "Tint").rectTransform.FillParent();

            // Light from the lens to the panel (drawn under the panel).
            var beamRt = DeviceUI.Rect(root, "Beam").FillParent();
            _beam = beamRt.gameObject.AddComponent<HoloBeam>();
            _beam.color = HoloEdge;
            _beam.raycastTarget = false;
            _emitterGlow = DeviceUI.Img(root, HoloEdge.Alpha(0.55f), DeviceUI.Glow, "Emitter Glow");
            _emitterGlow.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            _emitterCore = DeviceUI.Img(root, Color.Lerp(HoloEdge, Color.white, 0.6f), DeviceUI.Glow, "Emitter Core");
            _emitterCore.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));

            // The panel grows up out of its bottom edge, so that's its pivot.
            _device = DeviceUI.Rect(root, "Hologram").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, HoloLift), HoloPanel);
            _device.localScale = new Vector3(0.03f, 0.006f, 1f) * HoloScale;
            _panelGroup = _device.gameObject.AddComponent<CanvasGroup>();
            _panelGroup.alpha = 0f;
            var aura = DeviceUI.Img(_device, HoloEdge.Alpha(0.12f), DeviceUI.Glow, "Aura");
            aura.rectTransform.FillParent(-170f, -150f, -170f, -110f);

            _screen = DeviceUI.Rect(_device, "Screen").FillParent();
            var glass = DeviceUI.Img(_screen, HoloGlass, DeviceUI.Round, "Glass");
            glass.rectTransform.FillParent();
            _screen.gameObject.AddComponent<RectMask2D>();
        }

        /// <summary>Scanlines, edges and corner brackets: on top of the OS content.</summary>
        void BuildHoloOverlay()
        {
            _scan = DeviceUI.Rect(_screen, "Scanlines").FillParent().gameObject.AddComponent<RawImage>();
            _scan.texture = HoloArt.Scanlines;
            _scan.color = new Color(0f, 0.02f, 0.03f, 0.26f);
            _scan.raycastTarget = false;
            _scan.uvRect = new Rect(0f, 0f, 1f, HoloPanel.y / 4f);

            var sweep = DeviceUI.Img(_screen, HoloEdge.Alpha(0.045f), DeviceUI.GradientV, "Sweep");
            _sweepRt = sweep.rectTransform;
            _sweepRt.anchorMin = new Vector2(0f, 1f);
            _sweepRt.anchorMax = new Vector2(1f, 1f);
            _sweepRt.pivot = new Vector2(0.5f, 0f);
            _sweepRt.sizeDelta = new Vector2(0f, 240f);

            var glowEdge = DeviceUI.Img(_device, HoloEdge.Alpha(0.2f), DeviceUI.RoundBorder, "Edge Glow");
            glowEdge.rectTransform.FillParent(-4f, -4f, -4f, -4f);
            var edge = DeviceUI.Img(_device, HoloEdge.Alpha(0.85f), DeviceUI.RoundBorder, "Edge");
            edge.rectTransform.FillParent();

            // Corner brackets just outside the panel.
            const float arm = 58f, thick = 3f, off = 10f;
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector2(i % 2, i / 2);
                var sign = new Vector2(corner.x > 0.5f ? 1f : -1f, corner.y > 0.5f ? 1f : -1f);
                var h = DeviceUI.Img(_device, HoloEdge, null, "Bracket");
                h.rectTransform.Anchor(corner, new Vector2(corner.x, 0.5f), new Vector2(sign.x * off, sign.y * off), new Vector2(arm, thick));
                var v = DeviceUI.Img(_device, HoloEdge, null, "Bracket");
                v.rectTransform.Anchor(corner, new Vector2(0.5f, corner.y), new Vector2(sign.x * off, sign.y * off), new Vector2(thick, arm));
                h.rectTransform.pivot = new Vector2(corner.x > 0.5f ? 1f : 0f, 0.5f);
                v.rectTransform.pivot = new Vector2(0.5f, corner.y > 0.5f ? 1f : 0f);
                h.rectTransform.anchoredPosition = new Vector2(sign.x * (off + thick * 0.5f), sign.y * off);
                v.rectTransform.anchoredPosition = new Vector2(sign.x * off, sign.y * (off + thick * 0.5f));
            }

            // The bright line the panel is projected onto (it draws out first when the hologram opens).
            _baseLine = DeviceUI.Img(_device, HoloEdge, DeviceUI.GradientH, "Base Line");
            _baseLine.rectTransform.anchorMin = new Vector2(-0.04f, 0f);
            _baseLine.rectTransform.anchorMax = new Vector2(1.04f, 0f);
            _baseLine.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _baseLine.rectTransform.sizeDelta = new Vector2(0f, 5f);
            _baseLine.rectTransform.anchoredPosition = Vector2.zero;

            _nextGlitch = Time.unscaledTime + Random.Range(3f, 7f);
        }

        void BuildHoloWallpaper(RectTransform home)
        {
            var wash = DeviceUI.Img(home, ShellAccent.Alpha(0.06f), DeviceUI.GradientV, "Wash");
            wash.rectTransform.FillParent();
            // A fine projected grid, brighter near the bottom where the light comes in.
            for (int i = 1; i < 20; i++)
            {
                var v = DeviceUI.Img(home, ShellAccent.Alpha(0.035f), null, "Grid");
                v.rectTransform.anchorMin = new Vector2(i / 20f, 0f);
                v.rectTransform.anchorMax = new Vector2(i / 20f, 1f);
                v.rectTransform.sizeDelta = new Vector2(1f, 0f);
            }
            for (int i = 1; i < 11; i++)
            {
                var h = DeviceUI.Img(home, ShellAccent.Alpha(0.022f + 0.02f * (1f - i / 11f)), null, "Grid");
                h.rectTransform.anchorMin = new Vector2(0f, i / 11f);
                h.rectTransform.anchorMax = new Vector2(1f, i / 11f);
                h.rectTransform.sizeDelta = new Vector2(0f, 1f);
            }
            var ring = DeviceUI.Img(home, ShellAccent.Alpha(0.08f), DeviceUI.Ring, "Ring");
            ring.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -110f), new Vector2(230f, 230f));
            var ring2 = DeviceUI.Img(home, ShellAccent.Alpha(0.05f), DeviceUI.Ring, "Ring");
            ring2.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -110f), new Vector2(150f, 150f));
            var mark = DeviceUI.Text(home, "NEXUS", DeviceFonts.Heavy, 200, ShellAccent.Alpha(0.04f), TextAnchor.LowerRight);
            mark.rectTransform.FillParent(0f, 0f, 30f, 10f);
        }

        // ================================================================== animation

        void HoloTick(float dt)
        {
            _holoT += dt / HoloOpenTime;   // starts below 0: the wrist comes up first
            float t = Mathf.Clamp01(_holoT);
            _group.alpha = Mathf.Clamp01((_holoT + 0.22f) / 0.2f);
            float line = Smooth(0f, 0.32f, t), rise = Smooth(0.2f, 1f, t);
            float now = Time.unscaledTime;

            // Flicker while it forms, then a steady shimmer and the odd glitch.
            float flick = t < 1f ? Random.Range(0.55f, 1f) : 1f;
            float shimmer = 0.975f + 0.025f * Mathf.Sin(now * 31f) * Mathf.Sin(now * 7.3f);
            if (t >= 1f && now >= _nextGlitch)
            {
                _glitchEnd = now + Random.Range(0.04f, 0.11f);
                _nextGlitch = now + Random.Range(4f, 9f);
                _glitch = new Vector2(Random.Range(-7f, 7f), Random.Range(-2f, 2f));
            }
            bool glitching = now < _glitchEnd;
            if (glitching) flick = 0.8f;
            var off = glitching ? _glitch : Vector2.zero;

            _device.localScale = new Vector3(Mathf.Lerp(0.03f, 1f, line), Mathf.Lerp(0.006f, 1f, rise), 1f) * HoloScale;
            _device.anchoredPosition = new Vector2(off.x, HoloLift + off.y);
            _panelGroup.alpha = Smooth(0f, 0.25f, t) * flick * shimmer;
            if (_baseLine != null) _baseLine.color = HoloEdge.Alpha(Mathf.Lerp(1f, 0.6f, rise));
            ScrollHoloEffects(dt);
            UpdateBeam(Smooth(0f, 0.4f, t) * flick, off);
        }

        void StartHoloClose()
        {
            _closeT = 0f;
            if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        }

        void HoloCloseTick()
        {
            if (_closeT < 0f) return;
            _closeT += Time.unscaledDeltaTime / HoloCloseTime;
            float t = Mathf.Clamp01(_closeT);
            // Already half open? Fold from where it is.
            float from = Mathf.Clamp01(_holoT);
            float fold = Smooth(0f, 0.6f, t), shrink = Smooth(0.45f, 1f, t);
            _device.localScale = new Vector3(Mathf.Lerp(Mathf.Lerp(0.03f, 1f, from), 0.02f, shrink), Mathf.Lerp(from, 0.006f, fold), 1f) * HoloScale;
            _panelGroup.alpha = (1f - Smooth(0.55f, 1f, t)) * Random.Range(0.7f, 1f);
            _group.alpha = Mathf.Min(_group.alpha, 1f - Smooth(0.35f, 1f, t));
            UpdateBeam(1f - t, Vector2.zero);
            if (t >= 1f) Destroy(gameObject);
        }

        void ScrollHoloEffects(float dt)
        {
            if (_scan != null)
            {
                var uv = _scan.uvRect;
                uv.y = Mathf.Repeat(uv.y - dt * 0.7f, 1f);
                uv.height = Mathf.Max(1f, _screen.rect.height / 4f);
                _scan.uvRect = uv;
            }
            if (_sweepRt != null)
            {
                float h = _screen.rect.height;
                float s = Mathf.Repeat(Time.unscaledTime / 4.6f, 1f);
                _sweepRt.anchoredPosition = new Vector2(0f, -s * (h + 480f) + 240f);
            }
        }

        /// <summary>Beam from the armband's lens (when the raised wrist is on screen) up to the panel's bottom edge.</summary>
        void UpdateBeam(float strength, Vector2 offset)
        {
            if (_beam == null) return;
            float vis = 0f;
            Vector2 o = default;
            if (Armband.TryGetEmitterScreen(out var sp, out vis))
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp,
                    _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, out o);
            var r = _root.rect;
            float bottom = r.yMin + HoloLift + offset.y;
            bool show = vis > 0.02f && strength > 0.01f && o.y < bottom - 12f;
            _beam.enabled = show;
            _emitterGlow.enabled = _emitterCore.enabled = show;
            if (!show) return;
            float half = HoloPanel.x * 0.5f * _device.localScale.x;
            float a = Mathf.Clamp01(strength) * vis;
            _beam.Set(o, new Vector2(offset.x - half * 0.94f, bottom), new Vector2(offset.x + half * 0.94f, bottom), a);
            _emitterGlow.rectTransform.anchoredPosition = o;
            _emitterCore.rectTransform.anchoredPosition = o;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f);
            _emitterGlow.color = HoloEdge.Alpha(0.55f * a * pulse);
            _emitterCore.color = Color.Lerp(HoloEdge, Color.white, 0.6f).Alpha(0.95f * a);
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    }

    /// <summary>
    /// The light the armband projects: a fan from the lens to the bottom edge of the hologram, brightest at the lens,
    /// with a brighter core and a few shimmering rays. Positions are in the parent's (the device canvas') space.
    /// </summary>
    public sealed class HoloBeam : MaskableGraphic
    {
        Vector2 _o, _l, _r;
        float _a;

        public void Set(Vector2 origin, Vector2 left, Vector2 right, float alpha)
        {
            _o = origin;
            _l = left;
            _r = right;
            _a = alpha;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_a <= 0.001f) return;
            var c = color;
            float t = Time.unscaledTime;
            // Wide soft fan.
            Fan(vh, _o, 10f, _l, _r, c.Alpha(0.34f * _a), c.Alpha(0.07f * _a));
            // Narrower, brighter core.
            var cl = Vector2.Lerp(_l, _r, 0.3f);
            var cr = Vector2.Lerp(_l, _r, 0.7f);
            Fan(vh, _o, 4f, cl, cr, c.Alpha(0.3f * _a), c.Alpha(0.02f * _a));
            // Edges and shimmering rays.
            Ray(vh, _o, _l, 1.6f, 3.5f, c.Alpha(0.5f * _a), c.Alpha(0.18f * _a));
            Ray(vh, _o, _r, 1.6f, 3.5f, c.Alpha(0.5f * _a), c.Alpha(0.18f * _a));
            for (int i = 1; i < 8; i++)
            {
                float u = i / 8f;
                float w = 0.5f + 0.5f * Mathf.Sin(t * (2.1f + i * 0.37f) + i * 1.9f);
                Ray(vh, _o, Vector2.Lerp(_l, _r, u), 1f, 7f, c.Alpha(0.16f * w * _a), c.Alpha(0.03f * w * _a));
            }
        }

        static void Fan(VertexHelper vh, Vector2 o, float baseHalf, Vector2 l, Vector2 r, Color bottom, Color top)
        {
            int i = vh.currentVertCount;
            var side = (r - l).normalized * baseHalf;
            vh.AddVert(o - side, bottom, Vector2.zero);
            vh.AddVert(o + side, bottom, Vector2.zero);
            vh.AddVert(r, top, Vector2.zero);
            vh.AddVert(l, top, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        static void Ray(VertexHelper vh, Vector2 a, Vector2 b, float wa, float wb, Color ca, Color cb)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1f) return;
            var n = new Vector2(-d.y, d.x).normalized;
            int i = vh.currentVertCount;
            vh.AddVert(a - n * wa, ca, Vector2.zero);
            vh.AddVert(a + n * wa, ca, Vector2.zero);
            vh.AddVert(b + n * wb, cb, Vector2.zero);
            vh.AddVert(b - n * wb, cb, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    /// <summary>Generated textures for the hologram (no art files).</summary>
    public static class HoloArt
    {
        static Sprite _vignette;
        static Texture2D _scan;

        /// <summary>Dark at the edges of the screen, lighter in the middle (stretch it over the screen).</summary>
        public static Sprite Vignette
        {
            get
            {
                if (_vignette != null) return _vignette;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Holo_Vignette", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    p.y = p.y * 1.05f + 0.12f;   // the light sits a little low (where the panel is)
                    float d = p.magnitude / 1.41f;
                    float a = Mathf.Lerp(0.36f, 0.86f, Mathf.SmoothStep(0.15f, 0.95f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _vignette = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                _vignette.hideFlags = HideFlags.DontSave;
                return _vignette;
            }
        }

        /// <summary>Two dark rows in four (tile it vertically, one repeat per 4 canvas units).</summary>
        public static Texture2D Scanlines
        {
            get
            {
                if (_scan != null) return _scan;
                _scan = new Texture2D(1, 4, TextureFormat.RGBA32, false) { name = "Holo_Scanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                _scan.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 140), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) });
                _scan.Apply(false, true);
                return _scan;
            }
        }
    }
}
