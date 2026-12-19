using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Story
{
    /// <summary>A mission's playing space: built when you go in, thrown away when you leave.</summary>
    public sealed class StoryArena
    {
        public string id;
        public string caption;
        public Transform root;
        /// <summary>Where you appear inside.</summary>
        public Vector3 spawn;
        public Quaternion spawnRot = Quaternion.identity;
        /// <summary>Where you come back out (outside the door you went in by).</summary>
        public Vector3 exit;
        public Quaternion exitRot = Quaternion.identity;
        /// <summary>Indoors: the city's rain is switched off while you're inside.</summary>
        public bool interior = true;
        /// <summary>The floor's height (falling far below it puts you back at <see cref="spawn"/>).</summary>
        public float floorY;
        public readonly List<Vector3> enemySpots = new List<Vector3>();
        public readonly List<Vector3> waveSpots = new List<Vector3>();
        public Vector3 bossSpot;
        public StoryProp loot;
        /// <summary>Where a mission's one objective prop goes (when the arena has no ready-made <see cref="loot"/>).</summary>
        public bool hasLootSpot;
        public Pose lootSpot;
        /// <summary>Where the props of a "use three of them" step go (front facing into the room).</summary>
        public readonly List<Pose> useSpots = new List<Pose>();
        public StoryProp exitDoor;
        /// <summary>The newspaper clipping or other set dressing shown once the loot is opened.</summary>
        public GameObject reveal;
        /// <summary>The room's inside (local to <see cref="root"/>: floor at y 0, walls at its x / z sides). Props and spots are kept in it.</summary>
        public Bounds inner;
        public bool hasInner;
        /// <summary>Places a mission prop must not stand on (local to <see cref="root"/>): in front of the doors.</summary>
        public readonly List<Bounds> keepClear = new List<Bounds>();

        public Vector3 Facing(Vector3 from) => root != null ? root.position - from : Vector3.forward;

        /// <summary>Sets <see cref="inner"/>: a room <paramref name="w"/> wide, <paramref name="d"/> deep and <paramref name="h"/> high around the root.</summary>
        public void SetInner(float w, float d, float h, float x = 0f, float z = 0f)
        {
            inner = new Bounds(new Vector3(x, h * 0.5f, z), new Vector3(w, h, d));
            hasInner = true;
        }
    }

    /// <summary>Something in a mission arena or by a mission door to use with E (a terminal, a safe, a door).</summary>
    public class StoryProp : CityInteractable
    {
        public Func<string> prompt;
        public Action use;
        public Func<bool> available;

        public override string Prompt => available == null || available() ? prompt?.Invoke() ?? "" : "";

        public override void Interact()
        {
            if (available != null && !available()) return;
            try { use?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>
    /// Builds the story missions' arenas in code: the HSC Medical restricted wing, the Rusty Halo bar under the
    /// Slums, the hotel penthouse (all built high above their door, out of sight) and the hotel roof (built on the
    /// real roof, in the real rain).
    /// </summary>
    public static partial class StoryArenas
    {
        public const float InteriorHeight = 1400f;

        // ================================================================== kit

        static GameObject Solid(Transform p, Vector3 c, Vector3 size, Material m, float yaw = 0f, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Solid";
            go.transform.SetParent(p, false);
            go.transform.localPosition = c;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>An invisible wall.</summary>
        static void Block(Transform p, Vector3 c, Vector3 size)
        {
            var go = new GameObject("Bound");
            go.transform.SetParent(p, false);
            go.transform.localPosition = c;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>A piece of the room's own shell (floor, ceiling, outer walls): the tidy-up pass doesn't count it as furniture.</summary>
        static GameObject ShellPiece(Transform p, Vector3 c, Vector3 size, Material m, bool shadows = true)
        {
            var go = Solid(p, c, size, m, 0f, shadows);
            go.name = ShellName;
            return go;
        }

        internal const string ShellName = "Shell";

        /// <summary>A room: floor, ceiling and four walls (inside measurements), with an optional trim strip of light.</summary>
        static void Room(Transform p, float w, float d, float h, Material floor, Material wall, Material ceiling, Material trim = null)
        {
            ShellPiece(p, new Vector3(0f, -0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), floor, false);
            ShellPiece(p, new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), ceiling, false);
            ShellPiece(p, new Vector3(0f, h * 0.5f, d * 0.5f + 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall);
            ShellPiece(p, new Vector3(0f, h * 0.5f, -d * 0.5f - 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall);
            ShellPiece(p, new Vector3(w * 0.5f + 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), wall);
            ShellPiece(p, new Vector3(-w * 0.5f - 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), wall);
            if (trim == null) return;
            const float y = 0.12f;
            CineKit.Box(p, new Vector3(0f, y, d * 0.5f - 0.02f), new Vector3(w, 0.04f, 0.03f), trim, shadows: false);
            CineKit.Box(p, new Vector3(0f, y, -d * 0.5f + 0.02f), new Vector3(w, 0.04f, 0.03f), trim, shadows: false);
            CineKit.Box(p, new Vector3(w * 0.5f - 0.02f, y, 0f), new Vector3(0.03f, 0.04f, d), trim, shadows: false);
            CineKit.Box(p, new Vector3(-w * 0.5f + 0.02f, y, 0f), new Vector3(0.03f, 0.04f, d), trim, shadows: false);
        }

        static Transform NewRoot(string name, Vector3 pos, float yaw)
        {
            var root = new GameObject("Story Arena - " + name).transform;
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return root;
        }

        static StoryProp Prop(Transform p, Vector3 c, Vector3 colliderSize, string name, Func<string> prompt, Action use, Func<bool> available)
        {
            var go = new GameObject(name);
            go.transform.SetParent(p, false);
            go.transform.localPosition = c;
            var col = go.AddComponent<BoxCollider>();
            col.size = colliderSize;
            col.isTrigger = true;
            var prop = go.AddComponent<StoryProp>();
            prop.prompt = prompt;
            prop.use = use;
            prop.available = available;
            return prop;
        }

        /// <summary>A door you leave by (in the wall at <paramref name="c"/>, facing +Z into the room).</summary>
        static StoryProp ExitDoor(Transform p, Vector3 c, float yaw, Color glow, string label, Func<string> prompt, Action use)
        {
            var door = new GameObject("Exit Door").transform;
            door.SetParent(p, false);
            door.localPosition = c;
            door.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CineKit.Box(door, new Vector3(0f, 1.15f, 0f), new Vector3(1.5f, 2.3f, 0.08f), CineKit.Lit(new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.5f));
            CineKit.Box(door, new Vector3(0f, 2.36f, 0.03f), new Vector3(1.6f, 0.08f, 0.06f), CineKit.Glow(glow, 4f), shadows: false);
            CineKit.Text3D(door, new Vector3(0f, 2.62f, 0.05f), Vector3.back, label, 0.16f, glow, DeviceFonts.Display, 3f);
            CineKit.Point(door, new Vector3(0f, 2.3f, 0.6f), glow, 1.2f, 4f);
            var prop = Prop(door, new Vector3(0f, 1.1f, 0.15f), new Vector3(1.6f, 2.2f, 0.4f), "Exit", prompt, use, null);
            return prop;
        }

        // ================================================================== 1. HSC Medical: the restricted wing

        public static StoryArena Hospital(Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var a = new StoryArena { id = "hospital", caption = "HSC MEDICAL  //  RESTRICTED WING", exit = exit, exitRot = exitRot };
            var root = a.root = NewRoot("Restricted Wing", new Vector3(above.x, InteriorHeight, above.z), 0f);
            a.floorY = root.position.y;
            const float w = 30f, d = 22f, h = 3.7f;
            var tile = CineKit.Lit(new Color(0.55f, 0.62f, 0.63f), 0f, 0.82f);
            var wall = CineKit.Lit(new Color(0.62f, 0.7f, 0.71f), 0f, 0.4f);
            var ceil = CineKit.Lit(new Color(0.3f, 0.34f, 0.35f));
            var cyan = new Color(0.3f, 0.9f, 0.95f);
            Room(root, w, d, h, tile, wall, ceil, CineKit.Glow(cyan, 2.5f));
            // The OR-3 partition (a doorway in the middle).
            Solid(root, new Vector3(-8.5f, h * 0.5f, 4f), new Vector3(13f, h, 0.25f), wall);
            Solid(root, new Vector3(8.5f, h * 0.5f, 4f), new Vector3(13f, h, 0.25f), wall);
            Solid(root, new Vector3(0f, h - 0.4f, 4f), new Vector3(4f, 0.8f, 0.25f), wall);
            CineKit.Text3D(root, new Vector3(0f, h - 0.4f, 3.86f), Vector3.forward, "OR-3", 0.32f, cyan, DeviceFonts.Display, 3f);
            CineKit.Text3D(root, new Vector3(0f, 2.7f, -d * 0.5f + 0.02f), Vector3.back, "HSC MEDICAL  //  RESTRICTED WING  //  AUTHORISED STAFF ONLY", 0.2f, cyan, DeviceFonts.Display, 12f);
            // The ward: beds in two rows (cover), curtains.
            var frame = CineKit.Lit(new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.6f);
            var sheet = CineKit.Lit(new Color(0.82f, 0.88f, 0.9f), 0f, 0.3f);
            var curtain = CineKit.Lit(new Color(0.35f, 0.62f, 0.62f), 0f, 0.25f);
            foreach (float x in new[] { -10f, -5f, 5f, 10f })
                foreach (float z in new[] { -5.5f, 0f })
                {
                    Solid(root, new Vector3(x, 0.35f, z), new Vector3(1f, 0.7f, 2.1f), frame);
                    CineKit.Box(root, new Vector3(x, 0.74f, z), new Vector3(0.92f, 0.12f, 2f), sheet);
                    CineKit.Box(root, new Vector3(x, 0.86f, z - 0.82f), new Vector3(0.6f, 0.12f, 0.32f), sheet);
                    Solid(root, new Vector3(x + 1.2f, 1.1f, z), new Vector3(0.04f, 2.2f, 2.2f), curtain);
                }
            // Toppled kit: the droids went through here.
            var steel = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
            Solid(root, new Vector3(-2.2f, 0.4f, -2.8f), new Vector3(0.6f, 0.8f, 0.6f), steel, 32f);
            Solid(root, new Vector3(2.6f, 0.25f, -1.5f), new Vector3(1.6f, 0.5f, 0.7f), steel, -18f);
            // OR-3: the table you were rebuilt on.
            CineKit.Pillar(root, new Vector3(0f, 0f, 8f), 0.45f, 0.8f, steel);
            Solid(root, new Vector3(0f, 0.86f, 8f), new Vector3(0.8f, 0.1f, 2.1f), CineKit.Lit(new Color(0.1f, 0.11f, 0.12f), 0.3f, 0.6f));
            CineKit.Pillar(root, new Vector3(0f, h - 0.95f, 7.9f), 1f, 0.14f, steel);
            CineKit.Pillar(root, new Vector3(0f, h - 0.965f, 7.9f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f), 4f), false);
            CineKit.Spot(root, new Vector3(0f, h - 1f, 7.9f), Vector3.down, new Color(1f, 0.98f, 0.94f), 6f, 5f, 58f, false);
            // The record terminal.
            var term = new GameObject("Terminal").transform;
            term.SetParent(root, false);
            term.localPosition = new Vector3(5.5f, 0f, 10.2f);
            Solid(term, new Vector3(0f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 0.6f), CineKit.Lit(new Color(0.15f, 0.17f, 0.19f), 0.5f, 0.5f));
            var screen = CineKit.Box(term, new Vector3(0f, 1.45f, 0.05f), new Vector3(1.1f, 0.7f, 0.05f), CineKit.Glow(new Color(0.08f, 0.25f, 0.28f), 1.2f), shadows: false);
            CineKit.Text3D(term, new Vector3(0f, 1.5f, -0.03f), Vector3.forward, "HSC MEDICAL ARCHIVE\n<color=#7dffe0>RECORD HSC-MED-0001</color>\nPATIENT  UNKNOWN", 0.07f, new Color(0.7f, 1f, 0.95f), DeviceFonts.Display, 1f, TextAnchor.MiddleCenter, 3);
            CineKit.Point(term, new Vector3(0f, 1.6f, -0.6f), cyan, 1.2f, 3.5f);
            a.loot = Prop(term, new Vector3(0f, 1f, -0.2f), new Vector3(1.4f, 2f, 1f), "Terminal Use", null, null, null);
            // Light: cold ceiling panels, one flickering red emergency light.
            var white = new Color(0.86f, 0.95f, 1f);
            foreach (var pos in new[] { new Vector3(-9f, h - 0.3f, -4f), new Vector3(9f, h - 0.3f, -4f), new Vector3(0f, h - 0.3f, -3f), new Vector3(-8f, h - 0.3f, 8f), new Vector3(8f, h - 0.3f, 8f) })
            {
                CineKit.Box(root, pos + Vector3.up * 0.25f, new Vector3(2.2f, 0.04f, 0.6f), CineKit.Glow(white, 2.5f), shadows: false);
                CineKit.Point(root, pos, white, 3.2f, 11f);
            }
            var alarm = CineKit.Point(root, new Vector3(0f, h - 0.3f, -9f), new Color(1f, 0.1f, 0.08f), 4f, 12f);
            alarm.gameObject.AddComponent<Pulse>().light = alarm;
            a.exitDoor = ExitDoor(root, new Vector3(0f, 0f, -d * 0.5f + 0.06f), 0f, cyan, "EXIT", null, null);
            a.spawn = root.TransformPoint(new Vector3(0f, 0.05f, -9f));
            a.spawnRot = root.rotation;
            // (The OR-3 spot was at 0, 7: inside the operating table, which runs z 6.95 to 9.05.)
            a.enemySpots.AddRange(new[] { P(root, -8f, -2.6f), P(root, 8f, -2.6f), P(root, -4f, 2.2f), P(root, 4f, 2.2f), P(root, -3.5f, 7.5f) });
            a.SetInner(w, d, h);
            KeepDoorClear(a, -d * 0.5f);
            return a;
        }

        // ================================================================== 2. The Rusty Halo: Rook's bar under the Slums

        public static StoryArena Bar(Vector3 above, Vector3 exit, Quaternion exitRot)
        {
            var a = new StoryArena { id = "bar", caption = "THE SLUMS  //  THE RUSTY HALO", exit = exit, exitRot = exitRot };
            var root = a.root = NewRoot("Rusty Halo", new Vector3(above.x, InteriorHeight - 60f, above.z), 0f);
            a.floorY = root.position.y;
            const float w = 26f, d = 20f, h = 4f;
            var orange = new Color(1f, 0.5f, 0.15f);
            var purple = new Color(0.7f, 0.25f, 1f);
            var boards = CineKit.Lit(new Color(0.16f, 0.1f, 0.07f), 0f, 0.55f);
            var brick = CineKit.Lit(new Color(0.22f, 0.12f, 0.1f), 0f, 0.2f);
            Room(root, w, d, h, boards, brick, CineKit.Lit(new Color(0.05f, 0.05f, 0.06f)), CineKit.Glow(purple, 2f));
            CineKit.Text3D(root, new Vector3(0f, 2.9f, d * 0.5f - 0.03f), Vector3.forward, "THE RUSTY HALO", 0.7f, orange, DeviceFonts.Heavy, 12f);
            CineKit.Box(root, new Vector3(0f, 3.55f, d * 0.5f - 0.05f), new Vector3(5f, 0.06f, 0.05f), CineKit.Glow(orange, 6f), shadows: false);
            // The bar counter down the west wall, the shelves of bottles behind it.
            var wood = CineKit.Lit(new Color(0.3f, 0.16f, 0.08f), 0.1f, 0.65f);
            Solid(root, new Vector3(-9.5f, 0.55f, 0f), new Vector3(1f, 1.1f, 12f), wood);
            CineKit.Box(root, new Vector3(-9.5f, 1.12f, 0f), new Vector3(1.1f, 0.05f, 12.1f), CineKit.Glow(orange, 1.5f), shadows: false);
            for (int i = 0; i < 3; i++)
                CineKit.Box(root, new Vector3(-12.75f, 1.4f + i * 0.55f, 0f), new Vector3(0.35f, 0.04f, 10f), wood);
            var rng = new System.Random(5);
            for (int i = 0; i < 36; i++)
            {
                var c = Color.HSVToRGB((float)rng.NextDouble(), 0.7f, 0.8f);
                CineKit.Pillar(root, new Vector3(-12.75f, 1.42f + (i % 3) * 0.55f, -4.6f + (i / 3) * 0.8f), 0.09f, 0.3f, CineKit.Glow(c * 0.6f, 1.4f), false);
            }
            // Tables and booths (cover).
            foreach (var t in new[] { new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, -4f), new Vector3(-2f, 0f, 3f), new Vector3(4f, 0f, 2f), new Vector3(0f, 0f, 6.5f) })
            {
                CineKit.Pillar(root, t, 0.15f, 0.9f, CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.5f));
                Solid(root, t + new Vector3(0f, 0.92f, 0f), new Vector3(1.4f, 0.06f, 1.4f), wood);
                Solid(root, t + new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.5f), wood);
            }
            for (int s = -1; s <= 1; s += 2)
                Solid(root, new Vector3(s * 6f, 0.5f, -8.6f), new Vector3(3.5f, 1f, 1.2f), CineKit.Lit(new Color(0.35f, 0.06f, 0.08f), 0f, 0.4f));
            // Rook's office in the north-east corner, the safe inside.
            var office = CineKit.Lit(new Color(0.12f, 0.1f, 0.1f), 0f, 0.3f);
            // South wall with a 3 m doorway (x 7.5 to 10.5), the west wall, the lintel.
            Solid(root, new Vector3(6.05f, h * 0.5f, 4.5f), new Vector3(2.9f, h, 0.25f), office);
            Solid(root, new Vector3(11.75f, h * 0.5f, 4.5f), new Vector3(2.5f, h, 0.25f), office);
            Solid(root, new Vector3(4.6f, h * 0.5f, 7.25f), new Vector3(0.25f, h, 5.5f), office);
            Solid(root, new Vector3(9f, h - 0.4f, 4.5f), new Vector3(3f, 0.8f, 0.3f), office);   // over the doorway
            CineKit.Text3D(root, new Vector3(9f, 3.4f, 4.32f), Vector3.forward, "PRIVATE", 0.2f, new Color(1f, 0.3f, 0.3f), DeviceFonts.Display, 2f);
            var safe = new GameObject("Safe").transform;
            safe.SetParent(root, false);
            safe.localPosition = new Vector3(11.8f, 0f, 8.6f);
            safe.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Solid(safe, new Vector3(0f, 0.6f, 0f), new Vector3(1f, 1.2f, 0.9f), CineKit.Lit(new Color(0.25f, 0.26f, 0.28f), 0.9f, 0.55f));
            CineKit.Pillar(safe, new Vector3(0.2f, 0.6f, 0.46f), 0.18f, 0.04f, CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f));
            CineKit.PointAt(safe, new Vector3(0f, 2f, 1.2f), new Color(1f, 0.8f, 0.55f), 2.2f, 1.6f);
            a.loot = Prop(safe, new Vector3(0f, 0.7f, 0.5f), new Vector3(1.3f, 1.5f, 1f), "Safe Use", null, null, null);
            // Low, warm, smoky light.
            foreach (var (pos, col) in new[]
            {
                (new Vector3(-9f, 3.4f, -3f), orange), (new Vector3(-9f, 3.4f, 3f), orange), (new Vector3(2f, 3.4f, -3f), purple),
                (new Vector3(1f, 3.4f, 4f), orange), (new Vector3(9f, 3.4f, 7.5f), new Color(1f, 0.85f, 0.6f)), (new Vector3(0f, 3.4f, -8f), purple),
            })
            {
                CineKit.Ball(root, pos + Vector3.up * 0.25f, 0.22f, CineKit.Glow(col, 3f));
                CineKit.PointAt(root, pos, col, 1.6f, 3.4f);   // lux on the floor below
            }
            // A dim warm fill so the room reads (and you can see who's shooting at you).
            foreach (var pos in new[] { new Vector3(-5f, 3.7f, -4f), new Vector3(5f, 3.7f, -4f), new Vector3(-5f, 3.7f, 4f), new Vector3(2f, 3.7f, 1f) })
                CineKit.PointAt(root, pos, new Color(1f, 0.82f, 0.62f), 0.9f, 3.7f);
            a.exitDoor = ExitDoor(root, new Vector3(0f, 0f, -d * 0.5f + 0.06f), 0f, orange, "STREET", null, null);
            a.spawn = root.TransformPoint(new Vector3(0f, 0.05f, -8f));
            a.spawnRot = root.rotation;
            a.enemySpots.AddRange(new[] { P(root, -6f, 0f), P(root, 6f, 0.5f), P(root, -3f, 5.5f), P(root, 5f, -2.5f) });
            a.bossSpot = P(root, 9f, 6f);   // just inside the office door
            a.SetInner(w, d, h);
            KeepDoorClear(a, -d * 0.5f);
            return a;
        }

        // ================================================================== 3. The hotel penthouse

        public static StoryArena Penthouse(Vector3 above, Vector3 exit, Quaternion exitRot, string hotel)
        {
            var a = new StoryArena { id = "penthouse", caption = (hotel ?? "HOTEL").ToUpperInvariant() + "  //  PENTHOUSE", exit = exit, exitRot = exitRot };
            var root = a.root = NewRoot("Penthouse", new Vector3(above.x, InteriorHeight + 60f, above.z), 0f);
            a.floorY = root.position.y;
            const float w = 34f, d = 26f, h = 4.2f;
            var gold = new Color(1f, 0.78f, 0.35f);
            var marble = CineKit.Lit(new Color(0.78f, 0.76f, 0.72f), 0.1f, 0.85f);
            var panel = CineKit.Lit(new Color(0.18f, 0.15f, 0.13f), 0.2f, 0.5f);
            Room(root, w, d, h, marble, panel, CineKit.Lit(new Color(0.1f, 0.09f, 0.08f)), CineKit.Glow(gold, 2f));
            // Floor-to-ceiling windows along the north wall: the city at night (lights painted on dark glass).
            var glass = CineKit.Lit(new Color(0.02f, 0.03f, 0.06f), 0.2f, 0.95f);
            CineKit.Box(root, new Vector3(0f, h * 0.5f, d * 0.5f - 0.02f), new Vector3(w - 2f, h - 0.6f, 0.03f), glass, shadows: false);
            var rng = new System.Random(11);
            for (int i = 0; i < 90; i++)
            {
                var c = Color.HSVToRGB(0.08f + (float)rng.NextDouble() * 0.6f, 0.5f, 1f);
                CineKit.Box(root, new Vector3(-w * 0.5f + 1.5f + (float)rng.NextDouble() * (w - 3f), 0.6f + (float)rng.NextDouble() * 2.6f, d * 0.5f - 0.05f),
                            new Vector3(0.06f, 0.06f + (float)rng.NextDouble() * 0.2f, 0.01f), CineKit.Glow(c, 2.5f), shadows: false);
            }
            for (int i = -3; i <= 3; i++)
                CineKit.Box(root, new Vector3(i * 4.5f, h * 0.5f, d * 0.5f - 0.06f), new Vector3(0.12f, h, 0.08f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.6f));
            // Sofas, a bar, planters (cover); Marchetti's desk at the windows.
            var leather = CineKit.Lit(new Color(0.12f, 0.05f, 0.05f), 0f, 0.6f);
            foreach (var (pos, yaw) in new[] { (new Vector3(-8f, 0f, -2f), 0f), (new Vector3(-8f, 0f, 3f), 180f), (new Vector3(8f, 0f, -2f), 0f), (new Vector3(8f, 0f, 3f), 180f) })
            {
                // One object per sofa (seat + back), so the arena audit sees one piece of furniture, not two clashing ones.
                var sofa = new GameObject("Sofa").transform;
                sofa.SetParent(root, false);
                sofa.localPosition = pos;
                sofa.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Solid(sofa, new Vector3(0f, 0.35f, 0f), new Vector3(3.6f, 0.7f, 1.1f), leather);
                Solid(sofa, new Vector3(0f, 0.75f, -0.45f), new Vector3(3.6f, 0.8f, 0.25f), leather);
            }
            foreach (var pos in new[] { new Vector3(-8f, 0f, 0.5f), new Vector3(8f, 0f, 0.5f) })
                Solid(root, pos + new Vector3(0f, 0.25f, 0f), new Vector3(2f, 0.5f, 1f), CineKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.4f, 0.9f));
            Solid(root, new Vector3(14f, 0.55f, -6f), new Vector3(1f, 1.1f, 8f), CineKit.Lit(new Color(0.08f, 0.07f, 0.06f), 0.3f, 0.8f));
            CineKit.Box(root, new Vector3(14f, 1.12f, -6f), new Vector3(1.05f, 0.04f, 8.05f), CineKit.Glow(gold, 2f), shadows: false);
            foreach (var pos in new[] { new Vector3(-15f, 0f, -11f), new Vector3(15f, 0f, -11f), new Vector3(-15f, 0f, 11f), new Vector3(15f, 0f, 11f), new Vector3(0f, 0f, -4f) })
            {
                Solid(root, pos + new Vector3(0f, 0.45f, 0f), new Vector3(1f, 0.9f, 1f), CineKit.Lit(new Color(0.2f, 0.2f, 0.21f), 0.5f, 0.7f));
                CineKit.Ball(root, pos + new Vector3(0f, 1.3f, 0f), 1.1f, CineKit.Lit(new Color(0.08f, 0.25f, 0.1f), 0f, 0.3f));
            }
            Solid(root, new Vector3(0f, 0.4f, 9f), new Vector3(3.6f, 0.8f, 1.4f), CineKit.Lit(new Color(0.2f, 0.12f, 0.06f), 0.2f, 0.85f));
            CineKit.Box(root, new Vector3(0f, 0.82f, 9f), new Vector3(3.62f, 0.03f, 1.42f), CineKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0.2f, 0.95f));
            // The component case on the desk.
            var caseT = new GameObject("Component Case").transform;
            caseT.SetParent(root, false);
            caseT.localPosition = new Vector3(0.6f, 0.84f, 8.9f);
            caseT.localRotation = Quaternion.Euler(0f, 180f + 12f, 0f);
            CineKit.Box(caseT, new Vector3(0f, 0.07f, 0f), new Vector3(0.6f, 0.14f, 0.42f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 1f, 0.75f));
            CineKit.Box(caseT, new Vector3(0f, 0.145f, 0f), new Vector3(0.5f, 0.01f, 0.3f), CineKit.Glow(new Color(1f, 0.4f, 0.75f), 2.5f), shadows: false);
            CineKit.Text3D(caseT, new Vector3(0f, 0.16f, 0.12f), Vector3.down, "HSC  //  0002", 0.04f, new Color(0.1f, 0.1f, 0.12f), DeviceFonts.Display, 0.5f);
            CineKit.Point(caseT, new Vector3(0f, 0.8f, 0f), new Color(1f, 0.5f, 0.8f), 1.2f, 3f);
            a.loot = Prop(caseT, new Vector3(0f, 0.2f, 0f), new Vector3(1f, 0.7f, 0.9f), "Case Use", null, null, null);
            // The newspaper clipping, folded open on the desk once the case is opened.
            var paper = new GameObject("Clipping").transform;
            paper.SetParent(root, false);
            paper.localPosition = new Vector3(-0.8f, 0.84f, 8.8f);
            paper.localRotation = Quaternion.Euler(90f, 180f - 8f, 0f);
            CineKit.Box(paper, Vector3.zero, new Vector3(0.42f, 0.56f, 0.004f), CineKit.Lit(new Color(0.85f, 0.82f, 0.72f), 0f, 0.1f), shadows: false);
            CineKit.Text3D(paper, new Vector3(0f, 0.2f, -0.004f), Vector3.forward, "HELIX DAILY", 0.035f, new Color(0.1f, 0.1f, 0.1f), DeviceFonts.Heavy, 0.4f);
            CineKit.Text3D(paper, new Vector3(0f, 0.12f, -0.004f), Vector3.forward, "ROGUE CYBORG LEVELS\nHSC TEST FACILITY", 0.04f, new Color(0.05f, 0.05f, 0.05f), DeviceFonts.Heavy, 0.4f, TextAnchor.MiddleCenter, 2);
            CineKit.Text3D(paper, new Vector3(0f, -0.1f, -0.004f), Vector3.forward, "No survivors. HSC urges citizens to stay indoors. \"The unit will be recovered,\" says spokesperson.", 0.018f, new Color(0.15f, 0.15f, 0.15f), DeviceFonts.Body, 0.38f, TextAnchor.UpperLeft, 6);
            paper.gameObject.SetActive(false);
            a.reveal = paper.gameObject;
            // Warm, low lighting; the elevator at the south wall.
            foreach (var pos in new[] { new Vector3(-9f, h - 0.3f, 0f), new Vector3(9f, h - 0.3f, 0f), new Vector3(0f, h - 0.3f, 7f), new Vector3(0f, h - 0.3f, -8f), new Vector3(14f, h - 0.3f, -6f) })
            {
                CineKit.Pillar(root, pos + Vector3.down * 0.2f, 0.9f, 0.08f, CineKit.Glow(gold, 2f), false);
                CineKit.Point(root, pos, new Color(1f, 0.85f, 0.62f), 3.4f, 12f);
            }
            var elev = new Vector3(0f, 0f, -d * 0.5f + 0.06f);
            for (int s = -1; s <= 1; s += 2)
                CineKit.Box(root, elev + new Vector3(s * 0.8f, 1.3f, 0.04f), new Vector3(1.55f, 2.6f, 0.06f), CineKit.Lit(new Color(0.75f, 0.62f, 0.35f), 1f, 0.8f));
            a.exitDoor = ExitDoor(root, elev + new Vector3(4f, 0f, 0f), 0f, gold, "ELEVATOR", null, null);
            a.spawn = root.TransformPoint(new Vector3(0f, 0.05f, -11f));
            a.spawnRot = root.rotation;
            // (The bar-side spot was at 13, -2: half a metre from the end of the bar, so a guard spawned into it.)
            a.enemySpots.AddRange(new[] { P(root, -8f, 6f), P(root, 8f, 6f), P(root, 12.4f, 0.2f) });
            a.waveSpots.AddRange(new[] { P(root, -1.5f, -11.5f), P(root, 1.5f, -11.5f), P(root, 0f, -10f) });
            a.bossSpot = P(root, 0f, 11f);
            a.SetInner(w, d, h);
            KeepDoorClear(a, -d * 0.5f, elev.x + 4f);
            KeepDoorClear(a, -d * 0.5f, elev.x);
            return a;
        }

        // ================================================================== 4. The hotel roof

        /// <summary>A helipad deck on top of the hotel (above the highest point of its roof), in the city's own rain.</summary>
        public static StoryArena Roof(Vector3 door, Vector3 outward, Vector3 exit, Quaternion exitRot, string hotel)
        {
            var a = new StoryArena { id = "roof", caption = (hotel ?? "HOTEL").ToUpperInvariant() + "  //  ROOF", exit = exit, exitRot = exitRot, interior = false };
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.back;
            var center = door - outward * 11f;
            float top = door.y + 20f;
            bool hit = false;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    var right = Vector3.Cross(Vector3.up, outward);
                    var p = center + right * (i * 4.5f) + outward * (j * 4.5f) + Vector3.up * 600f;
                    if (Physics.Raycast(p, Vector3.down, out var rh, 900f, ~0, QueryTriggerInteraction.Ignore) && rh.point.y > door.y + 3f)
                    {
                        top = hit ? Mathf.Max(top, rh.point.y) : rh.point.y;
                        hit = true;
                    }
                }
            var root = a.root = NewRoot("Hotel Roof", new Vector3(center.x, top + 1.2f, center.z), Quaternion.LookRotation(-outward).eulerAngles.y);
            a.floorY = root.position.y;
            const float s = 26f;
            var deck = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.85f);   // wet
            ShellPiece(root, new Vector3(0f, -0.2f, 0f), new Vector3(s, 0.4f, s), deck, false);
            a.SetInner(s - 0.2f, s - 0.2f, 5f);   // (inside the rail)
            // Supports down to the roof, the rail, invisible walls so no one goes over.
            var steel = CineKit.Lit(new Color(0.2f, 0.21f, 0.23f), 0.8f, 0.5f);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    CineKit.Box(root, new Vector3(i * (s * 0.5f - 1f), -1.4f, j * (s * 0.5f - 1f)), new Vector3(0.5f, 2.4f, 0.5f), steel);
            var rail = CineKit.Glow(new Color(1f, 0.3f, 0.35f), 2f);
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(0f, k * 90f, 0f);
                CineKit.Box(root, rot * new Vector3(0f, 1.05f, s * 0.5f - 0.1f), rot * new Vector3(s, 0.06f, 0.06f), rail, shadows: false);
                CineKit.Box(root, rot * new Vector3(0f, 0.5f, s * 0.5f - 0.1f), rot * new Vector3(s, 0.04f, 0.04f), steel, shadows: false);
                Block(root, rot * new Vector3(0f, 2f, s * 0.5f), rot * new Vector3(s + 1f, 5f, 0.6f));
            }
            // The helipad, vents and a water tank (cover), floodlights.
            var paint = CineKit.Glow(new Color(0.95f, 0.85f, 0.4f), 1.2f);
            CineKit.Pillar(root, new Vector3(0f, 0.002f, 2f), 11f, 0.01f, CineKit.Lit(new Color(0.16f, 0.16f, 0.17f), 0.2f, 0.9f), false);
            CineKit.Box(root, new Vector3(-1.4f, 0.02f, 2f), new Vector3(0.5f, 0.01f, 4f), paint, shadows: false);
            CineKit.Box(root, new Vector3(1.4f, 0.02f, 2f), new Vector3(0.5f, 0.01f, 4f), paint, shadows: false);
            CineKit.Box(root, new Vector3(0f, 0.02f, 2f), new Vector3(2.4f, 0.01f, 0.5f), paint, shadows: false);
            foreach (var (pos, size) in new[]
            {
                (new Vector3(-8f, 0.9f, -6f), new Vector3(2.4f, 1.8f, 2.4f)), (new Vector3(8.5f, 0.8f, -4f), new Vector3(3f, 1.6f, 1.6f)),
                (new Vector3(-9f, 0.7f, 8f), new Vector3(1.6f, 1.4f, 3f)), (new Vector3(9f, 0.9f, 9f), new Vector3(2f, 1.8f, 2f)),
            })
                Solid(root, pos, size, steel);
            CineKit.Pillar(root, new Vector3(9f, 1.8f, 9f), 2.2f, 2.2f, CineKit.Lit(new Color(0.25f, 0.23f, 0.2f), 0.4f, 0.4f));
            foreach (var pos in new[] { new Vector3(-12f, 0f, -12f), new Vector3(12f, 0f, -12f), new Vector3(-12f, 0f, 12f), new Vector3(12f, 0f, 12f) })
            {
                CineKit.Box(root, pos + new Vector3(0f, 1.6f, 0f), new Vector3(0.18f, 3.2f, 0.18f), steel);
                CineKit.SpotAt(root, pos + new Vector3(0f, 3.3f, 0f), new Vector3(0f, 0f, 2f), new Color(0.85f, 0.92f, 1f), 3f, 70f);
            }
            CineKit.Text3D(root, new Vector3(0f, 0.05f, -9f), Vector3.down, (hotel ?? "").ToUpperInvariant(), 0.6f, new Color(1f, 0.3f, 0.35f) * 0.8f, DeviceFonts.Heavy, 14f);
            // The roof access door you came up by.
            var hut = new Vector3(0f, 0f, -s * 0.5f + 1.6f);
            Solid(root, hut + new Vector3(0f, 1.4f, -0.4f), new Vector3(3f, 2.8f, 2.2f), steel);
            a.exitDoor = ExitDoor(root, hut + new Vector3(0f, 0f, 0.72f), 0f, new Color(1f, 0.35f, 0.4f), "STAIRS", null, null);
            a.spawn = root.TransformPoint(hut + new Vector3(0f, 0.05f, 2.2f));
            a.spawnRot = root.rotation;
            a.bossSpot = P(root, 0f, 9f);
            a.keepClear.Add(new Bounds(hut + new Vector3(0f, 1.4f, 1.6f), new Vector3(3.4f, 2.8f, 3.2f)));
            return a;
        }

        /// <summary>Keeps the way in front of a door in the south wall (at <paramref name="wallZ"/>) free of mission props.</summary>
        static void KeepDoorClear(StoryArena a, float wallZ, float x = 0f) =>
            a.keepClear.Add(new Bounds(new Vector3(x, 1.4f, wallZ + 1.1f), new Vector3(2.6f, 2.8f, 2.2f)));

        static Vector3 P(Transform root, float x, float z) => root.TransformPoint(new Vector3(x, 0.05f, z));

        /// <summary>A light that throbs (an alarm).</summary>
        class Pulse : MonoBehaviour
        {
            public Light light;
            float _base = -1f;

            void Update()
            {
                if (light == null) return;
                if (_base < 0f) _base = light.intensity;
                light.intensity = _base * (0.15f + 0.85f * Mathf.Abs(Mathf.Sin(Time.time * 2.6f)));
            }
        }
    }
}
