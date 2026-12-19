using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Paints the foliage textures for the HD city's procedural trees: an atlas of four leaf clusters (alpha-cut cards),
    /// a dense tileable hedge texture, and tileable bark (albedo + normal). All sRGB unless named _Normal.
    /// </summary>
    static class CityFoliageBaker
    {
        static readonly Color[] LeafGreens =
        {
            new Color(0.2f, 0.33f, 0.11f), new Color(0.25f, 0.38f, 0.12f), new Color(0.16f, 0.28f, 0.1f),
            new Color(0.3f, 0.36f, 0.12f), new Color(0.22f, 0.3f, 0.13f),
        };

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

        static float Noise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wx(int i) => ((i % px) + px) % px;
            int Wy(int i) => ((i % py) + py) % py;
            float a = Hash(Wx(x0), Wy(y0), seed), b = Hash(Wx(x0 + 1), Wy(y0), seed);
            float c = Hash(Wx(x0), Wy(y0 + 1), seed), d = Hash(Wx(x0 + 1), Wy(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Draws one leaf (almond shape with a midrib) into the buffers. Coordinates wrap when <paramref name="wrap"/>.</summary>
        static void Leaf(Color[] col, float[] alpha, int size, float cx, float cy, float angle, float len, float wid, Color c, bool wrap,
                         int clipX0 = 0, int clipY0 = 0, int clipX1 = int.MaxValue, int clipY1 = int.MaxValue)
        {
            float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
            float ext = len * 0.5f + 2f;
            int x0 = Mathf.FloorToInt(cx - ext), x1 = Mathf.CeilToInt(cx + ext);
            int y0 = Mathf.FloorToInt(cy - ext), y1 = Mathf.CeilToInt(cy + ext);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int px = x, py = y;
                    if (wrap) { px = ((x % size) + size) % size; py = ((y % size) + size) % size; }
                    else if (x < clipX0 || y < clipY0 || x >= Mathf.Min(size, clipX1) || y >= Mathf.Min(size, clipY1)) continue;
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float u = (dx * ca + dy * sa) / (len * 0.5f);         // -1 stem .. 1 tip
                    float v = (-dx * sa + dy * ca);
                    if (u < -1f || u > 1f) continue;
                    float half = wid * 0.5f * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 0.75f) * (1f - 0.18f * u);
                    float edge = half - Mathf.Abs(v);
                    float a = Mathf.Clamp01(edge * 1.2f + 0.5f);
                    if (a <= 0f) continue;
                    // Shading: one half catches more light, the midrib is pale, the edges a touch darker.
                    float shade = (v > 0 ? 1.0f : 0.84f) * (0.88f + 0.12f * Mathf.Clamp01(edge / Mathf.Max(half, 0.5f)));
                    var lc = c * shade;
                    if (Mathf.Abs(v) < 0.7f && u > -0.95f && u < 0.85f) lc = Color.Lerp(lc, c * 1.3f, 0.55f);
                    int i = py * size + px;
                    col[i] = Color.Lerp(col[i], lc, a);
                    alpha[i] = Mathf.Max(alpha[i], a);
                }
        }

        static void Twig(Color[] col, float[] alpha, int size, Vector2 a, Vector2 b, float w0, float w1, Color c, int clipX0, int clipY0, int clipX1, int clipY1)
        {
            float len = Vector2.Distance(a, b);
            int steps = Mathf.CeilToInt(len);
            for (int s = 0; s <= steps; s++)
            {
                var p = Vector2.Lerp(a, b, (float)s / steps);
                float w = Mathf.Lerp(w0, w1, (float)s / steps);
                for (int y = Mathf.FloorToInt(p.y - w - 1); y <= p.y + w + 1; y++)
                    for (int x = Mathf.FloorToInt(p.x - w - 1); x <= p.x + w + 1; x++)
                    {
                        if (x < clipX0 || y < clipY0 || x >= clipX1 || y >= clipY1) continue;
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                        float al = Mathf.Clamp01(w - d + 0.5f);
                        if (al <= 0f) continue;
                        int i = y * size + x;
                        col[i] = Color.Lerp(col[i], c, al);
                        alpha[i] = Mathf.Max(alpha[i], al);
                    }
            }
        }

        /// <summary>Four leaf clusters (2 x 2), each a spray of leaves on twigs, alpha = leaf coverage.</summary>
        public static Texture2D LeafAtlas(int size = 1024)
        {
            var col = new Color[size * size];
            var alpha = new float[size * size];
            var avg = new Color(0.2f, 0.31f, 0.11f);
            for (int i = 0; i < col.Length; i++) col[i] = avg;
            int q = size / 2;
            var rnd = new System.Random(4242);
            float R() => (float)rnd.NextDouble();
            for (int cell = 0; cell < 4; cell++)
            {
                int ox = (cell & 1) * q, oy = (cell >> 1) * q;
                var center = new Vector2(ox + q * 0.5f, oy + q * 0.5f);
                // Twigs from the base of the cluster out into it.
                var basePt = new Vector2(ox + q * (0.4f + 0.2f * R()), oy + q * 0.1f);
                var bark = new Color(0.16f, 0.12f, 0.09f);
                for (int t = 0; t < 5; t++)
                {
                    float ang = Mathf.Lerp(0.35f, 2.8f, t / 4f) + (R() - 0.5f) * 0.3f;
                    var tip = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * q * (0.25f + 0.15f * R());
                    Twig(col, alpha, size, basePt, tip, 3.2f, 1.2f, bark, ox, oy, ox + q, oy + q);
                }
                // Leaves: inner ones first and darker (shaded by the outer ones drawn over them).
                int n = 150;
                var leaves = new (float r, float ang)[n];
                for (int i = 0; i < n; i++) leaves[i] = (Mathf.Sqrt(R()), R() * Mathf.PI * 2f);
                System.Array.Sort(leaves, (a, b) => a.r.CompareTo(b.r));
                foreach (var (rr, ang) in leaves)
                {
                    float rad = rr * q * 0.4f;
                    var p = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.92f) * rad;
                    float len = q * (0.075f + 0.045f * R());
                    float wid = len * (0.38f + 0.14f * R());
                    float dirA = ang + (R() - 0.5f) * 1.4f;
                    var c = Color.Lerp(LeafGreens[rnd.Next(LeafGreens.Length)], LeafGreens[rnd.Next(LeafGreens.Length)], R());
                    c *= Mathf.Lerp(0.62f, 1.08f, rr) * (0.85f + 0.3f * R());
                    c.a = 1f;
                    Leaf(col, alpha, size, p.x, p.y, dirA, len, wid, c, false, ox, oy, ox + q, oy + q);
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "TreeLeaves", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) { var c = col[i]; c.a = alpha[i]; px[i] = c; }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Clipped hedge: a tileable mass of small leaves over deep shade.</summary>
        public static Texture2D Hedge(int size = 512)
        {
            var col = new Color[size * size];
            var alpha = new float[size * size];
            for (int i = 0; i < col.Length; i++) col[i] = new Color(0.035f, 0.06f, 0.025f);
            var rnd = new System.Random(777);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 2600; i++)
            {
                float len = 11f + 8f * R();
                var c = LeafGreens[rnd.Next(LeafGreens.Length)] * (0.5f + 0.6f * R() * R() + 0.15f * (i / 2600f));
                c.a = 1f;
                Leaf(col, alpha, size, R() * size, R() * size, R() * Mathf.PI * 2f, len, len * 0.45f, c, true);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "Hedge", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) { var c = col[i]; c.a = 1f; px[i] = c; }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Tileable bark: vertical ridges and fissures, a little lichen. Albedo and a matching normal map.</summary>
        public static void Bark(int size, out Texture2D albedo, out Texture2D normal)
        {
            var h = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float warp = Noise(u * 4f, v * 2f, 4, 2, 11) * 1.5f;
                    float ridge = 1f - Mathf.Abs(Noise(u * 14f + warp, v * 2f, 14, 2, 3) * 2f - 1f);
                    float fine = Noise(u * 48f, v * 12f, 48, 12, 5);
                    float cross = Noise(u * 10f, v * 10f, 10, 10, 7);
                    h[y * size + x] = Mathf.Clamp01(Mathf.Pow(ridge, 1.6f) * 0.75f + fine * 0.15f + cross * 0.1f);
                }
            albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "TreeBark", wrapMode = TextureWrapMode.Repeat };
            normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "TreeBark_Normal", wrapMode = TextureWrapMode.Repeat };
            var ap = new Color32[size * size];
            var np = new Color32[size * size];
            var dark = new Color(0.1f, 0.085f, 0.07f);
            var light = new Color(0.34f, 0.3f, 0.26f);
            var lichen = new Color(0.36f, 0.4f, 0.32f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float hv = h[y * size + x];
                    var c = Color.Lerp(dark, light, hv);
                    float l = Noise((float)x / size * 6f, (float)y / size * 6f, 6, 6, 19);
                    if (l > 0.68f) c = Color.Lerp(c, lichen, Mathf.Clamp01((l - 0.68f) * 5f) * hv);
                    c.a = 1f;
                    ap[y * size + x] = c;
                    float hx = h[y * size + (x + 1) % size] - h[y * size + (x - 1 + size) % size];
                    float hy = h[((y + 1) % size) * size + x] - h[((y - 1 + size) % size) * size + x];
                    var n = new Vector3(-hx * 3f, -hy * 3f, 1f).normalized;
                    np[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            albedo.SetPixels32(ap); albedo.Apply(true);
            normal.SetPixels32(np); normal.Apply(true);
        }
    }
}
