using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Builds seven-segment style LED text as geometry (digits, L, R, P, -, and ^ / v arrows), so displays and
    /// button labels need no font assets.
    /// </summary>
    public static class CitySegmentText
    {
        const int A = 1, B = 2, C = 4, D = 8, E = 16, F = 32, G = 64;

        static int Mask(char ch)
        {
            switch (char.ToUpperInvariant(ch))
            {
                case '0': return A | B | C | D | E | F;
                case '1': return B | C;
                case '2': return A | B | G | E | D;
                case '3': return A | B | G | C | D;
                case '4': return F | G | B | C;
                case '5': return A | F | G | C | D;
                case '6': return A | F | G | E | C | D;
                case '7': return A | B | C;
                case '8': return A | B | C | D | E | F | G;
                case '9': return A | B | C | D | F | G;
                case 'L': return F | E | D;
                case 'R': return E | G;
                case 'P': return A | B | F | G | E;
                case 'E': return A | F | G | E | D;
                case '-': return G;
                default: return 0;
            }
        }

        public static float Advance(float height) => height * 0.78f;
        public static float Width(string text, float height) => Mathf.Max(0, text.Length) * Advance(height) - height * 0.23f;

        /// <summary>
        /// Adds the text to <paramref name="b"/>. <paramref name="origin"/> is the bottom-left corner; the text faces
        /// the viewer for whom <paramref name="right"/> points right and <paramref name="up"/> points up.
        /// </summary>
        public static void Build(CityMeshBuilder b, Material m, Vector3 origin, Vector3 right, Vector3 up, float h, string text)
        {
            float w = h * 0.55f, t = h * 0.13f, adv = Advance(h);
            for (int i = 0; i < text.Length; i++)
            {
                var o = origin + right * (i * adv);
                char ch = text[i];
                if (ch == '^')
                {
                    b.AddTriangle(m, P(o, right, up, 0, h * 0.35f), P(o, right, up, w, h * 0.35f), P(o, right, up, w * 0.5f, h * 0.95f), Vector2.zero, Vector2.right, Vector2.up);
                    continue;
                }
                if (ch == 'v' || ch == 'V')
                {
                    b.AddTriangle(m, P(o, right, up, w * 0.5f, h * 0.05f), P(o, right, up, w, h * 0.65f), P(o, right, up, 0, h * 0.65f), Vector2.zero, Vector2.right, Vector2.up);
                    continue;
                }
                if (ch == '<' || ch == '>')   // door open/close glyphs: two facing triangles
                {
                    bool open = ch == '<';
                    float m0 = w * 0.5f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float tip = open ? m0 + s * w * 0.5f : m0 + s * 0.04f * w;
                        float bas = open ? m0 + s * 0.08f * w : m0 + s * w * 0.5f;
                        var p0 = P(o, right, up, bas, h * 0.2f); var p1 = P(o, right, up, bas, h * 0.8f); var p2 = P(o, right, up, tip, h * 0.5f);
                        if ((tip > bas) == true) b.AddTriangle(m, p0, p2, p1, Vector2.zero, Vector2.right, Vector2.up);
                        else b.AddTriangle(m, p0, p1, p2, Vector2.zero, Vector2.right, Vector2.up);
                    }
                    continue;
                }
                int mask = Mask(ch);
                if ((mask & A) != 0) Seg(b, m, o, right, up, t, h - t, w - t, h);
                if ((mask & B) != 0) Seg(b, m, o, right, up, w - t, h * 0.5f, w, h - t);
                if ((mask & C) != 0) Seg(b, m, o, right, up, w - t, t, w, h * 0.5f);
                if ((mask & D) != 0) Seg(b, m, o, right, up, t, 0, w - t, t);
                if ((mask & E) != 0) Seg(b, m, o, right, up, 0, t, t, h * 0.5f);
                if ((mask & F) != 0) Seg(b, m, o, right, up, 0, h * 0.5f, t, h - t);
                if ((mask & G) != 0) Seg(b, m, o, right, up, t, h * 0.5f - t * 0.5f, w - t, h * 0.5f + t * 0.5f);
            }
        }

        static Vector3 P(Vector3 o, Vector3 r, Vector3 u, float x, float y) => o + r * x + u * y;

        static void Seg(CityMeshBuilder b, Material m, Vector3 o, Vector3 r, Vector3 u, float x0, float y0, float x1, float y1)
        {
            b.AddQuad(m, P(o, r, u, x0, y0), P(o, r, u, x1, y0), P(o, r, u, x1, y1), P(o, r, u, x0, y1));
        }
    }
}
