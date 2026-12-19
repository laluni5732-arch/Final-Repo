using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = Characters.SoldierBuilder.B;

namespace Characters
{
    /// <summary>
    /// Turns <c>Assets/character_colored.ply</c> (a scan of the daughter: one million vertex-coloured points in a single
    /// shell, arms hanging at her sides, no skeleton, no UVs) into a character the game can use as the final boss, in
    /// the memory films and as a playable hunter:
    ///  - the scan is read directly and decimated by vertex clustering (finer cells on the face and hands, opposite-facing
    ///    surfaces in one cell kept apart so thin cloth doesn't collapse),
    ///  - the colours of all million points are baked into a texture (one small atlas cell per triangle, triangles in
    ///    spatial order so mip levels blend neighbours),
    ///  - each vertex is assigned to a body region with capsules round a hand-placed skeleton plus its normal (so a hand
    ///    resting on a thigh stays with the hand), smooth weights are kept inside the region,
    ///  - the arms are swung up into a T-pose (what first-person arms and the procedural animation expect) and the few
    ///    triangles that joined a hand to a thigh are dropped,
    ///  - and it's saved as <c>Characters/Models/Daughter/Daughter.prefab</c> with a humanoid avatar and a hidden
    ///    CharacterDefinition (<c>Characters/Resources/Characters/Daughter.asset</c>).
    /// Runs by itself once if the prefab is missing; Tools ▸ Characters ▸ Build Daughter Character rebuilds it.
    /// </summary>
    public static class DaughterBuilder
    {
        public const string Source = "Assets/character_colored.ply";
        const string Folder = "Assets/Characters/Models/Daughter";
        public const string PrefabPath = Folder + "/Daughter.prefab";
        const string MeshPath = Folder + "/Daughter Mesh.asset";
        const string AvatarPath = Folder + "/Daughter Avatar.asset";
        const string TexPath = Folder + "/Daughter Albedo.png";
        const string MatPath = Folder + "/Daughter.mat";
        public const string DefPath = "Assets/Characters/Resources/Characters/Daughter.asset";
        const int MaxTriangles = 65000;
        const int Cell = 8;            // atlas texels per triangle, square
        const float HeadY = 1.56f;     // finer clustering above this (face, hair)

