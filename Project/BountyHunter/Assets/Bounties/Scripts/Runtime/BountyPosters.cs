using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Bounties
{
    /// <summary>How a wanted poster shows: a matte e-paper sheet on a wall, or a bright backlit screen (kiosks, bus shelters).</summary>
    public enum PosterStyle { Paper, Screen }

    /// <summary>
    /// A wanted poster in the city (on walls, HSC kiosks, bus shelters, police stations). Every few seconds it flips
    /// to the next bounty this hunter has unlocked (<see cref="BountyManager.AccessibleCatalog"/>); posters near each
    /// other are out of step so a street shows several faces at once.
    /// </summary>
    [DisallowMultipleComponent]
    public class BountyPoster : MonoBehaviour
    {
        public PosterStyle style;
        /// <summary>The renderer showing the poster (its first material slot is the art).</summary>
        public Renderer target;
        /// <summary>Seconds into the cycle (makes neighbouring posters show different bounties).</summary>
        public float phase;

        internal static readonly List<BountyPoster> All = new List<BountyPoster>();
        internal BountyDefinition shown;
        internal bool hasShown;
        internal float flashUntil = -1f;
        internal BountyDefinition pending;
        /// <summary>Where it hangs (posters never move; cached so the board doesn't read hundreds of transforms a frame).</summary>
        internal Vector3 pos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable()
        {
            All.Add(this);
            pos = transform.position;
            if (target == null) target = GetComponent<Renderer>();
            if (Application.isPlaying) BountyPosterBoard.Ensure();
        }

        void OnDisable() => All.Remove(this);

        /// <summary>A poster quad (feet on nothing: centred on <paramref name="center"/>, facing <paramref name="outward"/>).</summary>
        public static BountyPoster Create(Transform parent, Vector3 center, Vector3 outward, float height, PosterStyle style, float phase)
        {
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.0001f) outward = Vector3.forward;
            var go = new GameObject(style == PosterStyle.Screen ? "Wanted Screen" : "Wanted Poster");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-outward.normalized, Vector3.up));
            go.transform.localScale = new Vector3(height * BountyPosterArt.Aspect, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = BountyPosterArt.Quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BountyPosterArt.Placeholder(style);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var p = go.AddComponent<BountyPoster>();
            p.style = style;
            p.target = mr;
            p.phase = phase;
            return p;
        }
    }

    /// <summary>Runs the posters: which bounty each shows, the e-paper / screen refresh flash, rendering art on demand.</summary>
    public class BountyPosterBoard : MonoBehaviour
    {
        /// <summary>Seconds each bounty stays up.</summary>
        public static float Interval = 7f;
        /// <summary>Posters further than this from the camera aren't updated.</summary>
        public static float Range = 110f;

        static BountyPosterBoard _instance;
        readonly List<BountyDefinition> _list = new List<BountyDefinition>();
        float _nextList, _nextScan;
        /// <summary>Posters are checked this often (s): faces change every few seconds, flashes last ~0.2 s.</summary>
        const float ScanInterval = 0.05f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static void Ensure()
        {
            if (_instance != null || !Application.isPlaying) return;
            var go = new GameObject("Wanted Posters") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BountyPosterBoard>();
        }

        /// <summary>The bounties posters cycle through right now.</summary>
        public static IReadOnlyList<BountyDefinition> Showing => _instance != null ? _instance._list : (IReadOnlyList<BountyDefinition>)System.Array.Empty<BountyDefinition>();

        void Update()
        {
            if (Time.unscaledTime >= _nextList)
            {
                _nextList = Time.unscaledTime + 2f;
                _list.Clear();
                try { _list.AddRange(BountyManager.AccessibleCatalog()); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            BountyPosterArt.Pump();
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + ScanInterval;
            var cam = Camera.main;
            var at = cam != null ? cam.transform.position : Vector3.zero;
            float r2 = Range * Range;
            float now = Time.time;
            foreach (var p in BountyPoster.All)
            {
                if (p == null || p.target == null) continue;
                if (cam != null && (p.pos - at).sqrMagnitude > r2) continue;
                BountyDefinition want = null;
                if (_list.Count > 0)
                {
                    int idx = Mathf.FloorToInt((now + p.phase) / Interval);
                    want = _list[((idx % _list.Count) + _list.Count) % _list.Count];
                }
                if (p.flashUntil > 0f)
                {
                    if (now < p.flashUntil) continue;
                    p.flashUntil = -1f;
                    Show(p, p.pending);
                    continue;
                }
                if (p.hasShown && want == p.shown) continue;
                var mat = want != null ? BountyPosterArt.Get(want, p.style) : BountyPosterArt.Idle(p.style);
                if (mat == null) continue;   // art still rendering
                if (!p.hasShown) { Show(p, want); continue; }
                // Refresh: a beat of black (e-paper redraw / screen cut), then the new face.
                p.pending = want;
                p.flashUntil = now + (p.style == PosterStyle.Paper ? 0.22f : 0.12f);
                p.target.sharedMaterial = BountyPosterArt.Blank(p.style);
            }
        }

        static void Show(BountyPoster p, BountyDefinition def)
        {
            var mat = def != null ? BountyPosterArt.Get(def, p.style) : BountyPosterArt.Idle(p.style);
            if (mat == null) mat = BountyPosterArt.Placeholder(p.style);
            p.target.sharedMaterial = mat;
            p.shown = def;
            p.hasShown = true;
        }
    }

    /// <summary>
    /// Wanted poster artwork, one per bounty and style, laid out with UI and rendered once into a texture:
    /// WANTED header, the subject's portrait, name and alias, threat, last seen, and the reward.
    /// </summary>
    public static class BountyPosterArt
    {
        public const int W = 512, H = 720;
        public const float Aspect = W / (float)H;
        const int StudioLayer = 28;

        static readonly Dictionary<(BountyDefinition, PosterStyle), Material> Mats = new Dictionary<(BountyDefinition, PosterStyle), Material>();
        static readonly List<(BountyDefinition def, PosterStyle style)> Queue = new List<(BountyDefinition, PosterStyle)>();
        static Material _paperHolder, _screenHolder, _paperBlank, _screenBlank;
        static Mesh _quad;
        static Camera _cam;
        static Texture2D _paperTex;
        static int _lastPumpFrame = -1, _builtFrame = -1;
        static GameObject _building;
        static (BountyDefinition def, PosterStyle style) _buildingKey;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Mats.Clear();
            Queue.Clear();
            _paperHolder = _screenHolder = _paperBlank = _screenBlank = null;
            _cam = null;
            _paperTex = null;
            _building = null;
            _lastPumpFrame = _builtFrame = -1;
        }

        /// <summary>A unit quad facing -Z (so a transform looking at the wall shows it outward).</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "Poster Quad", hideFlags = HideFlags.DontSave };
                _quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
                _quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                _quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
                _quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                _quad.RecalculateTangents();
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        // ================================================================== materials

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");

        static Material MakeMat(PosterStyle style, Texture tex, Color tint, string name)
        {
            Material m;
            if (style == PosterStyle.Paper)
            {
                m = new Material(Lit) { name = name, hideFlags = HideFlags.DontSave };
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Smoothness", 0.18f);
                m.SetFloat("_Metallic", 0f);
                // E-paper with a faint front light, so it reads at night without glowing like a screen.
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", tint * 0.14f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m = new Material(Unlit) { name = name, hideFlags = HideFlags.DontSave };
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tint * 1.35f);
            }
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Shown before the art exists (and in edit mode).</summary>
        public static Material Placeholder(PosterStyle style)
        {
            if (style == PosterStyle.Paper)
                return _paperHolder != null ? _paperHolder : (_paperHolder = MakeMat(style, PaperTexture, new Color(0.85f, 0.83f, 0.78f), "Poster Placeholder"));
            return _screenHolder != null ? _screenHolder : (_screenHolder = MakeMat(style, Texture2D.blackTexture, new Color(0.02f, 0.05f, 0.08f), "Screen Placeholder"));
        }

        /// <summary>The blank frame between two posters.</summary>
        public static Material Blank(PosterStyle style)
        {
            if (style == PosterStyle.Paper)
                return _paperBlank != null ? _paperBlank : (_paperBlank = MakeMat(style, Texture2D.whiteTexture, new Color(0.06f, 0.06f, 0.06f), "Poster Refresh"));
            return _screenBlank != null ? _screenBlank : (_screenBlank = MakeMat(style, Texture2D.blackTexture, Color.black, "Screen Refresh"));
        }

        /// <summary>No bounties unlocked: an HSC notice instead (null while it's being made).</summary>
        public static Material Idle(PosterStyle style) => Get(null, style);

        /// <summary>The poster for <paramref name="def"/> (null: the HSC notice) in <paramref name="style"/>, or null while it's being made (it's queued).</summary>
        public static Material Get(BountyDefinition def, PosterStyle style)
        {
            if (Mats.TryGetValue((def, style), out var m) && m != null) return m;
            if (!Application.isPlaying) return Placeholder(style);
            if (!Queue.Contains((def, style)) && !(_building != null && _buildingKey == (def, style))) Queue.Add((def, style));
            return null;
        }

        /// <summary>
        /// Makes posters one at a time: lays a queued one out this frame, renders and reads it back the next
        /// (so the UI has had its normal end-of-frame rebuild before it's drawn).
        /// </summary>
        public static void Pump()
        {
            if (Time.frameCount == _lastPumpFrame) return;
            _lastPumpFrame = Time.frameCount;
            if (_building != null)
            {
                if (Time.frameCount == _builtFrame) return;
                var key = _buildingKey;
                Texture tex = null;
                try { tex = Capture(); }
                catch (System.Exception e) { Debug.LogException(e); }
                Object.Destroy(_building);
                _building = null;
                Mats[key] = tex != null
                    ? MakeMat(key.style, tex, Color.white, key.def != null ? $"Wanted {key.def.subjectName} ({key.style})" : "HSC Notice " + key.style)
                    : Placeholder(key.style);
                return;
            }
            if (Queue.Count == 0) return;
            _buildingKey = Queue[0];
            Queue.RemoveAt(0);
            try { Build(_buildingKey.def, _buildingKey.style); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (_building != null) Object.Destroy(_building);
                _building = null;
                Mats[_buildingKey] = Placeholder(_buildingKey.style);
            }
            _builtFrame = Time.frameCount;
        }

        // ================================================================== rendering

        static readonly Vector3 StudioPos = new Vector3(0f, -5200f, 0f);

        static void EnsureCamera()
        {
            if (_cam != null) return;
            var go = new GameObject("Poster Studio Camera") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetPositionAndRotation(StudioPos, Quaternion.identity);
            _cam = go.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.cullingMask = 1 << StudioLayer;
            _cam.orthographic = true;
            _cam.orthographicSize = 5f;
            _cam.aspect = Aspect;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 20f;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
        }

        /// <summary>Lays the poster out as a W×H world-space canvas filling the studio camera's view.</summary>
        static void Build(BountyDefinition def, PosterStyle style)
        {
            EnsureCamera();
            _building = new GameObject("Poster Canvas", typeof(RectTransform)) { layer = StudioLayer, hideFlags = HideFlags.HideAndDontSave };
            var rect = (RectTransform)_building.transform;
            var canvas = _building.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _cam;
            rect.sizeDelta = new Vector2(W, H);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.SetPositionAndRotation(StudioPos + Vector3.forward * 2f, Quaternion.identity);
            rect.localScale = Vector3.one * (_cam.orthographicSize * 2f / H);
            Layout(rect, def, style);
            foreach (var t in _building.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StudioLayer;
        }

        /// <summary>
        /// Renders the canvas built last frame into a texture that stays on the GPU (with mipmaps). It used to be read
        /// back to the CPU and compressed there: ~25 ms on the main thread for every new poster, a hitch each time
        /// one came into range.
        /// </summary>
        static Texture Capture()
        {
            EnsureCamera();
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var result = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Wanted Poster", hideFlags = HideFlags.DontSave,
                useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4,
            };
            result.Create();
            bool fog = RenderSettings.fog;
            try
            {
                Canvas.ForceUpdateCanvases();
                RenderSettings.fog = false;
                _cam.aspect = Aspect;
                _cam.targetTexture = rt;
                _cam.Render();
                Graphics.CopyTexture(rt, 0, 0, result, 0, 0);
                result.GenerateMips();
            }
            finally
            {
                RenderSettings.fog = fog;
                _cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
            }
            return result;
        }

        static RectTransform Box(RectTransform parent, string name, float x, float yTop, float w, float h)
        {
            var r = DeviceUI.Rect(parent, name);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -yTop);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        static Text Label(RectTransform parent, string text, Font font, int size, Color c, TextAnchor align, float x, float yTop, float w, float h, int minSize = 10)
        {
            var t = DeviceUI.Text(parent, text, font, size, c, align, false, "Text");
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -yTop);
            r.sizeDelta = new Vector2(w, h);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = minSize;
            t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static void Layout(RectTransform root, BountyDefinition def, PosterStyle style)
        {
            bool paper = style == PosterStyle.Paper;
            Color ink = paper ? new Color(0.09f, 0.08f, 0.07f) : HSCTheme.Ice;
            Color red = paper ? new Color(0.58f, 0.06f, 0.05f) : HSCTheme.Red;
            Color dim = paper ? new Color(0.28f, 0.25f, 0.22f) : HSCTheme.Text;
            Color line = paper ? new Color(0.2f, 0.17f, 0.14f) : HSCTheme.BorderBright;

            // Background.
            if (paper)
            {
                var bg = DeviceUI.Rect(root, "Paper").gameObject.AddComponent<RawImage>();
                bg.texture = PaperTexture;
                bg.uvRect = new Rect(0f, 0f, 1f, 1.4f);
                bg.rectTransform.FillParent();
            }
            else
            {
                DeviceUI.Img(root, HSCTheme.BgDeep, null, "Back").rectTransform.FillParent();
                var glow = DeviceUI.Img(root, HSCTheme.RedBg2.Alpha(0.9f), DeviceUI.GradientV, "Glow");
                glow.rectTransform.FillParent(0f, 0f, 0f, H * 0.55f);
            }
            DeviceUI.Img(root, line, DeviceUI.Border2, "Frame").rectTransform.FillParent(14f, 14f, 14f, 14f);
            if (!paper) DeviceUI.Img(root, HSCTheme.Red.Alpha(0.6f), DeviceUI.Border, "Outer").rectTransform.FillParent(6f, 6f, 6f, 6f);

            // Header.
            var head = Label(root, def != null ? "WANTED" : "HSC", DeviceFonts.Heavy, 92, red, TextAnchor.MiddleCenter, 24f, 26f, W - 48f, 100f);
            if (!paper) DeviceUI.AddGlow(head, HSCTheme.Red, 1.2f);
            Label(root, DeviceUI.Track(def != null ? "DEAD OR ALIVE" : "HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 22, ink, TextAnchor.MiddleCenter, 24f, 122f, W - 48f, 30f);

            if (def == null)
            {
                Label(root, "NO OPEN CONTRACTS\nIN YOUR CLEARANCE", DeviceFonts.Heavy, 34, ink, TextAnchor.MiddleCenter, 40f, 260f, W - 80f, 120f);
                Label(root, "Level up to unlock bounties in the Subs, the Slums and Rich.\nOpen the HSC app on your armband or laptop.", DeviceFonts.Body, 24, dim, TextAnchor.MiddleCenter, 40f, 400f, W - 80f, 120f);
                Footer(root, null, ink, red, dim, paper);
                return;
            }

            // Portrait.
            const float pw = 244f, ph = 292f;   // leaves room for name, alias and threat above the reward band
            float px = (W - pw) * 0.5f, py = 166f;
            var frame = Box(root, "Portrait Frame", px - 8f, py - 8f, pw + 16f, ph + 16f);
            DeviceUI.Img(frame, paper ? new Color(0.12f, 0.11f, 0.1f) : HSCTheme.BorderBright, null, "Back").rectTransform.FillParent();
            var pic = Box(root, "Portrait", px, py, pw, ph).gameObject.AddComponent<RawImage>();
            pic.texture = BountyStudio.Portrait(def);
            pic.color = paper ? new Color(0.92f, 0.9f, 0.86f) : Color.white;
            // Case number stamped across the corner.
            var stamp = Label(root, "CASE " + def.caseNumber, DeviceFonts.Display, 16, paper ? red.Alpha(0.85f) : HSCTheme.RedText, TextAnchor.MiddleLeft, px + 10f, py + ph - 32f, pw - 20f, 24f);
            stamp.rectTransform.localRotation = Quaternion.identity;

            // Name, alias.
            float y = py + ph + 14f;
            Label(root, def.subjectName.ToUpperInvariant(), DeviceFonts.Heavy, 40, ink, TextAnchor.MiddleCenter, 24f, y, W - 48f, 46f, 18);
            y += 46f;
            string alias = string.IsNullOrEmpty(def.alias) ? def.classification : "a.k.a. “" + def.alias + "”";
            Label(root, alias, DeviceFonts.BodyBold, 26, dim, TextAnchor.MiddleCenter, 24f, y, W - 48f, 30f, 14);
            y += 36f;

            // Threat / zone row.
            var threat = BountyDefinition.ThreatColor(def.threat);
            var chip = Box(root, "Threat", 36f, y, 200f, 30f);
            DeviceUI.Img(chip, paper ? Color.Lerp(threat, Color.black, 0.35f) : threat.Alpha(0.22f), null, "Back").rectTransform.FillParent();
            if (!paper) DeviceUI.Img(chip, threat, DeviceUI.Border, "Edge").rectTransform.FillParent();
            Label(chip, "THREAT: " + def.threat.ToString().ToUpperInvariant(), DeviceFonts.Display, 17, paper ? Color.white : threat, TextAnchor.MiddleCenter, 0f, 0f, 200f, 30f);
            Label(root, "LAST SEEN: " + def.ZoneName.ToUpperInvariant(), DeviceFonts.Display, 17, ink, TextAnchor.MiddleRight, 244f, y, W - 244f - 36f, 30f, 10);
            Footer(root, def, ink, red, dim, paper);
        }

        static void Footer(RectTransform root, BountyDefinition def, Color ink, Color red, Color dim, bool paper)
        {
            // Reward band.
            var band = Box(root, "Reward", 24f, H - 132f, W - 48f, 70f);
            DeviceUI.Img(band, paper ? red : HSCTheme.RedBg2, null, "Back").rectTransform.FillParent();
            if (!paper) DeviceUI.Img(band, HSCTheme.Red, DeviceUI.Border2, "Edge").rectTransform.FillParent();
            string reward = def != null ? "REWARD  " + Bank.Format(def.reward) : "BOUNTIES POSTED DAILY";
            var rt = Label(band, reward, DeviceFonts.Heavy, 36, paper ? new Color(1f, 0.95f, 0.85f) : HSCTheme.Ice, TextAnchor.MiddleCenter, 8f, 0f, W - 64f, 70f, 16);
            if (!paper) DeviceUI.AddGlow(rt, HSCTheme.Red, 0.8f);
            Label(root, DeviceUI.Track("HSC  //  HUMAN SYSTEMS CHECK") + "\nBring the body to any police front desk to get paid.", DeviceFonts.Body, 18, dim, TextAnchor.MiddleCenter, 24f, H - 58f, W - 48f, 44f, 10);
        }

        /// <summary>Slightly yellowed, mottled paper.</summary>
        static Texture2D PaperTexture
        {
            get
            {
                if (_paperTex != null) return _paperTex;
                const int n = 128;
                _paperTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Poster Paper", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[n * n];
                var rng = new System.Random(5);
                var grain = new float[n * n];
                for (int i = 0; i < grain.Length; i++) grain[i] = (float)rng.NextDouble();
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float g = 0f;
                    for (int k = -2; k <= 2; k++) g += grain[((y + k + n) % n) * n + (x + k * 3 + n) % n];
                    g /= 5f;
                    float f = grain[y * n + x];
                    var c = new Color(0.9f, 0.86f, 0.76f) * (0.9f + 0.1f * g) * (0.97f + 0.03f * f);
                    px[y * n + x] = new Color(c.r, c.g, c.b, 1f);
                }
                _paperTex.SetPixels32(px);
                _paperTex.Apply(true, true);
                return _paperTex;
            }
        }
    }
}
