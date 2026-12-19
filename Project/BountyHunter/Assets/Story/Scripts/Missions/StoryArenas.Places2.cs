using CyberpunkCity;
using Devices;
using UnityEngine;

namespace Story
{
    /// <summary>The mission places, part 2: the fight pit, tunnels, the soup kitchen, the scrapyard, the club, mansions, the vault, the hotel lobby.</summary>
    public static partial class StoryArenas
    {
        // ================================================================== the fight pit (a drained pool)

        static StoryArena Pit(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var red = new Color(1f, 0.25f, 0.2f);
            var tile = CineKit.Lit(new Color(0.45f, 0.62f, 0.68f), 0f, 0.7f);
            var s = NewShell(m, "The Deep End", above, exit, exitRot, 30f, 24f, 6f, tile, CineKit.Lit(new Color(0.5f, 0.66f, 0.7f), 0f, 0.6f),
                             CineKit.Lit(new Color(0.08f, 0.08f, 0.09f)), red, "LOCKER ROOM");
            var r = s.root;
            // Lane lines on the pool floor, the deep-end markings, a ring of ropes in the middle.
            for (int i = -5; i <= 5; i++)
                CineKit.Box(r, new Vector3(i * 2.5f, 0.004f, 0f), new Vector3(0.25f, 0.005f, s.d * 0.85f), CineKit.Lit(new Color(0.1f, 0.18f, 0.3f)), shadows: false);
            CineKit.Text3D(r, new Vector3(0f, 0.01f, 0.42f * s.d), Vector3.down, "DEEP END  //  3.5 M", 0.5f, new Color(0.1f, 0.15f, 0.3f), DeviceFonts.Heavy, 10f);
            var rope = CineKit.Glow(red, 2f);
            foreach (var y in new[] { 0.6f, 1.1f })
            {
                CineKit.Box(r, new Vector3(0f, y, 0.35f * s.d), new Vector3(0.5f * s.w, 0.05f, 0.05f), rope, shadows: false);
                CineKit.Box(r, new Vector3(0f, y, -0.05f * s.d), new Vector3(0.5f * s.w, 0.05f, 0.05f), rope, shadows: false);
            }
            foreach (var c in new[] { new Vector3(-0.25f, 0f, 0.35f), new Vector3(0.25f, 0f, 0.35f), new Vector3(-0.25f, 0f, -0.05f), new Vector3(0.25f, 0f, -0.05f) })
                Drum(s, new Vector3(c.x * s.w, 0f, c.z * s.d), 0.25f, 1.3f, CineKit.Lit(new Color(0.15f, 0.15f, 0.15f), 0.8f, 0.5f));
            // Cover: stacked benches and crates of "supplements".
            var bench = CineKit.Lit(new Color(0.55f, 0.4f, 0.25f), 0f, 0.4f);
            for (int i = 0; i < 4; i++)
            {
                var c = CoverSlots[i];
                Solid(r, s.L(c.x, c.y, 0.45f), new Vector3(2.4f, 0.9f, 0.6f), bench, i * 25f - 30f);
            }
            // The crowd: silhouettes along the pool's edge up high, the ladder, floodlights.
            var crowd = CineKit.Lit(new Color(0.04f, 0.04f, 0.05f));
            for (int i = 0; i < 26; i++)
            {
                float x = -s.w * 0.46f + i * s.w * 0.92f / 25f;
                CineKit.Box(r, new Vector3(x, 4.4f + (float)s.rng.NextDouble() * 0.3f, s.d * 0.5f - 0.4f), new Vector3(0.45f, 1.1f, 0.3f), crowd, shadows: false);
                CineKit.Ball(r, new Vector3(x, 5.15f, s.d * 0.5f - 0.4f), 0.3f, crowd);
            }
            Sign(s, new Vector3(0f, 3.4f, s.d * 0.5f - 0.03f), Vector3.forward, "FIGHT NIGHT  //  IRON MOLLY  41-0", 0.4f, red, 12f);
            foreach (var p in new[] { new Vector3(-8f, 5.6f, -4f), new Vector3(8f, 5.6f, -4f), new Vector3(-8f, 5.6f, 6f), new Vector3(8f, 5.6f, 6f) })
                CineKit.SpotAt(r, p, new Vector3(p.x * 0.3f, 0f, 3f), new Color(1f, 0.92f, 0.8f), 1.7f, 60f);
            CineKit.PointAt(r, new Vector3(0f, 5.5f, 3f), new Color(1f, 0.4f, 0.35f), 0.5f, 5.5f);
            return s.a;
        }

