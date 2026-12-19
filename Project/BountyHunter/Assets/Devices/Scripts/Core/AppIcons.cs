using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Devices
{
    /// <summary>Paints the home-screen app icons in code (a coloured tile with a white glyph), so apps need no art.</summary>
    public static class AppIcons
    {
        const int N = 128;
        static readonly Dictionary<(AppGlyph, Color), Sprite> Cache = new Dictionary<(AppGlyph, Color), Sprite>();

        public static Sprite Get(DeviceApp app) => app.CustomIcon != null ? app.CustomIcon : Get(app.Glyph, app.AccentColor);

        public static Sprite Get(AppGlyph glyph, Color tint)
        {
            if (Cache.TryGetValue((glyph, tint), out var s) && s != null) return s;
            s = Paint(glyph, tint);
            Cache[(glyph, tint)] = s;
            return s;
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        sealed class Canvas
        {
            public readonly Color[] Px = new Color[N * N];

            public void Fill(Func<Vector2, float> sdf, Func<Vector2, Color> color)
            {
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = V(x + 0.5f, y + 0.5f);
                    float a = Mathf.Clamp01(0.5f - sdf(p));
                    if (a <= 0f) continue;
                    var c = color(p);
                    a *= c.a;
                    int i = y * N + x;
                    var d = Px[i];
                    float outA = a + d.a * (1f - a);
                    if (outA <= 0f) continue;
                    float k = d.a * (1f - a);
                    Px[i] = new Color((c.r * a + d.r * k) / outA, (c.g * a + d.g * k) / outA, (c.b * a + d.b * k) / outA, outA);
                }
            }

            public void Fill(Func<Vector2, float> sdf, Color c) => Fill(sdf, _ => c);
        }

        /// <summary>Approximate signed distance to a triangle (any winding): negative inside.</summary>
        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f) { var t = b; b = c; c = t; }   // make it counter-clockwise
            float Edge(Vector2 e0, Vector2 e1)
            {
                var e = e1 - e0;
                return Vector2.Dot(p - e0, new Vector2(e.y, -e.x).normalized);   // outward normal of a CCW edge
            }
            return Mathf.Max(Edge(a, b), Mathf.Max(Edge(b, c), Edge(c, a)));
        }

        /// <summary>Five-pointed star (outer / inner radius), point up.</summary>
        static float Star(Vector2 p, Vector2 c, float outer, float inner)
        {
            float d = float.MaxValue;
            for (int k = 0; k < 5; k++)
            {
                float a = (90f + 72f * k) * Mathf.Deg2Rad, l = a + 36f * Mathf.Deg2Rad, r = a - 36f * Mathf.Deg2Rad;
                var tip = c + V(Mathf.Cos(a), Mathf.Sin(a)) * outer;
                var il = c + V(Mathf.Cos(l), Mathf.Sin(l)) * inner;
                var ir = c + V(Mathf.Cos(r), Mathf.Sin(r)) * inner;
                d = Mathf.Min(d, Mathf.Min(Tri(p, tip, il, ir), Tri(p, c, il, ir)));
            }
            return d;
        }

        static Sprite Paint(AppGlyph glyph, Color tint)
        {
            var cv = new Canvas();
            var top = Color.Lerp(tint, Color.white, 0.18f);
            var bottom = Color.Lerp(tint, Color.black, 0.45f);
            // Tile
            cv.Fill(p => SDF.Box(p, V(64, 64), V(60, 60), 0f, 26f), p => Color.Lerp(bottom, top, p.y / N));
            cv.Fill(p => Mathf.Max(SDF.Box(p, V(64, 64), V(60, 60), 0f, 26f), -(p.y - 92f)), new Color(1f, 1f, 1f, 0.08f));
            var ink = new Color(0.97f, 0.99f, 1f);
            var shade = Color.Lerp(tint, Color.black, 0.65f);

            switch (glyph)
            {
                case AppGlyph.Target:
                    cv.Fill(p => SDF.Ring(p, V(64, 64), 34f, 4f), ink);
                    cv.Fill(p => SDF.Ring(p, V(64, 64), 17f, 3f), ink);
                    cv.Fill(p => SDF.Box(p, V(64, 104), V(3f, 10f)), ink);
                    cv.Fill(p => SDF.Box(p, V(64, 24), V(3f, 10f)), ink);
                    cv.Fill(p => SDF.Box(p, V(24, 64), V(10f, 3f)), ink);
                    cv.Fill(p => SDF.Box(p, V(104, 64), V(10f, 3f)), ink);
                    cv.Fill(p => SDF.Circle(p, V(64, 64), 5f), ink);
                    break;

                case AppGlyph.Bank:
                    cv.Fill(p => SDF.Box(p, V(64, 30), V(40, 5f), 0f, 1f), ink);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 37 + i * 18;
                        cv.Fill(p => SDF.Box(p, V(x, 55), V(5f, 20f), 0f, 1f), ink);
                    }
                    cv.Fill(p => SDF.Box(p, V(64, 79), V(40, 4f)), ink);
                    cv.Fill(p => Tri(p, V(20, 85), V(108, 85), V(64, 108)), ink);
                    break;

                case AppGlyph.Notes:
                    cv.Fill(p => SDF.Box(p, V(64, 64), V(32, 42), 0f, 5f), ink);
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 84 - i * 14;
                        cv.Fill(p => SDF.Box(p, V(i == 3 ? 56 : 64, y), V(i == 3 ? 14 : 22, 2.6f), 0f, 1.3f), shade);
                    }
                    break;

                case AppGlyph.Radar:
                    cv.Fill(p => SDF.Ring(p, V(64, 64), 40f, 3f), ink);
                    cv.Fill(p => SDF.Ring(p, V(64, 64), 24f, 2.2f), ink.Alpha(0.8f));
                    cv.Fill(p => Mathf.Max(SDF.Circle(p, V(64, 64), 40f), Tri(p, V(64, 64), V(108, 96), V(110, 64))), ink.Alpha(0.45f));
                    cv.Fill(p => SDF.Circle(p, V(86, 82), 5f), new Color(1f, 0.3f, 0.35f));
                    cv.Fill(p => SDF.Circle(p, V(64, 64), 4f), ink);
                    break;

                case AppGlyph.Mail:
                    cv.Fill(p => SDF.Box(p, V(64, 62), V(40, 28), 0f, 5f), ink);
                    cv.Fill(p => SDF.Capsule(p, V(30, 86), V(64, 60), 2.6f), shade);
                    cv.Fill(p => SDF.Capsule(p, V(64, 60), V(98, 86), 2.6f), shade);
                    break;

                case AppGlyph.Gear:
                    cv.Fill(p =>
                    {
                        float d = SDF.Circle(p, V(64, 64), 30f);
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * 45f;
                            d = SDF.Union(d, SDF.Box(p, V(64, 64) + SDF.Rotate(V(0, 36), a), V(8, 8), a, 2f));
                        }
                        return SDF.Subtract(d, SDF.Circle(p, V(64, 64), 12f));
                    }, ink);
                    break;

                case AppGlyph.Map:
                    cv.Fill(p => SDF.Box(p, V(64, 64), V(40, 34), 0f, 3f), ink);
                    cv.Fill(p => SDF.Box(p, V(51, 64), V(1.6f, 34f)), shade);
                    cv.Fill(p => SDF.Box(p, V(77, 64), V(1.6f, 34f)), shade);
                    cv.Fill(p => SDF.Circle(p, V(64, 70), 9f), new Color(1f, 0.3f, 0.35f));
                    cv.Fill(p => Tri(p, V(56, 66), V(72, 66), V(64, 50)), new Color(1f, 0.3f, 0.35f));
                    break;

                case AppGlyph.Chat:
                    cv.Fill(p => SDF.Box(p, V(64, 70), V(40, 26), 0f, 12f), ink);
                    cv.Fill(p => Tri(p, V(40, 50), V(58, 50), V(36, 32)), ink);
                    for (int i = 0; i < 3; i++) { float x = 48 + i * 16; cv.Fill(p => SDF.Circle(p, V(x, 70), 5f), shade); }
                    break;

                case AppGlyph.Shop:
                    cv.Fill(p => SDF.Box(p, V(64, 54), V(36, 30), 0f, 5f), ink);
                    cv.Fill(p => SDF.Intersect(SDF.Ring(p, V(64, 84), 16f, 3.5f), 84f - p.y), ink);
                    break;

                case AppGlyph.Shield:
                    // Police badge: a shield with a star.
                    cv.Fill(p => SDF.Union(SDF.Box(p, V(64, 82), V(34, 22), 0f, 6f), Tri(p, V(30, 74), V(98, 74), V(64, 18))), ink);
                    cv.Fill(p => Star(p, V(64, 70), 21f, 9f), shade);
                    cv.Fill(p => SDF.Box(p, V(64, 100), V(22, 2.2f), 0f, 1f), shade.Alpha(0.7f));
                    break;

                case AppGlyph.Phone:
                    // Handset.
                    cv.Fill(p => SDF.Intersect(SDF.Ring(p, V(76, 52), 40f, 7f), SDF.Box(p, V(46, 52), V(32, 40))), ink);
                    cv.Fill(p => SDF.Box(p, V(55, 91), V(13, 8), -38f, 5f), ink);
                    cv.Fill(p => SDF.Box(p, V(55, 13) + V(0, 8), V(13, 8), 38f, 5f), ink);
                    for (int i = 0; i < 3; i++) { float r = 12 + i * 9; cv.Fill(p => SDF.Intersect(SDF.Ring(p, V(70, 70), r, 2.2f), SDF.Box(p, V(90, 90), V(20, 20))), ink.Alpha(0.85f)); }
                    break;

                case AppGlyph.Medical:
                    cv.Fill(p => SDF.Union(SDF.Box(p, V(64, 64), V(12, 36), 0f, 3f), SDF.Box(p, V(64, 64), V(36, 12), 0f, 3f)), ink);
                    break;

                case AppGlyph.Car:
                    cv.Fill(p => SDF.Box(p, V(64, 56), V(42, 13), 0f, 6f), ink);
                    cv.Fill(p => SDF.Box(p, V(62, 76), V(25, 12), 0f, 7f), ink);
                    cv.Fill(p => SDF.Box(p, V(62, 76), V(19, 6), 0f, 3f), shade);
                    cv.Fill(p => SDF.Circle(p, V(40, 42), 10f), shade);
                    cv.Fill(p => SDF.Circle(p, V(88, 42), 10f), shade);
                    cv.Fill(p => SDF.Circle(p, V(40, 42), 5f), ink);
                    cv.Fill(p => SDF.Circle(p, V(88, 42), 5f), ink);
                    break;

                case AppGlyph.Music:
                    cv.Fill(p => SDF.Circle(p, V(48, 38), 13f), ink);
                    cv.Fill(p => SDF.Circle(p, V(88, 48), 13f), ink);
                    cv.Fill(p => SDF.Box(p, V(58, 68), V(3.5f, 30)), ink);
                    cv.Fill(p => SDF.Box(p, V(98, 78), V(3.5f, 30)), ink);
                    cv.Fill(p => SDF.Box(p, V(78, 99), V(23, 6), -14f), ink);
                    break;

                case AppGlyph.Camera:
                    cv.Fill(p => SDF.Box(p, V(64, 58), V(42, 28), 0f, 7f), ink);
                    cv.Fill(p => SDF.Box(p, V(50, 90), V(12, 6), 0f, 2f), ink);
                    cv.Fill(p => SDF.Circle(p, V(64, 57), 17f), shade);
                    cv.Fill(p => SDF.Ring(p, V(64, 57), 10f, 2.5f), ink.Alpha(0.85f));
                    break;

                default:
                    for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        float x = 40 + i * 24, y = 40 + j * 24;
                        cv.Fill(p => SDF.Box(p, V(x, y), V(8, 8), 0f, 3f), ink);
                    }
                    break;
            }

            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                name = "AppIcon_" + glyph, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(cv.Px);
            tex.Apply(true, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
