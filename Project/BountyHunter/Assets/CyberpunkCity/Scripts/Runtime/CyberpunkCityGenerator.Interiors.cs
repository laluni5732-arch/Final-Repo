using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        public enum RoomKind { Hideout, NoodleBar, Arcade, Clinic, Club, GunShop, Store, Pharmacy, Dealership, Garage, Police, Hospital, Hotel, Jail, Casino, House, Hsc, Mechanic }

        const float RoomHeight = 5f;
        const float WallT = 0.3f;
        const float DoorW = 2.2f, DoorH = 3.0f;
        const float PartitionT = 0.2f;

        /// <summary>The spawn point inside the player's hideout (null if no hideout could be placed).</summary>
        public CitySpawnPoint SpawnPoint { get; private set; }
        /// <summary>Downtown sidewalk position used when there is no hideout.</summary>
        public Vector3 FallbackSpawnPosition { get; private set; }
        public Quaternion FallbackSpawnRotation { get; private set; } = Quaternion.identity;

        System.Random _irng;                                   // interiors use their own RNG so the rest of the city is unchanged
        System.Random _srng;                                   // realistic street props (also separate)
        Vector3 _spawnCenter;
        Transform _propRoot;
        int _acCount;

        float SR() => (float)_srng.NextDouble();
        float SR(float a, float b) => a + (b - a) * (float)_srng.NextDouble();
        bool NearSpawn(Vector3 p, float r) { float dx = p.x - _spawnCenter.x, dz = p.z - _spawnCenter.z; return dx * dx + dz * dz < r * r; }

        Transform PropRoot
        {
            get
            {
                if (_propRoot == null) { _propRoot = new GameObject("Street Props").transform; _propRoot.SetParent(_streets, false); }
                return _propRoot;
            }
        }
        readonly List<Vector3> _doorways = new List<Vector3>();
        readonly HashSet<Vector2Int> _interiorBlocks = new HashSet<Vector2Int>();
        Vector2Int _spawnBlock = new Vector2Int(-1, -1), _currentBlock;
        bool _blockHasInterior, _spawnBlockMissed;
        int _shopIndex;
        Mesh _doorMesh;
        Material[] _doorMats;
        /// <summary>
        /// What the interiors around the city are, in the order they're planned (cycles). Gun shops, 24/7 stores,
        /// pharmacies and the clinic are staffed shops (a shopkeeper you talk to and buy from); the noodle bar,
        /// arcade and club are places to visit.
        /// </summary>
        static readonly RoomKind[] ShopKinds =
        {
            RoomKind.GunShop, RoomKind.Store, RoomKind.NoodleBar, RoomKind.Pharmacy, RoomKind.Arcade, RoomKind.GunShop,
            RoomKind.Store, RoomKind.Club, RoomKind.Clinic, RoomKind.Pharmacy, RoomKind.Store, RoomKind.GunShop,
        };
        readonly int[] _staffedCount = new int[4];
        int _shopSignDir = -1;

        static bool IsStaffed(RoomKind k) => k == RoomKind.GunShop || k == RoomKind.Store || k == RoomKind.Pharmacy || k == RoomKind.Clinic;

        static Shop.ShopKind StaffedKind(RoomKind k) => k switch
        {
            RoomKind.GunShop => Shop.ShopKind.Guns,
            RoomKind.Store => Shop.ShopKind.General,
            RoomKind.Pharmacy => Shop.ShopKind.Pharmacy,
            _ => Shop.ShopKind.Clinic,
        };

        float IR() => (float)_irng.NextDouble();
        float IR(float a, float b) => a + (b - a) * (float)_irng.NextDouble();
        T IPick<T>(T[] a) => a[_irng.Next(a.Length)];

        Material IFloor => _lib.interiorFloor != null ? _lib.interiorFloor : _lib.sidewalk;
        Material IWall => _lib.interiorWall != null ? _lib.interiorWall : ConcreteMat;
        Material ICeil => _lib.interiorCeiling != null ? _lib.interiorCeiling : DarkMetal;
        Material IWood => _lib.wood != null ? _lib.wood : DarkMetal;
        Material Fabric(int i) => _lib.fabrics != null && _lib.fabrics.Length > 0
            ? _lib.fabrics[i % _lib.fabrics.Length] : _lib.vehicleBodies[i % _lib.vehicleBodies.Length];

        class Room
        {
            public RoomKind kind;
            public int dir;
            public Vector3 n, right, fwd, faceCenter;   // entrance face; faceCenter at y = 0
            public float faceWidth, depth;               // building extent along the face / into the building
            public float y0, yC;                         // floor and ceiling heights
            public float x0, x1, z1;                     // room extent: x along 'right' (face coords), z into the building
            public float doorX;
            /// <summary>Entrance size (garages have a wide one cars drive through).</summary>
            public float doorW = DoorW, doorH = DoorH;
            public readonly List<Bounds> colliders = new List<Bounds>();
            /// <summary>Dealerships and garages: where the curb is in front of the entrance (y = 0, on the road edge).</summary>
            public Vector3 curb;
            /// <summary>Dealerships: cars on turntables (room-local lx, lz) and where bought cars are delivered.</summary>
            public readonly List<Vector2> showCars = new List<Vector2>();
            public Vector3 deliveryPos;
            public Quaternion deliveryRot = Quaternion.identity;
            /// <summary>Garages: the car lift (room-local centre, size across / along) and the terminal spot.</summary>
            public Vector2 lift, liftSize;
            public Vector2 terminal;
            public readonly List<(Vector3 pos, Color color)> spinLights = new List<(Vector3, Color)>();
            /// <summary>Staffed shops: where the shopkeeper stands (room-local lx, lz) and which way they face.</summary>
            public Vector2 keeper;
            public Vector3 keeperFacing;
            public int shopNumber;
            /// <summary>Item models on display: what shelf, world position and rotation, scale.</summary>
            public readonly List<(Shop.ShopFront.Shelf shelf, Vector3 pos, Quaternion rot, float scale)> displays =
                new List<(Shop.ShopFront.Shelf, Vector3, Quaternion, float)>();
            /// <summary>Houses: the garage door (second opening in the entrance face, face coordinates) and its size.</summary>
            public float door2X, door2W, door2H;
            /// <summary>Districts: the facility this room is (police station, hospital, hotel, jail, casino, house).</summary>
            public FacilityPlan plan;
            /// <summary>The entrance's sliding door (after FinishRoom).</summary>
            public CitySlidingDoor slidingDoor;
            /// <summary>Districts: interactive spots placed while furnishing (what, world position, rotation).</summary>
            public readonly List<(string what, Vector3 pos, Quaternion rot)> spots = new List<(string, Vector3, Quaternion)>();
            /// <summary>Top of the tier the room sits in (world y), set by PlanFacility.</summary>
            public float tierTop;
            /// <summary>Hotels: the multi-floor core (elevator, guest corridors, room doors) built above the lobby.</summary>
            public HotelLayout hotel;
            public float W => x1 - x0;
            public float D => z1 - WallT;
            public float Cx => (x0 + x1) * 0.5f;
            /// <summary>Room-local position: lx from the room centre line, lz from the inside of the entrance wall, y above the floor.</summary>
            public Vector3 P(float lx, float lz, float y) => faceCenter + right * (Cx + lx) + fwd * (WallT + lz) + Vector3.up * (y0 + y);
        }

        static Vector3 AxisSize(Vector3 a, Vector3 b, float sa, float sy, float sb) =>
            new Vector3(Mathf.Abs(a.x) * sa + Mathf.Abs(b.x) * sb, sy, Mathf.Abs(a.z) * sa + Mathf.Abs(b.z) * sb);

        // =====================================================================================
        //  Planning
        // =====================================================================================

        void ResetInteriors()
        {
            _irng = new System.Random(seed * 7919 + 17);
            _srng = new System.Random(seed * 13 + 7);
            _propRoot = null;
            _acCount = 0;
            _spawnCenter = Vector3.zero;
            _doorways.Clear();
            _interiorBlocks.Clear();
            _serviceBlocks.Clear();
            System.Array.Clear(_serviceMade, 0, _serviceMade.Length);
            _curbObstacles.Clear();
            _driveways.Clear();
            _groundHoles.Clear();
            _blockHole = null;
            _spawnBlock = new Vector2Int(-1, -1);
            _spawnBlockMissed = false;
            _shopIndex = 0;
            _blockShopKind.Clear();
            _facilityBlocks.Clear();
            for (int i = 0; i < _staffedCount.Length; i++) _staffedCount[i] = 0;
            _shopSignDir = -1;
            _doorMesh = null;
            SpawnPoint = null;
        }

        /// <summary>The hideout goes in the downtown block nearest the centre; shops are spread over the inner city.</summary>
        void ChooseInteriorBlocks(List<Vector2Int> coreByDistance, HashSet<Vector2Int> mega, HashSet<Vector2Int> plaza)
        {
            var usable = new List<Vector2Int>();
            foreach (var id in coreByDistance) if (!mega.Contains(id) && !plaza.Contains(id)) usable.Add(id);
            if (usable.Count == 0) return;
            _spawnBlock = usable[0];
            _spawnCenter = new Vector3((RoadX(_spawnBlock.x) + RoadX(_spawnBlock.x + 1)) * 0.5f, 0f, (RoadZ(_spawnBlock.y) + RoadZ(_spawnBlock.y + 1)) * 0.5f);
            _interiorBlocks.Add(_spawnBlock);
            // Districts: police stations, hospitals, hotels, jails, the casino and houses get their own blocks first.
            ChooseFacilityBlocks(usable);
            usable.RemoveAll(id => _facilityBlocks.ContainsKey(id));
            int inner = Mathf.Max(1, Mathf.CeilToInt(usable.Count * 0.6f));
            var rest = usable.GetRange(1, Mathf.Min(inner, usable.Count) - 1);
            rest.Sort((a, b) => Hash01(a * 7 + new Vector2Int(3, 11)).CompareTo(Hash01(b * 7 + new Vector2Int(3, 11))));
            // Shops where every hunter can reach them (Downtown, the Subs) come first and get the staffed shops.
            if (_zones != null)
            {
                var open = rest.FindAll(id => ZoneOfBlock(id.x, id.y) == Districts.ZoneId.Downtown || ZoneOfBlock(id.x, id.y) == Districts.ZoneId.Subs);
                var closed = rest.FindAll(id => !open.Contains(id));
                int closedShare = Mathf.Min(closed.Count, Mathf.Max(0, interiorCount / 4));
                rest = new List<Vector2Int>(open);
                rest.InsertRange(Mathf.Min(rest.Count, interiorCount - closedShare), closed);
            }
            int planned = 0;
            for (int k = 0; k < rest.Count && _interiorBlocks.Count < interiorCount + 1 + _facilityBlocks.Count; k++)
            {
                _interiorBlocks.Add(rest[k]);
                _blockShopKind[rest[k]] = ShopKinds[planned++ % ShopKinds.Length];
            }
            ChooseServiceBlocks(usable);
        }

        void BeginBlock(Vector2Int id)
        {
            _currentBlock = id;
            _blockHole = null;
            _blockHasInterior = false;
            _shopSignDir = -1;
        }

        void EndBlock(Vector2Int id)
        {
            if (id == _spawnBlock && SpawnPoint == null) _spawnBlockMissed = true;
        }

        Room PlanRoom(Tier t, bool[] street)
        {
            if (!_interiorBlocks.Contains(_currentBlock) || _blockHasInterior) return null;
            if (t.round || t.y1 - t.y0 < RoomHeight + 4f || t.size.x < 9f || t.size.y < 9f) return null;
            if (_facilityBlocks.TryGetValue(_currentBlock, out var facility)) return PlanFacility(t, street, facility);
            bool hideout = SpawnPoint == null && (_currentBlock == _spawnBlock || _spawnBlockMissed);
            if (!hideout && _serviceBlocks.TryGetValue(_currentBlock, out var service)) return PlanService(t, street, service);

            int best = -1; float bestW = 0f;
            for (int d = 0; d < 4; d++)
            {
                if (!street[d]) continue;
                float w = d % 2 == 0 ? t.size.x : t.size.y;
                if (w > bestW + 0.01f) { best = d; bestW = w; }
            }
            if (best < 0 || bestW < (hideout ? 9.5f : 8f)) return null;

            var r = new Room { kind = hideout ? RoomKind.Hideout : _blockShopKind.TryGetValue(_currentBlock, out var planned) ? planned : ShopKinds[_shopIndex % ShopKinds.Length], dir = best };
            Face(t, best, out r.faceCenter, out r.n, out r.right, out r.faceWidth);
            r.fwd = -r.n;
            r.depth = best % 2 == 0 ? t.size.y : t.size.x;
            if (r.depth < 9f) return null;
            r.y0 = t.y0;
            r.yC = t.y0 + RoomHeight;
            float innerW = r.faceWidth - 2f * WallT;
            float W = Mathf.Min(innerW, hideout ? 13f : 17f);
            float D = Mathf.Min(r.depth - 2f * WallT, hideout ? 11f : 14f);
            r.x0 = -r.faceWidth * 0.5f + WallT + IR(0f, innerW - W);
            r.x1 = r.x0 + W;
            r.z1 = WallT + D;
            r.doorX = r.Cx;
            if (!hideout) _shopIndex++;
            if (IsStaffed(r.kind))
            {
                // Stable per city seed: every player in a co-op game gets the same shop names and staff.
                int k = (int)StaffedKind(r.kind);
                r.shopNumber = _staffedCount[k]++ + seed % 5;
                _shopSignDir = best;   // its own sign goes over the door instead of a random one
            }
            _blockHasInterior = true;
            return r;
        }

        // =====================================================================================
        //  Shell: walls with a doorway, floor, ceiling, partitions
        // =====================================================================================

        void BuildShell(CityMeshBuilder b, Tier t, Material facade, Vector2 uvOff, float baseY, Room r)
        {
            // Everything above the room is the normal building.
            var upper = t;
            upper.y0 = r.yC;
            AddTier(b, upper, facade, uvOff, baseY, true);

            float xMin = t.c.x - t.size.x * 0.5f, xMax = t.c.x + t.size.x * 0.5f;
            float zMin = t.c.y - t.size.y * 0.5f, zMax = t.c.y + t.size.y * 0.5f;
            if (r.kind == RoomKind.Garage || r.kind == RoomKind.House) GarageFloor(b, r, xMin + WallT, zMin + WallT, xMax - WallT, zMax - WallT);
            else FloorQuad(b, (r.kind == RoomKind.Dealership || r.kind == RoomKind.Hsc) && Props != null && Props.tilesTerrazzo != null ? Props.tilesTerrazzo : IFloor,
                xMin + WallT, zMin + WallT, xMax - WallT, zMax - WallT, r.y0 + 0.01f, 4f);
            // Ceiling (faces down)
            float yc = r.yC - 0.005f;
            b.AddQuad(ICeil, new Vector3(xMin, yc, zMin), new Vector3(xMin, yc, zMax), new Vector3(xMax, yc, zMax), new Vector3(xMax, yc, zMin),
                new Vector2(xMin, zMin) / 4f, new Vector2(xMin, zMax) / 4f, new Vector2(xMax, zMax) / 4f, new Vector2(xMax, zMin) / 4f);

            // Perimeter walls; facade UVs continue around the building exactly like AddBox does.
            float[] uStart = { 0f, t.size.x, t.size.x + t.size.y, 2f * t.size.x + t.size.y };
            for (int d = 0; d < 4; d++)
            {
                Face(t, d, out var fc, out var n, out var right, out var w);
                ShellWall(b, r, fc, n, right, w, uStart[d], d == r.dir, facade, uvOff, baseY);
            }

            // Partitions keep big buildings' rooms at a furnishable size.
            float innerMin = -r.faceWidth * 0.5f + WallT, innerMax = r.faceWidth * 0.5f - WallT;
            bool backWall = r.z1 < r.depth - WallT - 0.05f;
            float zEnd = backWall ? r.z1 + PartitionT : r.z1;
            if (r.x0 > innerMin + 0.05f) Partition(b, r, r.x0 - PartitionT * 0.5f, WallT, zEnd, true);
            if (r.x1 < innerMax - 0.05f) Partition(b, r, r.x1 + PartitionT * 0.5f, WallT, zEnd, true);
            if (backWall) Partition(b, r, r.z1 + PartitionT * 0.5f, r.x0 - PartitionT, r.x1 + PartitionT, false);
        }

        void ShellWall(CityMeshBuilder b, Room r, Vector3 fc, Vector3 n, Vector3 right, float w, float uStart, bool door,
                       Material facade, Vector2 uvOff, float baseY)
        {
            float y0 = r.y0, y1 = r.yC;
            float dW = r.doorW, dH = r.doorH;
            var segs = new List<Vector4>(6); // (s0, s1, yBottom, yTop) along the face
            var windows = new List<Vector4>(2);
            if (!door) segs.Add(new Vector4(-w * 0.5f, w * 0.5f, y0, y1));
            else
            {
                // Openings: the entrance, plus big display windows either side of it in a showroom.
                var holes = new List<Vector4> { new Vector4(r.doorX - dW * 0.5f, r.doorX + dW * 0.5f, y0, y0 + dH) };
                if (r.door2W > 0.01f)
                {
                    holes.Add(new Vector4(r.door2X - r.door2W * 0.5f, r.door2X + r.door2W * 0.5f, y0, y0 + r.door2H));
                    holes.Sort((p, q) => p.x.CompareTo(q.x));
                }
                if (r.kind == RoomKind.Dealership || r.kind == RoomKind.Hsc)
                {
                    float sill = y0 + 0.45f, head = r.kind == RoomKind.Hsc ? y1 - 0.9f : y0 + 3.7f;
                    float l0 = r.x0 + 0.45f, l1 = r.doorX - dW * 0.5f - 0.6f;
                    float q0 = r.doorX + dW * 0.5f + 0.6f, q1 = r.x1 - 0.45f;
                    if (l1 - l0 > 1.2f) windows.Add(new Vector4(l0, l1, sill, head));
                    if (q1 - q0 > 1.2f) windows.Add(new Vector4(q0, q1, sill, head));
                    holes.AddRange(windows);
                    holes.Sort((p, q) => p.x.CompareTo(q.x));
                }
                float at = -w * 0.5f;
                foreach (var h in holes)
                {
                    segs.Add(new Vector4(at, h.x, y0, y1));                        // full-height wall up to the opening
                    if (h.z > y0 + 0.01f) segs.Add(new Vector4(h.x, h.y, y0, h.z)); // sill below it
                    segs.Add(new Vector4(h.x, h.y, h.w, y1));                      // wall above it
                    at = h.y;
                }
                segs.Add(new Vector4(at, w * 0.5f, y0, y1));
            }
            float U(float s) => uvOff.x + (uStart + s + w * 0.5f) / FacadeTile;
            float V(float y) => uvOff.y + (y - baseY) / FacadeTile;
            foreach (var s in segs)
            {
                if (s.y - s.x < 0.01f) continue;
                float sw = s.y - s.x, sh = s.w - s.z, sm = (s.x + s.y) * 0.5f, ym = (s.z + s.w) * 0.5f;
                AddPanel(b, facade, fc + right * sm + Vector3.up * ym, n, sw, sh, new Vector2(U(s.x), V(s.z)), new Vector2(U(s.y), V(s.w)));
                float i0 = Mathf.Max(s.x, -w * 0.5f + WallT), i1 = Mathf.Min(s.y, w * 0.5f - WallT);
                if (i1 - i0 > 0.01f)
                    AddPanel(b, IWall, fc - n * WallT + right * ((i0 + i1) * 0.5f) + Vector3.up * ym, -n, i1 - i0, sh,
                        new Vector2(0f, (s.z - y0) / RoomHeight), new Vector2((i1 - i0) / 4f, (s.w - y0) / RoomHeight));
                r.colliders.Add(new Bounds(fc - n * (WallT * 0.5f) + right * sm + Vector3.up * ym, AxisSize(right, n, sw, sh, WallT)));
            }
            if (!door) return;

            // Door frame: jambs + lintel close the wall cavity, neon outline outside, number sign above.
            float rot = YRot(n);
            var dc = fc + right * r.doorX + Vector3.up * y0;
            for (int sgn = -1; sgn <= 1; sgn += 2)
                b.AddBox(dc + right * (sgn * (dW * 0.5f + 0.08f)) - n * (WallT * 0.5f) + Vector3.up * (dH * 0.5f),
                    new Vector3(0.16f, dH, WallT + 0.12f), rot, DarkMetal, DarkMetal, null, Vector2.one, Vector2.zero);
            b.AddBox(dc - n * (WallT * 0.5f) + Vector3.up * (dH + 0.1f), new Vector3(dW + 0.32f, 0.2f, WallT + 0.12f), rot,
                DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
            var neon = r.kind == RoomKind.Hideout ? _lib.neon[1 % _lib.neon.Length] : IPick(_lib.neon);
            b.AddBox(dc + n * 0.09f + Vector3.up * (dH + 0.28f), new Vector3(dW + 0.5f, 0.07f, 0.07f), neon, rot);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                b.AddBox(dc + n * 0.09f + right * (sgn * (dW * 0.5f + 0.25f)) + Vector3.up * ((dH + 0.28f) * 0.5f),
                    new Vector3(0.07f, dH + 0.28f, 0.07f), neon, rot);
            foreach (var win in windows) ShowroomWindow(b, r, fc, n, right, win);
            if (r.kind == RoomKind.Hideout)
            {
                var uv = GlyphRow(3, _irng);
                AddPanel(b, _lib.signs[1 % _lib.signs.Length], dc + n * 0.08f + Vector3.up * (DoorH + 0.7f) + right * (DoorW * 0.5f - 0.5f), n, 0.9f, 0.3f, uv.min, uv.max);
            }
        }

        void Partition(CityMeshBuilder b, Room r, float at, float from, float to, bool alongDepth)
        {
            Vector3 c; Vector3 size;
            float rh = r.yC - r.y0;   // RoomHeight, or the HSC lobby's taller ceiling
            float ym = r.y0 + rh * 0.5f;
            if (alongDepth)
            {
                c = r.faceCenter + r.right * at + r.fwd * ((from + to) * 0.5f) + Vector3.up * ym;
                size = new Vector3(PartitionT, rh, to - from);
            }
            else
            {
                c = r.faceCenter + r.right * ((from + to) * 0.5f) + r.fwd * at + Vector3.up * ym;
                size = new Vector3(to - from, rh, PartitionT);
            }
            b.AddBox(c, size, YRot(r.fwd), IWall, null, null, new Vector2(4f, RoomHeight), Vector2.zero);
            r.colliders.Add(new Bounds(c, AxisSize(r.right, r.fwd, size.x, size.y, size.z)));
        }

        // =====================================================================================
        //  Furnishing helpers (room-local coordinates)
        // =====================================================================================

        void RBox(CityMeshBuilder b, Room r, float lx, float lz, float y, float sx, float sy, float sz, Material m, bool collide = true)
        {
            var c = r.P(lx, lz, y + sy * 0.5f);
            b.AddBox(c, new Vector3(sx, sy, sz), m, YRot(r.fwd));
            if (collide) r.colliders.Add(new Bounds(c, AxisSize(r.right, r.fwd, sx, sy, sz)));
        }

        static void RCollider(Room r, float lx, float lz, float y, float sx, float sy, float sz) =>
            r.colliders.Add(new Bounds(r.P(lx, lz, y + sy * 0.5f), AxisSize(r.right, r.fwd, sx, sy, sz)));

        const float InteriorLightBoost = 2.4f;

        void RLight(Room r, float lx, float lz, float y, Color c, float intensity, float range) =>
            AddPointLight(r.P(lx, lz, y), c, intensity * InteriorLightBoost, range * 1.15f, $"{r.kind} Light", 10f + IR());

        void CeilingNeon(CityMeshBuilder b, Room r, Material m)
        {
            float H = RoomHeight - 0.12f, W = r.W, D = r.D;
            RBox(b, r, 0f, 0.08f, H, W - 0.2f, 0.05f, 0.05f, m, false);
            RBox(b, r, 0f, D - 0.08f, H, W - 0.2f, 0.05f, 0.05f, m, false);
            RBox(b, r, -W * 0.5f + 0.08f, D * 0.5f, H, 0.05f, 0.05f, D - 0.2f, m, false);
            RBox(b, r, W * 0.5f - 0.08f, D * 0.5f, H, 0.05f, 0.05f, D - 0.2f, m, false);
        }

        void Poster(CityMeshBuilder b, Room r, float lx, float lz, float y, Vector3 facing, float w, float h)
        {
            var ad = AdCell(_irng);
            AddPanel(b, IPick(_lib.billboards), r.P(lx, lz, y), facing, w, h, ad.min, ad.max);
        }

        void FurnishRoom(CityMeshBuilder b, Room r)
        {
            // Soft fill so furniture reads; each layout adds its own coloured accent lights on top.
            RLight(r, 0f, r.D * 0.5f, RoomHeight - 0.4f, new Color(0.85f, 0.8f, 1f), 2.2f, Mathf.Max(r.W, r.D) * 0.85f);
            switch (r.kind)
            {
                case RoomKind.Hideout: FurnishHideout(b, r); break;
                case RoomKind.NoodleBar: FurnishNoodleBar(b, r); break;
                case RoomKind.Arcade: FurnishArcade(b, r); break;
                case RoomKind.Clinic: FurnishClinic(b, r); break;
                case RoomKind.GunShop: FurnishGunShop(b, r); break;
                case RoomKind.Store: FurnishStore(b, r); break;
                case RoomKind.Pharmacy: FurnishPharmacy(b, r); break;
                case RoomKind.Dealership: FurnishDealership(b, r); break;
                case RoomKind.Garage: FurnishGarage(b, r); break;
                case RoomKind.Hsc: FurnishHsc(b, r); break;
                case RoomKind.Mechanic: FurnishMechanic(b, r); break;
                case RoomKind.Police: case RoomKind.Hospital: case RoomKind.Hotel: case RoomKind.Jail: case RoomKind.Casino: case RoomKind.House:
                    FurnishFacility(b, r); break;
                default: FurnishClub(b, r); break;
            }
        }

        // =====================================================================================
        //  Room layouts
        // =====================================================================================

        void FurnishHideout(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = _lib.neon[0];
            // Rug
            RBox(b, r, 0f, D * 0.47f, 0f, Mathf.Min(W - 4f, 4.5f), 0.02f, Mathf.Min(D - 4.5f, 3.5f), Fabric(2), false);
            // Bed (back-left) with under-glow
            float bx = -W * 0.5f + 1.15f, bz = D - 1.25f;
            RBox(b, r, bx, bz, 0f, 2.2f, 0.03f, 2.4f, accent, false);
            RBox(b, r, bx, bz, 0f, 2.1f, 0.4f, 2.3f, IWood);
            RBox(b, r, bx, bz, 0.4f, 2.0f, 0.22f, 2.2f, Fabric(0), false);
            RBox(b, r, bx, D - 0.45f, 0.62f, 1.6f, 0.14f, 0.45f, ConcreteMat, false);
            RBox(b, r, bx, D - 0.05f, 0.6f, 2.1f, 0.9f, 0.08f, IWood, false);                       // headboard
            // Desk + triple monitor rig (back-right)
            float dx = W * 0.5f - 1.4f, dz = D - 0.55f;
            RBox(b, r, dx, dz, 0.72f, 2.4f, 0.06f, 0.9f, IWood, false);
            RBox(b, r, dx - 1.1f, dz, 0f, 0.08f, 0.72f, 0.8f, DarkMetal, false);
            RBox(b, r, dx + 1.1f, dz, 0f, 0.08f, 0.72f, 0.8f, DarkMetal, false);
            RCollider(r, dx, dz, 0f, 2.4f, 0.8f, 0.9f);
            for (int i = -1; i <= 1; i++)
            {
                float my = 0.82f + (i == 0 ? 0.06f : 0f);
                RBox(b, r, dx + i * 0.72f, dz + 0.2f, my, 0.68f, 0.44f, 0.04f, DarkMetal, false);
                var ad = AdCell(_irng);
                AddPanel(b, IPick(_lib.billboards), r.P(dx + i * 0.72f, dz + 0.17f, my + 0.22f), -r.fwd, 0.62f, 0.38f, ad.min, ad.max);
            }
            RBox(b, r, dx, dz - 0.3f, 0.78f, 0.5f, 0.02f, 0.18f, _lib.neon[1], false);               // keyboard glow
            // Chair
            RBox(b, r, dx, dz - 0.95f, 0f, 0.08f, 0.45f, 0.08f, DarkMetal, false);
            RBox(b, r, dx, dz - 0.95f, 0.45f, 0.55f, 0.08f, 0.55f, Fabric(3), false);
            RBox(b, r, dx, dz - 1.2f, 0.53f, 0.55f, 0.65f, 0.08f, Fabric(3), false);
            RCollider(r, dx, dz - 1.0f, 0f, 0.6f, 1.1f, 0.6f);
            // Couch + coffee table (left wall)
            float cz = D * 0.45f;
            RBox(b, r, -W * 0.5f + 0.5f, cz, 0f, 0.95f, 0.42f, 2.4f, Fabric(1));
            RBox(b, r, -W * 0.5f + 0.14f, cz, 0.42f, 0.25f, 0.5f, 2.4f, Fabric(1), false);
            RBox(b, r, -W * 0.5f + 0.5f, cz - 1.28f, 0f, 0.95f, 0.62f, 0.16f, Fabric(1), false);
            RBox(b, r, -W * 0.5f + 0.5f, cz + 1.28f, 0f, 0.95f, 0.62f, 0.16f, Fabric(1), false);
            RBox(b, r, -W * 0.5f + 1.7f, cz, 0f, 0.55f, 0.38f, 1.1f, IWood);
            Poster(b, r, -W * 0.5f + 0.02f, cz, 1.9f, r.right, 1.6f, 1.0f);
            // Kitchenette (right wall, near the door)
            RBox(b, r, W * 0.5f - 0.35f, 2.3f, 0f, 0.65f, 0.92f, 2.4f, DarkMetal);
            RBox(b, r, W * 0.5f - 0.35f, 2.3f, 0.92f, 0.7f, 0.04f, 2.45f, ConcreteMat, false);
            RBox(b, r, W * 0.5f - 0.2f, 2.3f, 1.55f, 0.35f, 0.7f, 2.4f, IWood, false);                // wall cabinets
            RBox(b, r, W * 0.5f - 0.4f, 2.3f, 1.53f, 0.04f, 0.03f, 2.35f, accent, false);              // under-cabinet strip
            RBox(b, r, W * 0.5f - 0.42f, 4.0f, 0f, 0.75f, 1.95f, 0.75f, _lib.vehicleBodies[1 % _lib.vehicleBodies.Length]);
            // Shelves with glowing trinkets (right wall, middle)
            float sz = Mathf.Max(5.4f, D * 0.66f);
            if (sz + 0.8f < dz - 1.4f)
            {
                RBox(b, r, W * 0.5f - 0.22f, sz, 0f, 0.4f, 2.1f, 1.6f, IWood);
                for (int k = 0; k < 6; k++)
                    RBox(b, r, W * 0.5f - 0.48f, sz - 0.6f + (k % 3) * 0.6f, 0.55f + (k / 3) * 0.75f, 0.12f, 0.18f, 0.12f, IPick(_lib.neon), false);
            }
            // Neon sign above the bed/desk
            var sign = _lib.signs[0];
            float sw = Mathf.Min(W - 5f, 3.6f);
            if (sw > 1.5f)
            {
                var uv = GlyphRow(5, _irng);
                RBox(b, r, 0f, D - 0.06f, 2.35f, sw + 0.3f, sw / 5f + 0.3f, 0.06f, DarkMetal, false);
                AddPanel(b, sign, r.P(0f, D - 0.1f, 2.5f + sw / 10f), -r.fwd, sw, sw / 5f, uv.min, uv.max);
            }
            // Entrance wall (what you see when you spawn): neon door frame, posters, console table with a lamp.
            float dl = r.doorX - r.Cx;
            var doorNeon = _lib.neon[1 % _lib.neon.Length];
            AddFrame(b, doorNeon, r.P(dl, 0.04f, DoorH * 0.5f + 0.12f), r.fwd, DoorW + 0.45f, DoorH + 0.3f, 0.06f);
            Poster(b, r, dl - 2.6f, 0.02f, 2.0f, r.fwd, 1.1f, 1.5f);
            Poster(b, r, dl + 2.6f, 0.02f, 2.0f, r.fwd, 1.1f, 1.5f);
            RBox(b, r, dl - 2.6f, 0.25f, 0f, 1.4f, 0.8f, 0.4f, IWood);
            RBox(b, r, dl - 2.9f, 0.25f, 0.8f, 0.12f, 0.35f, 0.12f, _lib.lampWarm, false);
            RBox(b, r, dl - 2.2f, 0.25f, 0.8f, 0.3f, 0.12f, 0.2f, IPick(_lib.neon), false);
            RLight(r, dl, 1.3f, 2.8f, new Color(0.55f, 0.85f, 1f), 1.6f, 5f);
            RLight(r, dl - 2.9f, 0.6f, 1.3f, new Color(1f, 0.7f, 0.45f), 0.8f, 3f);

            CeilingNeon(b, r, accent);
            RBox(b, r, 0f, D * 0.5f, H - 0.08f, 1.2f, 0.06f, 1.2f, _lib.lampWarm, false);
            RLight(r, 0f, D * 0.5f, H - 0.8f, new Color(1f, 0.72f, 0.5f), 4f, Mathf.Max(W, D) * 0.75f);
            RLight(r, dx, dz - 0.6f, 1.4f, new Color(0.35f, 0.8f, 1f), 1.5f, 4f);
            RLight(r, 0f, D - 1f, 2.6f, SignColor(sign), 3f, 6f);
            RLight(r, bx, bz, 0.3f, SignColor(accent), 1.5f, 3.5f);
        }

        void FurnishNoodleBar(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = IPick(_lib.neon);
            float cz = D * 0.58f, cw = W - 3f;
            // Counter with stools
            RBox(b, r, 0f, cz, 0f, cw, 1.0f, 0.7f, IWood);
            RBox(b, r, 0f, cz, 1.0f, cw + 0.1f, 0.05f, 0.85f, DarkMetal, false);
            RBox(b, r, 0f, cz - 0.37f, 0.1f, cw, 0.05f, 0.03f, accent, false);
            for (float x = -cw * 0.5f + 0.5f; x <= cw * 0.5f - 0.5f; x += 1.1f)
            {
                RBox(b, r, x, cz - 0.85f, 0f, 0.09f, 0.7f, 0.09f, DarkMetal, false);
                RBox(b, r, x, cz - 0.85f, 0.7f, 0.45f, 0.07f, 0.45f, Fabric(0), false);
                RCollider(r, x, cz - 0.85f, 0f, 0.45f, 0.78f, 0.45f);
            }
            // Kitchen line along the back wall
            RBox(b, r, 0f, D - 0.4f, 0f, W - 1f, 0.9f, 0.7f, DarkMetal);
            for (float x = -W * 0.5f + 1.2f; x < W * 0.5f - 1f; x += 1.3f)
                b.AddPrism(r.P(x, D - 0.4f, 0.9f), 0.25f, 0.35f, 10, DarkMetal, ConcreteMat, new Vector2(2, 2), Vector2.zero);
            // Menu boards
            for (int i = -1; i <= 1; i++)
            {
                var uv = GlyphColumn(4, _irng);
                AddPanel(b, IPick(_lib.signs), r.P(i * 2.2f, D - 0.03f, 2.7f), -r.fwd, 0.7f, 2.4f, uv.min, uv.max);
            }
            var sign = IPick(_lib.signs);
            var row = GlyphRow(6, _irng);
            RBox(b, r, 0f, cz + 0.9f, H - 1.25f, 3.3f, 0.75f, 0.1f, DarkMetal, false);
            AddPanel(b, sign, r.P(0f, cz + 0.84f, H - 0.88f), -r.fwd, 3.0f, 0.5f, row.min, row.max);
            // Paper lanterns over the counter
            for (float x = -cw * 0.5f + 0.8f; x <= cw * 0.5f - 0.6f; x += 1.8f)
            {
                RBox(b, r, x, cz, H - 0.95f, 0.02f, 0.95f, 0.02f, DarkMetal, false);
                RBox(b, r, x, cz, H - 1.45f, 0.32f, 0.5f, 0.32f, _lib.lampWarm, false);
            }
            // Two small tables near the entrance
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float tx = sgn * (W * 0.5f - 1.5f);
                RBox(b, r, tx, 2.1f, 0.72f, 0.9f, 0.05f, 0.9f, IWood, false);
                RBox(b, r, tx, 2.1f, 0f, 0.1f, 0.72f, 0.1f, DarkMetal, false);
                RCollider(r, tx, 2.1f, 0f, 0.9f, 0.77f, 0.9f);
                RBox(b, r, tx, 1.25f, 0f, 0.4f, 0.45f, 0.4f, Fabric(0));
                RBox(b, r, tx, 2.95f, 0f, 0.4f, 0.45f, 0.4f, Fabric(0));
            }
            Poster(b, r, -W * 0.5f + 0.02f, D * 0.3f, 2f, r.right, 1.2f, 1.2f);
            CeilingNeon(b, r, accent);
            RLight(r, -cw * 0.25f, cz - 0.5f, H - 1.6f, new Color(1f, 0.6f, 0.35f), 3f, 6f);
            RLight(r, cw * 0.25f, cz - 0.5f, H - 1.6f, new Color(1f, 0.6f, 0.35f), 3f, 6f);
            RLight(r, 0f, 2.2f, H - 1f, SignColor(accent), 2.5f, 7f);
        }

        void FurnishArcade(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = IPick(_lib.neon);
            int n = Mathf.Max(1, Mathf.FloorToInt((D - 3.6f) / 1.05f));
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < n; i++)
                    Cabinet(b, r, side * (W * 0.5f - 0.45f), 2.6f + i * 1.05f, -side);
            if (W >= 9f)
                for (float z = 4.6f; z < D - 2.4f; z += 1.05f)
                {
                    Cabinet(b, r, -0.42f, z, -1);
                    Cabinet(b, r, 0.42f, z, 1);
                }
            // Prize counter
            float pw = Mathf.Min(W - 3f, 5f);
            RBox(b, r, 0f, D - 0.5f, 0f, pw, 1.0f, 0.6f, DarkMetal);
            RBox(b, r, 0f, D - 0.5f, 1.0f, pw, 0.03f, 0.62f, _lib.darkGlass, false);
            for (int k = 0; k < 8; k++)
                RBox(b, r, -pw * 0.5f + 0.4f + k * (pw - 0.8f) / 7f, D - 0.12f, 1.3f + (k % 2) * 0.5f, 0.3f, 0.3f, 0.2f, k % 2 == 0 ? Fabric(k / 2) : IPick(_lib.neon), false);
            // Floor and ceiling neon lanes
            RBox(b, r, -W * 0.5f + 1.55f, D * 0.5f, 0f, 0.06f, 0.012f, D - 1.2f, accent, false);
            RBox(b, r, W * 0.5f - 1.55f, D * 0.5f, 0f, 0.06f, 0.012f, D - 1.2f, accent, false);
            for (float z = 1.5f; z < D; z += 2.5f) RBox(b, r, 0f, z, H - 0.1f, W - 0.4f, 0.05f, 0.05f, IPick(_lib.neon), false);
            RLight(r, 0f, D * 0.3f, H - 1f, new Color(1f, 0.2f, 0.8f), 3f, 8f);
            RLight(r, 0f, D * 0.75f, H - 1f, new Color(0.2f, 0.8f, 1f), 3f, 8f);
            RLight(r, 0f, D - 1.2f, 2f, new Color(0.6f, 0.3f, 1f), 2f, 5f);
        }

        /// <summary>Arcade cabinet; <paramref name="face"/> = +1 faces 'right', -1 faces '-right'.</summary>
        void Cabinet(CityMeshBuilder b, Room r, float lx, float lz, int face)
        {
            var dir = r.right * face;
            RBox(b, r, lx, lz, 0f, 0.8f, 1.85f, 0.85f, DarkMetal);
            var ad = AdCell(_irng);
            AddPanel(b, IPick(_lib.billboards), r.P(lx, lz, 1.3f) + dir * 0.41f, dir, 0.66f, 0.5f, ad.min, ad.max);
            var uv = GlyphRow(4, _irng);
            AddPanel(b, IPick(_lib.signs), r.P(lx, lz, 1.72f) + dir * 0.41f, dir, 0.72f, 0.2f, uv.min, uv.max);
            RBox(b, r, lx + face * 0.5f, lz, 0.92f, 0.22f, 0.06f, 0.7f, IPick(_lib.neon), false);
        }

        void FurnishClinic(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var cyan = _lib.neon[1 % _lib.neon.Length];
            var holo = _lib.holograms[0];
            // Surgical bed under a lamp
            float zc = D * 0.62f;
            RBox(b, r, 0f, zc, 0f, 0.5f, 0.55f, 0.5f, DarkMetal, false);
            RBox(b, r, 0f, zc, 0.55f, 0.85f, 0.14f, 2.0f, Fabric(3), false);
            RBox(b, r, 0f, zc, 0.5f, 0.9f, 0.04f, 2.05f, cyan, false);
            RCollider(r, 0f, zc, 0f, 0.85f, 0.7f, 2.0f);
            RBox(b, r, 0f, zc, H - 0.7f, 0.08f, 0.7f, 0.08f, DarkMetal, false);
            RBox(b, r, 0f, zc, H - 0.85f, 1.1f, 0.12f, 1.1f, _lib.lampCool, false);
            // Robotic arms (simple segments)
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                RBox(b, r, sgn * 1.0f, zc - 0.6f, 0f, 0.25f, 1.6f, 0.25f, DarkMetal);
                RBox(b, r, sgn * 0.75f, zc - 0.6f, 1.5f, 0.6f, 0.12f, 0.12f, DarkMetal, false);
                RBox(b, r, sgn * 0.5f, zc - 0.6f, 1.35f, 0.08f, 0.2f, 0.08f, cyan, false);
            }
            // Tool bench + vials (right wall)
            RBox(b, r, W * 0.5f - 0.4f, zc, 0f, 0.7f, 0.92f, 3f, DarkMetal);
            for (int k = 0; k < 9; k++)
                RBox(b, r, W * 0.5f - 0.4f, zc - 1.3f + k * 0.32f, 0.92f, 0.07f, 0.22f, 0.07f, k % 3 == 0 ? _lib.neon[4 % _lib.neon.Length] : cyan, false);
            // Diagnostic screens (left wall) + spinning body hologram
            Poster(b, r, -W * 0.5f + 0.02f, zc - 1f, 1.8f, r.right, 1.4f, 0.9f);
            Poster(b, r, -W * 0.5f + 0.02f, zc + 0.6f, 1.8f, r.right, 1.4f, 0.9f);
            float hx = -W * 0.5f + 1.6f, hz = D - 1.4f;
            RBox(b, r, hx, hz, 0f, 1.2f, 0.12f, 1.2f, DarkMetal);
            b.AddPrism(r.P(hx, hz, 0.12f), 0.62f, 0.05f, 24, cyan, null, Vector2.one, Vector2.zero);
            b.AddPrism(r.P(hx, hz, 0.2f), 0.4f, 1.7f, 16, holo, null, new Vector2(0.5f, 1.7f), Vector2.zero);
            // Holographic privacy curtain + waiting chairs by the door
            AddPanel(b, holo, r.P(W * 0.2f, D * 0.38f, 1.5f), -r.fwd, Mathf.Min(W * 0.45f, 4f), 3f, Vector2.zero, new Vector2(2f, 3f));
            for (int i = 0; i < 3; i++) RBox(b, r, -W * 0.5f + 0.4f, 1.3f + i * 0.7f, 0f, 0.55f, 0.45f, 0.55f, Fabric(1));
            CeilingNeon(b, r, cyan);
            // The doctor waits by the bed, facing the door (talk to them to buy meds).
            r.keeper = new Vector2(-Mathf.Min(1.9f, W * 0.22f), zc - 1.3f);
            r.keeperFacing = -r.fwd;
            RLight(r, 0f, zc, H - 1.4f, new Color(0.85f, 0.95f, 1f), 5f, 6f);
            RLight(r, hx, hz, 1.2f, new Color(0.1f, 0.9f, 1f), 2.5f, 4f);
            RLight(r, 0f, 1.8f, H - 1f, new Color(0.2f, 1f, 0.8f), 2f, 7f);
        }

        // ------------------------------------------------------------------ staffed shops

        /// <summary>
        /// The counter across the room with the shopkeeper behind it; low wings close it off to the side walls.
        /// Returns the counter line (lz of its centre).
        /// </summary>
        float ShopCounter(CityMeshBuilder b, Room r, Material body, Material top, Material accent, bool glassCase)
        {
            float W = r.W, D = r.D;
            float cz = Mathf.Clamp(D * 0.5f, 4.2f, 6.5f), cw = Mathf.Min(W - 2.6f, 6.5f);
            var glass = Props != null && Props.windowGlass != null ? Props.windowGlass : _lib.darkGlass;
            if (glassCase)
            {
                // Display case: metal base, velvet bed, glass box on top (guns inside go in the displays list).
                RBox(b, r, 0f, cz, 0f, cw, 0.62f, 0.72f, body, false);
                RBox(b, r, 0f, cz, 0.62f, cw - 0.06f, 0.015f, 0.66f, Fabric(0), false);
                RBox(b, r, 0f, cz, 0.635f, cw, 0.39f, 0.72f, glass, false);
                RBox(b, r, 0f, cz, 1.02f, cw + 0.04f, 0.03f, 0.76f, top, false);
                RCollider(r, 0f, cz, 0f, cw, 1.05f, 0.72f);
            }
            else
            {
                RBox(b, r, 0f, cz, 0f, cw, 1.0f, 0.72f, body);
                RBox(b, r, 0f, cz, 1.0f, cw + 0.1f, 0.05f, 0.82f, top, false);
            }
            RBox(b, r, 0f, cz - 0.37f, 0.08f, cw, 0.04f, 0.02f, accent, false);   // kick light
            // Wings from the counter to the side walls (staff only behind).
            float wing = (W - cw) * 0.5f;
            for (int sgn = -1; sgn <= 1; sgn += 2)
                RBox(b, r, sgn * (cw * 0.5f + wing * 0.5f), cz, 0f, wing, 1.0f, 0.1f, body);
            // Till on the counter, next to the shopkeeper.
            RBox(b, r, cw * 0.5f - 0.6f, cz + 0.05f, 1.05f, 0.42f, 0.1f, 0.34f, DarkMetal, false);
            RBox(b, r, cw * 0.5f - 0.6f, cz + 0.15f, 1.15f, 0.36f, 0.26f, 0.04f, _lib.darkGlass, false);
            r.keeper = new Vector2(0f, cz + 0.9f);
            r.keeperFacing = -r.fwd;
            return cz;
        }

        /// <summary>Wall shelving unit along a side wall (side = -1 left, +1 right) from lz0 to lz1; returns shelf heights.</summary>
        float[] SideShelves(CityMeshBuilder b, Room r, int side, float lz0, float lz1, Material frame, Material board, int levels = 4)
        {
            float W = r.W, len = lz1 - lz0, x = side * (W * 0.5f - 0.25f), zc = (lz0 + lz1) * 0.5f;
            RBox(b, r, x + side * 0.22f, zc, 0f, 0.04f, 2.2f, len, frame);   // back panel
            for (int e = 0; e < 2; e++) RBox(b, r, x, e == 0 ? lz0 + 0.02f : lz1 - 0.02f, 0f, 0.46f, 2.2f, 0.04f, frame, false);
            var hs = new float[levels];
            for (int i = 0; i < levels; i++)
            {
                hs[i] = 0.18f + i * (2.0f / levels);
                RBox(b, r, x, zc, hs[i] - 0.025f, 0.46f, 0.025f, len - 0.06f, board, false);
            }
            return hs;
        }

        /// <summary>A display spot on a side shelf: the item's long side along the wall, front to the room.</summary>
        void ShelfSpot(Room r, int side, float lz, float shelfY, Shop.ShopFront.Shelf what, float scale = 1f, float yaw = 0f)
        {
            var pos = r.P(side * (r.W * 0.5f - 0.27f), lz, shelfY);
            var rot = Quaternion.LookRotation(r.fwd, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
            r.displays.Add((what, pos, rot, scale));
        }

        void FurnishGunShop(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = _lib.neon[5 % _lib.neon.Length];   // orange
            var steel = Props != null && Props.blackMetal != null ? Props.blackMetal : DarkMetal;
            var plate = Props != null && Props.diamondPlate != null ? Props.diamondPlate : DarkMetal;
            float cz = ShopCounter(b, r, steel, IWood, accent, true);
            float cw = Mathf.Min(W - 2.6f, 6.5f);
            // Handguns in the glass case.
            for (float x = -cw * 0.5f + 0.5f; x <= cw * 0.5f - 1.0f; x += 0.75f)
                r.displays.Add((Shop.ShopFront.Shelf.Handgun, r.P(x, cz, 0.637f), Quaternion.LookRotation(r.right, Vector3.up) * Quaternion.Euler(0f, 0f, 90f), 1f));
            // Gun wall behind the counter: a plate wall with rows of long guns.
            float wallW = Mathf.Min(W - 1.2f, 8f);
            RBox(b, r, 0f, D - 0.06f, 0.9f, wallW, 2.6f, 0.06f, plate, false);
            RBox(b, r, 0f, D - 0.1f, 3.55f, wallW, 0.05f, 0.05f, accent, false);
            int perRow = Mathf.Max(2, Mathf.FloorToInt(wallW / 1.05f));
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < perRow; i++)
                {
                    float x = -wallW * 0.5f + (i + 0.5f) * wallW / perRow;
                    float y = 1.35f + row * 0.72f;
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                        RBox(b, r, x + sgn * 0.22f, D - 0.14f, y - 0.06f, 0.02f, 0.02f, 0.12f, DarkMetal, false);   // hooks
                    r.displays.Add((Shop.ShopFront.Shelf.Weapon, r.P(x, D - 0.16f, y), Quaternion.LookRotation(r.right, Vector3.up), 1f));
                }
            // Ammo on shelves along both side walls, in front of the counter.
            float s0 = 0.9f, s1 = cz - 0.9f;
            if (s1 - s0 > 1.2f)
                for (int side = -1; side <= 1; side += 2)
                {
                    var hs = SideShelves(b, r, side, s0, s1, steel, steel);
                    foreach (var y in hs)
                        for (float z = s0 + 0.25f; z < s1 - 0.15f; z += 0.32f)
                            ShelfSpot(r, side, z, y, Shop.ShopFront.Shelf.Ammo, 1f, side * 90f);
                }
            // Target posters, range lights.
            Poster(b, r, -W * 0.5f + 0.02f, Mathf.Min(D - 1.2f, cz + 1.6f), 2.4f, r.right, 1.0f, 1.3f);
            Poster(b, r, W * 0.5f - 0.02f, Mathf.Min(D - 1.2f, cz + 1.6f), 2.4f, -r.right, 1.0f, 1.3f);
            CeilingNeon(b, r, accent);
            RLight(r, 0f, cz + 1.4f, H - 1.2f, new Color(1f, 0.82f, 0.62f), 6f, 7f);       // over the gun wall
            RLight(r, 0f, cz - 2f, H - 1f, new Color(1f, 0.72f, 0.45f), 6f, 9f);            // shop floor
        }

        void FurnishStore(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = _lib.neon[1 % _lib.neon.Length];   // cyan
            var white = Props != null && Props.ceramic != null ? Props.ceramic : IWall;
            var steel = Props != null && Props.brushedSteel != null ? Props.brushedSteel : DarkMetal;
            CityRuntimeMaterials.Ensure();
            var paints = CityRuntimeMaterials.Paints;
            // Counter along the right wall near the door; the clerk stands between it and the wall.
            float ccx = W * 0.5f - 1.45f, ccz = 2.6f, cl = Mathf.Min(3f, D * 0.3f);
            RBox(b, r, ccx, ccz, 0f, 0.72f, 1.0f, cl, white);
            RBox(b, r, ccx, ccz, 1.0f, 0.82f, 0.05f, cl + 0.1f, steel, false);
            RBox(b, r, ccx - 0.37f, ccz, 0.08f, 0.02f, 0.04f, cl, accent, false);
            RBox(b, r, ccx + 0.05f, ccz - cl * 0.25f, 1.05f, 0.36f, 0.1f, 0.42f, DarkMetal, false);       // till
            RBox(b, r, ccx + 0.15f, ccz - cl * 0.25f, 1.15f, 0.04f, 0.26f, 0.36f, _lib.darkGlass, false);
            RBox(b, r, ccx, ccz + cl * 0.5f + 0.05f, 0f, 0.72f, 1.0f, 0.1f, white);                       // end panel
            r.keeper = new Vector2(W * 0.5f - 0.6f, ccz);
            r.keeperFacing = -r.right;
            // Cigarette / snack rack behind the clerk.
            RBox(b, r, W * 0.5f - 0.12f, ccz, 1.2f, 0.2f, 1.4f, cl, steel, false);
            for (int i = 0; i < 18; i++)
            {
                float zz = ccz - cl * 0.5f + 0.12f + (i % 9) * (cl - 0.24f) / 8f;
                RBox(b, r, W * 0.5f - 0.26f, zz, 1.3f + (i / 9) * 0.55f, 0.08f, 0.22f, 0.14f, paints[(i * 5) % paints.Length], false);
            }
            // Two double-sided aisles of shelves with packaged goods.
            float a0 = 4.2f, a1 = D - 2.0f;
            if (a1 - a0 > 1.5f)
            {
                float aisleW = Mathf.Min(W - 4.6f, 5f);
                for (int k = 0; k < 2; k++)
                {
                    float x = -aisleW * 0.5f + k * aisleW - 0.3f;
                    float zc = (a0 + a1) * 0.5f, len = a1 - a0;
                    RBox(b, r, x, zc, 0f, 0.7f, 0.12f, len, DarkMetal);
                    RBox(b, r, x, zc, 0.12f, 0.06f, 1.55f, len, steel, false);
                    for (int lvl = 0; lvl < 4; lvl++)
                    {
                        float y = 0.16f + lvl * 0.42f;
                        RBox(b, r, x, zc, y, 0.7f, 0.025f, len, white, false);
                        int n = Mathf.FloorToInt(len / 0.26f);
                        for (int i = 0; i < n; i++)
                        {
                            float zz = a0 + 0.13f + i * 0.26f;
                            if (_irng.NextDouble() < 0.15) continue;   // gaps, like a real shop
                            var m = paints[_irng.Next(paints.Length)];
                            float bh = IR(0.14f, 0.3f);
                            for (int sgn = -1; sgn <= 1; sgn += 2)
                                RBox(b, r, x + sgn * 0.2f, zz, y + 0.025f, 0.22f, bh, 0.2f, m, false);
                        }
                    }
                    RCollider(r, x, zc, 0f, 0.7f, 1.8f, len);
                    // Aisle sign.
                    RBox(b, r, x, zc, H - 1.4f, 0.04f, 0.35f, 1.2f, accent, false);
                }
            }
            // Drink fridges along the back wall: lit inside, glass doors.
            float fw = Mathf.Min(W - 3.5f, 6f);
            var glass = Props != null && Props.windowGlass != null ? Props.windowGlass : _lib.darkGlass;
            RBox(b, r, -0.6f, D - 0.4f, 0f, fw, 2.2f, 0.7f, DarkMetal);
            for (int lvl = 0; lvl < 4; lvl++)
                for (float x = -0.6f - fw * 0.5f + 0.12f; x < -0.6f + fw * 0.5f - 0.1f; x += 0.11f)
                    b.AddPrism(r.P(x, D - 0.85f, 0.25f + lvl * 0.48f), 0.04f, 0.26f, 8, paints[(int)((x + 10f) * 9f + lvl) % paints.Length], steel, Vector2.one, Vector2.zero);
            RBox(b, r, -0.6f, D - 0.77f, 2.08f, fw - 0.1f, 0.04f, 0.04f, _lib.lampCool, false);
            AddPanel(b, glass, r.P(-0.6f, D - 0.76f, 1.1f), -r.fwd, fw - 0.1f, 1.95f, Vector2.zero, Vector2.one);
            for (float x = -0.6f - fw * 0.5f; x <= -0.6f + fw * 0.5f + 0.01f; x += fw / 4f)
                RBox(b, r, x, D - 0.76f, 0.1f, 0.05f, 2.0f, 0.04f, steel, false);
            // Gear and meds the clerk sells, on a shelf behind the counter.
            ShelfSpotAt(r, new Vector3(ccx, 1.05f, ccz + cl * 0.12f), Shop.ShopFront.Shelf.Health);
            ShelfSpotAt(r, new Vector3(ccx, 1.05f, ccz + cl * 0.32f), Shop.ShopFront.Shelf.Ammo);
            CeilingNeon(b, r, accent);
            for (float z = 2.5f; z < D - 1f; z += 3f) RBox(b, r, 0f, z, H - 0.08f, W - 2f, 0.04f, 0.3f, _lib.lampCool, false);
            // 24/7 stores are bright: a grid of cool white lights. (No lamp on the clerk: the hologram lights
            // itself, and a lamp there only shows up as a glare on the shiny wall right behind its head.)
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    RLight(r, (i - 0.5f) * W * 0.45f, D * (0.3f + j * 0.42f), H - 0.6f, new Color(0.92f, 0.97f, 1f), 6.5f, 9f);
        }

        void ShelfSpotAt(Room r, Vector3 local, Shop.ShopFront.Shelf what) =>
            r.displays.Add((what, r.P(local.x, local.z, local.y), Quaternion.LookRotation(r.fwd, Vector3.up) * Quaternion.Euler(0f, 90f, 0f), 1f));

        void FurnishPharmacy(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var green = _lib.neon[4 % _lib.neon.Length];
            var white = Props != null && Props.ceramic != null ? Props.ceramic : IWall;
            var steel = Props != null && Props.brushedSteel != null ? Props.brushedSteel : DarkMetal;
            CityRuntimeMaterials.Ensure();
            var paints = CityRuntimeMaterials.Paints;
            float cz = ShopCounter(b, r, white, steel, green, false);
            // Dispensary shelves behind the counter with meds on show.
            float bw = Mathf.Min(W - 1.6f, 7f);
            RBox(b, r, 0f, D - 0.25f, 0f, bw, 2.4f, 0.4f, white);
            for (int lvl = 0; lvl < 4; lvl++)
            {
                float y = 0.5f + lvl * 0.5f;
                RBox(b, r, 0f, D - 0.6f, y, bw, 0.03f, 0.3f, white, false);          // shelf board
                RBox(b, r, 0f, D - 0.755f, y, bw, 0.03f, 0.01f, green, false);       // lit edge
                int n = Mathf.Max(2, Mathf.FloorToInt(bw / 0.7f));
                for (int i = 0; i < n; i++)
                {
                    float x = -bw * 0.5f + (i + 0.5f) * bw / n;
                    r.displays.Add((Shop.ShopFront.Shelf.Health, r.P(x, D - 0.6f, y + 0.03f), Quaternion.LookRotation(r.right, Vector3.up), 1f));
                }
            }
            // Green cross over the shelves.
            RBox(b, r, 0f, D - 0.06f, 3.0f, 0.22f, 0.8f, 0.06f, green, false);
            RBox(b, r, 0f, D - 0.06f, 3.29f, 0.8f, 0.22f, 0.06f, green, false);
            // Retail shelves along the side walls: boxed remedies.
            float s0 = 0.9f, s1 = cz - 0.9f;
            if (s1 - s0 > 1.2f)
                for (int side = -1; side <= 1; side += 2)
                {
                    var hs = SideShelves(b, r, side, s0, s1, white, white);
                    for (int li = 0; li < hs.Length; li++)
                        for (float z = s0 + 0.15f; z < s1 - 0.1f; z += 0.2f)
                        {
                            var m = (li + (int)(z * 5f)) % 3 == 0 ? white : paints[((int)(z * 7f) + li * 3) % paints.Length];
                            RBox(b, r, side * (r.W * 0.5f - 0.3f), z, hs[li], 0.16f, IR(0.12f, 0.22f), 0.13f, m, false);
                        }
                }
            CeilingNeon(b, r, green);
            RLight(r, 0f, D * 0.3f, H - 0.7f, new Color(0.9f, 1f, 0.96f), 7f, 9f);
            RLight(r, 0f, D * 0.7f, H - 0.7f, new Color(0.9f, 1f, 0.96f), 6f, 8f);
            RLight(r, 0f, D - 1.2f, H - 1.2f, new Color(0.6f, 1f, 0.7f), 2.5f, 5f);
        }

        void FurnishClub(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = IPick(_lib.neon);
            // Bar along the right wall with a lit bottle wall
            float bz0 = D * 0.25f, bz1 = D * 0.85f, bl = bz1 - bz0, bm = (bz0 + bz1) * 0.5f;
            float barX = W * 0.5f - 1.6f;
            RBox(b, r, barX, bm, 0f, 0.7f, 1.1f, bl, IWood);
            RBox(b, r, barX, bm, 1.1f, 0.85f, 0.05f, bl + 0.1f, DarkMetal, false);
            RBox(b, r, barX - 0.37f, bm, 0.1f, 0.03f, 0.05f, bl, accent, false);
            for (int s = 0; s < 3; s++)
            {
                float sy = 1.2f + s * 0.5f;
                RBox(b, r, W * 0.5f - 0.2f, bm, sy, 0.35f, 0.04f, bl, DarkMetal, false);
                for (float z = bz0 + 0.15f; z < bz1 - 0.1f; z += 0.26f)
                    RBox(b, r, W * 0.5f - 0.22f, z, sy + 0.04f, 0.08f, 0.28f, 0.08f, IPick(_lib.neon), false);
            }
            for (float z = bz0 + 0.4f; z < bz1 - 0.3f; z += 0.9f)
            {
                RBox(b, r, barX - 0.85f, z, 0f, 0.08f, 0.75f, 0.08f, DarkMetal, false);
                RBox(b, r, barX - 0.85f, z, 0.75f, 0.42f, 0.07f, 0.42f, Fabric(2), false);
                RCollider(r, barX - 0.85f, z, 0f, 0.42f, 0.82f, 0.42f);
            }
            // Light-up dance floor
            float df = Mathf.Min(4.5f, W - 6.5f, D - 5f);
            if (df >= 2.5f)
            {
                int cells = Mathf.FloorToInt(df);
                float dcx = 0.3f, dcz = D * 0.52f;
                for (int i = 0; i < cells; i++)
                    for (int j = 0; j < cells; j++)
                    {
                        float x = dcx - (cells - 1) * 0.5f + i, z = dcz - (cells - 1) * 0.5f + j;
                        var m = (i + j) % 2 == 0 ? _lib.neonFlicker[(i + j * 3) % _lib.neonFlicker.Length] : _lib.darkGlass;
                        RBox(b, r, x, z, 0f, 0.94f, 0.025f, 0.94f, m, false);
                    }
            }
            // DJ booth + giant screen
            float djx = -W * 0.12f;
            RBox(b, r, djx, D - 0.9f, 0f, 2.4f, 1.1f, 0.8f, DarkMetal);
            RBox(b, r, djx, D - 1.31f, 0.5f, 2.4f, 0.06f, 0.02f, accent, false);
            Poster(b, r, djx, D - 0.03f, 2.9f, -r.fwd, Mathf.Min(W - 4f, 5f), 2.6f);
            // Booths along the left wall
            for (float z = 2.4f; z + 0.9f < D - 2f; z += 2.4f)
            {
                RBox(b, r, -W * 0.5f + 0.45f, z, 0f, 0.8f, 0.45f, 1.8f, Fabric(0));
                RBox(b, r, -W * 0.5f + 0.12f, z, 0.45f, 0.2f, 0.6f, 1.8f, Fabric(0), false);
                RBox(b, r, -W * 0.5f + 1.35f, z, 0f, 0.7f, 0.72f, 1.0f, IWood);
                RBox(b, r, -W * 0.5f + 1.35f, z, 0.72f, 0.12f, 0.1f, 0.12f, IPick(_lib.neon), false);
            }
            CeilingNeon(b, r, accent);
            RLight(r, 0.3f, D * 0.52f, H - 0.8f, new Color(1f, 0.15f, 0.7f), 4f, 7f);
            RLight(r, barX - 1f, bm, H - 1.2f, new Color(0.2f, 0.8f, 1f), 3f, 6f);
            RLight(r, djx, D - 2f, 2.5f, new Color(0.6f, 0.25f, 1f), 3f, 5f);
            r.spinLights.Add((r.P(-W * 0.25f, D * 0.5f, H - 0.3f), new Color(1f, 0.2f, 0.75f)));
            r.spinLights.Add((r.P(W * 0.15f, D * 0.5f, H - 0.3f), new Color(0.2f, 0.85f, 1f)));
        }

        // =====================================================================================
        //  Objects that need their own GameObjects: colliders, door, spawn point, volume
        // =====================================================================================

        void FinishRoom(GameObject building, Room r, Vector3 pivot)
        {
            if (addColliders)
                foreach (var bnd in r.colliders)
            {
                var bc = building.AddComponent<BoxCollider>();
                bc.center = bnd.center - pivot;
                bc.size = bnd.size;
            }

            var volGo = new GameObject($"Interior ({r.kind})");
            volGo.transform.SetParent(building.transform, false);
            var vol = volGo.AddComponent<CityInteriorVolume>();
            var bounds = new Bounds(r.P(-r.W * 0.5f, 0f, 0f), Vector3.zero);
            bounds.Encapsulate(r.P(r.W * 0.5f, r.D, r.yC - r.y0 - 0.05f));
            vol.bounds = bounds;
            vol.roomType = r.kind.ToString();
            vol.doorPosition = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            vol.doorOutward = r.n;
            _doorways.Add(vol.doorPosition);

            if (r.kind == RoomKind.Garage || r.kind == RoomKind.Dealership) FinishService(building, r);
            if (r.kind == RoomKind.Mechanic) FinishMechanic(building, r);
            if (r.kind != RoomKind.Garage && r.kind != RoomKind.Mechanic) r.slidingDoor = CreateDoor(building.transform, r);
            if (r.plan != null) FinishFacility(building, r);

            // Staffed shops: the shopkeeper behind the counter, the name sign over the door, goods on display.
            if (IsStaffed(r.kind))
            {
                var kind = StaffedKind(r.kind);
                var keeperFacing = r.keeperFacing.sqrMagnitude > 0.01f ? r.keeperFacing : -r.fwd;
                float ceiling = r.yC > r.y0 + 2.4f ? r.yC - r.y0 : RoomHeight;
                var keeper = Shop.Shopkeeper.Create(building.transform, r.P(r.keeper.x, r.keeper.y, 0f), keeperFacing, kind, r.shopNumber, ceiling, DarkMetal);
                var profile = keeper.Profile;
                var dc = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
                Shop.ShopFront.Sign(building.transform, dc + Vector3.up * (DoorH + 1.35f), r.n, Mathf.Clamp(r.faceWidth - 3f, 3.2f, 6.5f), profile);
                var shelves = new Dictionary<Shop.ShopFront.Shelf, List<GameHUD.ItemDefinition>>();
                var used = new Dictionary<Shop.ShopFront.Shelf, int>();
                foreach (var (shelf, pos, rot, scale) in r.displays)
                {
                    if (!shelves.TryGetValue(shelf, out var items)) shelves[shelf] = items = Shop.ShopFront.Items(profile, shelf);
                    if (items.Count == 0) continue;
                    used.TryGetValue(shelf, out int u);
                    used[shelf] = u + 1;
                    var item = items[u % items.Count];
                    // Sit it on the shelf: the model's centre goes half its height up.
                    var ext = Shop.ShopFront.Extents(item);
                    // Wall guns hang on hooks (centre given); everything else rests on its surface.
                    float lift = shelf == Shop.ShopFront.Shelf.Weapon ? 0f : Mathf.Abs((rot * Vector3.up).y) > 0.5f ? ext.y : ext.x;
                    Shop.ShopFront.Display(building.transform, item, pos + Vector3.up * lift * scale, rot, scale);
                }
            }

            if (r.kind == RoomKind.Hideout)
            {
                var sp = new GameObject("Player Spawn");
                sp.transform.SetParent(building.transform, false);
                sp.transform.SetPositionAndRotation(r.P(0f, r.D * 0.42f, 0f), Quaternion.LookRotation(-r.fwd, Vector3.up));
                SpawnPoint = sp.AddComponent<CitySpawnPoint>();
                SpawnPoint.label = "Player Spawn (Hideout)";
            }

            foreach (var (pos, color) in r.spinLights)
            {
                var pivotGo = new GameObject("Club Spotlight");
                pivotGo.transform.SetParent(building.transform, false);
                pivotGo.transform.position = pos;
                var lightGo = new GameObject("Spot");
                lightGo.transform.SetParent(pivotGo.transform, false);
                lightGo.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = color;
                l.intensity = 18f;
                l.range = 10f;
                l.spotAngle = 32f;
                l.shadows = LightShadows.None;
                var spin = pivotGo.AddComponent<CitySpinner>();
                spin.spinSpeed = color.r > color.b ? 70f : -55f;
            }
        }

        CitySlidingDoor CreateDoor(Transform parent, Room r)
        {
            if (_doorMesh == null)
            {
                var b = new CityMeshBuilder();
                float pw = DoorW * 0.5f - 0.03f;
                b.AddBox(new Vector3(0f, DoorH * 0.5f, 0f), new Vector3(pw, DoorH - 0.04f, 0.06f), _lib.darkGlass);
                b.AddBox(new Vector3(0f, 1.1f, 0f), new Vector3(pw, 0.08f, 0.08f), DarkMetal);
                b.AddBox(new Vector3(0f, DoorH - 0.06f, 0f), new Vector3(pw, 0.1f, 0.08f), DarkMetal);
                for (int s = -1; s <= 1; s += 2)
                    b.AddBox(new Vector3(s * (pw * 0.5f - 0.03f), DoorH * 0.5f, 0f), new Vector3(0.05f, DoorH - 0.1f, 0.08f), _lib.neon[1 % _lib.neon.Length]);
                _doorMesh = b.ToMesh("SlidingDoorPanel", out _doorMats);
                if (!saveGeneratedObjects) _doorMesh.hideFlags = HideFlags.DontSave;
                _generatedAssets.Add(_doorMesh);
            }

            var door = new GameObject("Sliding Door");
            door.transform.SetParent(parent, false);
            door.transform.SetPositionAndRotation(r.faceCenter + r.right * r.doorX - r.n * (WallT * 0.5f) + Vector3.up * r.y0,
                Quaternion.LookRotation(r.n, Vector3.up));
            Transform MakePanel(string name, float x)
            {
                var p = new GameObject(name);
                p.transform.SetParent(door.transform, false);
                p.transform.localPosition = new Vector3(x, 0f, 0f);
                p.AddComponent<MeshFilter>().sharedMesh = _doorMesh;
                p.AddComponent<MeshRenderer>().sharedMaterials = _doorMats;
                var bc = p.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, DoorH * 0.5f, 0f);
                bc.size = new Vector3(DoorW * 0.5f, DoorH, 0.14f);
                return p.transform;
            }
            // A bigger entrance (HSC lobby): the same door, scaled to fill it.
            if (r.kind == RoomKind.Hsc) door.transform.localScale = new Vector3(r.doorW / DoorW, r.doorH / DoorH, 1f);
            var sd = door.AddComponent<CitySlidingDoor>();
            sd.leftPanel = MakePanel("Left Panel", -DoorW * 0.25f);
            sd.rightPanel = MakePanel("Right Panel", DoorW * 0.25f);
            sd.slideDistance = DoorW * 0.5f - 0.08f;
            return sd;
        }

        bool NearDoorway(Vector3 p, float radius)
        {
            foreach (var d in _doorways)
            {
                float dx = d.x - p.x, dz = d.z - p.z;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }
    }
}