        // ================================================================== tunnels (0 service tunnel, 1 old metro station)

        static StoryArena Tunnel(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            bool metro = m.variant == 1;
            var accent = metro ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.8f, 0.3f);
            var s = NewShell(m, metro ? "Lowstreet Station" : "Service Tunnel", above, exit, exitRot, metro ? 26f : 16f, metro ? 30f : 40f, metro ? 5f : 4.2f,
                             CineKit.Lit(new Color(0.16f, 0.16f, 0.15f), 0.1f, 0.6f), CineKit.Lit(new Color(0.24f, 0.24f, 0.22f), 0f, 0.4f),
                             CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), accent, metro ? "STAIRS UP" : "SUBS SIDE", false, -20f);
            var r = s.root;
            // Pipes down both walls and along the ceiling, puddles.
            var pipe = CineKit.Lit(new Color(0.35f, 0.22f, 0.15f), 0.6f, 0.4f);
            foreach (float x in new[] { -s.w * 0.5f + 0.3f, s.w * 0.5f - 0.3f })
            {
                CineKit.Box(r, new Vector3(x, s.h - 0.6f, 0f), new Vector3(0.3f, 0.3f, s.d), pipe, shadows: false);
                CineKit.Box(r, new Vector3(x, s.h - 1.1f, 0f), new Vector3(0.18f, 0.18f, s.d), CineKit.Lit(new Color(0.3f, 0.32f, 0.33f), 0.8f, 0.5f), shadows: false);
            }
            for (int i = 0; i < 8; i++)
                CineKit.Box(r, new Vector3(-s.w * 0.4f + (float)s.rng.NextDouble() * s.w * 0.8f, 0.003f, -s.d * 0.4f + (float)s.rng.NextDouble() * s.d * 0.8f), new Vector3(1.5f + (float)s.rng.NextDouble() * 2f, 0.004f, 1f + (float)s.rng.NextDouble() * 2f),
                            CineKit.Lit(new Color(0.03f, 0.035f, 0.04f), 0.4f, 0.98f), shadows: false);
            if (metro)
            {
                // Rails down the middle, a derelict train car along the west wall, benches, tiled station name.
                var rail = CineKit.Lit(new Color(0.45f, 0.42f, 0.4f), 1f, 0.6f);
                foreach (float x in new[] { -0.7f, 0.7f })
                    CineKit.Box(r, new Vector3(x, 0.06f, 0f), new Vector3(0.1f, 0.12f, s.d), rail, shadows: false);
                for (float z = -s.d * 0.48f; z < s.d * 0.48f; z += 0.9f)
                    CineKit.Box(r, new Vector3(0f, 0.02f, z), new Vector3(2.2f, 0.04f, 0.25f), CineKit.Lit(new Color(0.18f, 0.14f, 0.1f)), shadows: false);
                // (Further north and shorter than it was: a bench stood inside it.)
                Solid(r, new Vector3(-s.w * 0.5f + 1.6f, 1.6f, 0.36f * s.d), new Vector3(2.8f, 3.2f, 0.24f * s.d), CineKit.Lit(new Color(0.55f, 0.58f, 0.6f), 0.7f, 0.45f));
                for (int k = 0; k < 4; k++)
                    CineKit.Box(r, new Vector3(-s.w * 0.5f + 3.02f, 2f, 0.36f * s.d - 2.5f + k * 1.7f), new Vector3(0.02f, 0.8f, 1.1f), CineKit.Glow(new Color(0.15f, 0.25f, 0.3f), 0.8f), shadows: false);
                foreach (var c in CoverSlots) Solid(r, s.L(c.x, c.y, 0.25f), new Vector3(2.2f, 0.5f, 0.6f), CineKit.Lit(new Color(0.3f, 0.3f, 0.32f), 0.6f, 0.5f));
                Sign(s, new Vector3(0f, 3.5f, s.d * 0.5f - 0.03f), Vector3.forward, "LOWSTREET", 0.7f, accent, 10f);
            }
            else
            {
                // Junk the ghouls dragged in (cover), a gate at the far end.
                var junk = CineKit.Lit(new Color(0.25f, 0.22f, 0.18f), 0.3f, 0.3f);
                foreach (var c in CoverSlots) Crates(s, s.L(c.x, c.y), junk, CineKit.Lit(new Color(0.3f, 0.12f, 0.08f), 0.4f, 0.3f));
                for (int i = -3; i <= 3; i++)
                    CineKit.Box(r, new Vector3(i * 1.1f, s.h * 0.5f, s.d * 0.5f - 0.15f), new Vector3(0.12f, s.h, 0.12f), CineKit.Lit(new Color(0.4f, 0.4f, 0.38f), 0.9f, 0.4f));
                Sign(s, new Vector3(0f, 3.4f, s.d * 0.5f - 0.3f), Vector3.forward, "SLUMS GATE  //  HSC TOLL SUSPENDED", 0.3f, accent, 9f);
            }
            for (int i = 0; i < 5; i++)
            {
                float z = -s.d * 0.4f + i * s.d * 0.2f;
                CineKit.Box(r, new Vector3(0f, s.h - 0.1f, z), new Vector3(0.8f, 0.06f, 0.2f), CineKit.Glow(metro ? Cool : Warm, 2.5f), shadows: false);
                CineKit.PointAt(r, new Vector3(0f, s.h - 0.3f, z), metro ? Cool : Warm, 0.9f, s.h);
            }
            return s.a;
        }

        // ================================================================== the soup kitchen

        static StoryArena Kitchen(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var accent = new Color(1f, 0.75f, 0.4f);
            var s = NewShell(m, "St. Anyone's Kitchen", above, exit, exitRot, 28f, 22f, 3.6f, CineKit.Lit(new Color(0.35f, 0.3f, 0.25f), 0f, 0.4f),
                             CineKit.Lit(new Color(0.55f, 0.5f, 0.42f), 0f, 0.2f), CineKit.Lit(new Color(0.3f, 0.28f, 0.25f)), accent, "STREET");
            var r = s.root;
            var wood = CineKit.Lit(new Color(0.45f, 0.32f, 0.2f), 0f, 0.4f);
            // Long tables with benches (cover).
            foreach (var c in CoverSlots)
            {
                var p = s.L(c.x, c.y);
                Solid(r, p + Vector3.up * 0.38f, new Vector3(3f, 0.76f, 0.9f), wood);
                Solid(r, p + new Vector3(0f, 0.22f, 0.75f), new Vector3(3f, 0.44f, 0.35f), wood);
                Solid(r, p + new Vector3(0f, 0.22f, -0.75f), new Vector3(3f, 0.44f, 0.35f), wood);
                for (int k = 0; k < 3; k++) CineKit.Pillar(r, p + new Vector3(-1f + k, 0.76f, 0f), 0.22f, 0.08f, CineKit.Lit(new Color(0.85f, 0.85f, 0.82f), 0.3f, 0.6f), false);
            }
            // The serving line down the north wall: counter, steel pots steaming.
            var steel = CineKit.Lit(new Color(0.65f, 0.67f, 0.7f), 0.9f, 0.6f);
            Solid(r, new Vector3(0.08f * s.w, 0.48f, s.d * 0.5f - 1.6f), new Vector3(0.18f * s.w, 0.96f, 0.8f), steel);
            for (int k = 0; k < 3; k++) CineKit.Pillar(r, new Vector3(0.08f * s.w - 1.2f + k * 1.2f, 0.96f, s.d * 0.5f - 1.6f), 0.5f, 0.4f, steel);
            Sign(s, new Vector3(0f, 2.9f, s.d * 0.5f - 0.03f), Vector3.forward, "ST. ANYONE'S  //  EVERYONE EATS  //  SYNTHS WELCOME", 0.24f, accent, 11f);
            Sign(s, new Vector3(0.3f * s.w, 2.4f, -s.d * 0.5f + 0.03f), Vector3.back, "NO WEAPONS PAST THIS POINT", 0.16f, new Color(1f, 0.4f, 0.3f), 4f);
            Lamps(s, Warm, 1.1f, 3, 2, false);
            return s.a;
        }

        // ================================================================== the scrapyard (open air)

        static StoryArena Scrapyard(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var accent = new Color(1f, 0.5f, 0.15f);
            var s = NewShell(m, "The Scrapyard", above, exit, exitRot, 38f, 32f, 4f, CineKit.Lit(new Color(0.14f, 0.12f, 0.1f), 0.1f, 0.5f),
                             CineKit.Lit(new Color(0.3f, 0.2f, 0.14f), 0.6f, 0.3f), null, accent, "GATE", true);
            var r = s.root;
            var rust = CineKit.Lit(new Color(0.35f, 0.18f, 0.08f), 0.6f, 0.3f);
            var metal = CineKit.Lit(new Color(0.35f, 0.36f, 0.38f), 0.8f, 0.35f);
            // Scrap piles: a solid core with junk heaped on it.
            foreach (var c in CoverSlots)
            {
                var p = s.L(c.x, c.y);
                Solid(r, p + Vector3.up * 0.8f, new Vector3(2.6f, 1.6f, 2.2f), rust, (float)s.rng.NextDouble() * 40f);
                for (int k = 0; k < 7; k++)
                {
                    var o = new Vector3(((float)s.rng.NextDouble() - 0.5f) * 2.6f, 1.2f + (float)s.rng.NextDouble() * 0.9f, ((float)s.rng.NextDouble() - 0.5f) * 2.2f);
                    CineKit.Box(r, p + o, new Vector3(0.4f + (float)s.rng.NextDouble() * 0.8f, 0.2f + (float)s.rng.NextDouble() * 0.4f, 0.3f + (float)s.rng.NextDouble() * 0.6f), k % 2 == 0 ? rust : metal,
                                Quaternion.Euler((float)s.rng.NextDouble() * 60f, (float)s.rng.NextDouble() * 180f, (float)s.rng.NextDouble() * 60f));
                }
            }
            // Car wrecks, the crusher, a crane, cyborg bodies stacked by the smelter.
            Car(s, s.L(-0.3f, -0.36f), 30f, CityCarFactory.Kind.Sedan, new Color(0.3f, 0.15f, 0.08f));
            Car(s, s.L(0.32f, -0.38f), -60f, CityCarFactory.Kind.Pickup, new Color(0.25f, 0.2f, 0.15f));
            Solid(r, new Vector3(-0.42f * s.w, 1.8f, s.d * 0.5f - 2.2f), new Vector3(4f, 3.6f, 3.4f), CineKit.Lit(new Color(0.55f, 0.45f, 0.1f), 0.5f, 0.4f));
            CineKit.Text3D(r, new Vector3(-0.42f * s.w, 2.6f, s.d * 0.5f - 3.95f), Vector3.back, "CRUSHER 2", 0.3f, new Color(0.1f, 0.1f, 0.1f), DeviceFonts.Heavy, 3f);
            CineKit.Box(r, new Vector3(0.4f * s.w, 5f, 0.1f * s.d), new Vector3(0.5f, 10f, 0.5f), metal);
            CineKit.Box(r, new Vector3(0.25f * s.w, 9.8f, 0.1f * s.d), new Vector3(12f, 0.4f, 0.4f), metal);
            CineKit.Box(r, new Vector3(0.12f * s.w, 7.5f, 0.1f * s.d), new Vector3(0.05f, 4.5f, 0.05f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), shadows: false);
            var shell = CineKit.Lit(new Color(0.55f, 0.56f, 0.6f), 0.8f, 0.4f);
            for (int k = 0; k < 6; k++)
                CineKit.Box(r, new Vector3(0.38f * s.w + (k % 3) * 0.6f, 0.2f + (k / 3) * 0.35f, s.d * 0.5f - 1.4f), new Vector3(0.5f, 0.3f, 1.7f), shell, Quaternion.Euler(0f, k * 17f, 0f));
            CineKit.Fire(r, new Vector3(0.1f * s.w, 0f, -0.36f * s.d), 0.8f, 3f);
            Sign(s, new Vector3(0f, 3.4f, s.d * 0.5f - 0.2f), Vector3.forward, "HELIX DECOMMISSIONING  //  SCRAP QUOTA 400 UNITS", 0.4f, accent, 16f);
            foreach (var p in new[] { new Vector3(-s.w * 0.45f, 0f, -s.d * 0.45f), new Vector3(s.w * 0.45f, 0f, -s.d * 0.45f), new Vector3(-s.w * 0.45f, 0f, s.d * 0.45f), new Vector3(s.w * 0.45f, 0f, s.d * 0.45f) })
            {
                CineKit.Box(r, p + Vector3.up * 4f, new Vector3(0.2f, 8f, 0.2f), metal);
                CineKit.SpotAt(r, p + Vector3.up * 8f, new Vector3(p.x * 0.3f, 0f, p.z * 0.3f), new Color(1f, 0.85f, 0.6f), 1.5f, 75f);
            }
            return s.a;
        }

        // ================================================================== Club Sugar

        static StoryArena Club(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var purple = new Color(0.8f, 0.3f, 1f);
            var s = NewShell(m, "Club Sugar", above, exit, exitRot, 30f, 24f, 4.6f, CineKit.Lit(new Color(0.06f, 0.05f, 0.07f), 0.3f, 0.8f),
                             CineKit.Lit(new Color(0.1f, 0.06f, 0.12f), 0.2f, 0.4f), CineKit.Lit(new Color(0.03f, 0.03f, 0.04f)), purple, "STREET");
            var r = s.root;
            // The dance floor: a grid of glowing tiles in the middle.
            for (int i = -3; i <= 3; i++)
                for (int j = -2; j <= 2; j++)
                    CineKit.Box(r, new Vector3(i * 1.25f, 0.005f, 0.08f * s.d + j * 1.25f), new Vector3(1.2f, 0.01f, 1.2f),
                                CineKit.Glow(Color.HSVToRGB(((i + 3) * 5 + j + 2) * 0.137f % 1f, 0.8f, 0.5f), 1.2f), shadows: false);
            // Booths (cover), the bar in the north-east corner, the DJ booth over the north wall.
            var leather = new Color(0.4f, 0.06f, 0.35f);
            for (int i = 0; i < 4; i++)
            {
                var c = CoverSlots[i];
                Sofa(s, s.L(c.x, c.y), c.y < 0f ? 180f : 0f, leather, 2.6f);
            }
            Table(s, s.L(CoverSlots[4].x, CoverSlots[4].y), 1.2f, CineKit.Lit(new Color(0.05f, 0.05f, 0.05f), 0.6f, 0.9f));
            Solid(r, new Vector3(0.42f * s.w, 0.55f, s.d * 0.5f - 2.2f), new Vector3(0.13f * s.w, 1.1f, 0.9f), CineKit.Lit(new Color(0.08f, 0.06f, 0.08f), 0.4f, 0.8f));
            CineKit.Box(r, new Vector3(0.42f * s.w, 1.12f, s.d * 0.5f - 2.2f), new Vector3(0.13f * s.w + 0.05f, 0.04f, 0.95f), CineKit.Glow(new Color(1f, 0.8f, 0.3f), 2f), shadows: false);
            Solid(r, new Vector3(0f, 0.975f, s.d * 0.5f - 0.5f), new Vector3(3.6f, 1.95f, 0.8f), CineKit.Lit(new Color(0.08f, 0.08f, 0.1f), 0.6f, 0.7f));   // (it floated a metre up)
            CineKit.Box(r, new Vector3(0f, 1.96f, s.d * 0.5f - 0.5f), new Vector3(3.6f, 0.04f, 0.82f), CineKit.Glow(purple, 3f), shadows: false);
            // Laser fans from the ceiling (just light), mirror ball.
            for (int k = 0; k < 8; k++)
            {
                var from = new Vector3(0f, s.h - 0.2f, 0.08f * s.d);
                var dir = Quaternion.Euler(55f, k * 45f, 0f) * Vector3.forward;
                CineKit.Box(r, from + dir * 3f, new Vector3(0.02f, 0.02f, 6f), CineKit.Glow(k % 2 == 0 ? new Color(0.3f, 1f, 0.6f) : purple, 4f), Quaternion.LookRotation(dir), false);
            }
            CineKit.Ball(r, new Vector3(0f, s.h - 0.6f, 0.08f * s.d), 0.6f, CineKit.Lit(new Color(0.8f, 0.8f, 0.85f), 1f, 0.95f), true);
            Sign(s, new Vector3(0f, 3.4f, s.d * 0.5f - 0.03f), Vector3.forward, "CLUB SUGAR", 0.8f, new Color(1f, 0.5f, 0.85f), 10f);
            CineKit.PointAt(r, new Vector3(0f, s.h - 0.3f, 0.08f * s.d), purple, 1.1f, s.h);
            CineKit.PointAt(r, new Vector3(-8f, s.h - 0.3f, -5f), new Color(0.3f, 0.6f, 1f), 0.7f, s.h);
            CineKit.PointAt(r, new Vector3(8f, s.h - 0.3f, -5f), new Color(1f, 0.3f, 0.6f), 0.7f, s.h);
            CineKit.PointAt(r, new Vector3(0.42f * s.w, s.h - 0.3f, s.d * 0.5f - 2.5f), new Color(1f, 0.8f, 0.5f), 0.9f, s.h);
            return s.a;
        }

        // ================================================================== mansions (0 the gala ballroom, 1 the auction house)

        static StoryArena Mansion(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            bool auction = m.variant == 1;
            var gold = new Color(1f, 0.8f, 0.4f);
            var s = NewShell(m, auction ? "The Auction House" : "Crane Estate", above, exit, exitRot, 34f, 26f, 6f, CineKit.Lit(new Color(0.8f, 0.78f, 0.74f), 0.1f, 0.9f),
                             CineKit.Lit(new Color(0.55f, 0.48f, 0.38f), 0f, 0.35f), CineKit.Lit(new Color(0.85f, 0.8f, 0.7f)), gold, "FOYER", false, 40f);
            var r = s.root;
            // Columns along the walls (solid), a rug down the middle.
            var marble = CineKit.Lit(new Color(0.9f, 0.88f, 0.84f), 0.1f, 0.85f);
            for (int i = -2; i <= 2; i++)
                foreach (float x in new[] { -s.w * 0.5f + 1.2f, s.w * 0.5f - 1.2f })
                {
                    float z = i * s.d * 0.2f;
                    if (Mathf.Abs(z - 0.1f * s.d) < 2.2f || Mathf.Abs(z + 0.1f * s.d) < 2f || Mathf.Abs(z - 0.3f * s.d) < 2f) continue;   // keep doors and props clear
                    Drum(s, new Vector3(x, 0f, z), 0.9f, s.h, marble);
                }
            CineKit.Box(r, new Vector3(0f, 0.005f, 0f), new Vector3(5f, 0.01f, s.d - 2f), CineKit.Lit(new Color(0.45f, 0.06f, 0.08f), 0f, 0.2f), shadows: false);
            if (!auction)
            {
                // Round tables with white cloths (cover), a champagne tower, chandeliers.
                foreach (var c in CoverSlots)
                {
                    var p = s.L(c.x, c.y);
                    Drum(s, p, 1.8f, 0.76f, CineKit.Lit(new Color(0.95f, 0.95f, 0.93f), 0f, 0.3f));
                    CineKit.Pillar(r, p + Vector3.up * 0.76f, 0.15f, 0.3f, CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.5f), false);
                }
                Sign(s, new Vector3(0f, 4.4f, s.d * 0.5f - 0.03f), Vector3.forward, "THE MARCHETTI FOUNDATION  //  CHARITY GALA", 0.36f, gold, 14f);
            }
            else
            {
                // Rows of chairs (cover), the podium, lots on plinths along the walls.
                var chair = CineKit.Lit(new Color(0.35f, 0.08f, 0.1f), 0f, 0.4f);
                foreach (var c in CoverSlots) Solid(r, s.L(c.x, c.y, 0.45f), new Vector3(3.2f, 0.9f, 0.6f), chair);
                Solid(r, new Vector3(0.1f * s.w, 0.55f, s.d * 0.5f - 1.6f), new Vector3(1.2f, 1.1f, 0.7f), CineKit.Lit(new Color(0.25f, 0.15f, 0.08f), 0.1f, 0.7f));
                for (int i = 0; i < 3; i++)
                {
                    // (Clear of the columns along the east wall: the first plinth stood in one.)
                    var p = new Vector3(s.w * 0.5f - 2.6f, 0f, -0.42f * s.d + i * 1.8f);
                    Solid(r, p + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.7f), marble);
                    CineKit.Ball(r, p + Vector3.up * 1.25f, 0.4f, CineKit.Lit(Color.HSVToRGB(i * 0.3f, 0.5f, 0.7f), 0.8f, 0.9f), true);
                }
                Sign(s, new Vector3(0f, 4.4f, s.d * 0.5f - 0.03f), Vector3.forward, "PRIVATE SALE  //  LOT 41", 0.42f, gold, 12f);
            }
            foreach (var p in new[] { new Vector3(-0.25f * s.w, s.h - 1f, -0.1f * s.d), new Vector3(0.25f * s.w, s.h - 1f, -0.1f * s.d), new Vector3(0f, s.h - 1f, 0.22f * s.d) })
            {
                CineKit.Box(r, p + Vector3.up * 0.5f, new Vector3(0.03f, 1f, 0.03f), CineKit.Lit(new Color(0.6f, 0.5f, 0.3f), 1f, 0.7f), shadows: false);
                for (int k = 0; k < 10; k++)
                {
                    float a = k * Mathf.PI * 0.2f;
                    CineKit.Ball(r, p + new Vector3(Mathf.Cos(a) * 0.7f, -0.1f, Mathf.Sin(a) * 0.7f), 0.14f, CineKit.Glow(new Color(1f, 0.9f, 0.7f), 3f));
                }
                CineKit.PointAt(r, p + Vector3.down * 0.3f, Warm, 1.3f, s.h - 0.5f);
            }
            return s.a;
        }

        // ================================================================== the casino vault

        static StoryArena Vault(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var gold = new Color(1f, 0.82f, 0.35f);
            var s = NewShell(m, "Casino Vault", above, exit, exitRot, 28f, 22f, 4f, CineKit.Lit(new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.7f),
                             CineKit.Lit(new Color(0.42f, 0.43f, 0.45f), 0.8f, 0.5f), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.6f, 0.4f), gold, "STAFF STAIRS", false, -30f);
            var r = s.root;
            // Deposit boxes in a grid on the south wall's sides.
            var box = CineKit.Lit(new Color(0.55f, 0.5f, 0.38f), 1f, 0.65f);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 8; i++)
                    for (int j = 0; j < 6; j++)
                        CineKit.Box(r, new Vector3(side * (0.18f * s.w + i * 0.55f), 0.4f + j * 0.55f, -s.d * 0.5f + 0.04f), new Vector3(0.5f, 0.5f, 0.04f), box, shadows: false);
            // The round vault door in the north wall, an HSC cracking rig on it.
            var door = new GameObject("Vault Door").transform;
            door.SetParent(r, false);
            door.localPosition = new Vector3(-0.02f * s.w, 1.9f, s.d * 0.5f - 0.2f);
            door.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CineKit.Pillar(door, Vector3.zero, 3.4f, 0.35f, CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 1f, 0.7f));
            CineKit.Pillar(door, new Vector3(0f, -0.05f, 0f), 1.2f, 0.1f, CineKit.Lit(new Color(0.75f, 0.65f, 0.35f), 1f, 0.8f), false);
            CineKit.Box(r, new Vector3(-0.02f * s.w, 1.9f, s.d * 0.5f - 0.6f), new Vector3(0.7f, 0.5f, 0.3f), CineKit.Lit(new Color(0.1f, 0.12f, 0.14f), 0.6f, 0.5f));
            CineKit.Box(r, new Vector3(-0.02f * s.w, 1.9f, s.d * 0.5f - 0.76f), new Vector3(0.5f, 0.3f, 0.01f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 2.5f), shadows: false);
            // Cash pallets and gold carts (cover).
            var cash = CineKit.Lit(new Color(0.25f, 0.4f, 0.25f), 0f, 0.3f);
            var goldM = CineKit.Lit(gold, 1f, 0.85f);
            for (int i = 0; i < CoverSlots.Length; i++)
            {
                var p = s.L(CoverSlots[i].x, CoverSlots[i].y);
                Crate(s, p, new Vector3(1.6f, 1f, 1.2f), i % 2 == 0 ? cash : CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.5f));
                if (i % 2 == 1) for (int k = 0; k < 6; k++) CineKit.Box(r, p + new Vector3(-0.5f + (k % 3) * 0.5f, 1.08f, -0.25f + (k / 3) * 0.5f), new Vector3(0.4f, 0.15f, 0.2f), goldM);
            }
            Sign(s, new Vector3(0f, 3.4f, -s.d * 0.5f + 0.03f), Vector3.back, "THE HOUSE ALWAYS WINS", 0.3f, gold, 8f);
            Lamps(s, Cool, 1.2f, 3, 2);
            var alarm = CineKit.Point(r, new Vector3(0f, s.h - 0.3f, 0f), new Color(1f, 0.15f, 0.1f), 2f, 12f);
            alarm.gameObject.AddComponent<Pulse>().light = alarm;
            return s.a;
        }

        // ================================================================== the hotel lobby (the lockdown)

        static StoryArena Lobby(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot, string hotel)
        {
            var gold = new Color(1f, 0.78f, 0.35f);
            var s = NewShell(m, "Hotel Lobby", above, exit, exitRot, 34f, 26f, 7f, CineKit.Lit(new Color(0.75f, 0.73f, 0.7f), 0.1f, 0.9f),
                             CineKit.Lit(new Color(0.22f, 0.18f, 0.15f), 0.2f, 0.45f), CineKit.Lit(new Color(0.12f, 0.1f, 0.09f)), gold, "REVOLVING DOOR", false, 30f);
            var r = s.root;
            var marble = CineKit.Lit(new Color(0.85f, 0.83f, 0.8f), 0.1f, 0.85f);
            // Reception desk (cover slot 5), planters and luggage carts (cover), columns.
            Solid(r, s.L(0f, 0.17f, 0.55f), new Vector3(6f, 1.1f, 1f), CineKit.Lit(new Color(0.15f, 0.1f, 0.06f), 0.2f, 0.8f));
            CineKit.Box(r, s.L(0f, 0.17f, 1.12f), new Vector3(6.05f, 0.04f, 1.05f), CineKit.Glow(gold, 1.6f), shadows: false);
            for (int i = 0; i < 4; i++) Plant(s, s.L(CoverSlots[i].x, CoverSlots[i].y), 1.3f);
            foreach (var p in new[] { new Vector3(-0.3f, 0f, -0.36f), new Vector3(0.3f, 0f, -0.36f), new Vector3(-0.4f, 0f, 0.42f), new Vector3(0.36f, 0f, 0.42f) })
                Drum(s, new Vector3(p.x * s.w, 0f, p.z * s.d), 1.1f, s.h, marble);
            // Elevator doors on the north wall, the HSC quarantine shutters on the windows.
            for (int i = 0; i < 2; i++)
            {
                float x = -0.05f * s.w + i * 2.2f;
                CineKit.Box(r, new Vector3(x, 1.3f, s.d * 0.5f - 0.04f), new Vector3(1.8f, 2.6f, 0.06f), CineKit.Lit(new Color(0.75f, 0.62f, 0.35f), 1f, 0.8f));
                CineKit.Box(r, new Vector3(x, 2.8f, s.d * 0.5f - 0.06f), new Vector3(0.6f, 0.2f, 0.02f), CineKit.Glow(new Color(1f, 0.2f, 0.15f), 2f), shadows: false);
            }
            var shutter = CineKit.Lit(new Color(0.3f, 0.32f, 0.35f), 0.8f, 0.4f);
            for (int k = 0; k < 10; k++)
                CineKit.Box(r, new Vector3(0f, 3f + k * 0.38f, -s.d * 0.5f + 0.05f), new Vector3(s.w - 6f, 0.3f, 0.06f), shutter, shadows: false);
            Sign(s, new Vector3(0f, 6f, s.d * 0.5f - 0.03f), Vector3.forward, (hotel ?? "THE HOTEL").ToUpperInvariant(), 0.6f, gold, 16f);
            Sign(s, new Vector3(0f, 4.6f, -s.d * 0.5f + 0.1f), Vector3.back, "HSC QUARANTINE  //  REMAIN WHERE YOU ARE", 0.36f, new Color(0.3f, 0.85f, 1f), 14f);
            foreach (var p in new[] { new Vector3(-0.25f * s.w, s.h - 1.2f, 0f), new Vector3(0.25f * s.w, s.h - 1.2f, 0f), new Vector3(0f, s.h - 1.2f, -0.25f * s.d) })
            {
                CineKit.Ball(r, p, 1.1f, CineKit.Glow(new Color(1f, 0.88f, 0.7f), 2f));
                CineKit.PointAt(r, p + Vector3.down * 0.7f, Warm, 1.2f, s.h - 1.2f);
            }
            var alarm = CineKit.Point(r, new Vector3(0f, s.h - 0.3f, -s.d * 0.3f), new Color(0.3f, 0.6f, 1f), 3f, 16f);
            alarm.gameObject.AddComponent<Pulse>().light = alarm;
            return s.a;
        }
    }
}
