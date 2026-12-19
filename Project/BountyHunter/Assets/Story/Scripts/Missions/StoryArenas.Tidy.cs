using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// The arenas' tidy-up: keeps mission props and the enemy / spawn spots inside the room and off the furniture.
    /// Pure geometry from the colliders' own transforms (no physics queries, no timing, no randomness), so a crewmate
    /// who builds the same arena from the same mission gets exactly the same result.
    /// </summary>
    public static partial class StoryArenas
    {
        /// <summary>How far from the walls a mission prop is kept.</summary>
        const float WallMargin = 0.08f;
        /// <summary>Overlap that doesn't count (touching, rounding).</summary>
        const float TouchSlack = 0.03f;
        /// <summary>Things lower than this (rugs, puddles, floor plates) are walked over, not around.</summary>
        const float FloorBand = 0.12f;

        static readonly List<Collider> Scratch = new List<Collider>();

        // ================================================================== spots

        /// <summary>Moves the spawn, enemy, wave and boss spots off the furniture and inside the room (once the arena is built).</summary>
        static void Tidy(StoryArena a)
        {
            if (a == null || a.root == null || !a.hasInner) return;
            var obstacles = Obstacles(a, null);
            for (int i = 0; i < a.enemySpots.Count; i++) a.enemySpots[i] = FreeSpot(a, a.enemySpots[i], 0.45f, obstacles);
            for (int i = 0; i < a.waveSpots.Count; i++) a.waveSpots[i] = FreeSpot(a, a.waveSpots[i], 0.45f, obstacles);
            if (a.bossSpot != Vector3.zero) a.bossSpot = FreeSpot(a, a.bossSpot, 0.7f, obstacles);
            a.spawn = FreeSpot(a, a.spawn, 0.4f, obstacles);
        }

        /// <summary>
        /// The nearest place to <paramref name="world"/> where someone <paramref name="radius"/> round can stand: inside
        /// the room and clear of furniture and mission props. Tries the spot itself, then rings around it.
        /// </summary>
        public static Vector3 FreeSpot(StoryArena a, Vector3 world, float radius = 0.45f)
        {
            if (a == null || a.root == null || !a.hasInner) return world;
            return FreeSpot(a, world, radius, Obstacles(a, null));
        }

        static Vector3 FreeSpot(StoryArena a, Vector3 world, float radius, List<Bounds> obstacles)
        {
            var local = a.root.InverseTransformPoint(world);
            for (int ring = 0; ring <= 12; ring++)
            {
                int n = ring == 0 ? 1 : 12;
                for (int k = 0; k < n; k++)
                {
                    float ang = (k * 30f + (ring % 2) * 15f) * Mathf.Deg2Rad;
                    var c = local + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (ring * 0.4f);
                    c = ClampInside(a, c, radius);
                    if (!Blocked(StandBox(c, radius), obstacles)) return a.root.TransformPoint(c);
                }
            }
            return a.root.TransformPoint(ClampInside(a, local, radius));
        }

        /// <summary>The space a body standing at local <paramref name="c"/> takes up (feet a little off the floor, to head height).</summary>
        static Bounds StandBox(Vector3 c, float radius) =>
            new Bounds(new Vector3(c.x, c.y + 0.95f, c.z), new Vector3(radius * 2f, 1.7f, radius * 2f));

        static Vector3 ClampInside(StoryArena a, Vector3 c, float radius)
        {
            float m = radius + WallMargin;
            c.x = ClampAxis(c.x, a.inner.min.x + m, a.inner.max.x - m);
            c.z = ClampAxis(c.z, a.inner.min.z + m, a.inner.max.z - m);
            return c;
        }

        static float ClampAxis(float v, float lo, float hi) => lo > hi ? (lo + hi) * 0.5f : Mathf.Clamp(v, lo, hi);

        // ================================================================== props

        /// <summary>Where the runner puts a mission's one objective prop (a Use step) when the arena has no ready-made one.</summary>
        public static Pose UsePose(StoryArena a) =>
            a.hasLootSpot ? a.lootSpot : new Pose(a.root.TransformPoint(new Vector3(0f, 0f, 4f)), a.root.rotation);

        /// <summary>Where the runner puts prop <paramref name="i"/> of a "use n of them" step.</summary>
        public static Pose MultiPose(StoryArena a, int i)
        {
            var spots = a.useSpots;
            Pose pose = spots.Count > 0 ? spots[i % spots.Count] : new Pose(a.root.TransformPoint(new Vector3((i - 1) * 4f, 0f, 3f)), a.root.rotation);
            if (spots.Count > 0 && i >= spots.Count) pose.position += pose.rotation * Vector3.right * 1.5f;
            return pose;
        }

        /// <summary>Builds a mission prop at <paramref name="pose"/> and settles it (see <see cref="Settle"/>).</summary>
        public static StoryProp PlaceProp(StoryArena a, PropKind kind, Pose pose, out GameObject root)
        {
            var p = StoryProps.Build(kind, a.root, pose, out root);
            Settle(a, root);
            return p;
        }

        /// <summary>
        /// Puts a mission prop built at its spot where it fits: wholly inside the room (a car built side-on at a spot by
        /// a wall used to stand half in the wall), off the furniture and the other props, out of the doorways, with room
        /// in front of it to use it. Tries the spot itself, then along the wall either side, then further out into the
        /// room, nearest first.
        /// </summary>
        public static void Settle(StoryArena a, GameObject prop)
        {
            if (a == null || a.root == null || !a.hasInner || prop == null) return;
            var root = a.root;
            var t = prop.transform;
            var obstacles = Obstacles(a, t);
            bool hasSolid = PropBoxes(root, t, out var solid, out var reach);
            var fwd = root.InverseTransformDirection(t.forward);
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            // First with the space in front of it (where you stand to use it), then the prop alone, then just inside the walls.
            if (!TryFit(a, reach, fwd, right, obstacles, out var shift) && !(hasSolid && TryFit(a, solid, fwd, right, obstacles, out shift)))
                shift = InsideShift(a, hasSolid ? solid : reach);
            if (shift.sqrMagnitude > 1e-6f) t.position += root.rotation * shift;
        }

        /// <summary>The settle candidates: (along the wall, out from it) in metres, nearest first.</summary>
        static readonly Vector2[] Candidates = MakeCandidates();

        static Vector2[] MakeCandidates()
        {
            var list = new List<Vector2>();
            foreach (float o in new[] { 0f, 0.5f, 1f, 1.5f, 2f, 3f, 4f })
                for (int k = -12; k <= 12; k++) list.Add(new Vector2(k * 0.5f, o));
            list.Sort((p, q) =>
            {
                int c = (Mathf.Abs(p.x) + 1.5f * p.y).CompareTo(Mathf.Abs(q.x) + 1.5f * q.y);
                if (c != 0) return c;
                c = p.y.CompareTo(q.y);
                return c != 0 ? c : q.x.CompareTo(p.x);   // (every pair differs: the order is total, so the sort is the same everywhere)
            });
            return list.ToArray();
        }

        static bool TryFit(StoryArena a, Bounds foot, Vector3 fwd, Vector3 right, List<Bounds> obstacles, out Vector3 shift)
        {
            foreach (var c in Candidates)
            {
                var s = right * c.x + fwd * c.y;
                var b = foot;
                b.center += s;
                s += InsideShift(a, b);
                b = foot;
                b.center += s;
                if (!Blocked(b, obstacles) && !Reserved(a, b)) { shift = s; return true; }
            }
            shift = Vector3.zero;
            return false;
        }

        /// <summary>The prop's solid parts and (<paramref name="reach"/>) those plus the space in front of it you use it from, root-local.</summary>
        static bool PropBoxes(Transform root, Transform prop, out Bounds solid, out Bounds reach)
        {
            bool hasSolid = false, hasAny = false;
            solid = reach = new Bounds(root.InverseTransformPoint(prop.position), Vector3.zero);
            prop.GetComponentsInChildren(false, Scratch);
            foreach (var c in Scratch)
            {
                if (c == null || !c.enabled || c is CharacterController) continue;
                bool use = c.isTrigger && c.GetComponent<CityInteractable>() != null;
                if (c.isTrigger && !use) continue;
                var b = LocalBox(root, c);
                if (!c.isTrigger)
                {
                    if (hasSolid) solid.Encapsulate(b); else solid = b;
                    hasSolid = true;
                }
                if (hasAny) reach.Encapsulate(b); else reach = b;
                hasAny = true;
            }
            Scratch.Clear();
            solid = AboveFloor(solid);
            reach = AboveFloor(reach);
            return hasSolid;
        }

        static Bounds AboveFloor(Bounds b)
        {
            float lo = Mathf.Max(b.min.y, FloorBand), hi = Mathf.Max(b.max.y, lo + 0.05f);
            b.SetMinMax(new Vector3(b.min.x, lo, b.min.z), new Vector3(b.max.x, hi, b.max.z));
            return b;
        }

        /// <summary>The move (root-local, flat) that brings <paramref name="b"/> inside the room's walls.</summary>
        static Vector3 InsideShift(StoryArena a, Bounds b) =>
            new Vector3(FitAxis(a.inner.min.x, a.inner.max.x, b.min.x, b.max.x), 0f, FitAxis(a.inner.min.z, a.inner.max.z, b.min.z, b.max.z));

        static float FitAxis(float lo, float hi, float bmin, float bmax)
        {
            lo += WallMargin;
            hi -= WallMargin;
            if (bmax - bmin > hi - lo) return (lo + hi - bmin - bmax) * 0.5f;
            if (bmin < lo) return lo - bmin;
            if (bmax > hi) return hi - bmax;
            return 0f;
        }

        static bool Reserved(StoryArena a, Bounds b)
        {
            foreach (var k in a.keepClear) if (Overlaps(b, k, 0f)) return true;
            return false;
        }

        // ================================================================== the audit (see StoryArenaAudit)

        /// <summary>What's wrong with a built arena: spots still in something, furniture in the walls or in each other.</summary>
        internal static void AuditLayout(StoryArena a, List<string> issues)
        {
            if (a == null || a.root == null) return;
            if (!a.hasInner) { issues.Add("no inside measurements set (SetInner): the tidy-up skips this arena"); return; }
            var obstacles = Obstacles(a, null);
            for (int i = 0; i < a.enemySpots.Count; i++) AuditSpot(a, "enemy spot " + i, a.enemySpots[i], 0.45f, obstacles, issues);
            for (int i = 0; i < a.waveSpots.Count; i++) AuditSpot(a, "wave spot " + i, a.waveSpots[i], 0.45f, obstacles, issues);
            if (a.bossSpot != Vector3.zero) AuditSpot(a, "boss spot", a.bossSpot, 0.7f, obstacles, issues);
            AuditSpot(a, "player spawn", a.spawn, 0.4f, obstacles, issues);
            // The furniture: each top-level piece against the walls and against the others.
            const float clip = 0.15f;
            var pieces = new List<(string name, List<Bounds> boxes)>();
            foreach (Transform child in a.root)
            {
                var boxes = new List<Bounds>();
                child.GetComponentsInChildren(false, Scratch);
                foreach (var col in Scratch)
                {
                    if (!IsObstacle(a, col)) continue;
                    var b = LocalBox(a.root, col);
                    if (b.max.y > FloorBand) boxes.Add(b);
                }
                Scratch.Clear();
                if (boxes.Count > 0) pieces.Add((child.name + " #" + child.GetSiblingIndex(), boxes));
            }
            foreach (var (name, boxes) in pieces)
                foreach (var b in boxes)
                {
                    float out_ = OutOfRoom(a, b);
                    if (out_ > clip) { issues.Add(name + " at " + Fmt(b.center) + " sticks " + out_.ToString("0.00") + " m into the wall"); break; }
                }
            for (int i = 0; i < pieces.Count; i++)
                for (int j = i + 1; j < pieces.Count; j++)
                    if (Clash(pieces[i].boxes, pieces[j].boxes, clip))
                        issues.Add(pieces[i].name + " and " + pieces[j].name + " overlap (boxes; a turned piece can be a false alarm)");
        }

        /// <summary>A mission prop after <see cref="Settle"/>: still in a wall or in something? <paramref name="notes"/> gets how far it moved.</summary>
        internal static void AuditProp(StoryArena a, GameObject prop, Pose designed, List<string> issues, List<string> notes)
        {
            if (a == null || a.root == null || prop == null || !a.hasInner) return;
            var obstacles = Obstacles(a, prop.transform);
            bool hasSolid = PropBoxes(a.root, prop.transform, out var solid, out var reach);
            string name = prop.name + " at " + Fmt(a.root.InverseTransformPoint(prop.transform.position));
            float moved = Vector3.Distance(prop.transform.position, designed.position);
            if (moved > 0.01f) notes.Add(name + " moved " + moved.ToString("0.00") + " m from its spot");
            if (hasSolid && OutOfRoom(a, solid) > 0.02f) issues.Add(name + " is in the wall");
            if (hasSolid && Blocked(solid, obstacles)) issues.Add(name + " is inside " + Which(a, solid, prop.transform));
            else if (Blocked(reach, obstacles)) issues.Add(name + ": something stands where you use it from (" + Which(a, reach, prop.transform) + ")");
            if (moved > 3f) issues.Add(name + " had to move " + moved.ToString("0.0") + " m (no room at its spot)");
        }

        static void AuditSpot(StoryArena a, string what, Vector3 world, float r, List<Bounds> obstacles, List<string> issues)
        {
            var c = a.root.InverseTransformPoint(world);
            var box = StandBox(c, r);
            if (OutOfRoom(a, box) > 0.01f) issues.Add(what + " at " + Fmt(c) + " is in the wall");
            else if (Blocked(box, obstacles)) issues.Add(what + " at " + Fmt(c) + " is inside " + Which(a, box, null));
        }

        /// <summary>How far <paramref name="b"/> pokes out of the room's inside (0: not at all).</summary>
        static float OutOfRoom(StoryArena a, Bounds b) =>
            Mathf.Max(0f, Mathf.Max(Mathf.Max(a.inner.min.x - b.min.x, b.max.x - a.inner.max.x), Mathf.Max(a.inner.min.z - b.min.z, b.max.z - a.inner.max.z)));

        static bool Clash(List<Bounds> p, List<Bounds> q, float tol)
        {
            foreach (var a in p) foreach (var b in q) if (Overlaps(a, b, tol)) return true;
            return false;
        }

        /// <summary>Names the first thing <paramref name="b"/> runs into.</summary>
        static string Which(StoryArena a, Bounds b, Transform skip)
        {
            a.root.GetComponentsInChildren(false, Scratch);
            string hit = "something";
            foreach (var c in Scratch)
            {
                if (!IsObstacle(a, c) || (skip != null && c.transform.IsChildOf(skip))) continue;
                var o = LocalBox(a.root, c);
                if (o.max.y <= FloorBand || !Overlaps(b, o, TouchSlack)) continue;
                var top = c.transform;
                while (top.parent != null && top.parent != a.root) top = top.parent;
                hit = top.name + " at " + Fmt(o.center);
                break;
            }
            Scratch.Clear();
            return hit;
        }

        static string Fmt(Vector3 v) => "(" + v.x.ToString("0.0") + ", " + v.z.ToString("0.0") + ")";

        // ================================================================== geometry

        /// <summary>Every solid, still thing in the arena that isn't its shell (as root-local boxes), leaving out <paramref name="skip"/>.</summary>
        static List<Bounds> Obstacles(StoryArena a, Transform skip)
        {
            var list = new List<Bounds>();
            a.root.GetComponentsInChildren(false, Scratch);
            foreach (var c in Scratch)
            {
                if (!IsObstacle(a, c)) continue;
                if (skip != null && c.transform.IsChildOf(skip)) continue;
                var b = LocalBox(a.root, c);
                if (b.max.y <= FloorBand) continue;   // flat on the floor
                list.Add(b);
            }
            Scratch.Clear();
            return list;
        }

        static bool IsObstacle(StoryArena a, Collider c)
        {
            if (c == null || !c.enabled || c.isTrigger || c is CharacterController) return false;
            if (c.attachedRigidbody != null) return false;   // anything that moves (and can differ between two players' games)
            var go = c.gameObject;
            if (go.name == ShellName) return false;   // floor, ceiling, outer walls
            if (go.name == "Bound" && c.transform.parent == a.root) return false;   // the invisible walls over a fence / round a roof
            return true;
        }

        /// <summary>A collider's box in <paramref name="root"/>'s space (from its own shape and transform, not from physics).</summary>
        internal static Bounds LocalBox(Transform root, Collider c)
        {
            Vector3 center, size;
            var t = c.transform;
            switch (c)
            {
                case BoxCollider b:
                    center = b.center;
                    size = b.size;
                    break;
                case SphereCollider s:
                {
                    // Physics scales a sphere by its largest axis.
                    var ls = t.lossyScale;
                    float d = s.radius * 2f * MaxAbs(ls);
                    center = s.center;
                    size = new Vector3(d / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), d / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), d / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
                    break;
                }
                case CapsuleCollider k:
                {
                    // A capsule shorter than it is wide is a ball (physics' rule): size it like physics does.
                    center = k.center;
                    var ls = t.lossyScale;
                    int dir = Mathf.Clamp(k.direction, 0, 2);
                    float rScale = dir == 0 ? Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)) : dir == 1 ? Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)) : Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y));
                    float worldR = k.radius * rScale, worldH = Mathf.Max(k.height * Mathf.Abs(ls[dir]), worldR * 2f);
                    size = new Vector3(worldR * 2f / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), worldR * 2f / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), worldR * 2f / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
                    size[dir] = worldH / Mathf.Max(1e-4f, Mathf.Abs(ls[dir]));
                    break;
                }
                case MeshCollider m when m.sharedMesh != null:
                    center = m.sharedMesh.bounds.center;
                    size = m.sharedMesh.bounds.size;
                    break;
                default:
                {
                    var wb = c.bounds;
                    return Corners(root, null, wb.center, wb.size);
                }
            }
            return Corners(root, t, center, size);
        }

        static Bounds Corners(Transform root, Transform t, Vector3 center, Vector3 size)
        {
            var e = size * 0.5f;
            var box = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                var p = center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                var l = root.InverseTransformPoint(t != null ? t.TransformPoint(p) : p);
                if (i == 0) box = new Bounds(l, Vector3.zero);
                else box.Encapsulate(l);
            }
            return box;
        }

        static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

        static bool Blocked(Bounds b, List<Bounds> obstacles)
        {
            foreach (var o in obstacles) if (Overlaps(b, o, TouchSlack)) return true;
            return false;
        }

        /// <summary>The boxes overlap by more than <paramref name="tol"/> across the floor (and at all in height).</summary>
        internal static bool Overlaps(Bounds a, Bounds b, float tol) =>
            a.max.x - tol > b.min.x && b.max.x - tol > a.min.x &&
            a.max.z - tol > b.min.z && b.max.z - tol > a.min.z &&
            a.max.y - 0.02f > b.min.y && b.max.y - 0.02f > a.min.y;
    }
}
