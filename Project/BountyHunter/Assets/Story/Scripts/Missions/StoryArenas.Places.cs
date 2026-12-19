using CyberpunkCity;
using Devices;
using UnityEngine;

namespace Story
{
    /// <summary>The mission places, part 1: garages, warehouses, labs, offices, houses, yards, the den, server rooms, pawn shops.</summary>
    public static partial class StoryArenas
    {
        // ================================================================== garages (0 parking, 1 body shop, 2 members' garage)

        static StoryArena Garage(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            int v = m.variant;
            var concrete = CineKit.Lit(v == 2 ? new Color(0.32f, 0.31f, 0.3f) : new Color(0.24f, 0.24f, 0.25f), 0f, v == 2 ? 0.75f : 0.25f);
            var wall = CineKit.Lit(v == 1 ? new Color(0.3f, 0.3f, 0.28f) : v == 2 ? new Color(0.14f, 0.13f, 0.12f) : new Color(0.38f, 0.38f, 0.37f), 0f, 0.2f);
            var ceil = CineKit.Lit(new Color(0.16f, 0.16f, 0.17f));
            var accent = v == 2 ? new Color(1f, 0.78f, 0.35f) : v == 1 ? new Color(1f, 0.45f, 0.2f) : new Color(1f, 0.85f, 0.2f);
            var s = NewShell(m, v == 1 ? "Body Shop" : v == 2 ? "Members' Garage" : "Parking Level", above, exit, exitRot, 30f, 24f, v == 1 ? 5f : 3.4f,
                             concrete, wall, ceil, accent, v == 1 ? "STREET" : "RAMP");
            var r = s.root;
            // Pillars on a grid (solid), painted bays. (They stood at z -4 and 6, inside the sedan and SUV parked for cover.)
            var pillar = CineKit.Lit(new Color(0.5f, 0.5f, 0.48f), 0f, 0.2f);
            foreach (float x in new[] { -9f, 9f })
                foreach (float z in new[] { -1.5f, 7.5f })
                {
                    Solid(r, new Vector3(x, s.h * 0.5f, z), new Vector3(0.7f, s.h, 0.7f), pillar);
                    CineKit.Box(r, new Vector3(x, 0.6f, z), new Vector3(0.72f, 0.3f, 0.72f), CineKit.Glow(accent * 0.8f, 1.2f), shadows: false);
                }
            var paint = CineKit.Glow(new Color(0.85f, 0.85f, 0.8f) * 0.5f, 0.8f);
            for (int i = -6; i <= 6; i++)
            {
                CineKit.Box(r, new Vector3(i * 2.6f, 0.005f, 9.5f), new Vector3(0.1f, 0.01f, 4f), paint, shadows: false);
                CineKit.Box(r, new Vector3(i * 2.6f, 0.005f, -8.5f), new Vector3(0.1f, 0.01f, 4f), paint, shadows: false);
            }
            Sign(s, new Vector3(0f, s.h - 0.6f, s.d * 0.5f - 0.03f), Vector3.forward, v == 1 ? "CUSTOM BODY WORK" : v == 2 ? "MEMBERS ONLY  //  VALET" : "LEVEL B2  //  BAY 9", 0.32f, accent, 10f);
            // Cars for cover (the cover slots), and a row parked along the north wall.
            var kinds = new[] { CityCarFactory.Kind.Sedan, CityCarFactory.Kind.Suv, CityCarFactory.Kind.Van, CityCarFactory.Kind.Coupe, CityCarFactory.Kind.Hatchback };
            for (int i = 0; i < CoverSlots.Length; i++)
            {
                var c = CoverSlots[i];
                var col = v == 2 ? Color.HSVToRGB((float)s.rng.NextDouble(), 0.2f, 0.12f + (float)s.rng.NextDouble() * 0.3f)
                                 : Color.HSVToRGB((float)s.rng.NextDouble(), 0.5f, 0.3f + (float)s.rng.NextDouble() * 0.4f);
                Car(s, s.L(c.x, c.y), i % 2 == 0 ? 90f : -90f + (float)s.rng.NextDouble() * 20f, kinds[i % kinds.Length], col);
            }
            if (v == 1)
            {
                // Lifts, a paint booth, tool chests.
                var steel = CineKit.Lit(new Color(0.4f, 0.42f, 0.45f), 0.9f, 0.5f);
                Solid(r, new Vector3(-11f, 0.5f, -9f), new Vector3(1.6f, 1f, 0.6f), CineKit.Lit(new Color(0.7f, 0.1f, 0.08f), 0.4f, 0.6f));
                Solid(r, new Vector3(11f, 0.5f, -9f), new Vector3(1.6f, 1f, 0.6f), CineKit.Lit(new Color(0.7f, 0.1f, 0.08f), 0.4f, 0.6f));
                CineKit.Box(r, new Vector3(6f, 1.8f, 11f), new Vector3(0.1f, 3.6f, 1.6f), steel);
                CineKit.Box(r, new Vector3(9f, 1.8f, 11f), new Vector3(0.1f, 3.6f, 1.6f), steel);
                CineKit.Box(r, new Vector3(7.5f, 3.6f, 11f), new Vector3(3.1f, 0.1f, 1.6f), steel);
                Hanging(s, new Vector3(-6f, 3.3f, 2f), Warm, 1.4f);
                Hanging(s, new Vector3(6f, 3.3f, 2f), Warm, 1.4f);
                Hanging(s, new Vector3(0f, 3.3f, -6f), Warm, 1.3f);
            }
            else Lamps(s, v == 2 ? Warm : Cool, v == 2 ? 1.2f : 1f, 3, 2);
            return s.a;
        }

