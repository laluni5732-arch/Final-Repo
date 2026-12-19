using System.Collections.Generic;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Plain colour materials for the district buildings, facilities and props (made once per colour, shared, never
    /// saved): lit surfaces, glowing neon, and the see-through hologram used by the zone barriers.
    /// </summary>
    public static class DistrictMaterials
    {
        static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();
        static Shader _lit, _unlit;
        static Texture2D _stripes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            _lit = _unlit = null;
            _stripes = null;
        }

        static int Q(float v) => Mathf.Clamp(Mathf.RoundToInt(v * 31f), 0, 255);
        static long Key(int kind, Color c, float a, float b) =>
            ((long)kind << 56) | ((long)Q(c.r) << 40) | ((long)Q(c.g) << 32) | ((long)Q(c.b) << 24) | ((long)Q(a) << 16) | ((long)Q(b) << 8) | (long)Q(c.a);

        /// <summary>A lit surface in a colour.</summary>
        public static Material Lit(Color c, float metallic = 0f, float smoothness = 0.35f)
        {
            long k = Key(1, c, metallic, smoothness);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            _lit ??= Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(_lit) { name = "District " + ColorUtility.ToHtmlStringRGB(c), hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            Cache[k] = m;
            return m;
        }

        /// <summary>A glowing (unlit, HDR) colour: neon tubes, screens, lamps.</summary>
        public static Material Glow(Color c, float intensity = 4f)
        {
            long k = Key(2, c, intensity / 16f, 0f);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            _unlit ??= Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(_unlit) { name = "District Glow " + ColorUtility.ToHtmlStringRGB(c), hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.SetColor("_BaseColor", new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f));
            Cache[k] = m;
            return m;
        }

        /// <summary>A see-through glowing hologram with moving stripes (zone barriers). Two-sided, additive.</summary>
        public static Material Hologram(Color c, float intensity = 1.6f)
        {
            long k = Key(3, c, intensity / 16f, 0f);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            _unlit ??= Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(_unlit) { name = "District Hologram " + ColorUtility.ToHtmlStringRGB(c), hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", new Color(c.r * intensity, c.g * intensity, c.b * intensity, 0.55f));
            m.SetTexture("_BaseMap", Stripes);
            CyberpunkCity.CityMaterialLibrary.Transparent(m, true, true);
            Cache[k] = m;
            return m;
        }

        /// <summary>Diagonal warning stripes with a bright top / bottom edge and soft scanlines (tiles along U).</summary>
        public static Texture2D Stripes
        {
            get
            {
                if (_stripes != null) return _stripes;
                const int w = 128, h = 128;
                _stripes = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Barrier Stripes", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)(h - 1);
                    bool stripe = ((x + y) / 16) % 2 == 0;
                    float a = stripe ? 0.55f : 0.12f;
                    a *= 0.75f + 0.25f * Mathf.Sin(y * 0.8f);                 // scanlines
                    float edge = Mathf.Max(Mathf.InverseLerp(0.1f, 0f, v), Mathf.InverseLerp(0.9f, 1f, v));
                    a = Mathf.Max(a, edge);                                    // bright rails top and bottom
                    a *= Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.15f, 0.85f, v));   // fades upwards
                    byte b = (byte)(Mathf.Clamp01(a) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, b);
                }
                _stripes.SetPixels32(px);
                _stripes.Apply(true, false);
                return _stripes;
            }
        }
    }
}
