using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Bounties;
using Bounties.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts.EditorTools
{
    /// <summary>
    /// Tools ▸ Districts ▸ Set Up Zone Bosses And Zones.
    ///
    /// Creates the zone assets (Assets/Districts/Resources/Districts: edit their required / recommended levels there)
    /// and turns the character models in Assets/Bounties/Characters into zone bosses:
    ///  - Subs:  Alien Blue, Alien Black, Lowman
    ///  - Slums: Mutant, Spartan, Warrok
    ///  - Rich:  Business Man, Cyborg Katana, Mordred
    /// Models without a skeleton (Business Man, Lowman, Mordred) get one built for them, so the bounty animator can
    /// walk them, swing at you and knock them down; models without textures get materials. Existing bounty and
    /// zone assets are never overwritten (use Rebuild Boss Models to redo only the models).
    /// </summary>
    [InitializeOnLoad]
    public static class BossSetup
    {
        const string ZoneFolder = "Assets/Districts/Resources/Districts";
        const string Chars = "Assets/Bounties/Characters";
        const string AbilitiesFolder = "Assets/Bounties/Abilities";
        const string DataFolder = "Assets/Bounties/Resources/Bounties";

        static double _idleSince = -1, _start;

        static BossSetup()
        {
            if (!Application.isBatchMode || Environment.GetEnvironmentVariable("BOSS_SETUP") != "1") return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            _start = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _start > 2400) { Debug.LogError("[Districts] boss setup timed out"); EditorApplication.Exit(2); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { _idleSince = -1; return; }
            if (_idleSince < 0) _idleSince = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - _idleSince < 8) return;
            EditorApplication.update -= Tick;
            int code = 0;
            try { Run(Environment.GetEnvironmentVariable("BOSS_REBUILD") == "1"); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            if (Environment.GetEnvironmentVariable("BOSS_SETUP_STAY") != "1") EditorApplication.Exit(code);
        }

        [MenuItem("Tools/Districts/Set Up Zone Bosses And Zones", priority = 0)]
        static void MenuSetup() => Run(false);

        [MenuItem("Tools/Districts/Rebuild Boss Models", priority = 1)]
        static void MenuRebuild() => Run(true);

        public static void Run(bool rebuildModels)
        {
            EnsureFolder(ZoneFolder);
            EnsureFolder(AbilitiesFolder);
            EnsureFolder(DataFolder);
            Zones();

            var models = new Dictionary<string, GameObject>
            {
                ["Alien Blue"] = LoadModel("Alien Blue", false),
                ["Alien Black"] = LoadModel("Alien Black", false),
                ["Cyborg Katana"] = BuildCyborg(rebuildModels),
                ["Spartan"] = BuildSpartan(rebuildModels),
                ["Business Man"] = BuildBusinessMan(rebuildModels),
                ["Lowman"] = BuildLowman(rebuildModels),
                ["Mordred"] = BuildMordred(rebuildModels),
            };
            foreach (var kv in models) Debug.Log($"[Districts] model {kv.Key}: {(kv.Value != null ? AssetDatabase.GetAssetPath(kv.Value) : "MISSING")}");

            Bosses(models);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Districts] Zone bosses and zones are ready.");
        }

        // ================================================================== zones

        static void Zones()
        {
            foreach (ZoneId id in Enum.GetValues(typeof(ZoneId)))
            {
                string path = $"{ZoneFolder}/{id}.asset";
                if (AssetDatabase.LoadAssetAtPath<ZoneDefinition>(path) != null) continue;
                var z = ScriptableObject.CreateInstance<ZoneDefinition>();
                z.id = id;
                ZoneDefinition.Defaults(z);
                AssetDatabase.CreateAsset(z, path);
                Debug.Log($"[Districts] created zone {path}");
            }
        }

        // ================================================================== models

        static string ModelPath(string name) => $"{Chars}/{name}/{name}.fbx";
        static string PrefabPath(string name) => $"{Chars}/{name}/{name} Boss.prefab";

        static GameObject LoadModel(string name, bool readable)
        {
            string path = ModelPath(name);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter)) { Debug.LogWarning($"[Districts] {path} not found"); return null; }
            BountyCharacterImporter.Prepare(path);
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (readable && !mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static GameObject Existing(string name, bool rebuild)
        {
            if (rebuild) return null;
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
        }

        static GameObject Instance(GameObject model, string name)
        {
            var go = UnityEngine.Object.Instantiate(model);
            go.name = name;
            go.transform.position = Vector3.zero;
            return go;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(name));
            UnityEngine.Object.DestroyImmediate(go);
            Debug.Log($"[Districts] saved {PrefabPath(name)}");
            return prefab;
        }

        // ------------------------------------------------------------------ Cyborg Katana (humanoid, untextured)

        static GameObject BuildCyborg(bool rebuild)
        {
            const string name = "Cyborg Katana";
            var have = Existing(name, rebuild);
            if (have != null) return have;
            var model = LoadModel(name, false);
            if (model == null) return null;
            string f = $"{Chars}/{name}";
            var gear = Mat(f, "Ronin Gear", new Color(0.16f, 0.17f, 0.19f), 0.8f, 0.6f);
            var mats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
            {
                ["Body"] = Mat(f, "Ronin Bodysuit", new Color(0.055f, 0.055f, 0.07f), 0.35f, 0.58f),
                ["headgear"] = Mat(f, "Ronin Helmet", new Color(0.03f, 0.03f, 0.035f), 0.6f, 0.93f, new Color(0.9f, 0.04f, 0.1f) * 0.45f),
                ["gear"] = gear,
                ["Gear 2"] = Mat(f, "Ronin Accent", new Color(0.55f, 0.04f, 0.07f), 0.4f, 0.6f, new Color(0.6f, 0.02f, 0.05f) * 0.3f),
                ["Vest and Belt"] = Mat(f, "Ronin Harness", new Color(0.045f, 0.045f, 0.05f), 0.1f, 0.45f),
                ["Hood"] = Mat(f, "Ronin Hood", new Color(0.09f, 0.09f, 0.1f), 0f, 0.3f),
                ["Boot"] = Mat(f, "Ronin Boots", new Color(0.035f, 0.035f, 0.04f), 0.2f, 0.65f),
                ["pistol1"] = Mat(f, "Ronin Pistol", new Color(0.12f, 0.12f, 0.13f), 0.85f, 0.55f),
                ["Katana"] = Mat(f, "Ronin Katana", new Color(0.78f, 0.8f, 0.84f), 1f, 0.88f, new Color(1f, 0.1f, 0.15f) * 0.25f),
            };
            var go = Instance(model, name);
            Remap(go, mats, gear, null);
            AttachLooseProps(go);
            FixHumanoid(go);
            return SavePrefab(go, name);
        }

        // ------------------------------------------------------------------ Spartan (humanoid, untextured armour pieces)

        static GameObject BuildSpartan(bool rebuild)
        {
            const string name = "Spartan";
            var have = Existing(name, rebuild);
            if (have != null) return have;
            var model = LoadModel(name, false);
            if (model == null) return null;
            string f = $"{Chars}/{name}";
            var armor = Mat(f, "Spartan Armor", new Color(0.27f, 0.31f, 0.19f), 0.55f, 0.5f);
            var dark = Mat(f, "Spartan Armor Dark", new Color(0.11f, 0.12f, 0.1f), 0.65f, 0.45f);
            var suit = Mat(f, "Spartan Undersuit", new Color(0.055f, 0.055f, 0.06f), 0.2f, 0.35f);
            var visor = Mat(f, "Spartan Visor", new Color(1f, 0.64f, 0.18f), 1f, 0.95f, new Color(1f, 0.5f, 0.08f) * 0.35f);
            var go = Instance(model, name);
            Remap(go, null, armor, r =>
            {
                string n = r.name;
                if (n.IndexOf("Visor", StringComparison.OrdinalIgnoreCase) >= 0) return visor;
                if (n.Equals("Neck", StringComparison.OrdinalIgnoreCase)) return suit;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null && smr.sharedMesh != null && smr.sharedMesh.vertexCount < 200) return dark;
                return armor;
            });
            FixHumanoid(go);
            return SavePrefab(go, name);
        }

        static void Remap(GameObject go, Dictionary<string, Material> byName, Material fallback, Func<Renderer, Material> byRenderer)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = byRenderer?.Invoke(r);
                    if (m == null && byName != null && mats[i] != null) byName.TryGetValue(mats[i].name.Replace(" (Instance)", ""), out m);
                    mats[i] = m != null ? m : fallback;
                }
                r.sharedMaterials = mats;
            }
        }

        static HashSet<Transform> SkinnedBones(GameObject go)
        {
            var set = new HashSet<Transform>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones)
                    if (b != null) set.Add(b);
            return set;
        }

        static Transform FindBone(GameObject go, HashSet<Transform> among, string name)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (among != null && !among.Contains(t)) continue;
                string n = t.name;
                if (n.Equals(name, StringComparison.OrdinalIgnoreCase) || n.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase) ||
                    n.EndsWith("_" + name, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        /// <summary>Weapons and gear that are loose meshes (not skinned, not under a bone) ride the nearest hand or thigh.</summary>
        static void AttachLooseProps(GameObject go)
        {
            var bones = SkinnedBones(go);
            var rHand = FindBone(go, bones, "RightHand");
            var lHand = FindBone(go, bones, "LeftHand");
            var rThigh = FindBone(go, bones, "RightUpLeg");
            var lThigh = FindBone(go, bones, "LeftUpLeg");
            var rKnee = FindBone(go, bones, "RightLeg");
            var lKnee = FindBone(go, bones, "LeftLeg");
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<Renderer>();
                if (r == null) continue;
                bool onBone = false;
                for (var t = mf.transform.parent; t != null && t != go.transform; t = t.parent)
                    if (bones.Contains(t)) { onBone = true; break; }
                if (onBone) { Debug.Log($"[Districts] {go.name}: {mf.name} already rides {mf.transform.parent.name}"); continue; }
                var b = r.bounds;
                Transform to;
                if (mf.name.IndexOf("katana", StringComparison.OrdinalIgnoreCase) >= 0 || mf.name.IndexOf("sword", StringComparison.OrdinalIgnoreCase) >= 0)
                    to = Closest(b, rHand, lHand);
                else
                {
                    float dr = rThigh != null && rKnee != null ? b.SqrDistance((rThigh.position + rKnee.position) * 0.5f) : float.MaxValue;
                    float dl = lThigh != null && lKnee != null ? b.SqrDistance((lThigh.position + lKnee.position) * 0.5f) : float.MaxValue;
                    to = dr <= dl ? rThigh : lThigh;
                }
                if (to == null) continue;
                mf.transform.SetParent(to, true);
                Debug.Log($"[Districts] {go.name}: {mf.name} attached to {to.name}");
            }
        }

        static Transform Closest(Bounds b, params Transform[] ts)
        {
            Transform best = null;
            float bd = float.MaxValue;
            foreach (var t in ts)
            {
                if (t == null) continue;
                float d = b.SqrDistance(t.position);
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

        static readonly (HumanBodyBones hb, string name)[] RigBones =
        {
            (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.Spine, "Spine"), (HumanBodyBones.Chest, "Spine1"), (HumanBodyBones.UpperChest, "Spine2"),
            (HumanBodyBones.Neck, "Neck"), (HumanBodyBones.Head, "Head"),
            (HumanBodyBones.LeftUpperArm, "LeftArm"), (HumanBodyBones.LeftLowerArm, "LeftForeArm"), (HumanBodyBones.LeftHand, "LeftHand"),
            (HumanBodyBones.RightUpperArm, "RightArm"), (HumanBodyBones.RightLowerArm, "RightForeArm"), (HumanBodyBones.RightHand, "RightHand"),
            (HumanBodyBones.LeftUpperLeg, "LeftUpLeg"), (HumanBodyBones.LeftLowerLeg, "LeftLeg"), (HumanBodyBones.LeftFoot, "LeftFoot"),
            (HumanBodyBones.RightUpperLeg, "RightUpLeg"), (HumanBodyBones.RightLowerLeg, "RightLeg"), (HumanBodyBones.RightFoot, "RightFoot"),
        };

        /// <summary>
        /// The bounty animator drives the bones the avatar maps. Some rigs (HumanIK exports) map a control skeleton
        /// that doesn't deform the mesh: then the avatar is dropped and the skin bones are renamed so they are found by name.
        /// </summary>
        static void FixHumanoid(GameObject go)
        {
            var anim = go.GetComponent<Animator>();
            var skinned = SkinnedBones(go);
            bool ok = anim != null && anim.avatar != null && anim.avatar.isHuman;
            var wrong = new List<string>();
            if (ok)
            {
                foreach (var (hb, n) in RigBones)
                {
                    if (hb == HumanBodyBones.Chest || hb == HumanBodyBones.UpperChest) continue;
                    var t = anim.GetBoneTransform(hb);
                    if (t == null || !skinned.Contains(t)) wrong.Add(n + "=" + (t != null ? t.name : "none"));
                }
            }
            if (ok && wrong.Count == 0) { Debug.Log($"[Districts] {go.name}: humanoid avatar maps the skin bones"); return; }
            Debug.Log($"[Districts] {go.name}: avatar maps bones that don't move the mesh ({string.Join(", ", wrong)}); renaming the skin bones instead");
            if (anim != null) UnityEngine.Object.DestroyImmediate(anim);
            foreach (var (_, n) in RigBones)
            {
                var t = FindBone(go, skinned, n);
                if (t != null) t.name = "Rig:" + n;
                else Debug.LogWarning($"[Districts] {go.name}: no skin bone for {n}");
            }
        }

        // ================================================================== auto-rig (models without a skeleton)

        const int N = 17;
        static readonly string[] BoneNames =
        {
            "Hips", "Spine", "Spine2", "Neck", "Head",
            "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot",
        };
        static readonly int[] Parent = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15 };
        static readonly int[] Child = { 1, 2, 3, 4, -1, 6, 7, -1, 9, 10, -1, 12, 13, -1, 15, 16, -1 };
        // Capsule radius of each bone's flesh, as a fraction of the height.
        static readonly float[] Radius = { 0.10f, 0.10f, 0.11f, 0.045f, 0.07f, 0.045f, 0.04f, 0.033f, 0.045f, 0.04f, 0.033f, 0.075f, 0.055f, 0.045f, 0.075f, 0.055f, 0.045f };
        // -1 = character's left (-X when facing +Z), +1 = right.
        static readonly int[] Side = { 0, 0, 0, 0, 0, -1, -1, -1, 1, 1, 1, -1, -1, -1, 1, 1, 1 };

        sealed class Skel
        {
            public readonly Vector3[] j = new Vector3[N], a = new Vector3[N], b = new Vector3[N];
            public readonly float[] r = new float[N];
            public float H, cx, minY;
        }

        /// <summary>
        /// Joints from a template: x in heights from the bounds centre (+ = the character's right), y in heights above
        /// the feet. Depth comes from the mesh: the middle of the cross-section around each joint.
        /// </summary>
        static Skel MakeSkeleton(Vector2[] spec, Vector3[] v, Bounds bb)
        {
            var s = new Skel { H = bb.size.y, minY = bb.min.y };
            float H = s.H;
            s.cx = bb.center.x + spec[0].x * H;
            for (int i = 0; i < N; i++)
            {
                float x = bb.center.x + spec[i].x * H;
                float y = bb.min.y + spec[i].y * H;
                bool torso = i <= 4;
                float rx = (torso ? 0.06f : 0.03f) * H, ry = (torso ? 0.04f : 0.03f) * H;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int k = 0; k < v.Length; k++)
                {
                    var p = v[k];
                    if (Mathf.Abs(p.x - x) > rx || Mathf.Abs(p.y - y) > ry) continue;
                    if (p.z < lo) lo = p.z;
                    if (p.z > hi) hi = p.z;
                }
                s.j[i] = new Vector3(x, y, lo <= hi ? (lo + hi) * 0.5f : bb.center.z);
            }
            for (int i = 0; i < N; i++)
            {
                s.r[i] = Radius[i] * H;
                s.a[i] = s.j[i];
                if (Child[i] >= 0) s.b[i] = s.j[Child[i]];
                else if (i == 4) s.b[i] = s.j[i] + Vector3.up * 0.12f * H;
                else if (i == 7 || i == 10) s.b[i] = s.j[i] + (s.j[i] - s.j[i - 1]).normalized * 0.085f * H;
                else s.b[i] = new Vector3(s.j[i].x, s.minY + 0.015f * H, s.j[i].z + 0.09f * H);   // feet: toes forward
            }
            s.a[0] = s.j[0] - Vector3.up * 0.07f * H;   // the pelvis hangs below the hip joint
            return s;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Closest bone (by capsule) a point belongs to, limited to the given bones and to the point's side.</summary>
        static int Nearest(Skel s, Vector3 p, IList<int> bones)
        {
            int best = bones[0];
            float bd = float.MaxValue;
            foreach (int i in bones)
            {
                float d = SegDist(p, s.a[i], s.b[i]) / s.r[i];
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Smooth skin weights: the two closest bones (capsule distance / radius), inverse fourth power.</summary>
        static int Weigh(Skel s, Vector3 p, out BoneWeight bw)
        {
            int b0 = 0, b1 = 0;
            float w0 = 0f, w1 = 0f;
            for (int i = 0; i < N; i++)
            {
                if (Side[i] != 0 && Side[i] * (p.x - s.cx) < -0.015f * s.H) continue;
                float d = SegDist(p, s.a[i], s.b[i]) / s.r[i];
                float w = 1f / (d * d * d * d + 1e-3f);
                if (w > w0) { b1 = b0; w1 = w0; b0 = i; w0 = w; }
                else if (w > w1) { b1 = i; w1 = w; }
            }
            float sum = w0 + w1;
            bw = new BoneWeight { boneIndex0 = b0, weight0 = w0 / sum, boneIndex1 = b1, weight1 = w1 / sum };
            return b0;
        }

        /// <summary>
        /// Vertex clustering: snaps vertices to a grid of <paramref name="cell"/>-sized cubes (one vertex per cube,
        /// per rough normal direction and per tag, so creases and separate parts stay apart) and drops collapsed triangles.
        /// </summary>
        static void Cluster(Vector3[] v, Vector3[] n, int[] tri, int[] vTag, float cell,
                            out Vector3[] ov, out Vector3[] on, out int[] otri, out int[] ovTag)
        {
            var min = v[0];
            foreach (var p in v) min = Vector3.Min(min, p);
            var cellOf = new Dictionary<long, int>(v.Length / 4);
            var cellSum = new List<Vector3>();
            var cellCount = new List<int>();
            var vCell = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var q = (v[i] - min) / cell;
                long key = ((long)(int)q.x * 8192 + (int)q.y) * 8192 + (int)q.z;
                if (!cellOf.TryGetValue(key, out int c))
                {
                    c = cellSum.Count;
                    cellOf[key] = c;
                    cellSum.Add(Vector3.zero);
                    cellCount.Add(0);
                }
                cellSum[c] += v[i];
                cellCount[c]++;
                vCell[i] = c;
            }
            var clusterOf = new Dictionary<long, int>(cellSum.Count * 2);
            var nSum = new List<Vector3>();
            var cCell = new List<int>();
            var cTag = new List<int>();
            var remap = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var nn = n[i];
                int bx = Mathf.Clamp(Mathf.RoundToInt(nn.x * 1.2f), -1, 1), by = Mathf.Clamp(Mathf.RoundToInt(nn.y * 1.2f), -1, 1), bz = Mathf.Clamp(Mathf.RoundToInt(nn.z * 1.2f), -1, 1);
                int bucket = (bx + 1) * 9 + (by + 1) * 3 + (bz + 1);
                int tag = vTag != null ? vTag[i] : 0;
                long key = ((long)vCell[i] * 27 + bucket) * 1024 + tag;
                if (!clusterOf.TryGetValue(key, out int c))
                {
                    c = nSum.Count;
                    clusterOf[key] = c;
                    nSum.Add(Vector3.zero);
                    cCell.Add(vCell[i]);
                    cTag.Add(tag);
                }
                nSum[c] += nn;
                remap[i] = c;
            }
            var seen = new HashSet<(int, int, int)>();
            var tris = new List<int>(tri.Length / 3);
            for (int t = 0; t < tri.Length; t += 3)
            {
                int a = remap[tri[t]], b = remap[tri[t + 1]], c = remap[tri[t + 2]];
                if (cCell[a] == cCell[b] || cCell[b] == cCell[c] || cCell[a] == cCell[c]) continue;
                int x0 = Math.Min(a, Math.Min(b, c)), x2 = Math.Max(a, Math.Max(b, c)), x1 = a + b + c - x0 - x2;
                if (!seen.Add((x0, x1, x2))) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            ov = new Vector3[nSum.Count];
            on = new Vector3[nSum.Count];
            ovTag = cTag.ToArray();
            for (int i = 0; i < ov.Length; i++)
            {
                ov[i] = cellSum[cCell[i]] / cellCount[cCell[i]];
                on[i] = nSum[i].sqrMagnitude > 1e-12f ? nSum[i].normalized : Vector3.up;
            }
            otri = tris.ToArray();
        }

        /// <summary>
        /// Model space of the rigged copy: the instance as the importer places it (its own rotation and scale
        /// included, so +Y is up and the character faces +Z), moved to the origin.
        /// </summary>
        static Matrix4x4 ToModel(GameObject inst) => Matrix4x4.Translate(-inst.transform.position);

        /// <summary>All MeshFilter meshes of an instance merged into model space (one triangle list).</summary>
        static void Collect(GameObject inst, out Vector3[] v, out Vector3[] n, out int[] tri)
        {
            var vl = new List<Vector3>();
            var nl = new List<Vector3>();
            var tl = new List<int>();
            var toRoot = ToModel(inst);
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                var mtx = toRoot * mf.transform.localToWorldMatrix;
                int start = vl.Count;
                var mv = m.vertices;
                var mn = m.normals;
                for (int i = 0; i < mv.Length; i++)
                {
                    vl.Add(mtx.MultiplyPoint3x4(mv[i]));
                    nl.Add(mn != null && mn.Length == mv.Length ? mtx.MultiplyVector(mn[i]).normalized : Vector3.up);
                }
                for (int s = 0; s < m.subMeshCount; s++)
                    foreach (int i in m.GetTriangles(s)) tl.Add(start + i);
            }
            v = vl.ToArray();
            n = nl.ToArray();
            tri = tl.ToArray();
        }

        static Bounds BoundsOf(Vector3[] v)
        {
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            return b;
        }

        /// <summary>A skinned mesh asset: one submesh per material slot, triangles going to the slot most of their corners paint.</summary>
        static Mesh SkinnedMesh(string name, Vector3[] v, Vector3[] n, int[] tri, int[] paint, int slots, BoneWeight[] w, Skel s)
        {
            var mesh = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = v;
            mesh.normals = n;
            var lists = new List<int>[slots];
            for (int i = 0; i < slots; i++) lists[i] = new List<int>();
            for (int t = 0; t < tri.Length; t += 3)
            {
                int pa = paint[tri[t]], pb = paint[tri[t + 1]], pc = paint[tri[t + 2]];
                int slot = pb == pc ? pb : pa;
                lists[slot].Add(tri[t]); lists[slot].Add(tri[t + 1]); lists[slot].Add(tri[t + 2]);
            }
            mesh.subMeshCount = slots;
            for (int i = 0; i < slots; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.boneWeights = w;
            var bind = new Matrix4x4[N];
            for (int i = 0; i < N; i++) bind[i] = Matrix4x4.Translate(-s.j[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            return mesh;
        }

        static GameObject Assemble(string name, Skel s, Mesh mesh, Material[] mats)
        {
            var root = new GameObject(name);
            var bones = new Transform[N];
            for (int i = 0; i < N; i++)
            {
                var b = new GameObject(BoneNames[i]).transform;
                b.SetParent(Parent[i] < 0 ? root.transform : bones[Parent[i]], false);
                b.localPosition = s.j[i] - (Parent[i] < 0 ? Vector3.zero : s.j[Parent[i]]);
                bones[i] = b;
            }
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMaterials = mats;
            smr.localBounds = new Bounds(mesh.bounds.center - s.j[0], mesh.bounds.size * 1.3f);
            return root;
        }

        /// <summary>Saves the mesh as an asset, replacing an older build (its prefab is rebuilt right after).</summary>
        static Mesh SaveMesh(Mesh mesh, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void LogSkeleton(string name, Skel s)
        {
            var sb = new System.Text.StringBuilder($"[Districts] {name} skeleton (H {s.H:F2}):");
            for (int i = 0; i < N; i++) sb.Append($" {BoneNames[i]}{s.j[i]:F2}");
            Debug.Log(sb.ToString());
        }

        // ------------------------------------------------------------------ Business Man (static, suit, hands in pockets)

        static readonly Vector2[] BusinessJoints =
        {
            new Vector2(-0.027f, 0.554f), new Vector2(-0.027f, 0.653f), new Vector2(-0.027f, 0.752f), new Vector2(-0.031f, 0.839f), new Vector2(-0.035f, 0.876f),
            new Vector2(-0.139f, 0.796f), new Vector2(-0.179f, 0.653f), new Vector2(-0.149f, 0.536f),
            new Vector2(0.074f, 0.796f), new Vector2(0.118f, 0.647f), new Vector2(0.097f, 0.536f),
            new Vector2(-0.077f, 0.517f), new Vector2(-0.056f, 0.270f), new Vector2(-0.035f, 0.084f),
            new Vector2(0.037f, 0.517f), new Vector2(0.068f, 0.270f), new Vector2(0.109f, 0.072f),
        };

        static GameObject BuildBusinessMan(bool rebuild)
        {
            const string name = "Business Man";
            var have = Existing(name, rebuild);
            if (have != null) return have;
            var model = LoadModel(name, true);
            if (model == null) return null;
            string f = $"{Chars}/{name}";
            EnsureFolder(f + "/Materials");
            var mats = new[]
            {
                Mat(f, "Chairman Suit", new Color(0.075f, 0.08f, 0.1f), 0.05f, 0.42f),
                Mat(f, "Chairman Shirt", new Color(0.86f, 0.87f, 0.9f), 0f, 0.35f),
                Mat(f, "Chairman Skin", new Color(0.82f, 0.62f, 0.5f), 0f, 0.38f),
                Mat(f, "Chairman Hair", new Color(0.18f, 0.12f, 0.07f), 0f, 0.3f),
                Mat(f, "Chairman Shoes", new Color(0.025f, 0.02f, 0.02f), 0.1f, 0.82f),
            };
            const int Suit = 0, Shirt = 1, Skin = 2, Hair = 3, Shoes = 4;

            var inst = Instance(model, name);
            Collect(inst, out var v, out var n, out var tri);
            UnityEngine.Object.DestroyImmediate(inst);
            var bb = BoundsOf(v);
            var s = MakeSkeleton(BusinessJoints, v, bb);
            LogSkeleton(name, s);
            float H = s.H, y0 = s.minY;
            var head = s.j[4];
            var w = new BoneWeight[v.Length];
            var paint = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int dom = Weigh(s, v[i], out w[i]);
                var p = v[i];
                float y = (p.y - y0) / H;
                float dx = (p.x - s.cx) / H;
                var nn = n[i];
                int slot = Suit;
                if (y > 0.835f)
                {
                    slot = Skin;
                    bool top = y > 0.955f;
                    bool back = y > 0.9f && (p.z < head.z - 0.01f * H) && nn.z < 0.1f;
                    bool side = y > 0.925f && Mathf.Abs(nn.x) > 0.6f && p.z < head.z + 0.02f * H;
                    if (top || back || side) slot = Hair;
                }
                else if (y > 0.805f && Mathf.Abs(dx) < 0.06f && p.z > s.j[3].z) slot = Shirt;   // collar
                else if (y < 0.07f) slot = Shoes;
                else if ((dom == 7 || dom == 10) && p.y < s.j[dom].y - 0.005f * H) slot = Skin;   // hands
                else if (nn.z > 0.25f && p.z > s.j[2].z)
                {
                    // the shirt showing between the lapels (and below the button)
                    float half = y > 0.8f ? 0f
                        : y > 0.65f ? Mathf.Lerp(0.011f, 0.031f, (y - 0.65f) / 0.14f)
                        : y > 0.6f ? Mathf.Lerp(0.03f, 0.011f, (y - 0.6f) / 0.05f)
                        : y > 0.562f ? Mathf.Lerp(0.037f, 0.03f, (y - 0.562f) / 0.038f)
                        : 0f;
                    if (Mathf.Abs(dx) < half) slot = Shirt;
                    else if (y > 0.545f && y < 0.562f && Mathf.Abs(dx) < 0.06f) slot = Shoes;   // belt
                }
                paint[i] = slot;
            }
            var mesh = SkinnedMesh(name + " Body", v, n, tri, paint, mats.Length, w, s);
            mesh = SaveMesh(mesh, $"{f}/{name} Rigged Mesh.asset");
            return SavePrefab(Assemble(name, s, mesh, mats), name);
        }

        // ------------------------------------------------------------------ Lowman (static, 2.2M triangles, A-pose)

        static readonly Vector2[] LowmanJoints =
        {
            new Vector2(0f, 0.539f), new Vector2(0f, 0.663f), new Vector2(0f, 0.763f), new Vector2(0f, 0.835f), new Vector2(0f, 0.862f),
            new Vector2(-0.125f, 0.782f), new Vector2(-0.231f, 0.688f), new Vector2(-0.318f, 0.62f),
            new Vector2(0.125f, 0.782f), new Vector2(0.231f, 0.688f), new Vector2(0.318f, 0.62f),
            new Vector2(-0.056f, 0.501f), new Vector2(-0.087f, 0.264f), new Vector2(-0.112f, 0.084f),
            new Vector2(0.056f, 0.501f), new Vector2(0.087f, 0.264f), new Vector2(0.11f, 0.084f),
        };

        static GameObject BuildLowman(bool rebuild)
        {
            const string name = "Lowman";
            var have = Existing(name, rebuild);
            if (have != null) return have;
            var model = LoadModel(name, true);
            if (model == null) return null;
            string f = $"{Chars}/{name}";
            EnsureFolder(f + "/Materials");
            var mats = new[]
            {
                Mat(f, "Lowman Armor", new Color(0.2f, 0.23f, 0.26f), 0.65f, 0.5f),
                Mat(f, "Lowman Gloves", new Color(0.06f, 0.06f, 0.07f), 0.2f, 0.4f),
                Mat(f, "Lowman Visor", new Color(0.1f, 0.35f, 0.15f), 0.3f, 0.9f, new Color(0.3f, 1f, 0.45f) * 2.2f),
            };
            const int Armor = 0, Gloves = 1, Visor = 2;

            var inst = Instance(model, name);
            Collect(inst, out var v0, out var n0, out var t0);
            UnityEngine.Object.DestroyImmediate(inst);
            var bb = BoundsOf(v0);
            float cell = 0.0045f * bb.size.y;
            Cluster(v0, n0, t0, null, cell, out var v, out var n, out var tri, out _);
            Debug.Log($"[Districts] {name}: {v0.Length} vertices / {t0.Length / 3} triangles -> {v.Length} / {tri.Length / 3}");
            v0 = null; n0 = null; t0 = null;

            var s = MakeSkeleton(LowmanJoints, v, bb);
            LogSkeleton(name, s);
            float H = s.H, y0 = s.minY;
            // The face plate: the front-most surface of the helmet around eye level.
            float frontZ = float.MinValue;
            foreach (var p in v)
                if ((p.y - y0) / H > 0.88f && (p.y - y0) / H < 0.93f && Mathf.Abs(p.x - s.cx) < 0.05f * H) frontZ = Mathf.Max(frontZ, p.z);
            var w = new BoneWeight[v.Length];
            var paint = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int dom = Weigh(s, v[i], out w[i]);
                var p = v[i];
                float y = (p.y - y0) / H;
                int slot = Armor;
                if (dom == 7 || dom == 10) slot = Gloves;
                else if (y > 0.885f && y < 0.925f && Mathf.Abs(p.x - s.cx) < 0.042f * H && p.z > frontZ - 0.035f * H && n[i].z > 0.35f) slot = Visor;
                else if (dom == 3) slot = Gloves;   // the neck seal
                paint[i] = slot;
            }
            var mesh = SkinnedMesh(name + " Body", v, n, tri, paint, mats.Length, w, s);
            mesh = SaveMesh(mesh, $"{f}/{name} Rigged Mesh.asset");
            return SavePrefab(Assemble(name, s, mesh, mats), name);
        }

        // ------------------------------------------------------------------ Mordred (static mech-knight: 252 rigid parts)

        static readonly Vector2[] MordredJoints =
        {
            new Vector2(0f, 0.594f), new Vector2(0f, 0.706f), new Vector2(0f, 0.794f), new Vector2(0f, 0.8625f), new Vector2(0f, 0.894f),
            new Vector2(-0.1375f, 0.806f), new Vector2(-0.144f, 0.7125f), new Vector2(-0.14f, 0.569f),
            new Vector2(0.1375f, 0.806f), new Vector2(0.144f, 0.7125f), new Vector2(0.14f, 0.569f),
            new Vector2(-0.056f, 0.581f), new Vector2(-0.0625f, 0.331f), new Vector2(-0.0625f, 0.056f),
            new Vector2(0.056f, 0.581f), new Vector2(0.0625f, 0.331f), new Vector2(0.0625f, 0.056f),
        };

        static GameObject BuildMordred(bool rebuild)
        {
            const string name = "Mordred";
            var have = Existing(name, rebuild);
            if (have != null) return have;
            var model = LoadModel(name, true);
            if (model == null) return null;
            string f = $"{Chars}/{name}";
            EnsureFolder(f + "/Materials");
            var mats = new[]
            {
                Mat(f, "Mordred Plate", new Color(0.07f, 0.07f, 0.085f), 0.75f, 0.62f),
                Mat(f, "Mordred Gold", new Color(0.83f, 0.62f, 0.26f), 1f, 0.72f),
                Mat(f, "Mordred Glow", new Color(0.4f, 0.02f, 0.04f), 0.2f, 0.8f, new Color(1f, 0.08f, 0.14f) * 3f),
            };
            const int Plate = 0, Gold = 1, Glow = 2;

            var inst = Instance(model, name);
            Collect(inst, out var allV, out _, out _);
            var bb = BoundsOf(allV);
            var s = MakeSkeleton(MordredJoints, allV, bb);
            LogSkeleton(name, s);
            float H = s.H;
            allV = null;

            // Each part rides one bone (its group by name, its side by position) and gets one material (by size).
            var vl = new List<Vector3>();
            var nl = new List<Vector3>();
            var tl = new List<int>();
            var tags = new List<int>();
            var toRoot = ToModel(inst);
            var counts = new int[3];
            int[] body = { 0, 1, 2, 3 }, head = { 4, 3 }, armL = { 5, 6, 7 }, armR = { 8, 9, 10 }, legL = { 11, 12, 13 }, legR = { 14, 15, 16 };
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                var mtx = toRoot * mf.transform.localToWorldMatrix;
                var mv = m.vertices;
                var mn = m.normals;
                var pb = new Bounds(mtx.MultiplyPoint3x4(mv[0]), Vector3.zero);
                var pv = new Vector3[mv.Length];
                for (int i = 0; i < mv.Length; i++) { pv[i] = mtx.MultiplyPoint3x4(mv[i]); pb.Encapsulate(pv[i]); }
                string pn = mf.name;
                bool right = pb.center.x > s.cx;
                int[] group = pn.StartsWith("Arm", StringComparison.OrdinalIgnoreCase) ? (right ? armR : armL)
                    : pn.StartsWith("Leg", StringComparison.OrdinalIgnoreCase) ? (right ? legR : legL)
                    : pn.StartsWith("Head", StringComparison.OrdinalIgnoreCase) ? head
                    : body;
                int bone = Nearest(s, pb.center, group);
                float size = pb.size.magnitude / H;
                int mat = group == head && size < 0.02f ? Glow : size < 0.035f ? Gold : Plate;
                counts[mat]++;
                int start = vl.Count;
                for (int i = 0; i < pv.Length; i++)
                {
                    vl.Add(pv[i]);
                    nl.Add(mn != null && mn.Length == mv.Length ? mtx.MultiplyVector(mn[i]).normalized : Vector3.up);
                    tags.Add(bone * 4 + mat);
                }
                for (int sm = 0; sm < m.subMeshCount; sm++)
                    foreach (int i in m.GetTriangles(sm)) tl.Add(start + i);
            }
            UnityEngine.Object.DestroyImmediate(inst);
            Debug.Log($"[Districts] {name}: parts plate {counts[Plate]}, gold {counts[Gold]}, glow {counts[Glow]}");

            Cluster(vl.ToArray(), nl.ToArray(), tl.ToArray(), tags.ToArray(), 0.004f * H, out var v, out var n, out var tri, out var vt);
            Debug.Log($"[Districts] {name}: {vl.Count} vertices / {tl.Count / 3} triangles -> {v.Length} / {tri.Length / 3}");
            var w = new BoneWeight[v.Length];
            var paint = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                w[i] = new BoneWeight { boneIndex0 = vt[i] / 4, weight0 = 1f };
                paint[i] = vt[i] % 4;
            }
            var mesh = SkinnedMesh(name + " Body", v, n, tri, paint, mats.Length, w, s);
            mesh = SaveMesh(mesh, $"{f}/{name} Rigged Mesh.asset");
            return SavePrefab(Assemble(name, s, mesh, mats), name);
        }

        // ================================================================== materials

        static Shader _lit;

        static Material Mat(string folder, string name, Color baseColor, float metallic, float smoothness, Color emission = default)
        {
            EnsureFolder(folder + "/Materials");
            string path = $"{folder}/Materials/{name}.mat";
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(_lit) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_Color", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== bounties

        static void Bosses(Dictionary<string, GameObject> models)
        {
            // ---------------------------------------------------------- SUBS: the abductions
            Bounty("AlienBlue", models["Alien Blue"], d =>
            {
                d.bountyId = "alien_blue";
                d.caseNumber = "2207-X";
                d.subjectName = "Xeno Subject AZ-2";
                d.alias = "The Blue Visitor";
                d.threat = ThreatLevel.Moderate;
                d.reward = 150000;
                d.classification = "Extraterrestrial (Scout)";
                d.lastSeen = "Subs / Maple Row cul-de-sac";
                d.boardOrder = 10;
                d.zone = ZoneId.Subs;
                d.recommendedLevel = 1;   // the tutorial's first contract: bounties lock below their recommended level
                d.summary = "A tall blue visitor seen crossing back yards after midnight. Linked to four missing-person reports in the Subs. Fast, and it heals if you let it rest.";
                d.caseStory =
                    "The first call came from a retired schoolteacher on Maple Row: something tall and blue was standing in her garden, looking in through the kitchen window. By the time a patrol car arrived it was gone, and so was her neighbour's son.\n\n" +
                    "Three more people have vanished from the Subs since, every one of them taken on a clear night, every one from a house with a back yard that faces the old reservoir. Residents report a humming sound, then lights going out street by street.\n\n" +
                    "AZ-2 is a scout. It avoids fights it can't finish, leaps clean over fences to close distance and spits a charged plasma that burns on the ground. Its tissue knits itself back together if it's left alone for a few seconds, so don't stop shooting.\n\n" +
                    "HSC wants the implant it carries behind its left eye: it's the only thing that tells us where the others are landing.";
                d.height = 1.95f; d.hunch = 8f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.8f; d.runSpeed = 6.2f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.2f; d.attackInterval = 1.15f; d.aggroRange = 36f;
                d.proofName = "Xeno Scout Implant";
                d.abilities = new List<BountyAbility>
                {
                    Ability<LeapStrikeAbility>("AlienBlue_PhaseLeap", a =>
                    {
                        a.abilityName = "Phase Leap";
                        a.description = "Bends gravity under its feet and leaps over fences and cars to land on you. Keep moving sideways.";
                        a.damage = 16f; a.radius = 3.2f; a.apexHeight = 5.5f; a.cooldown = 9f;
                        a.color = new Color(0.35f, 0.85f, 1f);
                    }),
                    Ability<AcidSpitAbility>("AlienBlue_PlasmaSpit", a =>
                    {
                        a.abilityName = "Plasma Spit";
                        a.description = "Spits globs of charged plasma that keep burning where they land.";
                        a.shots = 2; a.damage = 8f; a.puddleDamagePerSecond = 5f; a.puddleDuration = 3f; a.cooldown = 7f;
                        a.color = new Color(0.3f, 0.8f, 1f);
                    }),
                    Ability<RegenerationAbility>("AlienBlue_CellMending", a =>
                    {
                        a.abilityName = "Cell Mending";
                        a.description = "Alien tissue closes its wounds within seconds of the shooting stopping.";
                        a.healPerSecond = 0.018f; a.delay = 5f;
                        a.color = new Color(0.4f, 0.9f, 1f);
                    }),
                };
            });

            Bounty("AlienBlack", models["Alien Black"], d =>
            {
                d.bountyId = "alien_black";
                d.caseNumber = "2209-X";
                d.subjectName = "Xeno Subject NX-7";
                d.alias = "The Night Caller";
                d.threat = ThreatLevel.High;
                d.reward = 200000;
                d.classification = "Extraterrestrial (Abductor)";
                d.lastSeen = "Subs / Hollow Oak Park";
                d.boardOrder = 11;
                d.zone = ZoneId.Subs;
                d.recommendedLevel = 3;
                d.summary = "The one that does the taking. Black, broad and fast in a straight line. It shoves people into the dark and they don't come back.";
                d.caseStory =
                    "Where AZ-2 watches, NX-7 takes. Doorbell footage from Hollow Oak shows it walking up a driveway at 2:14 a.m., the porch light dying as it passes, and the front door opening from the inside.\n\n" +
                    "It is heavier than the scout and doesn't bother hiding. When something gets in its way it charges straight through it; the park's iron gate was found folded in half. Near the end of a fight it goes into a frenzy that two Subs patrol officers did not survive.\n\n" +
                    "It throws out a gravity pulse when you get close. Stay at mid-range, sidestep the charge and keep the pressure on.\n\n" +
                    "Recover its drone core. HSC's lab believes it is how the abductees are being tracked.";
                d.height = 2.05f; d.hunch = 10f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.6f; d.runSpeed = 6.0f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.3f; d.attackInterval = 1.3f; d.aggroRange = 38f;
                d.proofName = "Void Drone Core";
                d.abilities = new List<BountyAbility>
                {
                    Ability<EnrageAbility>("AlienBlack_NightFrenzy", a =>
                    {
                        a.abilityName = "Night Frenzy";
                        a.description = "Badly hurt, it stops caring: faster and hits harder until it drops.";
                        a.healthThreshold = 0.35f; a.speedMultiplier = 1.3f; a.damageMultiplier = 1.25f;
                        a.color = new Color(0.7f, 0.3f, 1f);
                    }),
                    Ability<ChargeAbility>("AlienBlack_VoidRush", a =>
                    {
                        a.abilityName = "Void Rush";
                        a.description = "Drops low, then rushes you in a straight line. Getting hit throws you across the street.";
                        a.damage = 20.5f; a.knockback = 12f; a.speed = 14f; a.cooldown = 10f;
                        a.color = new Color(0.6f, 0.25f, 1f);
                    }),
                    Ability<GroundSlamAbility>("AlienBlack_GravityPulse", a =>
                    {
                        a.abilityName = "Gravity Pulse";
                        a.description = "Slams the ground and releases a pulse that throws everything nearby off its feet.";
                        a.damage = 18.5f; a.radius = 5f; a.knockback = 10f; a.cooldown = 9f;
                        a.color = new Color(0.55f, 0.3f, 1f);
                    }),
                };
            });

            Bounty("Lowman", models["Lowman"], d =>
            {
                d.bountyId = "lowman";
                d.caseNumber = "3318-L";
                d.subjectName = "Dale Lowman";
                d.alias = "The Collector";
                d.threat = ThreatLevel.High;
                d.reward = 250000;
                d.classification = "Armoured Mercenary";
                d.lastSeen = "Subs / Route 9 overpass";
                d.boardOrder = 12;
                d.zone = ZoneId.Subs;
                d.recommendedLevel = 5;
                d.summary = "Ex-private security who sells the visitors what they want: people. Wears armour that no human company made. Carries incendiary rounds.";
                d.caseStory =
                    "Dale Lowman ran night security for a Subs gated community until the night he let the visitors in. Bank records show seven deposits since, each one the morning after an abduction, each one bigger than the last.\n\n" +
                    "He was paid in more than money. The armour he wears now isn't on any manufacturer's list: it hardens under fire and its visor glows the same green as the lights over the reservoir.\n\n" +
                    "He fights like a soldier: shoulder-charges anyone in reach and fires incendiary rounds that set the asphalt burning. Flank him, and hit him while the plating is down.\n\n" +
                    "His dog tags carry the client codes HSC needs to find the people he sold.";
                d.height = 1.95f; d.hunch = 4f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.5f; d.runSpeed = 5.4f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.3f; d.attackInterval = 1.45f; d.aggroRange = 44f;
                d.proofName = "Lowman's Dog Tags";
                d.abilities = new List<BountyAbility>
                {
                    Ability<ArmorPlatingAbility>("Lowman_XenoPlating", a =>
                    {
                        a.abilityName = "Xeno Plating";
                        a.description = "The alien armour hardens under fire and shrugs off most damage for a few seconds.";
                        a.damageTaken = 0.3f; a.duration = 4f; a.cooldown = 15f;
                        a.color = new Color(0.35f, 1f, 0.5f);
                    }),
                    Ability<AcidSpitAbility>("Lowman_IncendiaryRounds", a =>
                    {
                        a.abilityName = "Incendiary Rounds";
                        a.description = "A burst of incendiary rounds. Every hit leaves the ground burning: don't stand in it.";
                        a.shots = 4; a.interval = 0.18f; a.projectileSpeed = 34f; a.gravity = 3f; a.spread = 1.8f;
                        a.damage = 8.5f; a.puddleRadius = 1.1f; a.puddleDamagePerSecond = 6.5f; a.puddleDuration = 3.5f;
                        a.maxRange = 32f; a.cooldown = 7f;
                        a.color = new Color(1f, 0.55f, 0.15f);
                    }),
                    Ability<ChargeAbility>("Lowman_ShoulderCheck", a =>
                    {
                        a.abilityName = "Shoulder Check";
                        a.description = "Drops his shoulder and runs you down. Sidestep and he may hit a wall.";
                        a.damage = 19f; a.speed = 13f; a.knockback = 12f; a.cooldown = 12f;
                        a.color = new Color(0.5f, 0.95f, 0.6f);
                    }),
                };
            });

            // ---------------------------------------------------------- SLUMS: beasts, mutants, deserters
            Bounty("Spartan", models["Spartan"], d =>
            {
                d.bountyId = "spartan";
                d.caseNumber = "5520-S";
                d.subjectName = "Cassius Vane";
                d.alias = "The Spartan";
                d.threat = ThreatLevel.Critical;
                d.reward = 850000;
                d.classification = "Rogue Super-Soldier";
                d.lastSeen = "Slums / Ironworks scrapyard";
                d.boardOrder = 21;
                d.zone = ZoneId.Slums;
                d.recommendedLevel = 17;
                d.summary = "A deserter from a military augmentation program, still in his powered armour. Runs the scrapyard gangs in the Slums. Shielded and jump-jet equipped.";
                d.caseStory =
                    "Cassius Vane was one of twelve soldiers fitted with the Aegis powered suit. When the program was cancelled the other eleven handed their armour back. Vane walked out of the depot in his.\n\n" +
                    "He now runs the Ironworks scrapyard, and with it every chop shop and fence in the western Slums. Gangs pay him in parts and power cells to keep the suit running. Anyone who doesn't pay gets a visit.\n\n" +
                    "The suit projects an energy shield when it takes fire, its jump-jets carry him across a street in one bound, and he breaches doors with his shoulder. When it's nearly broken he fights hardest: don't get greedy at the end.\n\n" +
                    "Recover the suit's ID chip from the back of the helmet.";
                d.height = 2.2f; d.hunch = 5f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.7f; d.runSpeed = 6.3f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.4f; d.attackInterval = 1.3f; d.aggroRange = 46f;
                d.proofName = "Aegis Suit ID Chip";
                d.abilities = new List<BountyAbility>
                {
                    Ability<EnrageAbility>("Spartan_LastStand", a =>
                    {
                        a.abilityName = "Last Stand";
                        a.description = "With the suit failing he overloads the servos: faster and much harder hitting.";
                        a.healthThreshold = 0.3f; a.speedMultiplier = 1.25f; a.damageMultiplier = 1.35f;
                        a.color = new Color(1f, 0.6f, 0.2f);
                    }),
                    Ability<ArmorPlatingAbility>("Spartan_EnergyShield", a =>
                    {
                        a.abilityName = "Energy Shield";
                        a.description = "The suit's shield flares under fire and soaks most of the damage for a few seconds.";
                        a.damageTaken = 0.25f; a.duration = 5f; a.cooldown = 14f;
                        a.color = new Color(1f, 0.8f, 0.3f);
                    }),
                    Ability<LeapStrikeAbility>("Spartan_JumpJet", a =>
                    {
                        a.abilityName = "Jump-Jet Strike";
                        a.description = "Fires the jump-jets, arcs over the street and comes down on top of you.";
                        a.damage = 26.5f; a.radius = 4f; a.apexHeight = 6f; a.cooldown = 9f;
                        a.color = new Color(0.4f, 0.75f, 1f);
                    }),
                    Ability<ChargeAbility>("Spartan_BreachCharge", a =>
                    {
                        a.abilityName = "Breach Charge";
                        a.description = "Lowers his shoulder and charges. He's been through brick walls; you won't stop him.";
                        a.damage = 28.5f; a.knockback = 15f; a.cooldown = 11f;
                        a.color = new Color(1f, 0.45f, 0.25f);
                    }),
                };
            });

            // The original two hunt the Slums now.
            MoveToZone("Mutant", ZoneId.Slums, 20, 14, "Slums / Neon Market");
            MoveToZone("Warrok", ZoneId.Slums, 22, 20, "Slums / Sector 7 freight yards");

            // ---------------------------------------------------------- RICH: money, steel and private armies
            Bounty("BusinessMan", models["Business Man"], d =>
            {
                d.bountyId = "business_man";
                d.caseNumber = "9001-R";
                d.subjectName = "Victor Halloway";
                d.alias = "The Chairman";
                d.threat = ThreatLevel.Critical;
                d.reward = 2000000;
                d.classification = "Augmented Executive";
                d.lastSeen = "Rich / Aurum Tower plaza";
                d.boardOrder = 30;
                d.zone = ZoneId.Rich;
                d.recommendedLevel = 24;
                d.summary = "CEO of Halloway Biotech, and the money behind half the gene labs in the Slums. Looks like a man in a suit. Under the suit he isn't.";
                d.caseStory =
                    "Victor Halloway buys companies, cities and people. The warrant finally came through after an HSC audit traced the Mutant's gene lab, the URSA program's dampener contracts and a dozen missing auditors back to one holding company with his name on it.\n\n" +
                    "He walks the Rich district without guards because he doesn't need them. His tailor also fits dermal weave: armour under the skin that turns bullets for a few seconds at a time. His palms carry kinetic emitters that throw grown men across a plaza.\n\n" +
                    "He doesn't run. He walks straight at you, smiling, and closes the gap faster than you'd believe. If you hurt him, he backs off just long enough for his implants to repair the damage.\n\n" +
                    "Bring back his signet ring. It's the master key to every account HSC needs to freeze.";
                d.height = 1.85f; d.hunch = 2f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.6f; d.runSpeed = 6.6f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.3f; d.attackInterval = 1.2f; d.aggroRange = 40f;
                d.proofName = "Halloway Signet Ring";
                d.abilities = new List<BountyAbility>
                {
                    Ability<ArmorPlatingAbility>("BusinessMan_DermalWeave", a =>
                    {
                        a.abilityName = "Dermal Weave";
                        a.description = "Armour woven under the skin locks up under fire: most damage just stops.";
                        a.damageTaken = 0.2f; a.duration = 5f; a.cooldown = 13f;
                        a.color = new Color(1f, 0.85f, 0.4f);
                    }),
                    Ability<GroundSlamAbility>("BusinessMan_KineticPalm", a =>
                    {
                        a.abilityName = "Kinetic Palm";
                        a.description = "Palm emitters release a shockwave that throws everything around him off its feet.";
                        a.damage = 27f; a.radius = 5.5f; a.knockback = 14f; a.cooldown = 9f;
                        a.color = new Color(1f, 0.9f, 0.55f);
                    }),
                    Ability<ChargeAbility>("BusinessMan_HostileTakeover", a =>
                    {
                        a.abilityName = "Hostile Takeover";
                        a.description = "Straightens his tie and closes the gap in a blur. Getting hit sends you flying.";
                        a.damage = 29f; a.speed = 16f; a.knockback = 14f; a.roarTime = 0.4f; a.cooldown = 10f;
                        a.color = new Color(1f, 0.75f, 0.25f);
                    }),
                    Ability<RegenerationAbility>("BusinessMan_GoldenParachute", a =>
                    {
                        a.abilityName = "Golden Parachute";
                        a.description = "Medical implants repair him the moment you let up. Keep the pressure on.";
                        a.healPerSecond = 0.02f; a.delay = 4.5f;
                        a.color = new Color(1f, 0.85f, 0.35f);
                    }),
                };
            });

            Bounty("CyborgKatana", models["Cyborg Katana"], d =>
            {
                d.bountyId = "cyborg_katana";
                d.caseNumber = "7734-K";
                d.subjectName = "Kaede Imura";
                d.alias = "Ronin";
                d.threat = ThreatLevel.Critical;
                d.reward = 2750000;
                d.classification = "Cybernetic Assassin";
                d.lastSeen = "Rich / Skyline Gardens";
                d.boardOrder = 31;
                d.zone = ZoneId.Rich;
                d.recommendedLevel = 27;
                d.summary = "Corporate assassin with a monomolecular katana and reflexes wired past human limits. Eleven confirmed kills on the Rich district's own security.";
                d.caseStory =
                    "Kaede Imura was the best blade in Halloway Biotech's private security division until she went freelance. Now every corporation in the Rich district wants her dead, and every one of them has hired her at least once.\n\n" +
                    "Her nervous system is overclocked: she moves before you see her move. She blinks across the gap in a single leap, dashes through your line of fire and cuts on the way past. Combat stims keep her standing through wounds that would drop anyone else.\n\n" +
                    "The katana goes through body armour. Do not let her get close, do not stand still, and when her overclock kicks in near the end, back off and shoot.\n\n" +
                    "HSC wants her neural core intact. It holds the client list.";
                d.height = 1.92f; d.hunch = 6f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.9f; d.runSpeed = 7.4f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 2.6f; d.attackInterval = 0.95f; d.aggroRange = 48f;
                d.proofName = "Ronin Neural Core";
                d.abilities = new List<BountyAbility>
                {
                    Ability<EnrageAbility>("CyborgKatana_Overclock", a =>
                    {
                        a.abilityName = "Overclock";
                        a.description = "Pushes her implants past their limits: faster and deadlier until she drops.";
                        a.healthThreshold = 0.4f; a.speedMultiplier = 1.35f; a.damageMultiplier = 1.3f; a.roarTime = 0.6f;
                        a.color = new Color(1f, 0.15f, 0.25f);
                    }),
                    Ability<LeapStrikeAbility>("CyborgKatana_BlinkStrike", a =>
                    {
                        a.abilityName = "Blink Strike";
                        a.description = "Crosses the gap in one leap and comes down blade first where you're heading.";
                        a.crouchTime = 0.3f; a.flightTime = 0.6f; a.apexHeight = 3.5f; a.damage = 31f; a.radius = 3.4f; a.cooldown = 7f;
                        a.color = new Color(1f, 0.2f, 0.3f);
                    }),
                    Ability<ChargeAbility>("CyborgKatana_RoninDash", a =>
                    {
                        a.abilityName = "Ronin Dash";
                        a.description = "A blurring dash that cuts through anything in its path. Sidestep late.";
                        a.speed = 20f; a.maxDuration = 1.1f; a.damage = 32.5f; a.knockback = 10f; a.roarTime = 0.35f; a.cooldown = 8f;
                        a.color = new Color(1f, 0.3f, 0.35f);
                    }),
                    Ability<RegenerationAbility>("CyborgKatana_CombatStims", a =>
                    {
                        a.abilityName = "Combat Stims";
                        a.description = "Stims flood her system whenever the shooting stops: she heals fast.";
                        a.healPerSecond = 0.022f; a.delay = 4f;
                        a.color = new Color(1f, 0.4f, 0.5f);
                    }),
                };
            });

            Bounty("Mordred", models["Mordred"], d =>
            {
                d.bountyId = "mordred";
                d.caseNumber = "0001-M";
                d.subjectName = "MORDRED War-Frame";
                d.alias = "The Black Knight";
                d.threat = ThreatLevel.Critical;
                d.reward = 3500000;
                d.classification = "Corporate War-Frame (piloted)";
                d.lastSeen = "Rich / The Gilded Mile";
                d.boardOrder = 32;
                d.zone = ZoneId.Rich;
                d.recommendedLevel = 30;
                d.summary = "A prototype armoured war-frame stolen from a Rich district arms maker, and the pilot who won't get out of it. The most dangerous thing in the city.";
                d.caseStory =
                    "MORDRED was built to end riots. Three and a half metres of black and gold plate, a shield projector, a plasma mortar and enough servo power to shake a street apart. The arms maker that built it showed it to the board on the Gilded Mile. Its test pilot locked the doors and walked it out through the showroom glass.\n\n" +
                    "Nobody knows what the pilot wants. The frame patrols the Rich district like it still owns the place, and anything that challenges it gets flattened: two private security squads, a police gunship and the last three hunters who took this warrant.\n\n" +
                    "It raises an aegis field when it takes heavy fire, lobs plasma mortar shells that leave the ground burning, charges with its lance arm and slams the ground hard enough to throw a car. When the frame is nearly destroyed the pilot overrides the safeties. Bring friends.\n\n" +
                    "HSC needs the frame's crown core, the black box that proves who sold it.";
                d.height = 3.4f; d.hunch = 3f;
                d.maxHealth = CombatCurve.BossHealth(d.recommendedLevel); d.walkSpeed = 1.4f; d.runSpeed = 4.8f;
                d.meleeDamage = CombatCurve.BossHit(d.recommendedLevel); d.meleeRange = 3.6f; d.attackInterval = 1.9f; d.aggroRange = 55f; d.leashRange = 130f;
                d.headshotMultiplier = 1.5f;
                d.proofName = "MORDRED Crown Core";
                d.abilities = new List<BountyAbility>
                {
                    Ability<EnrageAbility>("Mordred_DarkAscension", a =>
                    {
                        a.abilityName = "Dark Ascension";
                        a.description = "Safeties off: the frame moves faster and hits much harder until it's scrap.";
                        a.healthThreshold = 0.3f; a.speedMultiplier = 1.3f; a.damageMultiplier = 1.3f; a.roarTime = 1.4f;
                        a.color = new Color(1f, 0.1f, 0.18f);
                    }),
                    Ability<ArmorPlatingAbility>("Mordred_AegisField", a =>
                    {
                        a.abilityName = "Aegis Field";
                        a.description = "A shield projector wraps the frame and stops almost everything for a few seconds.";
                        a.damageTaken = 0.15f; a.duration = 6f; a.cooldown = 18f;
                        a.color = new Color(1f, 0.82f, 0.35f);
                    }),
                    Ability<GroundSlamAbility>("Mordred_Cataclysm", a =>
                    {
                        a.abilityName = "Cataclysm";
                        a.description = "Brings both fists down. The shockwave throws everything within eight metres.";
                        a.windUp = 1f; a.radius = 8.5f; a.damage = 34.5f; a.knockback = 16f; a.lift = 7f; a.maxRange = 7.5f; a.cooldown = 11f;
                        a.color = new Color(1f, 0.2f, 0.25f);
                    }),
                    Ability<ChargeAbility>("Mordred_LanceCharge", a =>
                    {
                        a.abilityName = "Lance Charge";
                        a.description = "Leans in and charges like a battering ram. It can't turn fast: sidestep.";
                        a.speed = 17f; a.damage = 38.5f; a.knockback = 18f; a.lift = 6f; a.roarTime = 0.9f; a.cooldown = 12f;
                        a.color = new Color(0.95f, 0.75f, 0.3f);
                    }),
                    Ability<AcidSpitAbility>("Mordred_PlasmaMortar", a =>
                    {
                        a.abilityName = "Plasma Mortar";
                        a.description = "Lobs plasma shells that burst into burning pools. Keep moving.";
                        a.shots = 3; a.interval = 0.35f; a.projectileSpeed = 20f; a.gravity = 9f; a.spread = 3.5f;
                        a.damage = 13.5f; a.puddleRadius = 2.2f; a.puddleDamagePerSecond = 10.5f; a.puddleDuration = 5f;
                        a.minRange = 8f; a.maxRange = 40f; a.cooldown = 9f;
                        a.color = new Color(1f, 0.15f, 0.25f);
                    }),
                };
            });
        }

        static T Ability<T>(string file, Action<T> setup) where T : BountyAbility
        {
            string path = $"{AbilitiesFolder}/{file}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var a = ScriptableObject.CreateInstance<T>();
            typeof(T).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(a, null);
            setup?.Invoke(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Bounty(string file, GameObject model, Action<BountyDefinition> setup)
        {
            string path = $"{DataFolder}/{file}.asset";
            var have = AssetDatabase.LoadAssetAtPath<BountyDefinition>(path);
            if (have != null)
            {
                if (have.model == null && model != null)
                {
                    have.model = model;
                    EditorUtility.SetDirty(have);
                }
                return;
            }
            var d = ScriptableObject.CreateInstance<BountyDefinition>();
            setup(d);
            d.model = model;
            if (model == null) Debug.LogWarning($"[Districts] {file}: character model not found - the bounty will use a placeholder body until you assign one.");
            AssetDatabase.CreateAsset(d, path);
            Debug.Log($"[Districts] created bounty {path} ({d.ZoneName}, ${d.reward:N0})");
        }

        /// <summary>Puts an existing bounty in a zone, once (assets saved before zones existed have no zone yet).</summary>
        static void MoveToZone(string file, ZoneId zone, int order, int recommended, string lastSeen)
        {
            string path = $"{DataFolder}/{file}.asset";
            var d = AssetDatabase.LoadAssetAtPath<BountyDefinition>(path);
            if (d == null) return;
            if (File.Exists(path) && File.ReadAllText(path).Contains("\n  zone:")) return;   // already placed (maybe by hand)
            d.zone = zone;
            d.boardOrder = order;
            if (d.recommendedLevel == 0) d.recommendedLevel = recommended;
            d.lastSeen = lastSeen;
            EditorUtility.SetDirty(d);
            Debug.Log($"[Districts] {file} now hunts the {zone}");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
