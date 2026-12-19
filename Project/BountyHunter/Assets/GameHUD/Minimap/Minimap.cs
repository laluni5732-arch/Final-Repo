using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    /// <summary>
    /// Circular minimap in the top-right corner of the screen. Put it on the player (the default player gets one
    /// automatically). On start it scans the city from above (see <see cref="MinimapBaker"/>), then shows it around
    /// the player: roads, sidewalks, buildings (brighter = taller), the player arrow with a view cone, a compass
    /// "N" on the rim and every <see cref="MinimapMarker"/> in the scene (shops, your home, the tracked bounty...).
    /// Controls: <c>-</c> / <c>=</c> zoom out / in.
    /// </summary>
    [DisallowMultipleComponent]
    public class Minimap : MonoBehaviour
    {
        [Header("Layout (pixels at 1920x1080)")]
        public float diameter = 250f;
        [Tooltip("Distance from the top-right corner of the screen.")]
        public Vector2 margin = new Vector2(28f, 28f);
        public int canvasSortingOrder = 48;

        [Header("View")]
        [Tooltip("Metres from the centre of the minimap to its rim.")]
        public float viewRadius = 120f;
        [Tooltip("On: the map turns so the way you face is always up. Off: north is always up.")]
        public bool rotateWithPlayer = true;
        [Tooltip("- and = keys zoom out / in.")]
        public bool zoomKeys = true;
        public float minViewRadius = 40f;
        public float maxViewRadius = 450f;

        [Header("Map scan")]
        [Tooltip("On: map the generated city (core + one ring of outskirts), or the area around the player in other scenes.")]
        public bool autoBounds = true;
        [Tooltip("Used when Auto Bounds is off: centre (world X, Z) and size of the mapped area, in metres.")]
        public Vector2 boundsCenter;
        public Vector2 boundsSize = new Vector2(1200f, 1200f);
        [Range(0.5f, 4f), Tooltip("Map resolution. Smaller = sharper map, slower scan, more memory.")]
        public float metersPerPixel = 1.25f;
        [Tooltip("Layers the scan sees (buildings, ground).")]
        public LayerMask layers = Physics.DefaultRaycastLayers;

        public static Minimap Active { get; private set; }

        /// <summary>Hides every minimap (Options ▸ Interface ▸ Show Minimap).</summary>
        public static bool HiddenBySettings;

        /// <summary>The scanned map (null until the scan is finished).</summary>
        public MinimapBaker Map => _baker;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        static Color Accent => HUDTheme.Accent;
        static readonly Color Void = new Color(0.02f, 0.027f, 0.04f, 1f);

        readonly MinimapBaker _baker = new MinimapBaker();
        Coroutine _bakeRoutine;
        CyberpunkCityGenerator _city;
        CityPlayerController _pc;

        Canvas _canvas;
        RectTransform _root, _maskRt, _rotator, _markerLayer, _north, _cone, _arrow;
        RawImage _mapImage;
        Text _status, _heading, _zoomLabel;
        float _zoomShowT;
        readonly Dictionary<MinimapMarker, MarkerView> _views = new Dictionary<MinimapMarker, MarkerView>();
        readonly List<MinimapMarker> _stale = new List<MinimapMarker>();

        sealed class MarkerView
        {
            public RectTransform rt;
            public Image icon;
            public Text glyph;
            public MinimapIcon shape;
            public Color color;
            public string text;
            public float size;
        }

        float Radius => diameter * 0.5f - 5f;   // inside the rim

        // ================================================================== lifecycle

        void Awake() => _pc = GetComponent<CityPlayerController>();

        void Start()
        {
            Build();
            _city = FindAnyObjectByType<CyberpunkCityGenerator>();
            if (_city != null) _city.Generated += OnCityGenerated;
            Rebake();
            if (_city != null) SatelliteMap.EnsureFor(_city);   // the M map's satellite picture
        }

        void OnEnable()
        {
            Active = this;
            if (_canvas != null) _canvas.gameObject.SetActive(true);
            if (_canvas != null && !_baker.Done && _bakeRoutine == null) Rebake();   // a scan was interrupted
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            if (_canvas != null) _canvas.gameObject.SetActive(false);   // e.g. hidden while the player is switched off
            _bakeRoutine = null;                                          // coroutines stop with the object
        }

        void OnDestroy()
        {
            if (_city != null) _city.Generated -= OnCityGenerated;
            _baker.Release();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        void OnCityGenerated(CyberpunkCityGenerator _) { if (isActiveAndEnabled) Rebake(); }

        /// <summary>Scans the map again (call after building or moving level geometry).</summary>
        public void Rebake()
        {
            if (!isActiveAndEnabled) return;
            if (_bakeRoutine != null) StopCoroutine(_bakeRoutine);
            _bakeRoutine = StartCoroutine(BakeRoutine());
        }

        IEnumerator BakeRoutine()
        {
            if (_mapImage != null) _mapImage.enabled = false;
            yield return null;   // let a freshly generated city register its colliders
            yield return _baker.Bake(MapArea(), metersPerPixel, layers, MinimapBaker.DefaultPalette);
            if (_mapImage != null)
            {
                _mapImage.texture = _baker.Texture;
                _mapImage.enabled = true;
            }
            _bakeRoutine = null;
        }

        Rect MapArea()
        {
            if (!autoBounds) return new Rect(boundsCenter - boundsSize * 0.5f, boundsSize);
            if (_city != null)
            {
                // The whole city inside the city-limit wall (plus the wall itself), so the full map shows everything.
                var area = _city.PlayableBounds;
                var o = _city.transform.position;
                const float wall = 6f;
                return new Rect(area.xMin - wall + o.x, area.yMin - wall + o.z, area.width + 2f * wall, area.height + 2f * wall);
            }
            var p = transform.position;
            return new Rect(new Vector2(p.x, p.z) - boundsSize * 0.5f, boundsSize);
        }

        // ================================================================== UI

        void Build()
        {
            var go = new GameObject("Minimap HUD", typeof(RectTransform)) { layer = 5 };
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = canvasSortingOrder;
            _canvas.enabled = !HiddenBySettings;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var screen = (RectTransform)go.transform;

            _root = HUDTheme.Rect("Minimap", screen).Place(Vector2.one, Vector2.one, -margin, new Vector2(diameter, diameter));
            var center = new Vector2(0.5f, 0.5f);

            HUDTheme.Img("Glow", _root, HUDTheme.Glow, Accent.WithAlpha(0.12f)).rectTransform.Place(center, center, Vector2.zero, Vector2.one * diameter * 1.3f);
            HUDTheme.Img("Backplate", _root, Sprites.Circle, HUDTheme.PanelBg).rectTransform.Fill();

            // Everything inside the circle is clipped by the mask.
            var maskImg = HUDTheme.Img("Mask", _root, Sprites.Circle, Void);
            _maskRt = maskImg.rectTransform.Fill(4f);
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            _rotator = HUDTheme.Rect("Map Rotator", _maskRt).Place(center, center, Vector2.zero, Vector2.zero);
            _mapImage = HUDTheme.Rect("Map", _rotator).gameObject.AddComponent<RawImage>();
            _mapImage.raycastTarget = false;
            _mapImage.enabled = false;
            _mapImage.rectTransform.Place(center, Vector2.zero, Vector2.zero, Vector2.one);

            // Faint range ring + cross hair for a tactical look.
            HUDTheme.Img("Range Ring", _maskRt, Sprites.ThinRing, Color.white.WithAlpha(0.07f)).rectTransform.Place(center, center, Vector2.zero, Vector2.one * Radius);
            HUDTheme.Img("Cross H", _maskRt, null, Color.white.WithAlpha(0.04f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(Radius * 2f, 1f));
            HUDTheme.Img("Cross V", _maskRt, null, Color.white.WithAlpha(0.04f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(1f, Radius * 2f));

            _cone = HUDTheme.Img("View Cone", _maskRt, Sprites.Cone, Accent.WithAlpha(0.22f)).rectTransform
                .Place(center, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Radius * 1.15f, Radius * 0.8f));
            _markerLayer = HUDTheme.Rect("Markers", _maskRt).Place(center, center, Vector2.zero, Vector2.zero);

            _arrow = HUDTheme.Rect("Player", _maskRt).Place(center, center, Vector2.zero, new Vector2(24f, 24f));
            HUDTheme.Img("Outline", _arrow, Sprites.Arrow, new Color(0f, 0f, 0f, 0.85f)).rectTransform.Fill(-3f);
            HUDTheme.Img("Fill", _arrow, Sprites.Arrow, Color.white).rectTransform.Fill();

            _status = HUDTheme.Label("Status", _maskRt, "", 13, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            _status.rectTransform.Place(center, center, new Vector2(0f, -34f), new Vector2(diameter, 20f));
            HUDTheme.AddShadow(_status);

            // Rim on top (it also hides the mask's hard edge).
            HUDTheme.Img("Rim", _root, Sprites.Ring, Accent.WithAlpha(0.75f)).rectTransform.Fill();

            _north = HUDTheme.Rect("North", _root).Place(center, center, Vector2.zero, new Vector2(24f, 24f));
            HUDTheme.Img("Disc", _north, Sprites.Circle, HUDTheme.PanelBg).rectTransform.Fill();
            HUDTheme.Img("Edge", _north, Sprites.ThinRing, Accent.WithAlpha(0.9f)).rectTransform.Fill();
            var n = HUDTheme.Label("N", _north, "N", 13, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            n.rectTransform.Fill();

            _heading = HUDTheme.Label("Heading", _root, "", 14, HUDTheme.TextMain, TextAnchor.UpperCenter, FontStyle.Bold);
            _heading.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(diameter, 20f));
            HUDTheme.AddShadow(_heading);
            _zoomLabel = HUDTheme.Label("Zoom", _root, "", 12, HUDTheme.TextDim, TextAnchor.UpperCenter, FontStyle.Bold);
            _zoomLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(diameter, 18f));
            HUDTheme.AddShadow(_zoomLabel);
        }

        // ================================================================== update

        void LateUpdate()
        {
            if (_canvas == null) return;
            // Full-screen UI that owns the keyboard (laptop / armband / shop) covers the corner anyway.
            _canvas.enabled = !CityPlayerController.UIWantsKeyboard && !HiddenBySettings;
            float dt = Time.unscaledDeltaTime;
            HandleZoom(dt);

            var cam = _pc != null && _pc.playerCamera != null ? _pc.playerCamera : Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : transform.eulerAngles.y;
            float mapAngle = rotateWithPlayer ? yaw : 0f;
            var p = transform.position;
            var me = new Vector2(p.x, p.z);
            float R = Radius, ppm = R / Mathf.Max(1f, viewRadius);

            // Map: placed so the player's spot sits on the rotator's pivot, then the rotator turns it.
            if (_baker.Done && _mapImage.enabled)
            {
                var wr = _baker.WorldRect;
                var rt = _mapImage.rectTransform;
                rt.sizeDelta = wr.size * ppm;
                rt.anchoredPosition = -(me - wr.min) * ppm;
            }
            _rotator.localRotation = Quaternion.Euler(0f, 0f, mapAngle);

            _status.text = _baker.Done ? "" : "SCANNING CITY  " + Mathf.RoundToInt(_baker.Progress * 100f) + "%";

            // Player arrow + view cone (point up when the map turns, otherwise turn with the player).
            var look = Quaternion.Euler(0f, 0f, rotateWithPlayer ? 0f : -yaw);
            _arrow.localRotation = look;
            _cone.localRotation = look;

            // Compass: north sits on the rim.
            _north.anchoredPosition = Rotate(Vector2.up, mapAngle) * (diameter * 0.5f - 2f);
            float hdg = (yaw % 360f + 360f) % 360f;
            _heading.text = Compass(hdg) + "  " + Mathf.RoundToInt(hdg).ToString("000") + "°";
            _zoomShowT -= dt;
            var zc = _zoomLabel.color;
            zc.a = Mathf.Clamp01(_zoomShowT / 0.4f);
            _zoomLabel.color = zc;

            UpdateMarkers(me, mapAngle, yaw, R, ppm);
        }

        void HandleZoom(float dt)
        {
#if ENABLE_INPUT_SYSTEM
            if (!zoomKeys || CityPlayerController.UIWantsKeyboard) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            float dir = 0f;
            if (Keybinds.Held(GameAction.MapZoomOut)) dir += 1f;
            if (Keybinds.Held(GameAction.MapZoomIn)) dir -= 1f;
            if (dir == 0f) return;
            viewRadius = Mathf.Clamp(viewRadius * Mathf.Pow(2.2f, dir * dt), minViewRadius, Mathf.Max(minViewRadius, maxViewRadius));
            _zoomLabel.text = "RANGE  " + Mathf.RoundToInt(viewRadius) + " M";
            _zoomShowT = 1.6f;
#endif
        }

        void UpdateMarkers(Vector2 me, float mapAngle, float yaw, float R, float ppm)
        {
            var all = MinimapMarker.All;
            bool added = false;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                if (m == null || m.mapOnly) continue;
                if (!_views.TryGetValue(m, out var v))
                {
                    v = NewView();
                    _views.Add(m, v);
                    added = true;
                }

                var wp = m.transform.position;
                var delta = new Vector2(wp.x, wp.z) - me;
                float dist = delta.magnitude;
                bool show = m.maxDistance <= 0f || dist <= m.maxDistance;
                var local = Rotate(delta * ppm, mapAngle);
                float edge = R - m.size * 0.5f - 2f;
                bool clamped = false;
                if (show && local.magnitude > edge)
                {
                    if (m.clampToEdge) { local = local.normalized * edge; clamped = true; }
                    else if (local.magnitude > R + m.size) show = false;   // fully outside (partly visible ones get clipped)
                }
                if (v.rt.gameObject.activeSelf != show) v.rt.gameObject.SetActive(show);
                if (!show) continue;

                Style(v, m);
                v.rt.anchoredPosition = local;
                float s = clamped ? m.size * 0.8f : m.size;
                v.rt.sizeDelta = new Vector2(s, s);
                v.rt.localRotation = m.rotateWithObject ? Quaternion.Euler(0f, 0f, mapAngle - m.transform.eulerAngles.y) : Quaternion.identity;
                var c = m.color;
                if (clamped) c.a *= 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));   // pulse on the rim
                v.icon.color = c;
            }

            // Views whose marker was disabled or destroyed.
            _stale.Clear();
            foreach (var kv in _views)
                if (kv.Key == null || !kv.Key.isActiveAndEnabled || kv.Key.mapOnly) _stale.Add(kv.Key);
            foreach (var k in _stale)
            {
                if (_views[k].rt != null) Destroy(_views[k].rt.gameObject);
                _views.Remove(k);
            }

            if (added)
            {
                // Draw order by priority.
                var order = new List<KeyValuePair<MinimapMarker, MarkerView>>(_views);
                order.Sort((a, b) => a.Key.priority.CompareTo(b.Key.priority));
                foreach (var kv in order) kv.Value.rt.SetAsLastSibling();
            }
        }

        MarkerView NewView()
        {
            var rt = HUDTheme.Rect("Marker", _markerLayer);
            rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
            var shadow = HUDTheme.Img("Shadow", rt, Sprites.Circle, new Color(0f, 0f, 0f, 0.45f));
            shadow.rectTransform.Fill(-3f);
            var icon = HUDTheme.Img("Icon", rt, Sprites.Circle, Color.white);
            icon.rectTransform.Fill();
            var glyph = HUDTheme.Label("Glyph", rt, "", 12, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            glyph.rectTransform.Fill();
            return new MarkerView { rt = rt, icon = icon, glyph = glyph, shape = (MinimapIcon)(-1) };
        }

        static void Style(MarkerView v, MinimapMarker m)
        {
            if (v.shape != m.icon)
            {
                v.shape = m.icon;
                v.icon.sprite = IconSprite(m.icon);
                v.color = default;   // glyph colour depends on the shape
            }
            if (v.text != m.glyph)
            {
                v.text = m.glyph;
                v.glyph.text = m.glyph;
            }
            if (v.size != m.size)
            {
                v.size = m.size;
                v.glyph.fontSize = Mathf.Max(8, Mathf.RoundToInt(m.size * 0.62f));
            }
            if (v.color != m.color)
            {
                v.color = m.color;
                // Hollow ring: glyph in the marker colour; filled shapes: dark glyph on the colour.
                v.glyph.color = m.icon == MinimapIcon.Ring ? m.color : new Color(0.04f, 0.05f, 0.08f);
            }
        }

        /// <summary>The sprite for a marker shape (white; tint it). Shared with the full city map.</summary>
        public static Sprite IconSprite(MinimapIcon icon) => icon switch
        {
            MinimapIcon.Diamond => Sprites.Diamond,
            MinimapIcon.Square => Sprites.Square,
            MinimapIcon.Ring => Sprites.Ring,
            MinimapIcon.Arrow => Sprites.Arrow,
            MinimapIcon.Car => Sprites.Car,
            MinimapIcon.Pin => Sprites.Pin,
            _ => Sprites.Circle,
        };

        /// <summary>Glyphs on these shapes are drawn in the marker colour (hollow / outline shapes).</summary>
        public static bool HollowIcon(MinimapIcon icon) => icon == MinimapIcon.Ring;

        public static Sprite PlayerArrowSprite => Sprites.Arrow;
        public static Sprite CircleSprite => Sprites.Circle;
        public static Sprite ConeSprite => Sprites.Cone;

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        static string Compass(float deg) => Points[Mathf.RoundToInt(deg / 45f) % 8];

        // ================================================================== sprites (painted in code)

        static class Sprites
        {
            static Sprite _circle, _ring, _thinRing, _diamond, _square, _arrow, _cone, _car, _pin;

            public static Sprite Circle => _circle != null ? _circle : (_circle = Paint("MM_Circle", 128, (p, n) => SDF.Circle(p, C(n), n * 0.5f - 1.5f)));
            public static Sprite Ring => _ring != null ? _ring : (_ring = Paint("MM_Ring", 256, (p, n) => SDF.Ring(p, C(n), n * 0.5f - 4f, 1.8f)));
            public static Sprite ThinRing => _thinRing != null ? _thinRing : (_thinRing = Paint("MM_ThinRing", 128, (p, n) => SDF.Ring(p, C(n), n * 0.5f - 3f, 1.6f)));
            public static Sprite Diamond => _diamond != null ? _diamond : (_diamond = Paint("MM_Diamond", 64, (p, n) => SDF.Box(p, C(n), Vector2.one * n * 0.3f, 45f, 3f)));
            public static Sprite Square => _square != null ? _square : (_square = Paint("MM_Square", 64, (p, n) => SDF.Box(p, C(n), Vector2.one * (n * 0.5f - 6f), 0f, 9f)));

            /// <summary>Navigation arrow pointing up, with a notch at the back.</summary>
            public static Sprite Arrow => _arrow != null ? _arrow : (_arrow = Paint("MM_Arrow", 64, (p, n) =>
                Polygon(p, new[]
                {
                    new Vector2(n * 0.5f, n * 0.95f), new Vector2(n * 0.86f, n * 0.1f),
                    new Vector2(n * 0.5f, n * 0.3f), new Vector2(n * 0.14f, n * 0.1f),
                }) - 0.5f));

            /// <summary>Soft wedge for the view cone; its pivot is the bottom-centre (the player).</summary>
            public static Sprite Cone => _cone != null ? _cone : (_cone = Paint("MM_Cone", 128, (p, n) =>
            {
                var d = p - new Vector2(n * 0.5f, 0f);
                float ang = Mathf.Abs(Mathf.Atan2(d.x, d.y)) * Mathf.Rad2Deg;
                float edge = Mathf.Clamp01((38f - ang) / 6f);
                float fade = Mathf.Pow(Mathf.Clamp01(1f - d.magnitude / n), 1.4f);
                return 0.5f - edge * fade;   // alpha = edge * fade
            }));

            /// <summary>A car seen from above, nose up, with darker windscreen and rear window.</summary>
            public static Sprite Car => _car != null ? _car : (_car = PaintAlpha("MM_Car", 64, (p, n) =>
            {
                var c = new Vector2(n * 0.5f, n * 0.5f);
                float body = SDF.Box(p, c, new Vector2(n * 0.2f, n * 0.44f), 0f, n * 0.11f);
                float a = Mathf.Clamp01(0.5f - body);
                // Windscreen and rear window bands.
                float wind = SDF.Box(p, c + new Vector2(0f, n * 0.13f), new Vector2(n * 0.15f, n * 0.07f), 0f, n * 0.03f);
                float rear = SDF.Box(p, c - new Vector2(0f, n * 0.2f), new Vector2(n * 0.14f, n * 0.045f), 0f, n * 0.02f);
                float glass = Mathf.Clamp01(0.5f - Mathf.Min(wind, rear));
                return a * (1f - 0.55f * glass);
            }));

            /// <summary>A map pin: round head with a hole, pointing down to the spot.</summary>
            public static Sprite Pin => _pin != null ? _pin : (_pin = Paint("MM_Pin", 64, (p, n) =>
            {
                var head = new Vector2(n * 0.5f, n * 0.64f);
                float circle = (p - head).magnitude - n * 0.29f;
                float tail = Polygon(p, new[] { new Vector2(n * 0.24f, n * 0.56f), new Vector2(n * 0.5f, n * 0.04f), new Vector2(n * 0.76f, n * 0.56f) });
                float hole = n * 0.11f - (p - head).magnitude;
                return Mathf.Max(Mathf.Min(circle, tail), hole);
            }));

            static Vector2 C(int n) => new Vector2(n * 0.5f, n * 0.5f);

            /// <summary>Paints a white sprite whose alpha is given directly (0..1).</summary>
            static Sprite PaintAlpha(string name, int n, System.Func<Vector2, int, float> alpha)
            {
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(new Vector2(x + 0.5f, y + 0.5f), n)) * 255f));
                tex.SetPixels32(px);
                tex.Apply(false, true);
                var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                s.hideFlags = HideFlags.DontSave;
                return s;
            }

            /// <summary>Paints a white sprite whose alpha is 0.5 - sdf(p) (anti-aliased SDF).</summary>
            static Sprite Paint(string name, int n, System.Func<Vector2, int, float> sdf)
            {
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f), n));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                s.hideFlags = HideFlags.DontSave;
                return s;
            }

            static float Polygon(Vector2 p, Vector2[] v)
            {
                float d = Vector2.Dot(p - v[0], p - v[0]), s = 1f;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
                {
                    Vector2 e = v[j] - v[i], w = p - v[i];
                    Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                    d = Mathf.Min(d, Vector2.Dot(b, b));
                    bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                    if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
                }
                return s * Mathf.Sqrt(d);
            }
        }
    }
}