        [InitializeOnLoadMethod]
        static void AutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(Source) && (!File.Exists(PrefabPath) || !File.Exists(DefPath)))
                {
                    try { Build(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            };
        }

        [MenuItem("Tools/Characters/Build Daughter Character")]
        public static void Build()
        {
            if (!File.Exists(Source)) { Debug.LogError("[Characters] " + Source + " is missing."); return; }
            var t0 = DateTime.Now;
            var src = ReadPly(Source);
            Debug.Log($"[Characters] Daughter scan: {src.p.Length} vertices, {src.tri.Length / 3} triangles");
            Dec dec = null;
            float cell = 0.0085f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                dec = Cluster(src, cell);
                if (dec.tri.Length / 3 <= MaxTriangles) break;
                cell *= 1.1f;
            }
            Debug.Log($"[Characters] Daughter decimated (cell {cell * 1000f:F1} mm): {dec.v.Length} vertices, {dec.tri.Length / 3} triangles");
            var r = Rig(dec);
            var tex = Bake(src, dec, r);
            Save(r, tex);
            AddFirstPersonHands();
            MakeDefinition();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Characters] Daughter built in {(DateTime.Now - t0).TotalSeconds:F1}s: {PrefabPath}");
        }

        // ================================================================== PLY

        sealed class Ply
        {
            public Vector3[] p, n;
            public Color32[] c;
            public int[] tri;
        }

        static int SizeOf(string type)
        {
            switch (type)
            {
                case "char": case "uchar": case "int8": case "uint8": return 1;
                case "short": case "ushort": case "int16": case "uint16": return 2;
                case "int": case "uint": case "float": case "int32": case "uint32": case "float32": return 4;
                case "double": case "float64": return 8;
                default: throw new FormatException("PLY: unknown type " + type);
            }
        }

        /// <summary>Binary little-endian PLY with float x y z nx ny nz and uchar red green blue; faces as uchar-counted int lists.</summary>
        static Ply ReadPly(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var marker = Encoding.ASCII.GetBytes("end_header");
            int he = -1;
            for (int i = 0; i + marker.Length < Math.Min(bytes.Length, 1 << 16) && he < 0; i++)
            {
                int k = 0;
                while (k < marker.Length && bytes[i + k] == marker[k]) k++;
                if (k == marker.Length) he = i;
            }
            if (he < 0) throw new FormatException("PLY: no end_header");
            var header = Encoding.ASCII.GetString(bytes, 0, he).Replace("\r", "").Split('\n');
            int pos = he + marker.Length;
            if (bytes[pos] == '\r') pos++;
            if (bytes[pos] == '\n') pos++;

            int nv = 0, nf = 0, stride = 0;
            string element = null;
            var off = new Dictionary<string, int>();
            int countSize = 1, indexSize = 4;
            foreach (var line in header)
            {
                var t = line.Trim().Split(' ');
                if (t.Length == 0) continue;
                if (t[0] == "format" && t.Length > 1 && t[1] != "binary_little_endian") throw new FormatException("PLY: only binary_little_endian is supported");
                if (t[0] == "element") { element = t[1]; if (element == "vertex") nv = int.Parse(t[2]); else if (element == "face") nf = int.Parse(t[2]); }
                else if (t[0] == "property" && element == "vertex") { off[t[t.Length - 1]] = stride; stride += SizeOf(t[1]); }
                else if (t[0] == "property" && element == "face" && t[1] == "list") { countSize = SizeOf(t[2]); indexSize = SizeOf(t[3]); }
            }
            foreach (var need in new[] { "x", "y", "z", "red", "green", "blue" })
                if (!off.ContainsKey(need)) throw new FormatException("PLY: vertex has no " + need);
            bool hasN = off.ContainsKey("nx") && off.ContainsKey("ny") && off.ContainsKey("nz");

            var ply = new Ply { p = new Vector3[nv], n = new Vector3[nv], c = new Color32[nv] };
            int ox = off["x"], oy = off["y"], oz = off["z"], or = off["red"], og = off["green"], ob = off["blue"];
            int onx = hasN ? off["nx"] : 0, ony = hasN ? off["ny"] : 0, onz = hasN ? off["nz"] : 0;
            for (int i = 0; i < nv; i++)
            {
                int b = pos + i * stride;
                ply.p[i] = new Vector3(BitConverter.ToSingle(bytes, b + ox), BitConverter.ToSingle(bytes, b + oy), BitConverter.ToSingle(bytes, b + oz));
                if (hasN) ply.n[i] = new Vector3(BitConverter.ToSingle(bytes, b + onx), BitConverter.ToSingle(bytes, b + ony), BitConverter.ToSingle(bytes, b + onz));
                ply.c[i] = new Color32(bytes[b + or], bytes[b + og], bytes[b + ob], 255);
            }
            pos += nv * stride;
            var tri = new List<int>(nf * 3);
            var corner = new List<int>(8);
            for (int f = 0; f < nf; f++)
            {
                int cnt = countSize == 1 ? bytes[pos] : countSize == 2 ? BitConverter.ToUInt16(bytes, pos) : BitConverter.ToInt32(bytes, pos);
                pos += countSize;
                corner.Clear();
                for (int k = 0; k < cnt; k++)
                {
                    corner.Add(indexSize == 4 ? BitConverter.ToInt32(bytes, pos) : indexSize == 2 ? BitConverter.ToUInt16(bytes, pos) : bytes[pos]);
                    pos += indexSize;
                }
                // Mirroring X (right → left handed) flips the winding: swap two corners.
                for (int k = 1; k + 1 < corner.Count; k++) { tri.Add(corner[0]); tri.Add(corner[k + 1]); tri.Add(corner[k]); }
            }
            ply.tri = tri.ToArray();

            // Centre on the head, feet on y = 0, mirror X (the scan is right-handed: its +X is her left).
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in ply.p) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            float hx0 = float.MaxValue, hx1 = float.MinValue;
            foreach (var p in ply.p) if (p.y > maxY - 0.25f * (maxY - minY) / 1.89f) { hx0 = Mathf.Min(hx0, p.x); hx1 = Mathf.Max(hx1, p.x); }
            float cx = (hx0 + hx1) * 0.5f;
            float k2 = 1.891f / Mathf.Max(0.01f, maxY - minY);   // the joint table below is in metres for a 1.891 m scan
            for (int i = 0; i < nv; i++)
            {
                var p = ply.p[i];
                ply.p[i] = new Vector3(-(p.x - cx) * k2, (p.y - minY) * k2, p.z * k2);
                var n = ply.n[i];
                n = new Vector3(-n.x, n.y, n.z);
                ply.n[i] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.zero;
            }
            if (!hasN) ComputeNormals(ply);
            return ply;
        }

        static void ComputeNormals(Ply ply)
        {
            var n = new Vector3[ply.p.Length];
            for (int t = 0; t < ply.tri.Length; t += 3)
            {
                int a = ply.tri[t], b = ply.tri[t + 1], c = ply.tri[t + 2];
                var fn = Vector3.Cross(ply.p[b] - ply.p[a], ply.p[c] - ply.p[a]);
                n[a] += fn; n[b] += fn; n[c] += fn;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].sqrMagnitude > 1e-20f ? n[i].normalized : Vector3.up;
            ply.n = n;
        }

        // ================================================================== skeleton (scan pose, metres, Unity axes)

        // Measured from the scan: arms hanging, hands resting by the thighs (her left hand holds a strap).
        static Vector3 S(float x, float y, float z) => new Vector3(-x, y, z);   // table is in the scan's own (mirrored) X

        static Vector3[] RestJoints(out Vector3 tipL, out Vector3 tipR)
        {
            var J = new Vector3[(int)B.Count];
            J[(int)B.Hips] = S(0f, 1.00f, -0.01f);
            J[(int)B.Spine] = S(0f, 1.12f, -0.02f);
            J[(int)B.Spine1] = S(0f, 1.24f, -0.03f);
            J[(int)B.Spine2] = S(0f, 1.36f, -0.03f);
            J[(int)B.Neck] = S(0f, 1.555f, -0.04f);
            J[(int)B.Head] = S(0f, 1.63f, -0.03f);
            J[(int)B.HeadTop] = S(0f, 1.89f, -0.01f);
            // Her left = the scan's +X.
            J[(int)B.LShoulder] = S(0.05f, 1.50f, -0.04f);
            J[(int)B.LArm] = S(0.155f, 1.45f, -0.03f);
            J[(int)B.LForeArm] = S(0.215f, 1.21f, -0.05f);
            J[(int)B.LHand] = S(0.245f, 0.95f, 0.0f);
            tipL = S(0.26f, 0.83f, 0.02f);
            J[(int)B.RShoulder] = S(-0.05f, 1.50f, -0.04f);
            J[(int)B.RArm] = S(-0.16f, 1.45f, -0.03f);
            J[(int)B.RForeArm] = S(-0.25f, 1.21f, -0.03f);
            J[(int)B.RHand] = S(-0.235f, 0.99f, 0.08f);
            tipR = S(-0.21f, 0.87f, 0.11f);
            J[(int)B.LUpLeg] = S(0.095f, 0.98f, 0f);
            J[(int)B.LLeg] = S(0.125f, 0.645f, 0.03f);
            J[(int)B.LFoot] = S(0.21f, 0.11f, -0.02f);
            J[(int)B.LToe] = S(0.21f, 0.03f, 0.07f);
            J[(int)B.LToeEnd] = S(0.21f, 0.02f, 0.15f);
            J[(int)B.RUpLeg] = S(-0.095f, 0.98f, 0f);
            J[(int)B.RLeg] = S(-0.153f, 0.645f, 0.06f);
            J[(int)B.RFoot] = S(-0.16f, 0.11f, -0.02f);
            J[(int)B.RToe] = S(-0.16f, 0.03f, 0.07f);
            J[(int)B.RToeEnd] = S(-0.16f, 0.02f, 0.15f);

            // Fingers: not separately modelled in the scan, but first-person arms and the avatar want them. Placed in
            // the hand (palm facing the thigh, thumb forward); the flesh itself skins to the hand.
            foreach (int s in new[] { -1, 1 })
            {
                var w = J[(int)Side(B.LHand, s)];
                var tip = s < 0 ? tipL : tipR;
                var d = tip - w;
                float L = d.magnitude;
                var dn = d / L;
                var fwd = Vector3.ProjectOnPlane(Vector3.forward, dn).normalized;
                var inward = Vector3.ProjectOnPlane(new Vector3(-s, 0f, 0f), dn).normalized;
                void Finger(B first, B end, Vector3 start, Vector3 dir, float len)
                {
                    for (int k = 0; k < 3; k++) J[(int)first + k] = start + dir * (len * k / 3f);
                    J[(int)end] = start + dir * len;
                }
                Finger(Side(B.LIndex1, s), SideEnd(B.LIndexEnd, s), w + dn * 0.5f * L + fwd * 0.02f, dn, 0.48f * L);
                Finger(Side(B.LMiddle1, s), SideEnd(B.LMiddleEnd, s), w + dn * 0.53f * L + fwd * 0.004f, dn, 0.5f * L);
                Finger(Side(B.LPinky1, s), SideEnd(B.LPinkyEnd, s), w + dn * 0.47f * L - fwd * 0.022f, dn, 0.4f * L);
                Finger(Side(B.LThumb1, s), SideEnd(B.LThumbEnd, s), w + dn * 0.16f * L + fwd * 0.024f + inward * 0.012f, (dn + fwd).normalized, 0.36f * L);
            }
            return J;
        }

        static B Side(B left, int side) => side < 0 ? left : left + (B.RShoulder - B.LShoulder);
        static B SideLeg(B left, int side) => side < 0 ? left : left + (B.RUpLeg - B.LUpLeg);
        static B SideEnd(B left, int side) => side < 0 ? left : left + (B.RThumbEnd - B.LThumbEnd);

        static float Radius(int b)
        {
            switch ((B)b)
            {
                case B.Hips: return 0.15f;
                case B.Spine: case B.Spine1: case B.Spine2: return 0.15f;
                case B.Neck: return 0.06f;
                case B.Head: return 0.12f;
                case B.LShoulder: case B.RShoulder: return 0.08f;
                case B.LArm: case B.RArm: return 0.10f;
                case B.LForeArm: case B.RForeArm: return 0.09f;
                case B.LHand: case B.RHand: return 0.05f;
                case B.LUpLeg: case B.RUpLeg: return 0.085f;
                case B.LLeg: case B.RLeg: return 0.065f;
                case B.LFoot: case B.RFoot: return 0.06f;
                default: return 0.04f;
            }
        }

        // ================================================================== decimation

        sealed class Dec
        {
            public Vector3[] v, n;   // cluster position / normal
            public int[] tri;        // cluster triangles
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b, out Vector3 closest)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude));
            closest = a + ab * t;
            return (p - closest).magnitude;
        }

        static Dec Cluster(Ply src, float body)
        {
            var J = RestJoints(out var tipL, out var tipR);
            Vector3 wl = J[(int)B.LHand], wr = J[(int)B.RHand];
            int nv = src.p.Length;
            var key = new long[nv];
            var cellN = new Dictionary<long, Vector3>(nv / 4);
            for (int i = 0; i < nv; i++)
            {
                var p = src.p[i];
                int level = 0;
                float cs = body;
                if (p.y > HeadY) { level = 1; cs = body * 0.62f; }
                else if (SegDist(p, wl, tipL, out _) < 0.1f || SegDist(p, wr, tipR, out _) < 0.1f) { level = 2; cs = body * 0.6f; }
                long ix = Mathf.FloorToInt((p.x + 4f) / cs), iy = Mathf.FloorToInt((p.y + 1f) / cs), iz = Mathf.FloorToInt((p.z + 4f) / cs);
                long k = ((level * 4096L + ix) * 4096L + iy) * 4096L + iz;
                key[i] = k;
                cellN.TryGetValue(k, out var acc);
                cellN[k] = acc + src.n[i];
            }
            // Within a cell, opposite-facing surfaces (both sides of a sleeve hem, a finger) become separate vertices.
            var index = new Dictionary<long, int>(nv / 4);
            var sumP = new List<Vector3>(nv / 8);
            var sumN = new List<Vector3>(nv / 8);
            var cnt = new List<int>(nv / 8);
            var of = new int[nv];
            for (int i = 0; i < nv; i++)
            {
                var refN = cellN[key[i]];
                long k = key[i] * 2 + (Vector3.Dot(src.n[i], refN) >= 0f ? 0 : 1);
                if (!index.TryGetValue(k, out int c))
                {
                    c = sumP.Count;
                    index[k] = c;
                    sumP.Add(Vector3.zero); sumN.Add(Vector3.zero); cnt.Add(0);
                }
                sumP[c] += src.p[i];
                sumN[c] += src.n[i];
                cnt[c]++;
                of[i] = c;
            }
            var d = new Dec { v = new Vector3[sumP.Count], n = new Vector3[sumP.Count] };
            for (int c = 0; c < d.v.Length; c++)
            {
                d.v[c] = sumP[c] / cnt[c];
                d.n[c] = sumN[c].sqrMagnitude > 1e-12f ? sumN[c].normalized : Vector3.up;
            }
            var seen = new HashSet<long>();
            var tri = new List<int>(src.tri.Length / 10);
            for (int t = 0; t < src.tri.Length; t += 3)
            {
                int a = of[src.tri[t]], b = of[src.tri[t + 1]], c = of[src.tri[t + 2]];
                if (a == b || b == c || a == c) continue;
                int s0 = Math.Min(a, Math.Min(b, c)), s2 = Math.Max(a, Math.Max(b, c)), s1 = a + b + c - s0 - s2;
                if (!seen.Add(((long)s0 << 42) | ((long)s1 << 21) | (long)s2)) continue;
                tri.Add(a); tri.Add(b); tri.Add(c);
            }
            d.tri = tri.ToArray();
            return d;
        }

        // ================================================================== rig

        enum Region { Torso, Shoulder, Arm, Distal, Leg }

        struct Seg
        {
            public Vector3 a, b;
            public float r;
            public Region region;
            public int side;
        }

        sealed class Rigged
        {
            public Vector3[] v, n;        // per cluster, T-pose
            public BoneWeight[] w;        // per cluster
            public int[] tri;             // kept cluster triangles
            public Vector3[] joint;       // T-pose
        }

        static Rigged Rig(Dec d)
        {
            var J = RestJoints(out var tipL, out var tipR);
            int nv = d.v.Length;

            // ---- region of each vertex: the capsule it sits best in, counting whether its normal faces away from it
            var segs = new List<Seg>();
            void Add(Vector3 a, Vector3 b, float r, Region g, int s) => segs.Add(new Seg { a = a, b = b, r = r, region = g, side = s });
            Add(J[(int)B.Hips], J[(int)B.Spine], 0.15f, Region.Torso, 0);
            Add(J[(int)B.Spine], J[(int)B.Spine1], 0.14f, Region.Torso, 0);
            Add(J[(int)B.Spine1], J[(int)B.Spine2], 0.15f, Region.Torso, 0);
            Add(J[(int)B.Spine2], J[(int)B.Neck], 0.15f, Region.Torso, 0);
            Add(J[(int)B.Neck], J[(int)B.Head], 0.06f, Region.Torso, 0);
            Add(J[(int)B.Head], J[(int)B.HeadTop], 0.12f, Region.Torso, 0);
            foreach (int s in new[] { -1, 1 })
            {
                Add(J[(int)Side(B.LShoulder, s)], J[(int)Side(B.LArm, s)], 0.08f, Region.Shoulder, s);
                Add(J[(int)Side(B.LArm, s)], J[(int)Side(B.LForeArm, s)], 0.10f, Region.Arm, s);
                Add(J[(int)Side(B.LForeArm, s)], J[(int)Side(B.LHand, s)], 0.09f, Region.Distal, s);
                Add(J[(int)Side(B.LHand, s)], s < 0 ? tipL : tipR, 0.045f, Region.Distal, s);
                Add(J[(int)SideLeg(B.LUpLeg, s)], J[(int)SideLeg(B.LLeg, s)], 0.085f, Region.Leg, s);
                Add(J[(int)SideLeg(B.LLeg, s)], J[(int)SideLeg(B.LFoot, s)], 0.065f, Region.Leg, s);
                Add(J[(int)SideLeg(B.LFoot, s)], J[(int)SideLeg(B.LToe, s)], 0.06f, Region.Leg, s);
            }

            var torsoBones = new List<int> { (int)B.Hips, (int)B.Spine, (int)B.Spine1, (int)B.Spine2, (int)B.Neck, (int)B.Head, (int)B.LShoulder, (int)B.RShoulder, (int)B.LUpLeg, (int)B.RUpLeg };
            var legBones = new List<int> { (int)B.Hips, (int)B.LUpLeg, (int)B.LLeg, (int)B.LFoot, (int)B.RUpLeg, (int)B.RLeg, (int)B.RFoot };
            List<int> ShoulderBones(int s) => new List<int> { (int)B.Spine1, (int)B.Spine2, (int)B.Neck, (int)Side(B.LShoulder, s), (int)Side(B.LArm, s) };
            List<int> ArmBones(int s) => new List<int> { (int)B.Spine2, (int)Side(B.LShoulder, s), (int)Side(B.LArm, s), (int)Side(B.LForeArm, s) };
            List<int> DistalBones(int s) => new List<int> { (int)Side(B.LArm, s), (int)Side(B.LForeArm, s), (int)Side(B.LHand, s) };
            var shoulderL = ShoulderBones(-1); var shoulderR = ShoulderBones(1);
            var armL = ArmBones(-1); var armR = ArmBones(1);
            var distalL = DistalBones(-1); var distalR = DistalBones(1);

            var w = new BoneWeight[nv];
            var armW = new float[nv];
            var armSide = new int[nv];
            Parallel.For(0, nv, i =>
            {
                var p = d.v[i];
                var n = d.n[i];
                float best = float.MaxValue;
                int bi = 0;
                for (int k = 0; k < segs.Count; k++)
                {
                    var sg = segs[k];
                    float dist = SegDist(p, sg.a, sg.b, out var c);
                    var radial = dist > 1e-6f ? (p - c) / dist : Vector3.zero;
                    float score = dist / sg.r - 0.6f * Vector3.Dot(radial, n);
                    if (score < best) { best = score; bi = k; }
                }
                var top = segs[bi];
                List<int> allowed;
                switch (top.region)
                {
                    case Region.Shoulder: allowed = top.side < 0 ? shoulderL : shoulderR; break;
                    case Region.Arm: allowed = top.side < 0 ? armL : armR; break;
                    case Region.Distal: allowed = top.side < 0 ? distalL : distalR; break;
                    case Region.Leg: allowed = legBones; break;
                    default: allowed = torsoBones; break;
                }
                List<(int bone, float w)> bw;
                bw = SoldierBuilder.Weigh(J, p, allowed, Radius);
                if (bw.Count == 0) bw = new List<(int, float)> { ((int)B.Spine1, 1f) };
                var bwt = new BoneWeight();
                if (bw.Count > 0) { bwt.boneIndex0 = bw[0].bone; bwt.weight0 = bw[0].w; }
                if (bw.Count > 1) { bwt.boneIndex1 = bw[1].bone; bwt.weight1 = bw[1].w; }
                if (bw.Count > 2) { bwt.boneIndex2 = bw[2].bone; bwt.weight2 = bw[2].w; }
                w[i] = bwt;
                float aw = 0f; int side = 0;
                foreach (var (bone, wt) in bw)
                {
                    var bb = (B)bone;
                    if (bb == B.LArm || bb == B.LForeArm || bb == B.LHand) { aw += wt; side = -1; }
                    else if (bb == B.RArm || bb == B.RForeArm || bb == B.RHand) { aw += wt; side = 1; }
                }
                armW[i] = aw;
                armSide[i] = side;
            });

            // ---- arms up into a T-pose, about the shoulder joint, by how much of each vertex is arm
            var turn = new Quaternion[2];
            foreach (int s in new[] { -1, 1 })
            {
                var arm = J[(int)Side(B.LArm, s)];
                var dd = J[(int)Side(B.LHand, s)] - arm;
                turn[s < 0 ? 0 : 1] = Quaternion.FromToRotation(new Vector3(dd.x, dd.y, 0f), new Vector3(s * new Vector2(dd.x, dd.y).magnitude, 0f, 0f));
            }
            var v = new Vector3[nv];
            var nrm = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                v[i] = d.v[i];
                nrm[i] = d.n[i];
                if (armW[i] < 0.001f || armSide[i] == 0) continue;
                var q = Quaternion.Slerp(Quaternion.identity, turn[armSide[i] < 0 ? 0 : 1], armW[i]);
                var pivot = J[(int)Side(B.LArm, armSide[i])];
                v[i] = pivot + q * (v[i] - pivot);
                nrm[i] = q * nrm[i];
            }
            var JT = (Vector3[])J.Clone();
            for (int b = 0; b < (int)B.Count; b++)
            {
                int s = ArmSideOf((B)b);
                if (s == 0 || (B)b == Side(B.LArm, s)) continue;
                var pivot = J[(int)Side(B.LArm, s)];
                JT[b] = pivot + turn[s < 0 ? 0 : 1] * (J[b] - pivot);
            }

            // ---- drop triangles the T-pose tore open (a hand that touched a thigh)
            var keep = new List<int>(d.tri.Length);
            int dropped = 0;
            for (int t = 0; t < d.tri.Length; t += 3)
            {
                bool ok = true;
                for (int e = 0; e < 3 && ok; e++)
                {
                    int a = d.tri[t + e], b = d.tri[t + (e + 1) % 3];
                    float rest = (d.v[a] - d.v[b]).magnitude, now = (v[a] - v[b]).magnitude;
                    if (now > 0.035f && now > rest * 3f) ok = false;
                }
                if (!ok) { dropped++; continue; }
                keep.Add(d.tri[t]); keep.Add(d.tri[t + 1]); keep.Add(d.tri[t + 2]);
            }
            Debug.Log($"[Characters] Daughter T-pose: dropped {dropped} torn triangles");
            for (int i = 0; i < nv; i++) nrm[i] = nrm[i].normalized;
            return new Rigged { v = v, n = nrm, w = w, tri = keep.ToArray(), joint = JT };
        }

        static int ArmSideOf(B b)
        {
            if ((b >= B.LArm && b <= B.LPinky3) || (b >= B.LThumbEnd && b <= B.LPinkyEnd)) return -1;
            if ((b >= B.RArm && b <= B.RPinky3) || (b >= B.RThumbEnd && b <= B.RPinkyEnd)) return 1;
            return 0;
        }

        // ================================================================== colour bake

        sealed class Baked
        {
            public Texture2D tex;
            public int[] order;       // triangle order in the atlas
            public Vector2[] uv;      // 3 per atlas slot
        }

        static ulong Morton(Vector3 p)
        {
            ulong Spread(uint x)
            {
                ulong v = x & 0x1fffff;
                v = (v | v << 32) & 0x1f00000000ffff;
                v = (v | v << 16) & 0x1f0000ff0000ff;
                v = (v | v << 8) & 0x100f00f00f00f00f;
                v = (v | v << 4) & 0x10c30c30c30c30c3;
                v = (v | v << 2) & 0x1249249249249249;
                return v;
            }
            uint X = (uint)Mathf.Clamp((p.x + 1f) * 400f, 0, 2000000), Y = (uint)Mathf.Clamp((p.y + 1f) * 400f, 0, 2000000), Z = (uint)Mathf.Clamp((p.z + 1f) * 400f, 0, 2000000);
            return Spread(X) | Spread(Y) << 1 | Spread(Z) << 2;
        }

        static Baked Bake(Ply src, Dec d, Rigged r)
        {
            int nt = r.tri.Length / 3;
            int size = 1024;
            while ((size / Cell) * (size / Cell) < nt) size *= 2;
            int perRow = size / Cell;

            // Spatial hash of the scan's points.
            const float h = 0.004f;
            int np = src.p.Length;
            var keys = new long[np];
            var idx = new int[np];
            long K(int x, int y, int z) => ((long)(x + 4096) * 8192 + (y + 4096)) * 8192 + (z + 4096);
            for (int i = 0; i < np; i++)
            {
                var p = src.p[i];
                keys[i] = K(Mathf.FloorToInt(p.x / h), Mathf.FloorToInt(p.y / h), Mathf.FloorToInt(p.z / h));
                idx[i] = i;
            }
            Array.Sort(keys, idx);
            var start = new Dictionary<long, int>(np / 4);
            for (int i = 0; i < np; i++) if (i == 0 || keys[i] != keys[i - 1]) start[keys[i]] = i;

            int Nearest(Vector3 q, Vector3 n)
            {
                int best = -1;
                float bestD = float.MaxValue;
                void Scan(int x0, int x1, int y0, int y1, int z0, int z1)
                {
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                            for (int z = z0; z <= z1; z++)
                            {
                                long k = K(x, y, z);
                                if (!start.TryGetValue(k, out int s0)) continue;
                                for (int j = s0; j < np && keys[j] == k; j++)
                                {
                                    int pi = idx[j];
                                    float dd = (src.p[pi] - q).sqrMagnitude;
                                    if (Vector3.Dot(src.n[pi], n) < 0.1f) dd += 1e-4f;   // the far side of a thin part
                                    if (dd < bestD) { bestD = dd; best = pi; }
                                }
                            }
                }
                int bx = Mathf.FloorToInt(q.x / h - 0.5f), by = Mathf.FloorToInt(q.y / h - 0.5f), bz = Mathf.FloorToInt(q.z / h - 0.5f);
                Scan(bx, bx + 1, by, by + 1, bz, bz + 1);
                if (best < 0 || bestD > h * h * 0.25f)
                {
                    int cx = Mathf.FloorToInt(q.x / h), cy = Mathf.FloorToInt(q.y / h), cz = Mathf.FloorToInt(q.z / h);
                    Scan(cx - 2, cx + 2, cy - 2, cy + 2, cz - 2, cz + 2);
                }
                return best;
            }

            // Triangles in spatial order so neighbouring atlas cells (and so mip levels) hold neighbouring surface.
            var order = new int[nt];
            var mort = new ulong[nt];
            for (int t = 0; t < nt; t++)
            {
                order[t] = t;
                mort[t] = Morton((d.v[r.tri[t * 3]] + d.v[r.tri[t * 3 + 1]] + d.v[r.tri[t * 3 + 2]]) / 3f);
            }
            Array.Sort(mort, order);

            var px = new Color32[size * size];
            var uv = new Vector2[nt * 3];
            float inv = 1f / size;
            Parallel.For(0, nt, slot =>
            {
                int t = order[slot];
                int cx = (slot % perRow) * Cell, cy = (slot / perRow) * Cell;
                int ia = r.tri[t * 3], ib = r.tri[t * 3 + 1], ic = r.tri[t * 3 + 2];
                Vector3 pa = d.v[ia], pb = d.v[ib], pc = d.v[ic];
                Vector3 na = d.n[ia], nb = d.n[ib], nc = d.n[ic];
                uv[slot * 3] = new Vector2((cx + 1) * inv, (cy + 1) * inv);
                uv[slot * 3 + 1] = new Vector2((cx + Cell - 1) * inv, (cy + 1) * inv);
                uv[slot * 3 + 2] = new Vector2((cx + 1) * inv, (cy + Cell - 1) * inv);
                float leg = Cell - 2;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        float u = Mathf.Max(0f, (x + 0.5f - 1f) / leg), v = Mathf.Max(0f, (y + 0.5f - 1f) / leg);
                        if (u + v > 1f) { float s = u + v; u /= s; v /= s; }
                        var q = pa * (1f - u - v) + pb * u + pc * v;
                        var n = (na * (1f - u - v) + nb * u + nc * v).normalized;
                        int j = Nearest(q, n);
                        px[(cy + y) * size + cx + x] = j >= 0 ? src.c[j] : new Color32(128, 128, 128, 255);
                    }
            });

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply(false);
            return new Baked { tex = tex, order = order, uv = uv };
        }

        // ================================================================== assets

        static void Save(Rigged r, Baked baked)
        {
            SoldierBuilder.Ensure("Assets/Characters/Models");
            SoldierBuilder.Ensure(Folder);

            // Texture
            File.WriteAllBytes(TexPath, baked.tex.EncodeToPNG());
            int size = baked.tex.width;
            UnityEngine.Object.DestroyImmediate(baked.tex);
            AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(TexPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = size;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);

            // Material
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Daughter" };
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_Cull", 0f);          // both faces: the few holes the T-pose opened stay closed from outside
            mat.doubleSidedGI = true;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            // Mesh: three vertices per triangle (each has its own atlas cell).
            int nt = r.tri.Length / 3;
            var v = new Vector3[nt * 3];
            var n = new Vector3[nt * 3];
            var bw = new BoneWeight[nt * 3];
            var idx = new int[nt * 3];
            for (int slot = 0; slot < nt; slot++)
            {
                int t = baked.order[slot];
                for (int k = 0; k < 3; k++)
                {
                    int c = r.tri[t * 3 + k];
                    v[slot * 3 + k] = r.v[c];
                    n[slot * 3 + k] = r.n[c];
                    bw[slot * 3 + k] = r.w[c];
                    idx[slot * 3 + k] = slot * 3 + k;
                }
            }
            var mesh = new Mesh { name = "Daughter", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = baked.uv;
            mesh.SetTriangles(idx, 0, false);
            mesh.boneWeights = bw;
            int nb = (int)B.Count;
            var bind = new Matrix4x4[nb];
            for (int i = 0; i < nb; i++) bind[i] = Matrix4x4.Translate(-r.joint[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath) != null) AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(mesh, MeshPath);

            // Hierarchy
            var root = new GameObject("Daughter");
            var bones = new Transform[nb];
            for (int i = 0; i < nb; i++) bones[i] = new GameObject(SoldierBuilder.NameOf((B)i)).transform;
            for (int i = 0; i < nb; i++)
            {
                var p = SoldierBuilder.ParentOf((B)i);
                bones[i].SetParent(p == B.Count ? root.transform : bones[(int)p], false);
            }
            for (int i = 0; i < nb; i++)
            {
                var p = SoldierBuilder.ParentOf((B)i);
                bones[i].localPosition = r.joint[i] - (p == B.Count ? Vector3.zero : r.joint[(int)p]);
                bones[i].localRotation = Quaternion.identity;
            }
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[(int)B.Hips];
            smr.sharedMaterials = new[] { mat };
            smr.localBounds = new Bounds(mesh.bounds.center - r.joint[(int)B.Hips], mesh.bounds.size * 1.4f);

            var avatar = SoldierBuilder.BuildAvatar(root, bones, "Daughter");
            var anim = root.AddComponent<Animator>();
            anim.applyRootMotion = false;
            if (avatar != null)
            {
                if (AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath) != null) AssetDatabase.DeleteAsset(AvatarPath);
                AssetDatabase.CreateAsset(avatar, AvatarPath);
                anim.avatar = avatar;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[Characters] Daughter: {v.Length} vertices, {nt} triangles, {size}px texture, {nb} bones, avatar {(avatar != null && avatar.isHuman ? "humanoid" : "MISSING")}");
        }

        // ================================================================== character definition

        /// <summary>
        /// The scan's hands are solid (no separate fingers), so they can't close round a grip: in first person they're
        /// swapped for jointed, gloved hands (<see cref="GameHUD.FirstPersonHands"/>).
        /// </summary>
        static readonly Color GloveColor = new Color(0.1f, 0.095f, 0.1f);

        [MenuItem("Tools/Characters/Daughter: First-Person Hands")]
        public static void AddFirstPersonHands()
        {
            if (!File.Exists(PrefabPath)) { Debug.LogWarning("[Characters] Daughter prefab missing: build it first."); return; }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var fp = root.GetComponent<GameHUD.FirstPersonHands>();
                if (fp == null) fp = root.AddComponent<GameHUD.FirstPersonHands>();
                // Dark tactical gloves, not her (very pale) skin: bare hands in front of the camera read as a white
                // blob over the grip and hide the gun. SkinTone(fp.skin) gives her real skin colour if that's ever wanted.
                fp.skin = GloveColor;
                fp.smoothness = 0.4f;
                fp.thickness = 0.9f;
                fp.maxArmScale = 1.08f;
                fp.cutBack = 1.5f;   // her jacket's puffy cuffs would fill the view
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[Characters] Daughter first-person hands, skin " + fp.skin);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Median colour of the texels under her hands (brighter than the shadows, not the orange strap).</summary>
        static Color SkinTone(Color fallback)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null || !File.Exists(TexPath)) return fallback;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(TexPath))) return fallback;
                var uv = mesh.uv;
                var bw = mesh.boneWeights;
                if (uv == null || bw == null || uv.Length != bw.Length) return fallback;
                int lh = (int)B.LHand, rh = (int)B.RHand;
                var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
                for (int i = 0; i < bw.Length; i++)
                {
                    var w = bw[i];
                    float hand = (w.boneIndex0 == lh || w.boneIndex0 == rh ? w.weight0 : 0f) + (w.boneIndex1 == lh || w.boneIndex1 == rh ? w.weight1 : 0f) + (w.boneIndex2 == lh || w.boneIndex2 == rh ? w.weight2 : 0f);
                    if (hand < 0.9f) continue;
                    var c = tex.GetPixelBilinear(uv[i].x, uv[i].y);
                    Color.RGBToHSV(c, out _, out float s, out float v);
                    if (v < 0.3f || s > 0.55f) continue;   // shadow, strap, sleeve
                    rs.Add(c.r); gs.Add(c.g); bs.Add(c.b);
                }
                if (rs.Count < 20) return fallback;
                rs.Sort(); gs.Sort(); bs.Sort();
                int m = rs.Count / 2;
                // Baked colours carry the scan's lighting: lift a little towards a lit skin tone.
                return new Color(Mathf.Clamp01(rs[m] * 1.08f), Mathf.Clamp01(gs[m] * 1.08f), Mathf.Clamp01(bs[m] * 1.08f), 1f);
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static void MakeDefinition()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var def = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(DefPath);
            bool fresh = def == null;
            if (fresh)
            {
                def = ScriptableObject.CreateInstance<CharacterDefinition>();
                AssetDatabase.CreateAsset(def, DefPath);
            }
            def.model = prefab;
            if (fresh)
            {
                def.characterId = "daughter";
                def.displayName = "Daughter";
                def.title = "HSC-MED-0002 // Perfect Compatibility";
                def.role = "PERFECT SUBJECT";
                def.bio = "Pulled from the same wreck as her father with broken legs, broken ribs and no memory, and found to be a 100% match " +
                          "for cybernetic reconstruction. HSC invoked TOHRA, made her its perfect subject, then branded her a rogue cyborg " +
                          "when the testing facility burned. She fought her father on a hotel roof as HSC's final weapon, and he gave his life " +
                          "so she could keep hers. Now she lives the life he bought her, and remembers a teddy bear.";
                def.accent = new Color(1f, 0.45f, 0.8f);
                def.order = 90;
                def.selectable = false;   // only reachable by sparing her in the finale
                def.height = 1.7f;
                def.eyeHeight = 1.58f;
                def.modelYaw = 0f;
                // She was the final boss: she starts stronger than any hunter (her skills start again from level 1).
                def.maxHealth = 150f;
                def.moveSpeed = 1.1f;
                def.jumpHeight = 1.2f;
                def.damage = 1.15f;
                def.damageTaken = 0.85f;
                def.healthRegen = 1.3f;
                def.activeAbility = SoldierBuilder.Ability<ShockPulseAbility>("Daughter_ArcBurst", a =>
                {
                    a.abilityName = "Arc Burst";
                    a.description = "The overload HSC built into her: a ring of lightning that hurts and stuns everything close by.";
                    a.color = new Color(1f, 0.45f, 0.85f);
                    a.cooldown = 26f;
                    a.radius = 10f;
                    a.damage = 110f;
                    a.stunSeconds = 3.5f;
                });
                def.passiveAbilities = new List<CharacterAbility>
                {
                    SoldierBuilder.Ability<StatBoostAbility>("Daughter_PerfectCompatibility", a =>
                    {
                        a.abilityName = "Perfect Compatibility";
                        a.description = "Her body and HSC's machines are one: faster reloads, more damage, no fall damage, hardly any knockback.";
                        a.color = new Color(1f, 0.55f, 0.85f);
                        a.damage = 1.08f;
                        a.reloadSpeed = 1.2f;
                        a.moveSpeed = 1.04f;
                        a.knockback = 0.5f;
                        a.noFallDamage = true;
                        a.tintScreen = false;
                    }),
                    SoldierBuilder.Ability<LifestealAbility>("Daughter_Siphon", a =>
                    {
                        a.abilityName = "Siphon";
                        a.description = "Her implants drink from the fight: a share of the damage she deals comes back as health.";
                        a.color = new Color(0.85f, 0.35f, 1f);
                        a.share = 0.08f;
                        a.shareWhileActive = 0.08f;
                        a.maxPerHit = 15f;
                    }),
                };
            }
            EditorUtility.SetDirty(def);
        }
    }
}
