using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Switches the city's tree cells off beyond a distance from the camera (play mode only; the editor shows them all).
    /// Distance, not screen size like an LODGroup: with a wide field of view (110 degrees) screen-size culling dropped trees at
    /// half the distance. Options > Graphics > Draw Distance stretches it through the LOD bias (x1 .. x2.5).
    /// A slice of the cells is checked each frame, so the cost stays flat however many there are.
    /// </summary>
    public class CityFoliageCuller : MonoBehaviour
    {
        public float baseDistance = 240f;
        const int Slices = 8;

        Renderer[] _renderers = new Renderer[0];
        Bounds[] _bounds = new Bounds[0];
        bool[] _on = new bool[0];
        int _next;
        bool _showAll;

        public int Count => _renderers.Length;

        static readonly List<CityFoliageCuller> _all = new List<CityFoliageCuller>();
        /// <summary>Every culler in the scene (the city is generated DontSave, so FindObjectsByType can't see them).</summary>
        public static IReadOnlyList<CityFoliageCuller> All => _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all.Clear();

        void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
        void OnDisable() => _all.Remove(this);

        public void Init(List<Renderer> renderers)
        {
            _renderers = renderers.ToArray();
            _bounds = new Bounds[_renderers.Length];
            _on = new bool[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _bounds[i] = _renderers[i] != null ? _renderers[i].bounds : default;
                _on[i] = _renderers[i] != null && _renderers[i].enabled;
            }
            _next = 0;
        }

        /// <summary>
        /// Every tree on (the satellite map photographs the whole city at once), then back to distance culling:
        /// <c>false</c> leaves them on and the normal pass switches the far ones off again over the next few frames.
        /// </summary>
        public void ShowAll(bool on)
        {
            _showAll = on;
            if (!on) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].enabled = true;
                _on[i] = true;
            }
        }

        void LateUpdate()
        {
            int n = _renderers.Length;
            if (n == 0 || _showAll) return;
            var cam = Camera.main;
            if (cam == null) return;
            var p = cam.transform.position;
            float d = baseDistance * Mathf.Max(1f, QualitySettings.lodBias);
            float d2 = d * d;
            int per = n / Slices + 1;
            for (int k = 0; k < per; k++)
            {
                int i = _next;
                _next = (_next + 1) % n;
                var r = _renderers[i];
                if (r == null) continue;
                bool want = _bounds[i].SqrDistance(p) < d2;
                if (want == _on[i]) continue;
                _on[i] = want;
                r.enabled = want;
            }
        }
    }
}
