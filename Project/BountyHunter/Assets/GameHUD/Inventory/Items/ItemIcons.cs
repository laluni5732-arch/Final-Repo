using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Paints outlined, shaded item icons in code (signed-distance shapes) so items work without any art.
    /// Assign <see cref="ItemDefinition.icon"/> to use your own sprite instead.
    /// </summary>
    public static class ItemIcons
    {
        const int N = 96;
        static readonly Dictionary<(ItemIconShape, Color), Sprite> Cache = new Dictionary<(ItemIconShape, Color), Sprite>();

        public static Sprite Get(ItemDefinition def) => def == null ? null : Get(def.iconShape, def.iconTint);

        public static Sprite Get(ItemIconShape shape, Color tint)
        {
            if (Cache.TryGetValue((shape, tint), out var s) && s != null) return s;
            s = Paint(shape, tint);
            Cache[(shape, tint)] = s;
            return s;
        }

        // ------------------------------------------------------------------ painter

        sealed class Painter
        {
            public readonly Color[] Px = new Color[N * N];
            static readonly Color Ink = new Color(0.02f, 0.03f, 0.05f, 1f);

            /// <summary>Draws a shape with a dark outline and a top-lit vertical gradient.</summary>
            public void Draw(Func<Vector2, float> sdf, Color fill, float outline = 2.2f, float shade = 0.28f)
            {
                for (int y = 0; y < N; y++)
                {
                    float lit = 1f + shade * ((y / (float)N) - 0.5f) * 2f;
                    var f = new Color(fill.r * lit, fill.g * lit, fill.b * lit, fill.a);
                    for (int x = 0; x < N; x++)
                    {
                        float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                        float co = outline > 0f ? Mathf.Clamp01(0.5f - (d - outline)) : 0f;
                        float cf = Mathf.Clamp01(0.5f - d);
                        if (co <= 0f && cf <= 0f) continue;
                        int i = y * N + x;
                        var c = Px[i];
                        if (co > 0f) c = Over(c, Ink, co);
                        if (cf > 0f) c = Over(c, f, cf * f.a);
                        Px[i] = c;
                    }
                }
            }

            static Color Over(Color dst, Color src, float a)
            {
                float outA = a + dst.a * (1f - a);
                if (outA <= 0f) return Color.clear;
                float k = dst.a * (1f - a);
                return new Color((src.r * a + dst.r * k) / outA, (src.g * a + dst.g * k) / outA, (src.b * a + dst.b * k) / outA, outA);
            }
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static readonly Color Dark = new Color(0.17f, 0.19f, 0.23f);
        static readonly Color Mid = new Color(0.36f, 0.39f, 0.45f);
        static readonly Color Light = new Color(0.66f, 0.7f, 0.76f);
        static readonly Color Brass = new Color(0.86f, 0.66f, 0.3f);
        static readonly Color Copper = new Color(0.78f, 0.46f, 0.3f);

        static Sprite Paint(ItemIconShape shape, Color tint)
        {
            var c = new Painter();
            var tintDark = Color.Lerp(tint, Color.black, 0.35f);
            switch (shape)
            {
                case ItemIconShape.Pistol:
                    c.Draw(p => SDF.Box(p, V(34, 33), V(8.5f, 16f), 16f, 3f), Dark);
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(50, 46), 8f, 2f), p.y - 47f), Dark);
                    c.Draw(p => SDF.Box(p, V(50, 52), V(25, 6), 0f, 2f), Mid);
                    c.Draw(p => SDF.Box(p, V(54, 62), V(31, 9), 0f, 3f), Light);
                    c.Draw(p => SDF.Box(p, V(52, 62), V(24, 2), 0f, 1f), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(86, 62), V(2.5f, 5f)), Dark, 1.5f);
                    break;

                case ItemIconShape.SMG:
                    c.Draw(p => SDF.Box(p, V(15, 57), V(10, 7), 0f, 2f), Dark);
                    c.Draw(p => SDF.Box(p, V(54, 33), V(6, 15), -8f, 2f), Dark);
                    c.Draw(p => SDF.Box(p, V(32, 39), V(6, 11), 15f, 2f), Dark);
                    c.Draw(p => SDF.Box(p, V(80, 59), V(10, 3.5f)), Mid);
                    c.Draw(p => SDF.Box(p, V(47, 58), V(24, 11), 0f, 3f), Light);
                    c.Draw(p => SDF.Box(p, V(47, 71), V(17, 2.5f)), Dark, 1.5f);
                    c.Draw(p => SDF.Box(p, V(47, 57), V(18, 2.2f), 0f, 1f), tint, 0f, 0f);
                    break;

                case ItemIconShape.Shotgun:
                    c.Draw(p => SDF.Box(p, V(14, 50), V(11, 8), 8f, 3f), Dark);
                    c.Draw(p => SDF.Box(p, V(30, 41), V(5, 9), 15f, 2f), Dark);
                    c.Draw(p => SDF.Box(p, V(66, 62), V(27, 4.2f), 0f, 1.5f), Light);
                    c.Draw(p => SDF.Box(p, V(64, 52), V(23, 4), 0f, 1.5f), Mid);
                    c.Draw(p => SDF.Box(p, V(36, 56), V(14, 10), 0f, 2.5f), Mid);
                    c.Draw(p => SDF.Box(p, V(62, 52), V(10, 6.5f), 0f, 2.5f), tintDark);
                    c.Draw(p => SDF.Box(p, V(36, 58), V(9, 1.8f), 0f, 1f), tint, 0f, 0f);
                    break;

                case ItemIconShape.Blade:
                    c.Draw(p => SDF.Capsule(p, V(36, 36), V(82, 82), 5.5f), Light, 2.2f, 0.4f);
                    c.Draw(p => SDF.Capsule(p, V(39, 39), V(80, 80), 1.6f), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(31, 31), V(13, 3.5f), -45f, 1.5f), tintDark);
                    c.Draw(p => SDF.Capsule(p, V(14, 14), V(27, 27), 5f), Dark);
                    c.Draw(p => SDF.Circle(p, V(12, 12), 4.5f), tint, 1.8f);
                    break;

                case ItemIconShape.Medkit:
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(48, 68), 11f, 3f), 66f - p.y), Dark);
                    c.Draw(p => SDF.Box(p, V(48, 44), V(34, 24), 0f, 7f), new Color(0.9f, 0.92f, 0.95f));
                    c.Draw(p => SDF.Union(SDF.Box(p, V(48, 44), V(5.5f, 15f), 0f, 1.5f), SDF.Box(p, V(48, 44), V(15f, 5.5f), 0f, 1.5f)), tint, 0f, 0.1f);
                    break;

                case ItemIconShape.Stim:
                    c.Draw(p => SDF.Capsule(p, V(68, 68), V(86, 86), 1.5f), Light, 1.4f);
                    c.Draw(p => SDF.Capsule(p, V(14, 14), V(24, 24), 6f), Dark);
                    c.Draw(p => SDF.Capsule(p, V(26, 26), V(62, 62), 11f), new Color(0.75f, 0.85f, 0.95f, 0.95f), 2.2f, 0.4f);
                    c.Draw(p => SDF.Capsule(p, V(31, 31), V(57, 57), 6.5f), tint, 0f, 0.3f);
                    c.Draw(p => SDF.Box(p, V(65, 65), V(12, 4), -45f, 1.5f), Dark);
                    break;

                case ItemIconShape.Rounds:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 30 + i * 18;
                        c.Draw(p => SDF.Capsule(p, V(x, 52), V(x, 64), 6.5f), Copper);
                        c.Draw(p => SDF.Box(p, V(x, 37), V(7, 17), 0f, 1.5f), Brass);
                        c.Draw(p => SDF.Box(p, V(x, 21), V(8, 2.5f), 0f, 1f), Color.Lerp(Brass, Color.black, 0.3f), 1.5f);
                        c.Draw(p => SDF.Box(p, V(x, 42), V(7, 1.6f)), tint, 0f, 0f);
                    }
                    break;

                case ItemIconShape.Shells:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 26 + i * 22;
                        c.Draw(p => SDF.Box(p, V(x, 54), V(9, 24), 0f, 2.5f), tint);
                        c.Draw(p => SDF.Box(p, V(x, 25), V(10, 7), 0f, 1.5f), Brass);
                        c.Draw(p => SDF.Box(p, V(x, 76), V(6, 1.2f)), tintDark, 0f, 0f);
                    }
                    break;

                case ItemIconShape.Backpack:
                    var dark = Color.Lerp(tint, Color.black, 0.45f);
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(48, 80), 8f, 2.5f), 78f - p.y), Dark);
                    c.Draw(p => SDF.Box(p, V(20, 40), V(6, 14), 0f, 3f), dark);
                    c.Draw(p => SDF.Box(p, V(76, 40), V(6, 14), 0f, 3f), dark);
                    c.Draw(p => SDF.Box(p, V(48, 46), V(28, 32), 0f, 12f), Color.Lerp(tint, Color.black, 0.15f));
                    c.Draw(p => SDF.Box(p, V(48, 66), V(28, 12), 0f, 10f), tintDark);
                    c.Draw(p => SDF.Box(p, V(48, 30), V(18, 12), 0f, 5f), dark);
                    c.Draw(p => SDF.Box(p, V(48, 56), V(4, 5), 0f, 1f), Light, 1.5f);
                    break;

                case ItemIconShape.Shard:
                    c.Draw(p => SDF.Intersect(SDF.Box(p, V(48, 48), V(18, 34)), SDF.Box(p, V(48, 48), V(30, 30), 45f)), tint, 2.2f, 0.45f);
                    c.Draw(p => SDF.Box(p, V(48, 48), V(3, 20), 0f, 1.5f), Color.Lerp(tint, Color.white, 0.6f), 0f, 0f);
                    break;

                case ItemIconShape.Gear:
                    c.Draw(p =>
                    {
                        float d = SDF.Circle(p, V(48, 48), 24f);
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * 45f;
                            var dir = SDF.Rotate(V(0, 28), a);
                            d = SDF.Union(d, SDF.Box(p, V(48, 48) + dir, V(6, 6), a, 1.5f));
                        }
                        return SDF.Subtract(d, SDF.Circle(p, V(48, 48), 9f));
                    }, Mid, 2.2f, 0.35f);
                    c.Draw(p => SDF.Ring(p, V(48, 48), 15f, 1.6f), tint, 0f, 0f);
                    break;

                case ItemIconShape.Tablet:
                    c.Draw(p => SDF.Box(p, V(48, 48), V(40, 28), 0f, 6f), Dark);
                    c.Draw(p => SDF.Box(p, V(50, 48), V(32, 21), 0f, 2.5f), Color.Lerp(tint, Color.black, 0.62f), 0f, 0.5f);
                    c.Draw(p => SDF.Ring(p, V(58, 48), 9f, 1.6f), tint, 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(58, 48), 2.4f), Color.Lerp(tint, Color.white, 0.5f), 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(33, 58), V(9, 1.8f), 0f, 0.8f), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(31, 51), V(7, 1.8f), 0f, 0.8f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(32, 44), V(8, 1.8f), 0f, 0.8f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(13, 48), 2f), Mid, 0f, 0f);
                    break;

                case ItemIconShape.Tag:
                    c.Draw(p => SDF.Ring(p, V(48, 81), 7f, 2f), Light, 1.6f);
                    c.Draw(p => SDF.Subtract(SDF.Box(p, V(48, 44), V(22, 30), 0f, 10f), SDF.Circle(p, V(48, 66), 4f)), Mid, 2.2f, 0.4f);
                    c.Draw(p => SDF.Box(p, V(48, 38), V(14, 13), 0f, 3f), tintDark);
                    c.Draw(p => SDF.Box(p, V(48, 44), V(9, 1.4f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(48, 38), V(9, 1.4f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(48, 32), V(9, 1.4f)), tint, 0f, 0f);
                    break;

                case ItemIconShape.Rifle:
                    c.Draw(p => SDF.Box(p, V(11, 53), V(8, 9), 0f, 2.5f), Dark);                        // stock
                    c.Draw(p => SDF.Box(p, V(22, 57), V(6, 2.5f)), Mid);                                  // buffer tube
                    c.Draw(p => SDF.Box(p, V(31, 41), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Box(p, V(46, 38), V(4.5f, 11), -8f, 1.5f), Dark);                    // magazine
                    c.Draw(p => SDF.Box(p, V(40, 55), V(13, 7), 0f, 2f), Light);                          // receiver
                    c.Draw(p => SDF.Box(p, V(66, 56), V(14, 5.5f), 0f, 2f), Mid);                         // handguard
                    c.Draw(p => SDF.Box(p, V(66, 56), V(10, 1.4f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(87, 56), V(7, 1.8f)), Dark, 1.5f);                           // barrel
                    c.Draw(p => SDF.Box(p, V(54, 63.5f), V(26, 1.6f)), Dark, 1.2f);                       // rail
                    c.Draw(p => SDF.Box(p, V(42, 69), V(5.5f, 4.5f), 0f, 1.5f), Dark);                    // red dot
                    c.Draw(p => SDF.Circle(p, V(42, 69.5f), 1.6f), new Color(1f, 0.2f, 0.15f), 0f, 0f);
                    break;

                case ItemIconShape.Marksman:
                    c.Draw(p => SDF.Box(p, V(9, 52), V(7, 9), 0f, 2.5f), Dark);                          // stock
                    c.Draw(p => SDF.Box(p, V(12, 62), V(5, 2.5f), 0f, 1f), tintDark);                     // cheek riser
                    c.Draw(p => SDF.Box(p, V(26, 40), V(4f, 8), 14f, 2f), Dark);                         // grip
                    c.Draw(p => SDF.Box(p, V(39, 43), V(4.5f, 6), 0f, 1.5f), Dark);                      // short magazine
                    c.Draw(p => SDF.Box(p, V(33, 53), V(13, 6.5f), 0f, 2f), Light);                       // receiver
                    c.Draw(p => SDF.Box(p, V(57, 54), V(12, 5f), 0f, 2f), Mid);                           // handguard
                    c.Draw(p => SDF.Box(p, V(76, 54), V(8, 1.6f)), Dark, 1.5f);                           // barrel
                    c.Draw(p => SDF.Box(p, V(88, 54), V(6, 3.6f), 0f, 1.2f), Mid);                        // suppressor
                    c.Draw(p => SDF.Box(p, V(88, 54), V(1f, 3.6f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(33, 62.5f), V(4, 3f)), Dark, 1f);                            // rings
                    c.Draw(p => SDF.Box(p, V(51, 62.5f), V(4, 3f)), Dark, 1f);
                    c.Draw(p => SDF.Capsule(p, V(28, 68), V(56, 68), 3.6f), Light, 2f, 0.4f);            // scope tube
                    c.Draw(p => SDF.Box(p, V(60, 68), V(5, 5.6f), 0f, 1.5f), Light);                      // objective bell
                    c.Draw(p => SDF.Box(p, V(23, 68), V(4, 5f), 0f, 1.5f), Mid);                          // ocular
                    c.Draw(p => SDF.Box(p, V(42, 74), V(2.5f, 2.5f), 0f, 0.8f), Mid, 1.2f);              // turret
                    c.Draw(p => SDF.Box(p, V(64.5f, 68), V(0.8f, 4.5f)), tint, 0f, 0f);
                    break;

                // ---- trinkets
                case ItemIconShape.TeddyBear:
                {
                    var fur = tint;
                    var furDark = Color.Lerp(tint, Color.black, 0.3f);
                    var tan = Color.Lerp(tint, new Color(1f, 0.92f, 0.78f), 0.55f);
                    c.Draw(p => SDF.Circle(p, V(29, 78), 10f), furDark);                              // ears
                    c.Draw(p => SDF.Circle(p, V(67, 78), 10f), furDark);
                    c.Draw(p => SDF.Circle(p, V(29, 78), 4.5f), tan, 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(67, 78), 4.5f), tan, 0f, 0f);
                    c.Draw(p => SDF.Capsule(p, V(27, 40), V(17, 27), 7f), furDark);                    // arms
                    c.Draw(p => SDF.Capsule(p, V(69, 40), V(79, 27), 7f), furDark);
                    c.Draw(p => SDF.Circle(p, V(33, 13), 9f), furDark);                                // feet
                    c.Draw(p => SDF.Circle(p, V(63, 13), 9f), furDark);
                    c.Draw(p => SDF.Box(p, V(48, 31), V(20, 19), 0f, 17f), fur);                       // body
                    c.Draw(p => SDF.Circle(p, V(48, 29), 10f), tan, 0f, 0.1f);                         // belly
                    c.Draw(p => SDF.Circle(p, V(48, 64), 20f), fur);                                   // head
                    c.Draw(p => SDF.Box(p, V(48, 57), V(9, 6.5f), 0f, 6f), tan, 0f, 0.1f);            // muzzle
                    c.Draw(p => SDF.Box(p, V(48, 60), V(3.2f, 2.2f), 0f, 2f), Color.black, 0f, 0f);  // nose
                    c.Draw(p => SDF.Circle(p, V(40, 68), 2.6f), Color.black, 0f, 0f);                 // eyes
                    c.Draw(p => SDF.Box(p, V(56, 68), V(2.6f, 2.6f), 0f, 0.6f), new Color(0.3f, 0.6f, 0.95f), 0.8f, 0f);   // button eye
                    c.Draw(p => SDF.Box(p, V(48, 45), V(9, 3), 0f, 1.5f), new Color(0.95f, 0.25f, 0.35f), 1.4f);           // bow
                    break;
                }

                case ItemIconShape.Locket:
                {
                    System.Func<Vector2, float> heart = p => SDF.Union(SDF.Union(SDF.Circle(p, V(37, 52), 14f), SDF.Circle(p, V(59, 52), 14f)),
                        SDF.Box(p, V(48, 40), V(15.5f, 15.5f), 45f, 2f));
                    c.Draw(p => SDF.Ring(p, V(48, 74), 6f, 1.6f), Light, 1.4f);                        // bail
                    c.Draw(p => SDF.Capsule(p, V(42, 79), V(22, 92), 1.2f), Mid, 1f);                  // chain
                    c.Draw(p => SDF.Capsule(p, V(54, 79), V(74, 92), 1.2f), Mid, 1f);
                    c.Draw(heart, tint, 2.4f, 0.4f);
                    c.Draw(p => SDF.Circle(p, V(38, 57), 4f), Color.Lerp(tint, Color.white, 0.7f), 0f, 0f);   // shine
                    var beat = Color.Lerp(tint, Color.white, 0.85f);
                    c.Draw(p => SDF.Intersect(SDF.Union(SDF.Union(SDF.Capsule(p, V(26, 46), V(38, 46), 1.4f), SDF.Capsule(p, V(38, 46), V(43, 56), 1.4f)),
                        SDF.Union(SDF.Union(SDF.Capsule(p, V(43, 56), V(49, 34), 1.4f), SDF.Capsule(p, V(49, 34), V(54, 46), 1.4f)),
                            SDF.Capsule(p, V(54, 46), V(70, 46), 1.4f))), heart(p)), beat, 0f, 0f);
                    break;
                }

                case ItemIconShape.Dice:
                {
                    var face = new Color(0.94f, 0.94f, 0.96f);
                    c.Draw(p => SDF.Box(p, V(34, 36), V(19, 19), -14f, 5f), Color.Lerp(face, Color.black, 0.12f));
                    foreach (var o in new[] { V(-8, 8), V(8, -8), V(0, 0) })
                    {
                        var at = V(34, 36) + SDF.Rotate(o, -14f);
                        c.Draw(p => SDF.Circle(p, at, 3.2f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
                    }
                    c.Draw(p => SDF.Box(p, V(60, 58), V(21, 21), 12f, 5.5f), face);
                    foreach (var o in new[] { V(-9, 9), V(9, 9), V(-9, -9), V(9, -9), V(0, 0) })
                    {
                        var at = V(60, 58) + SDF.Rotate(o, 12f);
                        c.Draw(p => SDF.Circle(p, at, 3.6f), tint, 0f, 0f);
                    }
                    break;
                }

                case ItemIconShape.Keychain:
                    c.Draw(p => SDF.Ring(p, V(20, 76), 10f, 2.2f), Light, 1.6f);                       // key ring
                    c.Draw(p => SDF.Capsule(p, V(27, 68), V(34, 52), 1.8f), Mid, 1.2f);
                    c.Draw(p => SDF.Box(p, V(54, 26), V(34, 5), 0f, 3f), new Color(0.92f, 0.93f, 0.95f));   // sole
                    c.Draw(p => SDF.Union(SDF.Box(p, V(42, 42), V(22, 13), 0f, 9f), SDF.Capsule(p, V(58, 35), V(82, 33), 8f)), tint);
                    c.Draw(p => SDF.Box(p, V(28, 52), V(8, 5), 0f, 3f), Color.Lerp(tint, Color.black, 0.3f));   // collar
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 46 + i * 7;
                        c.Draw(p => SDF.Box(p, V(x, 45 - i * 2.5f), V(1.4f, 4.5f), 30f, 0.7f), Color.white, 0f, 0f);   // laces
                    }
                    c.Draw(p => SDF.Capsule(p, V(36, 33), V(76, 31), 1.3f), Color.Lerp(tint, Color.white, 0.6f), 0f, 0f);   // stripe
                    break;

                case ItemIconShape.Shield:
                {
                    System.Func<Vector2, float, float> shield = (p, k) => SDF.Union(SDF.Box(p, V(48, 58), V(28 * k, 22 * k), 0f, 5f * k),
                        SDF.Box(p, V(48, 40 + 6 * (1 - k)), V(21 * k, 21 * k), 45f, 3f * k));
                    c.Draw(p => shield(p, 1f), Mid, 2.4f, 0.35f);
                    c.Draw(p => shield(p, 0.78f), tintDark, 0f, 0.3f);
                    for (int i = -2; i <= 2; i++)                                                         // weave
                    {
                        float x = 48 + i * 8;
                        c.Draw(p => SDF.Intersect(SDF.Box(p, V(x, 50), V(1.2f, 30)), shield(p, 0.78f)), Color.Lerp(tint, Color.black, 0.55f), 0f, 0f);
                    }
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(48, 50), 30f, 1.1f), shield(p, 0.9f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Union(SDF.Box(p, V(48, 54), V(3, 10), 0f, 1f), SDF.Box(p, V(48, 56), V(10, 3), 0f, 1f)), tint, 1.4f, 0.1f);
                    break;
                }

                case ItemIconShape.Knuckles:
                {
                    var brass = Color.Lerp(Brass, tint, 0.25f);
                    c.Draw(p => SDF.Box(p, V(48, 34), V(30, 9), 0f, 9f), Color.Lerp(brass, Color.black, 0.15f), 2.2f, 0.4f);   // palm bar
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 24 + i * 16;
                        c.Draw(p => SDF.Ring(p, V(x, 58), 8f, 3.6f), brass, 2.2f, 0.4f);
                    }
                    c.Draw(p => SDF.Box(p, V(48, 34), V(20, 1.6f)), Color.Lerp(brass, Color.white, 0.5f), 0f, 0f);
                    c.Draw(p => SDF.Ring(p, V(80, 22), 6f, 1.5f), Light, 1.2f);                         // charm loop
                    break;
                }

                case ItemIconShape.WindUp:
                {
                    var body = Color.Lerp(Light, tint, 0.25f);
                    c.Draw(p => SDF.Capsule(p, V(14, 26), V(6, 40), 1.6f), Mid, 1.2f);                 // tail
                    c.Draw(p => SDF.Circle(p, V(34, 22), 5f), Dark);                                   // wheels
                    c.Draw(p => SDF.Circle(p, V(60, 22), 5f), Dark);
                    c.Draw(p => SDF.Intersect(SDF.Box(p, V(46, 40), V(32, 22), 0f, 21f), 24f - p.y), body, 2.2f, 0.45f);   // body
                    c.Draw(p => SDF.Circle(p, V(64, 52), 8.5f), Color.Lerp(body, Color.black, 0.15f)); // ear
                    c.Draw(p => SDF.Circle(p, V(64, 52), 4f), new Color(1f, 0.6f, 0.7f), 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(70, 38), 2.4f), Color.black, 0f, 0f);                 // eye
                    c.Draw(p => SDF.Circle(p, V(79, 28), 2.8f), new Color(1f, 0.5f, 0.6f), 1.2f);     // nose
                    c.Draw(p => SDF.Box(p, V(42, 36), V(2.2f, 11), 0f, 1f), tint, 0f, 0f);             // stripe
                    c.Draw(p => SDF.Capsule(p, V(30, 58), V(26, 70), 2.4f), Brass, 1.4f);              // winding key
                    c.Draw(p => SDF.Union(SDF.Circle(p, V(19, 75), 6.5f), SDF.Circle(p, V(33, 75), 6.5f)), Brass, 1.8f, 0.4f);
                    break;
                }

                case ItemIconShape.Coin:
                {
                    var gold = Color.Lerp(Brass, tint, 0.4f);
                    c.Draw(p => SDF.Circle(p, V(48, 48), 31f), Color.Lerp(gold, Color.black, 0.2f), 2.4f, 0.4f);
                    c.Draw(p => SDF.Circle(p, V(48, 48), 25f), gold, 0f, 0.45f);
                    c.Draw(p => SDF.Ring(p, V(48, 48), 21f, 1.2f), Color.Lerp(gold, Color.black, 0.3f), 0f, 0f);
                    // A dollar sign: an S of two arcs and a bar.
                    var mark = Color.Lerp(gold, Color.black, 0.45f);
                    c.Draw(p => SDF.Union(SDF.Union(
                            SDF.Subtract(SDF.Ring(p, V(48, 55), 7f, 2.4f), SDF.Box(p, V(58, 45), V(10, 10))),     // top of the S
                            SDF.Subtract(SDF.Ring(p, V(48, 41), 7f, 2.4f), SDF.Box(p, V(38, 51), V(10, 10)))),    // bottom of the S
                        SDF.Box(p, V(48, 48), V(1.6f, 17))), mark, 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(38, 60), 3.5f), Color.Lerp(gold, Color.white, 0.7f), 0f, 0f);
                    break;
                }

                case ItemIconShape.BeerCase:
                {
                    var bottle = new Color(0.32f, 0.2f, 0.08f);
                    var card = new Color(0.74f, 0.56f, 0.32f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 25 + i * 15.3f;
                        c.Draw(p => SDF.Box(p, V(x, 74), V(3.6f, 9), 0f, 1.5f), bottle, 1.8f, 0.4f);
                        c.Draw(p => SDF.Box(p, V(x, 84), V(4.6f, 2f), 0f, 0.8f), tint, 1.4f);
                    }
                    c.Draw(p => SDF.Box(p, V(48, 40), V(38, 26), 0f, 3f), card, 2.2f, 0.3f);
                    c.Draw(p => SDF.Box(p, V(48, 58), V(10, 3), 0f, 3f), Color.Lerp(card, Color.black, 0.6f), 0f, 0f);   // handle hole
                    c.Draw(p => SDF.Box(p, V(48, 36), V(38, 9), 0f, 0f), tint, 0f, 0.1f);                                 // label band
                    c.Draw(p => SDF.Box(p, V(48, 36), V(19, 2.2f), 0f, 1f), Color.Lerp(tint, Color.white, 0.75f), 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(48, 22), V(30, 1.2f)), Color.Lerp(card, Color.black, 0.3f), 0f, 0f);
                    break;
                }

                case ItemIconShape.Tie:
                {
                    var cloth = tint;
                    var shade = Color.Lerp(tint, Color.black, 0.35f);
                    var burnt = new Color(0.06f, 0.05f, 0.05f);
                    c.Draw(p => SDF.Capsule(p, V(40, 84), V(27, 92), 2.2f), shade, 1f);                                   // collar loop
                    c.Draw(p => SDF.Capsule(p, V(56, 84), V(69, 92), 2.2f), shade, 1f);
                    c.Draw(p => SDF.Union(SDF.Box(p, V(48, 50), V(10.5f, 22f), 0f, 3f), SDF.Box(p, V(48, 30), V(10f, 10f), 45f, 2f)), cloth);   // blade
                    c.Draw(p => SDF.Box(p, V(48, 76), V(8f, 6.5f), 0f, 2.5f), shade);                                      // knot
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 58 - i * 10f;
                        c.Draw(p => SDF.Box(p, V(48, y), V(9f, 1.1f), -32f, 0.5f), Color.Lerp(tint, Color.white, 0.3f), 0f, 0f);   // stripes
                    }
                    c.Draw(p => SDF.Union(SDF.Circle(p, V(56, 24), 11f), SDF.Union(SDF.Circle(p, V(42, 20), 8f), SDF.Circle(p, V(60, 36), 6f))), burnt, 0f, 0.1f);   // burnt away
                    c.Draw(p => SDF.Circle(p, V(46, 27), 1.6f), new Color(1f, 0.55f, 0.15f), 0f, 0f);                    // embers
                    c.Draw(p => SDF.Circle(p, V(54, 33), 1.2f), new Color(1f, 0.45f, 0.1f), 0f, 0f);
                    break;
                }

                case ItemIconShape.Chip:
                {
                    var board = new Color(0.08f, 0.16f, 0.14f);
                    var gold = new Color(0.92f, 0.72f, 0.3f);
                    c.Draw(p => SDF.Box(p, V(48, 46), V(24, 34), 0f, 3f), board, 2.2f, 0.35f);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 31 + i * 6.8f;
                        c.Draw(p => SDF.Box(p, V(x, 76), V(2.2f, 5f), 0f, 0.6f), gold, 1.2f);
                    }
                    c.Draw(p => SDF.Box(p, V(48, 44), V(11, 11), 0f, 1.5f), Mid, 1.4f);
                    c.Draw(p => SDF.Box(p, V(48, 44), V(6, 6), 0f, 1f), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(48, 20), V(15, 1.6f), 0f, 0.8f), tint, 0f, 0f);
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 36 + i * 8f;
                        c.Draw(p => SDF.Box(p, V(30, y), V(4f, 0.9f)), Color.Lerp(tint, Color.black, 0.3f), 0f, 0f);
                        c.Draw(p => SDF.Box(p, V(66, y), V(4f, 0.9f)), Color.Lerp(tint, Color.black, 0.3f), 0f, 0f);
                    }
                    break;
                }

                // ---- gun-shop weapons
                case ItemIconShape.HandCannon:
                    c.Draw(p => SDF.Box(p, V(28, 33), V(9f, 17f), 16f, 3f), Dark);                       // grip
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(46, 45), 8f, 2f), p.y - 46f), Dark);        // guard
                    c.Draw(p => SDF.Box(p, V(48, 51), V(25, 6), 0f, 2f), Mid);                           // frame
                    c.Draw(p => SDF.Box(p, V(50, 62), V(30, 10), 0f, 3f), Light);                         // slide
                    c.Draw(p => SDF.Box(p, V(86, 61), V(6, 8.5f), 0f, 2f), Mid);                           // compensator
                    c.Draw(p => SDF.Box(p, V(86, 68), V(3.5f, 1.2f)), Dark, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(50, 61), V(22, 1.8f), 0f, 1f), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(50, 73.5f), V(26, 1.6f)), Dark, 1f);                          // rib
                    break;

                case ItemIconShape.MachinePistol:
                    c.Draw(p => SDF.Box(p, V(28, 20), V(5.5f, 12f), 16f, 2f), tintDark);                 // long magazine
                    c.Draw(p => SDF.Box(p, V(33, 38), V(8.5f, 14f), 16f, 3f), Dark);                     // grip
                    c.Draw(p => SDF.Intersect(SDF.Ring(p, V(50, 47), 7f, 2f), p.y - 48f), Dark);
                    c.Draw(p => SDF.Box(p, V(50, 53), V(22, 5.5f), 0f, 2f), Mid);
                    c.Draw(p => SDF.Box(p, V(52, 63), V(26, 9), 0f, 3f), Light);
                    c.Draw(p => SDF.Box(p, V(84, 62), V(7, 3.5f), 0f, 1.5f), Dark);                       // flash hider
                    c.Draw(p => SDF.Box(p, V(52, 74), V(20, 2f)), Dark, 1f);                               // rail
                    c.Draw(p => SDF.Box(p, V(56, 62), V(16, 1.8f), 0f, 1f), tint, 0f, 0f);
                    break;

                case ItemIconShape.AssaultRifle:
                    c.Draw(p => SDF.Box(p, V(10, 52), V(7, 10), 0f, 2.5f), Dark);                        // stock
                    c.Draw(p => SDF.Box(p, V(12, 64), V(5, 2.5f), 0f, 1f), tintDark);                     // cheek riser
                    c.Draw(p => SDF.Box(p, V(29, 40), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Box(p, V(45, 36), V(4.5f, 12), -10f, 1.5f), Dark);                   // curved mag
                    c.Draw(p => SDF.Box(p, V(37, 55), V(14, 7), 0f, 2f), Light);                          // receiver
                    c.Draw(p => SDF.Box(p, V(66, 55), V(16, 7.5f), 0f, 3f), tintDark);                    // handguard shell
                    for (int i = 0; i < 3; i++) { float x = 58 + i * 8; c.Draw(p => SDF.Box(p, V(x, 55), V(2.2f, 3.5f)), tint, 0f, 0f); }
                    c.Draw(p => SDF.Box(p, V(88, 55), V(6, 2.2f)), Dark, 1.5f);                            // barrel + brake
                    c.Draw(p => SDF.Box(p, V(52, 65), V(30, 1.6f)), Dark, 1.2f);                           // rail
                    break;

                case ItemIconShape.BattleRifle:
                    c.Draw(p => SDF.Box(p, V(9, 52), V(5, 11), 0f, 1.5f), Dark);                         // butt
                    c.Draw(p => SDF.Box(p, V(19, 61), V(9, 2.2f), 0f, 1f), Dark);                          // skeleton bars
                    c.Draw(p => SDF.Box(p, V(19, 47), V(9, 2f), -14f, 1f), Dark);
                    c.Draw(p => SDF.Box(p, V(29, 41), V(4, 8), 14f, 2f), Dark);                           // grip
                    c.Draw(p => SDF.Box(p, V(42, 41), V(4.5f, 8), 0f, 1.5f), Dark);                       // box mag
                    c.Draw(p => SDF.Box(p, V(37, 55), V(12, 6.5f), 0f, 2f), Light);
                    c.Draw(p => SDF.Box(p, V(62, 55), V(14, 5.5f), 0f, 2f), Mid);                          // handguard
                    c.Draw(p => SDF.Box(p, V(62, 55), V(10, 1.3f)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(82, 55), V(6, 1.8f)), Dark, 1.5f);
                    c.Draw(p => SDF.Box(p, V(90, 55), V(3.5f, 3.6f), 0f, 1f), Mid);                        // brake
                    c.Draw(p => SDF.Capsule(p, V(30, 67), V(54, 67), 3.2f), Light, 2f, 0.4f);             // scope
                    c.Draw(p => SDF.Box(p, V(58, 67), V(4, 4.8f), 0f, 1.2f), Light);
                    c.Draw(p => SDF.Box(p, V(58.5f, 67), V(0.8f, 3.8f)), tint, 0f, 0f);
                    break;

                case ItemIconShape.AutoShotgun:
                    c.Draw(p => SDF.Box(p, V(12, 52), V(9, 9), 8f, 3f), Dark);                           // stock
                    c.Draw(p => SDF.Box(p, V(29, 41), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Circle(p, V(47, 34), 12f), Mid);                                      // drum
                    c.Draw(p => SDF.Ring(p, V(47, 34), 7.5f, 1f), tint, 0f, 0f);
                    c.Draw(p => SDF.Circle(p, V(47, 34), 3f), Dark, 1f);
                    c.Draw(p => SDF.Box(p, V(42, 56), V(17, 9), 0f, 3f), Light);                          // receiver
                    c.Draw(p => SDF.Box(p, V(68, 57), V(10, 6), 0f, 2f), tintDark);                        // handguard
                    c.Draw(p => SDF.Box(p, V(70, 44), V(3.5f, 8), -6f, 1.5f), Dark);                     // foregrip
                    c.Draw(p => SDF.Box(p, V(86, 58), V(7, 4f), 0f, 1.5f), Mid);                           // barrel
                    c.Draw(p => SDF.Box(p, V(42, 56), V(12, 1.8f), 0f, 1f), tint, 0f, 0f);
                    break;

                case ItemIconShape.LMG:
                    c.Draw(p => SDF.Box(p, V(9, 52), V(7, 10), 6f, 2.5f), Dark);                         // stock
                    c.Draw(p => SDF.Box(p, V(25, 40), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Box(p, V(40, 37), V(8, 10), 0f, 2f), tintDark);                        // ammo box
                    c.Draw(p => SDF.Box(p, V(43.5f, 37), V(1f, 7)), tint, 0f, 0f);
                    c.Draw(p => SDF.Box(p, V(33, 56), V(15, 9), 0f, 2.5f), Light);                         // receiver
                    c.Draw(p => SDF.Box(p, V(66, 56), V(18, 5), 0f, 2.5f), Mid);                           // shroud
                    for (int i = 0; i < 4; i++) { float x = 54 + i * 8; c.Draw(p => SDF.Circle(p, V(x, 56), 1.6f), Dark, 0f, 0f); }
                    c.Draw(p => SDF.Box(p, V(89, 56), V(5, 2.2f)), Dark, 1.5f);
                    c.Draw(p => SDF.Box(p, V(62, 66), V(8, 1.8f), 0f, 1f), Dark, 1.2f);                   // carry handle
                    c.Draw(p => SDF.Box(p, V(72, 46), V(2.5f, 7), -8f, 1f), Dark);                        // foregrip
                    break;

                case ItemIconShape.Railgun:
                    c.Draw(p => SDF.Box(p, V(22, 54), V(16, 11), 0f, 3f), Light);                         // body (bullpup)
                    c.Draw(p => SDF.Box(p, V(23, 54), V(8, 4f), 0f, 1f), tint, 0f, 0f);                   // capacitor window
                    c.Draw(p => SDF.Box(p, V(41, 38), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Box(p, V(65, 61), V(26, 2.2f), 0f, 1f), Mid);                         // upper rail
                    c.Draw(p => SDF.Box(p, V(65, 49), V(26, 2.2f), 0f, 1f), Mid);                         // lower rail
                    c.Draw(p => SDF.Box(p, V(65, 55), V(25, 1.2f)), tint, 0f, 0f);                         // the charge between them
                    for (int i = 0; i < 4; i++) { float x = 50 + i * 10; c.Draw(p => SDF.Box(p, V(x, 55), V(2f, 9f), 0f, 1f), Copper); }
                    c.Draw(p => SDF.Box(p, V(91, 55), V(3, 9), 0f, 1f), Dark);                             // front block
                    c.Draw(p => SDF.Capsule(p, V(16, 71), V(36, 71), 3.2f), Mid, 2f, 0.4f);               // scope
                    break;

                case ItemIconShape.PlasmaRifle:
                    c.Draw(p => SDF.Box(p, V(28, 40), V(4.5f, 9), 14f, 2f), Dark);                       // grip
                    c.Draw(p => SDF.Box(p, V(44, 40), V(4f, 7), 0f, 1.5f), Dark);                         // cell
                    c.Draw(p => SDF.Capsule(p, V(12, 55), V(66, 56), 9f), tintDark);                      // shell
                    c.Draw(p => SDF.Capsule(p, V(34, 55), V(56, 55), 3f), tint, 0f, 0f);                  // plasma conduit
                    for (int i = 0; i < 5; i++) { float x = 72 + i * 3.5f; c.Draw(p => SDF.Box(p, V(x, 56), V(0.9f, 5f)), Mid, 1f); }
                    c.Draw(p => SDF.Box(p, V(85, 56), V(8, 2f)), Mid, 1.5f);
                    c.Draw(p => SDF.Circle(p, V(92, 56), 2.2f), tint, 0f, 0f);                             // emitter
                    c.Draw(p => SDF.Box(p, V(40, 67), V(6, 3.5f), 0f, 1.2f), Dark);                        // holo
                    break;

                case ItemIconShape.Knife:
                    c.Draw(p => SDF.Box(p, V(28, 30), V(14, 5), 35f, 4f), Dark);                         // handle
                    c.Draw(p => SDF.Box(p, V(41, 40), V(2.5f, 8.5f), 35f, 1f), Mid);                     // guard
                    c.Draw(p => SDF.Intersect(SDF.Box(p, V(62, 56), V(23, 6.5f), 35f, 1f),
                                              -SDF.Circle(p, V(83, 79), 9f)), Light);                     // blade, clip point
                    c.Draw(p => SDF.Box(p, V(63, 52), V(20, 1f), 35f), tint, 0f, 0f);                     // edge
                    break;

                default: // Crate
                    c.Draw(p => SDF.Box(p, V(48, 46), V(32, 30), 0f, 4f), Mid);
                    c.Draw(p => SDF.Box(p, V(48, 46), V(26, 24), 0f, 2f), Dark, 0f);
                    c.Draw(p => SDF.Box(p, V(48, 46), V(26, 3f)), tint, 0f, 0f);
                    break;
            }

            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                name = "Icon_" + shape,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(c.Px);
            tex.Apply(true, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
