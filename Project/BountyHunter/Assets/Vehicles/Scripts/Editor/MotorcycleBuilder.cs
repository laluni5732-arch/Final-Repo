using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CyberpunkCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Slot = CyberpunkCity.CityCarFactory.Slot;

namespace Vehicles.EditorTools
{
    /// <summary>
    /// Turns <c>Vehicles/Models/Motorcycle/Motor.fbx</c> (a static sport bike made of separate pieces with plain
    /// colour materials) into the game's motorbike (<see cref="CityBikeAsset"/>, loaded by CityCarFactory):
    ///  - baked to real size (about 2.1 m long), nose along +Z, tyres on y = 0,
    ///  - the two tyres become separate spinning wheels (tread → Tire slot, bladed rim → Rim slot, so the mechanic's
    ///    rims work), the handlebars become the steering "wheel" that turns with the front wheel,
    ///  - every other piece's material is mapped to a car material slot (bodywork → Paint, so it takes the paint
    ///    colour; seat → Seat; lens and glowing parts → headlights; screen → Glass; metal and black parts),
    ///  - the 765k-vertex wound shock is rebuilt as a plain cylinder, open single-sided panels get back faces,
    ///  - a far LOD is made, and the rider / pillion hip points are found on the saddle.
    /// Runs by itself once if the asset is missing; Tools ▸ Vehicles ▸ Build Motorcycle rebuilds it.
    /// </summary>
    public static class MotorcycleBuilder
    {
        public const string Source = "Assets/Vehicles/Models/Motorcycle/Motor.fbx";
        const string ResourcesFolder = "Assets/Vehicles/Resources/Vehicles";
        const string AssetPath = ResourcesFolder + "/Motorcycle.asset";
        /// <summary>The model is about 5.2 units long: 0.4 makes a 2.08 m sport bike with 0.34 m wheels.</summary>
        const float Scale = 0.4f;
        const int HeavyVerts = 60000;
        const float HeavyCell = 0.0035f, LodCell = 0.028f;
        static readonly Quaternion Rot = Quaternion.Euler(0f, 90f, 0f);   // model -X (nose) → +Z

        [InitializeOnLoadMethod]
        static void AutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(Source) && !File.Exists(AssetPath))
                {
                    try { Build(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            };
        }

        sealed class Part
        {
            public string name;
            public Mesh mesh;
            public Material[] mats;
            public Matrix4x4 toWorld;
            public Bounds wb;
        }

        /// <summary>Vertices (baked space) and triangles per slot.</summary>
        sealed class Data
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly SortedDictionary<int, List<int>> tris = new SortedDictionary<int, List<int>>();
            public List<int> T(Slot s)
            {
                if (!tris.TryGetValue((int)s, out var l)) tris[(int)s] = l = new List<int>();
                return l;
            }
            public int Tris { get { int c = 0; foreach (var l in tris.Values) c += l.Count / 3; return c; } }

            public void Append(Data o)
            {
                int b = v.Count;
                v.AddRange(o.v);
                n.AddRange(o.n);
                foreach (var kv in o.tris)
                {
                    var l = T((Slot)kv.Key);
                    foreach (int i in kv.Value) l.Add(i + b);
                }
            }

            public Data Transformed(Func<Vector3, Vector3> p, Func<Vector3, Vector3> d)
            {
                var r = new Data();
                foreach (var x in v) r.v.Add(p(x));
                foreach (var x in n) r.n.Add(d(x).normalized);
                foreach (var kv in tris) r.tris[kv.Key] = new List<int>(kv.Value);
                return r;
            }
        }

        [MenuItem("Tools/Vehicles/Build Motorcycle")]
        public static void Build()
        {
            if (!File.Exists(Source)) { Debug.LogError("[Vehicles] " + Source + " is missing."); return; }
            var t0 = DateTime.Now;
            if (AssetImporter.GetAtPath(Source) is ModelImporter imp && !imp.isReadable)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (src == null) { Debug.LogError("[Vehicles] Couldn't load " + Source); return; }
            var inst = UnityEngine.Object.Instantiate(src);
            inst.hideFlags = HideFlags.HideAndDontSave;
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try { Bake(inst); }
            finally { UnityEngine.Object.DestroyImmediate(inst); }
            Debug.Log($"[Vehicles] Motorcycle built in {(DateTime.Now - t0).TotalSeconds:F1}s: {AssetPath}");
        }

