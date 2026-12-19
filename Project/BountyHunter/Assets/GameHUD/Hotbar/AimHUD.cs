using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// Aiming overlays for the held weapon (built by <see cref="PlayerHUD"/>):
    /// a dynamic hip-fire crosshair whose four ticks sit exactly on the current spread cone (they open up when you
    /// move, jump or hold the trigger, and fade away as the sights come up), and the full-screen scope view for
    /// scoped weapons: black surround, lens tint, a duplex reticle with mil marks in the weapon's reticle colour,
    /// zoom and rangefinder readouts and the breath meter (hold Shift to steady the shot).
    /// </summary>
    public class AimHUD : MonoBehaviour
    {
        HeldItemController _held;
        PlayerHealth _health;
        RectTransform _screen, _cross, _scope, _barL, _barR, _mask, _breathFill;
        CanvasGroup _crossGroup, _scopeGroup;
        readonly RectTransform[] _ticks = new RectTransform[4];
        Image[] _reticle;
        Image _breathBg, _breathBar, _centerDot;
        Text _zoom, _range, _breathText;
        Color _reticleColor;
        Image[] _crossImgs;
        int _paletteVersion = -1;
        float _gap = 12f, _rangeT;
        int _lastRange = -2;

        static Sprite _maskSprite, _discSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _maskSprite = null; _discSprite = null; }

        /// <summary>The full-screen scope view (PlayerHUD puts it under the rest of the HUD).</summary>
        public RectTransform ScopeRoot => _scope;

        public static AimHUD Build(RectTransform screen, HeldItemController held, PlayerHealth health)
        {
            var rt = HUDTheme.Rect("Aim HUD", screen).Fill();
            var hud = rt.gameObject.AddComponent<AimHUD>();
            hud._screen = screen;
            hud._held = held;
            hud._health = health;
            hud.BuildCrosshair(rt);
            hud.BuildScope(screen);
            return hud;
        }

        // ================================================================== build

        void BuildCrosshair(RectTransform parent)
        {
            _cross = HUDTheme.Rect("Crosshair", parent).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            _crossGroup = _cross.gameObject.AddComponent<CanvasGroup>();
            _crossGroup.blocksRaycasts = false;
            _crossGroup.alpha = 0f;
            _crossImgs = new Image[5];
            for (int i = 0; i < 4; i++)
            {
                var img = HUDTheme.Img("Tick", _cross, null, Color.white.WithAlpha(0.92f));
                _crossImgs[i] = img;
                HUDTheme.AddShadow(img, 1f, 0.7f);
                _ticks[i] = img.rectTransform;
                bool vertical = i % 2 == 1;
                _ticks[i].sizeDelta = vertical ? new Vector2(2f, 9f) : new Vector2(9f, 2f);
            }
            var dot = HUDTheme.Img("Dot", _cross, null, Color.white.WithAlpha(0.95f));
            _crossImgs[4] = dot;
            dot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f));
            HUDTheme.AddShadow(dot, 1f, 0.7f);
        }

        void BuildScope(RectTransform screen)
        {
            _scope = HUDTheme.Rect("Scope View", screen).Fill();
            _scopeGroup = _scope.gameObject.AddComponent<CanvasGroup>();
            _scopeGroup.blocksRaycasts = false;
            _scopeGroup.alpha = 0f;

            // Lens tint and the black surround (a square mask the height of the screen, plus side bars).
            _mask = HUDTheme.Rect("Lens", _scope).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 1080f));
            var tint = HUDTheme.Img("Tint", _mask, Disc, new Color(0.08f, 0.22f, 0.26f, 0.07f));
            tint.rectTransform.Fill(1080f * 0.04f);
            HUDTheme.Img("Mask", _mask, Mask, Color.black).rectTransform.Fill();
            var edge = HUDTheme.Img("Edge", _mask, DeviceUI.Ring, HUDTheme.Accent.WithAlpha(0.22f));
            edge.rectTransform.Fill(1080f * 0.035f);
            _barL = HUDTheme.Img("Left", _scope, null, Color.black).rectTransform;
            _barR = HUDTheme.Img("Right", _scope, null, Color.black).rectTransform;
            foreach (var b in new[] { _barL, _barR }) { b.anchorMin = new Vector2(0f, 0f); b.anchorMax = new Vector2(0f, 1f); b.pivot = new Vector2(0f, 0.5f); }

            // Duplex reticle: thin centre lines, thick outer posts, mil marks, illuminated centre.
            var ret = HUDTheme.Rect("Reticle", _mask).Fill();
            var parts = new System.Collections.Generic.List<Image>();
            Image Bar(string n, Vector2 pos, Vector2 size)
            {
                var img = HUDTheme.Img(n, ret, null, Color.white);
                img.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
                parts.Add(img);
                return img;
            }
            const float r = 1080f * 0.46f, inner = 150f;
            Bar("H", Vector2.zero, new Vector2(inner * 2f, 2f));
            Bar("V", Vector2.zero, new Vector2(2f, inner * 2f));
            float post = r - inner;
            Bar("Post L", new Vector2(-(inner + post * 0.5f), 0f), new Vector2(post, 8f));
            Bar("Post R", new Vector2(inner + post * 0.5f, 0f), new Vector2(post, 8f));
            Bar("Post B", new Vector2(0f, -(inner + post * 0.5f)), new Vector2(8f, post));
            Bar("Post T", new Vector2(0f, inner + post * 0.5f), new Vector2(8f, post));
            for (int k = 1; k <= 4; k++)
            {
                float d = k * 30f;
                float len = k % 2 == 0 ? 12f : 7f;
                Bar("Mil", new Vector2(d, 0f), new Vector2(1.6f, len));
                Bar("Mil", new Vector2(-d, 0f), new Vector2(1.6f, len));
                Bar("Mil", new Vector2(0f, -d), new Vector2(len, 1.6f));
            }
            _centerDot = HUDTheme.Img("Centre", ret, Disc, Color.white);
            _centerDot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f));
            parts.Add(_centerDot);
            _reticle = parts.ToArray();

            // Readouts round the lens.
            _zoom = DeviceUI.Text(_mask, "", DeviceFonts.Display, 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, false, "Zoom");
            _zoom.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(r * 0.42f, -r * 0.16f), new Vector2(160f, 22f));
            _range = DeviceUI.Text(_mask, "", DeviceFonts.Display, 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, false, "Range");
            _range.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(r * 0.42f, -r * 0.16f - 24f), new Vector2(200f, 22f));
            foreach (var t in new[] { _zoom, _range }) DeviceUI.Shadow(t, 1.5f);

            // Breath meter inside the lens, under the readouts (the lens fills the screen's height).
            var breath = HUDTheme.Rect("Breath", _mask).Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(r * 0.42f, -r * 0.16f - 62f), new Vector2(220f, 30f));
            _breathText = DeviceUI.Text(breath, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft, false, "Label");
            _breathText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(220f, 16f));
            DeviceUI.Shadow(_breathText, 1.5f);
            _breathBg = HUDTheme.Img("Track", breath, null, HUDTheme.TrackBg);
            _breathBg.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(170f, 4f));
            _breathBar = HUDTheme.Img("Fill", _breathBg.rectTransform, null, HUDTheme.Accent);
            _breathFill = _breathBar.rectTransform;
            _breathFill.anchorMin = Vector2.zero;
            _breathFill.anchorMax = new Vector2(1f, 1f);
            _breathFill.offsetMin = _breathFill.offsetMax = Vector2.zero;
        }

        // ================================================================== update

        void LateUpdate()
        {
            if (_held == null) return;
            if (_paletteVersion != GameColors.Version)
            {
                // Crosshair colour (Options > Accessibility); force the scope reticle to re-pick its colour too.
                _paletteVersion = GameColors.Version;
                var cc = GameColors.Crosshair;
                for (int i = 0; i < _crossImgs.Length; i++) _crossImgs[i].color = cc.WithAlpha(i < 4 ? 0.92f : 0.95f);
                _reticleColor = new Color(-1f, -1f, -1f);
            }
            float dt = Time.unscaledDeltaTime;
            var w = _held.CurrentWeapon;
            var cam = _held.aimCamera;
            var pc = CityPlayerController.Active;
            bool alive = _health == null || _health.IsAlive;
            bool driving = pc != null && pc.IsDriving;
            bool ui = CityPlayerController.UIWantsCursor;
            float aim = Mathf.SmoothStep(0f, 1f, _held.AimBlend);

            // Hip-fire crosshair on the spread cone.
            bool gun = w != null && !w.melee && alive && !driving && !ui && cam != null;
            float want = gun ? Mathf.Clamp01(1f - aim * 2.2f) : 0f;
            _crossGroup.alpha = Mathf.MoveTowards(_crossGroup.alpha, want, dt * 10f);
            if (_crossGroup.alpha > 0f && cam != null)
            {
                float h = _screen.rect.height;
                float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float px = Mathf.Tan(Mathf.Max(0f, _held.CurrentSpread) * Mathf.Deg2Rad) / Mathf.Max(0.0001f, tanHalf) * h * 0.5f;
                _gap = Mathf.Lerp(_gap, Mathf.Clamp(px, 5f, 160f) + 4f, dt * 18f);
                _ticks[0].anchoredPosition = new Vector2(-_gap - 4.5f, 0f);
                _ticks[1].anchoredPosition = new Vector2(0f, -_gap - 4.5f);
                _ticks[2].anchoredPosition = new Vector2(_gap + 4.5f, 0f);
                _ticks[3].anchoredPosition = new Vector2(0f, _gap + 4.5f);
            }

            // Scope view.
            float scope = alive && !ui ? _held.ScopeAmount : 0f;
            _scopeGroup.alpha = scope;
            if (scope <= 0.001f) { _lastRange = -2; return; }
            float sh = _screen.rect.height, sw = _screen.rect.width;
            _mask.sizeDelta = new Vector2(sh, sh);
            float side = Mathf.Max(0f, (sw - sh) * 0.5f) + 2f;
            _barL.sizeDelta = new Vector2(side, 0f);
            _barL.anchoredPosition = Vector2.zero;
            _barR.anchorMin = new Vector2(1f, 0f);
            _barR.anchorMax = new Vector2(1f, 1f);
            _barR.pivot = new Vector2(1f, 0.5f);
            _barR.sizeDelta = new Vector2(side, 0f);
            _barR.anchoredPosition = Vector2.zero;

            var rc = GameColors.Reticle(w != null ? w.reticleColor : new Color(1f, 0.12f, 0.08f));
            if (rc != _reticleColor)
            {
                _reticleColor = rc;
                var line = Color.Lerp(rc, Color.black, 0.35f).WithAlpha(0.9f);
                foreach (var img in _reticle) img.color = line;
                _centerDot.color = Color.Lerp(rc, Color.white, 0.25f);
            }
            _zoom.text = DeviceUI.Track(_held.Zoom.ToString("0.0") + "X");

            // Rangefinder: what's under the reticle.
            _rangeT -= dt;
            if (_rangeT <= 0f && cam != null)
            {
                _rangeT = 0.1f;
                int dist = -1;
                var hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, 900f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                var root = cam.transform.root;
                foreach (var hit in hits)
                    if (hit.collider != null && !hit.collider.transform.IsChildOf(root) && hit.distance < best) best = hit.distance;
                if (best < float.MaxValue) dist = Mathf.RoundToInt(best);
                if (dist != _lastRange)
                {
                    _lastRange = dist;
                    _range.text = DeviceUI.Track("RNG " + (dist < 0 ? "---" : dist + " M"));
                }
            }

            // Breath.
            float b = _held.Breath;
            _breathFill.anchorMax = new Vector2(b, 1f);
            _breathBar.color = _held.BreathExhausted ? HUDTheme.Hot : _held.HoldingBreath ? Color.white : HUDTheme.Accent;
            _breathText.text = DeviceUI.Track(_held.BreathExhausted ? "OUT OF BREATH" : _held.HoldingBreath ? "HOLDING BREATH" : "SHIFT  HOLD BREATH");
            _breathText.color = _held.BreathExhausted ? HUDTheme.Hot : HUDTheme.TextDim;
        }

        // ================================================================== sprites

        /// <summary>Black outside a circle, with a darkening rim just inside it.</summary>
        static Sprite Mask
        {
            get
            {
                if (_maskSprite != null) return _maskSprite;
                const int n = 512;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "AimHUD_ScopeMask", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var c = new Color32[n * n];
                float R = n * 0.46f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                        float a = Mathf.Clamp01((d - R) / 1.5f + 0.5f);                       // hard edge
                        float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(R * 0.8f, R, d)) * 0.55f;   // inner shadow
                        c[y * n + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(Mathf.Max(a, rim)) * 255f));
                    }
                tex.SetPixels32(c);
                tex.Apply(false, true);
                _maskSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _maskSprite.hideFlags = HideFlags.DontSave;
                return _maskSprite;
            }
        }

        static Sprite Disc
        {
            get
            {
                if (_discSprite != null) return _discSprite;
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "AimHUD_Disc", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var c = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude - (n * 0.5f - 1f);
                        c[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                    }
                tex.SetPixels32(c);
                tex.Apply(false, true);
                _discSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _discSprite.hideFlags = HideFlags.DontSave;
                return _discSprite;
            }
        }
    }
}
