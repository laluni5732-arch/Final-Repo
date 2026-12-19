using System;
using System.Collections.Generic;
using Districts;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>Street furniture a car can knock over.</summary>
    public enum BreakKind : byte { LampPost, Bollard, GoldBollard, Hydrant, Mailbox, TrashCan, Barrel, Tyre, FireHydrant, Bench }

    /// <summary>
    /// Street lights, bollards, hydrants, mailboxes, trash cans, barrels, tyres and benches that a car knocks over
    /// instead of stopping dead against them: the car keeps most of its speed (and takes a little damage), the thing
    /// it hit falls as a physics piece (a lamp post topples, its light goes out), and after a while, once nobody's
    /// near and it's out of sight, it's put back.
    ///
    /// Cheap while standing: the generator registers them here instead of merging them into the block meshes; each
    /// 200 m chunk of the city draws all its standing pieces as one combined mesh (rebuilt only when something in it
    /// falls or is put back, and switched off past <see cref="DrawDistance"/>), with one primitive collider per piece.
    /// Only a piece that's been hit becomes its own object with a Rigidbody. The scanned CC0 props near the start
    /// (trash cans, barrels, tyres, the hydrant, benches) are already their own objects: they just get a Rigidbody.
    ///
    /// Co-op: every machine builds the same city, so each piece has the same id everywhere (from where it stands). The
    /// machine whose car knocks one over tells the others (<see cref="NetBroken"/> / <see cref="ApplyRemote"/>).
    /// Traffic-signal poles are not breakable (the traffic follows them).
    /// </summary>
    public static class StreetBreakables
    {
        public const float ChunkSize = 200f;
        /// <summary>Seconds before a knocked-over piece may be put back (once nobody's near and it's out of sight).</summary>
        public const float RestoreAfter = 90f;
        /// <summary>Nobody within this many metres when a piece is put back.</summary>
        public const float RestoreClear = 60f;
        /// <summary>Standing pieces aren't drawn past this (metres, stretched by Options ▸ Graphics ▸ Draw Distance).</summary>
        public const float DrawDistance = 520f;
        /// <summary>At most this many lie around at once (the oldest is put back first).</summary>
        public const int MaxDown = 60;

        /// <summary>Off: the generator merges street furniture into the blocks as before (nothing breaks).</summary>
        public static bool Enabled = true;
        /// <summary>The generator is registering pieces right now (it builds them here instead of into its block meshes).</summary>
        public static bool Building { get; private set; }

        /// <summary>Co-op (set by CoopWorld): a car simulated here knocked piece <c>id</c> over, moving at <c>velocity</c>.</summary>
        public static Action<int, Vector3> NetBroken;
        /// <summary>A piece fell (here or for a co-op friend): id, kind, where it stood.</summary>
        public static event Action<int, BreakKind, Vector3> Broken;

        public static int Count => _items.Count;
        public static int DownCount => _down.Count;

        // ================================================================== tuning per kind

        struct KindInfo
        {
            /// <summary>Slowest hit (m/s) that knocks it over (a motorbike needs more).</summary>
            public float speed;
            /// <summary>Share of its speed the car keeps.</summary>
            public float keep;
            /// <summary>Car damage: base + per m/s.</summary>
            public float dmg, dmgPerSpeed;
            public float mass;
            /// <summary>0 crunch, 1 metal clang, 2 thump.</summary>
            public int sound;
        }

        static KindInfo Info(BreakKind k)
        {
            switch (k)
            {
                case BreakKind.LampPost: return new KindInfo { speed = 5f, keep = 0.8f, dmg = 3f, dmgPerSpeed = 0.35f, mass = 160f, sound = 1 };
                case BreakKind.Bollard:
                case BreakKind.GoldBollard: return new KindInfo { speed = 4f, keep = 0.86f, dmg = 2f, dmgPerSpeed = 0.2f, mass = 60f, sound = 1 };
                case BreakKind.Hydrant:
                case BreakKind.FireHydrant: return new KindInfo { speed = 3.5f, keep = 0.86f, dmg = 2f, dmgPerSpeed = 0.2f, mass = 90f, sound = 1 };
                case BreakKind.Mailbox: return new KindInfo { speed = 2f, keep = 0.95f, dmg = 0.5f, dmgPerSpeed = 0.03f, mass = 15f, sound = 2 };
                case BreakKind.TrashCan: return new KindInfo { speed = 1.5f, keep = 0.96f, dmg = 0.3f, dmgPerSpeed = 0.02f, mass = 12f, sound = 1 };
                case BreakKind.Barrel: return new KindInfo { speed = 1.5f, keep = 0.93f, dmg = 1f, dmgPerSpeed = 0.05f, mass = 25f, sound = 1 };
                case BreakKind.Tyre: return new KindInfo { speed = 1f, keep = 0.98f, dmg = 0f, dmgPerSpeed = 0f, mass = 10f, sound = 2 };
                case BreakKind.Bench: return new KindInfo { speed = 3f, keep = 0.9f, dmg = 1.5f, dmgPerSpeed = 0.08f, mass = 60f, sound = 2 };
                default: return new KindInfo { speed = 3f, keep = 0.9f, dmg = 1f, dmgPerSpeed = 0.1f, mass = 40f, sound = 2 };
            }
        }

        static bool Tall(BreakKind k) => k == BreakKind.LampPost;

        // ================================================================== registry

        sealed class Template
        {
            public Mesh mesh;              // every material: the knocked-over piece
            public Mesh[] parts;           // one per material: combined into the chunk meshes
            public Material[] mats, fallenMats;
        }

        internal sealed class Item
        {
            public int id;
            public BreakKind kind;
            public Vector3 foot;
            public Quaternion rot;
            public int tpl = -1;
            public Collider col;
            public BreakableChunk chunk;
            // A scanned prop (its own object).
            public GameObject obj;
            public Vector3 objPos;
            public Quaternion objRot;
            public int objLayer;
            // A street light's lamp.
            public bool lamp;
            public Vector3 lightPos;
            public Light light;
            public bool hadLight;
            public Color lightColor;
            public float lightIntensity, lightRange;
            // Knocked over.
            public bool down;
            public float downAt, brokeStep;
            public CityVehicle brokeBy;
            public GameObject piece;
        }

        static readonly List<Item> _items = new List<Item>();
        static readonly List<Item> _down = new List<Item>();
        static readonly Dictionary<Collider, Item> _byCollider = new Dictionary<Collider, Item>();
        static readonly Dictionary<int, Item> _byId = new Dictionary<int, Item>();
        static readonly Dictionary<Vector2Int, BreakableChunk> _chunks = new Dictionary<Vector2Int, BreakableChunk>();
        static readonly List<Template> _templates = new List<Template>();
        static readonly Dictionary<(BreakKind, Material, Material, Material), int> _tplKey = new Dictionary<(BreakKind, Material, Material, Material), int>();
        static Transform _holder, _lightsRoot;
        static Material _lensOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Reset();
            Enabled = true;
            Building = false;
            NetBroken = null;
            Broken = null;
            _lensOff = null;
        }

        static void Reset()
        {
            _items.Clear();
            _down.Clear();
            _byCollider.Clear();
            _byId.Clear();
            _chunks.Clear();
            foreach (var t in _templates)
            {
                Free(t.mesh);
                if (t.parts != null) foreach (var p in t.parts) Free(p);
            }
            _templates.Clear();
            _tplKey.Clear();
            _holder = null;
            _lightsRoot = null;
        }

        static void Free(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        static bool Live => Application.isPlaying && Enabled;

        // ================================================================== generator side

        /// <summary>The city generator starts a new city: pieces go under <paramref name="root"/>, lamps' lights are under <paramref name="lights"/>.</summary>
        public static void BeginCity(Transform root, Transform lights)
        {
            Building = false;
            if (!Live) return;
            Reset();
            _lightsRoot = lights;
            var go = new GameObject("Breakables");
            go.transform.SetParent(root, false);
            go.AddComponent<StreetBreakablesRunner>();
            _holder = go.transform;
            Building = true;
        }

        /// <summary>The generator has placed everything and created its lights: find each lamp's light, build the chunk meshes.</summary>
        public static void FinishCity()
        {
            if (!Building) return;
            Building = false;
            MatchLights();
            foreach (var c in _chunks.Values) if (c != null) c.Rebuild();
        }

        /// <summary>A street light: pole at <paramref name="foot"/>, arm and lamp head reaching out along <paramref name="n"/>.</summary>
        public static int AddLamp(Vector3 foot, Vector3 n, Material metal, Material lens)
        {
            if (!Live) return -1;
            int tpl = TemplateFor(BreakKind.LampPost, metal, lens, null, b =>
            {
                b.AddPrism(Vector3.zero, 0.13f, 0.5f, 12, metal, metal, new Vector2(2f, 2f), Vector2.zero);
                b.AddPrism(Vector3.zero, 0.085f, 7.4f, 12, metal, metal, new Vector2(2f, 2f), Vector2.zero);
                b.AddBox(new Vector3(0f, 7.35f, 1.2f), new Vector3(0.09f, 0.09f, 2.4f), metal, 0f);
                b.AddBox(new Vector3(0f, 7.3f, 2.5f), new Vector3(0.42f, 0.16f, 0.95f), 0f, metal, metal, metal, new Vector2(2f, 2f), Vector2.zero);
                b.AddBox(new Vector3(0f, 7.215f, 2.5f), new Vector3(0.34f, 0.012f, 0.8f), 0f, lens, null, lens, Vector2.one, Vector2.zero);
            }, lens);
            var it = Add(BreakKind.LampPost, foot, Quaternion.Euler(0f, YRot(n), 0f), tpl);
            it.lamp = true;
            it.lightPos = foot + n * 2.5f + Vector3.up * 6.9f;   // where the generator puts its light (if it has one)
            return it.id;
        }

        /// <summary>A downtown bollard (steel post with a glowing cap).</summary>
        public static int AddBollard(Vector3 foot, Material metal, Material cap)
        {
            if (!Live) return -1;
            int tpl = TemplateFor(BreakKind.Bollard, metal, cap, null, b =>
            {
                b.AddBox(new Vector3(0f, 0.45f, 0f), new Vector3(0.25f, 0.9f, 0.25f), metal);
                b.AddBox(new Vector3(0f, 0.82f, 0f), new Vector3(0.27f, 0.06f, 0.27f), cap);
            });
            return Add(BreakKind.Bollard, foot, Quaternion.identity, tpl).id;
        }

        /// <summary>A gold bollard with a glowing top (the Rich district).</summary>
        public static int AddGoldBollard(Vector3 foot, Material gold, Material glow)
        {
            if (!Live) return -1;
            int tpl = TemplateFor(BreakKind.GoldBollard, gold, glow, null, b => b.AddPrism(Vector3.zero, 0.12f, 0.9f, 8, gold, glow, Vector2.one, Vector2.zero));
            return Add(BreakKind.GoldBollard, foot, Quaternion.identity, tpl).id;
        }

        /// <summary>A plain red hydrant (the Subs).</summary>
        public static int AddHydrant(Vector3 foot, Material side, Material top)
        {
            if (!Live) return -1;
            int tpl = TemplateFor(BreakKind.Hydrant, side, top, null, b => b.AddPrism(Vector3.zero, 0.18f, 0.7f, 8, side, top, Vector2.one, Vector2.zero));
            return Add(BreakKind.Hydrant, foot, Quaternion.identity, tpl).id;
        }

        /// <summary>A mailbox on a post by a Subs driveway, facing <paramref name="n"/>.</summary>
        public static int AddMailbox(Vector3 foot, Vector3 n, Material post, Material box, Material flag)
        {
            if (!Live) return -1;
            int tpl = TemplateFor(BreakKind.Mailbox, post, box, flag, b =>
            {
                // Local +Z is n; the generator's "right" (n x up) is local -X.
                b.AddBox(new Vector3(0f, 0.55f, 0f), new Vector3(0.09f, 1.1f, 0.09f), post, 0f);
                b.AddBox(new Vector3(0f, 1.2f, 0f), new Vector3(0.26f, 0.26f, 0.5f), box, 0f);
                b.AddBox(new Vector3(-0.15f, 1.3f, 0f), new Vector3(0.02f, 0.18f, 0.06f), flag, 0f);
            });
            return Add(BreakKind.Mailbox, foot, Quaternion.Euler(0f, YRot(n), 0f), tpl).id;
        }

        /// <summary>A scanned prop the generator placed (with its box collider): it becomes a physics object when hit.</summary>
        public static int AddObject(GameObject go, BreakKind kind)
        {
            if (!Live || go == null || !go.TryGetComponent(out BoxCollider box)) return -1;
            EnsureHolder();
            var it = new Item
            {
                kind = kind,
                foot = go.transform.position,
                rot = go.transform.rotation,
                obj = go,
                objPos = go.transform.position,
                objRot = go.transform.rotation,
                objLayer = go.layer,
                col = box,
            };
            Register(it);
            return it.id;
        }

        static Item Add(BreakKind kind, Vector3 foot, Quaternion rot, int tpl)
        {
            EnsureHolder();
            var it = new Item { kind = kind, foot = foot, rot = rot, tpl = tpl };
            var key = new Vector2Int(Mathf.FloorToInt(foot.x / ChunkSize), Mathf.FloorToInt(foot.z / ChunkSize));
            if (!_chunks.TryGetValue(key, out var chunk) || chunk == null)
            {
                var go = new GameObject("Breakables " + key.x + "," + key.y);
                go.transform.SetParent(_holder, false);
                go.transform.position = new Vector3((key.x + 0.5f) * ChunkSize, 0f, (key.y + 0.5f) * ChunkSize);
                chunk = go.AddComponent<BreakableChunk>();
                _chunks[key] = chunk;
            }
            it.chunk = chunk;
            it.col = MakeCollider(chunk.gameObject, it, false);
            chunk.items.Add(it);
            if (!Building) chunk.MarkDirty();
            Register(it);
            return it;
        }

        static void Register(Item it)
        {
            // The same id on every machine: from where it stands (and what it is), not from the order it was made.
            int id;
            unchecked
            {
                int x = Mathf.RoundToInt(it.foot.x * 4f), z = Mathf.RoundToInt(it.foot.z * 4f), y = Mathf.RoundToInt(it.foot.y * 2f);
                id = (x * 73856093) ^ (z * 19349663) ^ (y * 83492791) ^ ((int)it.kind * 461845907);
                id &= 0x7fffffff;
            }
            while (_byId.ContainsKey(id)) id = (id + 1) & 0x7fffffff;
            it.id = id;
            _byId[id] = it;
            _items.Add(it);
            if (it.col != null) _byCollider[it.col] = it;
        }

        static void EnsureHolder()
        {
            if (_holder != null) return;
            var go = new GameObject("Breakables");
            go.AddComponent<StreetBreakablesRunner>();
            _holder = go.transform;
        }

        /// <summary>The standing collider (on the chunk, in its space) or the piece's own colliders (<paramref name="piece"/>).</summary>
        static Collider MakeCollider(GameObject on, Item it, bool piece)
        {
            // Standing: colliders live on the chunk (identity rotation), so boxes are turned to the world axes.
            var off = piece ? Vector3.zero : it.foot - on.transform.position;
            var rot = piece ? Quaternion.identity : it.rot;
            switch (it.kind)
            {
                case BreakKind.LampPost:
                {
                    var c = on.AddComponent<CapsuleCollider>();
                    c.direction = 1;
                    c.radius = piece ? 0.12f : 0.16f;
                    c.height = 7.4f;
                    c.center = off + new Vector3(0f, 3.7f, 0f);
                    if (piece)
                    {
                        // The arm and lamp head, so it lands on them instead of sinking into the road.
                        var head = on.AddComponent<BoxCollider>();
                        head.center = new Vector3(0f, 7.3f, 1.35f);
                        head.size = new Vector3(0.42f, 0.2f, 2.7f);
                    }
                    return c;
                }
                case BreakKind.Bollard: return Box(on, off + rot * new Vector3(0f, 0.45f, 0f), AxisAligned(rot, new Vector3(0.27f, 0.9f, 0.27f), piece));
                case BreakKind.GoldBollard: return Box(on, off + rot * new Vector3(0f, 0.45f, 0f), AxisAligned(rot, new Vector3(0.24f, 0.9f, 0.24f), piece));
                case BreakKind.Hydrant: return Box(on, off + rot * new Vector3(0f, 0.35f, 0f), AxisAligned(rot, new Vector3(0.36f, 0.7f, 0.36f), piece));
                case BreakKind.Mailbox: return Box(on, off + rot * new Vector3(0f, 0.7f, 0f), AxisAligned(rot, new Vector3(0.3f, 1.4f, 0.55f), piece));
                default: return Box(on, off + Vector3.up * 0.5f, Vector3.one * 0.5f);
            }
        }

        static BoxCollider Box(GameObject on, Vector3 center, Vector3 size)
        {
            var b = on.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
            return b;
        }

        static Vector3 AxisAligned(Quaternion rot, Vector3 size, bool piece)
        {
            if (piece) return size;
            var x = rot * new Vector3(size.x, 0f, 0f);
            var z = rot * new Vector3(0f, 0f, size.z);
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(z.x), size.y, Mathf.Abs(x.z) + Mathf.Abs(z.z));
        }

        static float YRot(Vector3 n) => Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;

        static int TemplateFor(BreakKind kind, Material a, Material b, Material c, Action<CityMeshBuilder> build, Material lens = null)
        {
            var key = (kind, a, b, c);
            if (_tplKey.TryGetValue(key, out int i)) return i;
            var mb = new CityMeshBuilder();
            build(mb);
            var t = new Template();
            t.mesh = mb.ToMesh("Breakable " + kind, out t.mats);
            t.mesh.hideFlags = HideFlags.DontSave;
            t.parts = new Mesh[t.mats.Length];
            for (int s = 0; s < t.mats.Length; s++) t.parts[s] = Submesh(t.mesh, s);
            t.fallenMats = t.mats;
            if (lens != null)
            {
                // A knocked-over lamp is dark.
                t.fallenMats = (Material[])t.mats.Clone();
                for (int s = 0; s < t.fallenMats.Length; s++)
                    if (t.fallenMats[s] == lens) t.fallenMats[s] = LensOff;
            }
            _templates.Add(t);
            _tplKey[key] = _templates.Count - 1;
            return _templates.Count - 1;
        }

        /// <summary>A template's per-material meshes (for the chunk meshes).</summary>
        internal static bool TemplateParts(int tpl, out Mesh[] parts, out Material[] mats)
        {
            parts = null;
            mats = null;
            if (tpl < 0 || tpl >= _templates.Count) return false;
            parts = _templates[tpl].parts;
            mats = _templates[tpl].mats;
            return parts != null && mats != null;
        }

        static Material LensOff =>_lensOff != null ? _lensOff : (_lensOff = DistrictMaterials.Lit(new Color(0.13f, 0.13f, 0.12f), 0.2f, 0.85f));

        /// <summary>One submesh of <paramref name="m"/> as its own mesh (only the vertices it uses).</summary>
        static Mesh Submesh(Mesh m, int s)
        {
            var tris = m.GetTriangles(s);
            var verts = m.vertices;
            var norms = m.normals;
            var tans = m.tangents;
            var uvs = m.uv;
            var map = new Dictionary<int, int>();
            var v2 = new List<Vector3>();
            var n2 = new List<Vector3>();
            var t2 = new List<Vector4>();
            var u2 = new List<Vector2>();
            var tri2 = new int[tris.Length];
            for (int i = 0; i < tris.Length; i++)
            {
                int o = tris[i];
                if (!map.TryGetValue(o, out int k))
                {
                    k = v2.Count;
                    map[o] = k;
                    v2.Add(verts[o]);
                    n2.Add(norms.Length > o ? norms[o] : Vector3.up);
                    t2.Add(tans.Length > o ? tans[o] : new Vector4(1f, 0f, 0f, 1f));
                    u2.Add(uvs.Length > o ? uvs[o] : Vector2.zero);
                }
                tri2[i] = k;
            }
            var r = new Mesh { name = m.name + " " + s, hideFlags = HideFlags.DontSave };
            r.SetVertices(v2);
            r.SetNormals(n2);
            r.SetTangents(t2);
            r.SetUVs(0, u2);
            r.SetTriangles(tri2, 0);
            r.RecalculateBounds();
            return r;
        }

        static void MatchLights()
        {
            if (_lightsRoot == null) return;
            var grid = new Dictionary<Vector2Int, List<Light>>();
            foreach (var l in _lightsRoot.GetComponentsInChildren<Light>(true))
            {
                var p = l.transform.position;
                var k = new Vector2Int(Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.z / 2f));
                if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<Light>(1);
                list.Add(l);
            }
            foreach (var it in _items)
            {
                if (!it.lamp) continue;
                var c = new Vector2Int(Mathf.FloorToInt(it.lightPos.x / 2f), Mathf.FloorToInt(it.lightPos.z / 2f));
                Light best = null;
                float bestD = 0.4f * 0.4f;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var list)) continue;
                        foreach (var l in list)
                        {
                            float d = (l.transform.position - it.lightPos).sqrMagnitude;
                            if (d < bestD) { bestD = d; best = l; }
                        }
                    }
                if (best == null) continue;
                it.light = best;
                it.hadLight = true;
                it.lightColor = best.color;
                it.lightIntensity = best.intensity;
                it.lightRange = best.range;
            }
        }

        // ================================================================== cars hitting them

        /// <summary>
        /// A car simulated here touched <paramref name="c"/>. If it's a standing piece and the car was going fast
        /// enough (<paramref name="preVel"/>: its velocity before the hit), it's knocked over and this returns true:
        /// the car should go on at <paramref name="keep"/> times that velocity and take <paramref name="damage"/>.
        /// </summary>
        public static bool CarHit(CityVehicle v, Collider c, Vector3 preVel, Vector3 point, out float keep, out float damage)
        {
            keep = 1f;
            damage = 0f;
            if (c == null || _byCollider.Count == 0 || !_byCollider.TryGetValue(c, out var it)) return false;
            var info = Info(it.kind);
            bool bike = v != null && v.Model != null && v.Model.twoWheeler;
            float k = bike ? Mathf.Clamp01(1f - (1f - info.keep) * 1.8f) : info.keep;
            if (it.down)
            {
                // Another of the car's colliders touching it in the same physics step as the hit: same outcome.
                if (it.brokeBy == v && Mathf.Abs(it.brokeStep - Time.fixedTime) < 0.0001f) { keep = k; return true; }
                return false;
            }
            var flat = new Vector3(preVel.x, 0f, preVel.z);
            float sp = flat.magnitude;
            if (sp < info.speed * (bike ? 1.6f : 1f)) return false;
            if (v != null)
            {
                // Going towards it (not reversing away from it after stopping against it).
                var to = it.foot - v.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f && Vector3.Dot(flat / sp, to.normalized) < -0.35f) return false;
            }
            keep = k;
            damage = (info.dmg + info.dmgPerSpeed * sp) * (bike ? 1.3f : 1f);
            Break(it, flat, point, v, true);
            return true;
        }

        /// <summary>Co-op: a friend's car knocked piece <paramref name="id"/> over.</summary>
        public static void ApplyRemote(int id, Vector3 velocity)
        {
            if (!_byId.TryGetValue(id, out var it) || it.down) return;
            Break(it, velocity, it.foot + Vector3.up * 0.5f, null, false);
        }

        static void Break(Item it, Vector3 vel, Vector3 point, CityVehicle car, bool local)
        {
            if (it.down) return;
            it.down = true;
            it.downAt = Time.time;
            it.brokeBy = car;
            it.brokeStep = Time.fixedTime;
            _down.Add(it);
            var info = Info(it.kind);
            float sp = vel.magnitude;
            var dir = sp > 0.1f ? vel / sp : Vector3.forward;

            if (it.obj != null) it.piece = Unfreeze(it, vel, car, info);
            else
            {
                if (it.col != null) it.col.enabled = false;
                it.chunk?.MarkDirty();
                it.piece = SpawnPiece(it, vel, car, info);
            }
            if (it.light != null) UnityEngine.Object.Destroy(it.light.gameObject);
            it.light = null;

            // Effects.
            float strength = Mathf.Clamp01(sp / 18f);
            CityCrashFX.Sound(info.sound, point, 0.4f + strength * 0.6f);
            switch (it.kind)
            {
                case BreakKind.LampPost: CityCrashFX.Sparks(point, dir, 34); break;
                case BreakKind.Bollard:
                case BreakKind.GoldBollard: CityCrashFX.Sparks(point, dir, 16); break;
                case BreakKind.Hydrant:
                case BreakKind.FireHydrant:
                    CityCrashFX.Sparks(point, dir, 10);
                    CityCrashFX.WaterJet(it.foot + Vector3.up * 0.35f, 12f);
                    break;
                case BreakKind.Mailbox:
                case BreakKind.Bench:
                    CityCrashFX.Debris(point, vel, 10, new Color(0.25f, 0.22f, 0.2f));
                    break;
            }

            if (local)
                try { NetBroken?.Invoke(it.id, vel); } catch (Exception e) { Debug.LogException(e); }
            try { Broken?.Invoke(it.id, it.kind, it.foot); } catch (Exception e) { Debug.LogException(e); }

            // Too many lying around: put the oldest (not just knocked over) back.
            if (_down.Count > MaxDown)
                for (int i = 0; i < _down.Count; i++)
                    if (Time.time - _down[i].downAt > 5f) { Restore(_down[i]); break; }
        }

        static GameObject SpawnPiece(Item it, Vector3 vel, CityVehicle car, KindInfo info)
        {
            if (it.tpl < 0 || it.tpl >= _templates.Count) return null;
            var t = _templates[it.tpl];
            var go = new GameObject("Knocked Over " + it.kind) { hideFlags = HideFlags.DontSave, layer = CityLayers.Corpse };
            go.transform.SetParent(_holder, false);
            go.transform.SetPositionAndRotation(it.foot + Vector3.up * 0.02f, it.rot);
            go.AddComponent<MeshFilter>().sharedMesh = t.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = t.fallenMats;
            MakeCollider(go, it, true);
            var rb = go.AddComponent<Rigidbody>();
            Launch(rb, it, vel, info);
            go.AddComponent<FallenPiece>().Init(rb, car, Tall(it.kind) ? 1.2f : 0.4f, info.sound, Tall(it.kind));
            return go;
        }

        static GameObject Unfreeze(Item it, Vector3 vel, CityVehicle car, KindInfo info)
        {
            var go = it.obj;
            SetLayer(go.transform, CityLayers.Corpse);
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            Launch(rb, it, vel, info);
            var fp = go.GetComponent<FallenPiece>();
            if (fp == null) fp = go.AddComponent<FallenPiece>();
            fp.enabled = true;
            fp.Init(rb, car, 0.4f, info.sound, false);
            return go;
        }

        static void Launch(Rigidbody rb, Item it, Vector3 vel, KindInfo info)
        {
            rb.mass = info.mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            float sp = vel.magnitude;
            var dir = sp > 0.1f ? vel / sp : Vector3.forward;
            // The same "random" fall on every machine (from the id).
            var rng = new System.Random(it.id);
            float jitter = (float)rng.NextDouble() * 2f - 1f;
            if (Tall(it.kind))
            {
                // Sheared at the base: it tips over the way the car was going (give or take), the base kicked along.
                var fall = Quaternion.Euler(0f, jitter * 35f, 0f) * dir;
                rb.linearVelocity = vel * 0.35f + Vector3.up * 0.4f;
                rb.angularVelocity = Vector3.Cross(Vector3.up, fall) * Mathf.Lerp(1.1f, 1.8f, Mathf.Clamp01(sp / 25f));
            }
            else
            {
                var side = Vector3.Cross(Vector3.up, dir);
                rb.linearVelocity = vel * 1.1f + side * (jitter * sp * 0.25f) + Vector3.up * Mathf.Min(1.5f + sp * 0.15f, 5f);
                rb.angularVelocity = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 12f;
            }
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        // ================================================================== putting them back

        /// <summary>Puts one piece back up (its light back on).</summary>
        static void Restore(Item it)
        {
            if (!it.down) return;
            it.down = false;
            it.brokeBy = null;
            _down.Remove(it);
            if (it.obj != null)
            {
                var go = it.obj;
                var fp = go.GetComponent<FallenPiece>();
                if (fp != null) { fp.Release(); fp.enabled = false; }
                var rb = go.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; UnityEngine.Object.Destroy(rb); }
                go.transform.SetPositionAndRotation(it.objPos, it.objRot);
                SetLayer(go.transform, it.objLayer);
            }
            else
            {
                if (it.piece != null) UnityEngine.Object.Destroy(it.piece);
                if (it.col != null) it.col.enabled = true;
                it.chunk?.MarkDirty();
            }
            it.piece = null;
            if (it.hadLight && it.light == null && _lightsRoot != null)
            {
                var lg = new GameObject("Street Light") { hideFlags = HideFlags.DontSave };
                lg.transform.SetParent(_lightsRoot, false);
                lg.transform.position = it.lightPos;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = it.lightColor;
                l.intensity = it.lightIntensity;
                l.range = it.lightRange;
                l.shadows = LightShadows.None;
                it.light = l;
                if (CityLightManager.Instance != null) CityLightManager.Instance.Register(l);
            }
        }

        /// <summary>Anything (a car, a person) where the piece would stand again?</summary>
        static bool Blocked(Item it)
        {
            var c = it.foot + Vector3.up * 1f;
            var half = Tall(it.kind) ? new Vector3(0.3f, 1f, 0.3f) : new Vector3(0.45f, 0.8f, 0.45f);
            foreach (var col in Physics.OverlapBox(c, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col == null || col == it.col) continue;
                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) return true;
                if (col.GetComponentInParent<CityVehicle>() != null || col.GetComponentInParent<CharacterController>() != null) return true;
            }
            return false;
        }

        /// <summary>The runner: puts pieces back out of sight, draws only the chunks near the camera.</summary>
        internal static void Tick(Camera cam)
        {
            float now = Time.time;
            Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            if (cam != null && _down.Count > 0)
            {
                var me = CityPlayerController.Active;
                var mp = me != null ? me.transform.position : cp;
                for (int i = _down.Count - 1; i >= 0; i--)
                {
                    var it = _down[i];
                    if (now - it.downAt < RestoreAfter) continue;
                    if (Near(it, cp) || Near(it, mp)) continue;
                    if (Visible(cam, it.foot) || it.piece != null && Visible(cam, it.piece.transform.position)) continue;
                    if (Blocked(it)) continue;
                    Restore(it);
                }
            }
            float d = DrawDistance * Mathf.Max(1f, QualitySettings.lodBias);
            float d2 = d * d;
            foreach (var c in _chunks.Values)
                if (c != null) c.SetVisible(cam == null || c.Bounds.SqrDistance(cp) < d2);
        }

        static bool Near(Item it, Vector3 p)
        {
            if ((it.foot - p).sqrMagnitude < RestoreClear * RestoreClear) return true;
            return it.piece != null && (it.piece.transform.position - p).sqrMagnitude < RestoreClear * RestoreClear;
        }

        static bool Visible(Camera cam, Vector3 p)
        {
            var dist = (p - cam.transform.position).magnitude;
            if (dist > 160f) return false;   // too far to notice it popping back
            var vp = cam.WorldToViewportPoint(p + Vector3.up * 2f);
            return vp.z > 0f && vp.x > -0.15f && vp.x < 1.15f && vp.y > -0.2f && vp.y < 1.2f;
        }

        // ================================================================== queries (HUD, tests)

        /// <summary>The nearest piece to <paramref name="p"/> within <paramref name="max"/> metres (of a kind, or any): its id, or -1.</summary>
        public static int Nearest(Vector3 p, float max, BreakKind? kind = null, bool standingOnly = true)
        {
            int best = -1;
            float bd = max * max;
            foreach (var it in _items)
            {
                if (kind.HasValue && it.kind != kind.Value) continue;
                if (standingOnly && it.down) continue;
                float d = (it.foot - p).sqrMagnitude;
                if (d < bd) { bd = d; best = it.id; }
            }
            return best;
        }

        public static bool Exists(int id) => _byId.ContainsKey(id);
        public static bool IsDown(int id) => _byId.TryGetValue(id, out var it) && it.down;
        public static Vector3 FootOf(int id) => _byId.TryGetValue(id, out var it) ? it.foot : Vector3.zero;
        public static BreakKind KindOf(int id) => _byId.TryGetValue(id, out var it) ? it.kind : BreakKind.Bollard;
        /// <summary>The fallen piece (or the scanned prop) of a knocked-over item, else null.</summary>
        public static Transform PieceOf(int id) => _byId.TryGetValue(id, out var it) && it.down && it.piece != null ? it.piece.transform : null;
        /// <summary>Is its street light on (it has one, standing)?</summary>
        public static bool LightOn(int id) => _byId.TryGetValue(id, out var it) && it.light != null && !it.down;
        /// <summary>The standing collider of a piece (tests).</summary>
        public static Collider ColliderOf(int id) => _byId.TryGetValue(id, out var it) ? it.col : null;
        /// <summary>Puts a piece back now (tests, debugging).</summary>
        public static void RestoreNow(int id) { if (_byId.TryGetValue(id, out var it)) Restore(it); }
        /// <summary>Counts by kind (registered, standing).</summary>
        public static int CountOf(BreakKind kind)
        {
            int n = 0;
            foreach (var it in _items) if (it.kind == kind) n++;
            return n;
        }
    }

    /// <summary>Puts knocked-over pieces back and culls the far chunks (on the breakables holder).</summary>
    sealed class StreetBreakablesRunner : MonoBehaviour
    {
        float _next;

        void LateUpdate()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            StreetBreakables.Tick(Camera.main);
        }
    }

    /// <summary>One 200 m chunk of standing street furniture: a combined mesh plus a collider per piece.</summary>
    sealed class BreakableChunk : MonoBehaviour
    {
        internal readonly List<StreetBreakables.Item> items = new List<StreetBreakables.Item>();
        MeshFilter _mf;
        MeshRenderer _mr;
        bool _dirty, _visible = true;

        internal Bounds Bounds { get; private set; }

        void Awake()
        {
            _mf = gameObject.AddComponent<MeshFilter>();
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.shadowCastingMode = ShadowCastingMode.On;
            Bounds = new Bounds(transform.position, Vector3.one * StreetBreakables.ChunkSize);
        }

        internal void MarkDirty() => _dirty = true;

        internal void SetVisible(bool on)
        {
            _visible = on;
            if (_mr != null && _mr.enabled != (on && _mf.sharedMesh != null)) _mr.enabled = on && _mf.sharedMesh != null;
        }

        void LateUpdate()
        {
            if (_dirty) Rebuild();
        }

        internal void Rebuild()
        {
            _dirty = false;
            if (_mf == null) return;
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            var toLocal = Matrix4x4.Translate(-transform.position);
            int verts = 0;
            foreach (var it in items)
            {
                if (it.down || it.tpl < 0) continue;
                if (!StreetBreakables.TemplateParts(it.tpl, out var parts, out var mats)) continue;
                var m = toLocal * Matrix4x4.TRS(it.foot, it.rot, Vector3.one);
                for (int s = 0; s < mats.Length; s++)
                {
                    if (!groups.TryGetValue(mats[s], out var list)) { list = new List<CombineInstance>(); groups[mats[s]] = list; order.Add(mats[s]); }
                    list.Add(new CombineInstance { mesh = parts[s], subMeshIndex = 0, transform = m });
                    verts += parts[s].vertexCount;
                }
            }
            var old = _mf.sharedMesh;
            if (order.Count == 0)
            {
                _mf.sharedMesh = null;
                _mr.enabled = false;
                if (old != null) Destroy(old);
                return;
            }
            var format = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            var combined = new CombineInstance[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                var pm = new Mesh { indexFormat = format };
                pm.CombineMeshes(groups[order[i]].ToArray(), true, true);
                combined[i] = new CombineInstance { mesh = pm, transform = Matrix4x4.identity };
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = format };
            mesh.CombineMeshes(combined, false, false);
            foreach (var c in combined) Destroy(c.mesh);
            mesh.RecalculateBounds();
            // A new mesh object (not edited in place) so every renderer path picks the change up.
            _mf.sharedMesh = mesh;
            _mr.sharedMaterials = order.ToArray();
            _mr.enabled = _visible;
            var b = mesh.bounds;
            b.center += transform.position;
            Bounds = b;
            if (old != null) Destroy(old);
        }

        void OnDestroy()
        {
            if (_mf != null && _mf.sharedMesh != null) Destroy(_mf.sharedMesh);
        }
    }

    /// <summary>A knocked-over piece: ignores the car that hit it for a moment, clangs when it lands.</summary>
    sealed class FallenPiece : MonoBehaviour
    {
        Rigidbody _rb;
        readonly List<(Collider a, Collider b)> _ignored = new List<(Collider, Collider)>();
        float _until, _nextSound;
        int _sound;
        bool _tall;

        internal void Init(Rigidbody rb, CityVehicle car, float ignoreFor, int sound, bool tall)
        {
            _rb = rb;
            _sound = sound;
            _tall = tall;
            _nextSound = Time.time + 0.25f;
            Release();
            if (car == null) return;
            // The car drives on through it instead of hitting it again (and over it, if it lands in the way).
            var mine = GetComponentsInChildren<Collider>();
            foreach (var cc in car.Colliders)
            {
                if (cc == null) continue;
                foreach (var m in mine)
                {
                    if (m == null) continue;
                    Physics.IgnoreCollision(m, cc, true);
                    _ignored.Add((m, cc));
                }
            }
            _until = Time.time + ignoreFor;
        }

        internal void Release()
        {
            foreach (var (a, b) in _ignored) if (a != null && b != null) Physics.IgnoreCollision(a, b, false);
            _ignored.Clear();
        }

        void Update()
        {
            if (_ignored.Count > 0 && Time.time > _until) Release();
            if (transform.position.y < -60f && _rb != null) { _rb.isKinematic = true; gameObject.SetActive(false); }
        }

        void OnCollisionEnter(Collision c)
        {
            if (Time.time < _nextSound || c.contactCount == 0) return;
            float imp = c.relativeVelocity.magnitude;
            if (imp < 2.5f) return;
            _nextSound = Time.time + 0.5f;
            var p = c.GetContact(0).point;
            CityCrashFX.Sound(_sound, p, Mathf.Clamp01(imp / 10f));
            if (_tall) CityCrashFX.Sparks(p, Vector3.up, 12);
        }
    }
}
