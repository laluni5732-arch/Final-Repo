using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Bakes the HD city's lettering with real fonts (drawn on the GPU, read back, saved as textures): the sign atlas
    /// (real shop names, horizontal and stacked vertical), the ticker lines, and the billboard ads (fictional brands
    /// with simple product art). Layouts come from <see cref="CitySignAtlas"/>.
    /// </summary>
    static class CitySignBaker
    {
        const string FontBold = "Assets/Devices/Resources/Devices/Fonts/Rajdhani-Bold.ttf";
        const string FontMedium = "Assets/Devices/Resources/Devices/Fonts/Rajdhani-Medium.ttf";
        const string FontTech = "Assets/Devices/Resources/Devices/Fonts/Orbitron-Black.ttf";
        const int FontPx = 128;

        static Material _shapes;
        static int _size;

        // ------------------------------------------------------------------ drawing

        static RenderTexture Begin(int size, Color clear)
        {
            _size = size;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture.active = rt;
            GL.Clear(true, true, clear);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, size, 0, size);
            if (_shapes == null)
            {
                _shapes = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                _shapes.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _shapes.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _shapes.SetInt("_Cull", 0);
                _shapes.SetInt("_ZWrite", 0);
                _shapes.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            return rt;
        }

        static Texture2D End(RenderTexture rt, string name)
        {
            GL.PopMatrix();
            var tex = new Texture2D(_size, _size, TextureFormat.RGBA32, true, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            tex.ReadPixels(new UnityEngine.Rect(0, 0, _size, _size), 0, 0);
            tex.Apply(true);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        /// <summary>Quad with a vertical gradient (bottom colour, top colour).</summary>
        static void Rect(float x0, float y0, float x1, float y1, Color bottom, Color top)
        {
            _shapes.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(bottom); GL.Vertex3(x0, y0, 0); GL.Vertex3(x1, y0, 0);
            GL.Color(top); GL.Vertex3(x1, y1, 0); GL.Vertex3(x0, y1, 0);
            GL.End();
        }

        static void Rect(float x0, float y0, float x1, float y1, Color c) => Rect(x0, y0, x1, y1, c, c);

        /// <summary>Disc / soft glow: centre colour fading to the edge colour.</summary>
        static void Disc(float cx, float cy, float r, Color center, Color edge, int seg = 48, float a0 = 0f, float a1 = Mathf.PI * 2f)
        {
            _shapes.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            for (int i = 0; i < seg; i++)
            {
                float t0 = Mathf.Lerp(a0, a1, (float)i / seg), t1 = Mathf.Lerp(a0, a1, (float)(i + 1) / seg);
                GL.Color(center); GL.Vertex3(cx, cy, 0);
                GL.Color(edge); GL.Vertex3(cx + Mathf.Cos(t0) * r, cy + Mathf.Sin(t0) * r, 0); GL.Vertex3(cx + Mathf.Cos(t1) * r, cy + Mathf.Sin(t1) * r, 0);
            }
            GL.End();
        }

        static void Ring(float cx, float cy, float r, float w, Color c, int seg = 64)
        {
            _shapes.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(c);
            for (int i = 0; i < seg; i++)
            {
                float t0 = i * Mathf.PI * 2f / seg, t1 = (i + 1) * Mathf.PI * 2f / seg;
                GL.Vertex3(cx + Mathf.Cos(t0) * r, cy + Mathf.Sin(t0) * r, 0); GL.Vertex3(cx + Mathf.Cos(t1) * r, cy + Mathf.Sin(t1) * r, 0);
                GL.Vertex3(cx + Mathf.Cos(t1) * (r + w), cy + Mathf.Sin(t1) * (r + w), 0); GL.Vertex3(cx + Mathf.Cos(t0) * (r + w), cy + Mathf.Sin(t0) * (r + w), 0);
            }
            GL.End();
        }

        static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            var d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x) * (w * 0.5f);
            _shapes.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(c);
            GL.Vertex3(a.x - n.x, a.y - n.y, 0); GL.Vertex3(b.x - n.x, b.y - n.y, 0); GL.Vertex3(b.x + n.x, b.y + n.y, 0); GL.Vertex3(a.x + n.x, a.y + n.y, 0);
            GL.End();
        }

        static Font LoadFont(string path)
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (f == null) throw new InvalidOperationException("Font missing: " + path);
            return f;
        }

        /// <summary>Measures a string at <see cref="FontPx"/>: advance width and the ink's vertical extent.</summary>
        static void Measure(Font font, string s, out float width, out float minY, out float maxY)
        {
            font.RequestCharactersInTexture(s, FontPx, FontStyle.Normal);
            width = 0; minY = float.MaxValue; maxY = float.MinValue;
            foreach (char ch in s)
            {
                if (!font.GetCharacterInfo(ch, out var ci, FontPx, FontStyle.Normal)) continue;
                width += ci.advance;
                if (ch == ' ') continue;
                minY = Mathf.Min(minY, ci.minY); maxY = Mathf.Max(maxY, ci.maxY);
            }
            if (minY > maxY) { minY = 0; maxY = FontPx * 0.7f; }
        }

        /// <summary>Draws a line of text with its ink centred at (cx, cy), <paramref name="height"/> px tall, at most <paramref name="maxWidth"/> wide.</summary>
        static void Text(Font font, string s, float cx, float cy, float height, float maxWidth, Color c, float tracking = 0f)
        {
            Measure(font, s, out float w, out float minY, out float maxY);
            w += tracking * FontPx * Mathf.Max(0, s.Length - 1);
            float scale = height / Mathf.Max(1f, maxY - minY);
            if (w * scale > maxWidth) scale = maxWidth / w;
            font.RequestCharactersInTexture(s, FontPx, FontStyle.Normal);
            var mat = font.material;
            mat.SetPass(0);
            float pen = cx - w * scale * 0.5f;
            float baseY = cy - (minY + maxY) * 0.5f * scale;
            GL.Begin(GL.QUADS);
            GL.Color(c);
            foreach (char ch in s)
            {
                if (!font.GetCharacterInfo(ch, out var ci, FontPx, FontStyle.Normal)) continue;
                float x0 = pen + ci.minX * scale, x1 = pen + ci.maxX * scale;
                float y0 = baseY + ci.minY * scale, y1 = baseY + ci.maxY * scale;
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y0, 0);
                GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y0, 0);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y1, 0);
                GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y1, 0);
                pen += (ci.advance + tracking * FontPx) * scale;
            }
            GL.End();
        }

        /// <summary>Letters stacked one per cell down a vertical box (blade signs).</summary>
        static void Stacked(Font font, string s, UnityEngine.Rect box, int cells, Color c)
        {
            float cell = box.height / cells;
            Measure(font, "HMW", out _, out float minY, out float maxY);
            float capH = Mathf.Min(cell * 0.74f, box.width * 0.8f);
            float start = box.yMax - (cells - s.Length) * 0.5f * cell;
            for (int i = 0; i < s.Length; i++)
            {
                float cy = start - (i + 0.5f) * cell;
                Text(font, s[i].ToString(), box.center.x, cy, capH, box.width * 0.84f, c);
            }
        }

        // ------------------------------------------------------------------ atlases

        /// <summary>Real shop names, lit letters on black (some inverted as lightboxes). White = full sign colour.</summary>
        public static Texture2D SignAtlas(int size = 2048)
        {
            var bold = LoadFont(FontBold);
            var tech = LoadFont(FontTech);
            var rt = Begin(size, Color.black);
            float cell = (float)size / CitySignAtlas.Cells;
            foreach (var e in CitySignAtlas.Entries)
            {
                string word = CitySignAtlas.WordFor(e);
                var box = new UnityEngine.Rect(e.cells.x * cell, e.cells.y * cell, e.cells.width * cell, e.cells.height * cell);
                bool inv = CitySignAtlas.Inverted(e);
                float pad = cell * 0.1f;
                var ink = Color.white;
                if (inv)
                {
                    // Lightbox: a glowing panel with dark letters and a thin bright rim.
                    Rect(box.xMin + pad * 0.5f, box.yMin + pad * 0.5f, box.xMax - pad * 0.5f, box.yMax - pad * 0.5f, new Color(0.78f, 0.78f, 0.78f), new Color(0.95f, 0.95f, 0.95f));
                    ink = new Color(0.04f, 0.04f, 0.04f);
                }
                var font = (e.index % 3 == 2 && !e.vertical) ? tech : bold;
                if (e.vertical) Stacked(bold, word, new UnityEngine.Rect(box.xMin + pad, box.yMin + pad, box.width - pad * 2, box.height - pad * 2), e.length, ink);
                else Text(font, word, box.center.x, box.center.y, cell * (font == tech ? 0.5f : 0.62f), box.width - pad * 2.2f, ink, font == tech ? 0.04f : 0.02f);
            }
            return End(rt, "SignWords");
        }

        /// <summary>One scrolling line per atlas row, repeated to tile seamlessly sideways.</summary>
        public static Texture2D TickerAtlas(int size = 2048)
        {
            var font = LoadFont(FontBold);
            var rt = Begin(size, Color.black);
            float row = (float)size / CitySignAtlas.Cells;
            for (int r = 0; r < CitySignAtlas.Cells; r++)
            {
                string line = CitySignAtlas.TickerLines[r % CitySignAtlas.TickerLines.Length];
                Measure(font, line, out float w, out float minY, out float maxY);
                float scale = row * 0.6f / Mathf.Max(1f, maxY - minY);
                int reps = Mathf.Max(1, Mathf.RoundToInt(size / (w * scale)));
                float segW = (float)size / reps;                       // stretch a little so it tiles exactly
                float cy = size - (r + 0.5f) * row;
                for (int k = 0; k < reps; k++)
                    Text(font, line, segW * (k + 0.5f), cy, row * 0.6f, segW * 0.995f, Color.white);
            }
            var tex = End(rt, "TickerLines");
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        /// <summary>
        /// Billboard ads: rows 0-1 (bottom) hold four wide 2:1 ads, rows 2-3 hold eight square ones
        /// (see <see cref="CyberpunkCityGenerator"/> AdCell). Fictional brands only.
        /// </summary>
        public static Texture2D Ads(int size = 2048)
        {
            var bold = LoadFont(FontBold);
            var med = LoadFont(FontMedium);
            var tech = LoadFont(FontTech);
            var rt = Begin(size, Color.black);
            float c = size / 4f;
            var white = Color.white;

            // ---- square ads (rows 2-3) ----
            void Sq(int i, Action<float, float, float> draw)
            {
                float x0 = (i % 4) * c, y0 = (2 + i / 4) * c;
                draw(x0, y0, c);
            }
            Sq(0, (x, y, s) =>   // KAIJU energy drink
            {
                Rect(x, y, x + s, y + s, new Color(0.02f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.1f));
                Disc(x + s * 0.68f, y + s * 0.45f, s * 0.42f, new Color(0.9f, 0.1f, 0.6f, 0.55f), new Color(0.9f, 0.1f, 0.6f, 0f));
                Rect(x + s * 0.56f, y + s * 0.16f, x + s * 0.8f, y + s * 0.74f, new Color(0.15f, 0.9f, 0.35f), new Color(0.05f, 0.5f, 0.2f));   // can
                Rect(x + s * 0.56f, y + s * 0.4f, x + s * 0.8f, y + s * 0.47f, new Color(0.05f, 0.05f, 0.05f));
                Disc(x + s * 0.68f, y + s * 0.74f, s * 0.12f, new Color(0.7f, 0.7f, 0.72f), new Color(0.7f, 0.7f, 0.72f), 32, 0f, Mathf.PI);
                Text(tech, "KAIJU", x + s * 0.3f, y + s * 0.62f, s * 0.11f, s * 0.48f, white);
                Text(bold, "ENERGY", x + s * 0.3f, y + s * 0.5f, s * 0.07f, s * 0.45f, new Color(0.3f, 1f, 0.5f), 0.1f);
                Text(med, "UNLEASH IT", x + s * 0.3f, y + s * 0.2f, s * 0.05f, s * 0.45f, white, 0.05f);
            });
            Sq(1, (x, y, s) =>   // NOVA cola
            {
                Rect(x, y, x + s, y + s, new Color(0.45f, 0.02f, 0.03f), new Color(0.85f, 0.08f, 0.08f));
                Line(new Vector2(x, y + s * 0.35f), new Vector2(x + s, y + s * 0.55f), s * 0.08f, new Color(1f, 1f, 1f, 0.9f));
                for (int k = 0; k < 14; k++)
                {
                    float bx = x + s * (0.1f + 0.8f * Mathf.Repeat(k * 0.618f, 1f)), by = y + s * (0.08f + 0.25f * Mathf.Repeat(k * 0.37f, 1f));
                    Ring(bx, by, s * (0.01f + 0.012f * (k % 3)), s * 0.006f, new Color(1f, 1f, 1f, 0.6f), 20);
                }
                Text(tech, "NOVA", x + s * 0.5f, y + s * 0.74f, s * 0.15f, s * 0.8f, white, 0.05f);
                Text(bold, "COLA", x + s * 0.5f, y + s * 0.6f, s * 0.07f, s * 0.6f, white, 0.3f);
                Text(bold, "ICE COLD", x + s * 0.5f, y + s * 0.4f, s * 0.05f, s * 0.6f, new Color(0.4f, 0.05f, 0.05f), 0.15f);
            });
            Sq(2, (x, y, s) =>   // LUMEN smart glasses
            {
                Rect(x, y, x + s, y + s, new Color(0.01f, 0.01f, 0.015f), new Color(0.03f, 0.05f, 0.09f));
                Disc(x + s * 0.5f, y + s * 0.55f, s * 0.45f, new Color(0.2f, 0.4f, 0.8f, 0.35f), new Color(0.2f, 0.4f, 0.8f, 0f));
                Ring(x + s * 0.36f, y + s * 0.56f, s * 0.11f, s * 0.018f, new Color(0.85f, 0.85f, 0.9f));
                Ring(x + s * 0.64f, y + s * 0.56f, s * 0.11f, s * 0.018f, new Color(0.85f, 0.85f, 0.9f));
                Disc(x + s * 0.36f, y + s * 0.56f, s * 0.11f, new Color(0.4f, 0.8f, 1f, 0.6f), new Color(0.1f, 0.2f, 0.5f, 0.3f));
                Disc(x + s * 0.64f, y + s * 0.56f, s * 0.11f, new Color(0.4f, 0.8f, 1f, 0.6f), new Color(0.1f, 0.2f, 0.5f, 0.3f));
                Rect(x + s * 0.47f, y + s * 0.6f, x + s * 0.53f, y + s * 0.615f, new Color(0.85f, 0.85f, 0.9f));
                Text(tech, "LUMEN EYE", x + s * 0.5f, y + s * 0.26f, s * 0.07f, s * 0.8f, white, 0.08f);
                Text(med, "SEE MORE", x + s * 0.5f, y + s * 0.15f, s * 0.04f, s * 0.6f, new Color(0.6f, 0.8f, 1f), 0.3f);
            });
            Sq(3, (x, y, s) =>   // HELIX genomics
            {
                Rect(x, y, x + s, y + s, new Color(0.0f, 0.12f, 0.14f), new Color(0.0f, 0.35f, 0.38f));
                for (int k = 0; k < 26; k++)
                {
                    float t = k / 25f, yy = y + s * (0.12f + 0.76f * t), ph = t * Mathf.PI * 4f;
                    float xa = x + s * (0.72f + 0.12f * Mathf.Sin(ph)), xb = x + s * (0.72f - 0.12f * Mathf.Sin(ph));
                    Line(new Vector2(xa, yy), new Vector2(xb, yy), s * 0.006f, new Color(1f, 1f, 1f, 0.35f));
                    Disc(xa, yy, s * 0.016f, new Color(0.6f, 1f, 0.95f), new Color(0.6f, 1f, 0.95f), 16);
                    Disc(xb, yy, s * 0.016f, new Color(1f, 1f, 1f), new Color(1f, 1f, 1f), 16);
                }
                Text(tech, "HELIX", x + s * 0.3f, y + s * 0.6f, s * 0.09f, s * 0.48f, white, 0.05f);
                Text(bold, "GENOMICS", x + s * 0.3f, y + s * 0.5f, s * 0.045f, s * 0.48f, new Color(0.6f, 1f, 0.95f), 0.2f);
                Text(med, "LIVE TO 150", x + s * 0.3f, y + s * 0.25f, s * 0.05f, s * 0.48f, white, 0.05f);
            });
            Sq(4, (x, y, s) =>   // ZENITH bank
            {
                Rect(x, y, x + s, y + s, new Color(0.02f, 0.03f, 0.08f), new Color(0.05f, 0.08f, 0.2f));
                Ring(x + s * 0.5f, y + s * 0.64f, s * 0.12f, s * 0.025f, new Color(0.95f, 0.75f, 0.3f));
                Disc(x + s * 0.5f, y + s * 0.64f, s * 0.05f, new Color(0.95f, 0.75f, 0.3f), new Color(0.95f, 0.75f, 0.3f), 32);
                Text(tech, "ZENITH", x + s * 0.5f, y + s * 0.36f, s * 0.09f, s * 0.8f, white, 0.1f);
                Text(med, "BANK & TRUST", x + s * 0.5f, y + s * 0.26f, s * 0.04f, s * 0.7f, new Color(0.95f, 0.75f, 0.3f), 0.3f);
                Text(med, "YOUR MONEY. EVERYWHERE.", x + s * 0.5f, y + s * 0.12f, s * 0.035f, s * 0.8f, new Color(0.8f, 0.85f, 1f), 0.05f);
            });
            Sq(5, (x, y, s) =>   // PULSE fitness
            {
                Rect(x, y, x + s, y + s, new Color(0.75f, 0.12f, 0.05f), new Color(1f, 0.45f, 0.1f));
                var pts = new[] { 0f, 0f, 0.1f, -0.25f, 0.45f, -0.1f, 0f, 0f, 0f };
                for (int k = 0; k < pts.Length - 1; k++)
                    Line(new Vector2(x + s * (0.08f + k * 0.105f), y + s * (0.62f + pts[k])), new Vector2(x + s * (0.08f + (k + 1) * 0.105f), y + s * (0.62f + pts[k + 1])), s * 0.02f, white);
                Text(tech, "PULSE", x + s * 0.5f, y + s * 0.32f, s * 0.11f, s * 0.8f, white, 0.08f);
                Text(bold, "FIRST MONTH FREE", x + s * 0.5f, y + s * 0.17f, s * 0.045f, s * 0.8f, new Color(0.3f, 0.05f, 0.02f), 0.08f);
            });
            Sq(6, (x, y, s) =>   // ORBIT 9G
            {
                Rect(x, y, x + s, y + s, new Color(0.06f, 0.02f, 0.12f), new Color(0.25f, 0.08f, 0.45f));
                Disc(x + s * 0.5f, y + s * 0.6f, s * 0.14f, new Color(0.7f, 0.55f, 1f), new Color(0.3f, 0.1f, 0.6f), 48);
                Ring(x + s * 0.5f, y + s * 0.6f, s * 0.22f, s * 0.008f, new Color(1f, 1f, 1f, 0.7f));
                Ring(x + s * 0.5f, y + s * 0.6f, s * 0.3f, s * 0.006f, new Color(1f, 1f, 1f, 0.4f));
                Disc(x + s * 0.72f, y + s * 0.6f, s * 0.02f, white, white, 16);
                Text(tech, "ORBIT 9G", x + s * 0.5f, y + s * 0.24f, s * 0.08f, s * 0.8f, white, 0.08f);
                Text(med, "FASTER THAN THOUGHT", x + s * 0.5f, y + s * 0.12f, s * 0.04f, s * 0.8f, new Color(0.85f, 0.75f, 1f), 0.1f);
            });
            Sq(7, (x, y, s) =>   // NOVA noodle bar
            {
                Rect(x, y, x + s, y + s, new Color(0.08f, 0.03f, 0.01f), new Color(0.25f, 0.1f, 0.03f));
                Disc(x + s * 0.5f, y + s * 0.5f, s * 0.3f, new Color(1f, 0.55f, 0.15f, 0.5f), new Color(1f, 0.4f, 0.1f, 0f));
                Disc(x + s * 0.5f, y + s * 0.56f, s * 0.24f, new Color(0.9f, 0.88f, 0.84f), new Color(0.75f, 0.72f, 0.68f), 48, Mathf.PI, Mathf.PI * 2f);   // bowl
                Rect(x + s * 0.26f, y + s * 0.555f, x + s * 0.74f, y + s * 0.575f, new Color(0.95f, 0.7f, 0.3f));
                for (int k = 0; k < 3; k++)
                    Line(new Vector2(x + s * (0.42f + k * 0.08f), y + s * 0.62f), new Vector2(x + s * (0.45f + k * 0.08f), y + s * 0.78f), s * 0.012f, new Color(1f, 1f, 1f, 0.45f));
                Line(new Vector2(x + s * 0.58f, y + s * 0.6f), new Vector2(x + s * 0.78f, y + s * 0.84f), s * 0.012f, new Color(0.35f, 0.2f, 0.1f));   // chopsticks
                Line(new Vector2(x + s * 0.62f, y + s * 0.6f), new Vector2(x + s * 0.84f, y + s * 0.8f), s * 0.012f, new Color(0.35f, 0.2f, 0.1f));
                Text(bold, "NOVA NOODLE BAR", x + s * 0.5f, y + s * 0.2f, s * 0.07f, s * 0.85f, new Color(1f, 0.85f, 0.6f), 0.05f);
                Text(med, "OPEN LATE", x + s * 0.5f, y + s * 0.1f, s * 0.04f, s * 0.6f, white, 0.3f);
            });

            // ---- wide ads (rows 0-1, two cells each) ----
            void Wide(int i, Action<float, float, float, float> draw)
            {
                float x0 = (i % 2) * c * 2f, y0 = (i / 2) * c;
                draw(x0, y0, c * 2f, c);
            }
            Wide(0, (x, y, w, h) =>   // AURORA air
            {
                Rect(x, y, x + w, y + h, new Color(0.01f, 0.02f, 0.06f), new Color(0.04f, 0.08f, 0.22f));
                Disc(x + w * 0.5f, y - h * 1.6f, h * 2.0f, new Color(0.1f, 0.3f, 0.6f), new Color(0.3f, 0.6f, 1f), 96);   // earth limb
                Disc(x + w * 0.5f, y - h * 1.62f, h * 1.98f, new Color(0.02f, 0.05f, 0.12f), new Color(0.04f, 0.1f, 0.25f), 96);
                for (int k = 0; k < 40; k++) Disc(x + w * Mathf.Repeat(k * 0.381f, 1f), y + h * (0.55f + 0.45f * Mathf.Repeat(k * 0.713f, 1f)), h * 0.004f, white, white, 8);
                Line(new Vector2(x + w * 0.62f, y + h * 0.55f), new Vector2(x + w * 0.8f, y + h * 0.72f), h * 0.012f, new Color(1f, 1f, 1f, 0.8f));   // contrail
                Text(tech, "AURORA AIR", x + w * 0.3f, y + h * 0.62f, h * 0.12f, w * 0.5f, white, 0.08f);
                Text(med, "TOKYO IN 41 MINUTES", x + w * 0.3f, y + h * 0.46f, h * 0.06f, w * 0.5f, new Color(0.6f, 0.8f, 1f), 0.08f);
            });
            Wide(1, (x, y, w, h) =>   // VOLT GT
            {
                Rect(x, y, x + w, y + h, new Color(0.02f, 0.02f, 0.02f), new Color(0.06f, 0.06f, 0.07f));
                Disc(x + w * 0.65f, y + h * 0.3f, h * 0.8f, new Color(1f, 0.45f, 0.1f, 0.55f), new Color(1f, 0.3f, 0.05f, 0f), 64);
                Rect(x, y, x + w, y + h * 0.28f, new Color(0.01f, 0.01f, 0.01f));
                // Car: low body, glasshouse, wheels, light bar.
                Rect(x + w * 0.45f, y + h * 0.3f, x + w * 0.88f, y + h * 0.44f, new Color(0.12f, 0.12f, 0.14f), new Color(0.3f, 0.3f, 0.34f));
                Line(new Vector2(x + w * 0.55f, y + h * 0.44f), new Vector2(x + w * 0.64f, y + h * 0.55f), h * 0.02f, new Color(0.25f, 0.25f, 0.28f));
                Rect(x + w * 0.64f, y + h * 0.5f, x + w * 0.76f, y + h * 0.56f, new Color(0.25f, 0.25f, 0.28f));
                Line(new Vector2(x + w * 0.76f, y + h * 0.56f), new Vector2(x + w * 0.85f, y + h * 0.44f), h * 0.02f, new Color(0.25f, 0.25f, 0.28f));
                Disc(x + w * 0.53f, y + h * 0.3f, h * 0.075f, new Color(0.05f, 0.05f, 0.05f), new Color(0.15f, 0.15f, 0.15f), 32);
                Disc(x + w * 0.8f, y + h * 0.3f, h * 0.075f, new Color(0.05f, 0.05f, 0.05f), new Color(0.15f, 0.15f, 0.15f), 32);
                Rect(x + w * 0.45f, y + h * 0.405f, x + w * 0.88f, y + h * 0.415f, new Color(1f, 0.6f, 0.2f));
                Text(tech, "VOLT GT", x + w * 0.22f, y + h * 0.62f, h * 0.13f, w * 0.4f, white, 0.08f);
                Text(med, "ELECTRIFY THE NIGHT", x + w * 0.22f, y + h * 0.45f, h * 0.055f, w * 0.4f, new Color(1f, 0.7f, 0.4f), 0.08f);
            });
            Wide(2, (x, y, w, h) =>   // SKYLINE residences
            {
                Rect(x, y, x + w, y + h, new Color(0.95f, 0.5f, 0.2f), new Color(0.25f, 0.2f, 0.45f));
                Disc(x + w * 0.72f, y + h * 0.35f, h * 0.18f, new Color(1f, 0.9f, 0.6f), new Color(1f, 0.6f, 0.3f), 48);
                float[] towers = { 0.05f, 0.42f, 0.11f, 0.6f, 0.17f, 0.75f, 0.24f, 0.5f, 0.3f, 0.9f, 0.36f, 0.55f, 0.44f, 0.68f, 0.52f, 0.4f, 0.6f, 0.82f, 0.68f, 0.48f, 0.76f, 0.62f, 0.84f, 0.38f, 0.9f, 0.7f };
                for (int k = 0; k < towers.Length; k += 2)
                    Rect(x + w * towers[k], y, x + w * (towers[k] + 0.055f), y + h * towers[k + 1] * 0.55f, new Color(0.06f, 0.05f, 0.08f));
                Text(tech, "SKYLINE", x + w * 0.5f, y + h * 0.8f, h * 0.1f, w * 0.6f, white, 0.12f);
                Text(med, "RESIDENCES  -  NOW LEASING", x + w * 0.5f, y + h * 0.67f, h * 0.05f, w * 0.7f, white, 0.12f);
            });
            Wide(3, (x, y, w, h) =>   // MIRAI electronics
            {
                Rect(x, y, x + w, y + h, new Color(0.9f, 0.9f, 0.9f), new Color(0.98f, 0.98f, 0.98f));
                Rect(x + w * 0.58f, y + h * 0.2f, x + w * 0.92f, y + h * 0.8f, new Color(0.05f, 0.05f, 0.06f));      // a screen
                Rect(x + w * 0.6f, y + h * 0.24f, x + w * 0.9f, y + h * 0.76f, new Color(0.1f, 0.3f, 0.7f), new Color(0.5f, 0.2f, 0.6f));
                Disc(x + w * 0.75f, y + h * 0.5f, h * 0.18f, new Color(1f, 1f, 1f, 0.35f), new Color(1f, 1f, 1f, 0f), 48);
                Text(tech, "MIRAI", x + w * 0.28f, y + h * 0.6f, h * 0.14f, w * 0.45f, new Color(0.08f, 0.08f, 0.1f), 0.1f);
                Text(med, "THE FUTURE IS HOME", x + w * 0.28f, y + h * 0.42f, h * 0.06f, w * 0.45f, new Color(0.8f, 0.1f, 0.15f), 0.08f);
            });
            var tex = End(rt, "AdsHD");
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
