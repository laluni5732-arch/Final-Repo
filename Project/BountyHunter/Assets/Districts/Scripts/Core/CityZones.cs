using System;
using System.Collections.Generic;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Which area of the city a point is in, and whether the local hunter may go there. The city generator
    /// publishes its block grid (<see cref="SetLayout"/>); the zone settings come from the
    /// <see cref="ZoneDefinition"/> assets in <c>Resources/Districts</c> (built-in values if there are none).
    /// </summary>
    public static class CityZones
    {
        static ZoneDefinition[] _defs;
        static ZoneId[,] _blocks;
        static float _originX, _originZ, _pitch, _road;
        static int _nx, _nz;
        static readonly List<(ZoneId zone, Rect rect)> _regions = new List<(ZoneId, Rect)>();
        static readonly Dictionary<ZoneId, List<Vector3>> _walkPoints = new Dictionary<ZoneId, List<Vector3>>();

        /// <summary>The generator built (or rebuilt) the city.</summary>
        public static event Action LayoutChanged;

        /// <summary>Test / debug override of the local hunter's level (-1 = the real level).</summary>
        public static int LevelOverride = -1;

        /// <summary>
        /// Says whether the local hunter is off the city's streets: in a story mission's arena, which is built high
        /// above its door, on this machine only. A district is found from the map position alone, so an arena by a
        /// district line hangs over the next district; while this says true, the district locks and banners leave
        /// the hunter alone (the story missions set it).
        /// </summary>
        public static Func<bool> OffStreetsCheck;

        /// <summary>
        /// Nothing on the streets stands this high (the tallest towers are a few hundred metres; the mission arenas
        /// start at 1,340 m): another hunter's position above it means they're in a mission arena of their own.
        /// </summary>
        public const float OffStreetsHeight = 1000f;

        /// <summary>Is the local hunter off the streets right now (see <see cref="OffStreetsCheck"/>)?</summary>
        public static bool OffStreets
        {
            get
            {
                try { return OffStreetsCheck != null && OffStreetsCheck(); }
                catch (Exception e) { Debug.LogException(e); return false; }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _defs = null;
            _blocks = null;
            _regions.Clear();
            _walkPoints.Clear();
            LayoutChanged = null;
            LevelOverride = -1;
            OffStreetsCheck = null;
            CrewLevel = null;
        }

        public static bool HasLayout => _blocks != null;
        public static int BlocksX => _nx;
        public static int BlocksZ => _nz;
        public static float Pitch => _pitch;
        public static float RoadWidth => _road;
        public static Vector2 Origin => new Vector2(_originX, _originZ);
        /// <summary>Merged rectangles covering each zone (x/z world rect), for the map.</summary>
        public static IReadOnlyList<(ZoneId zone, Rect rect)> Regions => _regions;

        // ================================================================== definitions

        public static ZoneDefinition Get(ZoneId id)
        {
            EnsureDefs();
            return _defs[(int)id];
        }

        public static IEnumerable<ZoneDefinition> All
        {
            get
            {
                EnsureDefs();
                return _defs;
            }
        }

        static void EnsureDefs()
        {
            if (_defs != null) return;
            _defs = new ZoneDefinition[4];
            foreach (var d in Resources.LoadAll<ZoneDefinition>("Districts"))
                if (d != null && _defs[(int)d.id] == null) _defs[(int)d.id] = d;
            for (int i = 0; i < _defs.Length; i++)
                if (_defs[i] == null) _defs[i] = ZoneDefinition.CreateDefault((ZoneId)i);
        }

        // ================================================================== levels

        public static int LocalLevel => LevelOverride >= 0 ? LevelOverride : Progression.PlayerProgress.Level;

        /// <summary>
        /// Co-op: the highest level among the other hunters in the shared world (0 = playing alone). A district any of
        /// them may enter is open to the whole crew, so a guest can go wherever the host's missions take them.
        /// </summary>
        public static Func<int> CrewLevel;

        /// <summary>The level the district locks go by: yours, or a crewmate's when they've cleared more.</summary>
        public static int AccessLevel
        {
            get
            {
                int crew = 0;
                if (CrewLevel != null)
                    try { crew = CrewLevel(); }
                    catch (Exception e) { Debug.LogException(e); }
                return Mathf.Max(LocalLevel, crew);
            }
        }

        /// <summary>Is <paramref name="zone"/> closed to the local hunter (level too low, and no crewmate opens it)?</summary>
        public static bool IsLocked(ZoneId zone) => AccessLevel < Get(zone).requiredLevel;

        /// <summary>Is <paramref name="zone"/> above the local hunter's own level (crewmates aside)? For what they get on their own (gigs, story doors).</summary>
        public static bool OwnLocked(ZoneId zone) => LocalLevel < Get(zone).requiredLevel;

        /// <summary>A hunter of <paramref name="level"/> may enter / take bounties in <paramref name="zone"/>.</summary>
        public static bool Allows(ZoneId zone, int level) => level >= Get(zone).requiredLevel;

        // ================================================================== layout

        /// <summary>Called by the city generator: the block grid (road centre line k at origin + k * pitch) and each block's zone.</summary>
        public static void SetLayout(float originX, float originZ, float pitch, float roadWidth, ZoneId[,] blocks)
        {
            _originX = originX;
            _originZ = originZ;
            _pitch = pitch;
            _road = roadWidth;
            _blocks = blocks;
            _nx = blocks.GetLength(0);
            _nz = blocks.GetLength(1);
            BuildRegions();
            _walkPoints.Clear();
            LayoutChanged?.Invoke();
        }

        /// <summary>The city has no districts (the generator's districts are off): everywhere is neutral Downtown.</summary>
        public static void ClearLayout()
        {
            _blocks = null;
            _regions.Clear();
            _walkPoints.Clear();
            LayoutChanged?.Invoke();
        }

        /// <summary>The block a point is on (each block owns the near half of the roads around it).</summary>
        public static Vector2Int BlockAt(Vector3 p)
        {
            if (_pitch <= 0f) return new Vector2Int(-1, -1);
            int i = Mathf.FloorToInt((p.x - _originX) / _pitch);
            int j = Mathf.FloorToInt((p.z - _originZ) / _pitch);
            return new Vector2Int(i, j);
        }

        public static bool InGrid(Vector2Int b) => _blocks != null && b.x >= 0 && b.y >= 0 && b.x < _nx && b.y < _nz;

        public static ZoneId ZoneOfBlock(Vector2Int b)
        {
            if (!InGrid(b))
            {
                if (_blocks == null) return ZoneId.Downtown;
                b.x = Mathf.Clamp(b.x, 0, _nx - 1);
                b.y = Mathf.Clamp(b.y, 0, _nz - 1);
            }
            return _blocks[b.x, b.y];
        }

        /// <summary>
        /// The zone of a point. On a road between two zones the nearer block counts (the barrier stands on the
        /// road's centre line).
        /// </summary>
        public static ZoneId ZoneAt(Vector3 p)
        {
            if (_blocks == null) return ZoneId.Downtown;
            // Shift by half a road so the cell boundaries fall on the road centre lines.
            float fx = (p.x - _originX) / _pitch, fz = (p.z - _originZ) / _pitch;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            return ZoneOfBlock(new Vector2Int(i, j));
        }

        public static ZoneDefinition DefinitionAt(Vector3 p) => Get(ZoneAt(p));

        /// <summary>World rect of block (i, j) from road edge to road edge (the sidewalk's outer edge).</summary>
        public static Rect BlockRect(Vector2Int b)
        {
            float hw = _road * 0.5f;
            return Rect.MinMaxRect(_originX + b.x * _pitch + hw, _originZ + b.y * _pitch + hw,
                _originX + (b.x + 1) * _pitch - hw, _originZ + (b.y + 1) * _pitch - hw);
        }

        public static Vector3 BlockCenter(Vector2Int b)
        {
            var r = BlockRect(b);
            return new Vector3(r.center.x, 0f, r.center.y);
        }

        /// <summary>Every block of a zone.</summary>
        public static List<Vector2Int> BlocksOf(ZoneId zone)
        {
            var list = new List<Vector2Int>();
            if (_blocks == null) return list;
            for (int i = 0; i < _nx; i++)
                for (int j = 0; j < _nz; j++)
                    if (_blocks[i, j] == zone) list.Add(new Vector2Int(i, j));
            return list;
        }

        /// <summary>
        /// Sidewalk points in a zone (corners and mid-blocks, 2.3 m in from the curb), for spawning bounties.
        /// Cached per layout.
        /// </summary>
        public static List<Vector3> SidewalkPoints(ZoneId zone)
        {
            if (_walkPoints.TryGetValue(zone, out var list)) return list;
            list = new List<Vector3>();
            if (_blocks != null)
                foreach (var b in BlocksOf(zone))
                {
                    var r = BlockRect(b);
                    const float inset = 2.3f;
                    var inner = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
                    list.Add(new Vector3(inner.xMin, 0.2f, inner.yMin));
                    list.Add(new Vector3(inner.xMax, 0.2f, inner.yMin));
                    list.Add(new Vector3(inner.xMin, 0.2f, inner.yMax));
                    list.Add(new Vector3(inner.xMax, 0.2f, inner.yMax));
                    list.Add(new Vector3(inner.center.x, 0.2f, inner.yMin));
                    list.Add(new Vector3(inner.center.x, 0.2f, inner.yMax));
                    list.Add(new Vector3(inner.xMin, 0.2f, inner.center.y));
                    list.Add(new Vector3(inner.xMax, 0.2f, inner.center.y));
                }
            _walkPoints[zone] = list;
            return list;
        }

        /// <summary>The nearest sidewalk point the local hunter may stand on (for pushing them out of a locked zone).</summary>
        public static bool NearestOpenPoint(Vector3 from, out Vector3 point)
        {
            point = from;
            float best = float.MaxValue;
            bool found = false;
            for (int z = 0; z < 4; z++)
            {
                if (IsLocked((ZoneId)z)) continue;
                foreach (var p in SidewalkPoints((ZoneId)z))
                {
                    float d = (p - from).sqrMagnitude;
                    if (d < best) { best = d; point = p; found = true; }
                }
            }
            return found;
        }

        /// <summary>Label position of a zone on the map: the centre of its biggest rectangle.</summary>
        public static Vector3 LabelPoint(ZoneId zone)
        {
            Rect best = default;
            float area = -1f;
            foreach (var (z, r) in _regions)
                if (z == zone && r.width * r.height > area) { area = r.width * r.height; best = r; }
            return new Vector3(best.center.x, 0f, best.center.y);
        }

        static void BuildRegions()
        {
            _regions.Clear();
            if (_blocks == null) return;
            // Runs of equal zones along each row, then merge identical runs of consecutive rows.
            var open = new List<(ZoneId zone, int i0, int i1, int j0)>();
            for (int j = 0; j <= _nz; j++)
            {
                var runs = new List<(ZoneId zone, int i0, int i1)>();
                if (j < _nz)
                {
                    int start = 0;
                    for (int i = 1; i <= _nx; i++)
                        if (i == _nx || _blocks[i, j] != _blocks[start, j])
                        {
                            runs.Add((_blocks[start, j], start, i - 1));
                            start = i;
                        }
                }
                var next = new List<(ZoneId zone, int i0, int i1, int j0)>();
                foreach (var o in open)
                {
                    int idx = runs.FindIndex(r => r.zone == o.zone && r.i0 == o.i0 && r.i1 == o.i1);
                    if (idx >= 0) { next.Add(o); runs.RemoveAt(idx); }
                    else _regions.Add((o.zone, CellRect(o.i0, o.i1, o.j0, j - 1)));
                }
                foreach (var r in runs) next.Add((r.zone, r.i0, r.i1, j));
                open = next;
            }
        }

        static Rect CellRect(int i0, int i1, int j0, int j1) =>
            Rect.MinMaxRect(_originX + i0 * _pitch, _originZ + j0 * _pitch, _originX + (i1 + 1) * _pitch, _originZ + (j1 + 1) * _pitch);
    }
}
