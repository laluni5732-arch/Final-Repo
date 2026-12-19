using System.Collections.Generic;
using Districts;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  Districts
        //  Downtown (neutral, around the player's apartment) in the middle; the Subs to the south; the Slums
        //  north-west; Rich north-east. Each has its own look, level requirement (barriers on the roads between
        //  zones the hunter isn't cleared for), bosses, police station, hospital, hotel and jail; Rich has the
        //  casino; houses for sale in the Subs, Slums and Rich.
        // =====================================================================================

        [Header("Districts")]
        [Tooltip("Split the city into Downtown (neutral, around the apartment), the Subs, the Slums and Rich: each its own look, " +
                 "level requirement, bosses and facilities (police, hospital, hotel, jail; the casino in Rich; houses for sale).")]
        public bool districts = true;

        /// <summary>A facility the districts want in a block.</summary>
        class FacilityPlan
        {
            public FacilityKind kind;
            public ZoneId zone;
            public int index;   // n-th of its kind in the zone
            public string id, name;
            public bool made;
        }

        ZoneId[,] _zones;
        readonly Dictionary<Vector2Int, FacilityPlan> _facilityBlocks = new Dictionary<Vector2Int, FacilityPlan>();
        readonly Dictionary<Vector2Int, RoomKind> _blockShopKind = new Dictionary<Vector2Int, RoomKind>();
        System.Random _drng;   // district dressing has its own RNG
        Material _zoneTrim;    // forced neon trim colour for the buildings of the block being built (null = random)
        float _zoneTrimChance;

        float DR() => (float)_drng.NextDouble();
        float DR(float a, float b) => a + (b - a) * (float)_drng.NextDouble();
        T DPick<T>(T[] a) => a[_drng.Next(a.Length)];

        static readonly Color SubsGrass = new Color(0.16f, 0.3f, 0.12f), SlumsRust = new Color(0.38f, 0.2f, 0.1f), RichGold = new Color(1f, 0.78f, 0.32f);

        ZoneId ZoneOfBlock(int i, int j) =>
            _zones != null && i >= 0 && j >= 0 && i < _nx && j < _nz ? _zones[i, j] : ZoneId.Downtown;

        /// <summary>Which zone every block is in, published to <see cref="CityZones"/>.</summary>
        void PlanZones()
        {
            _drng = new System.Random(seed * 31 + 4099);
            CityFacilities.Clear();
            if (!districts) { _zones = null; CityZones.ClearLayout(); return; }
            _zones = new ZoneId[_nx, _nz];
            int ci = outskirtRings + blocksX / 2, cj = outskirtRings + blocksZ / 2;
            int n0 = ci - 2, n1 = ci + 1, m0 = cj - 2, m1 = cj + 1;
            for (int i = 0; i < _nx; i++)
                for (int j = 0; j < _nz; j++)
                {
                    ZoneId z;
                    if (i >= n0 && i <= n1 && j >= m0 && j <= m1) z = ZoneId.Downtown;
                    else if (j < m0) z = ZoneId.Subs;
                    else if (i < ci) z = ZoneId.Slums;
                    else z = ZoneId.Rich;
                    _zones[i, j] = z;
                }
            // The apartment is always on neutral ground.
            if (_spawnBlock.x >= 0) _zones[_spawnBlock.x, _spawnBlock.y] = ZoneId.Downtown;
            CityZones.SetLayout(_originX, _originZ, _pitch, roadWidth, _zones);
        }

        // ================================================================== facility blocks

        static readonly (FacilityKind kind, ZoneId zone, int count)[] FacilityWants =
        {
            (FacilityKind.Police, ZoneId.Downtown, 1), (FacilityKind.Hospital, ZoneId.Downtown, 1), (FacilityKind.Hotel, ZoneId.Downtown, 1),
            (FacilityKind.Police, ZoneId.Subs, 1), (FacilityKind.Hospital, ZoneId.Subs, 1), (FacilityKind.Hotel, ZoneId.Subs, 1), (FacilityKind.Jail, ZoneId.Subs, 1),
            (FacilityKind.House, ZoneId.Subs, 3),
            (FacilityKind.Police, ZoneId.Slums, 1), (FacilityKind.Hospital, ZoneId.Slums, 1), (FacilityKind.Hotel, ZoneId.Slums, 1), (FacilityKind.Jail, ZoneId.Slums, 1),
            (FacilityKind.House, ZoneId.Slums, 2),
            (FacilityKind.Police, ZoneId.Rich, 1), (FacilityKind.Hospital, ZoneId.Rich, 1), (FacilityKind.Hotel, ZoneId.Rich, 1), (FacilityKind.Jail, ZoneId.Rich, 1),
            (FacilityKind.Casino, ZoneId.Rich, 1), (FacilityKind.House, ZoneId.Rich, 3),
        };

        /// <summary>
        /// Picks a block for every facility among the zone's core blocks (police near the zone's edge with
        /// Downtown so payouts are quick; the rest spread out).
        /// </summary>
        void ChooseFacilityBlocks(List<Vector2Int> usable)
        {
            _facilityBlocks.Clear();
            if (_zones == null) return;
            // The zones are planned before the blocks; the apartment block is known now.
            if (_spawnBlock.x >= 0 && _zones[_spawnBlock.x, _spawnBlock.y] != ZoneId.Downtown)
            {
                _zones[_spawnBlock.x, _spawnBlock.y] = ZoneId.Downtown;
                CityZones.SetLayout(_originX, _originZ, _pitch, roadWidth, _zones);
            }
            var free = new List<Vector2Int>();
            foreach (var id in usable) if (id != _spawnBlock) free.Add(id);
            var chosen = new List<Vector2Int>();
            if (_spawnBlock.x >= 0) chosen.Add(_spawnBlock);
            var counts = new Dictionary<(FacilityKind, ZoneId), int>();
            foreach (var (kind, zone, count) in FacilityWants)
                for (int c = 0; c < count; c++)
                {
                    int best = -1;
                    float bestScore = float.MinValue;
                    for (int i = 0; i < free.Count; i++)
                    {
                        var id = free[i];
                        if (ZoneOfBlock(id.x, id.y) != zone) continue;
                        float score;
                        if (kind == FacilityKind.Police && _spawnBlock.x >= 0) score = -Vector2Int.Distance(id, _spawnBlock);
                        else
                        {
                            score = 99f;
                            foreach (var o in chosen) if (ZoneOfBlock(o.x, o.y) == zone || o == _spawnBlock) score = Mathf.Min(score, Vector2Int.Distance(id, o));
                            if (kind == FacilityKind.House) score = Mathf.Min(score, 3.2f) + Hash01(id * 5 + new Vector2Int(9, 1)) * 2f;
                        }
                        score += Hash01(id * 11 + new Vector2Int(7, 3)) * 0.3f;
                        if (score > bestScore) { bestScore = score; best = i; }
                    }
                    if (best < 0) break;
                    var pick = free[best];
                    free.RemoveAt(best);
                    chosen.Add(pick);
                    counts.TryGetValue((kind, zone), out int n);
                    counts[(kind, zone)] = n + 1;
                    var plan = new FacilityPlan { kind = kind, zone = zone, index = n };
                    plan.id = $"{kind}-{zone}-{n}".ToLowerInvariant();
                    plan.name = FacilityName(plan);
                    _facilityBlocks[pick] = plan;
                    _interiorBlocks.Add(pick);
                }
        }

        string FacilityName(FacilityPlan p)
        {
            string z = CityZones.Get(p.zone).displayName;
            switch (p.kind)
            {
                case FacilityKind.Police: return p.zone == ZoneId.Downtown ? "NCPD Central Precinct" : $"NCPD {z} Precinct";
                case FacilityKind.Hospital:
                    return p.zone switch
                    {
                        ZoneId.Subs => "Greenfield Family Hospital",
                        ZoneId.Slums => "St. Lazarus Free Clinic",
                        ZoneId.Rich => "Aurum Medical Pavilion",
                        _ => "Mercy General Hospital",
                    };
                case FacilityKind.Hotel:
                    return p.zone switch
                    {
                        ZoneId.Subs => "Maple Court Motor Inn",
                        ZoneId.Slums => "The Rust Bucket Rooms",
                        ZoneId.Rich => "The Gilded Spire Hotel",
                        _ => "Neon Arms Hotel",
                    };
                case FacilityKind.Jail:
                    return p.zone switch
                    {
                        ZoneId.Subs => "Subs County Lockup",
                        ZoneId.Slums => "Ironworks Detention Block",
                        ZoneId.Rich => "Sterling Secure Detention",
                        _ => "City Jail",
                    };
                case FacilityKind.Casino: return "The Golden Wyrm Casino";
                default:
                {
                    string[] streets = p.zone switch
                    {
                        ZoneId.Subs => new[] { "Maple Lane", "Juniper Drive", "Orchard Way" },
                        ZoneId.Slums => new[] { "Scrapyard Row", "Cinder Alley" },
                        _ => new[] { "Sovereign Terrace", "Gilt Avenue", "Crown Heights" },
                    };
                    int num = 12 + (p.index * 37 + seed) % 80;
                    return $"{num} {streets[p.index % streets.Length]}";
                }
            }
        }

        // ================================================================== blocks

        /// <summary>
        /// Builds one block for the districts: the facility's block (one big building for it plus normal ones), a
        /// suburban street of houses in the Subs, or the normal buildings scaled for the zone. False = not handled
        /// (build the block the usual way).
        /// </summary>
        bool BuildDistrictBlock(Vector2Int id, Rect blockRect, Rect lotRect, bool isCore, float dist, CityMeshBuilder props)
        {
            if (_zones == null) return false;
            var zone = ZoneOfBlock(id.x, id.y);
            SetZoneTrim(zone);
            try
            {
                if (_facilityBlocks.TryGetValue(id, out var plan))
                {
                    BuildFacilityBlock(id, lotRect, isCore, dist, plan, props);
                    return true;
                }
                if (zone == ZoneId.Subs && !_interiorBlocks.Contains(id))
                {
                    BuildSuburbBlock(props, lotRect, id, isCore);
                    return true;
                }
                foreach (var lot in SplitLots(lotRect, isCore, dist))
                {
                    float h = isCore ? CoreHeight(dist) : OutskirtHeight(id.x, id.y);
                    BuildBuilding(lot, lotRect, ZoneHeight(zone, h, isCore), isCore);
                }
                return true;
            }
            finally { _zoneTrim = null; }
        }

        void SetZoneTrim(ZoneId zone)
        {
            _zoneTrim = null;
            switch (zone)
            {
                case ZoneId.Rich: _zoneTrim = DistrictMaterials.Glow(RichGold, 5f); _zoneTrimChance = 0.55f; break;
                case ZoneId.Slums: _zoneTrim = DistrictMaterials.Glow(new Color(1f, 0.42f, 0.08f), 4f); _zoneTrimChance = 0.18f; break;
                case ZoneId.Subs: _zoneTrim = DistrictMaterials.Glow(new Color(0.3f, 1f, 0.55f), 4f); _zoneTrimChance = 0.2f; break;
            }
        }

        /// <summary>Building heights per zone: low and crowded in the Slums, low in the Subs, towering in Rich.</summary>
        float ZoneHeight(ZoneId zone, float h, bool isCore)
        {
            switch (zone)
            {
                case ZoneId.Slums: return Mathf.Clamp(h * 0.32f, minHeight * 0.8f, 44f);
                case ZoneId.Subs: return Mathf.Clamp(h * 0.25f, 10f, 26f);
                case ZoneId.Rich: return h * (isCore ? 1.3f : 1.1f);
                default: return h;
            }
        }

        /// <summary>The facility's own building along the middle of one side of the block, normal buildings around it.</summary>
        void BuildFacilityBlock(Vector2Int id, Rect lotRect, bool isCore, float dist, FacilityPlan plan, CityMeshBuilder props)
        {
            var (fw, fd) = plan.kind switch
            {
                FacilityKind.Casino => (36f, 30f),
                FacilityKind.Hospital => (30f, 24f),
                FacilityKind.Hotel => (28f, 24f),
                FacilityKind.Jail => (30f, 24f),
                FacilityKind.House => (24f, 18f),
                _ => (28f, 22f),
            };
            fw = Mathf.Min(fw, lotRect.width - 2f);
            fd = Mathf.Min(fd, lotRect.height - 2f);
            // The side: a road without the monorail (pillars in front of a garage door), stable per block.
            int side = -1;
            for (int k = 0; k < 4 && side < 0; k++)
            {
                int d = (int)(Hash01(id * 3 + new Vector2Int(1, 8)) * 4f + k) % 4;
                if (!MonorailFace(id.x, id.y, d)) side = d;
            }
            if (side < 0) side = 3;
            var c = lotRect.center;
            Rect main = side switch
            {
                0 => Rect.MinMaxRect(c.x - fw * 0.5f, lotRect.yMin, c.x + fw * 0.5f, lotRect.yMin + fd),
                2 => Rect.MinMaxRect(c.x - fw * 0.5f, lotRect.yMax - fd, c.x + fw * 0.5f, lotRect.yMax),
                1 => Rect.MinMaxRect(lotRect.xMax - fd, c.y - fw * 0.5f, lotRect.xMax, c.y + fw * 0.5f),
                _ => Rect.MinMaxRect(lotRect.xMin, c.y - fw * 0.5f, lotRect.xMin + fd, c.y + fw * 0.5f),
            };
            // A house for sale in the Subs looks like a house (hip roof, no shop front) and sits on a fenced
            // parcel of an ordinary suburban street.
            bool subsHouse = plan.kind == FacilityKind.House && plan.zone == ZoneId.Subs;
            _houseStyle = subsHouse;
            try { BuildBuilding(main, lotRect, FacilityHeight(plan), true); }
            finally { _houseStyle = false; }
            if (!plan.made) Debug.LogWarning($"[Districts] {plan.name} could not be placed in block {id}.");
            if (subsHouse)
            {
                BuildSuburbBlock(props, lotRect, id, isCore, main, side, _lastFootprint);
                return;
            }

            var zone = plan.zone;
            foreach (var piece in Pieces(lotRect, new List<Rect> { main }))
            {
                if (piece.width < 8f || piece.height < 8f) continue;
                foreach (var lot in SplitLots(piece, isCore, dist))
                {
                    float h = isCore ? CoreHeight(dist) : OutskirtHeight(id.x, id.y);
                    h = ZoneHeight(zone, h, isCore);
                    if (plan.kind == FacilityKind.House) h = Mathf.Min(h, zone == ZoneId.Rich ? 60f : 22f);
                    BuildBuilding(lot, lotRect, h, false);
                }
            }
        }

        float FacilityHeight(FacilityPlan p)
        {
            switch (p.kind)
            {
                case FacilityKind.Police: return DR(17f, 26f);
                case FacilityKind.Hospital: return DR(28f, 46f);
                case FacilityKind.Jail: return DR(14f, 19f);
                case FacilityKind.Casino: return DR(38f, 52f);
                case FacilityKind.Hotel:
                    return p.zone switch
                    {
                        ZoneId.Rich => DR(110f, 160f),
                        ZoneId.Downtown => DR(70f, 110f),
                        ZoneId.Slums => DR(16f, 24f),
                        _ => DR(13f, 18f),
                    };
                default:
                    return p.zone switch
                    {
                        ZoneId.Rich => DR(16f, 22f),
                        ZoneId.Slums => DR(10.5f, 13f),
                        _ => DR(10f, 11.5f),
                    };
            }
        }

        // ================================================================== the Subs: suburban streets

        static void Quad2(CityMeshBuilder b, Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            b.AddQuad(m, p0, p1, p2, p3);
            b.AddQuad(m, p3, p2, p1, p0);
        }

        /// <summary>HD look: real-looking procedural trees (CityTrees) instead of stacked prisms.</summary>
        bool HDTrees => Realistic && _lib != null && _lib.hdLook && _lib.treeBark != null && _lib.treeLeaves != null;

        // HD trees go into small cells of their own instead of the block meshes. The mesh merger joins the blocks into
        // 300 m areas, so every tree of an area (alpha-tested leaves: the costliest pixels in the Subs) was drawn, and
        // shadowed, whenever any part of that area was on screen. A cell switches off past FoliageCullDistance
        // (CityFoliageCuller; Options > Graphics > Draw Distance stretches it: x1 .. x2.5).
        const float FoliageCell = 64f, FoliageCullDistance = 240f;
        readonly Dictionary<Vector2Int, CityMeshBuilder> _foliageCells = new Dictionary<Vector2Int, CityMeshBuilder>();

        void AddTree(CityTrees.Species species, int variant, Vector3 foot, float yaw, float scale)
        {
            var key = new Vector2Int(Mathf.FloorToInt(foot.x / FoliageCell), Mathf.FloorToInt(foot.z / FoliageCell));
            if (!_foliageCells.TryGetValue(key, out var cell)) _foliageCells[key] = cell = new CityMeshBuilder();
            CityTrees.Add(cell, species, variant, foot, yaw, scale, _lib.treeBark, _lib.treeLeaves);
        }

        /// <summary>Turns the collected tree cells into renderers that drop out with distance.</summary>
        void BuildFoliage()
        {
            if (_foliageCells.Count == 0) return;
            var root = Child("Foliage");
            var cells = new List<Renderer>(_foliageCells.Count);
            foreach (var kv in _foliageCells)
            {
                var pivot = new Vector3((kv.Key.x + 0.5f) * FoliageCell, 0f, (kv.Key.y + 0.5f) * FoliageCell);
                var go = Commit(kv.Value, $"Trees {kv.Key.x},{kv.Key.y}", root, pivot);
                if (go != null) cells.Add(go.GetComponent<MeshRenderer>());
            }
            _foliageCells.Clear();
            var culler = root.gameObject.AddComponent<CityFoliageCuller>();
            culler.baseDistance = FoliageCullDistance;
            culler.Init(cells);
        }

        void Tree(CityMeshBuilder b, Vector3 at, Material trunk, Material leaves, float scale)
        {
            float th = 2.6f * scale;
            if (HDTrees)
            {
                var key = new Vector2Int(Mathf.RoundToInt(at.x * 3f) + 911, Mathf.RoundToInt(at.z * 3f) - 377);
                float h = Hash01(key), h2 = Hash01(key + new Vector2Int(5, 13));
                AddTree(CityTrees.Species.Yard, Mathf.FloorToInt(h * CityTrees.Variants), at + Vector3.up * Curb, h2 * 360f, scale);
                _solid.AddBox(at + Vector3.up * (Curb + th * 0.5f), new Vector3(0.4f * scale, th, 0.4f * scale));
                return;
            }
            b.AddPrism(at + Vector3.up * Curb, 0.16f * scale, th, 6, trunk, null, new Vector2(1f, 1f), Vector2.zero);
            float r = 1.6f * scale;
            b.AddPrism(at + Vector3.up * (Curb + th - 0.3f), r, r * 0.9f, 8, leaves, leaves, new Vector2(2f, 2f), Vector2.zero);
            b.AddPrism(at + Vector3.up * (Curb + th + r * 0.6f), r * 0.68f, r * 0.75f, 8, leaves, leaves, new Vector2(2f, 2f), Vector2.zero);
            _solid.AddBox(at + Vector3.up * (Curb + th * 0.5f), new Vector3(0.35f * scale, th, 0.35f * scale));
        }

        /// <summary>A flying saucer half buried in the back yards, glowing green, with scorched earth around it.</summary>
        void CrashSite(CityMeshBuilder b, Vector3 c)
        {
            var hull = DistrictMaterials.Lit(new Color(0.55f, 0.6f, 0.62f), 0.9f, 0.75f);
            var glow = DistrictMaterials.Glow(new Color(0.3f, 1f, 0.45f), 5f);
            var scorch = DistrictMaterials.Lit(new Color(0.06f, 0.05f, 0.04f), 0f, 0.05f);
            b.AddPrism(c + Vector3.up * (Curb + 0.02f), 9f, 0.02f, 16, scorch, scorch, new Vector2(4f, 4f), Vector2.zero);
            var tilt = c + Vector3.up * (Curb + 0.4f);
            b.AddPrism(tilt, 6.5f, 0.6f, 20, hull, hull, new Vector2(3f, 3f), Vector2.zero);
            b.AddPrism(tilt + Vector3.up * 0.6f, 5.2f, 0.5f, 20, hull, hull, new Vector2(3f, 3f), Vector2.zero);
            b.AddPrism(tilt + Vector3.up * 1.1f, 2.6f, 1.3f, 14, DistrictMaterials.Glow(new Color(0.2f, 0.9f, 0.6f), 1.5f), hull, new Vector2(2f, 2f), Vector2.zero);
            b.AddPrism(tilt + Vector3.up * 0.55f, 6.55f, 0.08f, 20, glow, null, new Vector2(1f, 1f), Vector2.zero);
            for (int k = 0; k < 6; k++)
            {
                var debris = c + Quaternion.Euler(0f, k * 61f + 17f, 0f) * Vector3.forward * DR(7f, 10f);
                var size = new Vector3(DR(0.6f, 1.8f), DR(0.3f, 0.8f), DR(0.6f, 1.4f));
                float yaw = DR(0f, 180f);
                b.AddBox(debris + Vector3.up * (Curb + 0.3f), size, hull, yaw);
                _solid.AddBox(debris + Vector3.up * (Curb + 0.3f), size, yaw);
            }
            _solid.AddBox(c + Vector3.up * (Curb + 1.1f), new Vector3(11f, 2.2f, 11f));
            AddPointLight(c + Vector3.up * 3f, new Color(0.3f, 1f, 0.45f), 14f, 22f, "Crash Site Glow", 6f);
        }

        void CropCircles(CityMeshBuilder b, Vector3 c, float r)
        {
            var pale = DistrictMaterials.Lit(new Color(0.42f, 0.42f, 0.2f), 0f, 0.1f);
            for (int ring = 0; ring < 3; ring++)
            {
                float rr = r * (0.35f + ring * 0.3f);
                int seg = 24;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2f / seg;
                    var p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
                    b.AddBox(p + Vector3.up * (Curb + 0.016f), new Vector3(0.5f, 0.01f, rr * 2f * Mathf.PI / seg + 0.1f), pale, -a * Mathf.Rad2Deg);
                }
            }
        }

        // ================================================================== zone street dressing

        /// <summary>Props on the sidewalks that make each zone look like itself.</summary>
        void ZoneDressing(CityMeshBuilder props, Rect blockRect, Rect lotRect, Vector2Int id, bool isCore)
        {
            if (_zones == null) return;
            var zone = ZoneOfBlock(id.x, id.y);
            if (zone == ZoneId.Downtown) return;
            float sw = sidewalkWidth;
            // Points along the sidewalk, halfway between the curb and the buildings, away from doors and driveways.
            var spots = new List<(Vector3 p, Vector3 n)>();
            for (int d = 0; d < 4; d++)
            {
                var n = Normals[d];
                var right = Vector3.Cross(n, Vector3.up);
                float len = d % 2 == 0 ? blockRect.width : blockRect.height;
                float half = (d % 2 == 0 ? blockRect.height : blockRect.width) * 0.5f;
                var mid = new Vector3(blockRect.center.x, Curb, blockRect.center.y) + n * (half - sw * 0.5f);
                for (float s = -len * 0.5f + 9f; s < len * 0.5f - 9f; s += DR(7f, 12f))
                {
                    var p = mid + right * s;
                    if (NearDoorway(p, 4f) || NearDriveway(p, 4f)) continue;
                    spots.Add((p, n));
                }
            }
            switch (zone)
            {
                case ZoneId.Slums: SlumsDressing(props, spots, id, isCore); break;
                case ZoneId.Rich: RichDressing(props, spots, id, isCore); break;
                case ZoneId.Subs:
                    if (!isCore) break;
                    foreach (var (p, n) in spots)
                        if (DR() < 0.12f)
                        {
                            // Hydrants and bins (breakable in play: cars knock them over).
                            if (StreetBreakables.Building)
                            {
                                StreetBreakables.AddHydrant(p - n * 0.9f, DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f), 0.3f, 0.5f), DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f)));
                                continue;
                            }
                            props.AddPrism(p - n * 0.9f, 0.18f, 0.7f, 8, DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f), 0.3f, 0.5f), DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f)), Vector2.one, Vector2.zero);
                            _solid.AddBox(p - n * 0.9f + Vector3.up * 0.35f, new Vector3(0.36f, 0.7f, 0.36f));
                        }
                    break;
            }
        }

        /// <summary>The Slums (Warrok, the Mutant, the Spartan): burning barrels, scrap, toxic puddles, chain-link, tarp shacks.</summary>
        void SlumsDressing(CityMeshBuilder b, List<(Vector3 p, Vector3 n)> spots, Vector2Int id, bool isCore)
        {
            var rust = Props != null && Props.rustyMetal != null ? Props.rustyMetal : DistrictMaterials.Lit(SlumsRust, 0.5f, 0.2f);
            var corr = Props != null && Props.corrugated != null ? Props.corrugated : rust;
            var fire = DistrictMaterials.Glow(new Color(1f, 0.45f, 0.08f), 6f);
            var toxic = DistrictMaterials.Glow(new Color(0.35f, 1f, 0.15f), 1.6f);
            var tarp = new[] { DistrictMaterials.Lit(new Color(0.12f, 0.25f, 0.4f)), DistrictMaterials.Lit(new Color(0.45f, 0.35f, 0.15f)), DistrictMaterials.Lit(new Color(0.3f, 0.1f, 0.08f)) };
            var chain = DistrictMaterials.Lit(new Color(0.3f, 0.3f, 0.3f), 0.8f, 0.4f);
            int lights = 0;
            foreach (var (p, n) in spots)
            {
                var right = Vector3.Cross(n, Vector3.up);
                float roll = DR();
                if (roll < 0.22f)
                {
                    // Burning barrel.
                    var at = p + right * DR(-1f, 1f);
                    b.AddPrism(at, 0.32f, 0.9f, 10, rust, rust, new Vector2(1f, 1f), Vector2.zero);
                    b.AddPrism(at + Vector3.up * 0.86f, 0.27f, 0.08f, 10, fire, fire, Vector2.one, Vector2.zero);
                    b.AddBox(at + Vector3.up * 1.05f, new Vector3(0.18f, 0.35f, 0.18f), fire, DR(0f, 90f));
                    _solid.AddBox(at + Vector3.up * 0.45f, new Vector3(0.64f, 0.9f, 0.64f));
                    if (lights++ < 3 || DR() < 0.35f) AddPointLight(at + Vector3.up * 1.4f, new Color(1f, 0.5f, 0.15f), 4f, 9f, "Barrel Fire", 4f + DR());
                }
                else if (roll < 0.4f)
                {
                    // Scrap pile.
                    for (int k = 0; k < 5; k++)
                        b.AddBox(p + right * DR(-1.2f, 1.2f) - n * DR(0f, 0.8f) + Vector3.up * DR(0.15f, 0.5f), new Vector3(DR(0.3f, 1.2f), DR(0.2f, 0.6f), DR(0.3f, 1f)), DR() < 0.5f ? rust : corr, DR(0f, 180f));
                    _solid.AddBox(p + Vector3.up * 0.4f, new Vector3(1.8f, 0.8f, 1.4f));
                }
                else if (roll < 0.55f)
                {
                    // Tarp lean-to against the building.
                    var back = p - n * (sidewalkWidth * 0.5f - 0.4f);
                    var t = DPick(tarp);
                    for (int s = -1; s <= 1; s += 2) b.AddBox(back + n * 1.5f + right * (s * 1.1f) + Vector3.up * 0.9f, new Vector3(0.06f, 1.8f, 0.06f), rust, 0f);
                    var a0 = back + right * -1.2f + Vector3.up * 2.4f;
                    var a1 = back + right * 1.2f + Vector3.up * 2.4f;
                    var b1 = back + right * 1.2f + n * 1.6f + Vector3.up * 1.7f;
                    var b0 = back + right * -1.2f + n * 1.6f + Vector3.up * 1.7f;
                    Quad2(b, t, a0, a1, b1, b0);
                    b.AddBox(back + n * 0.6f + Vector3.up * 0.12f, AxisSize(right, n, 1.8f, 0.24f, 0.9f), DPick(tarp), 0f);
                    for (int s = -1; s <= 1; s += 2) _solid.AddBox(back + n * 1.5f + right * (s * 1.1f) + Vector3.up * 0.9f, new Vector3(0.12f, 1.8f, 0.12f));
                    _solid.AddBox(back + n * 0.6f + Vector3.up * 0.12f, AxisSize(right, n, 1.8f, 0.24f, 0.9f));
                }
                else if (roll < 0.7f)
                {
                    // Toxic puddle.
                    b.AddBox(p + Vector3.up * 0.012f + right * DR(-1f, 1f), new Vector3(DR(1.2f, 2.6f), 0.01f, DR(1f, 2f)), toxic, DR(0f, 180f));
                }
                else if (roll < 0.8f)
                {
                    // Chain-link fence section.
                    var a = p - n * (sidewalkWidth * 0.5f - 0.25f) - right * 2.5f;
                    var c = a + right * 5f;
                    for (float s = 0f; s <= 5f; s += 2.5f) b.AddBox(a + right * s + Vector3.up * 1.1f, new Vector3(0.07f, 2.2f, 0.07f), chain, 0f);
                    b.AddBox((a + c) * 0.5f + Vector3.up * 2.18f, AxisSize(right, n, 5f, 0.05f, 0.05f), chain, 0f);
                    for (float s = 0.25f; s < 5f; s += 0.25f)
                        b.AddBox(a + right * s + Vector3.up * 1.1f, new Vector3(0.015f, 2.1f, 0.015f), chain, 0f);
                    _solid.AddBox((a + c) * 0.5f + Vector3.up * 1.1f, AxisSize(right, n, 5f, 2.2f, 0.1f));
                }
            }
        }

        /// <summary>Rich (the Business Man, Cyborg Katana, Mordred): hedges, gold bollards, planters, fountains, a torii gate, knight statues.</summary>
        void RichDressing(CityMeshBuilder b, List<(Vector3 p, Vector3 n)> spots, Vector2Int id, bool isCore)
        {
            var hedge = HDTrees && _lib.hedge != null ? _lib.hedge : DistrictMaterials.Lit(new Color(0.08f, 0.22f, 0.08f), 0f, 0.2f);
            var gold = DistrictMaterials.Lit(RichGold, 1f, 0.82f);
            var marble = Props != null && Props.marble != null ? Props.marble : DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0f, 0.7f);
            var water = DistrictMaterials.Glow(new Color(0.3f, 0.7f, 1f), 1.1f);
            var goldGlow = DistrictMaterials.Glow(RichGold, 4f);
            foreach (var (p, n) in spots)
            {
                var right = Vector3.Cross(n, Vector3.up);
                float roll = DR();
                if (roll < 0.35f)
                {
                    // Hedge along the curb with gold caps.
                    var at = p + n * (sidewalkWidth * 0.5f - 0.6f);
                    b.AddBox(at + Vector3.up * 0.55f, AxisSize(right, n, 4f, 1.1f, 0.7f), hedge, 0f);
                    for (int s = -1; s <= 1; s += 2) b.AddBox(at + right * (s * 2.15f) + Vector3.up * 0.6f, new Vector3(0.3f, 1.2f, 0.3f), gold, 0f);
                    _solid.AddBox(at + Vector3.up * 0.55f, AxisSize(right, n, 4.6f, 1.1f, 0.7f));
                }
                else if (roll < 0.5f)
                {
                    // Marble planter with a trimmed tree.
                    b.AddPrism(p, 0.9f, 0.7f, 12, marble, hedge, Vector2.one, Vector2.zero);
                    if (HDTrees)
                    {
                        var key = new Vector2Int(Mathf.RoundToInt(p.x * 3f) - 71, Mathf.RoundToInt(p.z * 3f) + 233);
                        AddTree(CityTrees.Species.Ornamental, Mathf.FloorToInt(Hash01(key) * CityTrees.Variants), p + Vector3.up * 0.7f,
                            Hash01(key + new Vector2Int(3, 1)) * 360f, 1.15f);
                    }
                    else
                    {
                        b.AddPrism(p + Vector3.up * 0.7f, 0.08f, 1.4f, 6, DistrictMaterials.Lit(new Color(0.2f, 0.14f, 0.1f)), null, Vector2.one, Vector2.zero);
                        b.AddPrism(p + Vector3.up * 2.0f, 0.75f, 1.2f, 10, hedge, hedge, Vector2.one, Vector2.zero);
                    }
                    _solid.AddBox(p + Vector3.up * 0.35f, new Vector3(1.8f, 0.7f, 1.8f));
                }
                else if (roll < 0.6f)
                {
                    // Gold bollards with glowing tops.
                    for (int s = -1; s <= 1; s++)
                    {
                        var at = p + n * (sidewalkWidth * 0.5f - 0.5f) + right * (s * 1.6f);
                        if (StreetBreakables.Building) { StreetBreakables.AddGoldBollard(at, gold, goldGlow); continue; }   // breakable in play
                        b.AddPrism(at, 0.12f, 0.9f, 8, gold, goldGlow, Vector2.one, Vector2.zero);
                        _solid.AddBox(at + Vector3.up * 0.45f, new Vector3(0.24f, 0.9f, 0.24f));
                    }
                }
                else if (roll < 0.63f && isCore)
                {
                    // Fountain.
                    b.AddPrism(p - n * 0.2f, 1.5f, 0.6f, 16, marble, marble, Vector2.one, Vector2.zero);
                    b.AddPrism(p - n * 0.2f + Vector3.up * 0.61f, 1.3f, 0.01f, 16, water, water, Vector2.one, Vector2.zero);
                    b.AddPrism(p - n * 0.2f + Vector3.up * 0.6f, 0.25f, 1.6f, 8, marble, gold, Vector2.one, Vector2.zero);
                    _solid.AddBox(p - n * 0.2f + Vector3.up * 0.3f, new Vector3(3f, 0.6f, 3f));
                    AddPointLight(p + Vector3.up * 1.2f, new Color(0.4f, 0.75f, 1f), 2f, 6f, "Fountain Light", 3f + DR());
                }
            }
            float h = Hash01(id * 23 + new Vector2Int(4, 4));
            if (isCore && h < 0.14f && spots.Count > 0) ToriiGate(b, spots[spots.Count / 2].p, spots[spots.Count / 2].n);
            else if (isCore && h > 0.86f && spots.Count > 1) KnightStatue(b, spots[1].p, spots[1].n, marble, gold);
        }

        /// <summary>A red torii gate over the sidewalk (Cyborg Katana's turf).</summary>
        void ToriiGate(CityMeshBuilder b, Vector3 p, Vector3 n)
        {
            var red = DistrictMaterials.Lit(new Color(0.7f, 0.06f, 0.04f), 0.1f, 0.5f);
            var black = DistrictMaterials.Lit(new Color(0.04f, 0.04f, 0.04f));
            var right = Vector3.Cross(n, Vector3.up);
            float half = sidewalkWidth * 0.5f - 0.3f, h = 5.4f;
            float rot = YRot(n);
            foreach (float s in new[] { -1f, 1f })
            {
                var leg = p + n * (s * half);
                b.AddPrism(leg, 0.22f, h, 10, red, null, Vector2.one, Vector2.zero);
                _solid.AddBox(leg + Vector3.up * (h * 0.5f), new Vector3(0.44f, h, 0.44f));
            }
            b.AddBox(p + Vector3.up * (h - 0.9f), AxisSize(n, right, half * 2f + 1.2f, 0.3f, 0.3f), red, 0f);
            b.AddBox(p + Vector3.up * (h + 0.15f), AxisSize(n, right, half * 2f + 2.4f, 0.35f, 0.45f), black, 0f);
            b.AddBox(p + Vector3.up * (h - 0.05f), AxisSize(n, right, half * 2f + 2f, 0.25f, 0.38f), red, 0f);
            AddPointLight(p + Vector3.up * 3f, new Color(1f, 0.3f, 0.25f), 3f, 9f, "Torii Light", 4f);
        }

        /// <summary>A knight statue on a marble plinth (Mordred).</summary>
        void KnightStatue(CityMeshBuilder b, Vector3 p, Vector3 n, Material marble, Material gold)
        {
            var bronze = DistrictMaterials.Lit(new Color(0.28f, 0.22f, 0.16f), 0.85f, 0.55f);
            var at = p - n * 0.3f;
            float rot = YRot(n);
            b.AddBox(at + Vector3.up * 0.7f, new Vector3(1.6f, 1.4f, 1.6f), marble, rot);
            b.AddBox(at + Vector3.up * 1.45f, new Vector3(1.75f, 0.1f, 1.75f), gold, rot);
            b.AddBox(at + Vector3.up * 2.4f, new Vector3(0.7f, 1.8f, 0.45f), bronze, rot);           // body
            b.AddBox(at + Vector3.up * 3.55f, new Vector3(0.42f, 0.5f, 0.42f), bronze, rot);         // helm
            b.AddBox(at + Vector3.up * 3.3f, new Vector3(1.3f, 0.35f, 0.4f), bronze, rot);           // pauldrons
            var right = Vector3.Cross(n, Vector3.up);
            b.AddBox(at + right * 0.55f + n * 0.25f + Vector3.up * 2.6f, new Vector3(0.12f, 2.6f, 0.08f), gold, rot);   // sword
            b.AddBox(at + right * 0.55f + n * 0.25f + Vector3.up * 3.2f, new Vector3(0.5f, 0.08f, 0.08f), gold, rot);
            _solid.AddBox(at + Vector3.up * 1.8f, new Vector3(1.6f, 3.6f, 1.6f));
            AddPointLight(at + n * 1.5f + Vector3.up * 1f, new Color(1f, 0.85f, 0.6f), 2.5f, 7f, "Statue Light", 3f);
        }

        // ================================================================== zone barriers

        /// <summary>
        /// Holographic walls on the road centre lines between zones. Each segment knows the two zones it
        /// separates; <see cref="ZoneBarrier"/> shows and solidifies it only for hunters who aren't cleared for
        /// one of them.
        /// </summary>
        void BuildZoneBarriers()
        {
            if (_zones == null) return;
            var root = new GameObject("Zone Barriers").transform;
            root.SetParent(_root, false);
            const float H = 7f;
            // Vertical boundaries (between block i-1 and i along x), then horizontal ones.
            for (int i = 1; i < _nx; i++)
                for (int j = 0; j < _nz; j++)
                {
                    var a = _zones[i - 1, j];
                    var c = _zones[i, j];
                    if (a == c) continue;
                    float x = RoadX(i);
                    ZoneBarrier.Create(root, new Vector3(x, 0f, RoadZ(j)), new Vector3(x, 0f, RoadZ(j + 1)), H, a, c);
                }
            for (int j = 1; j < _nz; j++)
                for (int i = 0; i < _nx; i++)
                {
                    var a = _zones[i, j - 1];
                    var c = _zones[i, j];
                    if (a == c) continue;
                    float z = RoadZ(j);
                    ZoneBarrier.Create(root, new Vector3(RoadX(i), 0f, z), new Vector3(RoadX(i + 1), 0f, z), H, a, c);
                }
        }
    }
}
