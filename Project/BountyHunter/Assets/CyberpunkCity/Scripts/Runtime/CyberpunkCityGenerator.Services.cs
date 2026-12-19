using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  Car dealerships and public garages
        //  Dealership: a glass-fronted showroom with cars on turntables and a salesperson; bought cars are
        //  delivered to the loading zone painted on the road outside.
        //  Garage: an automated car park. Drive in through the roll-up door onto the lift and use the terminal:
        //  the lift takes your car down into storage, and brings any of your stored cars back up.
        // =====================================================================================

        [Header("Car Dealerships & Garages")]
        [Range(0, 6), Tooltip("Car dealerships in the city (where players buy their own cars).")]
        public int dealerships = 2;
        [Range(0, 10), Tooltip("Public garages in the city (where players store and take out their cars).")]
        public int publicGarages = 4;

        const float LiftPitDepth = 3.6f;

        readonly Dictionary<Vector2Int, RoomKind> _serviceBlocks = new Dictionary<Vector2Int, RoomKind>();
        readonly int[] _serviceMade = new int[3];   // dealerships, garages, mechanic shops
        /// <summary>Things standing at the curb (banner poles) that a garage driveway must not hit.</summary>
        readonly List<Vector3> _curbObstacles = new List<Vector3>();
        /// <summary>Garage driveways: door (x, z) → curb (x, z). Street furniture keeps off them.</summary>
        readonly List<Vector4> _driveways = new List<Vector4>();
        /// <summary>Car lift shafts: holes in the block slab (this block's) and in the far ground plane.</summary>
        readonly List<Rect> _groundHoles = new List<Rect>();
        Rect? _blockHole;

        // ================================================================== planning

        /// <summary>
        /// Picks blocks for dealerships and garages among the downtown blocks without a shop: spread out over the
        /// city, one garage close to home. Each gets a spare candidate in case its buildings can't take one.
        /// </summary>
        void ChooseServiceBlocks(List<Vector2Int> usable)
        {
            var free = new List<Vector2Int>();
            foreach (var id in usable) if (!_interiorBlocks.Contains(id)) free.Add(id);
            var chosen = new List<Vector2Int>();
            if (_spawnBlock.x >= 0) chosen.Add(_spawnBlock);

            void Pick(int count, RoomKind kind, bool firstNearHome)
            {
                for (int k = 0; k < count && free.Count > 0; k++)
                {
                    int best = -1;
                    float bestScore = float.MinValue;
                    for (int i = 0; i < free.Count; i++)
                    {
                        var id = free[i];
                        float score;
                        if (k == 0 && firstNearHome && _spawnBlock.x >= 0) score = -Vector2Int.Distance(id, _spawnBlock);
                        else
                        {
                            score = float.MaxValue;
                            foreach (var c in chosen) score = Mathf.Min(score, Vector2Int.Distance(id, c));
                            if (chosen.Count == 0) score = 0f;
                        }
                        score += Hash01(id * 13 + new Vector2Int(5, 2)) * 0.3f;   // stable tie-break
                        if (score > bestScore) { bestScore = score; best = i; }
                    }
                    var pick = free[best];
                    free.RemoveAt(best);
                    chosen.Add(pick);
                    _serviceBlocks[pick] = kind;
                    _interiorBlocks.Add(pick);
                }
            }

            if (publicGarages > 0) Pick(publicGarages + 2, RoomKind.Garage, true);
            if (dealerships > 0) Pick(dealerships + 1, RoomKind.Dealership, false);
            if (mechanicShops > 0) Pick(mechanicShops + 1, RoomKind.Mechanic, false);
        }

        bool MonorailFace(int bi, int bj, int dir) => dir switch
        {
            0 => _monorailRoadsZ.Contains(bj),
            2 => _monorailRoadsZ.Contains(bj + 1),
            1 => _monorailRoadsX.Contains(bi + 1),
            _ => _monorailRoadsX.Contains(bi),
        };

        bool CurbBlocked(Vector3 curb, float radius)
        {
            foreach (var p in _curbObstacles)
            {
                float dx = p.x - curb.x, dz = p.z - curb.z;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>A dealership showroom or garage on the ground floor of this building, if it fits.</summary>
        Room PlanService(Tier t, bool[] street, RoomKind kind)
        {
            bool garage = kind == RoomKind.Garage, mech = kind == RoomKind.Mechanic;
            bool driveIn = garage || mech;   // cars drive in off the road
            int k = garage ? 1 : mech ? 2 : 0;
            if (_serviceMade[k] >= (garage ? publicGarages : mech ? mechanicShops : dealerships)) return null;
            float needW = garage ? 9.4f : mech ? 10.5f : 14.6f, needD = garage ? 11.4f : mech ? 11.5f : 10.5f;
            float cornerClear = driveIn ? 14f : 9f;   // driveways / delivery bays stay clear of the intersections
            int bi = _currentBlock.x, bj = _currentBlock.y;
            float hw = roadWidth * 0.5f;
            var block = Rect.MinMaxRect(RoadX(bi) + hw, RoadZ(bj) + hw, RoadX(bi + 1) - hw, RoadZ(bj + 1) - hw);
            var bc = new Vector3(block.center.x, 0f, block.center.y);

            var order = new List<int> { 0, 1, 2, 3 };
            order.Sort((p, q) => (q % 2 == 0 ? t.size.x : t.size.y).CompareTo(p % 2 == 0 ? t.size.x : t.size.y));
            foreach (int d in order)
            {
                if (!street[d] || (driveIn && MonorailFace(bi, bj, d))) continue;
                Face(t, d, out var fc, out var n, out var right, out var fw);
                float depth = d % 2 == 0 ? t.size.y : t.size.x;
                float innerW = fw - 2f * WallT;
                if (innerW < needW || depth - 2f * WallT < needD) continue;
                float W = Mathf.Min(innerW, garage ? 11.5f : mech ? 14f : 20f);
                float D = Mathf.Min(depth - 2f * WallT, garage ? 12.5f : mech ? 13f : 15f);

                // The door sits in the middle of the room, as near the middle of the face as the corners allow.
                float sFc = Vector3.Dot(fc - bc, right);
                float half = (d % 2 == 0 ? block.width : block.height) * 0.5f;
                float min = Mathf.Max(-innerW * 0.5f + W * 0.5f, -(half - cornerClear) - sFc);
                float max = Mathf.Min(innerW * 0.5f - W * 0.5f, (half - cornerClear) - sFc);
                if (min > max) continue;
                float cx = Mathf.Clamp(0f, min, max);
                var door = fc + right * cx;
                float curbDist = d switch
                {
                    0 => door.z - block.yMin,
                    1 => block.xMax - door.x,
                    2 => block.yMax - door.z,
                    _ => door.x - block.xMin,
                };
                var curb = door + n * curbDist;
                curb.y = 0f;
                if (driveIn && CurbBlocked(curb, 4.2f)) continue;

                var r = new Room { kind = kind, dir = d, faceCenter = fc, n = n, right = right, faceWidth = fw, fwd = -n, depth = depth };
                r.y0 = t.y0;
                r.yC = t.y0 + RoomHeight;
                r.x0 = cx - W * 0.5f;
                r.x1 = cx + W * 0.5f;
                r.z1 = WallT + D;
                r.doorX = cx;
                r.curb = curb;
                if (garage)
                {
                    r.doorW = 4.4f;
                    r.doorH = 3.3f;
                    r.liftSize = new Vector2(3.2f, 6.0f);
                    r.lift = new Vector2(0f, 1.1f + r.liftSize.y * 0.5f);
                    r.terminal = new Vector2(-W * 0.5f + 0.55f, 2.4f);
                }
                else if (mech)
                {
                    // An open bay you drive into; the mechanic behind a counter to one side of it.
                    r.doorW = 4.6f;
                    r.doorH = 3.6f;
                    r.lift = new Vector2(0f, Mathf.Min(4.1f, D - 4.2f));   // the bay's centre (room-local)
                    r.keeper = new Vector2(W * 0.5f - 1.3f, Mathf.Max(r.lift.y + 2.6f, D - 2.4f));
                    r.keeperFacing = (r.n * 0.55f - r.right).normalized;
                }
                else
                {
                    // Bought cars wait in the loading zone on the road outside, facing the way the traffic goes.
                    r.deliveryPos = curb + n * 1.4f;
                    r.deliveryRot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, n), Vector3.up);
                    r.keeper = new Vector2(0f, D - 1.05f);
                    r.keeperFacing = n;
                    // Two turntables either side of an aisle from the door to the sales desk.
                    float tz = Mathf.Min(D * 0.43f, D - 5.4f);
                    float tx = Mathf.Clamp(W * 0.27f, 4.1f, W * 0.5f - 3.2f);
                    r.showCars.Add(new Vector2(-tx, tz));
                    r.showCars.Add(new Vector2(tx, tz));
                }
                r.shopNumber = _serviceMade[k]++;
                _shopSignDir = d;   // its own sign goes over the door
                _blockHasInterior = true;
                return r;
            }
            return null;
        }

        // ================================================================== shell pieces

        /// <summary>The garage floor (concrete) with a hole where the car lift goes down.</summary>
        void GarageFloor(CityMeshBuilder b, Room r, float xMin, float zMin, float xMax, float zMax)
        {
            var floor = Props != null && Props.concreteSmooth != null ? Props.concreteSmooth : ConcreteMat;
            var pit = LiftRect(r);
            _blockHole = pit;
            _groundHoles.Add(pit);
            float y = r.y0 + 0.01f;
            void Q(float x0, float z0, float x1, float z1)
            {
                if (x1 - x0 > 0.01f && z1 - z0 > 0.01f) FloorQuad(b, floor, x0, z0, x1, z1, y, 3f);
            }
            Q(xMin, zMin, pit.xMin, zMax);                   // left of the hole
            Q(pit.xMax, zMin, xMax, zMax);                   // right
            Q(pit.xMin, zMin, pit.xMax, pit.yMin);           // in front
            Q(pit.xMin, pit.yMax, pit.xMax, zMax);           // behind
        }

        /// <summary>The lift's footprint in world X / Z.</summary>
        static Rect LiftRect(Room r)
        {
            var a = r.P(r.lift.x - r.liftSize.x * 0.5f, r.lift.y - r.liftSize.y * 0.5f, 0f);
            var c = r.P(r.lift.x + r.liftSize.x * 0.5f, r.lift.y + r.liftSize.y * 0.5f, 0f);
            return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.z, c.z), Mathf.Max(a.x, c.x), Mathf.Max(a.z, c.z));
        }

        /// <summary>A display window in a showroom wall: clear glass, a frame that closes the wall cavity, mullions.</summary>
        void ShowroomWindow(CityMeshBuilder b, Room r, Vector3 fc, Vector3 n, Vector3 right, Vector4 win)
        {
            CityRuntimeMaterials.Ensure();
            float rot = YRot(n);
            float w = win.y - win.x, h = win.w - win.z, sm = (win.x + win.y) * 0.5f, ym = (win.z + win.w) * 0.5f;
            var c = fc + right * sm + Vector3.up * ym;
            AddPanel(b, CityRuntimeMaterials.GlassClear, c - n * 0.12f, n, w, h, Vector2.zero, Vector2.one);
            AddPanel(b, CityRuntimeMaterials.GlassClear, c - n * 0.13f, -n, w, h, Vector2.zero, Vector2.one);
            // Frame: head, sill and jambs as deep as the wall.
            b.AddBox(c - n * (WallT * 0.5f) + Vector3.up * (h * 0.5f + 0.05f), new Vector3(w + 0.2f, 0.1f, WallT + 0.1f), DarkMetal, rot);
            b.AddBox(c - n * (WallT * 0.5f) - Vector3.up * (h * 0.5f + 0.05f), new Vector3(w + 0.2f, 0.1f, WallT + 0.14f), DarkMetal, rot);
            for (int s = -1; s <= 1; s += 2)
                b.AddBox(c - n * (WallT * 0.5f) + right * (s * (w * 0.5f + 0.05f)), new Vector3(0.1f, h, WallT + 0.1f), DarkMetal, rot);
            int bays = Mathf.Max(1, Mathf.RoundToInt(w / 2.4f));
            for (int i = 1; i < bays; i++)
                b.AddBox(c - n * 0.12f + right * (-w * 0.5f + w * i / bays), new Vector3(0.07f, h, 0.09f), DarkMetal, rot);
            // Walk-into-able? No: the glass is solid.
            r.colliders.Add(new Bounds(c - n * (WallT * 0.5f), AxisSize(right, n, w, h, WallT)));
        }

        // ================================================================== furnishing

        void FurnishDealership(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var accent = _lib.neon[2 % _lib.neon.Length];
            var steel = Props != null && Props.brushedSteel != null ? Props.brushedSteel : DarkMetal;
            var chrome = Props != null && Props.chrome != null ? Props.chrome : steel;
            // Turntable bases (the discs on top turn, with the cars).
            foreach (var c in r.showCars)
            {
                b.AddPrism(r.P(c.x, c.y, 0f), 2.95f, 0.1f, 40, steel, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
                b.AddPrism(r.P(c.x, c.y, 0.1f), 3.0f, 0.025f, 40, accent, null, Vector2.one, Vector2.zero);
                RCollider(r, c.x, c.y, 0f, 4.1f, 0.125f, 4.1f);
                RLight(r, c.x, c.y, H - 0.6f, new Color(0.95f, 0.97f, 1f), 3.2f, 7f);
            }
            // Sales desk at the back with a screen.
            float dz = r.keeper.y - 0.9f;
            RBox(b, r, 0f, dz, 0f, 2.6f, 0.76f, 0.75f, steel);
            RBox(b, r, 0f, dz - 0.38f, 0.1f, 2.62f, 0.05f, 0.02f, accent, false);
            RBox(b, r, 0f, dz, 0.76f, 2.75f, 0.05f, 0.85f, chrome, false);
            RBox(b, r, 0.75f, dz + 0.15f, 0.81f, 0.6f, 0.38f, 0.04f, DarkMetal, false);
            var ad = AdCell(_irng);
            AddPanel(b, IPick(_lib.billboards), r.P(0.75f, dz + 0.12f, 1.0f), -r.fwd, 0.55f, 0.32f, ad.min, ad.max);
            // Customer chairs.
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * 0.7f, dz - 1.0f, 0f, 0.5f, 0.46f, 0.5f, Fabric(3), false);
                RBox(b, r, s * 0.7f, dz - 1.22f, 0.46f, 0.5f, 0.5f, 0.07f, Fabric(3), false);
                RCollider(r, s * 0.7f, dz - 1.05f, 0f, 0.55f, 0.95f, 0.55f);
            }
            // Big screen on the back wall, neon strip.
            float sw = Mathf.Min(W - 3f, 7f);
            RBox(b, r, 0f, D - 0.06f, 1.7f, sw + 0.3f, 2.3f, 0.06f, DarkMetal, false);
            Poster(b, r, 0f, D - 0.1f, 2.85f, -r.fwd, sw, 2.0f);
            RBox(b, r, 0f, D - 0.1f, 4.1f, sw + 0.3f, 0.05f, 0.05f, accent, false);
            // Side walls: wall panels and posters.
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * (W * 0.5f - 0.04f), D * 0.6f, 0.9f, 0.04f, 2.6f, Mathf.Min(D * 0.6f, 6f), steel, false);
                Poster(b, r, s * (W * 0.5f - 0.07f), D * 0.6f, 2.2f, s < 0 ? r.right : -r.right, Mathf.Min(D * 0.5f, 4.8f), 1.8f);
            }
            // Ceiling light strips.
            var lamp = _lib.lampCool;
            for (float z = 1.5f; z < D - 0.8f; z += 2.6f)
                RBox(b, r, 0f, z, H - 0.06f, W - 1.4f, 0.05f, 0.22f, lamp, false);
            CeilingNeon(b, r, accent);
            RLight(r, 0f, D * 0.5f, H - 0.7f, new Color(0.92f, 0.96f, 1f), 5f, Mathf.Max(W, D) * 0.8f);
            RLight(r, 0f, dz, 2.6f, new Color(1f, 0.92f, 0.82f), 2.2f, 4f);

            // Loading zone on the road outside: a yellow box with hatching, where bought cars are delivered.
            var along = r.deliveryRot * Vector3.forward;
            var across = r.n;
            var z0 = r.deliveryPos;
            void Line(Vector3 from, Vector3 to, float width)
            {
                var dir = (to - from).normalized;
                var side = Vector3.Cross(Vector3.up, dir) * (width * 0.5f);
                var p0 = from - side; var p1 = from + side; var p2 = to + side; var p3 = to - side;
                p0.y = p1.y = p2.y = p3.y = 0.014f;
                if (Vector3.Cross(p3 - p0, p1 - p0).y > 0f) b.AddQuad(PaintYellowMat, p0, p1, p2, p3); else b.AddQuad(PaintYellowMat, p0, p3, p2, p1);
            }
            float hl = 3.4f, hwid = 1.25f;
            var c0 = z0 - along * hl - across * hwid; var c1 = z0 + along * hl - across * hwid;
            var c2 = z0 + along * hl + across * hwid; var c3 = z0 - along * hl + across * hwid;
            Line(c0, c1, 0.15f); Line(c1, c2, 0.15f); Line(c2, c3, 0.15f); Line(c3, c0, 0.15f);
            for (float s = -hl + 0.8f; s < hl - 0.6f; s += 1.1f)
                Line(z0 + along * s - across * (hwid - 0.1f), z0 + along * (s + 0.9f) + across * (hwid - 0.1f), 0.12f);
        }

        void FurnishGarage(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var steel = Props != null && Props.blackMetal != null ? Props.blackMetal : DarkMetal;
            var panels = Props != null && Props.metalPanels != null ? Props.metalPanels : DarkMetal;
            var concrete = Props != null && Props.concreteDark != null ? Props.concreteDark : ConcreteMat;
            var stripes = PaintYellowMat;
            var lamp = _lib.lampCool;
            var blue = _lib.neon[0];

            // The lift pit under the platform (the floor has a hole there): dark walls, a dim light at the bottom.
            var pit = LiftRect(r);
            // The slab's own cut edge covers the top 20 cm (the walls start below it: no z-fighting).
            float yTop = r.y0 - Curb, yBot = r.y0 - LiftPitDepth;
            var lo = new[] { new Vector3(pit.xMin, yBot, pit.yMin), new Vector3(pit.xMax, yBot, pit.yMin), new Vector3(pit.xMax, yBot, pit.yMax), new Vector3(pit.xMin, yBot, pit.yMax) };
            var hi = new[] { new Vector3(pit.xMin, yTop, pit.yMin), new Vector3(pit.xMax, yTop, pit.yMin), new Vector3(pit.xMax, yTop, pit.yMax), new Vector3(pit.xMin, yTop, pit.yMax) };
            for (int s = 0; s < 4; s++)
            {
                int n = (s + 1) % 4;
                b.AddQuad(concrete, lo[n], lo[s], hi[s], hi[n]);   // facing into the pit
            }
            b.AddQuad(concrete, lo[0], lo[1], lo[2], lo[3]);
            // Yellow / black edge round the pit opening (on the floor).
            var pc = r.P(r.lift.x, r.lift.y, 0f);
            float lw = r.liftSize.x, ll = r.liftSize.y;
            RBox(b, r, r.lift.x, r.lift.y - ll * 0.5f - 0.12f, 0f, lw + 0.48f, 0.012f, 0.24f, stripes, false);
            RBox(b, r, r.lift.x, r.lift.y + ll * 0.5f + 0.12f, 0f, lw + 0.48f, 0.012f, 0.24f, stripes, false);
            for (int s = -1; s <= 1; s += 2)
                RBox(b, r, r.lift.x + s * (lw * 0.5f + 0.12f), r.lift.y, 0f, 0.24f, 0.012f, ll, stripes, false);
            AddPointLight(pc + Vector3.down * (LiftPitDepth - 0.4f), new Color(1f, 0.75f, 0.4f), 1.6f, 4.5f, "Garage Pit Light", 10.5f);

            // Guide lines from the door to the lift, bay arrows.
            for (int s = -1; s <= 1; s += 2)
                RBox(b, r, s * (lw * 0.5f + 0.35f), 0.55f, 0f, 0.1f, 0.012f, 0.9f, stripes, false);

            // Walls: metal panels to head height with a hazard band, pillars in the back corners.
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * (W * 0.5f - 0.03f), D * 0.5f, 0f, 0.04f, 2.2f, D - 0.2f, panels, false);
                RBox(b, r, s * (W * 0.5f - 0.06f), D * 0.5f, 0.7f, 0.03f, 0.3f, D - 0.2f, stripes, false);
                RBox(b, r, s * (W * 0.5f - 0.35f), D - 0.35f, 0f, 0.6f, H, 0.6f, concrete);
                RBox(b, r, s * (W * 0.5f - 0.35f), D - 0.35f, 0f, 0.62f, 1.0f, 0.62f, stripes, false);
            }
            RBox(b, r, 0f, D - 0.03f, 0f, W - 1.4f, 2.2f, 0.04f, panels, false);

            // "LIFT" sign over the platform on the back wall, blue strip, poster.
            RBox(b, r, 0f, D - 0.08f, 2.6f, 3.6f, 0.9f, 0.06f, DarkMetal, false);
            var uv = GlyphRow(4, _irng);
            AddPanel(b, _lib.signs[2 % _lib.signs.Length], r.P(0f, D - 0.12f, 3.05f), -r.fwd, 3.3f, 0.7f, uv.min, uv.max);
            RBox(b, r, 0f, D - 0.1f, 3.6f, W - 1.4f, 0.05f, 0.05f, blue, false);
            Poster(b, r, W * 0.5f - 0.06f, 2.6f, 2.5f, -r.right, 1.4f, 1.0f);

            // Terminal kiosk (the interactive part is added in FinishService).
            var tp = r.terminal;
            RBox(b, r, tp.x, tp.y, 0f, 0.5f, 1.05f, 0.45f, steel);
            RBox(b, r, tp.x + 0.05f, tp.y, 1.05f, 0.5f, 0.42f, 0.5f, DarkMetal, false);
            var tad = AdCell(_irng);
            AddPanel(b, IPick(_lib.billboards), r.P(tp.x + 0.31f, tp.y, 1.27f), r.right, 0.42f, 0.32f, tad.min, tad.max);
            RBox(b, r, tp.x + 0.3f, tp.y, 1.52f, 0.04f, 0.04f, 0.5f, blue, false);

            // Fluorescent tubes.
            for (float z = 1.4f; z < D - 0.6f; z += 2.8f)
                for (int s = -1; s <= 1; s += 2)
                {
                    RBox(b, r, s * W * 0.22f, z, H - 0.12f, 0.16f, 0.06f, 1.6f, lamp, false);
                    RBox(b, r, s * W * 0.22f, z, H - 0.06f, 0.06f, 0.06f, 0.06f, steel, false);
                }
            RLight(r, 0f, D * 0.35f, H - 0.7f, new Color(0.85f, 0.95f, 1f), 4f, Mathf.Max(W, D) * 0.8f);
            RLight(r, 0f, D * 0.8f, H - 0.7f, new Color(0.85f, 0.95f, 1f), 3f, Mathf.Max(W, D) * 0.6f);
            RLight(r, tp.x + 0.6f, tp.y, 1.8f, new Color(0.3f, 0.6f, 1f), 1.2f, 3f);

            // Driveway apron: a ramp from the road up over the curb to the door.
            var door = r.faceCenter + r.right * r.doorX;
            var apronEnd = r.curb + r.n * 1.3f;
            float aw = r.doorW * 0.5f + 0.5f;
            var q0 = apronEnd - r.right * aw; q0.y = 0.006f;
            var q1 = apronEnd + r.right * aw; q1.y = 0.006f;
            var q2 = r.curb + r.right * aw; q2.y = Curb + 0.006f;
            var q3 = r.curb - r.right * aw; q3.y = Curb + 0.006f;
            if (Vector3.Cross(q3 - q0, q1 - q0).y > 0f) b.AddQuad(concrete, q0, q1, q2, q3); else b.AddQuad(concrete, q0, q3, q2, q1);
            // Painted bay on the sidewalk in front of the door.
            var sideA = door - r.right * (r.doorW * 0.5f); sideA.y = Curb + 0.012f;
            for (int s = -1; s <= 1; s += 2)
            {
                var from = door + r.right * (s * r.doorW * 0.5f); from.y = Curb + 0.012f;
                var to = r.curb + r.right * (s * r.doorW * 0.5f); to.y = Curb + 0.012f;
                b.AddBox((from + to) * 0.5f, AxisSize(r.n, r.right, Vector3.Distance(from, to), 0.01f, 0.12f), stripes, 0f);
            }
            // Roll-up door housing above the opening, outside.
            var housing = door + r.n * 0.25f + Vector3.up * (r.y0 + r.doorH + 0.45f);
            b.AddBox(housing, AxisSize(r.right, r.n, r.doorW + 0.6f, 0.5f, 0.5f), steel, 0f);
        }

        // ================================================================== world objects

        /// <summary>Hands the showroom / garage over to the Vehicles module (salesperson, lift, door, terminal).</summary>
        void FinishService(GameObject building, Room r)
        {
            var parent = building.transform;
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            if (r.kind == RoomKind.Dealership)
            {
                var spots = new List<Vector3>();
                foreach (var c in r.showCars) spots.Add(r.P(c.x, c.y, 0.125f));
                Vehicles.CarDealership.Create(parent, r.shopNumber, seed, r.P(r.keeper.x, r.keeper.y, 0f), r.keeperFacing,
                    door, r.n, Mathf.Clamp(r.faceWidth - 3f, 4f, 8f), r.deliveryPos, r.deliveryRot, spots, YRot(r.right));
                return;
            }

            // Garage: keep street furniture off the wide entrance and the driveway.
            _doorways.Add(door + r.right * 1.7f);
            _doorways.Add(door - r.right * 1.7f);
            _driveways.Add(new Vector4(door.x, door.z, r.curb.x, r.curb.z));

            // The ramp you drive up (a tilted box so wheels roll over the curb).
            if (addColliders)
            {
                var low = r.curb + r.n * 1.3f;
                var high = r.curb + Vector3.up * Curb;
                var slope = (high - low).normalized;
                var ramp = new GameObject("Driveway Ramp");
                ramp.transform.SetParent(parent, true);
                var rot = Quaternion.LookRotation(slope, Vector3.up);
                ramp.transform.SetPositionAndRotation((low + high) * 0.5f - (rot * Vector3.up) * 0.15f, rot);
                var bc = ramp.AddComponent<BoxCollider>();
                bc.size = new Vector3(r.doorW + 1f, 0.3f, Vector3.Distance(low, high) + 0.02f);
            }

            var liftCenter = r.P(r.lift.x, r.lift.y, 0f);
            var lift = BuildLift(parent, r, liftCenter);
            var rollDoor = BuildRollDoor(parent, r, door);
            var terminalPos = r.P(r.terminal.x, r.terminal.y, 0f);
            Vehicles.PublicGarage.Create(parent, r.shopNumber, seed, lift.transform, LiftPitDepth, r.liftSize,
                rollDoor.transform, r.doorH, terminalPos, Quaternion.LookRotation(r.right, Vector3.up),
                door, r.n, Mathf.Clamp(r.faceWidth - 3f, 4.5f, 7.5f));
        }

        /// <summary>The moving lift platform (top at floor level, facing out of the door).</summary>
        GameObject BuildLift(Transform parent, Room r, Vector3 center)
        {
            var b = new CityMeshBuilder();
            var plate = Props != null && Props.diamondPlate != null ? Props.diamondPlate : DarkMetal;
            float w = r.liftSize.x - 0.04f, l = r.liftSize.y - 0.04f;
            b.AddBox(new Vector3(0f, -0.09f, 0f), new Vector3(w, 0.18f, l), 0f, DarkMetal, plate, DarkMetal, new Vector2(1.5f, 1.5f), Vector2.zero);
            // Yellow edges, wheel guides and a chevron strip pointing out of the door.
            b.AddBox(new Vector3(0f, 0.006f, l * 0.5f - 0.1f), new Vector3(w, 0.012f, 0.2f), PaintYellowMat);
            b.AddBox(new Vector3(0f, 0.006f, -l * 0.5f + 0.1f), new Vector3(w, 0.012f, 0.2f), PaintYellowMat);
            for (int s = -1; s <= 1; s += 2)
            {
                b.AddBox(new Vector3(s * (w * 0.5f - 0.1f), 0.006f, 0f), new Vector3(0.2f, 0.012f, l), PaintYellowMat);
                b.AddBox(new Vector3(s * 0.78f, 0.03f, 0f), new Vector3(0.06f, 0.06f, l - 0.8f), DarkMetal);
                // Cables / rails the lift runs on (they go down into the pit).
                b.AddBox(new Vector3(s * (w * 0.5f + 0.02f), -LiftPitDepth * 0.5f, 0f), new Vector3(0.04f, LiftPitDepth, 0.12f), DarkMetal);
            }
            for (int i = 0; i < 3; i++)
                b.AddBox(new Vector3(0f, 0.008f, -l * 0.5f + 0.5f + i * 0.45f), new Vector3(0.9f, 0.012f, 0.12f), _lib.neon[0]);
            var go = b.Build("Car Lift", parent, Vector3.zero);
            if (go == null) go = new GameObject("Car Lift");
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null) { if (!saveGeneratedObjects) mf.sharedMesh.hideFlags = HideFlags.DontSave; _generatedAssets.Add(mf.sharedMesh); }
            // The out-of-door direction is -fwd: the lift's +Z points at the door, so a car parked on it faces out.
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(r.n, Vector3.up));
            if (addColliders)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, -0.09f, 0f);
                bc.size = new Vector3(w, 0.18f, l);
            }
            return go;
        }

        /// <summary>The roll-up door panel (slides up into the wall above the opening).</summary>
        GameObject BuildRollDoor(Transform parent, Room r, Vector3 door)
        {
            var b = new CityMeshBuilder();
            var slats = Props != null && Props.corrugated != null ? Props.corrugated : DarkMetal;
            float w = r.doorW + 0.12f, h = r.doorH;
            b.AddBox(new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 0.06f), 0f, slats, DarkMetal, DarkMetal, new Vector2(1.2f, 1.2f), Vector2.zero);
            for (float y = 0.25f; y < h; y += 0.32f)
                b.AddBox(new Vector3(0f, y, 0f), new Vector3(w, 0.035f, 0.09f), DarkMetal);
            b.AddBox(new Vector3(0f, 0.06f, 0f), new Vector3(w, 0.12f, 0.1f), PaintYellowMat);
            var go = b.Build("Roll-up Door", parent, Vector3.zero);
            if (go == null) go = new GameObject("Roll-up Door");
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null) { if (!saveGeneratedObjects) mf.sharedMesh.hideFlags = HideFlags.DontSave; _generatedAssets.Add(mf.sharedMesh); }
            go.transform.SetPositionAndRotation(door - r.n * (WallT * 0.5f), Quaternion.LookRotation(r.n, Vector3.up));
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, h * 0.5f, 0f);
            bc.size = new Vector3(w, h, 0.14f);
            return go;
        }

        // ================================================================== holes for the lift shafts

        /// <summary>
        /// <paramref name="outer"/> minus the <paramref name="holes"/> (inside it, not overlapping), as rectangles:
        /// bands between the holes' top / bottom edges, each split around the holes crossing it.
        /// </summary>
        static List<Rect> Pieces(Rect outer, List<Rect> holes)
        {
            var result = new List<Rect>();
            if (holes == null || holes.Count == 0) { result.Add(outer); return result; }
            var ys = new List<float> { outer.yMin, outer.yMax };
            foreach (var h in holes) { ys.Add(Mathf.Clamp(h.yMin, outer.yMin, outer.yMax)); ys.Add(Mathf.Clamp(h.yMax, outer.yMin, outer.yMax)); }
            ys.Sort();
            for (int i = 0; i + 1 < ys.Count; i++)
            {
                float y0 = ys[i], y1 = ys[i + 1];
                if (y1 - y0 < 0.001f) continue;
                float ym = (y0 + y1) * 0.5f;
                var cuts = new List<Vector2>();
                foreach (var h in holes) if (ym > h.yMin && ym < h.yMax) cuts.Add(new Vector2(h.xMin, h.xMax));
                cuts.Sort((a, b) => a.x.CompareTo(b.x));
                float x = outer.xMin;
                foreach (var c in cuts)
                {
                    if (c.x - x > 0.001f) result.Add(Rect.MinMaxRect(x, y0, c.x, y1));
                    x = Mathf.Max(x, c.y);
                }
                if (outer.xMax - x > 0.001f) result.Add(Rect.MinMaxRect(x, y0, outer.xMax, y1));
            }
            return result;
        }

        /// <summary>The far ground plane under the whole city (built last so the lift shafts can go through it).</summary>
        void BuildFarGround()
        {
            var b = new CityMeshBuilder();
            float hw = roadWidth * 0.5f, far = 2500f;
            var outer = Rect.MinMaxRect(RoadX(0) - hw - far, RoadZ(0) - hw - far, RoadX(_nx) + hw + far, RoadZ(_nz) + hw + far);
            var g = RoadMat != null ? RoadMat : _lib.asphalt;
            float tile = RoadMat != null ? 4f : 14f;
            foreach (var p in Pieces(outer, _groundHoles)) FloorQuad(b, g, p.xMin, p.yMin, p.xMax, p.yMax, -0.25f, tile);
            Commit(b, "Ground", _streets, Vector3.zero, false);
        }

        // ================================================================== street furniture vs driveways

        /// <summary>Is <paramref name="p"/> within <paramref name="radius"/> of a garage driveway (door → curb)?</summary>
        bool NearDriveway(Vector3 p, float radius)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var d in _driveways)
            {
                var a = new Vector2(d.x, d.y);
                var c = new Vector2(d.z, d.w);
                var ac = c - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ac) / Mathf.Max(1e-4f, ac.sqrMagnitude));
                if ((a + ac * t - q).sqrMagnitude < radius * radius) return true;
            }
            return false;
        }
    }
}
