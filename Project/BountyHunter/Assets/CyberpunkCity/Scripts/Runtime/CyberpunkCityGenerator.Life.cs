using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        readonly Dictionary<string, (Mesh mesh, Material[] mats)> _vehicleMeshes = new Dictionary<string, (Mesh, Material[])>();
        Mesh _coneMesh;
        CityTrafficSystem _trafficSystem;
        float _lampLightChance = 0.3f;
        Light _moon;

        // =====================================================================================
        //  Street furniture
        // =====================================================================================

        void StreetProps(CityMeshBuilder b, Rect block, Rect lots)
        {
            var bc = new Vector3(block.center.x, Curb, block.center.y);
            for (int dir = 0; dir < 4; dir++)
            {
                var n = Normals[dir];
                var right = Vector3.Cross(n, Vector3.up);
                float len = dir % 2 == 0 ? block.width : block.height;
                float depth = dir % 2 == 0 ? block.height : block.width;
                float lotDepth = dir % 2 == 0 ? lots.height : lots.width;
                var edge = bc + n * (depth * 0.5f);
                var lotEdge = bc + n * (lotDepth * 0.5f);

                // Street lights
                int count = Mathf.Max(1, Mathf.FloorToInt((len - 10f) / 26f) + 1);
                float spacing = count > 1 ? (len - 10f) / (count - 1) : 0f;
                for (int k = 0; k < count; k++)
                {
                    float s = count > 1 ? -len * 0.5f + 5f + k * spacing : 0f;
                    var p = edge + right * s - n * 0.7f;
                    if (NearDriveway(p, 3.0f)) p += right * (NearDriveway(p + right * 3.8f, 3.0f) ? -3.8f : 3.8f);
                    bool warm = Hash01(new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z))) > 0.4f;
                    // Realistic: high-pressure sodium (orange) vs. LED (neutral white) street lighting.
                    var lampColor = Realistic ? (warm ? new Color(1f, 0.56f, 0.24f) : new Color(0.88f, 0.92f, 1f))
                                              : (warm ? new Color(1f, 0.7f, 0.45f) : new Color(0.6f, 0.8f, 1f));
                    // Round steel pole, curved arm and a luminaire with a downward-facing lens. In play they're
                    // breakable (cars knock them over): StreetBreakables draws and collides them instead of the block.
                    if (StreetBreakables.Building)
                        StreetBreakables.AddLamp(p, n, DarkMetal, warm ? _lib.lampWarm : _lib.lampCool);
                    else
                    {
                        b.AddPrism(p, 0.13f, 0.5f, 12, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
                        b.AddPrism(p, 0.085f, 7.4f, 12, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
                        _solid.AddPrism(p, 0.16f, 7.4f, 8);
                        b.AddBox(p + n * 1.2f + Vector3.up * 7.35f, new Vector3(0.09f, 0.09f, 2.4f), DarkMetal, YRot(n));
                        b.AddBox(p + n * 2.5f + Vector3.up * 7.3f, new Vector3(0.42f, 0.16f, 0.95f), YRot(n), DarkMetal, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
                        b.AddBox(p + n * 2.5f + Vector3.up * 7.215f, new Vector3(0.34f, 0.012f, 0.8f), YRot(n), warm ? _lib.lampWarm : _lib.lampCool,
                            null, warm ? _lib.lampWarm : _lib.lampCool, Vector2.one, Vector2.zero);
                    }
                    bool lit = Chance(_lampLightChance);
                    bool nearStart = Realistic && NearSpawn(p, 260f);
                    if (lit || nearStart)
                        AddPointLight(p + n * 2.5f + Vector3.up * 6.9f, lampColor, Realistic ? 45f : 9f, Realistic ? 26f : 17f, "Street Light",
                            nearStart ? 10.2f : -1f);
                }

                // Vending machines against the building line
                if (Chance(0.55f * propDensity))
                {
                    int vm = RandInt(1, 3);
                    for (int k = 0; k < vm; k++)
                    {
                        var p = lotEdge + right * Rand(-len * 0.4f, len * 0.4f) + n * 0.55f;
                        var ad = AdCell();
                        var screen = Pick(_lib.billboards);
                        var strip = Pick(_lib.neon);
                        if (NearDoorway(p, 2.6f)) continue;   // keep building entrances clear
                        b.AddBox(p + Vector3.up * 1.05f, new Vector3(1.2f, 2.1f, 0.8f), DarkMetal, YRot(n));
                        _solid.AddBox(p + Vector3.up * 1.05f, new Vector3(1.2f, 2.1f, 0.8f), YRot(n));
                        AddPanel(b, screen, p + n * 0.41f + Vector3.up * 1.3f, n, 0.95f, 1.3f, ad.min, ad.max);
                        b.AddBox(p + n * 0.42f + Vector3.up * 2.0f, new Vector3(1.1f, 0.08f, 0.04f), Trim(strip, true), YRot(n));
                    }
                }

                // Bollards near the corners + crates
                if (Chance(0.6f * propDensity))
                    for (int k = 0; k < 4; k++)
                    {
                        float s = (k < 2 ? -1 : 1) * (len * 0.5f - 3f - (k % 2) * 1.6f);
                        if (NearDriveway(edge + right * s - n * 0.35f, 1.2f)) continue;
                        if (StreetBreakables.Building) { StreetBreakables.AddBollard(edge + right * s - n * 0.35f, DarkMetal, _lib.lampWarm); continue; }
                        b.AddBox(edge + right * s - n * 0.35f + Vector3.up * 0.45f, new Vector3(0.25f, 0.9f, 0.25f), DarkMetal);
                        _solid.AddBox(edge + right * s - n * 0.35f + Vector3.up * 0.45f, new Vector3(0.27f, 0.9f, 0.27f));
                        b.AddBox(edge + right * s - n * 0.35f + Vector3.up * 0.82f, new Vector3(0.27f, 0.06f, 0.27f), _lib.lampWarm);
                    }
                if (Chance(0.4f * propDensity))
                {
                    var p = lotEdge + right * Rand(-len * 0.4f, len * 0.4f) + n * 0.9f;
                    for (int k = 0; k < RandInt(1, 4); k++)
                    {
                        var s = new Vector3(Rand(0.6f, 1.2f), Rand(0.5f, 1.0f), Rand(0.6f, 1.2f));
                        var crateMat = Chance(0.5f) ? ConcreteMat : DarkMetal;
                        float crateRot = Rand(0f, 30f);
                        var cp = p + right * (k * 1.3f);
                        if (NearDoorway(cp, 2.4f)) continue;
                        b.AddBox(cp + Vector3.up * s.y * 0.5f, s, crateMat, crateRot);
                        _solid.AddBox(cp + Vector3.up * s.y * 0.5f, s, crateRot);
                    }
                }
            }

            RealStreetProps(block, lots);

            // Ad pillars near the corners, set back from the crosswalks and the traffic-light poles.
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                {
                    if (!Chance(0.4f * propDensity)) continue;
                    var p = bc + new Vector3(cx * (block.width * 0.5f - 11f), 0, cz * (block.height * 0.5f - 1.6f));
                    if (NearDoorway(p, 2.5f)) p += new Vector3(-cx * 4f, 0f, 0f);
                    if (NearDriveway(p, 3.2f)) p += new Vector3(-cx * 6f, 0f, 0f);
                    b.AddBox(p + Vector3.up * 2.9f, new Vector3(0.95f, 5.8f, 0.95f), DarkMetal);
                    _solid.AddBox(p + Vector3.up * 2.9f, new Vector3(0.97f, 5.8f, 0.97f));
                    var sm = Pick(_lib.signs);
                    var uv = GlyphColumn(4);
                    for (int d = 0; d < 4; d++)
                        AddPanel(b, sm, p + Normals[d] * 0.48f + Vector3.up * 3.2f, Normals[d], 0.8f, 3.2f, uv.min, uv.max);
                    b.AddBox(p + Vector3.up * 5.9f, new Vector3(1.15f, 0.15f, 1.15f), Trim(Pick(_lib.neon), true));
                    if (Chance(0.3f)) AddPointLight(p + Vector3.up * 3f, SignColor(sm), 3f, 8f, "Pillar Light");
                }
        }

        /// <summary>Scanned CC0 street furniture near the player's start (keeps the GPU budget sane city-wide).</summary>
        void RealStreetProps(Rect block, Rect lots)
        {
            var pl = Props;
            var bc = new Vector3(block.center.x, Curb, block.center.y);
            if (pl == null || !NearSpawn(bc, 200f)) return;
            float spacing = 26f;
            for (int dir = 0; dir < 4; dir++)
            {
                var n = Normals[dir];
                var right = Vector3.Cross(n, Vector3.up);
                float len = dir % 2 == 0 ? block.width : block.height;
                float depth = dir % 2 == 0 ? block.height : block.width;
                float lotDepth = dir % 2 == 0 ? lots.height : lots.width;
                var edge = bc + n * (depth * 0.5f);
                var lotEdge = bc + n * (lotDepth * 0.5f);
                // Trash cans between the street lights, near the curb
                for (float s = -len * 0.5f + 5f + spacing * 0.5f; s < len * 0.5f - 4f; s += spacing)
                {
                    var p = edge + right * (s + SR(-2f, 2f)) - n * 1.25f;
                    if (SR() < 0.7f && !NearDoorway(p, 2.5f) && !NearDriveway(p, 2.4f))
                        StreetBreakables.AddObject(PlaceProp(pl.trashCan, PropRoot, p, YRot(right) + SR(-8f, 8f), 0f, 1.5f), BreakKind.TrashCan);
                }
                // Utility boxes / barrels / tyres against the building line
                float u = SR();
                var q = lotEdge + right * SR(-len * 0.4f, len * 0.4f) + n * 0.35f;
                if (!NearDoorway(q, 2.6f))
                {
                    if (u < 0.3f) PlaceProp(SR() < 0.5f ? pl.utilityBox1 : pl.utilityBox2, PropRoot, q, YRot(n));
                    else if (u < 0.5f)
                    {
                        StreetBreakables.AddObject(PlaceProp(pl.barrel, PropRoot, q, SR(0f, 360f)), BreakKind.Barrel);
                        StreetBreakables.AddObject(PlaceProp(pl.barrel, PropRoot, q + right * 0.6f, SR(0f, 360f)), BreakKind.Barrel);
                    }
                    else if (u < 0.6f) StreetBreakables.AddObject(PlaceProp(pl.tyre, PropRoot, q, SR(0f, 360f)), BreakKind.Tyre);
                }
            }
            // A hydrant near one corner, manholes in the adjacent intersection
            var corner = new Vector3(block.xMin + 2.4f, Curb, block.yMin + 0.9f);
            if (SR() < 0.8f) StreetBreakables.AddObject(PlaceProp(pl.hydrant, PropRoot, corner, 0f, 0.85f, 0f), BreakKind.FireHydrant);
            var ix = new Vector3(block.xMin - roadWidth * 0.5f, 0f, block.yMin - roadWidth * 0.5f);
            PlaceProp(pl.manhole, PropRoot, ix + new Vector3(3.2f, -0.055f, 2.1f), SR(0f, 360f), 0f, 0f, false);
            if (SR() < 0.5f) PlaceProp(pl.manhole, PropRoot, ix + new Vector3(-2.6f, -0.055f, -3.6f), SR(0f, 360f), 0f, 0f, false);
            if (SR() < 0.35f && pl.streetSeating != null)
            {
                var p = new Vector3(block.center.x + SR(-12f, 12f), Curb, block.yMin + 1.8f);
                if (!NearDoorway(p, 3.5f)) StreetBreakables.AddObject(PlaceProp(pl.streetSeating, PropRoot, p, 0f, 0f, 3.2f), BreakKind.Bench);
            }
        }

        /// <summary>Wall-mounted AC units on street-facing facades (near the player's start).</summary>
        void FacadeUnits(Vector3 faceCenter, Vector3 n, Vector3 right, float width, float y0, float y1)
        {
            var pl = Props;
            if (pl == null || pl.acUnit == null || _acCount > 160 || !NearSpawn(faceCenter, 190f)) return;
            int count = (int)SR(0f, 4f);
            for (int k = 0; k < count; k++)
            {
                float y = y0 + 4.4f + Mathf.Floor(SR(0f, 4f)) * 3.5f;
                if (y > y1 - 2f) break;
                float s = SR(-width * 0.5f + 1.5f, width * 0.5f - 1.5f);
                PlaceProp(pl.acUnit, PropRoot, faceCenter + right * s + n * 0.3f + Vector3.up * y, YRot(n), 0f, 0f, false);
                _acCount++;
            }
        }

        // =====================================================================================
        //  Sky traffic (flying cars, ad barges). Ground traffic: CyberpunkCityGenerator.Traffic.cs
        // =====================================================================================

        void BuildSkyTraffic(CityTrafficSystem sys)
        {
            // Flying lanes follow the street canyons at several altitudes, across the whole grid.
            float fzMin = RoadZ(0), fzMax = RoadZ(_nz), fxMin = RoadX(0), fxMax = RoadX(_nx);
            float[] altitudes = { 28f, 38f, 52f, 70f, 95f, 125f, 160f };
            for (int l = 0; l < flyingLanes && flyingCarsPerLane > 0; l++)
            {
                bool alongZ = Chance(0.5f);
                int k = alongZ ? RandInt(outskirtRings, outskirtRings + blocksX + 1) : RandInt(outskirtRings, outskirtRings + blocksZ + 1);
                float alt = Pick(altitudes) + Rand(-3f, 3f);
                float off = Rand(-roadWidth * 0.3f, roadWidth * 0.3f);
                bool forward = Chance(0.5f);
                Vector3 a, c;
                if (alongZ) { float x = RoadX(k) + off; a = new Vector3(x, alt, fzMin); c = new Vector3(x, alt, fzMax); }
                else { float z = RoadZ(k) + off; a = new Vector3(fxMin, alt, z); c = new Vector3(fxMax, alt, z); }
                int lane = forward ? sys.AddLane(a, c) : sys.AddLane(c, a);
                float len = sys.lanes[lane].length;
                for (int v = 0; v < flyingCarsPerLane; v++)
                {
                    var go = Vehicle("FlyingCar", RandInt(0, _lib.vehicleBodies.Length), RandInt(0, _lib.neon.Length));
                    sys.AddVehicle(go.transform, lane, (v + Rand(0f, 0.7f)) * len / flyingCarsPerLane, Rand(24f, 42f), Rand(0.2f, 0.6f));
                }
            }

            // Slow advertising barges high above downtown.
            for (int i = 0; i < adBarges; i++)
            {
                bool alongZ = i % 2 == 0;
                int k = alongZ ? outskirtRings + RandInt(1, blocksX) : outskirtRings + RandInt(1, blocksZ);
                float alt = Rand(maxHeight * 0.75f, maxHeight * 1.05f);
                Vector3 a = alongZ ? new Vector3(RoadX(k), alt, fzMin) : new Vector3(fxMin, alt, RoadZ(k));
                Vector3 c = alongZ ? new Vector3(RoadX(k), alt, fzMax) : new Vector3(fxMax, alt, RoadZ(k));
                int lane = Chance(0.5f) ? sys.AddLane(a, c) : sys.AddLane(c, a);
                var go = Vehicle("AdBarge", 0, RandInt(0, _lib.neon.Length));
                sys.AddVehicle(go.transform, lane, Rand(0.3f, 0.7f) * sys.lanes[lane].length, Rand(5f, 8f), 1.2f);
            }
        }

        /// <summary>Flying car, ad barge or monorail car (shared mesh per look).</summary>
        GameObject Vehicle(string kind, int body, int neon)
        {
            string key = $"{kind}_{body}_{neon}";
            if (!_vehicleMeshes.TryGetValue(key, out var entry))
            {
                var b = new CityMeshBuilder();
                var bodyMat = _lib.vehicleBodies[body % _lib.vehicleBodies.Length];
                var neonMat = _lib.neon[neon % _lib.neon.Length];
                Mesh mesh; Material[] mats;
                if (kind == "FlyingCar")
                {
                    var pl = Props;
                    var cm = new CityHoverCarFactory.Materials
                    {
                        paint = bodyMat, glass = _lib.darkGlass,
                        trim = pl != null && pl.chrome != null ? pl.chrome : DarkMetal,
                        tire = pl != null && pl.rubber != null ? pl.rubber : DarkMetal,
                        headlight = _lib.headlight, taillight = _lib.taillight, glow = neonMat,
                    };
                    mesh = CityHoverCarFactory.Build(CityHoverCarFactory.Kind.Hover, cm, out mats);
                    mesh.name = key;
                }
                else
                {
                    if (kind == "AdBarge") BuildBarge(b, neonMat); else BuildTrainCar(b, neonMat);
                    mesh = b.ToMesh(key, out mats);
                }
                if (!saveGeneratedObjects) mesh.hideFlags = HideFlags.DontSave;
                _generatedAssets.Add(mesh);
                entry = (mesh, mats);
                _vehicleMeshes[key] = entry;
            }
            var go = new GameObject(kind);
            go.transform.SetParent(_traffic, false);
            go.AddComponent<MeshFilter>().sharedMesh = entry.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = entry.mats;
            mr.shadowCastingMode = kind == "AdBarge" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        void BuildBarge(CityMeshBuilder b, Material neon)
        {
            b.AddBox(Vector3.zero, new Vector3(8f, 6f, 36f), DarkMetal);
            b.AddBox(new Vector3(0, -3.4f, 0), new Vector3(5f, 0.8f, 30f), DarkMetal);
            b.AddBox(new Vector3(0, -3.85f, 0), new Vector3(4f, 0.1f, 28f), _lib.lampCool);
            var bill = _lib.billboards[0];
            for (int s = -1; s <= 1; s += 2)
            {
                var n = s > 0 ? Vector3.right : Vector3.left;
                for (int k = -1; k <= 1; k++)
                {
                    var ad = WideAd(AdCell());
                    AddPanel(b, bill, new Vector3(s * 4.02f, 0.6f, k * 10.5f), n, 9.5f, 4.6f, ad.min, ad.max);
                }
                b.AddBox(new Vector3(s * 4.05f, -2.6f, 0), new Vector3(0.1f, 0.12f, 36f), neon);
                b.AddBox(new Vector3(s * 4.05f, 3.0f, 0), new Vector3(0.1f, 0.12f, 36f), neon);
            }
            b.AddBox(new Vector3(0, 3.4f, 17.5f), new Vector3(0.7f, 0.7f, 0.7f), _lib.blinkRed[0]);
            b.AddBox(new Vector3(0, 3.4f, -17.5f), new Vector3(0.7f, 0.7f, 0.7f), _lib.blinkRed[1 % _lib.blinkRed.Length]);
            b.AddBox(new Vector3(0, 0, 18.02f), new Vector3(6f, 0.3f, 0.06f), _lib.headlight);
        }

        void BuildTrainCar(CityMeshBuilder b, Material neon)
        {
            var body = _lib.vehicleBodies[1 % _lib.vehicleBodies.Length];
            b.AddBox(new Vector3(0, 0.35f, 0), new Vector3(1.9f, 0.7f, 12.5f), DarkMetal);           // bogie over the beam
            b.AddBox(new Vector3(0, 2.1f, 0), new Vector3(3.0f, 2.8f, 13.6f), body);
            for (int s = -1; s <= 1; s += 2)
            {
                var n = s > 0 ? Vector3.right : Vector3.left;
                AddPanel(b, _lib.darkGlass, new Vector3(s * 1.51f, 2.4f, 0), n, 12.4f, 1.0f, Vector2.zero, Vector2.one);
                b.AddBox(new Vector3(s * 1.52f, 3.0f, 0), new Vector3(0.04f, 0.12f, 12.4f), _lib.lampCool);
                b.AddBox(new Vector3(s * 1.52f, 0.85f, 0), new Vector3(0.04f, 0.1f, 13.4f), neon);
            }
            b.AddBox(new Vector3(0.8f, 1.6f, 6.81f), new Vector3(0.5f, 0.15f, 0.04f), _lib.headlight);
            b.AddBox(new Vector3(-0.8f, 1.6f, 6.81f), new Vector3(0.5f, 0.15f, 0.04f), _lib.headlight);
            b.AddBox(new Vector3(0, 1.6f, -6.81f), new Vector3(2.2f, 0.1f, 0.04f), _lib.taillight);
        }

        // =====================================================================================
        //  Monorail
        // =====================================================================================

        void BuildMonorail()
        {
            var b = new CityMeshBuilder();
            float hw = roadWidth * 0.5f;
            var crossX = new List<float>(); foreach (var k in _monorailRoadsX) crossX.Add(RoadX(k));
            var crossZ = new List<float>(); foreach (var k in _monorailRoadsZ) crossZ.Add(RoadZ(k));
            foreach (var k in _monorailRoadsX)
                RailLine(b, new Vector3(RoadX(k), 0, RoadZ(0) - hw), new Vector3(RoadX(k), 0, RoadZ(_nz) + hw), 14f, crossZ, false);
            foreach (var k in _monorailRoadsZ)
                RailLine(b, new Vector3(RoadX(0) - hw, 0, RoadZ(k)), new Vector3(RoadX(_nx) + hw, 0, RoadZ(k)), 21f, crossX, true);
            Commit(b, "Monorail", _streets, Vector3.zero);
        }

        void RailLine(CityMeshBuilder b, Vector3 a, Vector3 c, float H, List<float> avoid, bool alongX)
        {
            var dir = (c - a).normalized;
            var side = Vector3.Cross(Vector3.up, dir);
            float L = (c - a).magnitude;
            float rot = YRot(dir);
            var neon = Pick(_lib.neon);
            // Realistic: white LED downlights under the crossbeams, plain steel under the track (no neon tubes).
            var beamLight = Realistic && _lib.lampCool != null ? _lib.lampCool : neon;
            var railTrim = Realistic ? DarkMetal : neon;
            // Portal frames: a column on each sidewalk and a crossbeam over the street, so nothing stands in the
            // road. Two per block, placed between the street lights and bins.
            float hwr = roadWidth * 0.5f;
            int segments = alongX ? _nx : _nz;
            float blockLen = _pitch - roadWidth;
            for (int k = 0; k < segments; k++)
            {
                float blockStart = (alongX ? RoadX(k) : RoadZ(k)) + hwr;
                foreach (float off in new[] { 25f, blockLen - 25f })
                {
                    float along = blockStart + off;
                    var p = alongX ? new Vector3(along, 0f, a.z) : new Vector3(a.x, 0f, along);
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        var foot = p + side * (sgn * (hwr + 1.2f)) + Vector3.up * Curb;
                        b.AddBox(foot + Vector3.up * ((H - Curb) * 0.5f), new Vector3(1.0f, H - Curb, 1.0f), ConcreteMat);
                        b.AddBox(foot + Vector3.up * 0.25f, new Vector3(1.3f, 0.5f, 1.3f), ConcreteMat);
                        _streetSolid.AddBox(foot + Vector3.up * ((H - Curb) * 0.5f), new Vector3(1.0f, H - Curb, 1.0f));
                        _streetSolid.AddBox(foot + Vector3.up * 0.25f, new Vector3(1.3f, 0.5f, 1.3f));
                    }
                    b.AddBox(p + Vector3.up * (H - 0.45f), new Vector3(roadWidth + 4.4f, 1.1f, 1.3f), ConcreteMat, rot);
                    b.AddBox(p + Vector3.up * (H - 1.05f), new Vector3(roadWidth + 3.4f, 0.1f, 0.2f), beamLight, rot);
                }
            }
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var center = (a + c) * 0.5f + side * (sgn * 1.9f) + Vector3.up * (H + 0.5f);
                b.AddBox(center, new Vector3(1.2f, 1.0f, L), rot, ConcreteMat, ConcreteMat, DarkMetal, new Vector2(8f, 8f), Vector2.zero);
                b.AddBox(center + Vector3.up * -0.55f, new Vector3(0.15f, 0.08f, L), railTrim, rot);
            }

            if (_trafficSystem == null) return;
            var top = Vector3.up * (H + 1.0f);
            int fwd = _trafficSystem.AddLane(a + side * 1.9f + top, c + side * 1.9f + top);
            int back = _trafficSystem.AddLane(c - side * 1.9f + top, a - side * 1.9f + top);
            foreach (int lane in new[] { fwd, back })
            {
                float len = _trafficSystem.lanes[lane].length;
                for (int t = 0; t < 2; t++)
                {
                    float start = (t * 0.5f + Rand(0f, 0.3f)) * len;
                    int trainNeon = RandInt(0, _lib.neon.Length);
                    for (int car = 0; car < 4; car++)
                    {
                        var go = Vehicle("Train", 1, trainNeon);
                        _trafficSystem.AddVehicle(go.transform, lane, start - car * 14.1f, 24f);
                    }
                }
            }
        }

        // =====================================================================================
        //  Searchlights
        // =====================================================================================

        void BuildSearchlights()
        {
            if (searchlights <= 0 || _rooftops.Count == 0) return;
            _rooftops.Sort((p, q) => q.w.CompareTo(p.w));
            var used = new List<Vector3>();
            foreach (var r in _rooftops)
            {
                if (used.Count >= searchlights) break;
                var p = new Vector3(r.x, r.y, r.z);
                bool near = false;
                foreach (var u in used) if ((u - p).sqrMagnitude < 70f * 70f) near = true;
                if (near) continue;
                used.Add(p);
                Searchlight(p + new Vector3(Rand(-2f, 2f), 0, Rand(-2f, 2f)));
            }
        }

        void Searchlight(Vector3 p)
        {
            var b = new CityMeshBuilder();
            b.AddBox(p + Vector3.up * 0.6f, new Vector3(1.8f, 1.2f, 1.8f), DarkMetal);
            b.AddBox(p + Vector3.up * 1.5f, new Vector3(1.1f, 0.6f, 1.1f), _lib.lampCool);
            var baseGo = Commit(b, "Searchlight", _fx, p);

            if (_coneMesh == null)
            {
                var cb = new CityMeshBuilder();
                cb.AddCone(_lib.beam, 420f, 26f, 24);
                _coneMesh = cb.ToMesh("SearchlightBeam", out _);
                if (!saveGeneratedObjects) _coneMesh.hideFlags = HideFlags.DontSave;
                _generatedAssets.Add(_coneMesh);
            }
            var pivot = new GameObject("Beam Pivot").transform;
            pivot.SetParent(baseGo.transform, false);
            pivot.position = p + Vector3.up * 1.6f;
            pivot.rotation = Quaternion.Euler(0, Rand(0f, 360f), 0) * Quaternion.Euler(Rand(10f, 28f), 0, 0);
            var beam = new GameObject("Beam");
            beam.transform.SetParent(pivot, false);
            beam.AddComponent<MeshFilter>().sharedMesh = _coneMesh;
            var mr = beam.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _lib.beam;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var sp = pivot.gameObject.AddComponent<CitySpinner>();
            sp.mode = CitySpinner.Mode.Sweep;
            sp.sweepYaw = Rand(30f, 80f);
            sp.sweepPitch = Rand(4f, 10f);
            sp.sweepSpeed = Rand(0.12f, 0.3f);
            sp.phase = Rand(0f, 10f);
        }

        // =====================================================================================
        //  Atmosphere
        // =====================================================================================

        void BuildAtmosphere()
        {
            if (createMoonLight)
            {
                var go = new GameObject("Moonlight");
                go.transform.SetParent(_lights, false);
                go.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                _moon = go.AddComponent<Light>();
                _moon.type = LightType.Directional;
                _moon.color = Realistic ? new Color(0.62f, 0.68f, 0.85f) : new Color(0.45f, 0.52f, 0.9f);
                _moon.intensity = Realistic ? 0.3f : 0.5f;
                _moon.shadows = LightShadows.Soft;
                _moon.shadowStrength = 0.7f;
            }
            if (rain && _lib.rain != null) CityRain.Create(_fx, _lib.rain, rainIntensity * (Realistic ? 0.7f : 1f));
            // Live reflections around the camera (wet streets and glass reflect what is actually nearby).
            var probeGo = new GameObject("Camera Reflections");
            probeGo.transform.SetParent(_fx, false);
            probeGo.AddComponent<CityReflectionFollower>();
            probeGo.GetComponent<ReflectionProbe>().enabled = Application.isPlaying;   // only render it at runtime
            if (applyEnvironment) ApplyEnvironment();
        }

        /// <summary>Night fog, ambient light and skybox for the city.</summary>
        public void ApplyEnvironment()
        {
            var lib = _lib != null ? _lib : library;
            RenderSettings.fog = fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (Realistic && lib != null && lib.hdLook)
            {
                // HD sky: haze that matches the glowing horizon, a little more night ambient (sky glow off the clouds).
                RenderSettings.fogDensity = Mathf.Min(fogDensity, 0.0014f);
                RenderSettings.fogColor = lib.hdFog;
                RenderSettings.ambientSkyColor = new Color(0.17f, 0.16f, 0.17f);
                RenderSettings.ambientEquatorColor = new Color(0.2f, 0.17f, 0.14f);
                RenderSettings.ambientGroundColor = new Color(0.06f, 0.052f, 0.045f);
            }
            else if (Realistic)
            {
                RenderSettings.fogDensity = Mathf.Min(fogDensity, 0.0015f);
                RenderSettings.fogColor = CityMaterialLibrary.RealHorizon;
                RenderSettings.ambientSkyColor = new Color(0.13f, 0.14f, 0.18f);
                RenderSettings.ambientEquatorColor = new Color(0.16f, 0.14f, 0.13f);
                RenderSettings.ambientGroundColor = new Color(0.05f, 0.045f, 0.04f);
            }
            else
            {
                RenderSettings.fogDensity = fogDensity;
                RenderSettings.fogColor = fogColor;
                RenderSettings.ambientSkyColor = new Color(0.26f, 0.2f, 0.46f);
                RenderSettings.ambientEquatorColor = new Color(0.2f, 0.11f, 0.28f);
                RenderSettings.ambientGroundColor = new Color(0.05f, 0.03f, 0.07f);
            }
            if (lib != null && lib.skybox != null) RenderSettings.skybox = lib.skybox;
            if (lib != null && lib.reflection != null)
            {
                // Night-time reflections (otherwise wet streets and glass reflect Unity's default daytime sky).
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = lib.reflection;
                RenderSettings.reflectionIntensity = 1f;
            }
            if (_moon != null) RenderSettings.sun = _moon;
            // Facades: warm light thrown up the lower floors by street lamps and shop fronts (rgb, height in metres).
            Shader.SetGlobalVector("_CityStreetGlow", Realistic ? new Vector4(0.05f, 0.03f, 0.016f, 13f) : Vector4.zero);
            // HD ground: soaked streets with puddles while it rains, still damp otherwise (a city night after rain).
            Shader.SetGlobalFloat("_CityWetness", rain ? 1f : 0.45f);
            // A short draw distance (Options > Graphics) thickens the fog from here so the far edge stays hidden.
            CityGraphics.BaseFogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
        }
    }
}
