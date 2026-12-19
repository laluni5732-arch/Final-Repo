using System.Collections.Generic;
using Districts;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  The Subs: suburban streets
        //  Two rows of parcels back to back. Every house faces its street across a front lawn, with a driveway to
        //  its garage and a path to the porch; a picket fence runs along the front, privacy fences down the sides
        //  and across the back, and corner lots are fenced along the side street. Every fence collides.
        //  A house for sale (a facility) takes one parcel and gets the same fences.
        // =====================================================================================

        const float FenceLow = 1.0f, FenceHigh = 1.85f;

        bool _houseStyle;        // the building being built is a house for sale in the Subs (hip roof, no shop front)
        Rect _lastFootprint;     // the footprint of the last building BuildBuilding made

        Vector3 _fenceHole;      // fences, pools and sheds skip this circle (crash site / crop circles)
        float _fenceHoleR;

        class SubsKit
        {
            public Material grass, path, drive, trim, dark, lit, unlit, trunk, picket, cedar, cedarDark, water, coping, shedWall, shingle, brick;
            public Material[] leaves, shutters, doors;
        }

        SubsKit MakeSubsKit()
        {
            var k = new SubsKit
            {
                grass = DistrictMaterials.Lit(SubsGrass, 0f, 0.15f),
                path = Props != null && Props.concreteSmooth != null ? Props.concreteSmooth : ConcreteMat,
                drive = ConcreteMat,
                trim = DistrictMaterials.Lit(new Color(0.93f, 0.93f, 0.91f), 0f, 0.35f),
                dark = DistrictMaterials.Lit(new Color(0.08f, 0.07f, 0.07f), 0.2f, 0.4f),
                lit = DistrictMaterials.Glow(new Color(1f, 0.78f, 0.45f), 1.6f),
                unlit = DistrictMaterials.Lit(new Color(0.04f, 0.05f, 0.07f), 0.3f, 0.92f),
                trunk = DistrictMaterials.Lit(new Color(0.22f, 0.15f, 0.1f)),
                picket = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0f, 0.3f),
                cedar = ResidentialMaterials.Get(ResidentialMaterials.Kind.FenceBoards, new Color(0.66f, 0.47f, 0.33f), 0.12f),
                cedarDark = DistrictMaterials.Lit(new Color(0.3f, 0.21f, 0.15f), 0f, 0.2f),
                water = DistrictMaterials.Glow(new Color(0.1f, 0.55f, 0.85f), 0.9f),
                coping = DistrictMaterials.Lit(new Color(0.8f, 0.78f, 0.72f), 0f, 0.3f),
                shedWall = ResidentialMaterials.Get(ResidentialMaterials.Kind.Siding, new Color(0.55f, 0.42f, 0.3f), 0.15f),
                shingle = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, new Color(0.3f, 0.3f, 0.32f), 0.1f),
                brick = ResidentialMaterials.Get(ResidentialMaterials.Kind.Brick, new Color(0.62f, 0.36f, 0.28f), 0.15f),
                leaves = new[] { DistrictMaterials.Lit(new Color(0.12f, 0.28f, 0.1f)), DistrictMaterials.Lit(new Color(0.18f, 0.32f, 0.12f)), DistrictMaterials.Lit(new Color(0.25f, 0.3f, 0.1f)) },
                shutters = new[] { DistrictMaterials.Lit(new Color(0.1f, 0.16f, 0.12f), 0f, 0.35f), DistrictMaterials.Lit(new Color(0.08f, 0.1f, 0.18f), 0f, 0.35f), DistrictMaterials.Lit(new Color(0.06f, 0.06f, 0.06f), 0f, 0.35f) },
                doors = new[] { DistrictMaterials.Lit(new Color(0.45f, 0.08f, 0.06f), 0f, 0.5f), DistrictMaterials.Lit(new Color(0.08f, 0.12f, 0.25f), 0f, 0.5f), DistrictMaterials.Lit(new Color(0.12f, 0.08f, 0.05f), 0f, 0.45f), DistrictMaterials.Lit(new Color(0.15f, 0.3f, 0.2f), 0f, 0.5f) },
            };
            return k;
        }

        static readonly Color[] SidingColors =
        {
            new Color(0.86f, 0.82f, 0.7f), new Color(0.62f, 0.72f, 0.78f), new Color(0.78f, 0.66f, 0.58f), new Color(0.72f, 0.77f, 0.62f),
            new Color(0.9f, 0.9f, 0.88f), new Color(0.58f, 0.55f, 0.62f), new Color(0.8f, 0.72f, 0.52f), new Color(0.5f, 0.56f, 0.6f),
        };
        static readonly Color[] ShingleColors =
        {
            new Color(0.2f, 0.2f, 0.22f), new Color(0.3f, 0.2f, 0.16f), new Color(0.28f, 0.27f, 0.25f), new Color(0.16f, 0.22f, 0.2f), new Color(0.36f, 0.33f, 0.3f),
        };

        /// <summary>
        /// A suburban block. <paramref name="reservedLot"/> / <paramref name="reservedHouse"/>: a house for sale already
        /// built on the <paramref name="reservedSide"/> street (its parcel and its footprint); the parcels go around it.
        /// </summary>
        void BuildSuburbBlock(CityMeshBuilder props, Rect lot, Vector2Int id, bool isCore, Rect? reservedLot = null, int reservedSide = -1, Rect reservedHouse = default)
        {
            var saved = _drng;
            // Its own random numbers: the block looks the same whatever was built before it.
            _drng = new System.Random(seed * 7919 + id.x * 104729 + id.y * 1299709 + 17);
            try { SuburbBlock(lot, id, isCore, reservedLot, reservedSide, reservedHouse); }
            finally { _drng = saved; _fenceHoleR = 0f; }
        }

        void SuburbBlock(Rect lot, Vector2Int id, bool isCore, Rect? reservedLot, int reservedSide, Rect reservedHouse)
        {
            var b = new CityMeshBuilder();
            var kit = MakeSubsKit();
            var c = new Vector3(lot.center.x, 0f, lot.center.y);

            // Lawn everywhere but under the house for sale (it has its own floor).
            var lawn = reservedLot.HasValue ? Pieces(lot, new List<Rect> { reservedHouse }) : new List<Rect> { lot };
            foreach (var piece in lawn) FloorQuad(b, kit.grass, piece.xMin, piece.yMin, piece.xMax, piece.yMax, Curb + 0.012f, 6f);

            int axis = reservedSide >= 0 ? reservedSide % 2 : (Hash01(id * 29 + new Vector2Int(3, 7)) < 0.5f ? 0 : 1);
            float len = axis == 0 ? lot.width : lot.height;               // along the streets the houses face
            float depth = (axis == 0 ? lot.height : lot.width) * 0.5f;    // front line to the shared back fence

            // The Subs' alien bosses: a saucer crashed into one block's back yards, crop circles in another.
            float hh = Hash01(id * 17 + new Vector2Int(2, 5));
            bool crash = isCore && hh < 0.12f && !reservedLot.HasValue;
            bool crop = !crash && hh > 0.9f && !reservedLot.HasValue;
            float cropR = Mathf.Max(3f, depth - 18f);
            _fenceHole = c;
            _fenceHoleR = crash ? 11.5f : crop ? cropR + 0.8f : 0f;

            foreach (int d in axis == 0 ? new[] { 0, 2 } : new[] { 1, 3 })
            {
                var n = Normals[d];
                var right = Vector3.Cross(n, Vector3.up);
                var edge = c + n * depth;                                      // front property line (back of the sidewalk)
                Vector3 P(float s, float dep) => edge + right * s - n * dep;   // s along the street, dep back from the front line
                float setback = DR(6f, 7.5f);                                  // one setback per street, like a real subdivision
                float returnDepth = setback + 2.2f;

                // Parcels.
                var cuts = new List<(float a0, float a1, bool reserved)>();
                bool hasRes = reservedLot.HasValue && d == reservedSide;
                float r0 = 0f, r1 = 0f;
                if (hasRes)
                {
                    var rl = reservedLot.Value;
                    r0 = Mathf.Min(Vector3.Dot(new Vector3(rl.xMin, 0f, rl.yMin) - c, right), Vector3.Dot(new Vector3(rl.xMax, 0f, rl.yMax) - c, right));
                    r1 = Mathf.Max(Vector3.Dot(new Vector3(rl.xMin, 0f, rl.yMin) - c, right), Vector3.Dot(new Vector3(rl.xMax, 0f, rl.yMax) - c, right));
                    if (r0 + len * 0.5f < 10f) r0 = -len * 0.5f;
                    if (len * 0.5f - r1 < 10f) r1 = len * 0.5f;
                    Runs(cuts, -len * 0.5f, r0);
                    cuts.Add((r0, r1, true));
                    Runs(cuts, r1, len * 0.5f);
                }
                else Runs(cuts, -len * 0.5f, len * 0.5f);

                // Boundaries between parcels and along the side streets: privacy fence behind the return line;
                // on the side streets the front yard gets a picket fence too.
                for (int k = 0; k <= cuts.Count; k++)
                {
                    float s = k < cuts.Count ? cuts[k].a0 : cuts[k - 1].a1;
                    bool outer = k == 0 || k == cuts.Count;
                    float inset = outer ? (s < 0f ? 0.25f : -0.25f) : 0f;
                    if (outer) Fence(b, kit, P(s + inset, 0.35f), P(s + inset, returnDepth), false);
                    Fence(b, kit, P(s + inset, returnDepth), P(s + inset, depth - 0.1f), true);
                }

                foreach (var (a0, a1, isRes) in cuts)
                {
                    if (isRes)
                    {
                        ReservedParcel(b, kit, a0, a1, P, n, right, reservedHouse, c, returnDepth, depth);
                        continue;
                    }
                    Parcel(b, kit, a0, a1, P, n, right, setback, returnDepth, depth);
                }
            }

            // The shared back fence down the middle of the block.
            {
                var n = Normals[axis == 0 ? 0 : 1];
                var right = Vector3.Cross(n, Vector3.up);
                Fence(b, kit, c - right * (len * 0.5f - 0.25f), c + right * (len * 0.5f - 0.25f), true);
            }

            if (crash) CrashSite(b, c);
            else if (crop) CropCircles(b, c, cropR);

            var pivot = new Vector3(lot.center.x, 0f, lot.center.y);
            Commit(b, $"Suburb_{id.x}_{id.y}", _buildings, pivot);   // collision is in the block's collision mesh (_solid)
        }

        /// <summary>Splits [a, b] into parcels about 14–18 m wide.</summary>
        static void Runs(List<(float, float, bool)> cuts, float a, float b)
        {
            float l = b - a;
            if (l < 6f) return;
            int k = Mathf.Max(1, Mathf.FloorToInt(l / 14f));
            for (int i = 0; i < k; i++) cuts.Add((a + l * i / k, a + l * (i + 1) / k, false));
        }

        bool InFenceHole(Vector3 p, float pad) =>
            _fenceHoleR > 0f && new Vector2(p.x - _fenceHole.x, p.z - _fenceHole.z).sqrMagnitude < (_fenceHoleR + pad) * (_fenceHoleR + pad);

        // ================================================================== a house on its parcel

        delegate Vector3 RowPoint(float s, float dep);

        void Parcel(CityMeshBuilder b, SubsKit kit, float a0, float a1, RowPoint P, Vector3 n, Vector3 right, float setback, float returnDepth, float depth)
        {
            float pw = a1 - a0;
            float w = Mathf.Min(pw - 4.6f, DR(9.5f, 12.5f));
            if (w < 6.5f) return;
            float hd = DR(8.5f, 10.5f);
            int storeys = DR() < 0.6f ? 2 : 1;
            float wallH = storeys == 2 ? 5.9f : 3.2f;
            float slack = (pw - w) * 0.5f - 2.3f;
            float hs = (a0 + a1) * 0.5f + DR(-slack, slack) * 0.5f;
            int side = DR() < 0.5f ? 1 : -1;                     // which end the garage is at
            float gW = w > 11f && DR() < 0.45f ? 5.0f : 2.8f;    // one- or two-car garage
            var hc = P(hs, setback + hd * 0.5f);
            bool lights = DR() < 0.6f;
            var wallMat = DR() < 0.18f ? kit.brick : ResidentialMaterials.Get(ResidentialMaterials.Kind.Siding, SidingColors[_drng.Next(SidingColors.Length)], 0.2f);
            var roofMat = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, ShingleColors[_drng.Next(ShingleColors.Length)], 0.12f);
            var lay = SubsHouse(b, kit, hc, n, right * side, w, hd, wallH, storeys, gW, wallMat, roofMat, lights);

            // Driveway to the garage, path to the porch.
            float gs = hs + lay.garageX * side, ds = hs + lay.doorX * side;
            DrivePad(b, kit.drive, P(gs, 0f), P(gs, setback), right, gW + 0.8f);
            DrivePad(b, kit.path, P(ds, 0f), P(ds, setback - 1.4f), right, 1.1f);

            // Front picket fence with a gate for the path and an opening for the driveway.
            var gaps = new List<(float c, float w)> { (ds, 1.3f), (gs, gW + 1.2f) };
            FenceWithGaps(b, kit, P, a0 + 0.12f, a1 - 0.12f, 0.35f, gaps, false);

            // Return fences from the house to the side boundaries, a gate on the driveway side.
            float hL = hs - w * 0.5f, hR = hs + w * 0.5f;
            bool gateLeft = side * lay.garageX < 0f;
            ReturnFence(b, kit, P, a0, hL, returnDepth, gateLeft);
            ReturnFence(b, kit, P, hR, a1, returnDepth, !gateLeft);

            // Mailbox by the driveway.
            var mb = P(gs + (gW * 0.5f + 0.75f) * (ds > gs ? 1f : -1f), 0.75f);
            Mailbox(b, kit, mb, n);

            // Front yard tree on the far side from the driveway.
            if (DR() < 0.65f)
            {
                float ts = hs - Mathf.Sign(gs - hs) * (w * 0.5f - 0.6f);
                if (Mathf.Abs(ts - ds) > 2.2f) Tree(b, P(ts, setback * 0.5f), kit.trunk, DPick(kit.leaves), DR(0.85f, 1.25f));
            }
            if (lights && DR() < 0.3f) AddPointLight(lay.porchLight + n * 0.6f, new Color(1f, 0.75f, 0.45f), 1.6f, 7f, "Porch Light");

            BackYard(b, kit, P, n, right, a0, a1, setback + hd + 1.2f, depth - 0.6f, w);
        }

        /// <summary>The house for sale's parcel: fences and a back yard around the facility building.</summary>
        void ReservedParcel(CityMeshBuilder b, SubsKit kit, float a0, float a1, RowPoint P, Vector3 n, Vector3 right, Rect house, Vector3 c, float returnDepth, float depth)
        {
            // The building's extent in this row's frame.
            float h0 = float.MaxValue, h1 = float.MinValue, back = 0f;
            var edge0 = P(0f, 0f);
            foreach (var corner in new[] { new Vector3(house.xMin, 0f, house.yMin), new Vector3(house.xMax, 0f, house.yMin), new Vector3(house.xMin, 0f, house.yMax), new Vector3(house.xMax, 0f, house.yMax) })
            {
                float s = Vector3.Dot(corner - edge0, right);
                h0 = Mathf.Min(h0, s);
                h1 = Mathf.Max(h1, s);
                back = Mathf.Max(back, Vector3.Dot(edge0 - corner, n));
            }
            float rd = Mathf.Min(back - 1f, Mathf.Max(returnDepth, back * 0.5f));
            // Low fence across the side yards at the front, returns with gates, the back yard behind.
            if (h0 - a0 > 0.8f) FenceWithGaps(b, kit, P, a0 + 0.12f, h0, 0.35f, null, false);
            if (a1 - h1 > 0.8f) FenceWithGaps(b, kit, P, h1, a1 - 0.12f, 0.35f, null, false);
            if (h0 - a0 > 0.8f) ReturnFence(b, kit, P, a0, h0, rd, true);
            if (a1 - h1 > 0.8f) ReturnFence(b, kit, P, h1, a1, rd, false);
            BackYard(b, kit, P, n, right, a0, a1, back + 1.2f, depth - 0.6f, h1 - h0);
        }

        void BackYard(CityMeshBuilder b, SubsKit kit, RowPoint P, Vector3 n, Vector3 right, float a0, float a1, float d0, float d1, float houseW)
        {
            float yd = d1 - d0, pw = a1 - a0;
            if (yd < 5f || pw < 6f) return;
            float mid = (a0 + a1) * 0.5f;
            // Patio behind the house.
            var patio = P(mid, d0 + 1.2f);
            if (!InFenceHole(patio, 2f))
            {
                b.AddBox(patio + Vector3.up * (Curb + 0.03f), AxisSize(right, n, Mathf.Min(houseW * 0.6f, pw - 3f), 0.06f, 2.6f), kit.path, 0f);
                _solid.AddBox(patio + Vector3.up * (Curb + 0.03f), AxisSize(right, n, Mathf.Min(houseW * 0.6f, pw - 3f), 0.06f, 2.6f));
            }
            float roll = DR();
            // Pool.
            if (roll < 0.4f && yd > 10f)
            {
                float plw = Mathf.Min(pw - 5f, DR(6f, 9f)), pld = Mathf.Min(yd - 6.5f, DR(3.4f, 4.6f));
                var pc = P(mid + DR(-1f, 1f), d0 + 3.4f + pld * 0.5f);
                if (plw > 3f && pld > 2.5f && !InFenceHole(pc, plw * 0.5f + 1f))
                {
                    b.AddBox(pc + Vector3.up * (Curb + 0.05f), AxisSize(right, n, plw + 0.7f, 0.1f, pld + 0.7f), kit.coping, 0f);
                    b.AddBox(pc + Vector3.up * (Curb + 0.105f), AxisSize(right, n, plw, 0.01f, pld), kit.water, 0f);
                    _solid.AddBox(pc + Vector3.up * (Curb + 0.055f), AxisSize(right, n, plw + 0.7f, 0.11f, pld + 0.7f));
                    if (DR() < 0.4f) AddPointLight(pc + Vector3.up * (Curb + 0.4f), new Color(0.3f, 0.75f, 1f), 1.5f, 6f, "Pool Light");
                }
            }
            // Garden shed in a back corner.
            if (DR() < 0.45f)
            {
                float sx = DR() < 0.5f ? a0 + 1.7f : a1 - 1.7f;
                var sc = P(sx, d1 - 1.4f);
                if (!InFenceHole(sc, 2f))
                {
                    float sh = 2.3f;
                    b.AddBox(sc + Vector3.up * (Curb + sh * 0.5f), AxisSize(right, n, 2.4f, sh, 2f), 0f, kit.shedWall, null, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.Siding), Vector2.zero);
                    b.AddBox(sc + Vector3.up * (Curb + sh + 0.06f), AxisSize(right, n, 2.7f, 0.12f, 2.3f), kit.shingle, 0f);
                    b.AddBox(sc + n * 1.01f + Vector3.up * (Curb + 0.95f), AxisSize(right, n, 1f, 1.9f, 0.04f), kit.trim, 0f);
                    _solid.AddBox(sc + Vector3.up * (Curb + sh * 0.5f), AxisSize(right, n, 2.4f, sh, 2f));
                }
            }
            // A tree or two.
            int trees = DR() < 0.5f ? 1 : 2;
            for (int t = 0; t < trees; t++)
            {
                var tp = P(t == 0 ? a0 + DR(1.8f, pw * 0.35f) : a1 - DR(1.8f, pw * 0.35f), d1 - DR(1.6f, Mathf.Max(1.7f, yd * 0.4f)));
                if (!InFenceHole(tp, 2f)) Tree(b, tp, kit.trunk, DPick(kit.leaves), DR(0.9f, 1.4f));
            }
        }

        // ================================================================== the house itself

        struct HouseLayout { public float garageX, doorX; public Vector3 porchLight; }

        /// <summary>
        /// A one- or two-storey house: concrete foundation, siding or brick walls, a shingled gable roof with fascia
        /// and gutters, a porch, a garage door, framed windows with sills and some with shutters, a chimney.
        /// <paramref name="right"/> points from the garage end to the other end. Adds its collision.
        /// </summary>
        HouseLayout SubsHouse(CityMeshBuilder b, SubsKit kit, Vector3 c, Vector3 n, Vector3 right, float w, float d, float wallH, int storeys,
                              float gW, Material wallMat, Material roofMat, bool lights)
        {
            float y0 = Curb;
            float rot = YRot(n);
            float sTile = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Siding);
            Vector3 F(float x, float y, float z) => c + right * x + Vector3.up * (y0 + y) + n * z;   // x along the front, z out of the front wall
            Vector3 Sz(float sx, float sy, float sz) => AxisSize(right, n, sx, sy, sz);

            // Foundation, walls.
            b.AddBox(F(0f, 0.2f, 0f), Sz(w + 0.12f, 0.4f, d + 0.12f), ConcreteMat, 0f);
            b.AddBox(F(0f, 0.4f + (wallH - 0.4f) * 0.5f, 0f), Sz(w, wallH - 0.4f, d), 0f, wallMat, null, null, Vector2.one * (wallMat == kit.brick ? ResidentialMaterials.Tile(ResidentialMaterials.Kind.Brick) : sTile), Vector2.zero);
            _solid.AddBox(F(0f, wallH * 0.5f, 0f), Sz(w, wallH, d));
            // Corner boards and a band between the storeys.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.AddBox(F(sx * (w * 0.5f - 0.02f), 0.4f + (wallH - 0.4f) * 0.5f, sz * (d * 0.5f - 0.02f)), Sz(0.16f, wallH - 0.4f, 0.16f), kit.trim, 0f);
            if (storeys == 2) b.AddBox(F(0f, 3.05f, 0f), Sz(w + 0.06f, 0.18f, d + 0.06f), kit.trim, 0f);

            // Gable roof: ridge along the front, eaves front and back, shingles at real scale.
            float oh = 0.5f, ohEnd = 0.35f, rise = d * 0.36f;
            float eaveY = y0 + wallH - 0.12f;
            var ridgeA = F(-w * 0.5f - ohEnd, wallH + rise, 0f);
            var ridgeB = F(w * 0.5f + ohEnd, wallH + rise, 0f);
            float slope = Mathf.Sqrt((d * 0.5f + oh) * (d * 0.5f + oh) + (rise + 0.12f) * (rise + 0.12f));
            float rTile = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Shingles);
            float uW = (w + ohEnd * 2f) / rTile, vS = slope / rTile;
            for (int s = -1; s <= 1; s += 2)
            {
                var eA = c + right * (-w * 0.5f - ohEnd) + n * (s * (d * 0.5f + oh)) + Vector3.up * eaveY;
                var eB = c + right * (w * 0.5f + ohEnd) + n * (s * (d * 0.5f + oh)) + Vector3.up * eaveY;
                // Shingles facing out and up; the underside (soffit) facing down.
                var outUp = n * s + Vector3.up;
                QuadOut(b, roofMat, eA, eB, ridgeB, ridgeA, new Vector2(0f, 0f), new Vector2(uW, 0f), new Vector2(uW, vS), new Vector2(0f, vS), outUp);
                QuadOut(b, kit.trim, eA, eB, ridgeB, ridgeA, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -outUp);
                // Fascia and gutter along the eave.
                b.AddBox((eA + eB) * 0.5f + Vector3.down * 0.1f, Sz(w + ohEnd * 2f, 0.2f, 0.05f), kit.trim, 0f);
                b.AddBox((eA + eB) * 0.5f + Vector3.down * 0.16f + n * (s * 0.07f), Sz(w + ohEnd * 2f, 0.1f, 0.1f), kit.coping, 0f);
            }
            // The roof's collision: the gable's triangle swept along the ridge, eaves included.
            _solid.AddExtrusion(new[] { F(-w * 0.5f - ohEnd, wallH - 0.12f, d * 0.5f + oh), F(-w * 0.5f - ohEnd, wallH - 0.12f, -d * 0.5f - oh), ridgeA },
                                right * (w + ohEnd * 2f));
            // Ridge cap, gable ends (wall material), rake boards.
            b.AddBox((ridgeA + ridgeB) * 0.5f, Sz(w + ohEnd * 2f + 0.02f, 0.1f, 0.22f), roofMat, 0f);
            for (int e = -1; e <= 1; e += 2)
            {
                var g0 = c + right * (e * w * 0.5f) + n * (d * 0.5f) + Vector3.up * (y0 + wallH);
                var g1 = c + right * (e * w * 0.5f) - n * (d * 0.5f) + Vector3.up * (y0 + wallH);
                var top = c + right * (e * w * 0.5f) + Vector3.up * (y0 + wallH + rise - 0.05f);
                float gw = d / sTile, gh = rise / sTile;
                TriOut(b, wallMat, g0, g1, top, new Vector2(0f, 0f), new Vector2(gw, 0f), new Vector2(gw * 0.5f, gh), right * e);
                // A round gable vent.
                b.AddBox(c + right * (e * (w * 0.5f + 0.03f)) + Vector3.up * (y0 + wallH + rise * 0.45f), Sz(0.06f, 0.55f, 0.55f), kit.trim, 0f);
            }
            // Chimney (brick) through the back slope.
            if (DR() < 0.55f)
            {
                var ch = F(DR(-0.3f, 0.3f) * w, wallH + rise * 0.55f, -d * 0.22f);
                b.AddBox(ch, Sz(0.9f, rise * 1.25f + 0.6f, 0.7f), 0f, kit.brick, kit.dark, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.Brick), Vector2.zero);
                b.AddBox(ch + Vector3.up * (rise * 0.625f + 0.33f), Sz(1.0f, 0.08f, 0.8f), ConcreteMat, 0f);
                _solid.AddBox(ch, Sz(0.9f, rise * 1.25f + 0.6f, 0.7f));
            }

            // Front: garage at the -x end, the door next to it, windows beyond.
            float fz = d * 0.5f;
            float gx = -w * 0.5f + 0.55f + gW * 0.5f;
            float gH = 2.35f;
            b.AddBox(F(gx, 0.4f + gH * 0.5f, fz + 0.01f), Sz(gW + 0.3f, gH + 0.15f, 0.04f), kit.trim, 0f);
            b.AddBox(F(gx, 0.4f + gH * 0.5f, fz + 0.04f), Sz(gW, gH, 0.04f), kit.trim, 0f);
            for (int p = 1; p < 4; p++)
                b.AddBox(F(gx, 0.4f + gH * p / 4f, fz + 0.065f), Sz(gW - 0.05f, 0.03f, 0.01f), kit.coping, 0f);
            if (gW > 4f) b.AddBox(F(gx, 0.4f + gH * 0.5f, fz + 0.065f), Sz(0.03f, gH - 0.05f, 0.01f), kit.coping, 0f);
            // Light over the garage.
            b.AddBox(F(gx, 0.4f + gH + 0.35f, fz + 0.08f), Sz(0.18f, 0.24f, 0.12f), lights ? kit.lit : kit.dark, 0f);

            float dx = gx + gW * 0.5f + 1.35f;
            var doorMat = kit.doors[_drng.Next(kit.doors.Length)];
            b.AddBox(F(dx, 0.45f + 1.05f, fz + 0.01f), Sz(1.3f, 2.25f, 0.05f), kit.trim, 0f);
            b.AddBox(F(dx, 0.45f + 1.02f, fz + 0.03f), Sz(0.98f, 2.08f, 0.05f), doorMat, 0f);
            b.AddBox(F(dx + 0.35f, 0.45f + 1.0f, fz + 0.07f), Sz(0.06f, 0.06f, 0.06f), kit.coping, 0f);   // knob
            // Porch: slab, steps, two posts and a small roof.
            b.AddBox(F(dx, 0.22f, fz + 0.85f), Sz(2.4f, 0.44f, 1.7f), ConcreteMat, 0f);
            b.AddBox(F(dx, 0.11f, fz + 1.95f), Sz(1.6f, 0.22f, 0.5f), ConcreteMat, 0f);
            // Walkable: the step is 0.22 m, under the player's 0.4 m step height.
            _solid.AddBox(F(dx, 0.22f, fz + 0.85f), Sz(2.4f, 0.44f, 1.7f));
            _solid.AddBox(F(dx, 0.11f, fz + 1.95f), Sz(1.6f, 0.22f, 0.5f));
            for (int s = -1; s <= 1; s += 2)
            {
                b.AddBox(F(dx + s * 1.05f, 0.44f + 1.3f, fz + 1.55f), Sz(0.14f, 2.6f, 0.14f), kit.trim, 0f);
                _solid.AddBox(F(dx + s * 1.05f, 0.44f + 1.3f, fz + 1.55f), Sz(0.16f, 2.6f, 0.16f));
            }
            b.AddBox(F(dx, 0.44f + 2.68f, fz + 0.85f), Sz(2.7f, 0.16f, 1.95f), 0f, kit.trim, roofMat, kit.trim, Vector2.one * rTile, Vector2.zero);
            _solid.AddBox(F(dx, 0.44f + 2.68f, fz + 0.85f), Sz(2.7f, 0.16f, 1.95f));
            var porchLight = F(dx - 0.8f, 0.45f + 1.95f, fz + 0.08f);
            b.AddBox(porchLight, Sz(0.14f, 0.24f, 0.12f), lights ? kit.lit : kit.dark, 0f);

            // Windows.
            bool shutters = DR() < 0.4f;
            var shutterMat = kit.shutters[_drng.Next(kit.shutters.Length)];
            void Window(float x, float y, float z, Vector3 normal, Vector3 along, float ww, float wh)
            {
                var at = c + right * x + Vector3.up * (y0 + y) + n * z;
                bool on = lights && DR() < 0.55f;
                Vector3 S(float a, float h, float t) => AxisSize(along, normal, a, h, t);
                b.AddBox(at + normal * 0.03f, S(ww + 0.22f, wh + 0.22f, 0.06f), kit.trim, 0f);
                b.AddBox(at + normal * 0.035f, S(ww, wh, 0.07f), on ? kit.lit : kit.unlit, 0f);
                b.AddBox(at + normal * 0.075f, S(ww, 0.05f, 0.01f), kit.trim, 0f);                 // muntins
                b.AddBox(at + normal * 0.075f, S(0.05f, wh, 0.01f), kit.trim, 0f);
                b.AddBox(at + normal * 0.08f - Vector3.up * (wh * 0.5f + 0.14f), S(ww + 0.4f, 0.06f, 0.16f), kit.trim, 0f);   // sill
                if (shutters && normal == n)
                    for (int s = -1; s <= 1; s += 2)
                        b.AddBox(at + along * (s * (ww * 0.5f + 0.38f)) + normal * 0.04f, S(0.42f, wh + 0.1f, 0.05f), shutterMat, 0f);
            }
            float sillLow = 0.45f + 1.45f, sillUp = 3.1f + 1.4f;
            // Ground floor front, beyond the door.
            float fx0 = dx + 1.3f, fx1 = w * 0.5f - 0.5f;
            int fw = Mathf.Clamp(Mathf.FloorToInt((fx1 - fx0) / 2.1f), 0, 2);
            for (int k = 0; k < fw; k++) Window(fx0 + (fx1 - fx0) * (k + 0.5f) / fw, sillLow, fz, n, right, 1.3f, 1.4f);
            // Upstairs front, evenly across.
            if (storeys == 2)
            {
                int up = Mathf.Clamp(Mathf.FloorToInt(w / 3.2f), 2, 4);
                for (int k = 0; k < up; k++) Window(-w * 0.5f + w * (k + 0.5f) / up, sillUp, fz, n, right, 1.15f, 1.3f);
            }
            // Back and sides.
            int backN = Mathf.Clamp(Mathf.FloorToInt(w / 3.5f), 1, 3);
            for (int f = 0; f < storeys; f++)
            {
                float y = f == 0 ? sillLow : sillUp;
                for (int k = 0; k < backN; k++) Window(-w * 0.5f + w * (k + 0.5f) / backN, y, -fz, -n, right, 1.2f, 1.3f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var sideN = right * s;
                    if (f == 0 && s < 0) continue;                // the garage side has no ground-floor window
                    // Side windows: their "x" is along n, so place them by offsetting from the centre.
                    var wc = c + sideN * (w * 0.5f) + Vector3.up * (y0 + y);
                    bool on = lights && DR() < 0.5f;
                    b.AddBox(wc + sideN * 0.03f, AxisSize(n, sideN, 1.1f + 0.22f, 1.3f + 0.22f, 0.06f), kit.trim, 0f);
                    b.AddBox(wc + sideN * 0.035f, AxisSize(n, sideN, 1.1f, 1.3f, 0.07f), on ? kit.lit : kit.unlit, 0f);
                    b.AddBox(wc + sideN * 0.08f - Vector3.up * 0.79f, AxisSize(n, sideN, 1.5f, 0.06f, 0.16f), kit.trim, 0f);
                }
            }
            return new HouseLayout { garageX = gx, doorX = dx, porchLight = porchLight };
        }

        // ================================================================== yard pieces

        /// <summary>A flat concrete strip on the lawn from <paramref name="a"/> to <paramref name="z"/>.</summary>
        void DrivePad(CityMeshBuilder b, Material m, Vector3 a, Vector3 z, Vector3 right, float width)
        {
            var dir = z - a;
            float len = dir.magnitude;
            if (len < 0.3f) return;
            var n = dir / len;
            b.AddBox((a + z) * 0.5f + Vector3.up * (Curb + 0.02f), AxisSize(right, n, width, 0.04f, len), m, 0f);
        }

        void Mailbox(CityMeshBuilder b, SubsKit kit, Vector3 p, Vector3 n)
        {
            var right = Vector3.Cross(n, Vector3.up);
            if (StreetBreakables.Building)
            {
                // Breakable in play (cars knock it over).
                StreetBreakables.AddMailbox(p + Vector3.up * Curb, n, kit.cedarDark, DistrictMaterials.Lit(new Color(0.15f, 0.17f, 0.2f), 0.5f, 0.5f), DistrictMaterials.Lit(new Color(0.7f, 0.1f, 0.08f)));
                return;
            }
            b.AddBox(p + Vector3.up * (Curb + 0.55f), new Vector3(0.09f, 1.1f, 0.09f), kit.cedarDark, 0f);
            b.AddBox(p + Vector3.up * (Curb + 1.2f), AxisSize(right, n, 0.26f, 0.26f, 0.5f), DistrictMaterials.Lit(new Color(0.15f, 0.17f, 0.2f), 0.5f, 0.5f), 0f);
            b.AddBox(p + right * 0.15f + Vector3.up * (Curb + 1.3f), AxisSize(right, n, 0.02f, 0.18f, 0.06f), DistrictMaterials.Lit(new Color(0.7f, 0.1f, 0.08f)), 0f);
            _solid.AddBox(p + Vector3.up * (Curb + 0.7f), AxisSize(right, n, 0.3f, 1.4f, 0.55f));
        }

        /// <summary>A fence along the row from s0 to s1 at <paramref name="dep"/>, with openings (centre, width).</summary>
        void FenceWithGaps(CityMeshBuilder b, SubsKit kit, RowPoint P, float s0, float s1, float dep, List<(float c, float w)> gaps, bool privacy)
        {
            if (s1 < s0) (s0, s1) = (s1, s0);
            float s = s0;
            if (gaps != null)
            {
                gaps.Sort((x, y) => x.c.CompareTo(y.c));
                foreach (var (gc, gw) in gaps)
                {
                    float g0 = gc - gw * 0.5f, g1 = gc + gw * 0.5f;
                    if (g1 <= s || g0 >= s1) continue;
                    if (g0 > s + 0.3f) Fence(b, kit, P(s, dep), P(g0, dep), privacy);
                    s = Mathf.Max(s, g1);
                }
            }
            if (s1 > s + 0.3f) Fence(b, kit, P(s, dep), P(s1, dep), privacy);
        }

        /// <summary>A privacy fence from the house's side to the boundary, with a gate opening.</summary>
        void ReturnFence(CityMeshBuilder b, SubsKit kit, RowPoint P, float s0, float s1, float dep, bool gate)
        {
            float l = Mathf.Abs(s1 - s0);
            if (l < 0.6f) return;
            if (gate && l > 2.2f)
            {
                float gc = (s0 + s1) * 0.5f;
                FenceWithGaps(b, kit, P, s0, s1, dep, new List<(float, float)> { (gc, 1.1f) }, true);
                // The gate itself, swung open into the back yard.
                var hinge = P(gc - 0.55f, dep);
                var open = P(gc - 0.55f, dep + 1.0f);
                var dir = (open - hinge).normalized;
                b.AddBox((hinge + open) * 0.5f + Vector3.up * (Curb + 0.05f + (FenceHigh - 0.2f) * 0.5f), new Vector3(1.0f, FenceHigh - 0.2f, 0.04f),
                    YRot(Vector3.Cross(dir, Vector3.up)), kit.cedar, kit.cedarDark, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards), Vector2.zero);
                _solid.AddBox((hinge + open) * 0.5f + Vector3.up * (Curb + 0.05f + (FenceHigh - 0.2f) * 0.5f), new Vector3(1.0f, FenceHigh - 0.2f, 0.1f), YRot(Vector3.Cross(dir, Vector3.up)));
                return;
            }
            FenceWithGaps(b, kit, P, s0, s1, dep, null, true);
        }

        /// <summary>
        /// A fence from <paramref name="from"/> to <paramref name="to"/> (ground level): a white picket fence or a 1.85 m
        /// cedar privacy fence on posts. Collides. Skips the part inside the crash site / crop circles.
        /// </summary>
        void Fence(CityMeshBuilder b, SubsKit kit, Vector3 from, Vector3 to, bool privacy)
        {
            from.y = to.y = 0f;
            if (_fenceHoleR > 0f)
            {
                // Cut out the part of the segment inside the hole.
                var d = to - from;
                float a = Vector3.Dot(d, d);
                if (a > 1e-4f)
                {
                    var f = from - new Vector3(_fenceHole.x, 0f, _fenceHole.z);
                    float bq = 2f * Vector3.Dot(f, d), cq = Vector3.Dot(f, f) - _fenceHoleR * _fenceHoleR;
                    float disc = bq * bq - 4f * a * cq;
                    if (disc > 0f)
                    {
                        float sq = Mathf.Sqrt(disc);
                        float t0 = (-bq - sq) / (2f * a), t1 = (-bq + sq) / (2f * a);
                        if (t1 > 0f && t0 < 1f)
                        {
                            if (t0 > 0.02f) FenceSegment(b, kit, from, from + d * t0, privacy);
                            if (t1 < 0.98f) FenceSegment(b, kit, from + d * t1, to, privacy);
                            return;
                        }
                    }
                }
            }
            FenceSegment(b, kit, from, to, privacy);
        }

        void FenceSegment(CityMeshBuilder b, SubsKit kit, Vector3 from, Vector3 to, bool privacy)
        {
            var dir = to - from;
            float len = dir.magnitude;
            if (len < 0.3f) return;
            dir /= len;
            float rot = YRot(Vector3.Cross(dir, Vector3.up));
            var mid = (from + to) * 0.5f;
            if (privacy)
            {
                float tile = ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards);
                b.AddBox(mid + Vector3.up * (Curb + 0.05f + (FenceHigh - 0.1f) * 0.5f), new Vector3(len, FenceHigh - 0.1f, 0.035f), rot, kit.cedar, kit.cedar, null, new Vector2(tile, tile), Vector2.zero);
                b.AddBox(mid + Vector3.up * (Curb + FenceHigh + 0.02f), new Vector3(len, 0.05f, 0.12f), kit.cedarDark, rot);
                int posts = Mathf.Max(1, Mathf.CeilToInt(len / 2.4f));
                for (int k = 0; k <= posts; k++)
                    b.AddBox(from + dir * (len * k / posts) + Vector3.up * (Curb + FenceHigh * 0.5f), new Vector3(0.1f, FenceHigh, 0.1f), kit.cedarDark, rot);
                _solid.AddBox(mid + Vector3.up * (Curb + FenceHigh * 0.5f), new Vector3(len, FenceHigh, 0.14f), rot);
            }
            else
            {
                b.AddBox(mid + Vector3.up * (Curb + 0.72f), new Vector3(len, 0.07f, 0.04f), kit.picket, rot);
                b.AddBox(mid + Vector3.up * (Curb + 0.3f), new Vector3(len, 0.07f, 0.04f), kit.picket, rot);
                int pickets = Mathf.Max(1, Mathf.RoundToInt(len / 0.17f));
                for (int k = 0; k <= pickets; k++)
                {
                    var p = from + dir * (len * k / pickets);
                    b.AddBox(p + Vector3.up * (Curb + 0.04f + (FenceLow - 0.12f) * 0.5f) + Vector3.Cross(dir, Vector3.up) * 0.03f, new Vector3(0.075f, FenceLow - 0.12f, 0.02f), kit.picket, rot);
                }
                int posts = Mathf.Max(1, Mathf.CeilToInt(len / 2.4f));
                for (int k = 0; k <= posts; k++)
                    b.AddBox(from + dir * (len * k / posts) + Vector3.up * (Curb + FenceLow * 0.5f), new Vector3(0.09f, FenceLow, 0.09f), kit.picket, rot);
                _solid.AddBox(mid + Vector3.up * (Curb + FenceLow * 0.5f), new Vector3(len, FenceLow, 0.12f), rot);
            }
        }

        /// <summary>A quad wound so its front faces <paramref name="outward"/> (the mesh builder culls back faces).</summary>
        static void QuadOut(CityMeshBuilder b, Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                            Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(p3 - p0, p1 - p0), outward) >= 0f) b.AddQuad(m, p0, p1, p2, p3, u0, u1, u2, u3);
            else b.AddQuad(m, p1, p0, p3, p2, u1, u0, u3, u2);
        }

        /// <summary>A triangle wound so its front faces <paramref name="outward"/>.</summary>
        static void TriOut(CityMeshBuilder b, Material m, Vector3 a, Vector3 p1, Vector3 p2, Vector2 ua, Vector2 u1, Vector2 u2, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(p2 - a, p1 - a), outward) >= 0f) b.AddTriangle(m, a, p1, p2, ua, u1, u2);
            else b.AddTriangle(m, a, p2, p1, ua, u2, u1);
        }

        // ================================================================== a house for sale's roof

        /// <summary>A shingled hip roof over a flat-roofed tier (a house for sale in the Subs), sitting on its parapet.</summary>
        void HipRoof(CityMeshBuilder b, Tier t, float baseY)
        {
            var roofMat = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, new Color(0.24f, 0.22f, 0.22f), 0.12f);
            var trim = DistrictMaterials.Lit(new Color(0.93f, 0.93f, 0.91f), 0f, 0.35f);
            float oh = 0.6f;
            float hx = t.size.x * 0.5f + oh, hz = t.size.y * 0.5f + oh;
            float rise = Mathf.Min(hx, hz) * 0.5f;
            var c = new Vector3(t.c.x, baseY, t.c.y);
            // Ridge along the longer side.
            bool alongX = hx >= hz;
            float ridgeHalf = alongX ? hx - hz : hz - hx;
            var rA = c + (alongX ? Vector3.right : Vector3.forward) * -ridgeHalf + Vector3.up * rise;
            var rB = c + (alongX ? Vector3.right : Vector3.forward) * ridgeHalf + Vector3.up * rise;
            var p00 = c + new Vector3(-hx, 0f, -hz); var p10 = c + new Vector3(hx, 0f, -hz);
            var p11 = c + new Vector3(hx, 0f, hz); var p01 = c + new Vector3(-hx, 0f, hz);
            float tile = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Shingles);
            void Slope(Vector3 e0, Vector3 e1, Vector3 t1, Vector3 t0)
            {
                var outUp = ((e0 + e1) * 0.5f - c).normalized + Vector3.up;
                float u = Vector3.Distance(e0, e1) / tile;
                float v = Vector3.Distance((e0 + e1) * 0.5f, (t0 + t1) * 0.5f) / tile;
                float uo = (Vector3.Distance(e0, e1) - Vector3.Distance(t0, t1)) * 0.5f / tile;
                QuadOut(b, roofMat, e0, e1, t1, t0, new Vector2(0f, 0f), new Vector2(u, 0f), new Vector2(u - uo, v), new Vector2(uo, v), outUp);
                QuadOut(b, trim, e0, e1, t1, t0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -outUp);
            }
            void Hip(Vector3 e0, Vector3 e1, Vector3 t)
            {
                var outUp = ((e0 + e1) * 0.5f - c).normalized + Vector3.up;
                float u = Vector3.Distance(e0, e1) / tile;
                float v = Vector3.Distance((e0 + e1) * 0.5f, t) / tile;
                TriOut(b, roofMat, e0, e1, t, new Vector2(0f, 0f), new Vector2(u, 0f), new Vector2(u * 0.5f, v), outUp);
                TriOut(b, trim, e0, e1, t, Vector2.zero, Vector2.right, new Vector2(0.5f, 1f), -outUp);
            }
            if (alongX)
            {
                Slope(p00, p10, rB, rA);
                Slope(p11, p01, rA, rB);
                Hip(p10, p11, rB);
                Hip(p01, p00, rA);
            }
            else
            {
                Slope(p10, p11, rB, rA);
                Slope(p01, p00, rA, rB);
                Hip(p00, p10, rA);
                Hip(p11, p01, rB);
            }
            // Fascia all round.
            b.AddBox(c + Vector3.down * 0.12f, new Vector3(hx * 2f + 0.04f, 0.24f, hz * 2f + 0.04f), 0f, trim, null, null, Vector2.one * 2f, Vector2.zero);
        }
    }
}
