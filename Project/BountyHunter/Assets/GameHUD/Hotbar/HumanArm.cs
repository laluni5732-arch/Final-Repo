using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD
{
    /// <summary>
    /// One arm of a humanoid character (Mixamo or any Humanoid avatar) posed so its hand holds something: two-bone
    /// IK for the shoulder and elbow with a pole for where the elbow points, the hand turned to the grip, the forearm
    /// twisted part of the way (no candy-wrapper wrist) and the fingers / thumb curled round the handle.
    /// Calibrated from the model's T-pose, so it works for characters of any size and proportions.
    /// </summary>
    public sealed class HumanArm
    {
        public readonly bool Left;
        public readonly Transform Upper, Lower, Hand;
        readonly Transform _root;
        readonly Transform[][] _fingers = new Transform[5][];
        readonly Quaternion[][] _fingerRest = new Quaternion[5][];
        readonly Vector3[][] _fingerAxis = new Vector3[5][];
        Quaternion _upperFrame0, _upper0, _lowerLocal0, _handLocal0, _handToBone;
        Vector3 _gripLocal, _palmLocal;
        float _scale0 = 1f, _palm0 = 0.08f;

        static readonly float[] CurlMax = { 78f, 98f, 62f };
        static readonly float[] ThumbMax = { 42f, 30f, 48f };

        public bool HasFingers => _fingers[1] != null || _fingers[2] != null;
        /// <summary>Wrist → knuckles (world, right now).</summary>
        public float PalmLength => _palm0 * (_root != null ? _root.lossyScale.x / _scale0 : 1f);
        /// <summary>Shoulder → the point a closed fist holds a handle at.</summary>
        public float GripReach => Reach + PalmLength * 0.8f;
        /// <summary>How far the wrist ended up from where the last <see cref="Reach2"/> wanted it (metres; 0 = on target).</summary>
        public float LastError { get; private set; }
        /// <summary>The hand's frame right now (world): Z wrist → knuckles, Y the back of the hand.</summary>
        public Quaternion HandFrame => Hand != null ? Hand.rotation * Quaternion.Inverse(_handToBone) : Quaternion.identity;
        /// <summary>Shoulder → wrist length right now (world).</summary>
        public float Reach => Upper != null && Lower != null && Hand != null
            ? Vector3.Distance(Upper.position, Lower.position) + Vector3.Distance(Lower.position, Hand.position) : 0f;

        // ================================================================== creation

        /// <summary>Finds the arm's bones on a humanoid model (in its bind / T-pose) and calibrates. Null if it has no arm.</summary>
        public static HumanArm Create(Transform modelRoot, bool left)
        {
            var anim = modelRoot.GetComponentInChildren<Animator>();
            string side = left ? "Left" : "Right";
            var upper = Bone(anim, modelRoot, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, side + "Arm", side + "UpperArm", left ? "upperarm_l" : "upperarm_r");
            var lower = Bone(anim, modelRoot, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, side + "ForeArm", side + "LowerArm", left ? "lowerarm_l" : "lowerarm_r");
            var hand = Bone(anim, modelRoot, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, side + "Hand", left ? "hand_l" : "hand_r");
            if (upper == null || lower == null || hand == null) return null;
            var fingers = new Transform[5][];
            string[] names = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            int[] baseBone = left
                ? new[] { (int)HumanBodyBones.LeftThumbProximal, (int)HumanBodyBones.LeftIndexProximal, (int)HumanBodyBones.LeftMiddleProximal, (int)HumanBodyBones.LeftRingProximal, (int)HumanBodyBones.LeftLittleProximal }
                : new[] { (int)HumanBodyBones.RightThumbProximal, (int)HumanBodyBones.RightIndexProximal, (int)HumanBodyBones.RightMiddleProximal, (int)HumanBodyBones.RightRingProximal, (int)HumanBodyBones.RightLittleProximal };
            for (int f = 0; f < 5; f++)
            {
                var j = new Transform[3];
                for (int k = 0; k < 3; k++)
                    j[k] = Bone(anim, hand, (HumanBodyBones)(baseBone[f] + k), side + "Hand" + names[f] + (k + 1), (f == 4 ? side + "HandLittle" : side + names[f]) + (k + 1));
                fingers[f] = j[0] != null ? j : null;
            }
            return new HumanArm(modelRoot, left, upper, lower, hand, fingers);
        }

        /// <summary>From explicit bones (e.g. procedural arms). The arm must be in a T-pose, palm down.</summary>
        public HumanArm(Transform root, bool left, Transform upper, Transform lower, Transform hand, Transform[][] fingers)
        {
            _root = root;
            Left = left;
            Upper = upper; Lower = lower; Hand = hand;
            for (int f = 0; f < 5; f++) _fingers[f] = fingers != null && f < fingers.Length ? fingers[f] : null;
            Calibrate();
        }

        static Transform Bone(Animator anim, Transform root, HumanBodyBones hb, params string[] names)
        {
            var t = FindByName(root, names);
            if (t != null) return t;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                try { t = anim.GetBoneTransform(hb); } catch { t = null; }
            }
            return t;
        }

        static Transform FindByName(Transform root, string[] names)
        {
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                string n = t.name;
                int colon = n.LastIndexOf(':');
                if (colon >= 0) n = n.Substring(colon + 1);
                foreach (var c in names)
                    if (string.Equals(n, c, System.StringComparison.OrdinalIgnoreCase)) return t;
                for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
            }
            return null;
        }

        void Calibrate()
        {
            var rr = _root.rotation;
            var inv = Quaternion.Inverse(rr);
            _scale0 = Mathf.Max(1e-5f, _root.lossyScale.x);
            _upper0 = inv * Upper.rotation;
            _lowerLocal0 = Lower.localRotation;
            _handLocal0 = Hand.localRotation;

            var armDir = inv * (Lower.position - Upper.position).normalized;
            var bend = Vector3.ProjectOnPlane(Vector3.back, armDir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, armDir);
            _upperFrame0 = Quaternion.LookRotation(armDir, bend.normalized);

            // Hand frame: Z wrist → knuckles, Y back of the hand (up in a palms-down T-pose), X = Y × Z.
            var hp = Hand.position;
            Vector3 knuckles = Vector3.zero;
            int nk = 0;
            for (int f = 1; f < 5; f++) if (_fingers[f] != null) { knuckles += _fingers[f][0].position; nk++; }
            float foreLen = Vector3.Distance(Lower.position, hp);
            if (nk == 0) knuckles = hp + (hp - Lower.position).normalized * foreLen * 0.33f;
            else knuckles /= nk;
            var Zw = (knuckles - hp).normalized;
            var outer = _fingers[4] != null ? _fingers[4][0] : _fingers[3] != null ? _fingers[3][0] : null;
            Vector3 across = _fingers[1] != null && outer != null ? (_fingers[1][0].position - outer.position) : rr * Vector3.forward;
            var Yw = Vector3.Cross(Zw, across).normalized;
            if (Yw.sqrMagnitude < 1e-6f) Yw = rr * Vector3.up;
            if (Vector3.Dot(Yw, rr * Vector3.up) < 0f) Yw = -Yw;
            Yw = Vector3.ProjectOnPlane(Yw, Zw).normalized;
            var frameW = Quaternion.LookRotation(Zw, Yw);
            _handToBone = Quaternion.Inverse(frameW) * Hand.rotation;

            float palm = Mathf.Max(0.01f, Vector3.Distance(hp, knuckles));
            _palm0 = palm;
            var kLocal = Quaternion.Inverse(frameW) * (knuckles - hp);
            _gripLocal = new Vector3(kLocal.x, -0.36f * palm, 0.82f * palm);
            _palmLocal = new Vector3(kLocal.x, -0.2f * palm, 0.5f * palm);

            // Fingers curl about the hand's X axis (into the palm).
            var curlW = frameW * Vector3.right;
            for (int f = 1; f < 5; f++)
            {
                var j = _fingers[f];
                if (j == null) continue;
                _fingerRest[f] = new Quaternion[3];
                _fingerAxis[f] = new Vector3[3];
                for (int k = 0; k < 3; k++)
                {
                    if (j[k] == null) continue;
                    _fingerRest[f][k] = j[k].localRotation;
                    _fingerAxis[f][k] = Quaternion.Inverse(j[k].rotation) * curlW;
                }
            }
            // Thumb: swings under the palm (about the finger direction), then curls in.
            var t = _fingers[0];
            if (t != null)
            {
                _fingerRest[0] = new Quaternion[3];
                _fingerAxis[0] = new Vector3[3];
                var oppose = frameW * (Left ? Vector3.back : Vector3.forward);
                var tDir = t[1] != null ? (t[1].position - t[0].position).normalized : Zw;
                var tCurl = Vector3.Cross(tDir, -Yw);
                if (tCurl.sqrMagnitude < 1e-6f) tCurl = curlW;
                tCurl.Normalize();
                for (int k = 0; k < 3; k++)
                {
                    if (t[k] == null) continue;
                    _fingerRest[0][k] = t[k].localRotation;
                    _fingerAxis[0][k] = Quaternion.Inverse(t[k].rotation) * (k == 0 ? oppose : tCurl);
                }
            }
        }

        // ================================================================== posing

        /// <summary>Puts the hand on <paramref name="g"/> (world space). <paramref name="pole"/>: where the elbow should point.</summary>
        public void Hold(in HandGrip g, Vector3 pole, float weight = 1f)
        {
            if (!g.valid || weight <= 0.001f) return;
            float k = _root.lossyScale.x / _scale0;
            Quaternion frame;
            Vector3 wrist;
            if (g.kind == GripKind.Rod)
            {
                var X = Left ? g.axis : -g.axis;
                var Y = Vector3.ProjectOnPlane(g.back, X);
                if (Y.sqrMagnitude < 1e-6f) Y = Vector3.ProjectOnPlane(Vector3.up, X);
                Y.Normalize();
                var Z = Vector3.Cross(X, Y);
                frame = Quaternion.LookRotation(Z, Y);
                wrist = g.point - frame * (_gripLocal * k);
            }
            else
            {
                var Z = g.axis;
                var Y = Vector3.ProjectOnPlane(g.back, Z);
                if (Y.sqrMagnitude < 1e-6f) Y = Vector3.ProjectOnPlane(Vector3.up, Z);
                frame = Quaternion.LookRotation(Z, Y.normalized);
                wrist = g.point - frame * (_palmLocal * k);
            }
            Reach2(wrist, frame, pole, weight);
            Curl(g.fingers, g.index, g.thumb, weight);
        }

        /// <summary>Two-bone IK: wrist to <paramref name="wrist"/>, hand turned to <paramref name="handFrame"/> (Z fingers, Y back of hand).</summary>
        public void Reach2(Vector3 wrist, Quaternion handFrame, Vector3 pole, float weight = 1f)
        {
            Quaternion u0 = Upper.rotation, l0 = Lower.rotation, h0 = Hand.rotation;
            var rr = _root.rotation;
            var S = Upper.position;
            float L1 = Vector3.Distance(S, Lower.position), L2 = Vector3.Distance(Lower.position, Hand.position);
            var to = wrist - S;
            float dist = to.magnitude;
            var dir = dist > 1e-5f ? to / dist : rr * Vector3.forward;
            float d = Mathf.Clamp(dist, Mathf.Abs(L1 - L2) + 1e-4f, (L1 + L2) * 0.9995f);
            var bendDir = Vector3.ProjectOnPlane(pole, dir);
            if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.ProjectOnPlane(Vector3.down, dir);
            bendDir.Normalize();
            float cosA = Mathf.Clamp((L1 * L1 + d * d - L2 * L2) / (2f * L1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            var elbow = S + dir * (cosA * L1) + bendDir * (sinA * L1);
            var armDir = (elbow - S).normalized;
            var elbowOut = Vector3.ProjectOnPlane(bendDir, armDir);
            if (elbowOut.sqrMagnitude < 1e-6f) elbowOut = Vector3.ProjectOnPlane(Vector3.down, armDir);
            Upper.rotation = Quaternion.LookRotation(armDir, elbowOut.normalized) * Quaternion.Inverse(rr * _upperFrame0) * (rr * _upper0);

            // Forearm: straight from the bind pose, then hinged at the elbow.
            Lower.localRotation = _lowerLocal0;
            Hand.localRotation = _handLocal0;
            var target = S + dir * d;
            var cur = Hand.position - Lower.position;
            var want = target - Lower.position;
            if (cur.sqrMagnitude > 1e-10f && want.sqrMagnitude > 1e-10f)
                Lower.rotation = Quaternion.FromToRotation(cur, want) * Lower.rotation;

            // Twist the forearm half way towards the hand's roll.
            var wantHand = handFrame * _handToBone;
            var fore = want.normalized;
            var carried = (Hand.rotation * Quaternion.Inverse(_handToBone)) * Vector3.up;
            var desired = handFrame * Vector3.up;
            var a = Vector3.ProjectOnPlane(carried, fore);
            var b = Vector3.ProjectOnPlane(desired, fore);
            if (a.sqrMagnitude > 1e-6f && b.sqrMagnitude > 1e-6f)
                Lower.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(a, b, fore) * 0.5f, fore) * Lower.rotation;
            Hand.rotation = wantHand;
            LastError = Vector3.Distance(Hand.position, wrist);

            if (weight < 0.999f)
            {
                Upper.rotation = Quaternion.Slerp(u0, Upper.rotation, weight);
                Lower.rotation = Quaternion.Slerp(l0, Lower.rotation, weight);
                Hand.rotation = Quaternion.Slerp(h0, Hand.rotation, weight);
            }
        }

        /// <summary>Finger curl (0 open, 1 fist), index finger and thumb.</summary>
        public void Curl(float fingers, float index, float thumb, float weight = 1f)
        {
            for (int f = 0; f < 5; f++)
            {
                var j = _fingers[f];
                if (j == null || _fingerRest[f] == null) continue;
                float c = f == 0 ? thumb : f == 1 ? index : fingers;
                for (int k = 0; k < 3; k++)
                {
                    if (j[k] == null) continue;
                    float ang = c * (f == 0 ? ThumbMax[k] : CurlMax[k]) * weight;
                    j[k].localRotation = _fingerRest[f][k] * Quaternion.AngleAxis(ang, _fingerAxis[f][k]);
                }
            }
        }

        /// <summary>Back to the bind pose (fingers too).</summary>
        public void ResetFingers() => Curl(0f, 0f, 0f, 0f);

        // ================================================================== first-person arms

        /// <summary>
        /// A copy of <paramref name="smr"/>'s mesh with only the triangles skinned (mostly) to the arm bones in
        /// <paramref name="armBones"/>: the arms without the rest of the body. Null if the mesh can't be read.
        /// </summary>
        public static Mesh ArmsOnly(SkinnedMeshRenderer smr, HashSet<Transform> armBones, System.Func<int, bool> dropVertex = null)
        {
            var mesh = smr.sharedMesh;
            if (mesh == null || !mesh.isReadable) return null;
            var bones = smr.bones;
            var isArm = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) isArm[i] = bones[i] != null && armBones.Contains(bones[i]);
            int n = mesh.vertexCount;
            var armW = new float[n];
            var counts = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            if (counts.Length != n) return null;
            int w = 0;
            for (int v = 0; v < n; v++)
            {
                int c = counts[v];
                float sum = 0f;
                for (int k = 0; k < c; k++, w++)
                {
                    var bw = weights[w];
                    if (bw.boneIndex >= 0 && bw.boneIndex < isArm.Length && isArm[bw.boneIndex]) sum += bw.weight;
                }
                armW[v] = sum;
            }
            var copy = Object.Instantiate(mesh);
            copy.name = mesh.name + " (arms)";
            copy.hideFlags = HideFlags.DontSave;
            int kept = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var keep = new List<int>(tris.Length / 4);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    if (armW[tris[t]] < 0.5f || armW[tris[t + 1]] < 0.5f || armW[tris[t + 2]] < 0.5f) continue;
                    if (dropVertex != null && (dropVertex(tris[t]) || dropVertex(tris[t + 1]) || dropVertex(tris[t + 2]))) continue;
                    keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]);
                }
                kept += keep.Count;
                copy.SetTriangles(keep, s, false);
            }
            if (kept == 0) { Object.Destroy(copy); return null; }
            return copy;
        }

        /// <summary>Every transform at or below <paramref name="t"/>.</summary>
        public static void Collect(Transform t, HashSet<Transform> into)
        {
            if (t == null) return;
            into.Add(t);
            for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), into);
        }

        // ================================================================== jointed hands for solid-handed models

        /// <summary>
        /// Builds a hand on this arm's own hand and finger bones (call in the bind / T-pose): a palm, a wrist, three
        /// segments per finger and the thumb, each parented to its bone so <see cref="Curl"/> closes them. A missing
        /// ring finger is added between the middle and little fingers (bending with the middle one). For models whose
        /// skinned hands can't bend; their hand triangles should be dropped (see <see cref="ArmsOnly"/>).
        /// </summary>
        public void AddJointedHand(Material skin, int layer, float thickness, List<Renderer> into, float bareForearm = 0f)
        {
            if (Hand == null) return;
            var capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var frame = HandFrame;
            var X = frame * Vector3.right;
            var Y = frame * Vector3.up;
            var Z = frame * Vector3.forward;
            float P = PalmLength;
            var hp = Hand.position;

            Renderer Shape(Transform parent, Mesh mesh, Vector3 centre, Quaternion rot, Vector3 size)
            {
                var go = new GameObject("Hand Shape") { layer = layer };
                go.transform.SetParent(parent, true);
                go.transform.SetPositionAndRotation(centre, rot);
                var ls = parent.lossyScale;
                go.transform.localScale = new Vector3(size.x / Mathf.Max(1e-5f, ls.x), size.y / Mathf.Max(1e-5f, ls.y), size.z / Mathf.Max(1e-5f, ls.z));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = skin;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                into?.Add(mr);
                return mr;
            }
            void Segment(Transform parent, Vector3 a, Vector3 b, float r)
            {
                var d = b - a;
                float len = d.magnitude;
                if (len < 1e-5f) return;
                float h = len + 2f * r * 0.8f;
                Shape(parent, capsule, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len), new Vector3(2f * r, h * 0.5f, 2f * r));
            }
            Vector3 Tip(Transform[] j)
            {
                var last = j[2] != null ? j[2] : j[1] != null ? j[1] : j[0];
                if (last.childCount > 0) return last.GetChild(0).position;
                var prev = last == j[0] ? Hand : (last == j[1] ? j[0] : j[1]);
                return last.position + (last.position - prev.position) * 0.85f;
            }
            void Chain(Transform[] j, float r, Vector3 offset)
            {
                var tip = Tip(j);
                for (int k = 0; k < 3; k++)
                {
                    if (j[k] == null) continue;
                    var a = j[k].position + offset;
                    var b = (k < 2 && j[k + 1] != null ? j[k + 1].position : tip) + offset;
                    Segment(j[k], a, b, r * (1f - 0.08f * k));
                }
            }

            // Knuckle line and hand width from the finger bases.
            Vector3 kn = Vector3.zero;
            int nk = 0;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int f = 1; f < 5; f++)
            {
                if (_fingers[f] == null || _fingers[f][0] == null) continue;
                var p = _fingers[f][0].position;
                kn += p; nk++;
                float x = Vector3.Dot(p - hp, X);
                lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
            }
            if (nk == 0) return;
            kn /= nk;
            // A scanned rig can put the hand bone well up the forearm, so the bone-to-knuckle length overstates
            // the palm: size the hand from the knuckle spread instead and put the wrist where it really is.
            var Zk = (kn - hp).normalized;
            float Pe = nk >= 2 ? Mathf.Clamp((hi - lo) / 0.6f, P * 0.55f, P) : P;
            var wp = kn - Zk * Pe;                                    // the real wrist
            float fr = Pe * 0.1f * thickness;                         // finger radius
            float width = Mathf.Max(Pe * 0.8f, hi - lo + 2.2f * fr);
            var lat = X * ((lo + hi) * 0.5f - Vector3.Dot(kn - hp, X)); // knuckle line → hand centre line

            // Palm (a flat, bevelled block), knuckle ridge, wrist.
            var palmC = (wp + kn) * 0.5f + lat - Y * Pe * 0.04f;
            Shape(Hand, PalmMesh, palmC, frame, new Vector3(width, Pe * 0.32f * thickness, Pe * 1.02f));
            Shape(Hand, capsule, kn + lat - Zk * Pe * 0.06f - Y * Pe * 0.04f, frame * Quaternion.Euler(0f, 0f, 90f), new Vector3(Pe * 0.25f * thickness, width * 0.5f, Pe * 0.25f * thickness));
            float wr = Pe * 0.25f * thickness;
            // Starts at the joint: a bent wrist would push anything behind it out through the forearm.
            Segment(Hand, (P - Pe > Pe * 0.4f ? hp : wp - Zk * Pe * 0.06f), wp + Zk * Pe * 0.3f, wr);
            if (bareForearm > 0.4f && Lower != null)
            {
                // The model's arm is cut further up (big cuffs): bare forearm from inside the sleeve to the hand bone.
                var d = (hp - Lower.position).normalized;
                Segment(Lower, hp - d * P * (bareForearm + 1.6f), hp - d * wr * 0.5f, wr * 1.06f);
            }

            // Fingers (a missing ring finger goes between the middle and little ones and bends with the middle).
            if (_fingers[1] != null) Chain(_fingers[1], fr, Vector3.zero);
            if (_fingers[2] != null) Chain(_fingers[2], fr * 1.04f, Vector3.zero);
            if (_fingers[3] != null) Chain(_fingers[3], fr * 0.97f, Vector3.zero);
            else if (_fingers[2] != null && _fingers[4] != null)
                Chain(_fingers[2], fr * 0.96f, (_fingers[4][0].position - _fingers[2][0].position) * 0.5f - Z * Pe * 0.03f);
            if (_fingers[4] != null) Chain(_fingers[4], fr * 0.85f, Vector3.zero);

            // Thumb, with the muscle at its base.
            var t = _fingers[0];
            if (t != null && t[0] != null)
            {
                Chain(t, fr * 1.12f, Vector3.zero);
                var b0 = t[0].position;
                Shape(Hand, sphere, Vector3.Lerp(wp, b0, 0.6f) - Y * Pe * 0.08f, frame, new Vector3(Pe * 0.28f * thickness, Pe * 0.22f * thickness, Pe * 0.46f));
            }
        }

        static Mesh _palmMesh;
        /// <summary>A unit block with bevelled edges (the palm).</summary>
        static Mesh PalmMesh
        {
            get
            {
                if (_palmMesh != null) return _palmMesh;
                var b = new ItemMeshBuilder();
                b.Box(0, Vector3.zero, Vector3.one, 0.32f);
                _palmMesh = b.ToMesh("Palm", out _);
                return _palmMesh;
            }
        }

        // ================================================================== stand-in arms

        /// <summary>
        /// Simple sleeved arms with gloved, jointed hands (T-pose, palms down) for characters without a readable model.
        /// Returns the root; <paramref name="left"/> / <paramref name="right"/> are ready to pose.
        /// </summary>
        public static Transform BuildStandIn(Transform parent, int layer, Color sleeve, Color glove, out HumanArm left, out HumanArm right)
        {
            var root = new GameObject("Stand-in Arms") { layer = layer }.transform;
            root.SetParent(parent, false);
            var capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            var sleeveMat = ItemPickup.MakeMat(sleeve, Color.black, 0.35f, 0f);
            var gloveMat = ItemPickup.MakeMat(glove, Color.black, 0.3f, 0f);
            HumanArm Arm(bool isLeft)
            {
                float s = isLeft ? -1f : 1f;
                Transform Joint(Transform p, string n, Vector3 local)
                {
                    var t = new GameObject(n) { layer = layer }.transform;
                    t.SetParent(p, false);
                    t.localPosition = local;
                    return t;
                }
                void Shape(Transform p, Vector3 centre, Vector3 size, Material m, Quaternion rot)
                {
                    var go = new GameObject("Shape") { layer = layer };
                    go.transform.SetParent(p, false);
                    go.transform.localPosition = centre;
                    go.transform.localRotation = rot;
                    go.transform.localScale = size;
                    go.AddComponent<MeshFilter>().sharedMesh = capsule;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = m;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                var alongX = Quaternion.Euler(0f, 0f, 90f);
                var upper = Joint(root, isLeft ? "LeftArm" : "RightArm", new Vector3(s * 0.18f, 1.45f, 0f));
                Shape(upper, new Vector3(s * 0.15f, 0f, 0f), new Vector3(0.1f, 0.17f, 0.1f), sleeveMat, alongX);
                var lower = Joint(upper, isLeft ? "LeftForeArm" : "RightForeArm", new Vector3(s * 0.3f, 0f, 0f));
                Shape(lower, new Vector3(s * 0.13f, 0f, 0f), new Vector3(0.085f, 0.15f, 0.085f), sleeveMat, alongX);
                var hand = Joint(lower, isLeft ? "LeftHand" : "RightHand", new Vector3(s * 0.27f, 0f, 0f));
                Shape(hand, new Vector3(s * 0.045f, 0f, 0f), new Vector3(0.075f, 0.05f, 0.085f), gloveMat, alongX);
                var fingers = new Transform[5][];
                for (int f = 0; f < 5; f++)
                {
                    float z = f == 0 ? 0.035f : 0.03f - (f - 1) * 0.019f;
                    var start = f == 0 ? new Vector3(s * 0.025f, -0.01f, 0.04f) : new Vector3(s * 0.09f, 0f, z);
                    var j = new Transform[3];
                    var p = hand;
                    var pos = start;
                    for (int k = 0; k < 3; k++)
                    {
                        j[k] = Joint(p, "F" + f + k, pos);
                        float len = f == 0 ? 0.03f : 0.026f - k * 0.004f;
                        var dirLocal = f == 0 ? new Vector3(s * 0.7f, 0f, 0.7f).normalized : new Vector3(s, 0f, 0f);
                        Shape(j[k], dirLocal * len * 0.5f, new Vector3(0.019f, len * 0.5f, 0.019f), gloveMat, Quaternion.FromToRotation(Vector3.up, dirLocal));
                        p = j[k];
                        pos = dirLocal * len;
                    }
                    fingers[f] = j;
                }
                return new HumanArm(root, isLeft, upper, lower, hand, fingers);
            }
            left = Arm(true);
            right = Arm(false);
            return root;
        }
    }
}
