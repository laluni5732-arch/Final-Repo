using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Tileable surface detail textures made in code, for materials that used to be a flat colour: brushed and
    /// polished metal, glazed ceramic, matte paint, worn road paint, smudged glass, woven fabrics and plastic grain.
    /// Each kind comes as an albedo detail map (grey around white, so the material's colour still decides the hue),
    /// a normal map and a smoothness map (white = the material's own smoothness, darker = rougher).
    /// The editor bakes them into the city's material assets (Tools ▸ Cyberpunk City ▸ Add Surface Textures);
    /// <see cref="CityRuntimeMaterials"/> uses small ones for car interiors and tyres.
    /// </summary>
    public static class CitySurfaceTextures
    {
        public enum Kind { BrushedMetal, Polished, Ceramic, Paint, RoadPaint, Glass, Weave, Linen, Plastic, Rubber }

        public struct Set
        {
            public Texture2D albedo, normal;
            /// <summary>Smoothness variation, 0..1 (linear, R = G = B = A).</summary>
            public Texture2D smooth;
        }

        // ================================================================== noise

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>Tileable value noise with separate cell counts across u and v (stretched noise = streaks).</summary>
        static float Noise(float u, float v, int pu, int pv, int seed)
        {
            float x = u * pu, y = v * pv;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wu(int i) => ((i % pu) + pu) % pu;
            int Wv(int i) => ((i % pv) + pv) % pv;
            float a = Hash(Wu(x0), Wv(y0), seed), b = Hash(Wu(x0 + 1), Wv(y0), seed);
            float c = Hash(Wu(x0), Wv(y0 + 1), seed), d = Hash(Wu(x0 + 1), Wv(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int seed, int octaves = 4) => Fbm(u, v, period, period, seed, octaves);

        static float Fbm(float u, float v, int pu, int pv, int seed, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, pu << i, pv << i, seed + i * 31) * amp;
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        // ================================================================== building

        /// <summary>Makes the three textures of one kind. <paramref name="size"/> is a power of two.</summary>
        public static Set Make(Kind kind, int size = 512, int seed = 1)
        {
            int n = size;
            var height = new float[n * n];
            var albedo = new float[n * n];
            var smooth = new float[n * n];
            float bump = 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    int i = y * n + x;
                    Sample(kind, u, v, n, seed, out height[i], out albedo[i], out smooth[i]);
                }
            switch (kind)
            {
                case Kind.BrushedMetal: bump = 0.5f; break;
                case Kind.Polished: bump = 0.35f; break;
                case Kind.Ceramic: bump = 0.6f; break;
                case Kind.Paint: bump = 0.3f; break;
                case Kind.RoadPaint: bump = 2.2f; break;
                case Kind.Glass: bump = 0.25f; break;
                case Kind.Weave: bump = 1.4f; break;
                case Kind.Linen: bump = 1.1f; break;
                case Kind.Plastic: bump = 1.4f; break;
                case Kind.Rubber: bump = 2.4f; break;
            }
            string name = "Surf_" + kind;
            return new Set
            {
                albedo = Gray(name + "_Albedo", albedo, n, false),
                normal = NormalFrom(name + "_Normal", height, n, bump),
                smooth = Gray(name + "_Smooth", smooth, n, true),
            };
        }

        static void Sample(Kind kind, float u, float v, int n, int seed, out float h, out float a, out float s)
        {
            switch (kind)
            {
                case Kind.BrushedMetal:
                {
                    // Fine streaks along u, a few deeper scratches, soft fingerprints / wipe marks.
                    float streak = Fbm(u, v, 2, 160, seed, 3);
                    float fine = Noise(u, v, 4, 512, seed + 7);
                    float scratch = Mathf.Pow(Noise(u, v, 3, 1024, seed + 11), 18f);
                    float smudge = Fbm(u, v, 5, seed + 23, 4);
                    h = streak * 0.6f + fine * 0.4f - scratch * 0.6f;
                    a = 0.93f + 0.045f * streak + 0.025f * fine - 0.05f * scratch - 0.03f * Mathf.Clamp01(smudge * 2f - 1f);
                    s = 0.88f + 0.07f * streak - 0.12f * Mathf.Clamp01(smudge * 2.2f - 1.1f) - 0.1f * scratch;
                    break;
                }
                case Kind.Polished:
                {
                    // Nearly perfect: faint smudges and hairline scratches in random directions.
                    float smudge = Fbm(u, v, 4, seed + 3, 5);
                    float blot = Mathf.Clamp01(smudge * 2.4f - 1.3f);
                    float sc = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float ang = Hash(k, 1, seed) * Mathf.PI;
                        float cu = Mathf.Cos(ang), sv = Mathf.Sin(ang);
                        float t = u * cu + v * sv;
                        sc = Mathf.Max(sc, Mathf.Pow(Noise(t, u * sv - v * cu, 1, 700, seed + 50 + k), 30f));
                    }
                    h = -sc * 0.5f + smudge * 0.1f;
                    a = 0.97f + 0.03f * (1f - blot) - 0.05f * sc;
                    s = 0.97f - 0.3f * blot - 0.25f * sc;
                    break;
                }
                case Kind.Ceramic:
                {
                    // Glaze: gentle waviness, tiny pinholes and speckles.
                    float wave = Fbm(u, v, 3, seed, 4);
                    float speck = Hash((int)(u * n), (int)(v * n), seed + 9);
                    float pin = speck > 0.996f ? 1f : 0f;
                    h = wave * 0.5f - pin * 0.4f;
                    a = 0.95f + 0.05f * Fbm(u, v, 6, seed + 4, 3) - (speck > 0.985f ? 0.12f : 0f);
                    s = 0.93f + 0.07f * wave - pin * 0.5f;
                    break;
                }
                case Kind.Paint:
                {
                    // Roller-applied matte paint: orange peel, faint roller lap marks.
                    float peel = Fbm(u, v, 160, seed, 2);
                    float lap = Fbm(u, v, 3, 12, seed + 5, 2);
                    h = peel;
                    a = 0.96f + 0.025f * lap + 0.015f * peel;
                    s = 0.85f + 0.15f * peel;
                    break;
                }
                case Kind.RoadPaint:
                {
                    // Thermoplastic road paint worn through to the asphalt in places, with grit.
                    float wear = Fbm(u, v, 6, seed, 5);
                    float grit = Hash((int)(u * n), (int)(v * n), seed + 2);
                    float chips = Fbm(u, v, 40, seed + 8, 2);
                    float worn = Mathf.Clamp01((wear - 0.58f) * 6f) + (chips > 0.72f ? 0.6f : 0f);
                    worn = Mathf.Clamp01(worn);
                    h = (1f - worn) * 0.6f + grit * 0.4f;
                    a = Mathf.Lerp(0.98f, 0.22f, worn) * (0.9f + 0.1f * grit);
                    s = Mathf.Lerp(1f, 0.55f, worn) * (0.8f + 0.2f * grit);
                    break;
                }
                case Kind.Glass:
                {
                    // Dust, streaks from the last clean, water spots.
                    float dust = Fbm(u, v, 5, seed, 5);
                    float streak = Fbm(u, v, 24, 3, seed + 3, 2);
                    float spot = Mathf.Clamp01((Noise(u, v, 48, 48, seed + 9) - 0.82f) * 8f);
                    h = streak * 0.3f + spot * 0.2f;
                    // Dust and water marks show up lighter than the clean glass.
                    a = 0.5f + 0.35f * Mathf.Clamp01(dust * 1.6f - 0.4f) + 0.1f * streak + 0.15f * spot;
                    s = 0.95f - 0.35f * Mathf.Clamp01(dust * 2f - 1.1f) - 0.2f * spot;
                    break;
                }
                case Kind.Weave:
                case Kind.Linen:
                {
                    // Plain (linen) or 2/2 basket (upholstery) weave: threads over / under, slubs, pilling.
                    bool linen = kind == Kind.Linen;
                    int threads = linen ? 96 : 48;
                    int group = linen ? 1 : 2;
                    float tx = u * threads, ty = v * threads;
                    int ix = Mathf.FloorToInt(tx), iy = Mathf.FloorToInt(ty);
                    float fx = tx - ix, fy = ty - iy;
                    bool warpUp = ((ix / group) + (iy / group)) % 2 == 0;
                    // Thread profiles (round across the thread, slight twist along it).
                    float across = warpUp ? fx : fy;
                    float along = warpUp ? fy : fx;
                    float prof = Mathf.Sin(across * Mathf.PI);
                    float twist = 0.5f + 0.5f * Mathf.Sin((along + (warpUp ? ix : iy) * 0.37f) * Mathf.PI * 2f);
                    float threadVar = Hash(warpUp ? ix : iy, warpUp ? 1 : 2, seed);
                    float slub = Noise(u, v, warpUp ? threads : 6, warpUp ? 6 : threads, seed + 3);
                    float wrinkle = linen ? Fbm(u, v, 3, seed + 13, 3) : 0f;
                    h = prof * (0.75f + 0.25f * twist) + (warpUp ? 0.15f : 0f) + wrinkle * 0.6f;
                    a = 0.8f + 0.12f * prof + 0.06f * threadVar + 0.04f * slub - (warpUp ? 0f : 0.03f);
                    s = 0.6f + 0.4f * prof * twist;
                    break;
                }
                case Kind.Plastic:
                {
                    // Moulded soft-touch plastic grain.
                    float grain = Fbm(u, v, 96, seed, 2);
                    float cells = Noise(u, v, 180, 180, seed + 4);
                    h = grain * 0.6f + cells * 0.4f;
                    a = 0.94f + 0.06f * grain;
                    s = 0.7f + 0.3f * cells;
                    break;
                }
                default: // Rubber
                {
                    float grain = Fbm(u, v, 64, seed, 3);
                    float lines = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 2f * 40f);
                    h = grain * 0.7f + lines * 0.3f;
                    a = 0.9f + 0.1f * grain;
                    s = 0.6f + 0.4f * grain;
                    break;
                }
            }
            a = Mathf.Clamp01(a);
            s = Mathf.Clamp01(s);
        }

        static Texture2D Gray(string name, float[] values, int n, bool linear)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, linear) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(values[i]) * 255f);
                px[i] = new Color32(b, b, b, 255);
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Tangent-space normal map from a tileable height field (Sobel, wraps at the edges).</summary>
        static Texture2D NormalFrom(string name, float[] h, int n, float strength)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[n * n];
            float H(int x, int y) => h[((y + n) % n) * n + ((x + n) % n)];
            float k = strength * n / 512f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (H(x + 1, y - 1) + 2f * H(x + 1, y) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2f * H(x - 1, y) + H(x - 1, y + 1));
                    float dy = (H(x - 1, y + 1) + 2f * H(x, y + 1) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2f * H(x, y - 1) + H(x + 1, y - 1));
                    var nrm = new Vector3(-dx * k * 0.25f, -dy * k * 0.25f, 1f).normalized;
                    px[y * n + x] = new Color32((byte)Mathf.RoundToInt((nrm.x * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((nrm.y * 0.5f + 0.5f) * 255f),
                                                (byte)Mathf.RoundToInt((nrm.z * 0.5f + 0.5f) * 255f), 255);
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>
        /// URP Lit metallic / smoothness map for a material: R = <paramref name="metallic"/>,
        /// A = <paramref name="smoothness"/> × the smoothness variation (the material's Smoothness slider scales it again).
        /// </summary>
        public static Texture2D MetallicSmoothness(string name, Texture2D smoothVariation, float metallic, float smoothness)
        {
            int n = smoothVariation.width;
            var src = smoothVariation.GetPixels32();
            var px = new Color32[src.Length];
            byte m = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallic) * 255f);
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(m, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(src[i].r / 255f * smoothness) * 255f));
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>
        /// Makes sure the city's textured materials have the shader keywords their maps need (the editor can drop
        /// them when it re-imports a material): normal map, metallic / smoothness map, and the glow of the dark shop
        /// glass and lamp glass. Only turns on what the material's own maps and colours already ask for.
        /// </summary>
        public static void EnsureKeywords(CityMaterialLibrary lib)
        {
            if (lib == null) return;
            Fix(lib.darkGlass, true);
            Fix(lib.paint, false);
            if (lib.fabrics != null) foreach (var f in lib.fabrics) Fix(f, false);
            var props = lib.props;
            if (props == null) return;
            foreach (var field in typeof(CityPropLibrary).GetFields())
            {
                if (field.FieldType == typeof(Material)) Fix(field.GetValue(props) as Material, false);
                else if (field.FieldType == typeof(GameObject) && field.GetValue(props) is GameObject prefab)
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                            if (m != null && m.name == "LampGlass") Fix(m, true);
            }
        }

        static void Fix(Material m, bool emissive)
        {
            if (m == null) return;
            if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null && !m.IsKeywordEnabled("_NORMALMAP")) m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) m.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (emissive && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.001f && !m.IsKeywordEnabled("_EMISSION"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }

        /// <summary>
        /// Puts the textures on a URP Lit material (keeps its colour, metallic and smoothness values).
        /// <paramref name="mask"/> may be null (then only albedo + normal are used).
        /// </summary>
        public static void Apply(Material m, Texture2D albedo, Texture2D normal, Texture2D mask, Vector2 tiling, float bumpScale = 1f)
        {
            if (m == null) return;
            if (albedo != null)
            {
                m.SetTexture("_BaseMap", albedo);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
            }
            m.SetTextureScale("_BaseMap", tiling);
            if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (mask != null)
            {
                // URP Lit: metallic = map R, smoothness = map A x the Smoothness slider.
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
        }
    }
}
