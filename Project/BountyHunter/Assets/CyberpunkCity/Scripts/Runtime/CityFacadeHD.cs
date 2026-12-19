using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// The HD facade look: how each of the 8 facade materials (4 window styles x 2 variants) is built for the
    /// <c>CyberpunkCity/Facade</c> shader, and the weathering texture baked for each window style.
    /// The window openings match the old facade textures (and the sills, fins, balconies and AC units the generator
    /// lines up with them), so the city layout does not change.
    /// </summary>
    public static class CityFacadeHD
    {
        public const float CellMeters = 3.5f;

        public struct Spec
        {
            public Vector4 rect;       // window opening in a cell (x0, y0, x1, y1), 0..1
            public Vector4 shape;      // x: 2 = mirrored pair, y: recess depth (m), z: mullions across, w: transom height (0..1, 0 = none)
            public Vector4 trim;       // stone sill depth / lintel height / overhang (cells), w: 1 = on
            public Vector4 mood;       // lit share, share of whole lit office floors, -, curtains/blinds share
        }

        /// <summary>0 punched windows, 1 ribbon windows, 2 slit windows (mirrored pairs), 3 glass curtain wall.</summary>
        public static Spec ForStyle(int style)
        {
            switch (style)
            {
                case 0: return new Spec
                {
                    rect = new Vector4(1f / 7f, 1f / 6f, 6f / 7f, 0.8f), shape = new Vector4(1, 0.2f, 1, 0.72f),
                    trim = new Vector4(0.13f / CellMeters, 0.22f / CellMeters, 0.08f / CellMeters, 1), mood = new Vector4(0.34f, 0.03f, 0, 0.65f),
                };
                case 1: return new Spec
                {
                    rect = new Vector4(0f, 0.25f, 1f, 0.75f), shape = new Vector4(1, 0.12f, 1, 0f),
                    trim = Vector4.zero, mood = new Vector4(0.3f, 0.12f, 0, 0.5f),
                };
                case 2: return new Spec
                {
                    rect = new Vector4(0.125f, 0.1f, 0.325f, 0.9f), shape = new Vector4(2, 0.26f, 0, 0.78f),
                    trim = new Vector4(0.1f / CellMeters, 0f, 0.05f / CellMeters, 1), mood = new Vector4(0.32f, 0.05f, 0, 0.55f),
                };
                default: return new Spec
                {
                    rect = new Vector4(0f, 0.1f, 1f, 1f), shape = new Vector4(1, 0.05f, 3, 0f),
                    trim = Vector4.zero, mood = new Vector4(0.25f, 0.22f, 0, 0.35f),
                };
            }
        }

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

        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int W(int i) => ((i % period) + period) % period;
            float a = Hash(W(x0), W(y0), seed), b = Hash(W(x0 + 1), W(y0), seed);
            float c = Hash(W(x0), W(y0 + 1), seed), d = Hash(W(x0 + 1), W(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int seed, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, period << i, seed + i * 31) * amp;
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>
        /// Weathering for one window style over one facade tile (8 x 8 cells, tileable): patchy grime and the dark
        /// streaks rain washes down from window sills. White = clean (it multiplies the cladding).
        /// </summary>
        public static Texture2D Weathering(int style, int seed, int size = 1024)
        {
            var spec = ForStyle(style);
            int cells = CityTextures.FacadeCells;
            float cell = (float)size / cells;
            var dark = new float[size * size];
            bool glassWall = style == 3;
            float streakScale = glassWall ? 0.35f : style == 1 ? 0.7f : 1f;

            void Streak(float x, float yTop, float len, float width, float strength, int s)
            {
                int x0 = Mathf.FloorToInt(x - width * 3f), x1 = Mathf.CeilToInt(x + width * 3f);
                int y1 = Mathf.FloorToInt(yTop), y0 = Mathf.FloorToInt(yTop - len);
                for (int y = y0; y <= y1; y++)
                {
                    float along = (yTop - y) / len;                   // 0 at the sill, 1 at the end
                    float fall = Mathf.Pow(1f - along, 1.4f);
                    float wob = (Noise(y / (float)size, s * 0.013f, 64, seed + 5) - 0.5f) * width * 1.5f;
                    float wv = width * (1f + along * 0.8f);
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        float d = (xx - x - wob) / wv;
                        float k = strength * Mathf.Exp(-d * d) * fall;
                        if (k < 0.002f) continue;
                        int px = ((xx % size) + size) % size, py = ((y % size) + size) % size;
                        dark[py * size + px] += k * (0.75f + 0.5f * Noise(xx / (float)size, y / (float)size, 128, seed + 9));
                    }
                }
            }

            for (int cy = 0; cy < cells; cy++)
                for (int cx = 0; cx < cells; cx++)
                {
                    int s = cy * cells + cx;
                    float sillY = (cy + spec.rect.y) * cell;
                    int pairs = spec.shape.x > 1.5f ? 2 : 1;
                    for (int w = 0; w < pairs; w++)
                    {
                        float a = spec.rect.x, b = spec.rect.z;
                        if (w == 1) { a = 1f - spec.rect.z; b = 1f - spec.rect.x; }
                        float xa = (cx + a) * cell, xb = (cx + b) * cell;
                        if (b - a > 0.9f)
                        {
                            // Long ribbon / curtain wall: a few streaks anywhere along it.
                            for (int k = 0; k < 3; k++)
                            {
                                if (Hash(s, k, seed + 21) > 0.6f) continue;
                                Streak(Mathf.Lerp(xa, xb, Hash(s, k, seed + 22)), sillY, cell * (0.3f + 0.6f * Hash(s, k, seed + 23)),
                                    cell * 0.03f, 0.22f * streakScale, s * 7 + k);
                            }
                        }
                        else
                        {
                            // Punched / slit windows: streaks from both ends of the sill, sometimes the middle.
                            float len = cell * (0.35f + 0.75f * Hash(s, w, seed + 1));
                            float str = (0.12f + 0.2f * Hash(s, w, seed + 2)) * streakScale;
                            Streak(xa + cell * 0.02f, sillY, len, cell * 0.022f, str, s * 3 + w);
                            Streak(xb - cell * 0.02f, sillY, len * (0.7f + 0.5f * Hash(s, w, seed + 3)), cell * 0.022f, str, s * 3 + w + 1);
                            if (Hash(s, w, seed + 4) < 0.4f)
                                Streak((xa + xb) * 0.5f, sillY, len * 0.6f, (xb - xa) * 0.18f, str * 0.45f, s * 3 + w + 2);
                        }
                    }
                }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = $"FacadeWeathering{style}", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            var px32 = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float patch = Fbm(u, v, 4, seed + 11, 4);              // big patches of grime
                    float fine = Fbm(u, v, 32, seed + 13, 3);
                    float g = 0.8f + 0.2f * patch + 0.06f * (fine - 0.5f);
                    g *= 1f - Mathf.Min(0.42f, dark[y * size + x]);
                    float warm = (Fbm(u, v, 8, seed + 17, 2) - 0.5f) * 0.05f;   // a slight hue drift
                    var c = new Color(Mathf.Clamp01(g * (1f + warm)), Mathf.Clamp01(g), Mathf.Clamp01(g * (1f - warm * 0.8f)), 1f);
                    px32[y * size + x] = c;
                }
            tex.SetPixels32(px32);
            tex.Apply(true);
            return tex;
        }
    }
}