        // ================================================================== warehouses (0 depot, 1 Sugar's)

        static StoryArena Warehouse(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            bool sugar = m.variant == 1;
            var floor = CineKit.Lit(new Color(0.22f, 0.21f, 0.2f), 0f, 0.3f);
            var wall = CineKit.Lit(sugar ? new Color(0.25f, 0.18f, 0.24f) : new Color(0.3f, 0.32f, 0.33f), 0.3f, 0.3f);
            var accent = sugar ? new Color(0.85f, 0.35f, 1f) : new Color(1f, 0.65f, 0.2f);
            var s = NewShell(m, sugar ? "Sugar's Warehouse" : "Depot 4", above, exit, exitRot, 32f, 26f, 7f, floor, wall, CineKit.Lit(new Color(0.1f, 0.1f, 0.11f)), accent, "LOADING DOCK");
            var r = s.root;
            // Racking down both long walls (solid), roof trusses.
            var rack = CineKit.Lit(new Color(0.7f, 0.35f, 0.1f), 0.5f, 0.4f);
            Shelf(s, new Vector3(-s.w * 0.5f + 0.4f, 0f, -0.33f * s.d), 90f, 5f, 3.2f, rack);
            Shelf(s, new Vector3(s.w * 0.5f - 0.4f, 0f, -0.33f * s.d), -90f, 5f, 3.2f, rack);
            Shelf(s, new Vector3(s.w * 0.5f - 0.4f, 0f, 0.36f * s.d), -90f, 5f, 3.2f, rack);
            Shelf(s, new Vector3(0.42f * s.w, 0f, s.d * 0.5f - 0.4f), 180f, 4.5f, 3.2f, rack);
            for (int i = -3; i <= 3; i++)
                CineKit.Box(r, new Vector3(i * 4.6f, s.h - 0.3f, 0f), new Vector3(0.25f, 0.4f, s.d), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.7f, 0.4f));
            var wood = CineKit.Lit(new Color(0.42f, 0.3f, 0.18f), 0f, 0.3f);
            var green = CineKit.Lit(new Color(0.18f, 0.28f, 0.2f), 0.2f, 0.35f);
            foreach (var c in CoverSlots) Crates(s, s.L(c.x, c.y), wood, sugar ? CineKit.Lit(new Color(0.3f, 0.15f, 0.35f), 0.2f, 0.4f) : green);
            // A forklift-ish loader and drums.
            Solid(r, new Vector3(-0.3f * s.w, 0.7f, -0.38f * s.d), new Vector3(1.3f, 1.4f, 2.2f), CineKit.Lit(new Color(0.9f, 0.7f, 0.1f), 0.3f, 0.5f));
            for (int i = 0; i < 4; i++) Drum(s, new Vector3(0.1f * s.w + i * 0.7f, 0f, 0.44f * s.d), 0.6f, 0.9f, CineKit.Lit(new Color(0.15f, 0.3f, 0.6f), 0.5f, 0.5f));
            Sign(s, new Vector3(0f, 5.2f, -s.d * 0.5f + 0.03f), Vector3.back, sugar ? "SWEET DREAMS IMPORT CO." : "DEPOT 4  //  HELIX FREIGHT", 0.45f, accent, 12f);
            foreach (var p in new[] { new Vector3(-8f, 5.5f, -5f), new Vector3(8f, 5.5f, -5f), new Vector3(-8f, 5.5f, 6f), new Vector3(8f, 5.5f, 6f), new Vector3(0f, 5.5f, 0f) })
                Hanging(s, p, sugar ? new Color(1f, 0.75f, 0.95f) : Warm, 1.2f);
            return s.a;
        }

        // ================================================================== labs (1 back-room clinic, 2 water plant, 3 dye works, 4 HSC research)

