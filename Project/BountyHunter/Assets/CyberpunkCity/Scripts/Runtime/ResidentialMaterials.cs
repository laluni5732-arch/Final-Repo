using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Procedural surfaces for houses and yards, made in code once and shared: lap siding, asphalt roof shingles,
    /// cedar fence boards and brick. Each is a near-white detail texture plus a normal map, tinted by the
    /// material colour, so one texture serves every paint colour. Sizes are real-world: pass the kind's
    /// <see cref="Tile"/> as the mesh builder's UV scale.
    /// </summary>
    public static class ResidentialMaterials
    {
        public enum Kind { Siding, Shingles, FenceBoards, Brick }

        const int Size = 256;
        static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();
        static readonly Texture2D[] Albedo = new Texture2D[4], Normal = new Texture2D[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            for (int i = 0; i < Albedo.Length; i++) Albedo[i] = Normal[i] = null;
        }

        /// <summary>Metres covered by one texture tile.</summary>
        public static float Tile(Kind k) => k switch
        {
            Kind.Siding => 3.2f,       // 16 boards, 0.2 m exposure
            Kind.Shingles => 2.4f,     // 16 courses of 0.15 m, tabs 0.4 m
            Kind.FenceBoards => 2.4f,  // 16 boards of 0.15 m
            _ => 1.2f,                 // brick: 5 bricks across, 16 courses
        };

        public static Material Get(Kind kind, Color tint, float smoothness = 0.25f)
        {
            int Q(float v) => Mathf.Clamp(Mathf.RoundToInt(v * 63f), 0, 255);
            long key = ((long)kind << 40) | ((long)Q(tint.r) << 32) | ((long)Q(tint.g) << 24) | ((long)Q(tint.b) << 16) | (long)Q(smoothness);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            Ensure(kind);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = $"Residential {kind} {ColorUtility.ToHtmlStringRGB(tint)}", hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", Albedo[(int)kind]);
            m.SetTexture("_BumpMap", Normal[(int)kind]);
            m.SetFloat("_BumpScale", kind == Kind.Shingles ? 1.4f : 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", smoothness);
            Cache[key] = m;
            return m;
        }

        // ================================================================== textures

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>Smooth tileable value noise with <paramref name="pu"/> × <paramref name="pv"/> cells.</summary>
        static float Noise(float u, float v, int pu, int pv, int s)
        {
            float x = u * pu, y = v * pv;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wu(int i) => ((i % pu) + pu) % pu;
            int Wv(int i) => ((i % pv) + pv) % pv;
            float a = Hash(Wu(x0), Wv(y0), s), b = Hash(Wu(x0 + 1), Wv(y0), s);
            float c = Hash(Wu(x0), Wv(y0 + 1), s), d = Hash(Wu(x0 + 1), Wv(y0 + 1), s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static void Sample(Kind kind, float u, float v, out float height, out float tone)
        {
            switch (kind)
            {
                case Kind.Siding:
                {
                    // Horizontal lap boards: each board thickens towards its lower edge, with a shadow line under it.
                    float rows = 16f, f = v * rows - Mathf.Floor(v * rows);
                    int row = Mathf.FloorToInt(v * rows);
                    height = 0.25f + 0.75f * (1f - f);
                    float grain = Noise(u, v, 6, 64, 11) * 0.5f + Noise(u, v, 24, 128, 12) * 0.5f;
                    tone = 0.9f + 0.06f * grain + 0.03f * (Hash(row, 0, 3) - 0.5f);
                    if (f < 0.06f) tone *= 0.72f;                   // the shadow line under the lap
                    break;
                }
                case Kind.Shingles:
                {
                    // Three-tab asphalt shingles: courses offset by half a tab, slits between tabs, granular tone.
                    float rows = 16f, tabs = 6f;
                    int row = Mathf.FloorToInt(v * rows);
                    float f = v * rows - row;
                    float uu = u * tabs + (row % 2) * 0.5f;
                    int tab = Mathf.FloorToInt(uu);
                    float g = uu - tab;
                    height = 0.3f + 0.7f * (1f - f);
                    float slit = Mathf.Min(g, 1f - g);
                    if (slit < 0.025f && f < 0.75f) height *= 0.2f;
                    float grit = Hash(Mathf.FloorToInt(u * Size * 1f), Mathf.FloorToInt(v * Size * 1f), 7);
                    tone = 0.62f + 0.22f * Hash(tab, row, 9) + 0.16f * grit;
                    if (f < 0.08f) tone *= 0.55f;
                    if (slit < 0.025f && f < 0.75f) tone *= 0.35f;
                    break;
                }
                case Kind.FenceBoards:
                {
                    // Vertical cedar boards with narrow gaps, grain running up the board.
                    float boards = 16f;
                    int board = Mathf.FloorToInt(u * boards);
                    float f = u * boards - board;
                    float edge = Mathf.Min(f, 1f - f);
                    height = edge < 0.05f ? 0.05f : 0.75f + 0.25f * Mathf.SmoothStep(0.05f, 0.2f, edge);
                    float grain = Noise(u + Hash(board, 0, 4) * 0.3f, v, 64, 8, 21) * 0.6f + Noise(u, v, 128, 24, 22) * 0.4f;
                    tone = 0.75f + 0.18f * grain + 0.1f * (Hash(board, 1, 5) - 0.5f);
                    if (edge < 0.05f) tone *= 0.3f;
                    break;
                }
                default:
                {
                    // Running-bond brick with light mortar.
                    float rows = 16f, across = 5f;
                    int row = Mathf.FloorToInt(v * rows);
                    float fy = v * rows - row;
                    float uu = u * across + (row % 2) * 0.5f;
                    int brick = Mathf.FloorToInt(uu);
                    float fx = uu - brick;
                    bool mortar = fy < 0.14f || fx < 0.045f;
                    float n = Noise(u, v, 32, 32, 31);
                    height = mortar ? 0.1f : 0.85f + 0.15f * n;
                    tone = mortar ? 1.25f : 0.7f + 0.25f * Hash(brick, row, 13) + 0.12f * n;
                    break;
                }
            }
        }

        static void Ensure(Kind kind)
        {
            int k = (int)kind;
            if (Albedo[k] != null && Normal[k] != null) return;
            int n = Size;
            var h = new float[n * n];
            var a = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Sample(kind, (x + 0.5f) / n, (y + 0.5f) / n, out h[y * n + x], out float t);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(1f, t) * 255f), 0, 255);
                    a[y * n + x] = new Color32(g, g, g, 255);
                }
            var albedo = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Residential " + kind, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            albedo.SetPixels32(a);
            albedo.Apply(true, true);
            float strength = kind == Kind.Siding ? 5f : kind == Kind.Shingles ? 4f : 3f;
            var nm = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y * n + (x + 1) % n] - h[y * n + (x - 1 + n) % n];
                    float dy = h[((y + 1) % n) * n + x] - h[((y - 1 + n) % n) * n + x];
                    var v = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    nm[y * n + x] = new Color32((byte)((v.x * 0.5f + 0.5f) * 255f), (byte)((v.y * 0.5f + 0.5f) * 255f), (byte)((v.z * 0.5f + 0.5f) * 255f), 255);
                }
            var normal = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Residential " + kind + " Normal", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            normal.SetPixels32(nm);
            normal.Apply(true, true);
            Albedo[k] = albedo;
            Normal[k] = normal;
        }
    }
}
