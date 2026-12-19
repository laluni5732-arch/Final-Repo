using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Characters
{
    /// <summary>
    /// Turns <c>Characters/Source/Soldier/SOLDIER.obj</c> (a static, A-posed model in separate armour pieces, no
    /// skeleton, no .mtl) into a playable character:
    ///  - the OBJ is read directly (every piece and material kept apart; the gun and teeth are left out),
    ///  - the arms are straightened into a T-pose (what first-person arms and the procedural animation expect),
    ///  - a Mixamo-named skeleton with shoulders, fingers and toes is placed from the pieces, armour pieces are
    ///    bound rigidly to their bone and the organic body underneath gets smooth weights,
    ///  - URP materials are made for each material slot, a Humanoid avatar is built,
    ///  - and it's saved as <c>Characters/Models/Soldier/Soldier.prefab</c> with a CharacterDefinition
    ///    (<c>Characters/Resources/Characters/Soldier.asset</c>) and its abilities.
    /// Runs by itself once if the prefab is missing; Tools ▸ Characters ▸ Build Soldier Character rebuilds it.
    /// </summary>
    public static class SoldierBuilder
    {
        public const string Source = "Assets/Characters/Source/Soldier/SOLDIER.obj";
        const string Folder = "Assets/Characters/Models/Soldier";
        const string PrefabPath = Folder + "/Soldier.prefab";
        const string MeshPath = Folder + "/Soldier Mesh.asset";
        const string AvatarPath = Folder + "/Soldier Avatar.asset";
        const string DefPath = "Assets/Characters/Resources/Characters/Soldier.asset";
        const string AbilityFolder = "Assets/Characters/Abilities";
        const float TargetHeight = 1.85f;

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

        [MenuItem("Tools/Characters/Build Soldier Character")]
        public static void Build()
        {
            if (!File.Exists(Source)) { Debug.LogError("[Characters] " + Source + " is missing."); return; }
            var t0 = DateTime.Now;
            var obj = ReadObj(Source);
            Debug.Log($"[Characters] Soldier OBJ: {obj.pos.Count} verts, {obj.parts.Count} pieces, {obj.matNames.Count} materials");
            var model = Rig(obj);
            Save(model);
            MakeDefinition();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Characters] Soldier built in {(DateTime.Now - t0).TotalSeconds:F1}s: {PrefabPath}");
        }

        // ================================================================== OBJ

        sealed class Obj
        {
            public readonly List<Vector3> pos = new List<Vector3>();
            public readonly List<Vector3> nrm = new List<Vector3>();
            public readonly List<string> parts = new List<string>();
            public readonly List<string> matNames = new List<string>();
            // Output (welded per piece): vertex → (pos index, normal index, piece)
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<int> vPart = new List<int>();
            public readonly List<int> tri = new List<int>();
            public readonly List<int> triMat = new List<int>();
        }

        static Obj ReadObj(string path)
        {
            var o = new Obj();
            var keys = new Dictionary<long, int>();
            int part = -1, mat = 0;
            var ci = CultureInfo.InvariantCulture;
            var corner = new List<int>(8);
            foreach (var raw in File.ReadLines(path))
            {
                if (raw.Length < 2) continue;
                char c0 = raw[0], c1 = raw[1];
                if (c0 == 'v' && c1 == ' ')
                {
                    var p = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    o.pos.Add(new Vector3(-float.Parse(p[1], ci), float.Parse(p[2], ci), float.Parse(p[3], ci)));   // right → left handed
                }
                else if (c0 == 'v' && c1 == 'n')
                {
                    var p = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    o.nrm.Add(new Vector3(-float.Parse(p[1], ci), float.Parse(p[2], ci), float.Parse(p[3], ci)));
                }
                else if (c0 == 'o' && c1 == ' ')
                {
                    o.parts.Add(raw.Substring(2).Trim());
                    part = o.parts.Count - 1;
                }
                else if (raw.StartsWith("usemtl "))
                {
                    string m = raw.Substring(7).Trim();
                    mat = o.matNames.IndexOf(m);
                    if (mat < 0) { o.matNames.Add(m); mat = o.matNames.Count - 1; }
                }
                else if (c0 == 'f' && c1 == ' ')
                {
                    if (part < 0) { o.parts.Add("Default"); part = 0; }
                    if (o.matNames.Count == 0) { o.matNames.Add("Default"); mat = 0; }
                    var p = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    corner.Clear();
                    for (int i = 1; i < p.Length; i++)
                    {
                        var f = p[i].Split('/');
                        int vi = int.Parse(f[0], ci);
                        vi = vi < 0 ? o.pos.Count + vi : vi - 1;
                        int ni = f.Length >= 3 && f[2].Length > 0 ? int.Parse(f[2], ci) : 0;
                        ni = ni < 0 ? o.nrm.Count + ni : ni - 1;
                        long key = ((long)vi * 4000003L + (ni + 1)) * 512L + part;
                        if (!keys.TryGetValue(key, out int outIdx))
                        {
                            outIdx = o.v.Count;
                            keys[key] = outIdx;
                            o.v.Add(o.pos[vi]);
                            o.n.Add(ni >= 0 && ni < o.nrm.Count ? o.nrm[ni] : Vector3.zero);
                            o.vPart.Add(part);
                        }
                        corner.Add(outIdx);
                    }
                    for (int i = 1; i + 1 < corner.Count; i++)
                    {
                        // Mirroring X flips the winding: swap two corners.
                        o.tri.Add(corner[0]); o.tri.Add(corner[i + 1]); o.tri.Add(corner[i]);
                        o.triMat.Add(mat);
                    }
                }
            }
            return o;
        }

        // ================================================================== skeleton

        // Mixamo bone names. Side bones are listed for the left; the right ones mirror them.
        internal enum B
        {
            Hips, Spine, Spine1, Spine2, Neck, Head, HeadTop,
            LShoulder, LArm, LForeArm, LHand, LThumb1, LThumb2, LThumb3, LIndex1, LIndex2, LIndex3, LMiddle1, LMiddle2, LMiddle3, LPinky1, LPinky2, LPinky3,
            RShoulder, RArm, RForeArm, RHand, RThumb1, RThumb2, RThumb3, RIndex1, RIndex2, RIndex3, RMiddle1, RMiddle2, RMiddle3, RPinky1, RPinky2, RPinky3,
            LUpLeg, LLeg, LFoot, LToe, RUpLeg, RLeg, RFoot, RToe,
            LThumbEnd, LIndexEnd, LMiddleEnd, LPinkyEnd, RThumbEnd, RIndexEnd, RMiddleEnd, RPinkyEnd, LToeEnd, RToeEnd,
            Count
        }

        internal static string NameOf(B b)
        {
            string s = b.ToString();
            switch (b)
            {
                case B.HeadTop: return "HeadTop_End";
                case B.LToe: return "LeftToeBase";
                case B.RToe: return "RightToeBase";
                case B.LToeEnd: return "LeftToe_End";
                case B.RToeEnd: return "RightToe_End";
            }
            string side = s[0] == 'L' && s.Length > 1 && char.IsUpper(s[1]) ? "Left" : s[0] == 'R' && s.Length > 1 && char.IsUpper(s[1]) ? "Right" : null;
            if (side == null) return s;
            string rest = s.Substring(1);
            if (rest.StartsWith("Thumb") || rest.StartsWith("Index") || rest.StartsWith("Middle") || rest.StartsWith("Pinky"))
            {
                if (rest.EndsWith("End")) return side + "Hand" + rest.Substring(0, rest.Length - 3) + "4";
                return side + "Hand" + rest;
            }
            return side + rest;
        }

        internal static B ParentOf(B b)
        {
            switch (b)
            {
                case B.Hips: return B.Count;
                case B.Spine: return B.Hips;
                case B.Spine1: return B.Spine;
                case B.Spine2: return B.Spine1;
                case B.Neck: return B.Spine2;
                case B.Head: return B.Neck;
                case B.HeadTop: return B.Head;
                case B.LShoulder: case B.RShoulder: return B.Spine2;
                case B.LArm: return B.LShoulder;
                case B.RArm: return B.RShoulder;
                case B.LForeArm: return B.LArm;
                case B.RForeArm: return B.RArm;
                case B.LHand: return B.LForeArm;
                case B.RHand: return B.RForeArm;
                case B.LThumb1: case B.LIndex1: case B.LMiddle1: case B.LPinky1: return B.LHand;
                case B.RThumb1: case B.RIndex1: case B.RMiddle1: case B.RPinky1: return B.RHand;
                case B.LUpLeg: case B.RUpLeg: return B.Hips;
                case B.LLeg: return B.LUpLeg;
                case B.RLeg: return B.RUpLeg;
                case B.LFoot: return B.LLeg;
                case B.RFoot: return B.RLeg;
                case B.LToe: return B.LFoot;
                case B.RToe: return B.RFoot;
                case B.LToeEnd: return B.LToe;
                case B.RToeEnd: return B.RToe;
                case B.LThumbEnd: return B.LThumb3;
                case B.LIndexEnd: return B.LIndex3;
                case B.LMiddleEnd: return B.LMiddle3;
                case B.LPinkyEnd: return B.LPinky3;
                case B.RThumbEnd: return B.RThumb3;
                case B.RIndexEnd: return B.RIndex3;
                case B.RMiddleEnd: return B.RMiddle3;
                case B.RPinkyEnd: return B.RPinky3;
                default: return b - 1;   // finger joints 2 and 3
            }
        }

        static B Side(B left, int side) => side < 0 ? left : left + (B.RShoulder - B.LShoulder);
        static B SideLeg(B left, int side) => side < 0 ? left : left + (B.RUpLeg - B.LUpLeg);
        static B SideEnd(B left, int side) => side < 0 ? left : left + (B.RThumbEnd - B.LThumbEnd);

        sealed class Rigged
        {
            public Vector3[] v, n;
            public int[] tri, triMat;
            public BoneWeight[] w;
            public Vector3[] joint = new Vector3[(int)B.Count];
            public List<string> mats;
        }

        static Rigged Rig(Obj o)
        {
            int nv = o.v.Count;
            var v = o.v.ToArray();
            var n = o.n.ToArray();
            for (int i = 0; i < n.Length; i++) if (n[i] == Vector3.zero) n[i] = Vector3.up;

            // ---- which pieces stay
            var dropPart = new bool[o.parts.Count];
            for (int p = 0; p < o.parts.Count; p++)
            {
                string u = o.parts[p].ToUpperInvariant();
                dropPart[p] = u.StartsWith("WEAPON") || u.StartsWith("TEETH");
            }

            // ---- scale to metres, feet on 0
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < nv; i++)
            {
                if (dropPart[o.vPart[i]]) continue;
                minY = Mathf.Min(minY, v[i].y);
                maxY = Mathf.Max(maxY, v[i].y);
            }
            float k = TargetHeight / Mathf.Max(0.01f, maxY - minY);
            for (int i = 0; i < nv; i++) v[i] = new Vector3(v[i].x * k, (v[i].y - minY) * k, v[i].z * k);
            Vector3 U(float x, float y, float z) => new Vector3(x * k, (y - minY) * k, z * k);   // OBJ-unit template → metres

            // ---- piece bounds (for fingers)
            var pMin = new Vector3[o.parts.Count];
            var pMax = new Vector3[o.parts.Count];
            for (int p = 0; p < pMin.Length; p++) { pMin[p] = Vector3.one * float.MaxValue; pMax[p] = Vector3.one * float.MinValue; }
            for (int i = 0; i < nv; i++) { int p = o.vPart[i]; pMin[p] = Vector3.Min(pMin[p], v[i]); pMax[p] = Vector3.Max(pMax[p], v[i]); }
            Vector3 Center(int p) => (pMin[p] + pMax[p]) * 0.5f;

            // ---- joints (A-pose), from where the armour pieces sit. side -1 = left (-X), +1 = right.
            var J = new Vector3[(int)B.Count];
            J[(int)B.Hips] = U(0f, 10.3f, 1.0f);
            J[(int)B.Spine] = U(0f, 11.6f, 1.0f);
            J[(int)B.Spine1] = U(0f, 13.0f, 1.1f);
            J[(int)B.Spine2] = U(0f, 14.4f, 1.15f);
            J[(int)B.Neck] = U(0f, 17.2f, 0.9f);
            J[(int)B.Head] = U(0f, 18.15f, 1.1f);
            J[(int)B.HeadTop] = U(0f, 21.0f, 1.5f);
            foreach (int s in new[] { -1, 1 })
            {
                J[(int)Side(B.LShoulder, s)] = U(s * 1.0f, 16.6f, 0.9f);
                J[(int)Side(B.LArm, s)] = U(s * 3.05f, 16.35f, 1.0f);
                J[(int)Side(B.LForeArm, s)] = U(s * 4.25f, 14.15f, 1.15f);
                J[(int)Side(B.LHand, s)] = U(s * 6.35f, 11.2f, 1.35f);
                J[(int)SideLeg(B.LUpLeg, s)] = U(s * 1.4f, 10.0f, 1.05f);
                J[(int)SideLeg(B.LLeg, s)] = U(s * 1.6f, 6.3f, 0.75f);
                J[(int)SideLeg(B.LFoot, s)] = U(s * 1.95f, 1.35f, 0.15f);
                J[(int)SideLeg(B.LToe, s)] = U(s * 1.95f, 0.35f, 1.45f);
                J[(int)(s < 0 ? B.LToeEnd : B.RToeEnd)] = U(s * 1.95f, 0.3f, 2.0f);

                // Fingers: the FINGER pieces on this side, grouped by depth (thumb in front) then top to bottom.
                var segs = new List<int>();
                for (int p = 0; p < o.parts.Count; p++)
                    if (o.parts[p].ToUpperInvariant().StartsWith("FINGER") && Mathf.Sign(Center(p).x) == s) segs.Add(p);
                segs.Sort((a, b) => Center(b).z.CompareTo(Center(a).z));
                B[] firsts = { Side(B.LThumb1, s), Side(B.LIndex1, s), Side(B.LMiddle1, s), Side(B.LPinky1, s) };
                B[] ends = { SideEnd(B.LThumbEnd, s), SideEnd(B.LIndexEnd, s), SideEnd(B.LMiddleEnd, s), SideEnd(B.LPinkyEnd, s) };
                for (int f = 0; f < 4; f++)
                {
                    var group = segs.GetRange(Mathf.Min(f * 3, Mathf.Max(0, segs.Count - 3)), Mathf.Min(3, segs.Count));
                    group.Sort((a, b) => Center(b).y.CompareTo(Center(a).y));
                    for (int j = 0; j < 3 && j < group.Count; j++)
                    {
                        var c = Center(group[j]);
                        J[(int)firsts[f] + j] = new Vector3(c.x, pMax[group[j]].y - 0.08f * (pMax[group[j]].y - pMin[group[j]].y), c.z);
                        _fingerOfPart[group[j]] = (int)firsts[f] + j;
                    }
                    if (group.Count > 0)
                    {
                        var last = group[group.Count - 1];
                        var c = Center(last);
                        J[(int)ends[f]] = new Vector3(c.x, pMin[last].y, c.z);
                    }
                }
            }

            // ---- which bone each piece follows (-1 = smooth skin)
            var partBone = new int[o.parts.Count];
            for (int p = 0; p < o.parts.Count; p++)
            {
                string u = o.parts[p].ToUpperInvariant();
                int s = Center(p).x < 0f ? -1 : 1;
                int b;
                if (_fingerOfPart.TryGetValue(p, out int fb)) b = fb;
                else if (u.StartsWith("BODY_ALIEN")) b = -1;
                else if (u.StartsWith("GLASS") || u.StartsWith("HELMET") || u.StartsWith("HEAD") || u.StartsWith("EYE") || u.StartsWith("WIRES")) b = (int)B.Head;
                else if (u.StartsWith("NECK")) b = (int)B.Neck;
                else if (u.StartsWith("CHEST")) b = (int)B.Spine2;
                else if (u.StartsWith("SPINE")) b = (int)B.Spine1;
                else if (u.StartsWith("WAIST")) b = (int)B.Spine;
                else if (u.StartsWith("HIP")) b = (int)B.Hips;
                else if (u.StartsWith("ARMOR") && u.Contains("CYLINDER")) b = (int)Side(B.LArm, s);
                else if (u.StartsWith("ARMOR")) b = (int)Side(B.LShoulder, s);
                else if (u.StartsWith("FOREARM")) b = (int)Side(B.LForeArm, s);
                else if (u.StartsWith("HAND")) b = (int)Side(B.LHand, s);
                else if (u.StartsWith("THIGH")) b = (int)SideLeg(B.LUpLeg, s);
                else if (u.StartsWith("KNEE") || u.StartsWith("SHIN") || u.StartsWith("LTURBIN")) b = (int)SideLeg(B.LLeg, s);
                else if (u.Contains("FOOT")) b = (int)SideLeg(B.LFoot, s);
                else b = -1;
                partBone[p] = b;
            }

            // ---- A-pose → T-pose: swing each arm up about the shoulder until shoulder → wrist is level.
            var turn = new Quaternion[2];
            foreach (int s in new[] { -1, 1 })
            {
                var arm = J[(int)Side(B.LArm, s)];
                var d = J[(int)Side(B.LHand, s)] - arm;
                var q = Quaternion.FromToRotation(new Vector3(d.x, d.y, 0f), new Vector3(s * new Vector2(d.x, d.y).magnitude, 0f, 0f));
                turn[s < 0 ? 0 : 1] = q;
            }
            bool IsArmBone(int b, out int s)
            {
                s = 0;
                var bb = (B)b;
                if (bb >= B.LArm && bb <= B.LPinky3) { s = -1; return true; }
                if (bb >= B.RArm && bb <= B.RPinky3) { s = 1; return true; }
                if (bb >= B.LThumbEnd && bb <= B.LPinkyEnd) { s = -1; return true; }
                if (bb >= B.RThumbEnd && bb <= B.RPinkyEnd) { s = 1; return true; }
                return false;
            }

            // Smooth weights for the organic body need capsules: in the A-pose first (how much of a vertex is arm).
            var smoothBones = new List<int> { (int)B.Hips, (int)B.Spine, (int)B.Spine1, (int)B.Spine2, (int)B.Neck, (int)B.Head };
            foreach (int s in new[] { -1, 1 })
            {
                smoothBones.Add((int)Side(B.LShoulder, s)); smoothBones.Add((int)Side(B.LArm, s)); smoothBones.Add((int)Side(B.LForeArm, s)); smoothBones.Add((int)Side(B.LHand, s));
                smoothBones.Add((int)SideLeg(B.LUpLeg, s)); smoothBones.Add((int)SideLeg(B.LLeg, s)); smoothBones.Add((int)SideLeg(B.LFoot, s));
            }
            // Finger segments only help decide which region flesh belongs to (the flesh itself skins to the hand).
            var classBones = new List<int>(smoothBones);
            for (int b = (int)B.LThumb1; b <= (int)B.LPinky3; b++) classBones.Add(b);
            for (int b = (int)B.RThumb1; b <= (int)B.RPinky3; b++) classBones.Add(b);

            for (int i = 0; i < nv; i++)
            {
                int p = o.vPart[i];
                if (dropPart[p]) continue;
                int b = partBone[p];
                if (b >= 0)
                {
                    if (IsArmBone(b, out int s))
                    {
                        var q = turn[s < 0 ? 0 : 1];
                        var pivot = J[(int)Side(B.LArm, s)];
                        v[i] = pivot + q * (v[i] - pivot);
                        n[i] = q * n[i];
                    }
                    continue;
                }
                // Organic body: rotate by how much of it belongs to the arm.
                var bw = WeighRegion(J, v[i], smoothBones, classBones, TemplateBoneRadius(k));
                float armW = 0f;
                int side = 0;
                foreach (var (bone, wt) in bw)
                    if (IsArmBone(bone, out int s2)) { armW += wt; side = s2; }
                if (armW > 0.001f && side != 0)
                {
                    var q = Quaternion.Slerp(Quaternion.identity, turn[side < 0 ? 0 : 1], armW);
                    var pivot = J[(int)Side(B.LArm, side)];
                    v[i] = pivot + q * (v[i] - pivot);
                    n[i] = q * n[i];
                }
            }
            // Arm joints into the T-pose too.
            for (int b = 0; b < (int)B.Count; b++)
                if (IsArmBone(b, out int s) && (B)b != Side(B.LArm, s))
                {
                    var pivot = J[(int)Side(B.LArm, s)];
                    J[b] = pivot + turn[s < 0 ? 0 : 1] * (J[b] - pivot);
                }

            // ---- weights (T-pose)
            var w = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                int p = o.vPart[i];
                if (dropPart[p]) continue;
                int b = partBone[p];
                if (b >= 0) { w[i] = new BoneWeight { boneIndex0 = b, weight0 = 1f }; continue; }
                var bw = WeighRegion(J, v[i], smoothBones, classBones, TemplateBoneRadius(k));
                var bwt = new BoneWeight();
                if (bw.Count > 0) { bwt.boneIndex0 = bw[0].bone; bwt.weight0 = bw[0].w; }
                if (bw.Count > 1) { bwt.boneIndex1 = bw[1].bone; bwt.weight1 = bw[1].w; }
                if (bw.Count > 2) { bwt.boneIndex2 = bw[2].bone; bwt.weight2 = bw[2].w; }
                w[i] = bwt;
            }

            // ---- drop the left-out pieces, compact
            var map = new int[nv];
            var ov = new List<Vector3>(nv);
            var on = new List<Vector3>(nv);
            var ow = new List<BoneWeight>(nv);
            for (int i = 0; i < nv; i++)
            {
                if (dropPart[o.vPart[i]]) { map[i] = -1; continue; }
                map[i] = ov.Count;
                ov.Add(v[i]); on.Add(n[i].normalized); ow.Add(w[i]);
            }
            var otri = new List<int>(o.tri.Count);
            var omat = new List<int>(o.triMat.Count);
            for (int t = 0; t < o.tri.Count; t += 3)
            {
                int a = map[o.tri[t]], b = map[o.tri[t + 1]], c = map[o.tri[t + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                otri.Add(a); otri.Add(b); otri.Add(c);
                omat.Add(o.triMat[t / 3]);
            }
            _fingerOfPart.Clear();
            return new Rigged { v = ov.ToArray(), n = on.ToArray(), w = ow.ToArray(), tri = otri.ToArray(), triMat = omat.ToArray(), joint = J, mats = o.matNames };
        }

        static readonly Dictionary<int, int> _fingerOfPart = new Dictionary<int, int>();

        /// <summary>Flesh radius per bone (metres, from OBJ units).</summary>
        static Func<int, float> TemplateBoneRadius(float k) => b =>
        {
            switch ((B)b)
            {
                case B.Hips: return 2.0f * k;
                case B.Spine: case B.Spine1: case B.Spine2: return 2.2f * k;
                case B.Neck: return 1.0f * k;
                case B.Head: return 1.5f * k;
                case B.LShoulder: case B.RShoulder: return 1.1f * k;
                case B.LArm: case B.RArm: return 0.95f * k;
                case B.LForeArm: case B.RForeArm: return 0.85f * k;
                case B.LHand: case B.RHand: return 0.6f * k;
                case B.LUpLeg: case B.RUpLeg: return 1.4f * k;
                case B.LLeg: case B.RLeg: return 1.1f * k;
                default: return 0.9f * k;
            }
        };

        internal static B ChildFor(B b)
        {
            switch (b)
            {
                case B.Hips: return B.Spine;
                case B.Spine: return B.Spine1;
                case B.Spine1: return B.Spine2;
                case B.Spine2: return B.Neck;
                case B.Neck: return B.Head;
                case B.Head: return B.HeadTop;
                case B.LShoulder: return B.LArm;
                case B.RShoulder: return B.RArm;
                case B.LArm: return B.LForeArm;
                case B.RArm: return B.RForeArm;
                case B.LForeArm: return B.LHand;
                case B.RForeArm: return B.RHand;
                case B.LHand: return B.LMiddle1;
                case B.RHand: return B.RMiddle1;
                case B.LUpLeg: return B.LLeg;
                case B.RUpLeg: return B.RLeg;
                case B.LLeg: return B.LFoot;
                case B.RLeg: return B.RFoot;
                case B.LFoot: return B.LToe;
                case B.RFoot: return B.RToe;
                default:
                    if ((b >= B.LThumb1 && b <= B.LPinky3) || (b >= B.RThumb1 && b <= B.RPinky3))
                    {
                        int s = b <= B.LPinky3 ? -1 : 1;
                        int idx = b - Side(B.LThumb1, s);
                        return idx % 3 < 2 ? b + 1 : SideEnd(B.LThumbEnd + idx / 3, s);
                    }
                    return B.Count;
            }
        }

        enum Region { Torso, Hips, Shoulder, Arm, Distal, Leg }

        static Region RegionOf(B b, out int side)
        {
            side = 0;
            if ((b >= B.LShoulder && b <= B.LPinky3) || (b >= B.LUpLeg && b <= B.LToe) || (b >= B.LThumbEnd && b <= B.LPinkyEnd)) side = -1;
            else if ((b >= B.RShoulder && b <= B.RPinky3) || (b >= B.RUpLeg && b <= B.RToe) || (b >= B.RThumbEnd && b <= B.RPinkyEnd)) side = 1;
            switch (b)
            {
                case B.Hips: return Region.Hips;
                case B.LShoulder: case B.RShoulder: return Region.Shoulder;
                case B.LArm: case B.RArm: return Region.Arm;
            }
            if ((b >= B.LForeArm && b <= B.LPinky3) || (b >= B.RForeArm && b <= B.RPinky3) || (b >= B.LThumbEnd && b <= B.RPinkyEnd)) return Region.Distal;
            if ((b >= B.LUpLeg && b <= B.RToe) || b == B.LToeEnd || b == B.RToeEnd) return Region.Leg;
            return Region.Torso;
        }

        /// <summary>Which bones flesh nearest to <paramref name="top"/> may blend with.</summary>
        static bool Compatible(Region top, int topSide, B b)
        {
            var r = RegionOf(b, out int s);
            switch (top)
            {
                case Region.Distal: return (r == Region.Arm || r == Region.Distal) && s == topSide;
                case Region.Arm: return r == Region.Torso || ((r == Region.Shoulder || r == Region.Arm || r == Region.Distal) && s == topSide);
                case Region.Torso: case Region.Shoulder: return r != Region.Distal;
                default: return r != Region.Arm && r != Region.Distal && r != Region.Shoulder;   // hips, legs
            }
        }

        static readonly List<int> _allowed = new List<int>();

        /// <summary>
        /// Smooth weights kept inside one body region. The nearest bone (finger segments included, so the thumb tip
        /// counts as hand) decides which bones a vertex may blend with: forearm and hand flesh only with its own arm,
        /// hips and legs never with an arm. In the A-pose the hands hang beside the hips, and the wide hip/spine
        /// capsules used to pull hand flesh only half-way into the T-pose: those vertices became rods from the hands.
        /// </summary>
        static List<(int bone, float w)> WeighRegion(Vector3[] J, Vector3 p, List<int> bones, List<int> classify, Func<int, float> radius)
        {
            var near = Weigh(J, p, classify, radius);
            if (near.Count == 0) return near;
            var top = RegionOf((B)near[0].bone, out int side);
            _allowed.Clear();
            foreach (int b in bones) if (Compatible(top, side, (B)b)) _allowed.Add(b);
            return _allowed.Count > 0 ? Weigh(J, p, _allowed, radius) : near;
        }

        /// <summary>Up to three closest bones by capsule distance / radius (same side only), inverse 4th power.</summary>
        internal static List<(int bone, float w)> Weigh(Vector3[] J, Vector3 p, List<int> bones, Func<int, float> radius)
        {
            var best = new List<(int bone, float w)>(4);
            foreach (int b in bones)
            {
                var bb = (B)b;
                bool left = (bb >= B.LShoulder && bb <= B.LPinky3) || (bb >= B.LUpLeg && bb <= B.LToe);
                bool right = (bb >= B.RShoulder && bb <= B.RPinky3) || (bb >= B.RUpLeg && bb <= B.RToe);
                if (left && p.x > 0.02f) continue;
                if (right && p.x < -0.02f) continue;
                var c = ChildFor(bb);
                Vector3 a = J[b], e = c != B.Count ? J[(int)c] : J[b] + Vector3.up * 0.05f;
                if (bb == B.Hips) a -= Vector3.up * 0.06f;
                float d = SegDist(p, a, e) / Mathf.Max(1e-4f, radius(b));
                float wt = 1f / (d * d * d * d + 1e-3f);
                best.Add((b, wt));
            }
            best.Sort((x, y) => y.w.CompareTo(x.w));
            if (best.Count > 3) best.RemoveRange(3, best.Count - 3);
            float sum = 0f;
            foreach (var x in best) sum += x.w;
            for (int i = 0; i < best.Count; i++) best[i] = (best[i].bone, best[i].w / Mathf.Max(1e-8f, sum));
            // Drop tiny weights (keeps the shoulders from pulling on far-away flesh).
            if (best.Count == 3 && best[2].w < 0.08f)
            {
                float s2 = best[0].w + best[1].w;
                best = new List<(int, float)> { (best[0].bone, best[0].w / s2), (best[1].bone, best[1].w / s2) };
            }
            return best;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        // ================================================================== assets

        static void Save(Rigged r)
        {
            Ensure("Assets/Characters/Models");
            Ensure(Folder);
            Ensure(Folder + "/Materials");

            // Material slots
            var slotOf = new Dictionary<int, int>();
            var mats = new List<Material>();
            for (int i = 0; i < r.mats.Count; i++)
            {
                bool used = false;
                foreach (int m in r.triMat) if (m == i) { used = true; break; }
                if (!used) continue;
                slotOf[i] = mats.Count;
                mats.Add(MaterialFor(r.mats[i]));
            }

            var mesh = new Mesh { name = "Soldier", indexFormat = r.v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = r.v;
            mesh.normals = r.n;
            var lists = new List<int>[mats.Count];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            for (int t = 0; t < r.triMat.Length; t++)
            {
                var l = lists[slotOf[r.triMat[t]]];
                l.Add(r.tri[t * 3]); l.Add(r.tri[t * 3 + 1]); l.Add(r.tri[t * 3 + 2]);
            }
            mesh.subMeshCount = lists.Length;
            for (int i = 0; i < lists.Length; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.boneWeights = r.w;
            int nb = (int)B.Count;
            var bind = new Matrix4x4[nb];
            for (int i = 0; i < nb; i++) bind[i] = Matrix4x4.Translate(-r.joint[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath) != null) AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(mesh, MeshPath);

            // Hierarchy
            var root = new GameObject("Soldier");
            var bones = new Transform[nb];
            for (int i = 0; i < nb; i++) bones[i] = new GameObject(NameOf((B)i)).transform;
            for (int i = 0; i < nb; i++)
            {
                var p = ParentOf((B)i);
                bones[i].SetParent(p == B.Count ? root.transform : bones[(int)p], false);
            }
            for (int i = 0; i < nb; i++)
            {
                var p = ParentOf((B)i);
                bones[i].localPosition = r.joint[i] - (p == B.Count ? Vector3.zero : r.joint[(int)p]);
                bones[i].localRotation = Quaternion.identity;
            }
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[(int)B.Hips];
            smr.sharedMaterials = mats.ToArray();
            smr.localBounds = new Bounds(mesh.bounds.center - r.joint[(int)B.Hips], mesh.bounds.size * 1.4f);

            // Humanoid avatar
            var avatar = BuildAvatar(root, bones);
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
            Debug.Log($"[Characters] Soldier: {r.v.Length} vertices, {r.tri.Length / 3} triangles, {mats.Count} materials, {nb} bones, avatar {(avatar != null && avatar.isHuman ? "humanoid" : "MISSING")}");
        }

        internal static Avatar BuildAvatar(GameObject root, Transform[] bones, string label = "Soldier")
        {
            var map = new List<(HumanBodyBones hb, B b)>
            {
                (HumanBodyBones.Hips, B.Hips), (HumanBodyBones.Spine, B.Spine), (HumanBodyBones.Chest, B.Spine1), (HumanBodyBones.UpperChest, B.Spine2),
                (HumanBodyBones.Neck, B.Neck), (HumanBodyBones.Head, B.Head),
                (HumanBodyBones.LeftShoulder, B.LShoulder), (HumanBodyBones.LeftUpperArm, B.LArm), (HumanBodyBones.LeftLowerArm, B.LForeArm), (HumanBodyBones.LeftHand, B.LHand),
                (HumanBodyBones.RightShoulder, B.RShoulder), (HumanBodyBones.RightUpperArm, B.RArm), (HumanBodyBones.RightLowerArm, B.RForeArm), (HumanBodyBones.RightHand, B.RHand),
                (HumanBodyBones.LeftUpperLeg, B.LUpLeg), (HumanBodyBones.LeftLowerLeg, B.LLeg), (HumanBodyBones.LeftFoot, B.LFoot), (HumanBodyBones.LeftToes, B.LToe),
                (HumanBodyBones.RightUpperLeg, B.RUpLeg), (HumanBodyBones.RightLowerLeg, B.RLeg), (HumanBodyBones.RightFoot, B.RFoot), (HumanBodyBones.RightToes, B.RToe),
                (HumanBodyBones.LeftThumbProximal, B.LThumb1), (HumanBodyBones.LeftThumbIntermediate, B.LThumb2), (HumanBodyBones.LeftThumbDistal, B.LThumb3),
                (HumanBodyBones.LeftIndexProximal, B.LIndex1), (HumanBodyBones.LeftIndexIntermediate, B.LIndex2), (HumanBodyBones.LeftIndexDistal, B.LIndex3),
                (HumanBodyBones.LeftMiddleProximal, B.LMiddle1), (HumanBodyBones.LeftMiddleIntermediate, B.LMiddle2), (HumanBodyBones.LeftMiddleDistal, B.LMiddle3),
                (HumanBodyBones.LeftLittleProximal, B.LPinky1), (HumanBodyBones.LeftLittleIntermediate, B.LPinky2), (HumanBodyBones.LeftLittleDistal, B.LPinky3),
                (HumanBodyBones.RightThumbProximal, B.RThumb1), (HumanBodyBones.RightThumbIntermediate, B.RThumb2), (HumanBodyBones.RightThumbDistal, B.RThumb3),
                (HumanBodyBones.RightIndexProximal, B.RIndex1), (HumanBodyBones.RightIndexIntermediate, B.RIndex2), (HumanBodyBones.RightIndexDistal, B.RIndex3),
                (HumanBodyBones.RightMiddleProximal, B.RMiddle1), (HumanBodyBones.RightMiddleIntermediate, B.RMiddle2), (HumanBodyBones.RightMiddleDistal, B.RMiddle3),
                (HumanBodyBones.RightLittleProximal, B.RPinky1), (HumanBodyBones.RightLittleIntermediate, B.RPinky2), (HumanBodyBones.RightLittleDistal, B.RPinky3),
            };
            var human = new List<HumanBone>();
            foreach (var (hb, b) in map)
                human.Add(new HumanBone { boneName = NameOf(b), humanName = HumanTrait.BoneName[(int)hb], limit = new HumanLimit { useDefaultValues = true } });
            var skel = new List<SkeletonBone> { new SkeletonBone { name = root.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one } };
            foreach (var t in bones)
                skel.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one });
            var bodyT = root.transform.Find("Body");
            if (bodyT != null) skel.Add(new SkeletonBone { name = bodyT.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one });
            var hd = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skel.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(root, hd);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"[Characters] {label}: couldn't build a humanoid avatar (the animation finds bones by name anyway).");
                return null;
            }
            avatar.name = label + " Avatar";
            return avatar;
        }

        static Shader _lit;

        /// <summary>The OBJ came without its .mtl: a material per slot name, in the HSC armour colours.</summary>
        static Material MaterialFor(string slot)
        {
            string key = slot.ToLowerInvariant();
            Color c; float metal, smooth; Color emit = Color.black;
            if (key.StartsWith("body")) { c = new Color(0.13f, 0.14f, 0.16f); metal = 0.55f; smooth = 0.5f; }                   // armour plates: graphite
            else if (key.StartsWith("glow")) { c = new Color(0.05f, 0.3f, 0.35f); metal = 0f; smooth = 0.8f; emit = new Color(0.2f, 0.85f, 1f) * 3.2f; }
            else if (key.StartsWith("logo")) { c = new Color(0.85f, 0.95f, 1f); metal = 0f; smooth = 0.7f; emit = new Color(0.55f, 0.9f, 1f) * 1.6f; }
            else if (key.StartsWith("metal")) { c = new Color(0.62f, 0.64f, 0.68f); metal = 1f; smooth = 0.72f; }
            else if (key == "wires") { c = new Color(0.75f, 0.32f, 0.08f); metal = 0.2f; smooth = 0.45f; }
            else if (key == "form") { c = new Color(0.2f, 0.09f, 0.1f); metal = 0f; smooth = 0.62f; }                           // the organic body under the armour
            else if (key.StartsWith("head")) { c = new Color(0.5f, 0.43f, 0.41f); metal = 0f; smooth = 0.4f; }
            else if (key.StartsWith("high-poly")) { c = new Color(0.25f, 0.04f, 0.03f); metal = 0f; smooth = 0.9f; emit = new Color(1f, 0.22f, 0.15f) * 2.2f; }   // eyes
            else if (key == "plastic.002") { c = new Color(0.045f, 0.05f, 0.055f); metal = 0.1f; smooth = 0.35f; }
            else if (key == "plastic.003") { c = new Color(0.22f, 0.24f, 0.27f); metal = 0.2f; smooth = 0.45f; }
            else if (key == "plastic.008") { c = new Color(0.36f, 0.38f, 0.42f); metal = 0.2f; smooth = 0.5f; }
            else { c = new Color(0.3f, 0.32f, 0.35f); metal = 0.3f; smooth = 0.45f; }

            string safe = slot.Replace('.', '_');
            string path = $"{Folder}/Materials/Soldier_{safe}.mat";
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(_lit) { name = "Soldier_" + safe };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emit.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== character definition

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
                def.characterId = "soldier";
                def.displayName = "Soldier";
                def.title = "HSC Reconstruction // HSC-MED-0001";
                def.role = "CYBORG HUNTER";
                def.bio = "Pulled out of a burning wreck with no name, no face and no records, and rebuilt by HSC's emergency cybernetic " +
                          "reconstruction. Compatibility: partial. HSC calls it a second life; the bill says $100,000,000. " +
                          "Hunts bounties to pay it off, keeps a burnt teddy bear he can't explain, and dreams about a little girl.";
                def.accent = new Color(0.25f, 0.85f, 1f);
                def.order = 0;
                def.selectable = true;
                def.height = 1.9f;
                def.eyeHeight = 1.75f;   // CharacterDefinition.OnValidate caps it here
                def.modelYaw = 0f;
                def.maxHealth = 125f;
                def.moveSpeed = 1f;
                def.jumpHeight = 1f;
                def.damage = 1.05f;
                def.damageTaken = 0.92f;
                def.healthRegen = 1f;
                def.activeAbility = Ability<StatBoostAbility>("Soldier_Overclock", a =>
                {
                    a.abilityName = "Overclock";
                    a.description = "Pushes the HSC implants past their safety limits: faster, harder-hitting and tougher for a few seconds.";
                    a.color = new Color(0.25f, 0.85f, 1f);
                    a.cooldown = 40f;
                    a.duration = 8f;
                    a.useWithKey = true;
                    a.moveSpeed = 1.25f;
                    a.damage = 1.3f;
                    a.reloadSpeed = 1.5f;
                    a.damageTaken = 0.8f;
                    a.statusText = "OVERCLOCKED";
                });
                def.passiveAbilities = new List<CharacterAbility>
                {
                    Ability<StatBoostAbility>("Soldier_ReinforcedFrame", a =>
                    {
                        a.abilityName = "Reinforced Frame";
                        a.description = "A war-surplus chassis under the skin: takes less damage, shrugs off knockback and never takes fall damage.";
                        a.color = new Color(0.6f, 0.7f, 0.8f);
                        a.damageTaken = 0.9f;
                        a.knockback = 0.6f;
                        a.noFallDamage = true;
                        a.tintScreen = false;
                    }),
                    Ability<StatBoostAbility>("Soldier_TargetingOptics", a =>
                    {
                        a.abilityName = "Targeting Optics";
                        a.description = "HSC eyes: a little more damage with every weapon, and faster reloads.";
                        a.color = new Color(1f, 0.35f, 0.3f);
                        a.damage = 1.06f;
                        a.reloadSpeed = 1.1f;
                        a.tintScreen = false;
                    }),
                };
            }
            EditorUtility.SetDirty(def);
        }

        internal static T Ability<T>(string file, Action<T> setup) where T : CharacterAbility
        {
            string path = $"{AbilityFolder}/{file}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<T>();
                setup(a);
                AssetDatabase.CreateAsset(a, path);
            }
            return a;
        }

        internal static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