        static StoryArena Lab(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            int v = Mathf.Clamp(m.variant, 1, 4);
            Color accent = v switch { 1 => new Color(0.4f, 1f, 0.75f), 2 => new Color(0.3f, 0.75f, 1f), 3 => new Color(0.75f, 1f, 0.25f), _ => new Color(0.3f, 0.9f, 1f) };
            var floor = CineKit.Lit(v switch { 1 => new Color(0.35f, 0.38f, 0.36f), 2 => new Color(0.26f, 0.3f, 0.32f), 3 => new Color(0.2f, 0.19f, 0.16f), _ => new Color(0.85f, 0.87f, 0.9f) }, 0f, v == 4 ? 0.85f : 0.5f);
            var wall = CineKit.Lit(v switch { 1 => new Color(0.45f, 0.5f, 0.46f), 2 => new Color(0.35f, 0.4f, 0.42f), 3 => new Color(0.3f, 0.26f, 0.22f), _ => new Color(0.92f, 0.94f, 0.96f) }, 0f, 0.35f);
            string name = v switch { 1 => "Back-Room Clinic", 2 => "Water Treatment", 3 => "Dye Works", _ => "HSC Research" };
            var s = NewShell(m, name, above, exit, exitRot, v == 1 ? 26f : 32f, v == 1 ? 20f : 26f, v == 2 || v == 3 ? 6.5f : 3.8f, floor, wall, CineKit.Lit(new Color(0.2f, 0.22f, 0.23f)), accent, v == 4 ? "ELEVATOR" : "EXIT");
            var r = s.root;
            var steel = CineKit.Lit(new Color(0.62f, 0.64f, 0.67f), 0.9f, 0.6f);
            switch (v)
            {
                case 1:
                {
                    // Surgical chairs under lamps, curtains, a grimy sink: cover is the trolleys and cabinets.
                    var curtain = CineKit.Lit(new Color(0.4f, 0.55f, 0.5f), 0f, 0.2f);
                    foreach (var c in CoverSlots)
                    {
                        var p = s.L(c.x, c.y);
                        Solid(r, p + new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 2f), steel);
                        CineKit.Box(r, p + new Vector3(0f, 0.95f, 0.1f), new Vector3(0.75f, 0.12f, 1.8f), CineKit.Lit(new Color(0.2f, 0.25f, 0.3f), 0f, 0.5f));
                        Solid(r, p + new Vector3(1.1f, 1.1f, 0f), new Vector3(0.04f, 2.2f, 2.2f), curtain);
                    }
                    for (int i = 0; i < 3; i++) Shelf(s, new Vector3(-0.42f * s.w + i * 1.6f, 0f, -s.d * 0.5f + 0.4f), 0f, 1.4f, 1.8f, steel, 0.2f);
                    foreach (var p in new[] { new Vector3(-6f, 3.5f, -3f), new Vector3(6f, 3.5f, -3f), new Vector3(0f, 3.5f, 4f) })
                        CineKit.Spot(r, p, Vector3.down, new Color(0.9f, 1f, 0.95f), 18f, 7f, 70f, false);
                    Lamps(s, new Color(0.75f, 1f, 0.85f), 0.6f, 2, 2, true);
                    Sign(s, new Vector3(0f, 2.9f, s.d * 0.5f - 0.03f), Vector3.forward, "NO QUESTIONS  //  NO RECORDS", 0.25f, accent, 8f);
                    break;
                }
                case 2:
                case 3:
                {
                    // Big tanks or vats (solid cylinders), catwalk pipes overhead.
                    var tank = v == 2 ? CineKit.Lit(new Color(0.55f, 0.6f, 0.62f), 0.8f, 0.55f) : CineKit.Lit(new Color(0.35f, 0.3f, 0.22f), 0.6f, 0.4f);
                    foreach (var c in CoverSlots)
                    {
                        var p = s.L(c.x, c.y);
                        Drum(s, p, 2.2f, v == 2 ? 3.4f : 1.6f, tank);
                        if (v == 3) CineKit.Pillar(r, p + Vector3.up * 1.58f, 2f, 0.04f, CineKit.Glow(new Color(0.55f, 0.9f, 0.15f), 2f), false);
                        CineKit.Box(r, new Vector3(p.x, s.h - 0.8f, p.z * 0.5f), new Vector3(0.25f, 0.25f, Mathf.Abs(p.z) + 1f), CineKit.Lit(new Color(0.5f, 0.2f, 0.15f), 0.6f, 0.4f), shadows: false);
                    }
                    for (int i = -2; i <= 2; i++)
                        CineKit.Box(r, new Vector3(i * 6f, s.h - 1.2f, 0f), new Vector3(0.3f, 0.3f, s.d), CineKit.Lit(new Color(0.25f, 0.4f, 0.45f), 0.7f, 0.5f), shadows: false);
                    Sign(s, new Vector3(0f, 4.6f, s.d * 0.5f - 0.03f), Vector3.forward, v == 2 ? "SUBS UTILITY  //  TREATMENT HALL B" : "CONDEMNED  //  DO NOT ENTER", 0.38f, accent, 12f);
                    foreach (var p in new[] { new Vector3(-9f, 5.2f, -6f), new Vector3(9f, 5.2f, -6f), new Vector3(-9f, 5.2f, 6f), new Vector3(9f, 5.2f, 6f), new Vector3(0f, 5.2f, 0f) })
                        Hanging(s, p, v == 2 ? Cool : new Color(0.9f, 1f, 0.7f), 1.1f);
                    break;
                }
                default:
                {
                    // White research floor: glass partitions, workstations, a specimen tube.
                    var glass = CineKit.Lit(new Color(0.6f, 0.8f, 0.9f), 0.2f, 0.95f);
                    foreach (var c in CoverSlots)
                    {
                        var p = s.L(c.x, c.y);
                        Desk(s, p, 0f, CineKit.Lit(new Color(0.95f, 0.96f, 0.98f), 0.1f, 0.7f), accent);
                        CineKit.Box(r, p + new Vector3(0f, 1.6f, -0.7f), new Vector3(2.2f, 1.6f, 0.04f), glass, shadows: false);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        var p = new Vector3(0.38f * s.w, 0f, -0.3f * s.d + i * 1.6f);
                        Drum(s, p, 0.9f, 2.6f, CineKit.Lit(new Color(0.5f, 0.85f, 0.9f), 0.1f, 0.95f));
                        CineKit.Ball(r, p + Vector3.up * 1.4f, 0.5f, CineKit.Glow(new Color(1f, 0.5f, 0.75f), 1.2f));
                    }
                    Sign(s, new Vector3(0f, 2.9f, s.d * 0.5f - 0.03f), Vector3.forward, "HSC  //  HERE FOR ALL YOUR NEEDS  //  FLOOR 40", 0.25f, accent, 12f);
                    Lamps(s, Cool, 1.4f, 3, 3);
                    break;
                }
            }
            return s.a;
        }

        // ================================================================== offices (0 archive, 1 print shop, 2 penthouse office, 3 security HQ, 4 Kalisky's)

        static StoryArena Office(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            int v = m.variant;
            Color accent = v switch { 1 => new Color(0.3f, 0.7f, 1f), 2 => new Color(1f, 0.78f, 0.35f), 3 => new Color(1f, 0.3f, 0.2f), 4 => new Color(0.5f, 1f, 0.7f), _ => new Color(0.4f, 0.9f, 1f) };
            var floor = CineKit.Lit(v switch { 2 => new Color(0.6f, 0.58f, 0.55f), 4 => new Color(0.75f, 0.77f, 0.76f), 1 => new Color(0.2f, 0.2f, 0.22f), _ => new Color(0.2f, 0.18f, 0.16f) }, 0f, v == 2 ? 0.85f : 0.4f);
            var wall = CineKit.Lit(v switch { 2 => new Color(0.16f, 0.14f, 0.12f), 3 => new Color(0.2f, 0.21f, 0.22f), 4 => new Color(0.8f, 0.84f, 0.83f), 1 => new Color(0.4f, 0.42f, 0.45f), _ => new Color(0.3f, 0.26f, 0.22f) }, 0f, 0.3f);
            string name = v switch { 1 => "Print Shop", 2 => "Penthouse Office", 3 => "Security HQ", 4 => "Private Practice", _ => "Archives" };
            var s = NewShell(m, name, above, exit, exitRot, 28f, 22f, 3.6f, floor, wall, CineKit.Lit(new Color(0.12f, 0.12f, 0.13f)), accent, v == 2 || v == 4 ? "ELEVATOR" : "EXIT", false, 20f);
            var r = s.root;
            var top = CineKit.Lit(v == 2 ? new Color(0.2f, 0.1f, 0.05f) : new Color(0.3f, 0.3f, 0.32f), 0.2f, 0.6f);
            foreach (var c in CoverSlots) Desk(s, s.L(c.x, c.y), 180f, top, accent);
            switch (v)
            {
                case 0:
                    for (int i = 0; i < 4; i++) Shelf(s, new Vector3(-0.42f * s.w + i * 2.2f, 0f, -s.d * 0.5f + 0.4f), 0f, 2f, 2.6f, CineKit.Lit(new Color(0.25f, 0.18f, 0.1f)), 0.3f);
                    Shelf(s, new Vector3(s.w * 0.5f - 0.4f, 0f, 0.36f * s.d), -90f, 4f, 2.6f, CineKit.Lit(new Color(0.25f, 0.18f, 0.1f)), 0.3f);
                    Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "MOSS ARCHIVES  //  EVERYTHING HAS A PRICE", 0.24f, accent, 9f);
                    break;
                case 1:
                    for (int i = 0; i < 3; i++) Solid(r, new Vector3(-0.38f * s.w + i * 2.4f, 0.65f, -0.4f * s.d), new Vector3(1.8f, 1.3f, 1.1f), CineKit.Lit(new Color(0.85f, 0.85f, 0.82f), 0.2f, 0.5f));
                    for (int i = 0; i < 20; i++)
                        CineKit.Box(r, new Vector3(-6f + (float)s.rng.NextDouble() * 12f, 0.002f, -6f + (float)s.rng.NextDouble() * 12f), new Vector3(0.21f, 0.002f, 0.3f), CineKit.Lit(new Color(0.9f, 0.9f, 0.88f)), Quaternion.Euler(0f, (float)s.rng.NextDouble() * 180f, 0f), false);
                    Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "COPIES  //  CARDS  //  NO QUESTIONS", 0.26f, accent, 9f);
                    break;
                case 2:
                {
                    // Glass wall to the north: the Rich district at night.
                    var glass = CineKit.Lit(new Color(0.02f, 0.03f, 0.06f), 0.2f, 0.95f);
                    CineKit.Box(r, new Vector3(0.38f * s.w, s.h * 0.5f, s.d * 0.5f - 0.02f), new Vector3(0.2f * s.w, s.h - 0.4f, 0.03f), glass, shadows: false);
                    CineKit.Box(r, new Vector3(-0.42f * s.w, s.h * 0.5f, s.d * 0.5f - 0.02f), new Vector3(0.12f * s.w, s.h - 0.4f, 0.03f), glass, shadows: false);
                    for (int i = 0; i < 40; i++)
                    {
                        float x = (float)s.rng.NextDouble() < 0.6 ? 0.3f * s.w + (float)s.rng.NextDouble() * 0.16f * s.w : -0.47f * s.w + (float)s.rng.NextDouble() * 0.1f * s.w;
                        CineKit.Box(r, new Vector3(x, 0.5f + (float)s.rng.NextDouble() * 2.5f, s.d * 0.5f - 0.05f), new Vector3(0.05f, 0.08f, 0.01f), CineKit.Glow(Color.HSVToRGB(0.1f + (float)s.rng.NextDouble() * 0.5f, 0.4f, 1f), 2.5f), shadows: false);
                    }
                    Sofa(s, new Vector3(-0.3f * s.w, 0f, -0.36f * s.d), 0f, new Color(0.35f, 0.05f, 0.08f));
                    Plant(s, new Vector3(0.44f * s.w, 0f, -0.42f * s.d));
                    Plant(s, new Vector3(-0.44f * s.w, 0f, -0.42f * s.d));
                    break;
                }
                case 3:
                    for (int i = 0; i < 6; i++) Solid(r, new Vector3(-0.44f * s.w + i * 0.65f, 1f, -s.d * 0.5f + 0.3f), new Vector3(0.6f, 2f, 0.5f), CineKit.Lit(new Color(0.25f, 0.28f, 0.3f), 0.8f, 0.5f));
                    Solid(r, new Vector3(0.4f * s.w, 0.5f, -0.4f * s.d), new Vector3(2.4f, 1f, 1.2f), CineKit.Lit(new Color(0.15f, 0.18f, 0.12f), 0.5f, 0.4f));
                    Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "HALE SECURITY  //  WE HOLD THE LINE", 0.26f, accent, 9f);
                    break;
                case 4:
                    Solid(r, new Vector3(-0.38f * s.w, 0.45f, -0.36f * s.d), new Vector3(0.8f, 0.9f, 2f), CineKit.Lit(new Color(0.75f, 0.78f, 0.8f), 0.8f, 0.6f));
                    Shelf(s, new Vector3(-0.42f * s.w, 0f, s.d * 0.5f - 0.4f), 180f, 2.2f, 2.2f, CineKit.Lit(new Color(0.8f, 0.82f, 0.82f), 0.5f, 0.6f), 0.15f);
                    Plant(s, new Vector3(0.44f * s.w, 0f, -0.42f * s.d));
                    Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "DR. KALISKY  //  BY APPOINTMENT", 0.24f, accent, 9f);
                    break;
            }
            Lamps(s, v == 2 ? Warm : v == 3 ? new Color(1f, 0.92f, 0.85f) : Cool, v == 2 ? 1f : 1.3f, 3, 2);
            return s.a;
        }

        // ================================================================== houses (0 family home, 1 show home, 2 garden party, 3 tenement, 4 the old flat)

        static StoryArena House(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            int v = m.variant;
            bool slums = v >= 3;
            var floor = CineKit.Lit(slums ? new Color(0.22f, 0.17f, 0.13f) : v == 1 ? new Color(0.62f, 0.55f, 0.45f) : new Color(0.42f, 0.32f, 0.22f), 0f, slums ? 0.25f : 0.6f);
            var wall = CineKit.Lit(slums ? new Color(0.38f, 0.36f, 0.3f) : v == 2 ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.7f, 0.66f, 0.58f), 0f, 0.2f);
            var accent = slums ? new Color(1f, 0.6f, 0.25f) : v == 2 ? new Color(1f, 0.55f, 0.75f) : new Color(0.55f, 1f, 0.6f);
            string name = v switch { 1 => "Show Home", 2 => "Garden Party", 3 => "Tenement 4B", 4 => "The Old Flat", _ => "Unit 12" };
            var s = NewShell(m, name, above, exit, exitRot, v == 4 ? 22f : 28f, v == 4 ? 18f : 22f, 3f, floor, wall, CineKit.Lit(slums ? new Color(0.3f, 0.28f, 0.24f) : new Color(0.85f, 0.85f, 0.82f)), accent, "FRONT DOOR");
            var r = s.root;
            // Interior walls make rooms: a partition across the middle with three doorways.
            float zMid = 0.05f * s.d;
            Partition(s, new Vector3(-s.w * 0.5f, 0f, zMid), new Vector3(-0.3f * s.w - 1f, 0f, zMid), s.h, wall);
            Partition(s, new Vector3(-0.3f * s.w + 1f, 0f, zMid), new Vector3(-0.06f * s.w, 0f, zMid), s.h, wall);
            Partition(s, new Vector3(0.06f * s.w, 0f, zMid), new Vector3(0.3f * s.w - 1f, 0f, zMid), s.h, wall);
            Partition(s, new Vector3(0.3f * s.w + 1f, 0f, zMid), new Vector3(s.w * 0.5f, 0f, zMid), s.h, wall);
            // Front room: sofas and a table (cover); back rooms: kitchen counter, beds.
            var sofa = slums ? new Color(0.3f, 0.25f, 0.18f) : v == 1 ? new Color(0.85f, 0.82f, 0.75f) : new Color(0.25f, 0.35f, 0.5f);
            Sofa(s, s.L(CoverSlots[0].x, CoverSlots[0].y), 0f, sofa);
            Sofa(s, s.L(CoverSlots[1].x, CoverSlots[1].y), 0f, sofa);
            Table(s, s.L(0f, -0.3f), 1.1f, CineKit.Lit(new Color(0.35f, 0.24f, 0.15f), 0f, 0.5f));
            var counter = CineKit.Lit(slums ? new Color(0.3f, 0.3f, 0.28f) : new Color(0.9f, 0.9f, 0.88f), 0.1f, 0.6f);
            Solid(r, s.L(CoverSlots[2].x, CoverSlots[2].y, 0.48f), new Vector3(1.2f, 0.96f, 2.4f), counter);
            Solid(r, s.L(CoverSlots[3].x, CoverSlots[3].y, 0.3f), new Vector3(1.6f, 0.6f, 2.1f), CineKit.Lit(slums ? new Color(0.45f, 0.4f, 0.35f) : new Color(0.75f, 0.78f, 0.85f), 0f, 0.3f));
            Solid(r, s.L(CoverSlots[4].x, CoverSlots[4].y, 0.45f), new Vector3(2f, 0.9f, 0.8f), CineKit.Lit(new Color(0.3f, 0.2f, 0.12f), 0f, 0.5f));
            // The fridge with the kid's drawing (Collection Day), family photos.
            Solid(r, new Vector3(-0.44f * s.w, 0.9f, 0.38f * s.d), new Vector3(0.8f, 1.8f, 0.7f), CineKit.Lit(new Color(0.85f, 0.86f, 0.88f), 0.3f, 0.6f));
            CineKit.Box(r, new Vector3(-0.44f * s.w + 0.41f, 1.2f, 0.38f * s.d), new Vector3(0.01f, 0.3f, 0.22f), CineKit.Lit(new Color(0.95f, 0.92f, 0.7f)), shadows: false);
            for (int i = 0; i < 4; i++)
                CineKit.Box(r, new Vector3(0.3f * s.w + i * 0.6f, 1.6f, -s.d * 0.5f + 0.02f), new Vector3(0.4f, 0.3f, 0.02f), CineKit.Lit(Color.HSVToRGB((float)s.rng.NextDouble(), 0.3f, 0.5f)), shadows: false);
            if (v == 2)
            {
                // The garden party: string lights, a long table, the lawn painted green under the windows.
                for (int i = 0; i < 18; i++)
                    CineKit.Ball(r, new Vector3(-s.w * 0.45f + i * s.w * 0.9f / 17f, s.h - 0.35f - Mathf.Sin(i * 0.7f) * 0.15f, -0.25f * s.d), 0.12f, CineKit.Glow(Color.HSVToRGB(i * 0.13f % 1f, 0.5f, 1f), 3f));
                Plant(s, new Vector3(-0.44f * s.w, 0f, -0.42f * s.d), 1.2f);
                Plant(s, new Vector3(0.44f * s.w, 0f, -0.42f * s.d), 1.2f);
            }
            if (slums)
            {
                // Peeling paint, a mattress on the floor, a barrel with a fire in it.
                CineKit.Box(r, new Vector3(0.36f * s.w, 0.1f, -0.38f * s.d), new Vector3(1.5f, 0.2f, 2f), CineKit.Lit(new Color(0.5f, 0.45f, 0.35f)));
                Drum(s, new Vector3(-0.42f * s.w, 0f, -0.4f * s.d), 0.6f, 0.9f, CineKit.Lit(new Color(0.3f, 0.15f, 0.08f), 0.6f, 0.3f));
                CineKit.Fire(r, new Vector3(-0.42f * s.w, 0.9f, -0.4f * s.d), 0.6f, 2f);
            }
            Lamps(s, Warm, slums ? 0.7f : 1.2f, 3, 2, false);
            return s.a;
        }

        // ================================================================== yards (0 freight yard, 1 Slums main street) — open air

        static StoryArena Yard(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            bool street = m.variant == 1;
            var ground = CineKit.Lit(new Color(0.1f, 0.1f, 0.11f), 0.2f, 0.8f);   // wet asphalt
            var fence = CineKit.Lit(street ? new Color(0.25f, 0.2f, 0.17f) : new Color(0.3f, 0.32f, 0.3f), 0.5f, 0.3f);
            var accent = street ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.7f, 0.2f);
            var s = NewShell(m, street ? "Main Street Cordon" : "Freight Yard", above, exit, exitRot, 36f, 30f, street ? 6f : 3.5f, ground, fence, null, accent, street ? "ALLEY" : "GATE", true);
            var r = s.root;
            if (!street)
            {
                // Containers (cover and walls), a broken-down van, floodlights.
                var colors = new[] { new Color(0.6f, 0.15f, 0.1f), new Color(0.1f, 0.3f, 0.55f), new Color(0.2f, 0.45f, 0.25f), new Color(0.65f, 0.5f, 0.12f) };
                for (int i = 0; i < CoverSlots.Length; i++)
                {
                    var p = s.L(CoverSlots[i].x, CoverSlots[i].y);
                    Solid(r, p + Vector3.up * 1.3f, new Vector3(2.4f, 2.6f, 5.4f), CineKit.Lit(colors[i % colors.Length], 0.5f, 0.35f), i % 2 == 0 ? 90f : 0f);
                }
                Car(s, s.L(0f, -0.3f), 90f, CityCarFactory.Kind.Van, new Color(0.85f, 0.88f, 0.9f));
                // The van's name on its side facing the gate (it was written inside the van).
                CineKit.Text3D(r, s.L(0f, -0.3f, 1.4f) + new Vector3(0f, 0f, -1.06f), Vector3.back, "HSC MEDICAL COURIER", 0.15f, new Color(0.3f, 0.85f, 1f), DeviceFonts.Display, 3f);
            }
            else
            {
                // Barricades, burning barrels, street lamps, shop fronts painted on the walls.
                var concrete = CineKit.Lit(new Color(0.45f, 0.45f, 0.43f), 0f, 0.3f);
                foreach (var c in CoverSlots)
                {
                    var p = s.L(c.x, c.y);
                    Solid(r, p + Vector3.up * 0.5f, new Vector3(2.6f, 1f, 0.7f), concrete, (float)s.rng.NextDouble() * 30f - 15f);
                    CineKit.Box(r, p + Vector3.up * 1.02f, new Vector3(2.6f, 0.06f, 0.72f), CineKit.Glow(new Color(1f, 0.25f, 0.2f), 2f), shadows: false);
                }
                foreach (var p in new[] { s.L(-0.3f, -0.35f), s.L(0.3f, 0.4f), s.L(-0.1f, 0.42f) })
                {
                    Drum(s, p, 0.6f, 0.9f, CineKit.Lit(new Color(0.3f, 0.15f, 0.08f), 0.6f, 0.3f));
                    CineKit.Fire(r, p + Vector3.up * 0.9f, 0.6f, 2.5f);
                }
                for (int i = 0; i < 6; i++)
                {
                    float x = -s.w * 0.4f + i * s.w * 0.16f;
                    CineKit.Box(r, new Vector3(x, 2.5f, s.d * 0.5f - 0.05f), new Vector3(4f, 2.6f, 0.05f), CineKit.Glow(Color.HSVToRGB((float)s.rng.NextDouble(), 0.6f, 0.4f), 0.8f), shadows: false);
                }
                Sign(s, new Vector3(0f, 5.2f, s.d * 0.5f - 0.08f), Vector3.forward, "HSC CORDON  //  REMAIN CALM", 0.5f, accent, 14f);
            }
            foreach (var p in new[] { new Vector3(-s.w * 0.45f, 0f, -s.d * 0.45f), new Vector3(s.w * 0.45f, 0f, -s.d * 0.45f), new Vector3(-s.w * 0.45f, 0f, s.d * 0.45f), new Vector3(s.w * 0.45f, 0f, s.d * 0.45f) })
            {
                CineKit.Box(r, p + Vector3.up * 3.5f, new Vector3(0.2f, 7f, 0.2f), CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.7f, 0.4f));
                CineKit.SpotAt(r, p + Vector3.up * 7f, new Vector3(p.x * 0.3f, 0f, p.z * 0.3f), street ? new Color(1f, 0.85f, 0.65f) : Cool, 1.6f, 75f);
            }
            return s.a;
        }

        // ================================================================== the hacker's den (S02)

        static StoryArena Den(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var green = new Color(0.3f, 1f, 0.6f);
            var s = NewShell(m, "Vex's Den", above, exit, exitRot, 28f, 22f, 3.4f, CineKit.Lit(new Color(0.08f, 0.09f, 0.09f), 0.3f, 0.6f),
                             CineKit.Lit(new Color(0.12f, 0.13f, 0.13f), 0.2f, 0.3f), CineKit.Lit(new Color(0.05f, 0.05f, 0.05f)), green, "STAIRS", false, -40f);
            var r = s.root;
            var rack = CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.7f, 0.5f);
            foreach (var c in CoverSlots)
            {
                var p = s.L(c.x, c.y);
                Solid(r, p + Vector3.up * 1f, new Vector3(0.8f, 2f, 1.6f), rack);
                for (int k = 0; k < 8; k++)
                    CineKit.Box(r, p + new Vector3(0.41f, 0.25f + k * 0.22f, -0.6f + (float)s.rng.NextDouble() * 1.2f), new Vector3(0.01f, 0.03f, 0.05f), CineKit.Glow(k % 3 == 0 ? new Color(1f, 0.3f, 0.2f) : green, 3f), shadows: false);
            }
            // The wall of monitors over Vex's rig, cables on the floor.
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                    CineKit.Box(r, new Vector3(0.2f * s.w + (i - 1.5f) * 0.9f, 1.4f + j * 0.6f, s.d * 0.5f - 0.05f), new Vector3(0.8f, 0.5f, 0.04f), CineKit.Glow(new Color(0.05f, 0.3f, 0.15f) * (0.6f + (float)s.rng.NextDouble()), 1.6f), shadows: false);
            for (int i = 0; i < 14; i++)
                CineKit.Box(r, new Vector3(-0.45f * s.w + (float)s.rng.NextDouble() * 0.9f * s.w, 0.02f, -0.4f * s.d + (float)s.rng.NextDouble() * 0.8f * s.d), new Vector3(0.05f, 0.04f, 2f + (float)s.rng.NextDouble() * 3f),
                            CineKit.Lit(new Color(0.03f, 0.03f, 0.03f)), Quaternion.Euler(0f, (float)s.rng.NextDouble() * 180f, 0f), false);
            Sign(s, new Vector3(0f, 2.8f, -s.d * 0.5f + 0.03f), Vector3.back, "VEX WAS HERE  //  HSC CAN'T SEE YOU", 0.24f, green, 9f);
            Lamps(s, new Color(0.6f, 1f, 0.75f), 0.6f, 3, 2, false);
            return s.a;
        }

        // ================================================================== the relay station server room

        static StoryArena ServerRoom(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var blue = new Color(0.35f, 0.75f, 1f);
            var s = NewShell(m, "Relay Station", above, exit, exitRot, 30f, 24f, 4f, CineKit.Lit(new Color(0.3f, 0.32f, 0.35f), 0.3f, 0.6f),
                             CineKit.Lit(new Color(0.22f, 0.24f, 0.27f), 0.3f, 0.3f), CineKit.Lit(new Color(0.1f, 0.1f, 0.12f)), blue, "EXIT");
            var r = s.root;
            var rack = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.8f, 0.55f);
            foreach (var c in CoverSlots)
            {
                var p = s.L(c.x, c.y);
                Solid(r, p + Vector3.up * 1.1f, new Vector3(2.4f, 2.2f, 0.9f), rack);
                for (int k = 0; k < 10; k++)
                    CineKit.Box(r, p + new Vector3(-1f + (float)s.rng.NextDouble() * 2f, 0.3f + (float)s.rng.NextDouble() * 1.7f, -0.46f), new Vector3(0.04f, 0.02f, 0.01f), CineKit.Glow(blue, 3f), shadows: false);
            }
            // Raised floor tiles, cable trays overhead, an old broadcast desk.
            for (int i = -6; i <= 6; i++)
                CineKit.Box(r, new Vector3(i * 2.2f, 0.004f, 0f), new Vector3(0.03f, 0.005f, s.d), CineKit.Lit(new Color(0.18f, 0.2f, 0.22f)), shadows: false);
            for (int i = -2; i <= 2; i++)
                CineKit.Box(r, new Vector3(i * 5f, s.h - 0.4f, 0f), new Vector3(0.5f, 0.1f, s.d), CineKit.Lit(new Color(0.3f, 0.32f, 0.34f), 0.8f, 0.5f), shadows: false);
            Sign(s, new Vector3(0f, 3.1f, s.d * 0.5f - 0.03f), Vector3.forward, "RELAY 3  //  BORN, BUILT, AUGMENTED OR ASSEMBLED", 0.24f, new Color(0.8f, 0.5f, 1f), 12f);
            Lamps(s, Cool, 1.1f, 3, 2);
            return s.a;
        }

        // ================================================================== pawn shops (0 Subs pawn, 1 Rich jeweller)

        static StoryArena Pawn(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            bool lux = m.variant == 1;
            var accent = lux ? new Color(1f, 0.82f, 0.4f) : new Color(1f, 0.3f, 0.5f);
            var s = NewShell(m, lux ? "Vogel & Daughter" : "Cash 4 Anything", above, exit, exitRot, 24f, 18f, 3.4f,
                             CineKit.Lit(lux ? new Color(0.12f, 0.1f, 0.09f) : new Color(0.3f, 0.26f, 0.2f), 0.1f, lux ? 0.9f : 0.35f),
                             CineKit.Lit(lux ? new Color(0.1f, 0.08f, 0.07f) : new Color(0.42f, 0.38f, 0.3f), 0f, 0.3f),
                             CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), accent, "STREET");
            var r = s.root;
            var glass = CineKit.Lit(new Color(0.7f, 0.85f, 0.9f), 0.2f, 0.95f);
            var baseM = CineKit.Lit(lux ? new Color(0.08f, 0.06f, 0.05f) : new Color(0.25f, 0.17f, 0.1f), 0.3f, 0.6f);
            foreach (var c in CoverSlots)
            {
                var p = s.L(c.x, c.y);
                Solid(r, p + Vector3.up * 0.45f, new Vector3(2f, 0.9f, 0.8f), baseM);
                CineKit.Box(r, p + Vector3.up * 1.12f, new Vector3(1.96f, 0.44f, 0.76f), glass, shadows: false);
                for (int k = 0; k < 4; k++)
                    CineKit.Box(r, p + new Vector3(-0.7f + k * 0.45f, 0.95f, 0f), Vector3.one * 0.1f, CineKit.Lit(lux ? new Color(1f, 0.8f, 0.35f) : Color.HSVToRGB((float)s.rng.NextDouble(), 0.4f, 0.6f), lux ? 1f : 0.2f, 0.8f), shadows: false);
            }
            if (!lux)
            {
                for (int i = 0; i < 3; i++) Shelf(s, new Vector3(-0.38f * s.w + i * 2.4f, 0f, -s.d * 0.5f + 0.4f), 0f, 2.2f, 2.2f, CineKit.Lit(new Color(0.3f, 0.2f, 0.12f)));
                Shelf(s, new Vector3(s.w * 0.5f - 0.4f, 0f, 0.34f * s.d), -90f, 3.5f, 2.2f, CineKit.Lit(new Color(0.3f, 0.2f, 0.12f)));
                Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "CASH 4 ANYTHING  //  WE BUY GOLD  //  WE BUY CHROME", 0.22f, accent, 10f);
            }
            else
            {
                for (int i = 0; i < 6; i++)
                    CineKit.Box(r, new Vector3(-0.4f * s.w + i * 1.5f, 1.6f, -s.d * 0.5f + 0.03f), new Vector3(0.6f, 0.6f, 0.02f), CineKit.Lit(new Color(0.85f, 0.75f, 0.5f), 1f, 0.8f), shadows: false);
                Plant(s, new Vector3(0.44f * s.w, 0f, -0.42f * s.d));
                Sign(s, new Vector3(0f, 2.8f, s.d * 0.5f - 0.03f), Vector3.forward, "VOGEL & DAUGHTER  //  FINE WATCHES SINCE 2981", 0.22f, accent, 10f);
            }
            Lamps(s, lux ? Warm : new Color(1f, 0.9f, 0.75f), lux ? 1.3f : 1f, 3, 2, !lux);
            return s.a;
        }
    }
}
