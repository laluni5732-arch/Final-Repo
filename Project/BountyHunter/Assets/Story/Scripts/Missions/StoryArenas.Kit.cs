using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// The arenas of the forty missions: one builder per kind of place (a garage, a warehouse, a lab, an office,
    /// a house, a freight yard...). They all share one plan so the runner knows where things go: you come in by the
    /// door in the south wall; enemies stand around the middle and the north half; reinforcements come in by the side
    /// doors (<see cref="StoryArena.waveSpots"/>); the boss waits by the north wall; the objective prop stands at the
    /// north wall, right of centre (<see cref="StoryArena.lootSpot"/>); props you use three of go along the walls.
    /// </summary>
    public static partial class StoryArenas
    {
        /// <summary>Builds the arena for <paramref name="m"/> above its door (or on the hotel roof).</summary>
        public static StoryArena Build(MissionDef m, Vector3 above, Vector3 outward, Vector3 exit, Quaternion exitRot, string facility)
        {
            StoryArena a;
            switch (m.arena)
            {
                case ArenaKind.Hospital: a = Hospital(above, exit, exitRot); break;
                case ArenaKind.Bar: a = Bar(above, exit, exitRot); break;
                case ArenaKind.Penthouse: a = Penthouse(above, exit, exitRot, facility); break;
                case ArenaKind.Roof: a = Roof(above, outward, exit, exitRot, facility); break;
                case ArenaKind.Garage: a = Garage(m, above, exit, exitRot); break;
                case ArenaKind.Warehouse: a = Warehouse(m, above, exit, exitRot); break;
                case ArenaKind.Lab: a = Lab(m, above, exit, exitRot); break;
                case ArenaKind.Office: a = Office(m, above, exit, exitRot); break;
                case ArenaKind.House: a = House(m, above, exit, exitRot); break;
                case ArenaKind.Yard: a = Yard(m, above, exit, exitRot); break;
                case ArenaKind.Den: a = Den(m, above, exit, exitRot); break;
                case ArenaKind.ServerRoom: a = ServerRoom(m, above, exit, exitRot); break;
                case ArenaKind.Pawn: a = Pawn(m, above, exit, exitRot); break;
                case ArenaKind.Pit: a = Pit(m, above, exit, exitRot); break;
                case ArenaKind.Tunnel: a = Tunnel(m, above, exit, exitRot); break;
                case ArenaKind.Kitchen: a = Kitchen(m, above, exit, exitRot); break;
                case ArenaKind.Scrapyard: a = Scrapyard(m, above, exit, exitRot); break;
                case ArenaKind.Club: a = Club(m, above, exit, exitRot); break;
                case ArenaKind.Mansion: a = Mansion(m, above, exit, exitRot); break;
                case ArenaKind.Vault: a = Vault(m, above, exit, exitRot); break;
                case ArenaKind.Lobby: a = Lobby(m, above, exit, exitRot, facility); break;
                default: a = Warehouse(m, above, exit, exitRot); break;
            }
            if (a == null) return null;
            if (!string.IsNullOrEmpty(m.caption)) a.caption = m.caption;
            if (m.interiorless) a.interior = false;
            if (m.hazards) Hazards(a);
            if (m.dim < 0.999f) Dim(a.root, m.dim);
            Tidy(a);   // spots off the furniture (deterministic: a crewmate's copy of the arena gets the same)
            return a;
        }

        /// <summary>A gloomier room: every light under <paramref name="root"/> at <paramref name="k"/>.</summary>
        static void Dim(Transform root, float k)
        {
            foreach (var l in root.GetComponentsInChildren<Light>(true)) l.intensity *= Mathf.Clamp(k, 0.2f, 1f);
        }

        // ================================================================== the shared plan

        /// <summary>One arena under construction: its root and its inside measurements.</summary>
        sealed class Shell
        {
            public StoryArena a;
            public Transform root;
            public float w, d, h;
            public Color accent;
            public System.Random rng;

            public Vector3 L(float fx, float fz, float y = 0f) => new Vector3(fx * w, y, fz * d);
        }

        /// <summary>The five spots for cover (fractions of width / depth), clear of the enemy, prop and door spots.</summary>
        static readonly Vector2[] CoverSlots =
        {
            new Vector2(-0.22f, -0.18f), new Vector2(0.22f, -0.18f), new Vector2(-0.4f, 0.22f), new Vector2(0.4f, 0.22f), new Vector2(0f, 0.17f),
        };

        static Shell NewShell(MissionDef m, string name, Vector3 above, Vector3 exit, Quaternion exitRot, float w, float d, float h,
                              Material floor, Material wall, Material ceiling, Color trim, string exitLabel, bool open = false, float yOffset = 0f)
        {
            var a = new StoryArena { id = m.id, caption = m.caption ?? name.ToUpperInvariant(), exit = exit, exitRot = exitRot, interior = !open };
            var root = a.root = NewRoot(name, new Vector3(above.x, InteriorHeight + yOffset, above.z), 0f);
            a.floorY = root.position.y;
            var s = new Shell { a = a, root = root, w = w, d = d, h = h, accent = trim, rng = new System.Random(m.id.GetHashCode() ^ m.variant) };
            if (open) OpenLot(root, w, d, h, floor, wall);
            else Room(root, w, d, h, floor, wall, ceiling, CineKit.Glow(trim, 2f));
            a.exitDoor = ExitDoor(root, new Vector3(0f, 0f, -d * 0.5f + 0.06f), 0f, trim, exitLabel, null, null);
            a.spawn = root.TransformPoint(new Vector3(0f, 0.05f, -d * 0.5f + 2.4f));
            a.spawnRot = root.rotation;
            a.enemySpots.AddRange(new[]
            {
                P(root, -0.3f * w, 0f), P(root, 0.3f * w, 0f), P(root, -0.15f * w, 0.2f * d), P(root, 0.15f * w, 0.2f * d),
                P(root, 0f, 0.3f * d), P(root, -0.36f * w, 0.33f * d), P(root, 0.36f * w, 0.33f * d), P(root, 0f, 0.06f * d),
            });
            a.waveSpots.AddRange(new[] { P(root, -w * 0.5f + 1.2f, 0.1f * d), P(root, w * 0.5f - 1.2f, 0.1f * d), P(root, -0.2f * w, d * 0.5f - 1.2f) });
            a.bossSpot = P(root, 0f, 0.38f * d);
            a.hasLootSpot = true;
            a.lootSpot = Spot(root, 0.25f * w, d * 0.5f - 0.9f, 180f);
            a.useSpots.Add(Spot(root, -w * 0.5f + 0.9f, -0.1f * d, 90f));
            a.useSpots.Add(Spot(root, w * 0.5f - 0.9f, -0.1f * d, -90f));
            a.useSpots.Add(Spot(root, -0.3f * w, d * 0.5f - 0.9f, 180f));
            a.useSpots.Add(Spot(root, -w * 0.5f + 0.9f, 0.3f * d, 90f));
            a.SetInner(w, d, Mathf.Max(h, 3f));
            KeepDoorClear(a, -d * 0.5f);
            // The side doors the reinforcements use (mission props keep out of the way in front of them).
            if (!open)
            {
                WaveDoor(s, new Vector3(-w * 0.5f + 0.05f, 0f, 0.1f * d), 90f);
                WaveDoor(s, new Vector3(w * 0.5f - 0.05f, 0f, 0.1f * d), -90f);
                WaveDoor(s, new Vector3(-0.2f * w, 0f, d * 0.5f - 0.05f), 180f);
                a.keepClear.Add(new Bounds(new Vector3(-w * 0.5f + 1.1f, 1.4f, 0.1f * d), new Vector3(2.2f, 2.8f, 2.6f)));
                a.keepClear.Add(new Bounds(new Vector3(w * 0.5f - 1.1f, 1.4f, 0.1f * d), new Vector3(2.2f, 2.8f, 2.6f)));
                a.keepClear.Add(new Bounds(new Vector3(-0.2f * w, 1.4f, d * 0.5f - 1.1f), new Vector3(2.6f, 2.8f, 2.2f)));
            }
            return s;
        }

        /// <summary>A pose on the floor (local x, z) whose front (+Z) faces <paramref name="yaw"/>.</summary>
        static Pose Spot(Transform root, float x, float z, float yaw) =>
            new Pose(root.TransformPoint(new Vector3(x, 0f, z)), root.rotation * Quaternion.Euler(0f, yaw, 0f));

        /// <summary>An open-air lot: ground, a fence or wall of <paramref name="h"/> around it, invisible walls above that. No ceiling.</summary>
        static void OpenLot(Transform p, float w, float d, float h, Material ground, Material fence)
        {
            ShellPiece(p, new Vector3(0f, -0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), ground, false);
            ShellPiece(p, new Vector3(0f, h * 0.5f, d * 0.5f + 0.15f), new Vector3(w + 0.6f, h, 0.3f), fence);
            ShellPiece(p, new Vector3(0f, h * 0.5f, -d * 0.5f - 0.15f), new Vector3(w + 0.6f, h, 0.3f), fence);
            ShellPiece(p, new Vector3(w * 0.5f + 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), fence);
            ShellPiece(p, new Vector3(-w * 0.5f - 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), fence);
            const float top = 14f;
            Block(p, new Vector3(0f, h + top * 0.5f, d * 0.5f + 0.2f), new Vector3(w + 1f, top, 0.4f));
            Block(p, new Vector3(0f, h + top * 0.5f, -d * 0.5f - 0.2f), new Vector3(w + 1f, top, 0.4f));
            Block(p, new Vector3(w * 0.5f + 0.2f, h + top * 0.5f, 0f), new Vector3(0.4f, top, d + 1f));
            Block(p, new Vector3(-w * 0.5f - 0.2f, h + top * 0.5f, 0f), new Vector3(0.4f, top, d + 1f));
            // A skyline painted on the dark beyond the fence, so the lot doesn't float in nothing.
            var rng = new System.Random(77);
            var tower = CineKit.Lit(new Color(0.04f, 0.045f, 0.06f), 0.2f, 0.4f);
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0f, side * 90f, 0f);
                float len = side % 2 == 0 ? w : d, dist = (side % 2 == 0 ? d : w) * 0.5f + 18f;
                for (float x = -len * 0.6f; x < len * 0.6f; x += 7f + (float)rng.NextDouble() * 6f)
                {
                    float th = 18f + (float)rng.NextDouble() * 40f, tw = 5f + (float)rng.NextDouble() * 6f;
                    CineKit.Box(p, rot * new Vector3(x, th * 0.5f - 6f, dist + (float)rng.NextDouble() * 10f), rot * new Vector3(tw, th, tw), tower, shadows: false);
                    for (int k = 0; k < 6; k++)
                        CineKit.Box(p, rot * new Vector3(x + ((float)rng.NextDouble() - 0.5f) * tw * 0.8f, (float)rng.NextDouble() * th - 4f, dist - tw * 0.5f - 0.05f),
                                    new Vector3(0.6f, 0.4f, 0.6f), CineKit.Glow(Color.HSVToRGB(0.05f + (float)rng.NextDouble() * 0.6f, 0.4f, 1f), 1.5f), shadows: false);
                }
            }
        }

        /// <summary>A shut door in a wall that reinforcements burst out of (at <paramref name="c"/>, facing into the room).</summary>
        static void WaveDoor(Shell s, Vector3 c, float yaw)
        {
            var t = new GameObject("Side Door").transform;
            t.SetParent(s.root, false);
            t.localPosition = c;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CineKit.Box(t, new Vector3(0f, 1.1f, 0.02f), new Vector3(1.3f, 2.2f, 0.06f), CineKit.Lit(new Color(0.1f, 0.1f, 0.11f), 0.6f, 0.45f));
            CineKit.Box(t, new Vector3(0f, 2.28f, 0.04f), new Vector3(1.4f, 0.06f, 0.06f), CineKit.Glow(new Color(1f, 0.2f, 0.15f), 2.5f), shadows: false);
            CineKit.Box(t, new Vector3(0.48f, 1.05f, 0.06f), new Vector3(0.06f, 0.2f, 0.04f), CineKit.Lit(new Color(0.6f, 0.6f, 0.62f), 1f, 0.7f), shadows: false);
        }

        // ================================================================== kit pieces

        static readonly Color Warm = new Color(1f, 0.84f, 0.64f);
        static readonly Color Cool = new Color(0.82f, 0.92f, 1f);

        /// <summary>Ceiling lamps over the room: a glowing fitting and a light that gives about <paramref name="lux"/> on the floor.</summary>
        static void Lamps(Shell s, Color c, float lux, int nx = 3, int nz = 2, bool panel = true)
        {
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = (nx == 1 ? 0f : -0.33f + 0.66f * i / (nx - 1)) * s.w;
                    float z = (nz == 1 ? 0f : -0.25f + 0.55f * j / (nz - 1)) * s.d;
                    var pos = new Vector3(x, s.h - 0.15f, z);
                    if (panel) CineKit.Box(s.root, pos + Vector3.up * 0.08f, new Vector3(1.8f, 0.04f, 0.5f), CineKit.Glow(c, 2.2f), shadows: false);
                    else CineKit.Ball(s.root, pos, 0.3f, CineKit.Glow(c, 3f));
                    CineKit.PointAt(s.root, pos + Vector3.down * 0.2f, c, lux, s.h);
                }
        }

        /// <summary>A hanging industrial lamp: a cable, a cone shade, light down.</summary>
        static void Hanging(Shell s, Vector3 at, Color c, float lux)
        {
            CineKit.Box(s.root, new Vector3(at.x, (s.h + at.y) * 0.5f, at.z), new Vector3(0.02f, s.h - at.y, 0.02f), CineKit.Lit(new Color(0.05f, 0.05f, 0.05f)), shadows: false);
            CineKit.Pillar(s.root, at, 0.55f, 0.25f, CineKit.Lit(new Color(0.15f, 0.16f, 0.14f), 0.7f, 0.5f), false);
            CineKit.Ball(s.root, at, 0.2f, CineKit.Glow(c, 3.5f));
            CineKit.PointAt(s.root, at + Vector3.down * 0.15f, c, lux, at.y);
        }

        static GameObject Crate(Shell s, Vector3 pos, Vector3 size, Material m, float yaw = 0f) => Solid(s.root, pos + Vector3.up * size.y * 0.5f, size, m, yaw);

        /// <summary>A stack of two or three crates (cover), as one object.</summary>
        static void Crates(Shell s, Vector3 pos, Material a, Material b)
        {
            float yaw = (float)s.rng.NextDouble() * 30f - 15f;
            var t = new GameObject("Crates").transform;
            t.SetParent(s.root, false);
            t.localPosition = pos;
            // The second crate goes east of the first, unless that puts it in the east wall (the narrow service tunnel).
            float side = pos.x + 1.65f > s.w * 0.5f - 0.1f ? -1f : 1f;
            Solid(t, new Vector3(0f, 0.55f, 0f), new Vector3(1.3f, 1.1f, 1.3f), a, yaw);
            Solid(t, new Vector3(0.9f * side, 0.45f, 0.3f), new Vector3(1f, 0.9f, 1f), b, yaw + 10f);
            if (s.rng.NextDouble() < 0.6) Solid(t, new Vector3(0.1f * side, 1.5f, 0.05f), new Vector3(1f, 0.8f, 1f), b, yaw - 8f);
        }

        /// <summary>A solid cylinder with a collider (columns, drums, tanks).</summary>
        static GameObject Drum(Shell s, Vector3 pos, float dia, float height, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Drum";
            go.transform.SetParent(s.root, false);
            go.transform.localPosition = pos + Vector3.up * height * 0.5f;
            go.transform.localScale = new Vector3(dia, height * 0.5f, dia);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (height < dia)
            {
                // A squat cylinder's capsule collider is a ball as wide as the cylinder (a table top was a 1.2 m sphere you
                // bumped into over the table): a box the cylinder's size instead.
                var cap = go.GetComponent<CapsuleCollider>();
                if (cap != null) { cap.enabled = false; UnityEngine.Object.Destroy(cap); }
                go.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            }
            return go;
        }

        /// <summary>A parked car (real city car model, solid).</summary>
        static void Car(Shell s, Vector3 pos, float yaw, CityCarFactory.Kind kind, Color paint)
        {
            var t = new GameObject("Parked Car").transform;
            t.SetParent(s.root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            try { Vehicles.CarDisplay.Build(t, kind, CineKit.Lit(paint, 0.55f, 0.8f), true); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Solid(t, new Vector3(0f, 0.7f, 0f), new Vector3(1.9f, 1.4f, 4.4f), CineKit.Lit(paint, 0.5f, 0.7f));
            }
        }

        /// <summary>A shelf unit against a wall (solid), stocked with boxes.</summary>
        static void Shelf(Shell s, Vector3 pos, float yaw, float len, float height, Material frame, float itemSat = 0.5f)
        {
            var t = new GameObject("Shelf").transform;
            t.SetParent(s.root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Solid(t, new Vector3(0f, height * 0.5f, 0f), new Vector3(len, height, 0.55f), CineKit.Lit(new Color(0.06f, 0.06f, 0.06f)), 0f, false);
            int rows = Mathf.Max(2, Mathf.RoundToInt(height / 0.55f));
            for (int r = 0; r <= rows; r++)
                CineKit.Box(t, new Vector3(0f, 0.08f + r * (height - 0.1f) / rows, 0.02f), new Vector3(len + 0.04f, 0.04f, 0.6f), frame);
            for (int r = 0; r < rows; r++)
                for (float x = -len * 0.5f + 0.25f; x < len * 0.5f - 0.2f; x += 0.3f + (float)s.rng.NextDouble() * 0.4f)
                {
                    if (s.rng.NextDouble() < 0.25) continue;
                    float bh = 0.15f + (float)s.rng.NextDouble() * 0.3f;
                    var c = Color.HSVToRGB((float)s.rng.NextDouble(), itemSat * (float)s.rng.NextDouble(), 0.3f + (float)s.rng.NextDouble() * 0.5f);
                    CineKit.Box(t, new Vector3(x, 0.1f + r * (height - 0.1f) / rows + bh * 0.5f, 0.04f), new Vector3(0.22f + (float)s.rng.NextDouble() * 0.2f, bh, 0.35f), CineKit.Lit(c, 0f, 0.3f), shadows: false);
                }
        }

        /// <summary>A desk with a glowing monitor (solid).</summary>
        static void Desk(Shell s, Vector3 pos, float yaw, Material top, Color screen)
        {
            var t = new GameObject("Desk").transform;
            t.SetParent(s.root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Solid(t, new Vector3(0f, 0.38f, 0f), new Vector3(1.8f, 0.76f, 0.85f), top);
            CineKit.Box(t, new Vector3(0f, 1.02f, 0.15f), new Vector3(0.62f, 0.38f, 0.04f), CineKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.4f, 0.6f));
            CineKit.Box(t, new Vector3(0f, 1.02f, 0.125f), new Vector3(0.56f, 0.32f, 0.01f), CineKit.Glow(screen, 1.6f), shadows: false);
            CineKit.Box(t, new Vector3(0f, 0.8f, 0.15f), new Vector3(0.06f, 0.08f, 0.06f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)));
            CineKit.Box(t, new Vector3(0f, 0.775f, -0.15f), new Vector3(0.45f, 0.02f, 0.15f), CineKit.Lit(new Color(0.1f, 0.1f, 0.11f)), shadows: false);
        }

        /// <summary>A potted plant (solid pot).</summary>
        static void Plant(Shell s, Vector3 pos, float size = 1f)
        {
            Drum(s, pos, 0.6f * size, 0.6f * size, CineKit.Lit(new Color(0.25f, 0.2f, 0.17f), 0.1f, 0.5f));
            CineKit.Ball(s.root, pos + Vector3.up * 1.05f * size, 0.95f * size, CineKit.Lit(new Color(0.1f, 0.28f, 0.12f), 0f, 0.3f));
            CineKit.Ball(s.root, pos + new Vector3(0.2f, 1.4f, 0.1f) * size, 0.6f * size, CineKit.Lit(new Color(0.12f, 0.32f, 0.14f), 0f, 0.3f));
        }

        /// <summary>A sofa (solid), back toward -Z of its own frame.</summary>
        static void Sofa(Shell s, Vector3 pos, float yaw, Color c, float len = 2.4f)
        {
            var m = CineKit.Lit(c, 0f, 0.45f);
            var t = new GameObject("Sofa").transform;
            t.SetParent(s.root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Solid(t, new Vector3(0f, 0.25f, 0f), new Vector3(len, 0.5f, 0.95f), m);
            Solid(t, new Vector3(0f, 0.62f, -0.38f), new Vector3(len, 0.75f, 0.22f), m);
            Solid(t, new Vector3(len * 0.5f - 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.55f, 0.95f), m);
            Solid(t, new Vector3(-len * 0.5f + 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.55f, 0.95f), m);
        }

        /// <summary>A table on one leg (round top), solid.</summary>
        static void Table(Shell s, Vector3 pos, float dia, Material top)
        {
            Drum(s, pos, 0.18f, 0.74f, CineKit.Lit(new Color(0.08f, 0.08f, 0.08f), 0.8f, 0.5f));
            Drum(s, pos + Vector3.up * 0.73f, dia, 0.05f, top);   // sits 1 cm into the leg (more trips the audit's height slack)
        }

        /// <summary>A sign on a wall: text with a glowing bar under it.</summary>
        static void Sign(Shell s, Vector3 pos, Vector3 facing, string text, float size, Color c, float width = 8f)
        {
            CineKit.Text3D(s.root, pos, facing, text, size, c, DeviceFonts.Heavy, width);
            var right = Vector3.Cross(Vector3.up, facing).normalized;
            CineKit.Box(s.root, pos + Vector3.down * size * 0.8f - facing * 0.01f, right * Mathf.Min(width, text.Length * size * 0.62f) + Vector3.up * 0.04f + facing * 0.02f,
                        CineKit.Glow(c, 3f), shadows: false);
        }

        /// <summary>A tall solid wall piece inside the room (partitions), with a doorway gap where needed.</summary>
        static void Partition(Shell s, Vector3 from, Vector3 to, float height, Material m)
        {
            var mid = (from + to) * 0.5f;
            var dir = to - from;
            float len = dir.magnitude;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Solid(s.root, mid + Vector3.up * height * 0.5f, new Vector3(0.2f, height, len), m, yaw);
        }

        // ================================================================== hazards (the hacker's den, Sugar's club)

        static void Hazards(StoryArena a)
        {
            if (a.root == null) return;
            var root = a.root;
            // Work in local space: the arena's plan runs along local Z.
            float w = 0f, d = 0f;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var lp = root.InverseTransformPoint(r.bounds.center);
                b.Encapsulate(lp);
            }
            w = Mathf.Clamp(b.size.x, 14f, 34f);
            d = Mathf.Clamp(b.size.z, 14f, 28f);
            // Shock plates on the floor (never on the way in), laser tripwires across two lanes.
            var plates = new[] { new Vector2(-0.18f, -0.02f), new Vector2(0.2f, 0.06f), new Vector2(-0.05f, 0.24f), new Vector2(0.3f, -0.16f), new Vector2(-0.33f, 0.1f) };
            for (int i = 0; i < plates.Length; i++)
                StoryHazard.ShockPlate(root, new Vector3(plates[i].x * w, 0.02f, plates[i].y * d), new Vector2(2.2f, 2.2f), i * 0.9f);
            StoryHazard.Laser(root, new Vector3(-0.22f * w, 0.55f, -0.1f * d), 0.36f * w, 0f, 1.1f);
            StoryHazard.Laser(root, new Vector3(0.18f * w, 0.95f, 0.13f * d), 0.4f * w, 0f, 0f);
            StoryHazard.Laser(root, new Vector3(-0.1f * w, 0.4f, 0.36f * d), 0.3f * w, 0f, 2.2f);
        }
    }
}
