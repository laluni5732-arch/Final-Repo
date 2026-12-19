using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameHUD
{
    /// <summary>
    /// The city map's satellite view: the real city photographed from straight above, the way a satellite would see
    /// it on a clear day (roofs, streets, trees, cars, shadows), instead of the minimap's flat colour scan.
    ///
    /// Once the city is built, a hidden orthographic camera looks straight down and renders the walled city in tiles
    /// (each rendered at twice the size and scaled down for clean edges) into one big texture that stays on the GPU.
    /// For each tile the night is swapped for daylight for just that one render (a high sun with shadows, sky
    /// light, no fog or rain, dry streets) and put straight back, so the game itself never sees it. It takes about a
    /// second, during the loading screen (<see cref="Busy"/>).
    /// </summary>
    public sealed class SatelliteMap : MonoBehaviour
    {
        public static SatelliteMap Instance { get; private set; }

        /// <summary>The finished picture (null until <see cref="Ready"/>). Row 0 = the south edge of <see cref="WorldRect"/>.</summary>
        public static Texture Texture => Ready ? Instance._rt : null;
        /// <summary>World X / Z covered by <see cref="Texture"/>.</summary>
        public static Rect WorldRect => Instance != null ? Instance._area : default;
        public static bool Ready => Instance != null && Instance._ready && Instance._rt != null && Instance._rt.IsCreated();
        /// <summary>Still photographing the city.</summary>
        public static bool Busy => Instance != null && Instance._busy;
        public static float Progress => Instance != null ? Instance._progress : 0f;

        /// <summary>Texture size (pixels, square). 4096 covers the city at about 0.35 m per pixel.</summary>
        public static int Resolution = 4096;
        const int Tiles = 4;            // per side
        const int Supersample = 2;

        CyberpunkCityGenerator _city;
        RenderTexture _rt;
        Rect _area;
        bool _ready, _busy;
        float _progress;
        Coroutine _routine;
        CityFoliageCuller[] _cullers;

        RenderTexture _big, _small;
        GameObject _camGo, _sunGo;

        /// <summary>Puts back everything a capture borrowed (also when one is cut short).</summary>
        void ReleaseTrees()
        {
            if (_cullers != null) foreach (var c in _cullers) if (c != null) c.ShowAll(false);
            _cullers = null;
            if (_big != null) { _big.Release(); Destroy(_big); _big = null; }
            if (_small != null) { _small.Release(); Destroy(_small); _small = null; }
            if (_camGo != null) { Destroy(_camGo); _camGo = null; }
            if (_sunGo != null) { Destroy(_sunGo); _sunGo = null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>Starts photographing <paramref name="city"/> (once per city; again whenever it's rebuilt).</summary>
        public static void EnsureFor(CyberpunkCityGenerator city)
        {
            if (city == null || !Application.isPlaying) return;
            if (Instance != null && Instance._city == city) return;
            if (Instance != null) Destroy(Instance.gameObject);
            var go = new GameObject("Satellite Map");
            Instance = go.AddComponent<SatelliteMap>();
            Instance._city = city;
            city.Generated += Instance.OnGenerated;
            Instance.Capture();
        }

        void OnGenerated(CyberpunkCityGenerator _) => Capture();

        void Capture()
        {
            if (_routine != null) StopCoroutine(_routine);
            ReleaseTrees();
            _routine = StartCoroutine(CaptureRoutine());
        }

        void OnDestroy()
        {
            ReleaseTrees();
            if (_city != null) _city.Generated -= OnGenerated;
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (Instance == this) Instance = null;
        }

        // ================================================================== capture

        IEnumerator CaptureRoutine()
        {
            _busy = true;
            _ready = false;
            _progress = 0f;
            // Let a freshly generated city finish setting itself up (merged meshes, lights, trees).
            yield return null;
            yield return null;
            if (_city == null) { _busy = false; yield break; }

            var bounds = _city.PlayableBounds;
            var o = _city.transform.position;
            float side = Mathf.Max(bounds.width, bounds.height) + 24f;   // the wall and a little of what's outside
            var centre = new Vector2(bounds.center.x + o.x, bounds.center.y + o.z);
            _area = new Rect(centre - Vector2.one * side * 0.5f, Vector2.one * side);
            float top = CityTop();

            int res = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Resolution), 1024, 8192);
            if (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 2500) res = Mathf.Min(res, 2048);
            int tilePx = res / Tiles, renderPx = tilePx * Supersample;
            float tileW = side / Tiles;

            if (_rt == null || _rt.width != res)
            {
                if (_rt != null) { _rt.Release(); Destroy(_rt); }
                _rt = new RenderTexture(res, res, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None)
                {
                    name = "Satellite Map", useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
                };
                _rt.Create();
            }
            var big = _big = new RenderTexture(renderPx, renderPx, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D32_SFloat_S8_UInt) { name = "Satellite Tile (2x)" };
            var small = _small = new RenderTexture(tilePx, tilePx, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None) { name = "Satellite Tile", filterMode = FilterMode.Bilinear };
            big.Create();
            small.Create();

            var camGo = _camGo = new GameObject("Satellite Camera") { hideFlags = HideFlags.DontSave };
            camGo.transform.SetParent(transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = tileW * 0.5f;
            cam.aspect = 1f;
            float camY = top + 25f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = camY + 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.06f, 1f);
            // No UI, invisible blockers / bodies, or the hidden studio layers (posters, car and character previews).
            cam.cullingMask = ~((1 << 5) | (1 << 2) | (1 << 28) | (1 << 29) | (1 << 30));
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.useOcclusionCulling = false;
            cam.targetTexture = big;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;   // vignette / grain per tile would draw a grid on the map
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = true;
            data.requiresColorOption = CameraOverrideOption.Off;

            var sunGo = _sunGo = new GameObject("Satellite Sun") { hideFlags = HideFlags.DontSave };
            sunGo.transform.SetParent(transform, false);
            sunGo.transform.rotation = Quaternion.Euler(54f, -32f, 0f);   // mid-morning sun from the south-east
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.87f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.8f;
            sun.enabled = false;

            // Every tree on for the whole capture (the GPU-driven renderer only notices a renderer switching on at
            // the end of a frame, so they can't just be flicked on per tile). Hidden behind the loading screen.
            _cullers = new List<CityFoliageCuller>(CityFoliageCuller.All).ToArray();
            foreach (var c in _cullers) if (c != null) c.ShowAll(true);
            for (int ty = 0; ty < Tiles; ty++)
            {
                for (int tx = 0; tx < Tiles; tx++)
                {
                    if (_city == null || cam == null) break;
                    float cx = _area.xMin + (tx + 0.5f) * tileW, cz = _area.yMin + (ty + 0.5f) * tileW;
                    // Straight down, north (+Z) at the top of the picture.
                    camGo.transform.SetPositionAndRotation(new Vector3(cx, camY, cz), Quaternion.Euler(90f, 0f, 0f));
                    // Render a frame later: the GPU-driven renderer reads where things are from the last frame.
                    yield return null;
                    if (cam == null) break;
                    RenderInDaylight(cam, sun, camY);
                    Graphics.Blit(big, small);   // 2:1 bilinear = a 4-sample average: smooth edges
                    Graphics.CopyTexture(small, 0, 0, 0, 0, tilePx, tilePx, _rt, 0, 0, tx * tilePx, ty * tilePx);
                    _progress = (ty * Tiles + tx + 1f) / (Tiles * Tiles);
                }
            }
            _rt.GenerateMips();
            ReleaseTrees();
            _ready = _city != null;
            _busy = false;
            _progress = 1f;
            _routine = null;
        }

        /// <summary>Height of the tallest thing in the city (the camera goes above it).</summary>
        float CityTop()
        {
            float top = 80f;
            var root = _city != null ? _city.GeneratedRoot : null;
            if (root == null) return 400f;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                float y = r.bounds.max.y;
                if (y > top && y < 2000f) top = y;
            }
            return Mathf.Min(top, 1200f);
        }

        static readonly int WetnessId = Shader.PropertyToID("_CityWetness");

        /// <summary>One render with the night swapped for a clear day, everything put back straight after.</summary>
        static void RenderInDaylight(Camera cam, Light sun, float camY)
        {
            var moon = RenderSettings.sun;
            bool moonOn = moon != null && moon.enabled;
            var probe = RenderSettings.ambientProbe;
            var ambMode = RenderSettings.ambientMode;
            bool fog = RenderSettings.fog;
            float reflIntensity = RenderSettings.reflectionIntensity;
            float wet = Shader.GetGlobalFloat(WetnessId);
            float lodBias = QualitySettings.lodBias;
            int maxLod = QualitySettings.maximumLODLevel;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float shadowDist = 0f, smallMesh = 0f;
            int cascades = 1, shadowRes = 2048;
            if (urp != null)
            {
                shadowDist = urp.shadowDistance;
                cascades = urp.shadowCascadeCount;
                shadowRes = urp.mainLightShadowmapResolution;
                smallMesh = urp.smallMeshScreenPercentage;
            }
            var hidden = new List<Renderer>();
            try
            {
                if (moon != null) moon.enabled = false;
                sun.enabled = true;
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = DaySky();
                RenderSettings.fog = false;
                RenderSettings.reflectionIntensity = 0.55f;
                Shader.SetGlobalFloat(WetnessId, 0f);
                QualitySettings.lodBias = 12f;           // full-detail models everywhere, not the far-away stand-ins
                QualitySettings.maximumLODLevel = 0;
                if (urp != null)
                {
                    urp.shadowDistance = camY + 60f;
                    urp.shadowCascadeCount = 1;
                    urp.mainLightShadowmapResolution = 4096;
                    urp.smallMeshScreenPercentage = 0f;
                }
                foreach (var rain in CityRain.All)
                    foreach (var r in rain.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { r.enabled = false; hidden.Add(r); }
                cam.Render();
            }
            finally
            {
                foreach (var r in hidden) if (r != null) r.enabled = true;
                if (urp != null)
                {
                    urp.shadowDistance = shadowDist;
                    urp.shadowCascadeCount = cascades;
                    urp.mainLightShadowmapResolution = shadowRes;
                    urp.smallMeshScreenPercentage = smallMesh;
                }
                QualitySettings.lodBias = lodBias;
                QualitySettings.maximumLODLevel = maxLod;
                Shader.SetGlobalFloat(WetnessId, wet);
                RenderSettings.reflectionIntensity = reflIntensity;
                RenderSettings.fog = fog;
                RenderSettings.ambientProbe = probe;
                RenderSettings.ambientMode = ambMode;
                RenderSettings.sun = moon;
                sun.enabled = false;
                if (moon != null) moon.enabled = moonOn;
            }
        }

        /// <summary>Daylight from the sky: blue from above, warm bounce from the street below.</summary>
        static SphericalHarmonicsL2 DaySky()
        {
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.36f, 0.4f, 0.46f));
            sh.AddDirectionalLight(Vector3.up, new Color(0.5f, 0.6f, 0.78f), 0.7f);
            sh.AddDirectionalLight(Vector3.down, new Color(0.3f, 0.27f, 0.22f), 0.35f);
            return sh;
        }
    }
}
