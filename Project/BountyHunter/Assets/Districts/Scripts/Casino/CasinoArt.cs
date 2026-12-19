using System;
using System.Collections.Generic;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Code-drawn sprites for the casino screens: card suits, slot symbols, and the roulette wheel. White shapes
    /// (tint them with Image.color), anti-aliased, made once and cached.
    /// </summary>
    public static class CasinoArt
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static Sprite _wheel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Cache.Clear(); _wheel = null; }

        /// <summary>European wheel order, clockwise from the top.</summary>
        public static readonly int[] WheelOrder =
            { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };
        static readonly HashSet<int> Reds = new HashSet<int> { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 };
        public static bool IsRed(int n) => Reds.Contains(n);
        public static readonly Color RouletteRed = new Color(0.78f, 0.08f, 0.12f), RouletteBlack = new Color(0.06f, 0.06f, 0.07f), RouletteGreen = new Color(0.05f, 0.55f, 0.25f);
        public static Color NumberColor(int n) => n == 0 ? RouletteGreen : IsRed(n) ? RouletteRed : RouletteBlack;

        // ------------------------------------------------------------------ signed distance helpers

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Ellipse(Vector2 p, Vector2 c, float a, float b)
        {
            var q = p - c;
            return (new Vector2(q.x / a, q.y / b).magnitude - 1f) * Mathf.Min(a, b);
        }

        /// <summary>Convex polygon given clockwise: negative inside.</summary>
        static float Poly(Vector2 p, params Vector2[] v)
        {
            float d = float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                var a = v[i];
                var b = v[(i + 1) % v.Length];
                var e = (b - a).normalized;
                var left = new Vector2(-e.y, e.x);
                d = Mathf.Max(d, Vector2.Dot(p - a, left));
            }
            return d;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float Heart(Vector2 p) => Mathf.Min(Mathf.Min(Circle(p, new Vector2(-0.33f, 0.24f), 0.42f), Circle(p, new Vector2(0.33f, 0.24f), 0.42f)),
            Poly(p, new Vector2(-0.73f, 0.12f), new Vector2(0.73f, 0.12f), new Vector2(0f, -0.86f)));

        static Sprite Make(string key, Func<Vector2, float> sdf, int size = 96)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Casino " + key, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float aa = 2.2f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float a = Mathf.Clamp01(0.5f - sdf(p) / aa);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.name = key;
            s.hideFlags = HideFlags.DontSave;
            Cache[key] = s;
            return s;
        }

        // ------------------------------------------------------------------ shapes

        public static Sprite Disc => Make("Disc", p => Circle(p, Vector2.zero, 0.9f));
        public static Sprite Ring => Make("Ring", p => Mathf.Abs(Circle(p, Vector2.zero, 0.8f)) - 0.1f);

        public static Sprite Hearts => Make("Heart", Heart);
        public static Sprite Diamonds => Make("Diamond", p => Poly(p, new Vector2(0f, 0.9f), new Vector2(0.62f, 0f), new Vector2(0f, -0.9f), new Vector2(-0.62f, 0f)));
        public static Sprite Spades => Make("Spade", p => Mathf.Min(Heart(new Vector2(p.x, -p.y + 0.16f) * 1.08f) / 1.08f,
            Poly(p, new Vector2(-0.32f, -0.86f), new Vector2(0f, -0.2f), new Vector2(0.32f, -0.86f))));
        public static Sprite Clubs => Make("Club", p => Mathf.Min(Mathf.Min(Circle(p, new Vector2(0f, 0.38f), 0.32f), Circle(p, new Vector2(-0.36f, -0.06f), 0.32f)),
            Mathf.Min(Circle(p, new Vector2(0.36f, -0.06f), 0.32f), Poly(p, new Vector2(-0.3f, -0.86f), new Vector2(0f, 0.05f), new Vector2(0.3f, -0.86f)))));

        public static Sprite Suit(int suit) => suit switch { 0 => Spades, 1 => Hearts, 2 => Diamonds, _ => Clubs };
        public static bool SuitIsRed(int suit) => suit == 1 || suit == 2;

        // Slot symbols.
        public static Sprite Cherries => Make("Cherries", p => Mathf.Min(Circle(p, new Vector2(-0.36f, -0.4f), 0.33f), Circle(p, new Vector2(0.34f, -0.48f), 0.31f)));
        public static Sprite CherryStem => Make("Cherry Stem", p => Mathf.Min(Mathf.Min(Segment(p, new Vector2(-0.33f, -0.1f), new Vector2(0.1f, 0.72f), 0.05f),
            Segment(p, new Vector2(0.33f, -0.2f), new Vector2(0.1f, 0.72f), 0.05f)), Ellipse(p, new Vector2(0.36f, 0.66f), 0.3f, 0.13f)));
        public static Sprite Lemon => Make("Lemon", p => Mathf.Min(Ellipse(p, Vector2.zero, 0.74f, 0.52f), Mathf.Min(Circle(p, new Vector2(-0.76f, 0.02f), 0.11f), Circle(p, new Vector2(0.76f, 0.02f), 0.11f))));
        public static Sprite Bell => Make("Bell", p =>
        {
            float dome = Mathf.Max(Circle(p, new Vector2(0f, 0.12f), 0.5f), -(p.y - 0.12f));
            float skirt = Poly(p, new Vector2(-0.5f, 0.14f), new Vector2(0.5f, 0.14f), new Vector2(0.74f, -0.46f), new Vector2(-0.74f, -0.46f));
            float knob = Circle(p, new Vector2(0f, 0.72f), 0.13f);
            float clapper = Circle(p, new Vector2(0f, -0.62f), 0.15f);
            return Mathf.Min(Mathf.Min(dome, skirt), Mathf.Min(knob, clapper));
        });
        public static Sprite Gem => Make("Gem", p => Poly(p, new Vector2(-0.8f, 0.22f), new Vector2(-0.42f, 0.66f), new Vector2(0.42f, 0.66f), new Vector2(0.8f, 0.22f), new Vector2(0f, -0.82f)));

        /// <summary>The roulette wheel: 37 coloured pockets (WheelOrder, clockwise from the top), wooden bowl, gold turret.</summary>
        public static Sprite Wheel
        {
            get
            {
                if (_wheel != null) return _wheel;
                const int size = 512;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Roulette Wheel", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                float seg = 360f / 37f;
                var gold = new Color(0.95f, 0.75f, 0.32f);
                var wood = new Color(0.32f, 0.16f, 0.07f);
                var woodDark = new Color(0.16f, 0.07f, 0.03f);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    Color c;
                    float edge = 1f;
                    if (r > 0.995f) { c = Color.clear; }
                    else if (r > 0.94f) c = Color.Lerp(woodDark, wood, (r - 0.94f) / 0.06f);
                    else if (r > 0.925f || (r > 0.6f && r < 0.615f)) c = gold;
                    else if (r > 0.6f)
                    {
                        float shifted = ang + seg * 0.5f;
                        int idx = Mathf.FloorToInt(shifted / seg) % 37;
                        float within = shifted - Mathf.Floor(shifted / seg) * seg;
                        c = NumberColor(WheelOrder[idx]);
                        if (within < 0.55f || within > seg - 0.55f) c = gold;
                        if (r < 0.7f) c = Color.Lerp(c, Color.black, 0.35f);   // the pocket floor, a bit darker
                    }
                    else if (r > 0.3f)
                    {
                        float stripe = Mathf.Sin(ang * Mathf.Deg2Rad * 8f) * 0.5f + 0.5f;
                        c = Color.Lerp(wood, woodDark, stripe * 0.5f + (0.6f - r));
                    }
                    else
                    {
                        float k = Mathf.Abs(Mathf.Sin(ang * Mathf.Deg2Rad * 2f));
                        c = Color.Lerp(gold, gold * 0.55f, k * (r / 0.3f));
                        c.a = 1f;
                    }
                    if (r > 0.99f) edge = Mathf.Clamp01((0.995f - r) / 0.005f);
                    c.a *= edge;
                    px[y * size + x] = c;
                }
                tex.SetPixels32(px);
                tex.Apply(true, true);
                _wheel = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _wheel.hideFlags = HideFlags.DontSave;
                return _wheel;
            }
        }
    }
}
