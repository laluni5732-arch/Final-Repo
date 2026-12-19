using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  Traffic: signals, road lanes, cars
        // =====================================================================================

        void BuildTraffic()
        {
            _trafficSystem = _traffic.gameObject.AddComponent<CityTrafficSystem>();
            var sys = _trafficSystem;
            var signalIds = BuildTrafficSignals(sys);
            if (groundTraffic > 0f) BuildGroundTraffic(sys, signalIds);
            BuildSkyTraffic(sys);
        }

        static readonly (CityCarFactory.Kind kind, float weight)[] CarMix =
        {
            (CityCarFactory.Kind.Sedan, 0.28f), (CityCarFactory.Kind.Suv, 0.22f), (CityCarFactory.Kind.Hatchback, 0.17f),
            (CityCarFactory.Kind.Taxi, 0.1f), (CityCarFactory.Kind.Pickup, 0.08f), (CityCarFactory.Kind.Coupe, 0.08f),
            (CityCarFactory.Kind.Van, 0.07f),
        };

        CityCarFactory.Kind PickCarKind()
        {
            float r = Rand();
            foreach (var (kind, w) in CarMix)
            {
                if (r < w) return kind;
                r -= w;
            }
            return CityCarFactory.Kind.Sedan;
        }

        void BuildGroundTraffic(CityTrafficSystem sys, Dictionary<Vector2Int, int> signals)
        {
            float hw = roadWidth * 0.5f;
            // Lanes span the core plus one ring so cars wrap round out of sight in the fog.
            int i0 = Mathf.Max(0, outskirtRings - 1), i1 = Mathf.Min(_nx, outskirtRings + blocksX + 1);
            int j0 = Mathf.Max(0, outskirtRings - 1), j1 = Mathf.Min(_nz, outskirtRings + blocksZ + 1);
            float zMin = RoadZ(j0) - hw, zMax = RoadZ(j1) + hw;
            float xMin = RoadX(i0) - hw, xMax = RoadX(i1) + hw;
            float[] laneOffsets = { 0.115f, 0.345f };
            var made = new List<int>();

            void Stops(int lane, bool alongZ, int road)
            {
                var L = sys.roadLanes[lane];
                int count = alongZ ? blocksZ : blocksX;
                for (int k = outskirtRings; k <= outskirtRings + count; k++)
                {
                    var key = alongZ ? new Vector2Int(road, k) : new Vector2Int(k, road);
                    if (!signals.TryGetValue(key, out int sig)) continue;
                    float c = alongZ ? RoadZ(k) : RoadX(k);
                    var pa = alongZ ? new Vector3(L.start.x, 0f, c - hw) : new Vector3(c - hw, 0f, L.start.z);
                    var pb = alongZ ? new Vector3(L.start.x, 0f, c + hw) : new Vector3(c + hw, 0f, L.start.z);
                    float sa = Vector3.Dot(pa - L.start, L.dir), sb = Vector3.Dot(pb - L.start, L.dir);
                    sys.AddStop(lane, Mathf.Min(sa, sb), Mathf.Max(sa, sb), sig);
                }
            }

            for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
                for (int k = 0; k < laneOffsets.Length; k++)
                {
                    float x = RoadX(i), o = roadWidth * laneOffsets[k];
                    int a = sys.AddRoadLane(new Vector3(x + o, 0, zMin), new Vector3(x + o, 0, zMax), 0, k == 1);
                    int b = sys.AddRoadLane(new Vector3(x - o, 0, zMax), new Vector3(x - o, 0, zMin), 0, k == 1);
                    Stops(a, true, i); Stops(b, true, i);
                    made.Add(a); made.Add(b);
                }
            for (int j = outskirtRings; j <= outskirtRings + blocksZ; j++)
                for (int k = 0; k < laneOffsets.Length; k++)
                {
                    float z = RoadZ(j), o = roadWidth * laneOffsets[k];
                    int a = sys.AddRoadLane(new Vector3(xMin, 0, z - o), new Vector3(xMax, 0, z - o), 1, k == 1);
                    int b = sys.AddRoadLane(new Vector3(xMax, 0, z + o), new Vector3(xMin, 0, z + o), 1, k == 1);
                    Stops(a, false, j); Stops(b, false, j);
                    made.Add(a); made.Add(b);
                }
            sys.FinishLanes();

            CityRuntimeMaterials.Ensure();
            int n = 0;
            foreach (int lane in made)
            {
                float len = sys.roadLanes[lane].length;
                int count = Mathf.Max(1, Mathf.RoundToInt(groundTraffic * len / _pitch));
                for (int v = 0; v < count; v++)
                {
                    var kind = PickCarKind();
                    var model = CityCarFactory.Get(kind);
                    var paint = kind == CityCarFactory.Kind.Taxi ? CityRuntimeMaterials.TaxiPaint : CityRuntimeMaterials.PaintFor(RandInt(0, 1 << 20));
                    float roofRoll = Rand();
                    Material roof = null;
                    bool roofable = kind == CityCarFactory.Kind.Sedan || kind == CityCarFactory.Kind.Suv || kind == CityCarFactory.Kind.Hatchback || kind == CityCarFactory.Kind.Coupe;
                    if (roofable && roofRoll < 0.12f) roof = CityRuntimeMaterials.TrimBlack;
                    else if (roofable && roofRoll < 0.2f) roof = CityRuntimeMaterials.Glass;
                    bool darkRims = Chance(0.3f);
                    var car = CityVehicle.Create(model, paint, roof, darkRims, _traffic, $"Car_{n:000} ({kind})");
                    float s = (v + Rand(0f, 0.7f)) * len / count;
                    float vPref = Rand(10.5f, 15f) * (kind == CityCarFactory.Kind.Coupe ? 1.1f : kind == CityCarFactory.Kind.Van ? 0.92f : 1f);
                    sys.AddCar(car, lane, s, vPref, Rand(1.6f, 2.4f));
                    n++;
                }
            }
        }

        // =====================================================================================
        //  Traffic lights
        // =====================================================================================

        /// <summary>Lamp geometry with five fixed submeshes: red, yellow, green, walk, don't walk.</summary>
        sealed class LampMesh
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<int>[] _t = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            void Tri(int slot, int a, int b, int c, Vector3 normal)
            {
                var t = _t[slot];
                if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), normal) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); }
            }

            int V(Vector3 p, Vector3 n) { _v.Add(p); _n.Add(n); return _v.Count - 1; }

            public void Disc(int slot, Vector3 c, Vector3 normal, float r, int seg = 14)
            {
                var right = Vector3.Cross(Vector3.up, normal).normalized;
                int ci = V(c, normal);
                int first = _v.Count;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2f / seg;
                    V(c + (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * r, normal);
                }
                for (int k = 0; k < seg; k++) Tri(slot, ci, first + k, first + (k + 1) % seg, normal);
            }

            public void Rect(int slot, Vector3 c, Vector3 normal, float w, float h)
            {
                var right = Vector3.Cross(Vector3.up, normal).normalized * (w * 0.5f);
                var up = Vector3.up * (h * 0.5f);
                int a = V(c - right - up, normal), b = V(c + right - up, normal), d = V(c + right + up, normal), e = V(c - right + up, normal);
                Tri(slot, a, b, d, normal);
                Tri(slot, a, d, e, normal);
            }

            public Mesh ToMesh(string name, Vector3 pivot)
            {
                var verts = new Vector3[_v.Count];
                for (int i = 0; i < verts.Length; i++) verts[i] = _v[i] - pivot;
                var m = new Mesh { name = name };
                m.vertices = verts;
                m.normals = _n.ToArray();
                m.subMeshCount = 5;
                for (int i = 0; i < 5; i++) m.SetTriangles(_t[i], i, false);
                m.RecalculateBounds();
                return m;
            }
        }

        Dictionary<Vector2Int, int> BuildTrafficSignals(CityTrafficSystem sys)
        {
            var ids = new Dictionary<Vector2Int, int>();
            var ctl = _traffic.gameObject.AddComponent<CityTrafficSignals>();
            sys.signals = ctl;
            CityRuntimeMaterials.Ensure();
            var housingMat = CityRuntimeMaterials.SignalHousing;
            var root = new GameObject("Traffic Signals").transform;
            root.SetParent(_streets, false);
            float hw = roadWidth * 0.5f;
            Vector3[] approaches = { Vector3.forward, Vector3.left, Vector3.back, Vector3.right };

            for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
                for (int j = outskirtRings; j <= outskirtRings + blocksZ; j++)
                {
                    var C = new Vector3(RoadX(i), 0f, RoadZ(j));
                    // Offsets give a gentle green wave along both axes instead of the whole city switching at once.
                    float offset = Mathf.Repeat((i - outskirtRings) * 4.3f + (j - outskirtRings) * 7.1f, CityTrafficSignals.Cycle);
                    int id = ctl.Add(C, offset);
                    ids[new Vector2Int(i, j)] = id;

                    var housing = new CityMeshBuilder();
                    var lamps = new[] { new LampMesh(), new LampMesh() };
                    foreach (var f in approaches)
                    {
                        var r = Vector3.Cross(Vector3.up, f);
                        int axis = Mathf.Abs(f.z) > 0.5f ? 0 : 1, cross = 1 - axis;
                        // Far-right corner as the approaching driver sees it.
                        var foot = C + f * (hw + 1.0f) + r * (hw + 1.0f) + Vector3.up * Curb;
                        housing.AddPrism(foot, 0.24f, 0.45f, 10, housingMat, housingMat, new Vector2(2f, 2f), Vector2.zero);
                        housing.AddPrism(foot, 0.12f, 6.25f, 10, housingMat, housingMat, new Vector2(2f, 2f), Vector2.zero);
                        _streetSolid.AddPrism(foot, 0.17f, 6.3f, 8);
                        // Mast arm reaching out over the lanes.
                        float armY = 6.05f;
                        float armFrom = hw + 1.0f, armTo = 0.9f;
                        var armMid = C + f * (hw + 1.0f) + r * ((armFrom + armTo) * 0.5f) + Vector3.up * armY;
                        housing.AddBox(armMid, new Vector3(0.16f, 0.16f, armFrom - armTo), housingMat, YRot(r));
                        housing.AddBox(foot + Vector3.up * (armY - Curb + 0.25f), new Vector3(0.2f, 0.5f, 0.2f), housingMat);   // arm clamp
                        // Signal heads over each lane and one on the pole, facing the oncoming cars.
                        var face = -f;
                        foreach (float lat in new[] { roadWidth * 0.345f, roadWidth * 0.115f })
                            SignalHead(housing, lamps[axis], C + f * (hw + 1.0f) + r * lat + Vector3.up * (armY - 0.75f), face, housingMat, true);
                        SignalHead(housing, lamps[axis], foot + face * 0.3f + Vector3.up * 3.1f - r * 0.05f, face, housingMat, false);
                        // Pedestrian signals for the two crosswalks at this corner.
                        PedHead(housing, lamps[cross], foot - r * 0.24f + Vector3.up * 2.55f, -r, housingMat);
                        PedHead(housing, lamps[axis], foot - f * 0.24f + Vector3.up * 2.55f, -f, housingMat);
                    }
                    var go = Commit(housing, $"Signal_{i}_{j}", root, C);
                    if (go == null) continue;
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                    for (int axis = 0; axis < 2; axis++)
                    {
                        var mesh = lamps[axis].ToMesh($"SignalLamps_{i}_{j}_{axis}", C);
                        if (!saveGeneratedObjects) mesh.hideFlags = HideFlags.DontSave;
                        _generatedAssets.Add(mesh);
                        var lg = new GameObject(axis == 0 ? "Lamps N-S" : "Lamps E-W");
                        lg.transform.SetParent(go.transform, false);
                        lg.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = lg.AddComponent<MeshRenderer>();
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.sharedMaterials = new[]
                        {
                            CityRuntimeMaterials.SignalRedOff, CityRuntimeMaterials.SignalYellowOff, CityRuntimeMaterials.SignalGreenOff,
                            CityRuntimeMaterials.WalkOff, CityRuntimeMaterials.DontWalkOff,
                        };
                        ctl.signals[id].lamps[axis] = mr;
                    }
                }
            return ids;
        }

        /// <summary>Three-lamp signal head (red / yellow / green) with visors and a backplate.</summary>
        static void SignalHead(CityMeshBuilder b, LampMesh lamps, Vector3 center, Vector3 face, Material housing, bool backplate)
        {
            float rot = YRot(face);
            b.AddBox(center, new Vector3(0.36f, 1.02f, 0.26f), housing, rot);
            if (backplate) b.AddBox(center - face * 0.15f, new Vector3(0.62f, 1.28f, 0.03f), housing, rot);
            b.AddBox(center + Vector3.up * 0.58f, new Vector3(0.06f, 0.14f, 0.06f), housing, rot);
            for (int k = 0; k < 3; k++)
            {
                float y = 0.32f - k * 0.32f;
                var lc = center + face * 0.132f + Vector3.up * y;
                lamps.Disc(k, lc, face, 0.115f);
                b.AddBox(lc + face * 0.07f + Vector3.up * 0.125f, new Vector3(0.28f, 0.02f, 0.15f), housing, rot);   // visor
            }
        }

        /// <summary>Pedestrian signal: lit hand (don't walk) above a walking figure panel.</summary>
        static void PedHead(CityMeshBuilder b, LampMesh lamps, Vector3 center, Vector3 face, Material housing)
        {
            b.AddBox(center, new Vector3(0.34f, 0.42f, 0.2f), housing, YRot(face));
            lamps.Rect(4, center + face * 0.102f + Vector3.up * 0.09f, face, 0.24f, 0.15f);
            lamps.Rect(3, center + face * 0.102f - Vector3.up * 0.09f, face, 0.24f, 0.15f);
        }
    }
}