        static void Bake(GameObject root)
        {
            var parts = new List<Part>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                parts.Add(new Part { name = mf.name, mesh = mf.sharedMesh, mats = mr.sharedMaterials, toWorld = mf.transform.localToWorldMatrix, wb = mr.bounds });
            }
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null)
                    parts.Add(new Part { name = smr.name, mesh = smr.sharedMesh, mats = smr.sharedMaterials, toWorld = smr.transform.localToWorldMatrix, wb = smr.bounds });
            if (parts.Count == 0) throw new Exception("No meshes in " + Source);

            // ---- the two tyres (nose is towards -X in the model)
            var tyres = parts.FindAll(p => p.name.StartsWith("Tyre", StringComparison.OrdinalIgnoreCase));
            if (tyres.Count != 2) throw new Exception("Expected two 'Tyre' pieces, found " + tyres.Count);
            tyres.Sort((a, b) => a.wb.center.x.CompareTo(b.wb.center.x));
            Part front = tyres[0], rear = tyres[1];
            float rFront = front.wb.size.y * 0.5f, rRear = rear.wb.size.y * 0.5f;
            float ground = Mathf.Min(front.wb.min.y, rear.wb.min.y);

            var all = parts[0].wb;
            foreach (var p in parts) all.Encapsulate(p.wb);
            var pivot = new Vector3(all.center.x, ground, (front.wb.center.z + rear.wb.center.z) * 0.5f);
            Vector3 P(Vector3 w) => Rot * (w - pivot) * Scale;   // model world → bike space
            Vector3 D(Vector3 w) => Rot * w;

            var frontAxle = P(front.wb.center);
            var rearAxle = P(rear.wb.center);
            float R = (rFront + rRear) * 0.5f * Scale;
            frontAxle.x = rearAxle.x = 0f;

            // ---- handlebars: the widest thin piece high up over the front wheel, and what sits right on it
            Part bar = null;
            foreach (var p in parts)
            {
                if (p.wb.center.x > front.wb.center.x + 0.9f || p.wb.center.y < front.wb.center.y + rFront * 1.6f) continue;
                if (p.wb.size.y > 0.45f || p.wb.size.z < 0.6f) continue;
                if (bar == null || p.wb.size.z > bar.wb.size.z) bar = p;
            }
            var barParts = new List<Part>();
            if (bar != null)
                foreach (var p in parts)
                    if (Mathf.Abs(p.wb.center.x - bar.wb.center.x) < 0.2f && Mathf.Abs(p.wb.center.y - bar.wb.center.y) < 0.05f && p.wb.size.y < 1.5f)
                        barParts.Add(p);

            // ---- gather
            var body = new Data();
            var frontW = new Data();
            var rearW = new Data();
            var bars = new Data();
            var seat = new Data();
            var tail = new Data();
            var log = new StringBuilder();
            foreach (var p in parts)
            {
                (bool front, Vector3 axle, float r)? tyre = null;
                if (p == front || p == rear) tyre = (p == front, p.wb.center, p.wb.size.y * 0.5f);
                bool heavy = p.mesh.vertexCount > HeavyVerts;
                string how = "";
                Data d = null;
                if (heavy)
                {
                    // The densely wound shock is rebuilt as a clean cylinder; anything else is clustered.
                    d = CylinderHull(p, P, D, out how);
                    if (d == null) { d = Cluster(Read(p, P, D, null), HeavyCell); how = "clustered " + how; }
                }
                else
                {
                    d = Read(p, P, D, tyre);
                    if (p != front && p != rear && IsOpen(d)) { d = TwoSided(d); how = "two-sided"; }
                }
                log.AppendLine($"  {p.name}: {p.mesh.vertexCount} → {d.v.Count} verts, {d.Tris} tris {how}");
                if (p == front) frontW.Append(d);
                else if (p == rear) rearW.Append(d);
                else if (barParts.Contains(p)) bars.Append(d);
                else
                {
                    body.Append(d);
                    if (p.name == "Plane.002") seat.Append(d);
                    if (p.name == "Seat back") tail.Append(d);
                }
            }

            // ---- wheels in wheel space (axle along X). Turned 180° about Y: the vehicle turns the wheels it draws
            //      on the left 180° back (cars mirror their left wheels that way), so the blades sweep the right way.
            var flip = Quaternion.Euler(0f, 180f, 0f);
            var frontLocal = frontW.Transformed(x => flip * (x - frontAxle), x => flip * x);
            var rearLocal = rearW.Transformed(x => flip * (x - rearAxle), x => flip * x);

            // ---- bars frame: Z down the fork towards the front axle, X to the right
            var barPivot = Vector3.zero;
            var barRot = Quaternion.identity;
            float grip = 0.2f;
            Data barsLocal = null;
            if (bars.v.Count > 0)
            {
                var bb = new Bounds(bars.v[0], Vector3.zero);
                foreach (var x in bars.v) bb.Encapsulate(x);
                barPivot = new Vector3(0f, bb.center.y, bb.center.z);
                var z = (frontAxle - barPivot).normalized;
                barRot = Quaternion.LookRotation(z, Vector3.Cross(z, Vector3.right));
                var inv = Quaternion.Inverse(barRot);
                barsLocal = bars.Transformed(x => inv * (x - barPivot), x => inv * x);
                grip = bar.wb.size.z * 0.5f * 0.86f * Scale;
            }

            // ---- rider: the low point of the saddle (between the tank and the tail), pillion behind on the tail
            var bodyBounds = new Bounds(body.v[0], Vector3.zero);
            foreach (var x in body.v) bodyBounds.Encapsulate(x);
            Vector3 hip;
            if (seat.v.Count > 0)
            {
                float zMin = float.MaxValue, zMax = float.MinValue;
                foreach (var x in seat.v) { zMin = Mathf.Min(zMin, x.z); zMax = Mathf.Max(zMax, x.z); }
                float span = zMax - zMin, best = float.MaxValue, bestZ = (zMin + zMax) * 0.5f;
                for (float z = zMin + span * 0.12f; z <= zMax - span * 0.25f; z += 0.02f)
                {
                    float top = TopAt(seat, z, 0.02f);
                    if (top > float.MinValue && top < best) { best = top; bestZ = z; }
                }
                hip = new Vector3(0f, (best < float.MaxValue ? best : R * 2.4f) + 0.1f, bestZ);
            }
            else hip = new Vector3(0f, R * 2.4f, (frontAxle.z + rearAxle.z) * 0.5f - 0.1f);
            float pz = hip.z - 0.44f;
            var both = new Data();
            both.Append(seat);
            both.Append(tail);
            float ptop = TopAt(both, pz, 0.05f);
            var pillion = new Vector3(0f, ptop > float.MinValue ? Mathf.Clamp(ptop + 0.1f, hip.y, hip.y + 0.22f) : hip.y + 0.1f, pz);
            var eye = hip + new Vector3(0f, 0.66f, 0.22f);

            // ---- far LOD: everything, thinned hard
            var lodAll = new Data();
            lodAll.Append(body);
            lodAll.Append(frontW);
            lodAll.Append(rearW);
            lodAll.Append(bars);
            var lod = Cluster(lodAll, LodCell);

            // ---- save
            Ensure(ResourcesFolder);
            var asset = AssetDatabase.LoadAssetAtPath<CityBikeAsset>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CityBikeAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetPath))
                if (o is Mesh) UnityEngine.Object.DestroyImmediate(o, true);

            asset.body = Save(asset, body, "Motorcycle Body", out asset.bodySlots);
            asset.lod = Save(asset, lod, "Motorcycle LOD", out asset.lodSlots);
            asset.frontWheel = Save(asset, frontLocal, "Motorcycle Front Wheel", out asset.frontWheelSlots);
            asset.rearWheel = Save(asset, rearLocal, "Motorcycle Rear Wheel", out asset.rearWheelSlots);
            asset.bars = barsLocal != null ? Save(asset, barsLocal, "Motorcycle Handlebars", out asset.barSlots) : null;
            if (barsLocal == null) asset.barSlots = new int[0];

            asset.length = all.size.x * Scale;
            asset.width = all.size.z * Scale;
            asset.height = (all.max.y - ground) * Scale;
            asset.wheelRadius = R;
            asset.frontAxleZ = frontAxle.z;
            asset.rearAxleZ = rearAxle.z;
            asset.barPivot = barPivot;
            asset.barRotation = barRot;
            asset.gripHalfWidth = grip;
            asset.riderHip = hip;
            asset.pillionHip = pillion;
            asset.riderEye = eye;
            asset.mass = 300f;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Vehicles] Motorcycle: {asset.length:F2} x {asset.width:F2} x {asset.height:F2} m, wheels r {R:F3} at z {frontAxle.z:F2} / {rearAxle.z:F2}, " +
                      $"bars {barParts.Count} pieces at {barPivot} grip ±{grip:F2}, hip {hip} pillion {pillion}\n" +
                      $"  body {body.v.Count} verts / {body.Tris} tris, lod {lod.v.Count} / {lod.Tris}, wheels {frontW.v.Count} + {rearW.v.Count}\n" + log);
        }

        // ================================================================== reading

        /// <summary>One piece in bike space, every submesh mapped to a slot (tyres split into tread and rim).</summary>
        static Data Read(Part p, Func<Vector3, Vector3> P, Func<Vector3, Vector3> D, (bool front, Vector3 axle, float r)? tyre, int skipSub = -1)
        {
            var d = new Data();
            var mesh = p.mesh;
            var verts = mesh.vertices;
            var normals = mesh.normals;
            bool hasN = normals != null && normals.Length == verts.Length;
            var world = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                world[i] = p.toWorld.MultiplyPoint3x4(verts[i]);
                d.v.Add(P(world[i]));
                d.n.Add(hasN ? D(p.toWorld.MultiplyVector(normals[i])).normalized : Vector3.up);
            }
            bool flipWinding = p.toWorld.determinant < 0f;
            float tread = 0f;
            if (tyre.HasValue) tread = TreadRadius(mesh, world, tyre.Value.axle, tyre.Value.r);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (s == skipSub) continue;
                var tris = mesh.GetTriangles(s);
                var mat = s < p.mats.Length ? p.mats[s] : null;
                var slot = tyre.HasValue ? Slot.Tire : Classify(p.name, mat, s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    var use = slot;
                    if (tyre.HasValue)
                    {
                        var cen = (world[a] + world[b] + world[c]) / 3f - tyre.Value.axle;
                        float rr = new Vector2(cen.x, cen.y).magnitude;
                        use = rr >= tread ? Slot.Tire : Slot.Rim;
                    }
                    var l = d.T(use);
                    if (flipWinding) { l.Add(a); l.Add(c); l.Add(b); }
                    else { l.Add(a); l.Add(b); l.Add(c); }
                }
            }
            if (!hasN) Renormal(d);
            return d;
        }

        /// <summary>
        /// A dense piece whose main material fills a cylinder (the shock's tightly wound coil: ~450k vertices of
        /// windings a millimetre apart) is rebuilt as a capped cylinder of the same size along the same axis, which
        /// looks the same at any distance; its other materials (the bands round it) are kept as they are. Null if
        /// the main material doesn't fill a cylinder.
        /// </summary>
        static Data CylinderHull(Part p, Func<Vector3, Vector3> P, Func<Vector3, Vector3> D, out string how)
        {
            how = "";
            var mesh = p.mesh;
            int main = 0, most = -1;
            for (int sIdx = 0; sIdx < mesh.subMeshCount; sIdx++)
            {
                int c = (int)mesh.GetSubMesh(sIdx).indexCount;
                if (c > most) { most = c; main = sIdx; }
            }
            var local = mesh.vertices;
            var used = new HashSet<int>(mesh.GetTriangles(main));
            var w = new List<Vector3>(used.Count);
            var mean = Vector3.zero;
            foreach (int i in used) { var x = p.toWorld.MultiplyPoint3x4(local[i]); w.Add(x); mean += x; }
            if (w.Count < 1000) return null;
            mean /= w.Count;
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var x in w)
            {
                var d = x - mean;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            var axis = new Vector3(1f, 0.7f, 0.3f).normalized;
            for (int it = 0; it < 60; it++)
            {
                var a2 = new Vector3((float)(xx * axis.x + xy * axis.y + xz * axis.z), (float)(xy * axis.x + yy * axis.y + yz * axis.z), (float)(xz * axis.x + yz * axis.y + zz * axis.z));
                if (a2.sqrMagnitude < 1e-20f) return null;
                axis = a2.normalized;
            }
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(axis, u);
            float aMin = float.MaxValue, aMax = float.MinValue;
            var rs = new float[w.Count];
            var ax = new float[w.Count];
            for (int i = 0; i < w.Count; i++)
            {
                var d = w[i] - mean;
                ax[i] = Vector3.Dot(d, axis);
                rs[i] = Vector3.ProjectOnPlane(d, axis).magnitude;
                aMin = Mathf.Min(aMin, ax[i]); aMax = Mathf.Max(aMax, ax[i]);
            }
            float len = aMax - aMin;
            const int Bins = 10;
            var binMax = new float[Bins];
            for (int i = 0; i < w.Count; i++)
            {
                int b = Mathf.Clamp((int)((ax[i] - aMin) / Mathf.Max(1e-5f, len) * Bins), 0, Bins - 1);
                binMax[b] = Mathf.Max(binMax[b], rs[i]);
            }
            var sorted = (float[])rs.Clone();
            Array.Sort(sorted);
            float radius = sorted[Mathf.Min(sorted.Length - 1, (int)(sorted.Length * 0.985f))];
            float lo = float.MaxValue, hi = 0f;
            for (int b = 1; b < Bins - 1; b++) { lo = Mathf.Min(lo, binMax[b]); hi = Mathf.Max(hi, binMax[b]); }
            how = $"(not a cylinder: radius {radius:F3}, length {len:F3}, profile {lo:F3}..{hi:F3})";
            if (len < radius * 2f || hi > lo * 1.2f) return null;

            var slot = Classify(p.name, main < p.mats.Length ? p.mats[main] : null, main);
            var r = new Data();
            var l = r.T(slot);
            const int Sides = 28;
            for (int end = 0; end < 2; end++)
                for (int k = 0; k < Sides; k++)
                {
                    float th = k * Mathf.PI * 2f / Sides;
                    var dir = u * Mathf.Cos(th) + v * Mathf.Sin(th);
                    r.v.Add(P(mean + axis * (end == 0 ? aMin : aMax) + dir * radius));
                    r.n.Add(D(dir).normalized);
                }
            for (int k = 0; k < Sides; k++)
            {
                int a = k, b = (k + 1) % Sides, c = a + Sides, d = b + Sides;
                l.Add(a); l.Add(c); l.Add(b);
                l.Add(b); l.Add(c); l.Add(d);
            }
            // the side faces outwards
            var sf = Vector3.Cross(r.v[l[1]] - r.v[l[0]], r.v[l[2]] - r.v[l[0]]);
            if (Vector3.Dot(sf, r.n[l[0]]) < 0f)
                for (int i = 0; i < l.Count; i += 3) { int tmp = l[i + 1]; l[i + 1] = l[i + 2]; l[i + 2] = tmp; }
            // caps
            for (int end = 0; end < 2; end++)
            {
                var nrm = end == 0 ? -axis : axis;
                var cen = mean + axis * (end == 0 ? aMin : aMax);
                int centre = r.v.Count;
                r.v.Add(P(cen));
                r.n.Add(D(nrm).normalized);
                int ring = r.v.Count;
                for (int k = 0; k < Sides; k++)
                {
                    float th = k * Mathf.PI * 2f / Sides;
                    r.v.Add(P(cen + (u * Mathf.Cos(th) + v * Mathf.Sin(th)) * radius));
                    r.n.Add(D(nrm).normalized);
                }
                for (int k = 0; k < Sides; k++)
                {
                    int a = ring + k, b = ring + (k + 1) % Sides;
                    var f = Vector3.Cross(r.v[a] - r.v[centre], r.v[b] - r.v[centre]);
                    if (Vector3.Dot(f, r.n[centre]) >= 0f) { l.Add(centre); l.Add(a); l.Add(b); }
                    else { l.Add(centre); l.Add(b); l.Add(a); }
                }
            }

            // the piece's other materials, as they are
            if (mesh.subMeshCount > 1) r.Append(Compact(Read(p, P, D, null, main)));
            how = $"(main material rebuilt as a cylinder r {radius * Scale:F3} x {len * Scale:F3} m)";
            return r;
        }

        /// <summary>Drops the vertices no triangle uses.</summary>
        static Data Compact(Data d)
        {
            var map = new Dictionary<int, int>();
            var r = new Data();
            foreach (var kv in d.tris)
            {
                var l = r.T((Slot)kv.Key);
                foreach (int i in kv.Value)
                {
                    if (!map.TryGetValue(i, out int j))
                    {
                        j = r.v.Count;
                        map[i] = j;
                        r.v.Add(d.v[i]);
                        r.n.Add(d.n[i]);
                    }
                    l.Add(j);
                }
            }
            return r;
        }

        /// <summary>
        /// Where the rubber starts: the emptiest radius between the rim and the tread (fewest triangle centres),
        /// searched from 60% to 88% of the tyre's radius.
        /// </summary>
        static float TreadRadius(Mesh mesh, Vector3[] world, Vector3 axle, float r)
        {
            const int Bins = 28;
            var count = new int[Bins];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    var cen = (world[tris[i]] + world[tris[i + 1]] + world[tris[i + 2]]) / 3f - axle;
                    float f = new Vector2(cen.x, cen.y).magnitude / r;
                    int b = Mathf.FloorToInt((f - 0.6f) / 0.28f * Bins);
                    if (b >= 0 && b < Bins) count[b]++;
                }
            }
            int best = Bins - 1;
            for (int b = Bins - 1; b >= 0; b--) if (count[b] < count[best]) best = b;
            return r * (0.6f + (best + 0.5f) / Bins * 0.28f);
        }

        /// <summary>Which car material slot a piece's material becomes.</summary>
        static Slot Classify(string part, Material m, int sub)
        {
            string mn = m != null ? m.name : "";
            if (part == "Plane.002") return Slot.Seat;                       // the saddle
            if (part == "The front")
            {
                if (mn.StartsWith("Material.002")) return Slot.Glass;       // the screen
                if (mn.StartsWith("Material.001")) return Slot.Head;        // the lens under the nose
                return Slot.Paint;
            }
            if (m != null && m.IsKeywordEnabled("_EMISSION"))
                return part.StartsWith("Spiral") ? Slot.Head : Slot.Screen;   // the headlight / the glowing engine bits
            var c = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m != null && m.HasProperty("_Color") ? m.color : Color.gray;
            Color.RGBToHSV(c, out _, out float sat, out float val);
            float smooth = m != null && m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : m != null && m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;
            if (val < 0.02f) return smooth >= 0.55f ? Slot.Paint : Slot.Trim;   // the black bodywork takes the paint
            if (sat > 0.35f && val > 0.15f) return Slot.Paint;                 // the coloured shock spring matches the paint
            if (val > 0.5f) return Slot.Chrome;
            if (val > 0.25f) return Slot.Under;
            return Slot.Trim;
        }

        static void Renormal(Data d)
        {
            for (int i = 0; i < d.n.Count; i++) d.n[i] = Vector3.zero;
            foreach (var l in d.tris.Values)
                for (int i = 0; i + 2 < l.Count; i += 3)
                {
                    var f = Vector3.Cross(d.v[l[i + 1]] - d.v[l[i]], d.v[l[i + 2]] - d.v[l[i]]);
                    d.n[l[i]] += f; d.n[l[i + 1]] += f; d.n[l[i + 2]] += f;
                }
            for (int i = 0; i < d.n.Count; i++) d.n[i] = d.n[i].sqrMagnitude > 1e-12f ? d.n[i].normalized : Vector3.up;
        }

        // ================================================================== geometry helpers

        /// <summary>
        /// Vertex clustering: snaps vertices to a grid (keeping the facing apart so hard edges stay hard), merges
        /// each cell's vertices into one and drops the triangles that collapse.
        /// </summary>
        static Data Cluster(Data src, float cell)
        {
            var r = new Data();
            var map = new Dictionary<long, int>(src.v.Count / 4);
            var remap = new int[src.v.Count];
            var sumP = new List<Vector3>();
            var sumN = new List<Vector3>();
            var cnt = new List<int>();
            for (int i = 0; i < src.v.Count; i++)
            {
                var p = src.v[i];
                var n = src.n[i];
                long x = Mathf.FloorToInt(p.x / cell) + 50000, y = Mathf.FloorToInt(p.y / cell) + 50000, z = Mathf.FloorToInt(p.z / cell) + 50000;
                long key = ((x * 100003L + y) * 100003L + z) * 8 + Facing(n);
                if (!map.TryGetValue(key, out int id))
                {
                    id = sumP.Count;
                    map[key] = id;
                    sumP.Add(Vector3.zero); sumN.Add(Vector3.zero); cnt.Add(0);
                }
                sumP[id] += p; sumN[id] += n; cnt[id]++;
                remap[i] = id;
            }
            for (int i = 0; i < sumP.Count; i++)
            {
                r.v.Add(sumP[i] / cnt[i]);
                r.n.Add(sumN[i].sqrMagnitude > 1e-12f ? sumN[i].normalized : Vector3.up);
            }
            var seen = new HashSet<(int, int, int)>();
            foreach (var kv in src.tris)
            {
                var l = r.T((Slot)kv.Key);
                seen.Clear();
                for (int i = 0; i + 2 < kv.Value.Count; i += 3)
                {
                    int a = remap[kv.Value[i]], b = remap[kv.Value[i + 1]], c = remap[kv.Value[i + 2]];
                    if (a == b || b == c || a == c) continue;
                    // the same triangle twice (any rotation of it)
                    var k = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
                    if (!seen.Add(k)) continue;
                    l.Add(a); l.Add(b); l.Add(c);
                }
            }
            return r;
        }

        static int Facing(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return n.x >= 0f ? 0 : 1;
            if (ay >= az) return n.y >= 0f ? 2 : 3;
            return n.z >= 0f ? 4 : 5;
        }

        /// <summary>A piece with lots of edges used by only one triangle (a sheet, not a closed shape).</summary>
        static bool IsOpen(Data d)
        {
            var weld = new Dictionary<Vector3Int, int>();
            var id = new int[d.v.Count];
            for (int i = 0; i < d.v.Count; i++)
            {
                var k = Vector3Int.RoundToInt(d.v[i] * 20000f);
                if (!weld.TryGetValue(k, out int w)) weld[k] = w = weld.Count;
                id[i] = w;
            }
            var edges = new Dictionary<long, int>();
            int total = 0;
            foreach (var l in d.tris.Values)
                for (int i = 0; i + 2 < l.Count; i += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = id[l[i + e]], b = id[l[i + (e + 1) % 3]];
                        long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                        edges.TryGetValue(key, out int c);
                        edges[key] = c + 1;
                        total++;
                    }
            int boundary = 0;
            foreach (var c in edges.Values) if (c == 1) boundary++;
            return total > 0 && boundary > edges.Count * 0.02f;
        }

        /// <summary>Adds the back faces (own vertices with flipped normals, nudged in a hair).</summary>
        static Data TwoSided(Data d)
        {
            var r = new Data();
            r.Append(d);
            int b = r.v.Count;
            for (int i = 0; i < d.v.Count; i++) { r.v.Add(d.v[i] - d.n[i] * 0.0006f); r.n.Add(-d.n[i]); }
            foreach (var kv in d.tris)
            {
                var l = r.T((Slot)kv.Key);
                for (int i = 0; i + 2 < kv.Value.Count; i += 3) { l.Add(kv.Value[i] + b); l.Add(kv.Value[i + 2] + b); l.Add(kv.Value[i + 1] + b); }
            }
            return r;
        }

        /// <summary>Highest upward-facing surface of <paramref name="d"/> within <paramref name="half"/> of z on the centre line.</summary>
        static float TopAt(Data d, float z, float half)
        {
            float top = float.MinValue;
            for (int i = 0; i < d.v.Count; i++)
            {
                var p = d.v[i];
                if (Mathf.Abs(p.z - z) > half || Mathf.Abs(p.x) > 0.12f || d.n[i].y < 0.5f) continue;
                if (p.y > top) top = p.y;
            }
            return top;
        }

        // ================================================================== saving

        static Mesh Save(CityBikeAsset asset, Data d, string name, out int[] slots)
        {
            var mesh = new Mesh { name = name, indexFormat = d.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(d.v);
            mesh.SetNormals(d.n);
            var uv = new List<Vector2>(d.v.Count);
            for (int i = 0; i < d.v.Count; i++)
            {
                var p = d.v[i];
                var n = d.n[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                uv.Add(ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
            }
            mesh.SetUVs(0, uv);
            var used = new List<int>();
            foreach (var kv in d.tris) if (kv.Value.Count > 0) used.Add(kv.Key);
            mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) mesh.SetTriangles(d.tris[used[i]], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            slots = used.ToArray();
            AssetDatabase.AddObjectToAsset(mesh, asset);
            return mesh;
        }

        static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int cut = folder.LastIndexOf('/');
            string parent = folder.Substring(0, cut);
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(cut + 1));
        }
    }
}
