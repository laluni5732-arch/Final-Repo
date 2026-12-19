using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// The player's residential tower: lobby, elevator with landings on every floor, the apartment on
    /// <see cref="apartmentFloor"/> (window wall over the city) and a rooftop exit.
    /// Tower-local coordinates: lx across the front (−W/2..W/2), lz from the front facade inward (0..D).
    /// </summary>
    public partial class CyberpunkCityGenerator
    {
        const float FloorH = 3.5f, LobbyH = 7f;
        const float ShaftX = 1.25f, ShaftZ0 = 14.25f, ShaftZ1 = 16.75f, ShaftWall = 0.25f;  // shaft interior
        const float CarHalf = 1.1f, CarH = 2.5f, CarDoorHalf = 0.6f, CarDoorH = 2.2f;
        const float CarCenterZ = 15.55f;
        /// <summary>Landing doors: just inside the shaft (wall face 14.0, shaft side 14.25, car doors 14.35).</summary>
        const float LandingDoorZ = 14.29f;

        System.Random _trng;
        CityElevator _elevator;

        /// <summary>The tower's elevator (null if there is no tower).</summary>
        public CityElevator Elevator => _elevator;

        class TowerFrame
        {
            public float cx, z0, W, D, baseY;
            public int floors;
            public Vector3 P(float lx, float y, float lz) => new Vector3(cx + lx, y, z0 + lz);
            public int StopCount => floors + 1;                                   // L, 2..floors, R
            // The lobby stop sits 1.2 cm above the street level: the block's pavement runs under the tower at
            // exactly baseY, and a car floor at the same height flickered against it (z-fighting).
            public float StopY(int s) => s == 0 ? baseY + 0.012f : baseY + LobbyH + (s - 1) * FloorH;
            public float RoofY => StopY(floors);
            public string StopName(int s) => s == 0 ? "L" : s == floors ? "R" : (s + 1).ToString();
        }

        struct Hole
        {
            public Vector3 center;  // world point on the wall plane (any height)
            public float width, y0, y1; // y relative to wall bottom
            public Hole(Vector3 c, float w, float a, float b) { center = c; width = w; y0 = a; y1 = b; }
        }

        CityPropLibrary Props => _lib != null && _lib.props != null ? _lib.props : null;
        Material Pbr(Material pbr, Material fallback) => pbr != null ? pbr : fallback;

        /// <summary>Box with all six faces (the plain AddBox leaves out the bottom): for anything you can look up at.</summary>
        static void Box6(CityMeshBuilder b, Vector3 center, Vector3 size, Material m) =>
            b.AddBox(center, size, 0f, m, m, m, new Vector2(2f, 2f), Vector2.zero);

        // =====================================================================================
        //  Block with the tower
        // =====================================================================================

        void BuildTowerBlock(Rect lot, bool isCore, float dist)
        {
            _trng = new System.Random(seed * 31 + 5);
            var t = new TowerFrame
            {
                cx = lot.center.x, z0 = lot.yMin + 0.2f, baseY = Curb,
                W = Mathf.Min(28f, lot.width - 4f), D = Mathf.Min(24.5f, lot.height - 4f), floors = Mathf.Max(apartmentFloor + 2, towerFloors),
            };
            _blockHasInterior = true;   // no shops in this block

            // Ordinary buildings fill the rest of the block.
            float tx0 = t.cx - t.W * 0.5f, tx1 = t.cx + t.W * 0.5f, tz1 = t.z0 + t.D;
            var strips = new[]
            {
                Rect.MinMaxRect(lot.xMin, lot.yMin, tx0 - 2f, lot.yMax),
                Rect.MinMaxRect(tx1 + 2f, lot.yMin, lot.xMax, lot.yMax),
                Rect.MinMaxRect(tx0 - 2f, tz1 + 2f, tx1 + 2f, lot.yMax),
            };
            foreach (var s in strips)
                if (s.width >= 10f && s.height >= 10f)
                    foreach (var l in SplitLots(s, isCore, dist))
                        BuildBuilding(l, lot, CoreHeight(dist), true);

            BuildTower(t);
        }

        // =====================================================================================
        //  Tower
        // =====================================================================================

        void BuildTower(TowerFrame t)
        {
            var p = Props;
            var b = new CityMeshBuilder();
            var cols = new List<Bounds>();
            var facade = _lib.facades[0];
            Material concrete = Pbr(p?.concreteSmooth, ConcreteMat), concreteDark = Pbr(p?.concreteDark, ConcreteMat);
            Material plasterOld = Pbr(p?.plasterOld, IWall), plaster = Pbr(p?.plasterWhite, IWall), tiles = Pbr(p?.tilesDark, IFloor);
            Material steel = Pbr(p?.brushedSteel, DarkMetal), black = Pbr(p?.blackMetal, DarkMetal);
            Material gravel = Pbr(p?.gravel, _lib.roof);
            float W = t.W, D = t.D, roof = t.RoofY, top = roof;
            int aptStop = Mathf.Clamp(apartmentFloor - 1, 1, t.floors - 1);
            float aptY = t.StopY(aptStop);

            // ---------- exterior shell (facade with real openings) ----------
            var frontHoles = new List<Hole>
            {
                new Hole(t.P(0, 0, 0), 11f, 0f, 6.2f),                              // lobby glass front
                new Hole(t.P(0, 0, 0), 13.2f, aptY - t.baseY + 0.8f, aptY - t.baseY + 2.9f), // apartment window wall
            };
            float perim = 0f;
            void Facade(Vector3 a, Vector3 c, List<Hole> holes)   // a→c along the wall seen from outside (left→right)
            {
                var right = (c - a).normalized;
                float w = Vector3.Distance(a, c);
                var outward = Vector3.Cross(Vector3.up, right);  // faces the outside viewer
                WallWithHoles(b, cols, facade, a, right, w, t.baseY, top - t.baseY, holes, -outward, 0.4f,
                    FacadeTile, new Vector2(perim / FacadeTile, 0f), true);
                perim += w;
            }
            // Corners (outside): front-left, front-right, back-right, back-left
            Vector3 fl = t.P(-W * 0.5f, 0, 0), fr = t.P(W * 0.5f, 0, 0), br = t.P(W * 0.5f, 0, D), bl = t.P(-W * 0.5f, 0, D);
            fl.y = fr.y = br.y = bl.y = t.baseY;
            Facade(fl, fr, frontHoles);
            Facade(fr, br, null);
            Facade(br, bl, null);
            Facade(bl, fl, null);

            // Roof deck (gravel) with a hole over the shaft, parapet, rooftop gear.
            RoofDeck(b, cols, t, gravel, concrete);

            // Window reveals (sill/header/jambs) for the apartment window and lobby front.
            Reveal(b, cols, t, 0f, 13.2f, aptY + 0.8f, aptY + 2.9f, concrete);
            Reveal(b, cols, t, 0f, 11f, t.baseY, t.baseY + 6.2f, black);

            // ---------- shaft ----------
            float shaftTop = roof + 4.2f;
            var shaftFrontHoles = new List<Hole>();
            for (int s = 0; s < t.StopCount; s++) shaftFrontHoles.Add(new Hole(t.P(0, 0, ShaftZ0 - ShaftWall), CarDoorHalf * 2f, t.StopY(s) - t.baseY, t.StopY(s) - t.baseY + CarDoorH));
            // Shaft walls: inner faces (seen from the car when doors open) + colliders.
            WallWithHoles(b, cols, concreteDark, t.P(ShaftX, t.baseY, ShaftZ0), Vector3.left, ShaftX * 2f, t.baseY, shaftTop - t.baseY, shaftFrontHoles, Vector3.back, ShaftWall, 2.5f, Vector2.zero, true);
            WallWithHoles(b, cols, concreteDark, t.P(-ShaftX, t.baseY, ShaftZ1), Vector3.right, ShaftX * 2f, t.baseY, shaftTop - t.baseY, null, Vector3.forward, ShaftWall, 2.5f, Vector2.zero, true);
            WallWithHoles(b, cols, concreteDark, t.P(-ShaftX, t.baseY, ShaftZ0), Vector3.forward, ShaftZ1 - ShaftZ0, t.baseY, shaftTop - t.baseY, null, Vector3.left, ShaftWall, 2.5f, Vector2.zero, true);
            WallWithHoles(b, cols, concreteDark, t.P(ShaftX, t.baseY, ShaftZ1), Vector3.back, ShaftZ1 - ShaftZ0, t.baseY, shaftTop - t.baseY, null, Vector3.right, ShaftWall, 2.5f, Vector2.zero, true);
            b.AddBox(t.P(0, t.baseY - 0.15f, (ShaftZ0 + ShaftZ1) * 0.5f), new Vector3(ShaftX * 2f, 0.3f, ShaftZ1 - ShaftZ0), black);   // pit floor

            // ---------- rooms ----------
            var volumes = new List<(string name, Bounds bounds)>();
            BuildLobby(b, cols, t, volumes);
            for (int s = 1; s < t.floors; s++) BuildLanding(b, cols, t, s, s == aptStop, volumes);
            BuildApartment(b, cols, t, aptY, volumes);
            BuildRoofHut(b, cols, t, volumes);

            // Big vertical neon sign on the front-right corner so you can find home from the street.
            var signMat = _lib.signs[2 % _lib.signs.Length];
            var uv = GlyphColumn(8, _trng);
            var sc = t.P(W * 0.5f + 0.9f, t.baseY + 12f + 8f, 1.2f);
            b.AddBox(sc, new Vector3(0.4f, 16.5f, 2.0f), DarkMetal);
            AddPanel(b, signMat, sc + Vector3.right * 0.21f, Vector3.right, 1.8f, 16f, uv.min, uv.max);
            AddPanel(b, signMat, sc + Vector3.left * 0.21f, Vector3.left, 1.8f, 16f, uv.min, uv.max);
            AddFrame(b, _lib.neon[2 % _lib.neon.Length], sc + Vector3.right * 0.22f, Vector3.right, 2.0f, 16.3f, 0.09f);

            var pivot = t.P(0, t.baseY, D * 0.5f);
            var go = Commit(b, "Residential Tower", _buildings, pivot);
            if (addColliders)
                foreach (var bnd in cols)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = bnd.center - pivot;
                    bc.size = bnd.size;
                }
            foreach (var (name, bounds) in volumes)
            {
                var vg = new GameObject($"Interior ({name})");
                vg.transform.SetParent(go.transform, false);
                var v = vg.AddComponent<CityInteriorVolume>();
                v.roomType = name;
                v.bounds = bounds;
                v.doorPosition = t.P(0, t.baseY, 0);
                v.doorOutward = Vector3.back;
            }
            _doorways.Add(t.P(0, t.baseY, 0));

            BuildElevator(go.transform, t, aptStop);
            PlaceTowerProps(go.transform, t, aptY);

            // Laptop on the kitchen counter, between the sink and the cooktop, facing the room
            // (Devices: opens the laptop OS with the HSC bounty network and bank apps).
            Devices.LaptopTerminal.Create(go.transform, t.P(-4.05f, aptY + 0.905f, 7.98f), Quaternion.identity);

            // Storage for weapons and anything else (saved with the game), and the bed (sleep = save + heal).
            var aptFacing = Quaternion.LookRotation((t.P(0f, 0f, 0f) - t.P(0f, 0f, 1f)).normalized, Vector3.up);
            Districts.StorageBox.Create(go.transform, t.P(6.7f, aptY + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f), aptFacing,
                "apartment-locker", "Gun Locker", "Your apartment", 30, new Color(0.35f, 0.85f, 1f));
            Districts.StorageBox.Create(go.transform, t.P(5.0f, aptY + 0.24f, 2.62f), new Vector3(1.0f, 0.48f, 0.45f), aptFacing,
                "apartment-chest", "Storage Chest", "Your apartment", 40, new Color(1f, 0.78f, 0.45f));
            // (The bed's middle is at z 4.12, 0.87 m behind this spot in the bed's frame: its trigger used to cover the chest.)
            Districts.RestBed.Create(go.transform, t.P(5.25f, aptY + 0.6f, 3.25f), aptFacing, "", "Your apartment", new Vector3(0f, 0f, -0.87f));

            // Shop kiosk in the lobby, against the left wall by the entrance (ammo, meds, gear; paid from the bank).
            Shop.ShopTerminal.Create(go.transform, t.P(-5.6f, t.baseY, 3f), Vector3.right);
            // The concierge behind the reception desk: tells you your apartment number and floor.
            Districts.ApartmentClerk.Create(go.transform, t.P(3.6f, t.baseY, 8.95f), Vector3.back, apartmentFloor, seed * 7 + 3);

            // Lobby entrance: sliding glass doors in the storefront.
            MakeSlidingDoor(go.transform, t.P(0, t.baseY, 0.2f), Vector3.back, 2.2f, 2.8f, Pbr(p?.windowGlass, _lib.darkGlass), steel, "Lobby Doors");
            // Apartment door (between corridor and apartment).
            MakeSlidingDoor(go.transform, t.P(0, aptY, 8.5f), Vector3.forward, 1.1f, 2.2f, Pbr(p?.woodFloor, IWood), steel, "Apartment Door");
            // Bathroom pocket door
            MakeSlidingDoor(go.transform, t.P(3.46f, aptY, 6.8f), Vector3.left, 0.9f, 2.1f, Pbr(p?.lightWood, IWood), steel, "Bathroom Door");
            // Box-projected reflection probe so the floors and fixtures reflect the room itself (rendered at runtime).
            var rp = new GameObject("Apartment Reflections");
            rp.transform.SetParent(go.transform, false);
            rp.transform.position = t.P(0f, aptY + 1.5f, 4.4f);
            var probe = rp.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(14f, 3f, 8f);
            probe.boxProjection = true;
            probe.importance = 2;
            probe.resolution = 256;
            probe.hdr = true;
            probe.blendDistance = 0.5f;
            probe.enabled = Application.isPlaying;
            rp.AddComponent<CityProbeRefresher>();
            var brp = new GameObject("Bathroom Reflections");
            brp.transform.SetParent(go.transform, false);
            brp.transform.position = t.P(5.25f, aptY + 1.5f, 6.85f);
            var bprobe = brp.AddComponent<ReflectionProbe>();
            bprobe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            bprobe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            bprobe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            bprobe.size = new Vector3(3.5f, 3f, 3.1f);
            bprobe.boxProjection = true;
            bprobe.importance = 3;
            bprobe.resolution = 128;
            bprobe.hdr = true;
            bprobe.blendDistance = 0.1f;
            bprobe.enabled = Application.isPlaying;
            brp.AddComponent<CityProbeRefresher>();

            // Spawn: in the apartment, looking out of the window at the city.
            var sp = new GameObject("Player Spawn");
            sp.transform.SetParent(go.transform, false);
            sp.transform.SetPositionAndRotation(t.P(0.4f, aptY, 3.2f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            SpawnPoint = sp.AddComponent<CitySpawnPoint>();
            SpawnPoint.label = $"Player Spawn (Apartment, floor {apartmentFloor})";
        }

        // =====================================================================================
        //  Generic wall with rectangular holes
        // =====================================================================================

        /// <summary>
        /// Wall seen by a viewer for whom <paramref name="right"/> points right; it faces that viewer.
        /// <paramref name="origin"/> is the viewer's bottom-left corner (its y is ignored, <paramref name="y0"/> is used).
        /// Colliders extend <paramref name="thick"/> along <paramref name="colliderDir"/> (away from the viewer).
        /// </summary>
        void WallWithHoles(CityMeshBuilder b, List<Bounds> cols, Material mat, Vector3 origin, Vector3 right, float width,
                           float y0, float height, List<Hole> holes, Vector3 colliderDir, float thick, float tile, Vector2 uvOffset, bool collide)
        {
            origin.y = y0;
            var spans = new List<Vector4>();   // (s0, s1, yb, yt)
            if (holes != null)
                foreach (var h in holes)
                {
                    float c = Vector3.Dot(h.center - origin, right);
                    float s0 = Mathf.Max(0f, c - h.width * 0.5f), s1 = Mathf.Min(width, c + h.width * 0.5f);
                    if (s1 - s0 > 0.01f && h.y1 > 0f && h.y0 < height) spans.Add(new Vector4(s0, s1, Mathf.Max(0f, h.y0), Mathf.Min(height, h.y1)));
                }
            var xs = new List<float> { 0f, width };
            foreach (var sp in spans) { xs.Add(sp.x); xs.Add(sp.y); }
            xs.Sort();
            for (int i = 0; i < xs.Count - 1; i++)
            {
                float xa = xs[i], xb = xs[i + 1];
                if (xb - xa < 0.005f) continue;
                var cuts = new List<Vector2>();
                foreach (var sp in spans) if (sp.x <= xa + 0.001f && sp.y >= xb - 0.001f) cuts.Add(new Vector2(sp.z, sp.w));
                cuts.Sort((u, v) => u.x.CompareTo(v.x));
                float y = 0f;
                foreach (var cut in cuts)
                {
                    if (cut.x > y + 0.005f) WallQuad(b, cols, mat, origin, right, xa, xb, y, cut.x, colliderDir, thick, tile, uvOffset, collide);
                    y = Mathf.Max(y, cut.y);
                }
                if (height > y + 0.005f) WallQuad(b, cols, mat, origin, right, xa, xb, y, height, colliderDir, thick, tile, uvOffset, collide);
            }
        }

        static void WallQuad(CityMeshBuilder b, List<Bounds> cols, Material mat, Vector3 o, Vector3 r, float xa, float xb, float ya, float yb,
                             Vector3 colliderDir, float thick, float tile, Vector2 uvOff, bool collide)
        {
            var up = Vector3.up;
            Vector3 p0 = o + r * xa + up * ya, p1 = o + r * xb + up * ya, p2 = o + r * xb + up * yb, p3 = o + r * xa + up * yb;
            b.AddQuad(mat, p0, p1, p2, p3,
                new Vector2(xa / tile, ya / tile) + uvOff, new Vector2(xb / tile, ya / tile) + uvOff,
                new Vector2(xb / tile, yb / tile) + uvOff, new Vector2(xa / tile, yb / tile) + uvOff);
            if (collide && cols != null)
            {
                var c = (p0 + p2) * 0.5f + colliderDir * (thick * 0.5f);
                cols.Add(new Bounds(c, AxisSize(r, colliderDir, xb - xa, yb - ya, thick)));
            }
        }

        /// <summary>Interior room: inward-facing walls (with holes), floor and ceiling. Walls: 0 front(lz0) 1 right(lx1) 2 back(lz1) 3 left(lx0).</summary>
        void RoomBox(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float lx0, float lz0, float lx1, float lz1, float y0, float h,
                     Material floor, float floorTile, Material wall, float wallTile, Material ceil, float ceilTile,
                     List<Hole>[] holes, bool[] skip = null)
        {
            // Walls seen from inside: viewer right is the direction listed.
            var specs = new (Vector3 origin, Vector3 right, Vector3 outDir, float width)[]
            {
                (t.P(lx1, y0, lz0), Vector3.left, Vector3.back, lx1 - lx0),     // front wall: look toward −z
                (t.P(lx1, y0, lz1), Vector3.back, Vector3.right, lz1 - lz0),    // right wall: look toward +x
                (t.P(lx0, y0, lz1), Vector3.right, Vector3.forward, lx1 - lx0), // back wall: look toward +z
                (t.P(lx0, y0, lz0), Vector3.forward, Vector3.left, lz1 - lz0),  // left wall: look toward −x
            };
            for (int i = 0; i < 4; i++)
            {
                if (skip != null && skip[i]) continue;
                var sp = specs[i];
                WallWithHoles(b, cols, wall, sp.origin, sp.right, sp.width, y0, h, holes?[i], sp.outDir, 0.2f, wallTile, Vector2.zero, true);
            }
            var a = t.P(lx0, y0, lz0); var c = t.P(lx1, y0, lz1);
            FloorQuad(b, floor, a.x, a.z, c.x, c.z, y0 + 0.002f, floorTile);
            float yc = y0 + h;
            b.AddQuad(ceil, new Vector3(a.x, yc, a.z), new Vector3(a.x, yc, c.z), new Vector3(c.x, yc, c.z), new Vector3(c.x, yc, a.z),
                new Vector2(a.x, a.z) / ceilTile, new Vector2(a.x, c.z) / ceilTile, new Vector2(c.x, c.z) / ceilTile, new Vector2(c.x, a.z) / ceilTile);
            cols.Add(new Bounds(new Vector3((a.x + c.x) * 0.5f, y0 - 0.1f, (a.z + c.z) * 0.5f), new Vector3(c.x - a.x + 0.4f, 0.2f, c.z - a.z + 0.4f)));
            cols.Add(new Bounds(new Vector3((a.x + c.x) * 0.5f, yc + 0.1f, (a.z + c.z) * 0.5f), new Vector3(c.x - a.x + 0.4f, 0.2f, c.z - a.z + 0.4f)));
        }

        static List<Hole>[] Holes(List<Hole> front = null, List<Hole> right = null, List<Hole> back = null, List<Hole> left = null) =>
            new[] { front, right, back, left };

        void Reveal(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float lxCenter, float width, float y0, float y1, Material m)
        {
            float d = 0.4f;
            b.AddBox(t.P(lxCenter, y0 - 0.05f, d * 0.5f), new Vector3(width, 0.1f, d + 0.05f), m);                     // sill
            b.AddBox(t.P(lxCenter, y1 + 0.05f, d * 0.5f), new Vector3(width, 0.1f, d + 0.05f), 0f, m, m, m, Vector2.one, Vector2.zero); // header
            for (int s = -1; s <= 1; s += 2)
                b.AddBox(t.P(lxCenter + s * (width * 0.5f + 0.05f), (y0 + y1) * 0.5f, d * 0.5f), new Vector3(0.1f, y1 - y0 + 0.2f, d + 0.05f), m);
        }

        // =====================================================================================
        //  Lobby
        // =====================================================================================

        void BuildLobby(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, List<(string, Bounds)> volumes)
        {
            var p = Props;
            float y0 = t.baseY, h = 6.7f;
            var elevatorHole = new List<Hole> { new Hole(t.P(0, 0, 14f), CarDoorHalf * 2f, 0f, CarDoorH) };
            var frontHole = new List<Hole> { new Hole(t.P(0, 0, 0.4f), 11f, 0f, 6.2f) };
            RoomBox(b, cols, t, -6f, 0.4f, 6f, 14f, y0, h, Pbr(p?.tilesDark, IFloor), 2f, Pbr(p?.concreteSmooth, ConcreteMat), 2.5f,
                Pbr(p?.metalPanels, ICeil), 2f, Holes(front: frontHole, back: elevatorHole));
            // The front opening is a glass storefront with mullions (the sliding doors are separate objects).
            var glass = Pbr(p?.windowGlass, _lib.darkGlass);
            var frame = Pbr(p?.blackMetal, DarkMetal);
            for (float x = -5.5f; x <= 5.51f; x += 2.2f)
            {
                if (Mathf.Abs(x) < 1.2f) continue;
                b.AddBox(t.P(x, y0 + 3.1f, 0.2f), new Vector3(0.08f, 6.2f, 0.12f), frame);
            }
            b.AddBox(t.P(0, y0 + 3.05f, 0.2f), new Vector3(11f, 0.1f, 0.12f), frame);
            foreach (var (x0, x1) in new[] { (-5.5f, -1.15f), (1.15f, 5.5f) })
            {
                AddPanel(b, glass, t.P((x0 + x1) * 0.5f, y0 + 1.5f, 0.2f), Vector3.back, x1 - x0, 3f, Vector2.zero, Vector2.one);
                cols.Add(new Bounds(t.P((x0 + x1) * 0.5f, y0 + 1.5f, 0.2f), new Vector3(x1 - x0, 3f, 0.1f)));
            }
            AddPanel(b, glass, t.P(0, y0 + 4.65f, 0.2f), Vector3.back, 11f, 3.1f, Vector2.zero, Vector2.one);

            // Reception desk with neon kick and glyph sign
            var wood = Pbr(p?.woodFloor, IWood);
            b.AddBox(t.P(3.6f, y0 + 0.55f, 8f), new Vector3(3.2f, 1.1f, 0.8f), frame);
            b.AddBox(t.P(3.6f, y0 + 1.12f, 8f), new Vector3(3.3f, 0.05f, 0.9f), wood);
            b.AddBox(t.P(3.6f, y0 + 0.1f, 7.58f), new Vector3(3.1f, 0.04f, 0.03f), _lib.neon[1]);
            cols.Add(new Bounds(t.P(3.6f, y0 + 0.57f, 8f), new Vector3(3.3f, 1.15f, 0.9f)));
            var sm = _lib.signs[1];
            var row = GlyphRow(6, _trng);
            b.AddBox(t.P(3.6f, y0 + 4.2f, 13.93f), new Vector3(3.6f, 0.9f, 0.08f), DarkMetal);
            AddPanel(b, sm, t.P(3.6f, y0 + 4.2f, 13.88f), Vector3.back, 3.3f, 0.55f, row.min, row.max);
            // Mailboxes on the left wall
            var steel = Pbr(p?.brushedSteel, DarkMetal);
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 8; c++)
                {
                    var mc = t.P(-5.96f, y0 + 0.9f + r * 0.36f, 6f + c * 0.42f);
                    b.AddBox(mc, new Vector3(0.06f, 0.32f, 0.38f), steel);
                    b.AddBox(mc + new Vector3(0.035f, 0.08f, 0f), new Vector3(0.01f, 0.03f, 0.12f), DarkMetal);
                }
            // Ceiling light strips
            for (int i = 0; i < 3; i++)
            {
                Box6(b, t.P(0, y0 + h - 0.035f, 3f + i * 4f), new Vector3(8.1f, 0.07f, 0.22f), Pbr(p?.blackMetal, DarkMetal));   // housing
                Box6(b, t.P(0, y0 + h - 0.072f, 3f + i * 4f), new Vector3(7.96f, 0.006f, 0.14f), _lib.lampCool);                 // diffuser
            }
            AddPointLight(t.P(0, y0 + 5.5f, 5f), new Color(0.85f, 0.9f, 1f), 14f, 13f, "Lobby Light", 12f);
            AddPointLight(t.P(0, y0 + 4.5f, 11f), new Color(0.85f, 0.9f, 1f), 9f, 9f, "Lobby Light", 12f);
            AddPointLight(t.P(3.6f, y0 + 2f, 7f), SignColor(sm), 4f, 6f, "Reception Light", 12f);
            volumes.Add(("Lobby", BoundsOf(t, -6f, 0.4f, 6f, 14f, y0, h)));
        }

        Bounds BoundsOf(TowerFrame t, float lx0, float lz0, float lx1, float lz1, float y0, float h)
        {
            var bb = new Bounds(t.P(lx0, y0, lz0), Vector3.zero);
            bb.Encapsulate(t.P(lx1, y0 + h, lz1));
            return bb;
        }

        // =====================================================================================
        //  Landings, corridor, apartment, roof
        // =====================================================================================

        void BuildLanding(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, int stop, bool apartmentFloorLanding, List<(string, Bounds)> volumes)
        {
            var p = Props;
            float y0 = t.StopY(stop), h = 2.9f;
            var back = new List<Hole> { new Hole(t.P(0, 0, 14f), CarDoorHalf * 2f, 0f, CarDoorH) };
            var front = apartmentFloorLanding ? new List<Hole> { new Hole(t.P(0, 0, 10.8f), 1.8f, 0f, h) } : null;
            RoomBox(b, cols, t, -2.6f, 10.8f, 2.6f, 14f, y0, h, Pbr(p?.tilesDark, IFloor), 2f, Pbr(p?.plasterOld, IWall), 2.5f,
                Pbr(p?.plasterWhite, ICeil), 2f, Holes(front: front, back: back));
            // Painted floor number next to the elevator
            string label = t.StopName(stop);
            float th = 0.7f;
            float tw = CitySegmentText.Width(label, th);
            CitySegmentText.Build(b, DarkMetal, t.P(-1.35f - tw, y0 + 1.0f, 13.985f), Vector3.right, Vector3.up, th, label);
            if (!apartmentFloorLanding)
            {
                // A neighbour's front door
                var wood = Pbr(p?.woodFloor, IWood);
                b.AddBox(t.P(0, y0 + 1.05f, 10.83f), new Vector3(1.0f, 2.1f, 0.06f), wood);
                b.AddBox(t.P(0, y0 + 1.1f, 10.82f), new Vector3(1.16f, 2.24f, 0.03f), DarkMetal);
                b.AddBox(t.P(0.38f, y0 + 1.0f, 10.87f), new Vector3(0.12f, 0.03f, 0.05f), Pbr(p?.brushedSteel, DarkMetal));
                var uv = GlyphRow(3, _trng);
                AddPanel(b, _lib.signs[1], t.P(0, y0 + 2.4f, 10.83f), Vector3.forward, 0.45f, 0.15f, uv.min, uv.max);
            }
            Box6(b, t.P(0, y0 + h - 0.025f, 12.4f), new Vector3(1.26f, 0.05f, 0.24f), Pbr(p?.brushedSteel, DarkMetal));   // light housing
            Box6(b, t.P(0, y0 + h - 0.052f, 12.4f), new Vector3(1.18f, 0.006f, 0.16f), _lib.lampCool);                   // diffuser
            AddPointLight(t.P(0, y0 + h - 0.5f, 12.4f), new Color(0.9f, 0.93f, 1f), 4f, 3.6f, "Landing Light", 10.5f);
            volumes.Add(("Landing " + label, BoundsOf(t, -2.6f, 10.8f, 2.6f, 14f, y0, h)));
        }

        void BuildApartment(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float y0, List<(string, Bounds)> volumes)
        {
            var p = Props;
            float h = 3.0f;
            Material plaster = Pbr(p?.plasterWhite, IWall), oak = Pbr(p?.lightWood, IWood), marble = Pbr(p?.marble, ConcreteMat);
            Material tileWall = Pbr(p?.tilesWhite, IWall), tileFloor = Pbr(p?.tilesTerrazzo, IFloor), fabric = Pbr(p?.upholstery, Fabric(3));
            Material linen = Pbr(p?.linen, Pbr(p?.paintWhite, _lib.paint)), ceramic = Pbr(p?.ceramic, _lib.paint), mirror = Pbr(p?.mirror, _lib.darkGlass);
            Material curtain = Pbr(p?.curtain, fabric), blanket = Pbr(p?.blanket, fabric);
            Material chrome = Pbr(p?.chrome, DarkMetal), steel = Pbr(p?.brushedSteel, DarkMetal), black = Pbr(p?.blackMetal, DarkMetal);
            Material glass = Pbr(p?.windowGlass, _lib.darkGlass), rug = Pbr(p?.carpet, Fabric(1));
            Color warm = new Color(1f, 0.79f, 0.6f), neutral = new Color(1f, 0.92f, 0.82f), cool = new Color(0.92f, 0.96f, 1f);
            void Col(Vector3 c, Vector3 s) => cols.Add(new Bounds(c, s));
            void Lamp(float lx, float y, float lz, Color c, float i, float r, string n) => AddPointLight(t.P(lx, y0 + y, lz), c, i, r, n, 12.5f + IR() * 0.4f);
            void Glow(Vector3 c, Vector3 size, Material m) => b.AddBox(c, size, 0f, m, m, m, Vector2.one, Vector2.zero);
            void Downlight(float lx, float lz) => Glow(t.P(lx, y0 + h - 0.008f, lz), new Vector3(0.14f, 0.012f, 0.14f), _lib.lampWarm);

            // ---------------- corridor ----------------
            var corridorFront = new List<Hole> { new Hole(t.P(0, 0, 8.6f), 1.1f, 0f, 2.2f) };
            RoomBox(b, cols, t, -0.9f, 8.6f, 0.9f, 10.8f, y0, 2.9f, Pbr(p?.carpet, IFloor), 2f, Pbr(p?.plasterOld, IWall), 2.5f,
                Pbr(p?.ceilingPaint, ICeil), 2f, Holes(front: corridorFront), new[] { false, false, true, false });
            volumes.Add(("Corridor", BoundsOf(t, -0.9f, 8.6f, 0.9f, 10.8f, y0, 2.9f)));
            AddPointLight(t.P(0, y0 + 2.3f, 9.7f), warm, 3f, 3.5f, "Corridor Light", 10.5f);
            Downlight(0f, 9.7f);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(s * 0.61f, y0 + 1.1f, 8.5f), new Vector3(0.12f, 2.2f, 0.24f), steel);
            b.AddBox(t.P(0, y0 + 2.26f, 8.5f), new Vector3(1.34f, 0.12f, 0.24f), 0f, steel, steel, steel, Vector2.one, Vector2.zero);
            GlyphRow(3, _trng);   // (kept: the tower's other signs draw after it)
            // The apartment's number over the door (the concierge in the lobby tells you which one is yours).
            string unit = Districts.ApartmentClerk.UnitFor(apartmentFloor);
            float uh = 0.16f, uw = CitySegmentText.Width(unit, uh);
            b.AddBox(t.P(0, y0 + 2.5f, 8.62f), new Vector3(uw + 0.12f, uh + 0.1f, 0.02f), steel);
            CitySegmentText.Build(b, DarkMetal, t.P(uw * 0.5f, y0 + 2.5f - uh * 0.5f, 8.635f), Vector3.left, Vector3.up, uh, unit);

            // ---------------- apartment shell ----------------
            var window = new List<Hole> { new Hole(t.P(0, 0, 0.4f), 13.2f, 0.8f, 2.9f) };
            var door = new List<Hole> { new Hole(t.P(0, 0, 8.4f), 1.1f, 0f, 2.2f) };
            var ceil = Pbr(p?.ceilingPaint, plaster);
            RoomBox(b, cols, t, -7f, 0.4f, 7f, 8.4f, y0, h, Pbr(p?.woodFloor, IFloor), 2.2f, plaster, 2.5f, ceil, 2f, Holes(front: window, back: door));
            volumes.Add(("Apartment", BoundsOf(t, -7f, 0.4f, 7f, 8.4f, y0, h)));
            for (float x = -6.6f; x <= 6.61f; x += 3.3f) b.AddBox(t.P(x, y0 + 1.85f, 0.22f), new Vector3(0.07f, 2.1f, 0.1f), black);
            b.AddBox(t.P(0, y0 + 2.35f, 0.22f), new Vector3(13.2f, 0.06f, 0.1f), black);
            AddPanel(b, glass, t.P(0, y0 + 1.85f, 0.2f), Vector3.back, 13.2f, 2.1f, Vector2.zero, Vector2.one);
            Col(t.P(0, y0 + 1.85f, 0.22f), new Vector3(13.2f, 2.1f, 0.1f));
            // Curtains gathered at both ends of the window (folded fabric hanging from the track)
            Curtain(b, t, -6.97f, -6.12f, 0.56f, y0 + 0.015f, h - 0.05f, 8, 0.07f, curtain);
            Curtain(b, t, 6.12f, 6.97f, 0.56f, y0 + 0.015f, h - 0.05f, 8, 0.07f, curtain);
            Box6(b, t.P(0, y0 + h - 0.02f, 0.56f), new Vector3(13.9f, 0.03f, 0.05f), black);   // curtain track
            // Skirting boards (painted) along the walls of the main room
            void Skirt(float lx0, float lz0, float lx1, float lz1)
            {
                var a = t.P(lx0, y0 + 0.045f, lz0); var c = t.P(lx1, y0 + 0.045f, lz1);
                b.AddBox((a + c) * 0.5f, new Vector3(Mathf.Max(0.014f, Mathf.Abs(c.x - a.x)), 0.09f, Mathf.Max(0.014f, Mathf.Abs(c.z - a.z))), ceil);
            }
            Skirt(-7f, 0.407f, 7f, 0.407f);                          // under the window
            Skirt(-6.993f, 0.4f, -6.993f, 8.4f);                     // left wall
            Skirt(6.993f, 0.4f, 6.993f, 5.2f);                       // right wall (bedroom)
            Skirt(-7f, 8.393f, -0.62f, 8.393f); Skirt(0.62f, 8.393f, 3.4f, 8.393f);   // back wall, either side of the door
            Skirt(3.393f, 5.2f, 3.393f, 6.33f); Skirt(3.393f, 7.27f, 3.393f, 8.4f);   // bathroom wall, either side of its door
            Skirt(3.4f, 5.193f, 7f, 5.193f);                         // behind the bed
            Skirt(3.393f, 2.7f, 3.393f, 5.2f); Skirt(3.527f, 2.7f, 3.527f, 5.2f); Skirt(3.4f, 2.693f, 3.52f, 2.693f);   // partition

            // ---------------- bathroom (enclosed, back-right) ----------------
            const float bx0 = 3.4f, bz0 = 5.2f, wt = 0.12f;
            float doorZ = 6.8f, doorW = 0.9f, doorH = 2.1f;
            RoomBox(b, cols, t, bx0 + wt, bz0 + wt, 6.98f, 8.38f, y0 + 0.005f, h - 0.015f, tileFloor, 1.2f, tileWall, 1.0f, ceil, 2f,
                Holes(left: new List<Hole> { new Hole(t.P(bx0 + wt, 0, doorZ), doorW, 0f, doorH) }));
            volumes.Add(("Bathroom", BoundsOf(t, bx0 + wt, bz0 + wt, 6.98f, 8.38f, y0, h)));
            // Outer (plaster) faces of the bathroom walls
            WallWithHoles(b, cols, plaster, t.P(bx0, y0, 8.4f), Vector3.back, 8.4f - bz0, y0, h,
                new List<Hole> { new Hole(t.P(bx0, 0, doorZ), doorW, 0f, doorH) }, Vector3.right, wt, 2.5f, Vector2.zero, true);
            WallWithHoles(b, cols, plaster, t.P(bx0, y0, bz0), Vector3.right, 7f - bx0, y0, h, null, Vector3.forward, wt, 2.5f, Vector2.zero, true);
            // Door casing (closes the wall cavity)
            for (int s = -1; s <= 1; s += 2)
                b.AddBox(t.P(bx0 + wt * 0.5f, y0 + doorH * 0.5f, doorZ + s * (doorW * 0.5f + 0.02f)), new Vector3(wt + 0.03f, doorH, 0.04f), oak);
            b.AddBox(t.P(bx0 + wt * 0.5f, y0 + doorH + 0.02f, doorZ), new Vector3(wt + 0.03f, 0.04f, doorW + 0.08f), 0f, oak, oak, oak, Vector2.one, Vector2.zero);
            // Floating vanity, marble top, basin, faucet, mirror with light bar
            float vx = 4.45f, vz = 8.13f;
            Box6(b, t.P(vx, y0 + 0.5f, vz), new Vector3(1.1f, 0.62f, 0.48f), oak);
            b.AddBox(t.P(vx, y0 + 0.83f, vz - 0.01f), new Vector3(1.14f, 0.04f, 0.52f), marble);
            b.AddBox(t.P(vx, y0 + 0.88f, vz - 0.03f), new Vector3(0.5f, 0.07f, 0.36f), ceramic);
            b.AddBox(t.P(vx, y0 + 1.0f, vz + 0.17f), new Vector3(0.035f, 0.26f, 0.035f), chrome);
            b.AddBox(t.P(vx, y0 + 1.11f, vz + 0.08f), new Vector3(0.03f, 0.03f, 0.18f), chrome);
            b.AddBox(t.P(vx, y0 + 1.55f, 8.37f), new Vector3(0.98f, 0.84f, 0.015f), black);
            AddPanel(b, mirror, t.P(vx, y0 + 1.55f, 8.36f), Vector3.back, 0.94f, 0.8f, Vector2.zero, Vector2.one);
            Glow(t.P(vx, y0 + 2.04f, 8.33f), new Vector3(0.8f, 0.035f, 0.05f), _lib.lampCool);
            Col(t.P(vx, y0 + 0.45f, vz), new Vector3(1.14f, 0.9f, 0.52f));
            // Toilet against the right wall, facing the room
            float tx = 6.98f, tz = 6.2f;
            b.AddBox(t.P(tx - 0.1f, y0 + 0.62f, tz), new Vector3(0.2f, 0.44f, 0.44f), ceramic);
            b.AddBox(t.P(tx - 0.1f, y0 + 0.85f, tz), new Vector3(0.22f, 0.03f, 0.46f), ceramic);
            b.AddBox(t.P(tx - 0.1f, y0 + 0.875f, tz), new Vector3(0.06f, 0.01f, 0.1f), chrome);
            b.AddPrism(t.P(tx - 0.42f, y0, tz), 0.15f, 0.32f, 20, ceramic, ceramic, Vector2.one, Vector2.zero);
            b.AddPrism(t.P(tx - 0.44f, y0 + 0.3f, tz), 0.22f, 0.1f, 24, ceramic, ceramic, Vector2.one, Vector2.zero);
            b.AddPrism(t.P(tx - 0.44f, y0 + 0.4f, tz), 0.225f, 0.025f, 24, linen, linen, Vector2.one, Vector2.zero);
            Col(t.P(tx - 0.33f, y0 + 0.43f, tz), new Vector3(0.66f, 0.86f, 0.48f));
            // Walk-in shower: tray, glass screens, rain head, mixer, drain
            float sx0 = 5.6f, sz0 = 6.95f;
            float scx = (sx0 + 6.98f) * 0.5f, scz = (sz0 + 8.38f) * 0.5f;
            b.AddBox(t.P(scx, y0 + 0.03f, scz), new Vector3(6.98f - sx0, 0.06f, 8.38f - sz0), ceramic);
            b.AddPrism(t.P(scx, y0 + 0.061f, scz), 0.05f, 0.003f, 12, black, black, Vector2.one, Vector2.zero);
            AddPanel(b, glass, t.P(scx + 0.3f, y0 + 1.08f, sz0), Vector3.back, 6.98f - sx0 - 0.6f, 2.0f, Vector2.zero, Vector2.one);
            AddPanel(b, glass, t.P(sx0, y0 + 1.08f, (sz0 + 8.38f) * 0.5f + 0.25f), Vector3.left, 8.38f - sz0 - 0.5f, 2.0f, Vector2.zero, Vector2.one);
            b.AddBox(t.P(scx + 0.3f, y0 + 2.09f, sz0), new Vector3(6.98f - sx0 - 0.6f, 0.02f, 0.02f), chrome);
            b.AddBox(t.P(sx0, y0 + 2.09f, (sz0 + 8.38f) * 0.5f + 0.25f), new Vector3(0.02f, 0.02f, 8.38f - sz0 - 0.5f), chrome);
            Col(t.P(scx + 0.3f, y0 + 1.08f, sz0), new Vector3(6.98f - sx0 - 0.6f, 2f, 0.04f));
            Col(t.P(sx0, y0 + 1.08f, (sz0 + 8.38f) * 0.5f + 0.25f), new Vector3(0.04f, 2f, 8.38f - sz0 - 0.5f));
            b.AddBox(t.P(scx, y0 + 1.55f, 8.36f), new Vector3(0.03f, 0.95f, 0.03f), chrome);
            b.AddBox(t.P(scx, y0 + 2.03f, 8.22f), new Vector3(0.03f, 0.03f, 0.28f), chrome);
            b.AddPrism(t.P(scx, y0 + 2.0f, 8.1f), 0.13f, 0.02f, 20, chrome, chrome, Vector2.one, Vector2.zero);
            b.AddBox(t.P(scx, y0 + 1.1f, 8.36f), new Vector3(0.16f, 0.16f, 0.03f), chrome);
            // Towel rail + towel, bath mat
            b.AddBox(t.P(4.9f, y0 + 1.25f, bz0 + wt + 0.05f), new Vector3(0.6f, 0.02f, 0.02f), chrome);
            Box6(b, t.P(4.9f, y0 + 0.98f, bz0 + wt + 0.07f), new Vector3(0.5f, 0.55f, 0.04f), blanket);
            b.AddBox(t.P(5.2f, y0 + 0.006f, 7.35f), new Vector3(0.55f, 0.012f, 0.8f), linen);
            Downlight(4.6f, 6.4f); Downlight(5.9f, 6.4f); Downlight(scx, scz);
            Lamp(5.1f, 2.6f, 6.8f, cool, 4.5f, 4f, "Bathroom Light");
            Lamp(vx, 1.9f, 7.85f, cool, 1.2f, 2f, "Mirror Light");

            // ---------------- bedroom nook (front-right) ----------------
            b.AddBox(t.P(bx0 + wt * 0.5f, y0 + h * 0.5f, (2.7f + bz0) * 0.5f), new Vector3(wt, h, bz0 - 2.7f), 0f, plaster, null, null, new Vector2(2.5f, 2.5f), Vector2.zero);
            Col(t.P(bx0 + wt * 0.5f, y0 + h * 0.5f, (2.7f + bz0) * 0.5f), new Vector3(wt, h, bz0 - 2.7f));
            float bedX = 5.25f, bedZ = 4.12f;
            b.AddBox(t.P(bedX, y0 + 0.15f, bedZ), new Vector3(1.72f, 0.3f, 2.1f), oak);
            b.AddBox(t.P(bedX, y0 + 0.41f, bedZ - 0.02f), new Vector3(1.62f, 0.22f, 2.0f), linen);
            b.AddBox(t.P(bedX, y0 + 0.54f, bedZ - 0.3f), new Vector3(1.68f, 0.07f, 1.48f), blanket);                // duvet
            for (int s = -1; s <= 1; s += 2)
                b.AddBox(t.P(bedX + s * 0.83f, y0 + 0.43f, bedZ - 0.3f), new Vector3(0.025f, 0.2f, 1.48f), blanket);  // hanging over the sides
            b.AddBox(t.P(bedX, y0 + 0.43f, bedZ - 1.045f), new Vector3(1.685f, 0.2f, 0.025f), blanket);              // ...and the foot
            b.AddBox(t.P(bedX, y0 + 0.58f, bedZ + 0.4f), new Vector3(1.68f, 0.05f, 0.22f), linen);                 // folded-back sheet
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(bedX + s * 0.4f, y0 + 0.6f, bedZ + 0.76f), new Vector3(0.62f, 0.14f, 0.38f), linen);
            b.AddBox(t.P(bedX, y0 + 0.78f, bz0 - 0.04f), new Vector3(1.8f, 0.95f, 0.07f), fabric);
            Col(t.P(bedX, y0 + 0.3f, bedZ), new Vector3(1.72f, 0.6f, 2.1f));
            b.AddBox(t.P(bedX, y0 + 0.006f, bedZ - 0.6f), new Vector3(2.4f, 0.012f, 1.9f), rug);
            for (int s = -1; s <= 1; s += 2)
            {
                b.AddBox(t.P(bedX + s * 1.15f, y0 + 1.32f, bz0 - 0.04f), new Vector3(0.14f, 0.2f, 0.07f), _lib.lampWarm);
                Lamp(bedX + s * 1.15f, 1.25f, bz0 - 0.3f, warm, 0.9f, 2.4f, "Reading Light");
            }
            // Wardrobe against the right wall
            float wz = 1.5f;
            b.AddBox(t.P(6.68f, y0 + 1.15f, wz), new Vector3(0.6f, 2.3f, 1.9f), oak);
            b.AddBox(t.P(6.375f, y0 + 1.15f, wz), new Vector3(0.012f, 2.2f, 0.012f), black);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(6.37f, y0 + 1.1f, wz + s * 0.08f), new Vector3(0.02f, 0.35f, 0.02f), steel);
            Col(t.P(6.68f, y0 + 1.15f, wz), new Vector3(0.6f, 2.3f, 1.9f));
            Downlight(bedX, 2.2f); Downlight(bedX, 3.6f);
            Lamp(bedX, 2.6f, 2.6f, warm, 3f, 5f, "Bedroom Light");

            // ---------------- kitchen (back-left) ----------------
            // Fridge-freezer: two doors with a gap between them, long handles, ventilation grille at the bottom.
            b.AddBox(t.P(-6.55f, y0 + 0.975f, 8.0f), new Vector3(0.8f, 1.95f, 0.72f), steel);                       // fridge
            b.AddBox(t.P(-6.55f, y0 + 1.22f, 7.638f), new Vector3(0.79f, 0.008f, 0.006f), black);                    // door gap
            b.AddBox(t.P(-6.55f, y0 + 0.055f, 7.637f), new Vector3(0.7f, 0.07f, 0.006f), black);                     // grille
            foreach (var (hy0, hy1) in new[] { (0.62f, 1.16f), (1.3f, 1.75f) })
            {
                b.AddBox(t.P(-6.2f, y0 + (hy0 + hy1) * 0.5f, 7.6f), new Vector3(0.022f, hy1 - hy0, 0.022f), chrome);
                for (int e = 0; e < 2; e++) b.AddBox(t.P(-6.2f, y0 + (e == 0 ? hy0 + 0.02f : hy1 - 0.02f), 7.623f), new Vector3(0.018f, 0.018f, 0.03f), chrome);
            }
            Col(t.P(-6.55f, y0 + 0.975f, 8.0f), new Vector3(0.8f, 1.95f, 0.72f));
            float kx0 = -6.12f, kx1 = -2.2f, kc = (kx0 + kx1) * 0.5f, kw = kx1 - kx0;
            // Sink cut-out in the worktop: x kx0s..kx1s, z kz0s..kz1s (the bowl hangs below; the cabinet under it is lower).
            const float kx0s = -5.27f, kx1s = -4.73f, kz0s = 7.86f, kz1s = 8.24f, bowl = 0.19f, topY = 0.905f;
            b.AddBox(t.P(kc, y0 + 0.05f, 8.12f), new Vector3(kw, 0.1f, 0.5f), black);                                // plinth
            b.AddBox(t.P((kx0 + kx0s) * 0.5f, y0 + 0.48f, 8.08f), new Vector3(kx0s - kx0, 0.76f, 0.6f), oak);          // base cabinets
            b.AddBox(t.P((kx1s + kx1) * 0.5f, y0 + 0.48f, 8.08f), new Vector3(kx1 - kx1s, 0.76f, 0.6f), oak);
            float under = topY - bowl - 0.02f;
            b.AddBox(t.P((kx0s + kx1s) * 0.5f, y0 + (0.1f + under) * 0.5f, 8.08f), new Vector3(kx1s - kx0s, under - 0.1f, 0.6f), oak);
            b.AddBox(t.P((kx0s + kx1s) * 0.5f, y0 + (under + 0.865f) * 0.5f, 7.79f), new Vector3(kx1s - kx0s, 0.865f - under, 0.02f), oak);   // fascia
            for (float x = kx0 + 0.6f; x < kx1 - 0.1f; x += 0.6f) b.AddBox(t.P(x, y0 + 0.48f, 7.775f), new Vector3(0.008f, 0.72f, 0.008f), black);
            for (float x = kx0 + 0.3f; x < kx1; x += 0.6f) b.AddBox(t.P(x, y0 + 0.78f, 7.77f), new Vector3(0.3f, 0.015f, 0.02f), steel);
            // Worktop in four pieces around the sink.
            void Top(float x0, float z0, float x1, float z1) => b.AddBox(t.P((x0 + x1) * 0.5f, y0 + 0.885f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.04f, z1 - z0), marble);
            Top(kx0 - 0.02f, 7.75f, kx0s, 8.39f);
            Top(kx1s, 7.75f, kx1 + 0.02f, 8.39f);
            Top(kx0s, 7.75f, kx1s, kz0s);
            Top(kx0s, kz1s, kx1s, 8.39f);
            // Stainless bowl: floor, four walls, drain.
            Box6(b, t.P((kx0s + kx1s) * 0.5f, y0 + topY - bowl, (kz0s + kz1s) * 0.5f), new Vector3(kx1s - kx0s, 0.008f, kz1s - kz0s), steel);
            Box6(b, t.P(kx0s + 0.004f, y0 + topY - bowl * 0.5f, (kz0s + kz1s) * 0.5f), new Vector3(0.008f, bowl, kz1s - kz0s), steel);
            Box6(b, t.P(kx1s - 0.004f, y0 + topY - bowl * 0.5f, (kz0s + kz1s) * 0.5f), new Vector3(0.008f, bowl, kz1s - kz0s), steel);
            Box6(b, t.P((kx0s + kx1s) * 0.5f, y0 + topY - bowl * 0.5f, kz0s + 0.004f), new Vector3(kx1s - kx0s, bowl, 0.008f), steel);
            Box6(b, t.P((kx0s + kx1s) * 0.5f, y0 + topY - bowl * 0.5f, kz1s - 0.004f), new Vector3(kx1s - kx0s, bowl, 0.008f), steel);
            b.AddPrism(t.P((kx0s + kx1s) * 0.5f, y0 + topY - bowl + 0.004f, (kz0s + kz1s) * 0.5f), 0.04f, 0.002f, 16, black, black, Vector2.one, Vector2.zero);
            b.AddBox(t.P(-5.0f, y0 + 1.07f, 8.3f), new Vector3(0.03f, 0.32f, 0.03f), chrome);
            b.AddBox(t.P(-5.0f, y0 + 1.22f, 8.19f), new Vector3(0.03f, 0.03f, 0.22f), chrome);
            // Induction hob: black glass with four rings.
            b.AddBox(t.P(-3.2f, y0 + 0.91f, 8.05f), new Vector3(0.6f, 0.01f, 0.5f), black);                          // cooktop
            for (int rx = -1; rx <= 1; rx += 2)
                for (int rz = -1; rz <= 1; rz += 2)
                {
                    var rc = t.P(-3.2f + rx * 0.14f, y0 + 0.9151f, 8.05f + rz * 0.11f);
                    float rr = rz > 0 ? 0.085f : 0.07f;
                    b.AddPrism(rc, rr, 0.0008f, 28, steel, steel, Vector2.one, Vector2.zero);
                    b.AddPrism(rc + Vector3.up * 0.0009f, rr - 0.006f, 0.0006f, 28, black, black, Vector2.one, Vector2.zero);
                }
            Box6(b, t.P(-3.2f, y0 + 1.95f, 8.15f), new Vector3(0.72f, 0.18f, 0.48f), steel);                         // range hood
            b.AddBox(t.P(-3.2f, y0 + 2.5f, 8.25f), new Vector3(0.3f, 0.92f, 0.28f), steel);
            AddPanel(b, tileWall, t.P(kc, y0 + 1.2f, 8.375f), Vector3.back, kw, 0.6f, Vector2.zero, new Vector2(kw / 1.0f, 0.6f));
            Box6(b, t.P(-4.86f, y0 + 1.85f, 8.2f), new Vector3(2.52f, 0.7f, 0.36f), oak);                            // wall cabinets
            for (int k = 1; k < 4; k++) b.AddBox(t.P(-6.12f + k * 0.63f, y0 + 1.85f, 8.018f), new Vector3(0.006f, 0.68f, 0.006f), black);
            for (int k = 0; k < 4; k++) b.AddBox(t.P(-6.12f + k * 0.63f + (k % 2 == 0 ? 0.58f : 0.05f), y0 + 1.56f, 8.01f), new Vector3(0.012f, 0.1f, 0.018f), black);
            Glow(t.P(-4.86f, y0 + 1.493f, 8.1f), new Vector3(2.4f, 0.012f, 0.03f), _lib.lampWarm);              // under-cabinet LED
            Col(t.P(kc, y0 + 0.45f, 8.08f), new Vector3(kw, 0.9f, 0.64f));
            Lamp(-4.86f, 1.3f, 7.95f, warm, 1.6f, 2.6f, "Under-cabinet");
            // Island with marble top
            b.AddBox(t.P(-4.2f, y0 + 0.45f, 5.95f), new Vector3(1.9f, 0.9f, 0.62f), oak);
            b.AddBox(t.P(-4.2f, y0 + 0.92f, 5.82f), new Vector3(2.0f, 0.04f, 0.95f), marble);
            Col(t.P(-4.2f, y0 + 0.47f, 5.9f), new Vector3(2.0f, 0.94f, 0.8f));
            Downlight(-4.9f, 7.2f); Downlight(-3.5f, 7.2f);
            Lamp(-4.2f, 2.3f, 6.2f, warm, 4f, 5.5f, "Kitchen Light");

            // ---------------- living area (front-left) ----------------
            float tvz = 2.4f;
            b.AddBox(t.P(-6.97f, y0 + 1.45f, tvz), new Vector3(0.04f, 0.92f, 1.62f), black);                        // wall TV
            var ad = AdCell(_trng);
            AddPanel(b, _lib.billboards[0], t.P(-6.945f, y0 + 1.45f, tvz), Vector3.right, 1.56f, 0.86f, ad.min, ad.max);
            Lamp(-6.3f, 1.4f, tvz, new Color(0.6f, 0.72f, 1f), 0.9f, 3.2f, "TV Glow");
            // Sofa facing the TV: base, seat + back cushions, arms, legs
            float sx = -3.1f;
            b.AddBox(t.P(sx, y0 + 0.25f, tvz), new Vector3(0.95f, 0.3f, 2.4f), fabric);
            for (int k = -1; k <= 1; k++)
            {
                b.AddBox(t.P(sx - 0.08f, y0 + 0.47f, tvz + k * 0.74f), new Vector3(0.78f, 0.14f, 0.72f), fabric);
                b.AddBox(t.P(sx + 0.24f, y0 + 0.74f, tvz + k * 0.74f), new Vector3(0.16f, 0.42f, 0.7f), fabric);
            }
            b.AddBox(t.P(sx + 0.38f, y0 + 0.62f, tvz), new Vector3(0.2f, 0.5f, 2.3f), fabric);
            for (int s = -1; s <= 1; s += 2)
            {
                b.AddBox(t.P(sx, y0 + 0.42f, tvz + s * 1.12f), new Vector3(0.95f, 0.42f, 0.16f), fabric);
                for (int s2 = -1; s2 <= 1; s2 += 2) b.AddBox(t.P(sx + s2 * 0.4f, y0 + 0.05f, tvz + s * 1.1f), new Vector3(0.05f, 0.1f, 0.05f), black);
            }
            Col(t.P(sx, y0 + 0.42f, tvz), new Vector3(0.95f, 0.85f, 2.4f));
            b.AddBox(t.P(-5.0f, y0 + 0.006f, tvz), new Vector3(2.6f, 0.012f, 2.1f), rug);
            // Floor lamp beside the sofa, by the window (out of the way between the living area and the kitchen):
            // round base, pole, fabric drum shade glowing from inside, diffuser underneath.
            float flx = -2.5f, flz = 0.86f;
            b.AddPrism(t.P(flx, y0, flz), 0.16f, 0.025f, 28, black, black, Vector2.one, Vector2.zero);
            b.AddPrism(t.P(flx, y0 + 0.025f, flz), 0.012f, 1.32f, 10, black, black, Vector2.one, Vector2.zero);
            b.AddPrism(t.P(flx, y0 + 1.28f, flz), 0.215f, 0.3f, 40, LampShade(linen), LampShade(linen), new Vector2(1f, 1f), Vector2.zero);
            Disc(b, LampDiffuser(), t.P(flx, y0 + 1.282f, flz), 0.21f, 40, true);
            Lamp(flx, 1.43f, flz, warm, 1.6f, 3.5f, "Floor Lamp");
            Downlight(-4.6f, 1.6f); Downlight(-4.6f, 3.2f);
            Lamp(-4.4f, 2.5f, 2.4f, warm, 3.8f, 6f, "Living Light");

            // ---------------- desk at the window (front-centre) ----------------
            float dx = 1.3f, dz = 0.95f;
            b.AddBox(t.P(dx, y0 + 0.74f, dz), new Vector3(1.4f, 0.035f, 0.7f), oak);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(dx + s * 0.66f, y0 + 0.36f, dz), new Vector3(0.04f, 0.72f, 0.65f), black);
            Col(t.P(dx, y0 + 0.38f, dz), new Vector3(1.4f, 0.76f, 0.7f));
            // Office chair
            float cz = 1.72f;
            for (int k = 0; k < 2; k++) b.AddBox(t.P(dx, y0 + 0.04f, cz), new Vector3(k == 0 ? 0.6f : 0.05f, 0.04f, k == 0 ? 0.05f : 0.6f), black);
            b.AddBox(t.P(dx, y0 + 0.25f, cz), new Vector3(0.05f, 0.4f, 0.05f), chrome);
            b.AddBox(t.P(dx, y0 + 0.48f, cz), new Vector3(0.5f, 0.08f, 0.5f), fabric);
            b.AddBox(t.P(dx, y0 + 0.88f, cz + 0.26f), new Vector3(0.48f, 0.6f, 0.06f), fabric);
            Col(t.P(dx, y0 + 0.55f, cz), new Vector3(0.6f, 1.1f, 0.6f));
            Lamp(dx + 0.6f, 1.1f, dz, warm, 1.1f, 2.4f, "Desk Lamp");

            // ---------------- entry (by the front door) ----------------
            b.AddBox(t.P(1.45f, y0 + 0.25f, 8.22f), new Vector3(1.0f, 0.5f, 0.32f), oak);                             // shoe cabinet
            b.AddBox(t.P(1.45f, y0 + 0.252f, 8.059f), new Vector3(0.006f, 0.42f, 0.004f), black);
            b.AddBox(t.P(1.45f, y0 + 0.503f, 8.22f), new Vector3(1.02f, 0.012f, 0.33f), marble);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(1.45f + s * 0.06f, y0 + 0.38f, 8.05f), new Vector3(0.012f, 0.08f, 0.018f), steel);
            Col(t.P(1.45f, y0 + 0.25f, 8.22f), new Vector3(1.0f, 0.5f, 0.32f));
            for (int k = 0; k < 4; k++) b.AddBox(t.P(1.05f + k * 0.27f, y0 + 1.75f, 8.36f), new Vector3(0.03f, 0.03f, 0.08f), black);   // coat hooks
            b.AddBox(t.P(2.6f, y0 + 1.35f, 8.385f), new Vector3(0.54f, 1.3f, 0.015f), black);
            AddPanel(b, mirror, t.P(2.6f, y0 + 1.35f, 8.375f), Vector3.back, 0.5f, 1.26f, Vector2.zero, Vector2.one);
            Downlight(0f, 7.4f); Downlight(0.9f, 4.0f); Downlight(0.9f, 2.0f);
            Lamp(0f, 2.5f, 7.3f, warm, 2.2f, 4f, "Entry Light");
            Lamp(0.6f, 2.6f, 3.6f, neutral, 2.6f, 6f, "Apartment Light");

            // ---------------- storage: gun locker beside the wardrobe, chest at the foot of the bed ----------------
            // (Districts.StorageBox makes them open; contents are saved with the game.)
            b.AddBox(t.P(6.7f, y0 + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f), steel);
            b.AddBox(t.P(6.444f, y0 + 0.95f, 2.95f), new Vector3(0.012f, 1.8f, 0.012f), black);                        // door seam
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(6.44f, y0 + 1.0f, 2.95f + s * 0.07f), new Vector3(0.02f, 0.3f, 0.02f), black);
            b.AddBox(t.P(6.443f, y0 + 1.62f, 2.95f), new Vector3(0.01f, 0.04f, 0.6f), _lib.neon[0]);                     // status strip
            Col(t.P(6.7f, y0 + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f));
            b.AddBox(t.P(5.0f, y0 + 0.23f, 2.62f), new Vector3(1.0f, 0.46f, 0.45f), oak);
            b.AddBox(t.P(5.0f, y0 + 0.475f, 2.62f), new Vector3(1.04f, 0.03f, 0.49f), black);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(5.0f + s * 0.53f, y0 + 0.3f, 2.62f), new Vector3(0.03f, 0.06f, 0.2f), steel);
            Col(t.P(5.0f, y0 + 0.24f, 2.62f), new Vector3(1.0f, 0.48f, 0.45f));
        }

        void BuildRoofHut(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, List<(string, Bounds)> volumes)
        {
            var p = Props;
            float y0 = t.RoofY, h = 3.0f;
            var back = new List<Hole> { new Hole(t.P(0, 0, 14f), CarDoorHalf * 2f, 0f, CarDoorH) };
            var front = new List<Hole> { new Hole(t.P(0, 0, 10.8f), 1.2f, 0f, 2.3f) };
            RoomBox(b, cols, t, -2.6f, 10.8f, 2.6f, 14f, y0, h, Pbr(p?.diamondPlate, IFloor), 1.5f, Pbr(p?.concreteDark, ConcreteMat), 2.5f,
                Pbr(p?.concreteDark, ICeil), 2f, Holes(front: front, back: back));
            volumes.Add(("Roof Exit", BoundsOf(t, -2.6f, 10.8f, 2.6f, 14f, y0, h)));
            // Exterior of the hut (outward faces) around the room + the machine room over the shaft
            var corr = Pbr(p?.corrugated, DarkMetal);
            float hh = 4.2f;
            var outFront = new List<Hole> { new Hole(t.P(0, 0, 10.6f), 1.2f, 0f, 2.3f) };
            WallWithHoles(b, null, corr, t.P(-2.8f, y0, 10.6f), Vector3.right, 5.6f, y0, hh, outFront, Vector3.forward, 0.2f, 2f, Vector2.zero, false);
            WallWithHoles(b, null, corr, t.P(2.8f, y0, 10.6f), Vector3.forward, 6.6f, y0, hh, null, Vector3.left, 0.2f, 2f, Vector2.zero, false);
            WallWithHoles(b, null, corr, t.P(2.8f, y0, 17.2f), Vector3.left, 5.6f, y0, hh, null, Vector3.back, 0.2f, 2f, Vector2.zero, false);
            WallWithHoles(b, null, corr, t.P(-2.8f, y0, 17.2f), Vector3.back, 6.6f, y0, hh, null, Vector3.right, 0.2f, 2f, Vector2.zero, false);
            var a = t.P(-2.8f, y0 + hh, 10.6f); var c = t.P(2.8f, y0 + hh, 17.2f);
            FloorQuad(b, Pbr(p?.blackMetal, DarkMetal), a.x, a.z, c.x, c.z, y0 + hh, 2f);
            cols.Add(new Bounds(t.P(-2.7f, y0 + hh * 0.5f, 13.9f), new Vector3(0.2f, hh, 6.6f)));
            cols.Add(new Bounds(t.P(2.7f, y0 + hh * 0.5f, 13.9f), new Vector3(0.2f, hh, 6.6f)));
            cols.Add(new Bounds(t.P(0, y0 + hh * 0.5f, 17.1f), new Vector3(5.6f, hh, 0.2f)));
            // Door frame (closes the wall cavity) + lamp above the door
            b.AddBox(t.P(0, y0 + 2.38f, 10.7f), new Vector3(1.5f, 0.16f, 0.32f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
            for (int s = -1; s <= 1; s += 2) b.AddBox(t.P(s * 0.66f, y0 + 1.15f, 10.7f), new Vector3(0.12f, 2.3f, 0.32f), DarkMetal);
            Box6(b, t.P(0, y0 + 2.75f, 10.5f), new Vector3(0.5f, 0.1f, 0.12f), _lib.lampWarm);
            AddPointLight(t.P(0, y0 + 2.6f, 9.8f), new Color(1f, 0.75f, 0.5f), 6f, 8f, "Roof Door Light", 12f);
            AddPointLight(t.P(0, y0 + 2.5f, 12.4f), new Color(0.9f, 0.93f, 1f), 3f, 3.6f, "Roof Exit Light", 12f);
        }

        void RoofDeck(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, Material gravel, Material parapetMat)
        {
            float y = t.RoofY, W = t.W, D = t.D;
            // Deck surface: four rectangles around the shaft opening.
            var x0 = t.P(-W * 0.5f, y, 0).x; var x1 = t.P(W * 0.5f, y, 0).x;
            var z0 = t.z0; var z1 = t.z0 + D;
            float sx0 = t.cx - ShaftX - ShaftWall, sx1 = t.cx + ShaftX + ShaftWall, sz0 = t.z0 + ShaftZ0 - ShaftWall, sz1 = t.z0 + ShaftZ1 + ShaftWall;
            var rects = new[]
            {
                Rect.MinMaxRect(x0, z0, x1, sz0), Rect.MinMaxRect(x0, sz1, x1, z1),
                Rect.MinMaxRect(x0, sz0, sx0, sz1), Rect.MinMaxRect(sx1, sz0, x1, sz1),
            };
            foreach (var r in rects)
            {
                FloorQuad(b, gravel, r.xMin, r.yMin, r.xMax, r.yMax, y, 2.5f);
                cols.Add(new Bounds(new Vector3(r.center.x, y - 0.15f, r.center.y), new Vector3(r.width, 0.3f, r.height)));
            }
            // Parapet
            float ph = 1.1f, pt = 0.3f;
            b.AddBox(t.P(0, y + ph * 0.5f, pt * 0.5f), new Vector3(W, ph, pt), parapetMat);
            b.AddBox(t.P(0, y + ph * 0.5f, D - pt * 0.5f), new Vector3(W, ph, pt), parapetMat);
            b.AddBox(t.P(-W * 0.5f + pt * 0.5f, y + ph * 0.5f, D * 0.5f), new Vector3(pt, ph, D - 2 * pt), parapetMat);
            b.AddBox(t.P(W * 0.5f - pt * 0.5f, y + ph * 0.5f, D * 0.5f), new Vector3(pt, ph, D - 2 * pt), parapetMat);
            cols.Add(new Bounds(t.P(0, y + ph * 0.5f, pt * 0.5f), new Vector3(W, ph, pt)));
            cols.Add(new Bounds(t.P(0, y + ph * 0.5f, D - pt * 0.5f), new Vector3(W, ph, pt)));
            cols.Add(new Bounds(t.P(-W * 0.5f + pt * 0.5f, y + ph * 0.5f, D * 0.5f), new Vector3(pt, ph, D)));
            cols.Add(new Bounds(t.P(W * 0.5f - pt * 0.5f, y + ph * 0.5f, D * 0.5f), new Vector3(pt, ph, D)));
            b.AddBox(t.P(0, y + ph + 0.06f, pt * 0.5f), new Vector3(W, 0.06f, 0.06f), _lib.neon[1]);
            // Water tank + antenna with aviation light
            b.AddPrism(t.P(-9f, y, 18f), 1.8f, 0.6f, 12, DarkMetal, DarkMetal, new Vector2(4, 4), Vector2.zero);
            b.AddPrism(t.P(-9f, y + 0.6f, 18f), 1.6f, 3.2f, 16, Pbr(Props?.rustyMetal, DarkMetal), DarkMetal, new Vector2(4f, 4f), Vector2.zero);
            cols.Add(new Bounds(t.P(-9f, y + 1.9f, 18f), new Vector3(3.2f, 3.8f, 3.2f)));
            b.AddBox(t.P(9f, y + 7f, 19f), new Vector3(0.25f, 14f, 0.25f), DarkMetal);
            b.AddBox(t.P(9f, y + 14.3f, 19f), new Vector3(0.6f, 0.6f, 0.6f), _lib.blinkRed[0]);
        }

        // =====================================================================================
        //  Elevator assembly
        // =====================================================================================

        void BuildElevator(Transform parent, TowerFrame t, int aptStop)
        {
            int n = t.StopCount;
            var ys = new float[n];
            var names = new string[n];
            for (int s = 0; s < n; s++) { ys[s] = t.StopY(s); names[s] = t.StopName(s); }
            // The shaft (riding the car) counts as indoors.
            var bounds = new Bounds(t.P(-ShaftX, t.baseY - 0.5f, ShaftZ0 - 0.4f), Vector3.zero);
            bounds.Encapsulate(t.P(ShaftX, t.RoofY + CarH + 0.5f, ShaftZ1));
            _elevator = BuildElevatorKit(parent, "Elevator", t.P(0, t.baseY, CarCenterZ), Quaternion.identity, t.baseY, ys, names,
                Mathf.Min(n - 1, aptStop + 3), 3f, bounds);
        }

        /// <summary>
        /// One elevator: the car (floor buttons, floor display, doors, light, hum and chime) and, at every stop, the
        /// landing doors, their frame, the up/down call buttons and a floor display. Built around the car's centre
        /// line <paramref name="centre"/> (y ignored) turned by <paramref name="rot"/>: local x runs across the doors,
        /// local -z points out of the doors. The landing wall you stand in front of is 1.55 m in front of the car's
        /// centre (the shaft's own walls are the caller's). Used by the apartment tower and every hotel.
        /// </summary>
        CityElevator BuildElevatorKit(Transform parent, string name, Vector3 centre, Quaternion rot, float baseY, float[] stopY, string[] stopNames,
                                      int startStop, float maxSpeed, Bounds shaftBounds)
        {
            var p = Props;
            var steel = Pbr(p?.brushedSteel, DarkMetal);
            var chrome = Pbr(p?.chrome, _lib.darkGlass);
            var floorMat = Pbr(p?.diamondPlate, DarkMetal);
            var panelMat = Pbr(p?.metalPanels, DarkMetal);
            var label = Pbr(p?.paintWhite, _lib.paint);
            int n = stopY.Length;
            float yaw = rot.eulerAngles.y;
            // Landing side, relative to the car's centre (the tower's numbers: wall face 14.0, doors 14.29, car 15.55).
            const float WallFace = -1.55f, LandDoor = LandingDoorZ - CarCenterZ, FrameZ = -1.61f;
            Vector3 W(float lx, float y, float lz) => new Vector3(centre.x, y, centre.z) + rot * new Vector3(lx, 0f, lz);
            Vector3 Dir(Vector3 local) => rot * local;

            var root = new GameObject(name);
            root.SetActive(false);   // configure before Awake runs (play mode)
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(centre.x, baseY, centre.z), rot);

            // ---------- car (local origin = floor centre) ----------
            var carGo = new GameObject(name + " Car");
            carGo.transform.SetParent(root.transform, false);
            startStop = Mathf.Clamp(startStop, 0, n - 1);
            carGo.transform.localPosition = new Vector3(0f, stopY[startStop] - baseY, 0f);
            carGo.transform.localRotation = Quaternion.identity;
            var cb = new CityMeshBuilder();
            float hw = CarHalf, dz = CarHalf;
            // floor + sill (bridges the gap to the landing)
            cb.AddBox(new Vector3(0, -0.08f, 0), new Vector3(hw * 2f, 0.16f, dz * 2f), 0f, steel, floorMat, steel, new Vector2(1.5f, 1.5f), Vector2.zero);
            // Car sill: from the car's doors to 1 cm short of the landing doors (the landing has its own threshold).
            cb.AddBox(new Vector3(0, -0.04f, -dz - 0.065f), new Vector3(CarDoorHalf * 2f + 0.1f, 0.08f, 0.13f), 0f, steel, steel, steel, Vector2.one, Vector2.zero);
            // walls (inner faces visible)
            cb.AddBox(new Vector3(0, CarH * 0.5f, dz + 0.03f), new Vector3(hw * 2f + 0.1f, CarH, 0.06f), panelMat);
            cb.AddBox(new Vector3(-hw - 0.03f, CarH * 0.5f, 0), new Vector3(0.06f, CarH, dz * 2f), panelMat);
            cb.AddBox(new Vector3(hw + 0.03f, CarH * 0.5f, 0), new Vector3(0.06f, CarH, dz * 2f), panelMat);
            float sideW = hw - CarDoorHalf;
            for (int s = -1; s <= 1; s += 2)
                cb.AddBox(new Vector3(s * (CarDoorHalf + sideW * 0.5f), CarH * 0.5f, -dz - 0.03f), new Vector3(sideW, CarH, 0.06f), steel);
            cb.AddBox(new Vector3(0, CarDoorH + (CarH - CarDoorH) * 0.5f, -dz - 0.03f), new Vector3(CarDoorHalf * 2f, CarH - CarDoorH, 0.06f), steel);
            cb.AddBox(new Vector3(0, CarH + 0.04f, 0), new Vector3(hw * 2f + 0.12f, 0.08f, dz * 2f + 0.12f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
            // ceiling light panel, mirror, handrails
            // Ceiling light: steel frame with a frosted panel (soft, not a blinding lamp material).
            cb.AddBox(new Vector3(0, CarH - 0.012f, 0), new Vector3(1.5f, 0.024f, 1.5f), 0f, steel, null, steel, Vector2.one, Vector2.zero);
            cb.AddBox(new Vector3(0, CarH - 0.026f, 0), new Vector3(1.36f, 0.006f, 1.36f), 0f, LightPanel(), null, LightPanel(), Vector2.one, Vector2.zero);
            AddPanel(cb, chrome, new Vector3(0, 1.45f, dz - 0.005f), Vector3.back, 1.8f, 1.6f, Vector2.zero, Vector2.one);
            cb.AddBox(new Vector3(0, 0.95f, dz - 0.06f), new Vector3(1.9f, 0.04f, 0.04f), chrome);
            for (int s = -1; s <= 1; s += 2) cb.AddBox(new Vector3(s * (hw - 0.06f), 0.95f, 0.1f), new Vector3(0.04f, 0.04f, 1.6f), chrome);
            // car operating panel (right wall, near the door)
            float px = hw - 0.005f, pz = -0.62f;
            cb.AddBox(new Vector3(px - 0.012f, 1.35f, pz), new Vector3(0.024f, 1.2f, 0.42f), steel);
            // Floor indicator housing above the door (the digits sit just in front of it, so they don't float on the
            // wall). Big enough for 13 cm digits you can read from the back of the car.
            cb.AddBox(new Vector3(0, CarDoorH + 0.15f, -dz + 0.006f), new Vector3(0.52f, 0.22f, 0.012f), 0f, steel, steel, steel, Vector2.one, Vector2.zero);
            cb.AddBox(new Vector3(0, CarDoorH + 0.15f, -dz + 0.009f), new Vector3(0.48f, 0.18f, 0.018f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
            var carMesh = cb.ToMesh(name + "Car", out var carMats);
            if (!saveGeneratedObjects) carMesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(carMesh);
            carGo.AddComponent<MeshFilter>().sharedMesh = carMesh;
            carGo.AddComponent<MeshRenderer>().sharedMaterials = carMats;
            void CarCol(Vector3 c, Vector3 s) { var bc = carGo.AddComponent<BoxCollider>(); bc.center = c; bc.size = s; }
            CarCol(new Vector3(0, -0.08f, -0.065f), new Vector3(hw * 2f, 0.16f, dz * 2f + 0.13f));
            CarCol(new Vector3(0, CarH * 0.5f, dz + 0.03f), new Vector3(hw * 2f, CarH, 0.08f));
            CarCol(new Vector3(-hw - 0.03f, CarH * 0.5f, 0), new Vector3(0.08f, CarH, dz * 2f));
            CarCol(new Vector3(hw + 0.03f, CarH * 0.5f, 0), new Vector3(0.08f, CarH, dz * 2f));
            for (int s = -1; s <= 1; s += 2) CarCol(new Vector3(s * (CarDoorHalf + sideW * 0.5f), CarH * 0.5f, -dz - 0.03f), new Vector3(sideW, CarH, 0.08f));
            CarCol(new Vector3(0, CarH + 0.04f, 0), new Vector3(hw * 2f, 0.1f, dz * 2f));
            carGo.AddComponent<CityMovingPlatform>();
            var carLight = new GameObject("Car Light");
            carLight.transform.SetParent(carGo.transform, false);
            carLight.transform.localPosition = new Vector3(0, CarH - 0.6f, 0);
            var cl = carLight.AddComponent<Light>();
            // Gentle: the car is small, its walls are bright metal and the ceiling panel glows too.
            cl.type = LightType.Point; cl.color = new Color(0.92f, 0.95f, 1f); cl.intensity = 1.4f; cl.range = 3.2f; cl.shadows = LightShadows.None;

            // Car doors (slide sideways in front of the car's front wall). Each panel has a black rubber leading
            // edge, so the closed doors show a clear seam down the middle.
            var rubber = Pbr(p?.rubber, DarkMetal);
            var doorMeshL = DoorPanelMesh(steel, rubber, CarDoorHalf, CarDoorH, 1, out var doorMatsL);
            var doorMeshR = DoorPanelMesh(steel, rubber, CarDoorHalf, CarDoorH, -1, out var doorMatsR);
            Transform Panel(Transform par, string pname, Vector3 localPos)
            {
                bool left = localPos.x < 0f;
                var go = new GameObject(pname);
                go.transform.SetParent(par, false);
                go.transform.localPosition = localPos;
                go.AddComponent<MeshFilter>().sharedMesh = left ? doorMeshL : doorMeshR;
                go.AddComponent<MeshRenderer>().sharedMaterials = left ? doorMatsL : doorMatsR;
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, CarDoorH * 0.5f, 0);
                bc.size = new Vector3(CarDoorHalf, CarDoorH, 0.06f);
                return go.transform;
            }
            var carDoorL = Panel(carGo.transform, "Car Door L", new Vector3(-CarDoorHalf * 0.5f, 0, -dz - 0.1f));
            var carDoorR = Panel(carGo.transform, "Car Door R", new Vector3(CarDoorHalf * 0.5f, 0, -dz - 0.1f));

            // Car display above the door (faces into the car) + button panel
            var elevator = root.AddComponent<CityElevator>();
            elevator.carDisplay = MakeDisplay(carGo.transform, new Vector3(0, CarDoorH + 0.15f, -dz + 0.0195f), Vector3.forward, 0.13f);
            // Buttons you can see from across the car / the landing: bigger faces, a glow disc and a panel light when lit.
            var carButton = ButtonMesh(0.062f);
            var hallButton = ButtonMesh(0.085f);
            var onMat = CityElevatorButton.LitMaterial;
            var offMat = CityElevatorButton.OffMaterial;
            int cols = 3;
            for (int s = 0; s < n; s++)
            {
                int row = s / cols, col = s % cols;
                var local = new Vector3(px - 0.03f, 0.9f + row * 0.115f, pz - 0.12f + col * 0.12f);
                MakeButton(carGo.transform, local, Vector3.left, carButton, offMat, onMat, elevator, CityElevatorButton.Kind.CarCall, s, stopNames[s], 0.16f);
            }
            MakeButton(carGo.transform, new Vector3(px - 0.03f, 0.78f, pz - 0.06f), Vector3.left, carButton, offMat, onMat, elevator, CityElevatorButton.Kind.Open, 0, "<>", 0.16f);
            MakeButton(carGo.transform, new Vector3(px - 0.03f, 0.78f, pz + 0.06f), Vector3.left, carButton, offMat, onMat, elevator, CityElevatorButton.Kind.Close, 0, "><", 0.16f);
            // Button labels (separate small mesh on the panel)
            var lb = new CityMeshBuilder();
            for (int s = 0; s < n; s++)
            {
                int row = s / cols, col = s % cols;
                string sname = stopNames[s];
                float lh = 0.026f;
                // viewer faces +x (looking at the right wall): right = −z... the panel faces −x, viewer right = Cross(up, +x) = −z
                var o = new Vector3(px - 0.026f, 0.9f + row * 0.115f - lh * 0.5f, pz - 0.12f + col * 0.12f + 0.035f + CitySegmentText.Width(sname, lh));
                CitySegmentText.Build(lb, label, o, Vector3.back, Vector3.up, lh, sname);
            }
            CitySegmentText.Build(lb, label, new Vector3(px - 0.026f, 0.767f, pz - 0.06f + 0.06f), Vector3.back, Vector3.up, 0.026f, "<");
            CitySegmentText.Build(lb, label, new Vector3(px - 0.026f, 0.767f, pz + 0.06f + 0.06f), Vector3.back, Vector3.up, 0.026f, ">");
            var lgo = Commit(lb, "Panel Labels", carGo.transform, Vector3.zero, false);   // vertices are already car-local
            if (lgo != null) { lgo.transform.localPosition = Vector3.zero; lgo.transform.localRotation = Quaternion.identity; }

            // ---------- landings: doors, frames, hall buttons, displays ----------
            var landL = new Transform[n]; var landR = new Transform[n];
            var hallDisplays = new CitySegmentDisplay[n];
            var landingFrame = new CityMeshBuilder();
            var outward = Dir(Vector3.back);
            var acrossR = Dir(Vector3.right);
            for (int s = 0; s < n; s++)
            {
                float y = stopY[s];
                var doorRoot = new GameObject($"Landing Doors {stopNames[s]}");
                doorRoot.transform.SetParent(root.transform, false);
                // On the shaft side of the landing wall (between the wall and the car doors), so they open into the
                // wall instead of sliding across the landing.
                doorRoot.transform.localPosition = new Vector3(0f, y - baseY, LandDoor);
                doorRoot.transform.localRotation = Quaternion.identity;
                landL[s] = Panel(doorRoot.transform, "Door L", new Vector3(-CarDoorHalf * 0.5f, 0, 0));
                landR[s] = Panel(doorRoot.transform, "Door R", new Vector3(CarDoorHalf * 0.5f, 0, 0));
                // Frame (jambs + header) on the landing side
                for (int k = -1; k <= 1; k += 2)
                    landingFrame.AddBox(W(k * (CarDoorHalf + 0.08f), y + (CarDoorH + 0.15f) * 0.5f, FrameZ), new Vector3(0.16f, CarDoorH + 0.15f, 0.12f), steel, yaw);
                landingFrame.AddBox(W(0, y + CarDoorH + 0.08f, FrameZ), new Vector3(CarDoorHalf * 2f + 0.32f, 0.16f, 0.12f), steel, yaw);
                // Floor display housing over the doors (15 cm digits: readable from the far side of a lobby).
                landingFrame.AddBox(W(0, y + CarDoorH + 0.44f, WallFace - 0.03f), new Vector3(0.62f, 0.26f, 0.05f), DarkMetal, yaw);
                // Reveal through the wall to the doors: jamb and head liners, and a threshold plate.
                float revealD = LandDoor - 0.02f - WallFace;
                for (int k = -1; k <= 1; k += 2)
                    landingFrame.AddBox(W(k * (CarDoorHalf + 0.01f), y + CarDoorH * 0.5f, WallFace + revealD * 0.5f), new Vector3(0.02f, CarDoorH, revealD), yaw, steel, steel, steel, Vector2.one, Vector2.zero);
                landingFrame.AddBox(W(0, y + CarDoorH + 0.01f, WallFace + revealD * 0.5f), new Vector3(CarDoorHalf * 2f + 0.04f, 0.02f, revealD), yaw, steel, steel, steel, Vector2.one, Vector2.zero);
                landingFrame.AddBox(W(0, y - 0.008f, (WallFace - 0.12f + LandDoor + 0.02f) * 0.5f), new Vector3(CarDoorHalf * 2f + 0.04f, 0.024f, LandDoor + 0.02f - (WallFace - 0.12f)), steel, yaw);
                hallDisplays[s] = MakeDisplay(root.transform, W(0, y + CarDoorH + 0.44f, FrameZ), outward, 0.15f);
                // Call buttons to the right of the door, on a plate at hand height.
                landingFrame.AddBox(W(1.0f, y + 1.1f, WallFace - 0.015f), new Vector3(0.24f, 0.44f, 0.03f), steel, yaw);
                if (s < n - 1) MakeButton(root.transform, W(0.98f, y + 1.21f, WallFace - 0.04f), outward, hallButton, offMat, onMat, elevator, CityElevatorButton.Kind.HallUp, s, stopNames[s], 0.26f);
                if (s > 0) MakeButton(root.transform, W(0.98f, y + 0.99f, WallFace - 0.04f), outward, hallButton, offMat, onMat, elevator, CityElevatorButton.Kind.HallDown, s, stopNames[s], 0.26f);
                if (s < n - 1) CitySegmentText.Build(landingFrame, label, W(1.045f, y + 1.185f, WallFace - 0.032f), acrossR, Vector3.up, 0.05f, "^");
                if (s > 0) CitySegmentText.Build(landingFrame, label, W(1.045f, y + 0.965f, WallFace - 0.032f), acrossR, Vector3.up, 0.05f, "v");
            }
            var frames = Commit(landingFrame, "Landing Frames", root.transform, root.transform.position);
            if (frames != null) frames.transform.rotation = Quaternion.identity;   // vertices are in world space

            // ---------- elevator settings ----------
            elevator.car = carGo.transform;
            elevator.carDoorLeft = carDoorL; elevator.carDoorRight = carDoorR;
            elevator.landingDoorLeft = landL; elevator.landingDoorRight = landR;
            elevator.hallDisplays = hallDisplays;
            elevator.stopHeights = new float[n];
            elevator.stopNames = new string[n];
            for (int s = 0; s < n; s++) { elevator.stopHeights[s] = stopY[s]; elevator.stopNames[s] = stopNames[s]; }
            elevator.startStop = startStop;
            elevator.doorSillLocal = new Vector3(0, 0, -dz - 0.25f);
            elevator.doorPanelTravel = CarDoorHalf - 0.04f;
            elevator.maxSpeed = maxSpeed;
            if (maxSpeed > 3.5f) { elevator.maxAcceleration = 1.3f; elevator.maxJerk = 2f; }
            elevator.buttons.AddRange(root.GetComponentsInChildren<CityElevatorButton>(true));
            var hum = carGo.AddComponent<AudioSource>();
            hum.clip = CityAudio.Hum(); hum.loop = true; hum.spatialBlend = 1f; hum.minDistance = 1.5f; hum.maxDistance = 25f; hum.volume = 0.05f; hum.playOnAwake = true;
            var chime = carGo.AddComponent<AudioSource>();
            chime.clip = CityAudio.Chime(); chime.loop = false; chime.spatialBlend = 0.6f; chime.minDistance = 2f; chime.maxDistance = 30f; chime.volume = 0.8f; chime.playOnAwake = false;
            elevator.humSource = hum; elevator.chimeSource = chime;

            // The shaft (riding the car) counts as indoors.
            var vg = new GameObject("Interior (Elevator Shaft)");
            vg.transform.SetParent(root.transform, false);
            var vol = vg.AddComponent<CityInteriorVolume>();
            vol.roomType = "Elevator";
            vol.bounds = shaftBounds;

            string startText = stopNames[startStop] + " ";
            elevator.carDisplay.SetText(startText);
            foreach (var d in hallDisplays) d.SetText(startText);
            root.SetActive(true);
            return elevator;
        }

        /// <summary>
        /// One sliding door panel (origin = bottom centre). <paramref name="lead"/> is the side (+1 / -1 along x) that
        /// meets the other panel: it gets a black rubber safety edge, so closed doors show a seam down the middle.
        /// Both faces have a shallow groove 4 cm in from the edges.
        /// </summary>
        Mesh DoorPanelMesh(Material face, Material edge, float width, float height, int lead, out Material[] mats)
        {
            var b = new CityMeshBuilder();
            float w = width - 0.008f, hw = w * 0.5f, rub = 0.014f, d = 0.04f;
            float x0 = -hw, x1 = hw;
            if (lead > 0) x1 -= rub; else x0 += rub;
            b.AddBox(new Vector3((x0 + x1) * 0.5f, height * 0.5f, 0), new Vector3(x1 - x0, height - 0.01f, d), 0f, face, face, face, Vector2.one, Vector2.zero);
            float rx = lead > 0 ? hw - rub * 0.5f : -hw + rub * 0.5f;
            b.AddBox(new Vector3(rx, height * 0.5f, 0), new Vector3(rub, height - 0.01f, d - 0.008f), 0f, edge, edge, edge, Vector2.one, Vector2.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (d * 0.5f + 0.0005f);
                float gx0 = x0 + 0.04f, gx1 = x1 - 0.04f, gy0 = 0.05f, gy1 = height - 0.06f;
                b.AddBox(new Vector3((gx0 + gx1) * 0.5f, gy0, z), new Vector3(gx1 - gx0, 0.003f, 0.001f), edge);
                b.AddBox(new Vector3((gx0 + gx1) * 0.5f, gy1, z), new Vector3(gx1 - gx0, 0.003f, 0.001f), edge);
                b.AddBox(new Vector3(gx0, (gy0 + gy1) * 0.5f, z), new Vector3(0.003f, gy1 - gy0, 0.001f), edge);
                b.AddBox(new Vector3(gx1, (gy0 + gy1) * 0.5f, z), new Vector3(0.003f, gy1 - gy0, 0.001f), edge);
            }
            var mesh = b.ToMesh("ElevatorDoorPanel" + (lead > 0 ? "L" : "R"), out mats);
            if (!saveGeneratedObjects) mesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(mesh);
            return mesh;
        }

        /// <summary>Flat disc, facing down (seen from below) or up.</summary>
        static void Disc(CityMeshBuilder b, Material m, Vector3 center, float radius, int sides, bool faceDown)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Vector2 U(Vector3 q) => new Vector2((q.x - center.x) / radius * 0.5f + 0.5f, (q.z - center.z) / radius * 0.5f + 0.5f);
                if (faceDown) b.AddTriangle(m, center, p1, p0, new Vector2(0.5f, 0.5f), U(p1), U(p0));
                else b.AddTriangle(m, center, p0, p1, new Vector2(0.5f, 0.5f), U(p0), U(p1));
            }
        }

        /// <summary>
        /// Gathered curtain hanging from <paramref name="lx0"/> to <paramref name="lx1"/> (tower-local) at depth
        /// <paramref name="lz"/>: a zig-zag of folds, both sides visible.
        /// </summary>
        static void Curtain(CityMeshBuilder b, TowerFrame t, float lx0, float lx1, float lz, float y0, float h, int folds, float depth, Material m)
        {
            int n = folds * 2;
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                float xa = Mathf.Lerp(lx0, lx1, i / (float)n), xb = Mathf.Lerp(lx0, lx1, (i + 1) / (float)n);
                float za = lz + (i % 2 == 0 ? -depth : depth) * 0.5f, zb = lz + (i % 2 == 0 ? depth : -depth) * 0.5f;
                Vector3 a0 = t.P(xa, y0, za), b0 = t.P(xb, y0, zb), a1 = t.P(xa, y0 + h, za), b1 = t.P(xb, y0 + h, zb);
                float len = Vector2.Distance(new Vector2(xa, za), new Vector2(xb, zb));
                // UVs in 2 m units, like the boxes around it.
                Vector2 ua0 = new Vector2(run * 0.5f, 0f), ub0 = new Vector2((run + len) * 0.5f, 0f), ub1 = new Vector2((run + len) * 0.5f, h * 0.5f), ua1 = new Vector2(run * 0.5f, h * 0.5f);
                b.AddQuad(m, b0, a0, a1, b1, ub0, ua0, ua1, ub1);   // room side (+z)
                b.AddQuad(m, a0, b0, b1, a1, ua0, ub0, ub1, ua1);   // window side
                run += len;
            }
        }

        static Material _lampShade, _lampDiffuser;

        /// <summary>Fabric lamp shade lit from inside: the shade's own textile with a soft warm glow.</summary>
        static Material LampShade(Material fabric)
        {
            if (_lampShade != null) return _lampShade;
            var m = fabric != null ? new Material(fabric) : new Material(Shader.Find(CityMaterialLibrary.LitShader));
            m.name = "Lamp Shade";
            m.hideFlags = HideFlags.DontSave;
            m.SetColor("_BaseColor", new Color(0.92f, 0.86f, 0.74f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.42f) * 0.55f);
            if (fabric != null && fabric.GetTexture("_BaseMap") != null) m.SetTexture("_EmissionMap", fabric.GetTexture("_BaseMap"));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return _lampShade = m;
        }

        static Material _lightPanel;

        /// <summary>Frosted ceiling light panel (elevator car): cool white, bright but not blown out.</summary>
        static Material LightPanel()
        {
            if (_lightPanel != null) return _lightPanel;
            var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = "Light Panel", hideFlags = HideFlags.DontSave };
            // Grey base: the car's own lamp hangs just below it and would wash a white panel out.
            m.SetColor("_BaseColor", new Color(0.2f, 0.205f, 0.215f));
            m.SetFloat("_Smoothness", 0.35f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.92f, 0.95f, 1f) * 0.5f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return _lightPanel = m;
        }

        /// <summary>Frosted diffuser under a lamp shade.</summary>
        static Material LampDiffuser()
        {
            if (_lampDiffuser != null) return _lampDiffuser;
            var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = "Lamp Diffuser", hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", new Color(1f, 0.95f, 0.88f));
            m.SetFloat("_Smoothness", 0.4f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.74f, 0.45f) * 2.2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return _lampDiffuser = m;
        }

        /// <summary>A square push button <paramref name="size"/> across (its face is the material the button swaps).</summary>
        Mesh ButtonMesh(float size)
        {
            var b = new CityMeshBuilder();
            b.AddBox(new Vector3(0, 0, 0.004f), new Vector3(size, size, 0.012f), DarkMetal);
            var mesh = b.ToMesh("ElevatorButton", out _);
            if (!saveGeneratedObjects) mesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(mesh);
            return mesh;
        }

        /// <summary>Creates a button facing <paramref name="facing"/> (world/parent space direction), with a glow disc
        /// <paramref name="haloSize"/> across that shows while it's lit.</summary>
        void MakeButton(Transform parent, Vector3 position, Vector3 facing, Mesh mesh, Material off, Material on, CityElevator e,
                        CityElevatorButton.Kind kind, int stop, string label, float haloSize)
        {
            var go = new GameObject($"Button {kind} {label}");
            go.transform.SetParent(parent, false);
            if (parent.GetComponent<CityMovingPlatform>() != null) { go.transform.localPosition = position; go.transform.localRotation = Quaternion.LookRotation(-facing); }
            else go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = off;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>();
            float s = Mathf.Max(0.085f, mesh.bounds.size.x + 0.025f);
            bc.size = new Vector3(s, s, 0.05f);
            var btn = go.AddComponent<CityElevatorButton>();
            btn.elevator = e; btn.kind = kind; btn.stop = stop; btn.label = label;
            btn.lamp = mr; btn.offMaterial = off; btn.onMaterial = on;
            btn.halo = CityElevatorButton.AddHalo(go.transform, haloSize);
        }

        CitySegmentDisplay MakeDisplay(Transform parent, Vector3 position, Vector3 facing, float height)
        {
            var go = new GameObject("Floor Display");
            go.transform.SetParent(parent, false);
            if (parent.GetComponent<CityMovingPlatform>() != null) { go.transform.localPosition = position; go.transform.localRotation = Quaternion.LookRotation(-facing); }
            else go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing));
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var d = go.AddComponent<CitySegmentDisplay>();
            d.litMaterial = _lib.neon[6 % _lib.neon.Length];
            d.height = height;
            return d;
        }

        /// <summary>Automatic sliding door (two panels) whose panels slide sideways along the wall.</summary>
        void MakeSlidingDoor(Transform parent, Vector3 bottomCenter, Vector3 outward, float width, float height, Material panelMat, Material frameMat, string name)
        {
            var b = new CityMeshBuilder();
            float pw = width * 0.5f;
            b.AddBox(new Vector3(0, height * 0.5f, 0), new Vector3(pw - 0.02f, height - 0.02f, 0.04f), panelMat);
            b.AddBox(new Vector3(0, height * 0.5f, 0), new Vector3(pw, 0.05f, 0.05f), frameMat);
            for (int s = -1; s <= 1; s += 2) b.AddBox(new Vector3(s * (pw * 0.5f - 0.02f), height * 0.5f, 0), new Vector3(0.04f, height, 0.05f), frameMat);
            var mesh = b.ToMesh(name + "Panel", out var mats);
            if (!saveGeneratedObjects) mesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(mesh);
            var door = new GameObject(name);
            door.transform.SetParent(parent, false);
            door.transform.SetPositionAndRotation(bottomCenter, Quaternion.LookRotation(outward, Vector3.up));
            Transform P(string n, float x)
            {
                var go = new GameObject(n);
                go.transform.SetParent(door.transform, false);
                go.transform.localPosition = new Vector3(x, 0, 0);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, height * 0.5f, 0);
                bc.size = new Vector3(pw, height, 0.1f);
                return go.transform;
            }
            var sd = door.AddComponent<CitySlidingDoor>();
            sd.leftPanel = P("Left Panel", -pw * 0.5f);
            sd.rightPanel = P("Right Panel", pw * 0.5f);
            sd.slideDistance = pw - 0.05f;
            sd.triggerRadius = 2.4f;
        }

        // =====================================================================================
        //  Real models (Poly Haven) in and around the tower
        // =====================================================================================

        /// <summary>
        /// Instantiates a prop so its bounds sit on <paramref name="floor"/> (or, with <paramref name="hang"/>, so its
        /// top touches it: ceiling lights); optionally scaled to a height. Poly Haven models face −Z, so a yaw of 0
        /// turns the front to −Z, 180 to +Z, 90 to −X and 270 to +X.
        /// </summary>
        GameObject PlaceProp(GameObject prefab, Transform parent, Vector3 floor, float yaw, float fitHeight = 0f, float maxSize = 0f, bool collide = true, bool hang = false)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = prefab.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;   // keep the model's import orientation
            go.transform.position = floor;
            // Some models carry a stray part far from the rest (the desk lamp has one ~20 m away, which made it
            // shrink to nothing when fitted to a height): leave such parts out.
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                if ((r.bounds.center - floor).magnitude > 6f) r.enabled = false;
            KeepOneVariant(go, floor);
            var rs = System.Array.FindAll(go.GetComponentsInChildren<Renderer>(), r => r.enabled);
            if (rs.Length == 0) return go;
            var bb = rs[0].bounds;
            foreach (var r in rs) bb.Encapsulate(r.bounds);
            float scale = 1f;
            if (fitHeight > 0f && bb.size.y > 0.001f) scale = fitHeight / bb.size.y;
            if (maxSize > 0f) scale = Mathf.Min(scale, maxSize / Mathf.Max(bb.size.x, bb.size.z, 0.001f));
            if (!Mathf.Approximately(scale, 1f))
            {
                go.transform.localScale *= scale;
                bb = rs[0].bounds;
                foreach (var r in rs) bb.Encapsulate(r.bounds);
            }
            go.transform.position += new Vector3(floor.x - bb.center.x, floor.y - (hang ? bb.max.y : bb.min.y), floor.z - bb.center.z);
            if (collide)
            {
                // Collider from the visible bounds, converted into the (possibly scaled) root's local space.
                bb = rs[0].bounds;
                foreach (var r in rs) bb.Encapsulate(r.bounds);
                var box = go.AddComponent<BoxCollider>();
                var ls = go.transform.lossyScale;
                box.center = go.transform.InverseTransformPoint(bb.center);
                var local = Quaternion.Inverse(go.transform.rotation) * bb.size;
                box.size = new Vector3(Mathf.Abs(local.x / ls.x), Mathf.Abs(local.y / ls.y), Mathf.Abs(local.z / ls.z));
            }
            return go;
        }

        static readonly System.Text.RegularExpressions.Regex WornToken =
            new System.Text.RegularExpressions.Regex("_(aged|rusted|rust|worn|dirty)(?=_|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Scanned models often ship a clean and a worn copy side by side in one file (fire_hydrant + fire_hydrant_aged,
        /// metal_trash_can + metal_trash_can_rust, exterior_aircon_unit + _rusted), which placed both, half a metre
        /// apart, at twice the cost. Keeps one of them, picked from the position (so every co-op machine picks the
        /// same, and the main random sequence is untouched).
        /// </summary>
        static void KeepOneVariant(GameObject go, Vector3 at)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var clean = new HashSet<string>();
            bool anyWorn = false;
            foreach (var r in rs)
            {
                if (!r.enabled) continue;
                if (WornToken.IsMatch(r.name)) anyWorn = true;
                else clean.Add(r.name.ToLowerInvariant());
            }
            if (!anyWorn || clean.Count == 0) return;
            // Only when every worn part has a clean twin (a model whose only rusty part is unique keeps it).
            foreach (var r in rs)
                if (r.enabled && WornToken.IsMatch(r.name) && !clean.Contains(WornToken.Replace(r.name, "").ToLowerInvariant())) return;
            int h = (Mathf.FloorToInt(at.x * 3.1f) * 73856093) ^ (Mathf.FloorToInt(at.z * 3.1f) * 19349663);
            bool keepWorn = (h & 1) != 0;
            foreach (var r in rs)
                if (r.enabled && WornToken.IsMatch(r.name) != keepWorn) r.enabled = false;
        }

        /// <summary>World bounds of a placed prop's visible parts.</summary>
        static Bounds PropBounds(GameObject go)
        {
            var rs = System.Array.FindAll(go.GetComponentsInChildren<Renderer>(), r => r.enabled);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var bb = rs[0].bounds;
            foreach (var r in rs) bb.Encapsulate(r.bounds);
            return bb;
        }

        /// <summary>
        /// Hangs a model flat on a wall: front turned to <paramref name="outward"/> (the wall's normal, into the room),
        /// back touching the wall plane through <paramref name="wallPoint"/>, whose y is the model's bottom (or its
        /// top with <paramref name="hang"/>). <paramref name="turn"/> rotates it further (cameras looking along the wall).
        /// </summary>
        GameObject PlaceOnWall(GameObject prefab, Transform parent, Vector3 wallPoint, Vector3 outward, float fitHeight = 0f, float maxSize = 0f, bool hang = false, float turn = 0f)
        {
            float yaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg + turn;
            var go = PlaceProp(prefab, parent, wallPoint, yaw, fitHeight, maxSize, false, hang);
            if (go == null) return null;
            var bb = PropBounds(go);
            var e = bb.extents;
            float half = Mathf.Abs(outward.x) * e.x + Mathf.Abs(outward.y) * e.y + Mathf.Abs(outward.z) * e.z;
            float back = Vector3.Dot(bb.center - wallPoint, outward) - half;
            go.transform.position -= outward * (back - 0.002f);
            return go;
        }

        void PlaceTowerProps(Transform parent, TowerFrame t, float aptY)
        {
            var p = Props;
            if (p == null) return;
            var root = new GameObject("Furniture").transform;
            root.SetParent(parent, false);
            // Apartment (layout matches BuildApartment)
            float ay = aptY;
            PlaceProp(p.coffeeTable, root, t.P(-4.95f, ay, 2.4f), 90f, 0f, 1.25f);
            PlaceProp(p.armchair, root, t.P(-4.7f, ay, 0.95f), 150f);
            // Media sideboard under the TV, front to the room, game console on top.
            var sideboard = PlaceProp(p.sideboard, root, t.P(-6.72f, ay, 2.4f), 270f, 0.6f, 1.9f);
            if (sideboard != null) PlaceProp(p.gameConsole, root, t.P(-6.7f, PropBounds(sideboard).max.y + 0.001f, 3.05f), 270f, 0f, 0.3f, false);
            // Bookshelf against the left wall, open side to the room, with books on its shelves.
            var shelf = PlaceProp(p.bookshelf, root, t.P(-6.72f, ay, 4.55f), 270f, 1.9f, 1.2f);
            if (shelf != null && p.books != null)
            {
                var sb = PropBounds(shelf);
                float k = sb.size.y / 2.063f;   // wooden_bookshelf_worn is 2.063 m tall; its board tops (model metres):
                float[] tops = { 0.108f, 0.392f, 0.672f, 0.960f, 1.277f, 1.663f };
                float[] along = { -0.27f, 0.24f, -0.2f, 0.27f, -0.12f, 0.2f };
                for (int i = 0; i < tops.Length; i++)
                {
                    float next = i + 1 < tops.Length ? tops[i + 1] : 2.063f;
                    float clear = (next - 0.038f - tops[i]) * k;   // up to the underside of the next board
                    var pos = t.P(-6.62f, 0f, 4.55f + along[i]);
                    pos.y = sb.min.y + tops[i] * k + 0.001f;
                    PlaceProp(p.books, root, pos, 270f, Mathf.Min(0.24f, clear * 0.86f), 0f, false);
                    if (i == 3 && p.plantSmall != null)
                    {
                        var pp = t.P(-6.7f, 0f, 4.55f - 0.25f);
                        pp.y = pos.y;
                        PlaceProp(p.plantSmall, root, pp, 0f, Mathf.Min(0.22f, clear * 0.85f), 0f, false);
                    }
                }
            }
            PlaceProp(p.throwPillows, root, t.P(-3.2f, ay + 0.54f, 2.4f), 90f, 0f, 1.5f, false);
            PlaceProp(p.throwPillows, root, t.P(5.25f, ay + 0.63f, 4.45f), 0f, 0f, 1.1f, false);
            // Nightstands either side of the bed, drawers to the room, against the wall.
            PlaceProp(p.nightstand, root, t.P(4.02f, ay, 5.01f), 0f, 0.55f, 0.5f);
            PlaceProp(p.nightstand, root, t.P(6.5f, ay, 5.01f), 0f, 0.55f, 0.5f);
            PlaceProp(p.plantSmall, root, t.P(3.98f, ay + 0.551f, 5.0f), 0f, 0.22f, 0f, false);
            PlaceProp(p.books, root, t.P(6.5f, ay + 0.551f, 5.03f), 0f, 0.12f, 0f, false);
            // Pictures and the clock face the room, flat on the wall.
            PlaceOnWall(p.pictureFrame2, root, t.P(5.25f, ay + 1.38f, 5.2f), Vector3.back, 0f, 1.0f);   // over the bed
            PlaceOnWall(p.pictureFrame1, root, t.P(-1.6f, ay + 1.0f, 8.4f), Vector3.back, 0f, 0.9f);   // by the kitchen
            PlaceOnWall(p.wallClock, root, t.P(-1.6f, ay + 2.06f, 8.4f), Vector3.back);
            PlaceProp(p.laptop, root, t.P(1.2f, ay + 0.76f, 1.0f), 180f, 0.26f, 0f, false);
            PlaceProp(p.deskLamp, root, t.P(1.85f, ay + 0.76f, 0.82f), 200f, 0.5f, 0f, false);
            PlaceProp(p.standingFrame, root, t.P(0.75f, ay + 0.76f, 0.75f), 160f, 0.18f, 0f, false);
            for (int i = -1; i <= 1; i++) PlaceProp(p.barStool, root, t.P(-4.2f + i * 0.7f, ay, 5.05f), 0f, 0f, 0f, false);
            // Pendants hang from the ceiling over the island (top flush with the ceiling).
            for (int i = -1; i <= 1; i += 2) PlaceProp(p.pendantLamp, root, t.P(-4.2f + i * 0.55f, ay + 2.998f, 5.85f), 0f, 0.9f, 0f, false, true);
            PlaceProp(p.plantLarge, root, t.P(-6.4f, ay, 0.98f), 0f, 1.3f, 0.8f);
            PlaceProp(p.plantLarge, root, t.P(2.85f, ay, 0.88f), 60f, 1.1f, 0.8f);
            PlaceProp(p.plantSmall, root, t.P(-1.6f, ay + 0.8f, 0.3f), 0f, 0.3f, 0f, false);
            PlaceProp(p.plantSmall, root, t.P(-4.7f, ay + 0.94f, 5.85f), 0f, 0.25f, 0f, false);
            // Corridor + landings: a camera high on the landing wall watching the elevator; ceiling-mounted tube lights.
            PlaceOnWall(p.securityCamera, root, t.P(1.95f, aptY + 2.86f, 10.8f), Vector3.forward, 0f, 0f, true, -30f);
            for (int s = 1; s < t.floors; s++)
                if (p.fluorescentLight != null) PlaceProp(p.fluorescentLight, root, t.P(-1.4f, t.StopY(s) + 2.898f, 12.4f), 90f, 0f, 0f, false, true);
            // Lobby
            PlaceProp(p.plantLarge, root, t.P(-5.3f, t.baseY, 1.2f), 0f, 1.6f);
            PlaceProp(p.plantLarge, root, t.P(5.3f, t.baseY, 1.2f), 70f, 1.6f);
            PlaceProp(p.streetSeating, root, t.P(-5.3f, t.baseY, 11.3f), 270f, 0f, 3.4f);
            PlaceOnWall(p.securityCamera, root, t.P(-5.55f, t.baseY + 4.7f, 14f), Vector3.back, 0f, 0f, true, -45f);
            for (int i = 0; i < 3; i++) PlaceProp(p.hangingLamp, root, t.P(0f, t.baseY + 6.698f, 3f + i * 4f), 0f, 1.8f, 0f, false, true);
            // Roof
            float ry = t.RoofY;
            PlaceProp(p.acUnit, root, t.P(6f, ry, 6f), 0f);
            PlaceProp(p.acUnit, root, t.P(8.5f, ry, 6f), 0f);
            PlaceProp(p.acUnit, root, t.P(-6f, ry, 7f), 90f);
            PlaceOnWall(p.securityLight, root, t.P(0.9f, ry + 2.2f, 10.6f), Vector3.back);
            PlaceProp(p.barrel, root, t.P(10f, ry, 20f), 0f);
        }
    }
}
