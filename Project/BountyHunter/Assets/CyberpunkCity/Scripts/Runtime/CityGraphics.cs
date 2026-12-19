using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Runtime graphics knobs the city reads (set from Options ▸ Graphics by GameMenu.GameSettings). Everything
    /// here only changes how much is drawn, never the city's layout, so co-op worlds still match.
    /// </summary>
    public static class CityGraphics
    {
        /// <summary>Most city lights (street lamps, signs, interiors) switched on at once: the ones nearest the camera.</summary>
        public static int MaxLights = 96;
        /// <summary>City lights whose glow ends farther than this from the camera are switched off (metres).</summary>
        public static float LightDistance = 160f;
        /// <summary>Live reflections around the camera: 0 off (a fixed night sky reflection), 1 low, 2 high.</summary>
        public static int Reflections = 1;
        /// <summary>Rain particles, 0 (none) .. 1 (full).</summary>
        public static float RainDensity = 0.75f;
        /// <summary>
        /// Rooms seen through building windows (interior mapping) are drawn up to this distance; farther windows use a
        /// flat lit pane. 0 = no limit.
        /// </summary>
        public static float WindowDetailDistance = 220f;
        /// <summary>How many pedestrians walk the streets, 0..1 of the district's crowd.</summary>
        public static float CrowdDensity = 1f;
        /// <summary>The city's own fog density (draw distance below the fog's reach thickens it so the cut-off is hidden).</summary>
        public static float BaseFogDensity;

        /// <summary>Bumped on every change, so systems can tell they need to re-apply.</summary>
        public static int Version { get; private set; } = 1;

        static readonly int FacadeLodId = Shader.PropertyToID("_CityFacadeLod");

        public static void NotifyChanged()
        {
            Version++;
            // 0 in the shader means "no limit" (also the value before anything sets it).
            Shader.SetGlobalFloat(FacadeLodId, WindowDetailDistance <= 0f ? 0f : Mathf.Max(0.01f, WindowDetailDistance));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Version++;
    }

    /// <summary>
    /// Keeps only the city lights near the camera switched on (Options ▸ Graphics ▸ Dynamic Lights). The city has
    /// hundreds of street lamps, signs and room lights, and every one inside the view costs time on every pixel it
    /// touches. Far ones are switched off (their lamp heads and signs still glow: that's their emissive material),
    /// fading in and out so nothing pops. Lights are re-ranked a few times a second, not every frame.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityLightManager : MonoBehaviour
    {
        public static CityLightManager Instance { get; private set; }

        const float RankInterval = 0.25f, FadeSpeed = 2.5f;

        readonly List<Light> _lights = new List<Light>();
        readonly List<float> _base = new List<float>();
        readonly List<float> _level = new List<float>();   // 0..1 current fade
        readonly List<bool> _want = new List<bool>();
        readonly List<float> _range = new List<float>();
        float[] _keys = new float[0];
        int[] _order = new int[0];
        float _nextRank;
        int _version = -1;
        Vector3 _lastCam = new Vector3(1e9f, 0f, 0f);

        public int Count => _lights.Count;
        public int ActiveCount { get; private set; }

        void OnEnable() => Instance = this;

        System.Collections.IEnumerator Start()
        {
            // Lights other systems add to the city once it is built (shops, dealerships...) join in too.
            yield return null;
            RegisterAllUnder(transform);
            yield return new WaitForSeconds(3f);
            RegisterAllUnder(transform);
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Hands a (static) light to the manager. It must be on; the manager decides from now on.</summary>
        public void Register(Light l)
        {
            if (l == null || l.type == LightType.Directional || _lights.Contains(l)) return;
            _lights.Add(l);
            _base.Add(l.intensity);
            _level.Add(0f);
            _want.Add(false);
            _range.Add(l.range);
            l.enabled = false;
            _nextRank = 0f;
        }

        /// <summary>Takes over every point / spot light under <paramref name="root"/> that is on right now.</summary>
        public void RegisterAllUnder(Transform root)
        {
            foreach (var l in root.GetComponentsInChildren<Light>(false))
                if (l.enabled && l.type != LightType.Directional) Register(l);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _lights.Count == 0) return;
            var cp = cam.transform.position;
            float now = Time.unscaledTime;
            if (_version != CityGraphics.Version || now >= _nextRank || (cp - _lastCam).sqrMagnitude > 25f * 25f)
            {
                _version = CityGraphics.Version;
                _nextRank = now + RankInterval;
                _lastCam = cp;
                Rank(cp);
            }
            float step = Time.unscaledDeltaTime * FadeSpeed;
            int active = 0;
            for (int i = 0; i < _lights.Count; i++)
            {
                var l = _lights[i];
                if (l == null) continue;
                float target = _want[i] ? 1f : 0f;
                float cur = _level[i];
                if (cur != target)
                {
                    cur = Mathf.MoveTowards(cur, target, step);
                    _level[i] = cur;
                    l.intensity = _base[i] * cur;
                    bool on = cur > 0.001f;
                    if (l.enabled != on) l.enabled = on;
                }
                if (cur > 0f) active++;
            }
            ActiveCount = active;
        }

        void Rank(Vector3 cam)
        {
            int n = _lights.Count;
            if (_keys.Length < n) { _keys = new float[n]; _order = new int[n]; }
            float maxD = Mathf.Max(0f, CityGraphics.LightDistance);
            int cands = 0;
            for (int i = 0; i < n; i++)
            {
                var l = _lights[i];
                if (l == null) { _want[i] = false; continue; }
                // Distance to where the light's glow ends (a big lamp reaches the camera from farther away).
                // Read live: a few lights move (the elevator car's).
                float d = Mathf.Max(0f, Vector3.Distance(cam, l.transform.position) - _range[i]);
                // Lights already on get a little slack, so lights at the edge don't flick on and off.
                if (_want[i]) d -= 6f;
                _want[i] = false;
                if (d > maxD) continue;
                _keys[cands] = d;
                _order[cands] = i;
                cands++;
            }
            System.Array.Sort(_keys, _order, 0, cands);
            int keep = Mathf.Min(cands, Mathf.Max(0, CityGraphics.MaxLights));
            for (int k = 0; k < keep; k++) _want[_order[k]] = true;
        }
    }
}
