using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Generates every texture the city needs procedurally, so the asset has no external art dependencies.
    /// </summary>
    public static class CityTextures
    {
        public const int FacadeCells = 8;          // window cells per facade texture tile (both axes)
        public const int GlyphCells = 16;          // glyphs per row/column in the glyph atlas
        public const int AdCells = 4;              // ad panels per row/column in the billboard atlas

        // Real-world interior light colours: mostly incandescent/LED warm white and office cool white,
        // with the occasional TV-blue or coloured gaming/neon room.
        static readonly Color[] WindowPalette =
        {
            new Color(1.00f, 0.70f, 0.42f), new Color(1.00f, 0.80f, 0.58f), new Color(1.00f, 0.88f, 0.72f), // warm whites
            new Color(0.82f, 0.88f, 1.00f), new Color(0.92f, 0.95f, 1.00f),                                 // cool office
            new Color(0.45f, 0.62f, 1.00f),                                                                 // TV glow
            new Color(1.00f, 0.35f, 0.75f),                                                                 // neon room
            new Color(0.35f, 0.95f, 1.00f),                                                                 // cyan screens
        };
        static readonly float[] WindowWeights = { 0.24f, 0.22f, 0.14f, 0.18f, 0.12f, 0.05f, 0.025f, 0.025f };

        // ---------- helpers ----------

        static Texture2D NewTex(string name, int w, int h, bool linear = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
            {
                name = name, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            return t;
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

        /// <summary>Tileable value noise. period = cells across the texture.</summary>
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wrap(int i) => ((i % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int seed, int octaves = 4)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, period << i, seed + i * 31) * amp;
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        static Color PickWindowColor(System.Random r)
        {
            double x = r.NextDouble(), acc = 0;
            for (int i = 0; i < WindowWeights.Length; i++)
            {
                acc += WindowWeights[i];
                if (x <= acc) return WindowPalette[i];
            }
            return WindowPalette[0];
        }

        static void Fill(Color32[] px, int w, int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    px[y * w + x] = c;
        }

        // ---------- facades ----------

        /// <summary>
        /// Builds a facade albedo (alpha = smoothness) and emission texture pair.
        /// style 0 = punched grid windows, 1 = ribbon windows, 2 = vertical slits, 3 = glass curtain wall.
        /// </summary>
        public static void Facade(int style, Color wall, int seed, out Texture2D albedo, out Texture2D emission, int size = 512)
        {
            albedo = NewTex($"Facade{style}_Albedo", size, size);
            emission = NewTex($"Facade{style}_Emission", size, size);
            var a = new Color32[size * size];
            var e = new Color32[size * size];
            var r = new System.Random(seed);
            int cell = size / FacadeCells;
            var glass = new Color(0.035f, 0.045f, 0.065f);

            // Wall base with grime noise; spandrels a bit darker.
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Fbm((float)x / size, (float)y / size, 8, seed);
                    float streak = Noise((float)x / size, (float)y / size * 0.15f, 32, seed + 7);
                    var c = wall * (0.75f + 0.45f * n) * (0.85f + 0.15f * streak);
                    c.a = 0.25f + 0.2f * n;
                    a[y * size + x] = c;
                    e[y * size + x] = new Color32(0, 0, 0, 255);
                }

            float litChance = style == 3 ? 0.3f : 0.38f;
            for (int cy = 0; cy < FacadeCells; cy++)
            {
                // Some floors are fully lit (offices) or fully dark.
                float floorMood = (float)r.NextDouble();
                Color floorColor = PickWindowColor(r);
                int runLeft = 0; Color runColor = Color.black; float runBright = 0;

                for (int cx = 0; cx < FacadeCells; cx++)
                {
                    int x0 = cx * cell, y0 = cy * cell;
                    // Window rectangles within the cell, depending on style.
                    RectInt[] wins;
                    switch (style)
                    {
                        case 0: wins = new[] { new RectInt(x0 + cell / 7, y0 + cell / 6, cell - 2 * (cell / 7), cell - cell / 6 - cell / 5) }; break;
                        case 1: wins = new[] { new RectInt(x0, y0 + cell / 4, cell, cell / 2) }; break;
                        case 2:
                            int sw = cell / 5;
                            wins = new[] { new RectInt(x0 + cell / 8, y0 + cell / 10, sw, cell - cell / 5),
                                           new RectInt(x0 + cell - cell / 8 - sw, y0 + cell / 10, sw, cell - cell / 5) };
                            break;
                        default: wins = new[] { new RectInt(x0, y0 + cell / 10, cell, cell - cell / 10) }; break;
                    }

                    bool lit; Color lc; float bright;
                    if (floorMood < 0.12f) { lit = r.NextDouble() < 0.9; lc = floorColor; bright = 0.85f; }
                    else if (floorMood < 0.22f) { lit = r.NextDouble() < 0.05; lc = PickWindowColor(r); bright = 0.6f; }
                    else if (style == 1)
                    {
                        if (runLeft <= 0)
                        {
                            runLeft = 1 + r.Next(4);
                            runColor = PickWindowColor(r);
                            runBright = r.NextDouble() < litChance ? 0.5f + (float)r.NextDouble() * 0.5f : 0f;
                        }
                        runLeft--; lit = runBright > 0; lc = runColor; bright = runBright;
                    }
                    else { lit = r.NextDouble() < litChance; lc = PickWindowColor(r); bright = 0.45f + (float)r.NextDouble() * 0.55f; }

                    bool blinds = style != 3 && r.NextDouble() < 0.3;
                    bool gradient = style != 3 && r.NextDouble() < 0.4;
                    foreach (var w in wins)
                    {
                        for (int y = w.yMin; y < w.yMax; y++)
                            for (int x = w.xMin; x < w.xMax; x++)
                            {
                                bool mullion = style == 3 && (x % (cell / 4) == 0 || y % (cell / 2) == 0);
                                bool frame = x == w.xMin || x == w.xMax - 1 || y == w.yMin || y == w.yMax - 1 || mullion;
                                int i = y * size + x;
                                if (frame) { a[i] = new Color(0.08f, 0.08f, 0.1f, 0.5f); continue; }
                                float refl = 0.8f + 0.2f * Hash(x / 6, y / 40, seed);
                                var g = glass * refl; g.a = 0.92f;
                                a[i] = g;
                                if (lit)
                                {
                                    float k = bright;
                                    float fy = (float)(y - w.yMin) / Mathf.Max(1, w.height);
                                    if (gradient) k *= Mathf.Lerp(1.15f, 0.55f, fy);
                                    if (blinds && ((y - w.yMin) / 3) % 2 == 0) k *= 0.45f;
                                    if (style == 3)
                                    {
                                        // Curtain wall: each glass panel is independently lit or dark, no blinds/gradients.
                                        int px0 = x / (cell / 4), py0 = y / (cell / 2);
                                        k = Hash(px0, py0, seed + 3) < 0.45f ? 0.06f : bright * (0.75f + 0.25f * Hash(px0, py0, seed + 9));
                                    }
                                    e[i] = (lc * k);
                                }
                            }
                    }
                }
            }
            albedo.SetPixels32(a); albedo.Apply(true);
            emission.SetPixels32(e); emission.Apply(true);
        }

        /// <summary>Window rectangles of one facade cell (same layout as <see cref="Facade"/>).</summary>
        static RectInt[] WindowRects(int style, int x0, int y0, int cell)
        {
            switch (style)
            {
                case 0: return new[] { new RectInt(x0 + cell / 7, y0 + cell / 6, cell - 2 * (cell / 7), cell - cell / 6 - cell / 5) };
                case 1: return new[] { new RectInt(x0, y0 + cell / 4, cell, cell / 2) };
                case 2:
                    int sw = cell / 5;
                    return new[] { new RectInt(x0 + cell / 8, y0 + cell / 10, sw, cell - cell / 5),
                                   new RectInt(x0 + cell - cell / 8 - sw, y0 + cell / 10, sw, cell - cell / 5) };
                default: return new[] { new RectInt(x0, y0 + cell / 10, cell, cell - cell / 10) };
            }
        }

        /// <summary>
        /// Relief for a facade style: a normal map with recessed windows, frames and floor ledges, and a detail mask
        /// (alpha = 1 on walls, 0 on glass) so concrete detail textures only show on the wall.
        /// </summary>
        public static void FacadeRelief(int style, int size, out Texture2D normal, out Texture2D mask)
        {
            int cell = size / FacadeCells;
            int frame = Mathf.Max(2, size / 256);
            var h = new float[size * size];
            for (int i = 0; i < h.Length; i++) h[i] = 1f;
            for (int y = 0; y < size; y++)
                if (style != 3 && y % cell < frame * 2) for (int x = 0; x < size; x++) h[y * size + x] = 1.06f;   // floor ledge
            for (int cy = 0; cy < FacadeCells; cy++)
                for (int cx = 0; cx < FacadeCells; cx++)
                    foreach (var w in WindowRects(style, cx * cell, cy * cell, cell))
                        for (int y = w.yMin; y < w.yMax; y++)
                            for (int x = w.xMin; x < w.xMax; x++)
                            {
                                bool edge = x - w.xMin < frame || w.xMax - 1 - x < frame || y - w.yMin < frame || w.yMax - 1 - y < frame;
                                bool mullion = style == 3 && (x % (cell / 4) < frame || y % (cell / 2) < frame);
                                h[y * size + x] = edge ? 0.86f : mullion ? 0.8f : 0.62f;
                            }
            normal = NewTex($"Facade{style}_Normal", size, size, true);
            mask = NewTex($"Facade{style}_DetailMask", size, size, true);
            var np = new Color32[size * size];
            var mp = new Color32[size * size];
            const float strength = 9f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int xl = (x + size - 1) % size, xr = (x + 1) % size, yd = (y + size - 1) % size, yu = (y + 1) % size;
                    float dx = (h[y * size + xr] - h[y * size + xl]) * strength;
                    float dy = (h[yu * size + x] - h[yd * size + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    np[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    byte a = (byte)(h[y * size + x] >= 0.99f ? 255 : 0);
                    mp[y * size + x] = new Color32(255, 255, 255, a);
                }
            normal.SetPixels32(np); normal.Apply(true);
            mask.SetPixels32(mp); mask.Apply(true);
        }

        // ---------- ground ----------

        static Color32 Asphalt(float u, float v, int seed, int period)
        {
            float n = Fbm(u, v, period, seed);
            float fine = Hash((int)(u * 1024), (int)(v * 1024), seed);
            float puddle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 0.68f, Fbm(u, v, 3, seed + 99, 3)));
            float g = 0.055f + 0.035f * n + 0.02f * fine;
            g *= Mathf.Lerp(1f, 0.6f, puddle);
            var c = new Color(g, g, g * 1.1f, Mathf.Lerp(0.55f, 0.97f, puddle));
            return c;
        }

        /// <summary>Road: u spans the road width, v runs along it. One tile = 2 road widths long.</summary>
        public static Texture2D Road(int seed)
        {
            int w = 256, h = 512;
            var t = NewTex("Road", w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w, v = (float)y / h;
                    Color c = Asphalt(u, v, seed, 4);
                    float paint = 0f; Color pc = new Color(0.8f, 0.8f, 0.8f);
                    // Solid edge lines
                    if (Mathf.Abs(u - 0.04f) < 0.008f || Mathf.Abs(u - 0.96f) < 0.008f) paint = 1;
                    // Double centre line (amber)
                    if (Mathf.Abs(u - 0.488f) < 0.006f || Mathf.Abs(u - 0.512f) < 0.006f) { paint = 1; pc = new Color(0.95f, 0.65f, 0.1f); }
                    // Dashed lane dividers
                    if ((Mathf.Abs(u - 0.27f) < 0.006f || Mathf.Abs(u - 0.73f) < 0.006f) && (v * 4f) % 1f < 0.5f) paint = 1;
                    if (paint > 0)
                    {
                        float wear = Noise(u * 4, v * 8, 16, seed + 5);
                        c = Color.Lerp(c, pc * 0.7f, 0.85f * Mathf.SmoothStep(0.15f, 0.5f, wear));
                        c.a = 0.6f;
                    }
                    px[y * w + x] = c;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        public static Texture2D AsphaltPlain(int seed)
        {
            int s = 256;
            var t = NewTex("Asphalt", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    px[y * s + x] = Asphalt((float)x / s, (float)y / s, seed, 4);
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        public static Texture2D Sidewalk(int seed)
        {
            int s = 256;
            var t = NewTex("Sidewalk", s, s);
            var px = new Color32[s * s];
            int tile = s / 4;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float n = Fbm((float)x / s, (float)y / s, 8, seed);
                    float tileTint = 0.9f + 0.2f * Hash(x / tile, y / tile, seed);
                    float g = (0.11f + 0.06f * n) * tileTint;
                    bool groove = x % tile < 2 || y % tile < 2;
                    if (groove) g *= 0.45f;
                    float wet = Mathf.InverseLerp(0.45f, 0.7f, Fbm((float)x / s, (float)y / s, 2, seed + 4, 3));
                    px[y * s + x] = new Color(g * 0.95f, g, g * 1.1f, groove ? 0.85f : Mathf.Lerp(0.4f, 0.9f, wet));
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Rooftop: gravel/tar with seams.</summary>
        public static Texture2D Roof(int seed)
        {
            int s = 256;
            var t = NewTex("Roof", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float n = Fbm((float)x / s, (float)y / s, 8, seed);
                    float g = 0.07f + 0.06f * n + 0.03f * Hash(x, y, seed);
                    if (x % 64 < 2) g *= 0.6f;
                    px[y * s + x] = new Color(g, g * 0.98f, g * 1.05f, 0.3f);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Brushed / panelled dark metal, used for trims, props and vehicles.</summary>
        public static Texture2D Panels(int seed)
        {
            int s = 256;
            var t = NewTex("Panels", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float n = Fbm((float)x / s, (float)y / s * 0.2f, 16, seed, 3);
                    float g = 0.6f + 0.4f * n;
                    bool seam = x % 128 < 2 || y % 64 < 2;
                    if (seam) g *= 0.5f;
                    byte v = (byte)(Mathf.Clamp01(g) * 255);
                    px[y * s + x] = new Color32(v, v, v, (byte)(seam ? 80 : 170));
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        // ---------- interiors ----------

        /// <summary>Polished dark floor tiles (alpha = smoothness). One texture tile = 4 m.</summary>
        public static Texture2D InteriorFloor(int seed)
        {
            int s = 256, tile = s / 4;
            var t = NewTex("InteriorFloor", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int tx = x / tile, ty = y / tile;
                    float n = Fbm((float)x / s, (float)y / s, 8, seed);
                    float g = ((tx + ty) % 2 == 0 ? 0.09f : 0.14f) * (0.85f + 0.3f * n) * (0.9f + 0.2f * Hash(tx, ty, seed));
                    bool grout = x % tile < 2 || y % tile < 2;
                    if (grout) g = 0.03f;
                    float wear = Fbm((float)x / s, (float)y / s, 3, seed + 5, 3);
                    px[y * s + x] = new Color(g, g * 0.97f, g * 1.05f, grout ? 0.25f : Mathf.Lerp(0.85f, 0.45f, wear));
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Grimy painted concrete with a darker lower band. V spans floor to ceiling.</summary>
        public static Texture2D InteriorWall(int seed)
        {
            int s = 256;
            var t = NewTex("InteriorWall", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s, v = (float)y / s;
                    float n = Fbm(u, v, 8, seed);
                    float drip = Noise(u, v * 0.1f, 32, seed + 3);
                    Color c = new Color(0.25f, 0.24f, 0.29f) * (0.8f + 0.35f * n) * (0.9f + 0.1f * drip);
                    if (v < 0.22f) c = new Color(0.1f, 0.1f, 0.13f) * (0.85f + 0.3f * n);       // lower band
                    if (Mathf.Abs(v - 0.22f) < 0.008f) c = new Color(0.05f, 0.05f, 0.06f);      // trim line
                    c *= Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(v * 4f));                          // grime near the floor
                    c.a = v < 0.22f ? 0.55f : 0.3f;
                    px[y * s + x] = c;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Suspended ceiling panels.</summary>
        public static Texture2D InteriorCeiling(int seed)
        {
            int s = 256, tile = s / 4;
            var t = NewTex("InteriorCeiling", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float n = Fbm((float)x / s, (float)y / s, 8, seed);
                    float g = (0.16f + 0.05f * n) * (0.9f + 0.2f * Hash(x / tile, y / tile, seed));
                    if (x % tile < 3 || y % tile < 3) g = 0.06f;
                    px[y * s + x] = new Color(g, g, g * 1.05f, 0.2f);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        // ---------- signage ----------

        static void Stroke(Color32[] px, int w, int x0, int y0, int x1, int y1, int thick)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0 : (float)i / steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                for (int dy = -thick / 2; dy <= thick / 2; dy++)
                    for (int dx = -thick / 2; dx <= thick / 2; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (x >= 0 && y >= 0 && x < w && y < w) px[y * w + x] = new Color32(255, 255, 255, 255);
                    }
            }
        }

        /// <summary>
        /// Atlas of invented glyphs (white strokes on black). Any row reads as a horizontal sign,
        /// any column as a vertical blade sign.
        /// </summary>
        public static Texture2D Glyphs(int seed, int size = 512)
        {
            var t = NewTex("NeonGlyphs", size, size);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 255);
            var r = new System.Random(seed);
            int cell = size / GlyphCells;
            int pad = cell / 6;
            int grid = 4; // nodes per glyph side - 1
            for (int gy = 0; gy < GlyphCells; gy++)
                for (int gx = 0; gx < GlyphCells; gx++)
                {
                    int ox = gx * cell + pad, oy = gy * cell + pad;
                    int span = cell - 2 * pad;
                    int NodeX(int n) => ox + n * span / grid;
                    int NodeY(int n) => oy + n * span / grid;
                    int strokes = 2 + r.Next(3);
                    for (int s = 0; s < strokes; s++)
                    {
                        int ax = r.Next(grid + 1), ay = r.Next(grid + 1);
                        int kind = r.Next(5);
                        int bx = ax, by = ay;
                        if (kind <= 1) bx = r.Next(grid + 1);            // horizontal
                        else if (kind <= 3) by = r.Next(grid + 1);       // vertical
                        else { bx = Mathf.Clamp(ax + (r.Next(2) * 2 - 1) * 2, 0, grid); by = Mathf.Clamp(ay + 2, 0, grid); }
                        Stroke(px, size, NodeX(ax), NodeY(ay), NodeX(bx), NodeY(by), 3);
                    }
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Atlas of abstract animated-looking ad panels for billboards.</summary>
        public static Texture2D Ads(int seed, Texture2D glyphs, int size = 1024)
        {
            var t = NewTex("BillboardAds", size, size, false, TextureWrapMode.Clamp);
            var px = new Color32[size * size];
            var r = new System.Random(seed);
            int cell = size / AdCells;
            Color[] neon = NeonColors;
            var gpx = glyphs.GetPixels32();
            int gs = glyphs.width, gcell = gs / GlyphCells;
            for (int ay = 0; ay < AdCells; ay++)
                for (int ax = 0; ax < AdCells; ax++)
                {
                    Color c1 = neon[r.Next(neon.Length)], c2 = neon[r.Next(neon.Length)];
                    int layout = r.Next(4);
                    float cxr = 0.3f + (float)r.NextDouble() * 0.4f, cyr = 0.35f + (float)r.NextDouble() * 0.3f;
                    int glyphRow = r.Next(GlyphCells), glyphStart = r.Next(GlyphCells - 6);
                    for (int y = 0; y < cell; y++)
                        for (int x = 0; x < cell; x++)
                        {
                            float u = (float)x / cell, v = (float)y / cell;
                            Color c = Color.Lerp(c1, c2, v) * 0.18f;
                            switch (layout)
                            {
                                case 0: // ring logo
                                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(cxr, cyr));
                                    if (Mathf.Abs(d - 0.22f) < 0.035f) c = c1;
                                    else if (d < 0.12f) c = c2 * 0.9f;
                                    break;
                                case 1: // diagonal stripes
                                    if (((u + v) * 6f) % 1f < 0.45f) c = Color.Lerp(c1, c2, u) * 0.75f;
                                    break;
                                case 2: // figure silhouette (abstract head + shoulders)
                                    float hd = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.62f));
                                    bool body = v < 0.42f && Mathf.Abs(u - 0.5f) < 0.32f - (0.42f - v) * -0.2f;
                                    if (hd < 0.17f || body) c = Color.Lerp(c2, c1, v) * 0.85f;
                                    if (hd < 0.17f && Mathf.Abs(v - 0.64f) < 0.015f) c = Color.white;
                                    break;
                                default: // equaliser bars
                                    int bar = (int)(u * 12);
                                    float bh = 0.2f + 0.7f * Hash(bar, ax + ay * 7, seed);
                                    if (v < bh && (u * 12f) % 1f < 0.7f) c = Color.Lerp(c1, c2, v / bh);
                                    break;
                            }
                            // Glyph text band along the bottom.
                            if (v < 0.2f && v > 0.04f && u > 0.05f && u < 0.95f)
                            {
                                float gu = (u - 0.05f) / 0.9f * 6f, gv = (v - 0.04f) / 0.16f;
                                int gx = (glyphStart + (int)gu) * gcell + (int)((gu % 1f) * gcell);
                                int gyy = glyphRow * gcell + (int)(gv * gcell);
                                if (gpx[Mathf.Clamp(gyy, 0, gs - 1) * gs + Mathf.Clamp(gx, 0, gs - 1)].r > 128) c = Color.white * 0.95f;
                            }
                            // Scanlines + border
                            if (y % 4 == 0) c *= 0.75f;
                            if (x < 4 || y < 4 || x >= cell - 4 || y >= cell - 4) c = c1;
                            c.a = 1;
                            px[(ay * cell + y) * size + ax * cell + x] = c;
                        }
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        public static readonly Color[] NeonColors =
        {
            new Color(1.00f, 0.10f, 0.55f), // hot pink
            new Color(0.05f, 0.90f, 1.00f), // cyan
            new Color(0.65f, 0.20f, 1.00f), // violet
            new Color(1.00f, 0.85f, 0.10f), // yellow
            new Color(0.20f, 1.00f, 0.40f), // acid green
            new Color(1.00f, 0.35f, 0.05f), // orange
            new Color(1.00f, 0.08f, 0.15f), // red
            new Color(0.15f, 0.35f, 1.00f), // electric blue
        };

        /// <summary>Horizontal scanline hologram texture with soft edges.</summary>
        public static Texture2D Hologram()
        {
            int s = 128;
            var t = NewTex("Hologram", s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float scan = (y % 8) < 3 ? 1f : 0.35f;
                    float grid = (x % 32 == 0) ? 1.4f : 1f;
                    float v = Mathf.Clamp01(scan * grid * 0.8f);
                    byte b = (byte)(v * 255);
                    px[y * s + x] = new Color32(b, b, b, b);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Gradient for light beams: bright at the source (v=0) fading to nothing.</summary>
        public static Texture2D BeamGradient()
        {
            int w = 4, h = 256;
            var t = NewTex("BeamGradient", w, h, false, TextureWrapMode.Clamp);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float a = Mathf.Pow(1 - v, 2.2f);
                byte b = (byte)(a * 255);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(b, b, b, b);
            }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        public static Texture2D RainStreak()
        {
            int w = 8, h = 64;
            var t = NewTex("RainStreak", w, h, false, TextureWrapMode.Clamp);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - (w - 1) * 0.5f) / (w * 0.5f);
                    float vy = (float)y / (h - 1);
                    float a = Mathf.Clamp01(1 - dx * 1.3f) * Mathf.Sin(vy * Mathf.PI);
                    byte b = (byte)(a * 255);
                    px[y * w + x] = new Color32(255, 255, 255, b);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>
        /// HDR reflection cubemap for wet streets and glass: the night sky gradient plus scattered neon glows
        /// around the horizon (a cheap stand-in for the city's lights).
        /// </summary>
        public static Cubemap ReflectionCubemap(Color horizon, Color zenith, Color glow, int seed, int size = 64, bool realistic = false)
        {
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "CityReflection", filterMode = FilterMode.Trilinear };
            var r = new System.Random(seed);
            // Neon "light sources" near the horizon
            int spots = 40;
            var dirs = new Vector3[spots];
            var cols = new Color[spots];
            var sizes = new float[spots];
            for (int i = 0; i < spots; i++)
            {
                float az = (float)r.NextDouble() * Mathf.PI * 2f;
                float el = Mathf.Lerp(-0.05f, 0.35f, (float)r.NextDouble());
                dirs[i] = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                var spot = realistic
                    ? (r.NextDouble() < 0.55 ? new Color(1f, 0.55f, 0.25f) : r.NextDouble() < 0.7 ? new Color(0.9f, 0.92f, 1f) : NeonColors[r.Next(NeonColors.Length)])
                    : NeonColors[r.Next(NeonColors.Length)];
                cols[i] = spot.linear * Mathf.Lerp(0.4f, realistic ? 1.2f : 2.2f, (float)r.NextDouble());
                sizes[i] = Mathf.Lerp(0.02f, 0.12f, (float)r.NextDouble());
            }
            Color hzLin = horizon.linear, znLin = zenith.linear, glowLin = glow.linear;
            var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        Vector3 d;
                        switch (face)
                        {
                            case CubemapFace.PositiveX: d = new Vector3(1, -v, -u); break;
                            case CubemapFace.NegativeX: d = new Vector3(-1, -v, u); break;
                            case CubemapFace.PositiveY: d = new Vector3(u, 1, v); break;
                            case CubemapFace.NegativeY: d = new Vector3(u, -1, -v); break;
                            case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1); break;
                            default: d = new Vector3(-u, -v, -1); break;
                        }
                        d.Normalize();
                        float up = Mathf.Clamp01(d.y);
                        Color c = Color.Lerp(hzLin, znLin, Mathf.Pow(up, 0.45f));
                        c += glowLin * (up * 10f) * Mathf.Exp(-up * 10f) * 1.5f;
                        if (d.y < 0f) c = hzLin * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(-d.y * 3f));
                        for (int i = 0; i < spots; i++)
                        {
                            float dot = Vector3.Dot(d, dirs[i]);
                            float ang = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));
                            c += cols[i] * Mathf.Exp(-(ang * ang) / (sizes[i] * sizes[i]));
                        }
                        c.a = 1f;
                        px[y * size + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            return cube;
        }

        /// <summary>Lat-long sky: haze colour at and below the horizon, darkening to the zenith.</summary>
        public static Texture2D Sky(Color horizon, Color zenith, Color glow)
        {
            int w = 8, h = 256;
            var t = NewTex("SkyGradient", w, h, false, TextureWrapMode.Clamp);
            t.wrapModeU = TextureWrapMode.Repeat;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);          // 0 = straight down, 0.5 = horizon, 1 = zenith
                float up = Mathf.Clamp01((v - 0.5f) * 2f);
                Color c = Color.Lerp(horizon, zenith, Mathf.Pow(up, 0.45f));
                c += glow * (up * 10f) * Mathf.Exp(-up * 10f) * 1.5f;  // light-pollution glow just above the horizon (0 at the horizon so it meets the fog)
                if (v < 0.5f) c = horizon;
                c.a = 1;
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }
    }
}
