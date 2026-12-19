using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Animates the city's shared materials (blinking aviation lights, flickering neon, glitching billboards,
    /// scrolling tickers, pulsing holograms). Materials are cloned on start so the saved material assets are
    /// never modified by play mode.
    /// </summary>
    public class CityAmbientAnimator : MonoBehaviour
    {
        public CityMaterialLibrary library;
        [Tooltip("Renderers under this root get the animated material clones. Defaults to this transform.")]
        public Transform cityRoot;
        [Range(0f, 3f)] public float tickerSpeed = 0.25f;
        [Range(0f, 1f)] public float flickerAmount = 1f;
        [Tooltip("Billboards shine steadily (real LED screens) instead of pulsing and glitching.")]
        public bool steadyScreens;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        class Anim
        {
            public Material mat;
            public int prop;
            public Color baseColor;
            public Vector4 baseST;
            public int kind;   // 0 blink, 1 flicker, 2 billboard, 3 ticker, 4 hologram
            public int index;
            public float seed;
        }

        readonly List<Anim> _anims = new List<Anim>();

        void Start()
        {
            if (library == null) return;
            var map = new Dictionary<Material, Material>();
            void Register(Material[] mats, int kind, int prop)
            {
                if (mats == null) return;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null || map.ContainsKey(src)) continue;
                    var clone = new Material(src) { name = src.name + " (Animated)" };
                    map[src] = clone;
                    _anims.Add(new Anim
                    {
                        mat = clone, prop = prop, baseColor = clone.GetColor(prop),
                        baseST = clone.HasProperty(BaseMapST) ? clone.GetVector(BaseMapST) : new Vector4(1, 1, 0, 0),
                        kind = kind, index = i, seed = Random.value * 100f
                    });
                }
            }
            Register(library.blinkRed, 0, BaseColor);
            Register(library.neonFlicker, 1, BaseColor);
            Register(library.billboards, 2, EmissionColor);
            Register(library.tickers, 3, BaseColor);
            Register(library.holograms, 4, BaseColor);

            var root = cityRoot != null ? cityRoot : transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] != null && map.TryGetValue(shared[i], out var clone)) { shared[i] = clone; changed = true; }
                if (changed) r.sharedMaterials = shared;
            }
        }

        void OnDestroy()
        {
            foreach (var a in _anims) if (a.mat != null) Destroy(a.mat);
            _anims.Clear();
        }

        void Update()
        {
            float t = Time.time;
            foreach (var a in _anims)
            {
                switch (a.kind)
                {
                    case 0: // aviation blink: short flash every ~1.5 s, phases offset
                    {
                        float p = Mathf.Repeat(t / 1.5f + a.index / 3f, 1f);
                        float k = p < 0.12f ? 1f : 0.03f;
                        a.mat.SetColor(a.prop, a.baseColor * k);
                        break;
                    }
                    case 1: // neon tube flicker: mostly on, with sporadic stutter bursts
                    {
                        float burst = Mathf.PerlinNoise(a.seed, t * 0.35f);
                        float k = 1f;
                        if (burst > 0.62f)
                            k = Mathf.PerlinNoise(a.seed + 10f, t * 25f) > 0.45f ? 1f : 0.08f;
                        k = Mathf.Lerp(1f, k, flickerAmount);
                        a.mat.SetColor(a.prop, a.baseColor * k);
                        break;
                    }
                    case 2: // billboards
                    {
                        if (steadyScreens) break;
                        float k;
                        if (a.index == 0) k = 0.85f + 0.15f * Mathf.Sin(t * 2.1f);
                        else if (a.index == 1)
                        {
                            float g = Mathf.PerlinNoise(a.seed, t * 3f);
                            k = g > 0.7f ? Random.Range(0.2f, 1.4f) : 1f;
                            var st = a.baseST;
                            if (g > 0.72f) st.z += Random.Range(-0.004f, 0.004f);
                            a.mat.SetVector(BaseMapST, st);
                        }
                        else k = 0.6f + 0.4f * Mathf.Sin(t * 0.7f + a.seed);
                        a.mat.SetColor(a.prop, a.baseColor * Mathf.Lerp(1f, k, flickerAmount));
                        break;
                    }
                    case 3: // tickers scroll sideways through the glyph atlas
                    {
                        var st = a.baseST;
                        st.z = Mathf.Repeat(st.z + t * tickerSpeed * (a.index % 2 == 0 ? 1f : -0.7f), 1f);
                        a.mat.SetVector(BaseMapST, st);
                        break;
                    }
                    case 4: // holograms: scanlines crawl upward, gentle shimmer
                    {
                        var st = a.baseST;
                        st.w = Mathf.Repeat(t * 0.15f, 1f);
                        a.mat.SetVector(BaseMapST, st);
                        float shimmer = 0.8f + 0.2f * Mathf.PerlinNoise(a.seed, t * 6f);
                        if (Mathf.PerlinNoise(a.seed + 3f, t * 0.5f) > 0.75f) shimmer *= Random.Range(0.3f, 1f);
                        var c = a.baseColor * shimmer; c.a = a.baseColor.a;
                        a.mat.SetColor(a.prop, c);
                        break;
                    }
                }
            }
        }
    }
}
