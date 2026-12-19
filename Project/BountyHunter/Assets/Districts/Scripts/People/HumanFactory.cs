using System.Collections.Generic;
using Bounties;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts
{
    public enum HumanBuild { Male, Female, Heavy }

    public enum Outfit { Casual, Jacket, Coat, Dress, Suit, Hoodie, Police, Emt, Doctor, Nurse, Croupier, Guard, Prisoner, Worker, Receptionist }

    /// <summary>What one person looks like.</summary>
    public sealed class HumanLook
    {
        public HumanBuild build = HumanBuild.Male;
        public Outfit outfit = Outfit.Casual;
        /// <summary>Overall scale on top of the build's height (0.94 .. 1.06).</summary>
        public float scale = 1f;
        public int hairStyle;          // 0 short, 1 long, 2 buzz, 3 bun
        public Color skin = new Color(0.8f, 0.6f, 0.47f);
        public Color hair = new Color(0.12f, 0.08f, 0.05f);
        public Color top = new Color(0.3f, 0.35f, 0.45f);
        public Color bottom = new Color(0.15f, 0.17f, 0.22f);
        public Color shoes = new Color(0.08f, 0.08f, 0.09f);
        public Color accent = new Color(0.9f, 0.75f, 0.2f);
        /// <summary>Neon trim on clothes (downtown style); black = none.</summary>
        public Color glow = Color.black;
    }

    /// <summary>
    /// Builds people in code: a skinned body (bones named like a Mixamo rig, so <see cref="BountyRig"/> animates it:
    /// walking, sitting, looking around, falling) dressed in an outfit. Used for pedestrians, drivers, police,
    /// EMTs, doctors, croupiers and other staff. Meshes are shared per body + outfit; colours are shared materials.
    /// </summary>
    public static class HumanFactory
    {
        // Submeshes
        const int SSkin = 0, STop = 1, SBottom = 2, SShoes = 3, SHair = 4, SAccent = 5, SEyes = 6, SubCount = 7;
        // Bones
        const int BHips = 0, BSpine = 1, BChest = 2, BNeck = 3, BHead = 4,
                  BLArm = 5, BLFore = 6, BLHand = 7, BRArm = 8, BRFore = 9, BRHand = 10,
                  BLThigh = 11, BLShin = 12, BLFoot = 13, BRThigh = 14, BRShin = 15, BRFoot = 16, BoneCount = 17;
        static readonly string[] BoneNames =
        {
            "Hips", "Spine", "Spine2", "Neck", "Head",
            "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot",
        };
        static readonly int[] Parent = { -1, BHips, BSpine, BChest, BNeck, BChest, BLArm, BLFore, BChest, BRArm, BRFore, BHips, BLThigh, BLShin, BHips, BRThigh, BRShin };

        static readonly Dictionary<long, (Mesh mesh, Vector3[] joints)> Meshes = new Dictionary<long, (Mesh, Vector3[])>();
        static readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();
        static Shader _lit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Meshes.Clear();
            Mats.Clear();
            _lit = null;
            _warmed = 0;
        }

        // ================================================================== public

        /// <summary>
        /// Creates a person under <paramref name="parent"/> (feet at its origin, facing its forward).
        /// The returned rig is initialised; set MoveSpeed / Sit / LookTarget on it.
        /// </summary>
        public static BountyRig Create(HumanLook look, Transform parent, string name = "Body")
        {
            var (mesh, joints) = GetMesh(look);
            var model = new GameObject(name);
            model.transform.SetParent(parent, false);
            model.transform.localScale = Vector3.one * look.scale;
            var bones = new Transform[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                var b = new GameObject(BoneNames[i]).transform;
                b.SetParent(Parent[i] < 0 ? model.transform : bones[Parent[i]], false);
                b.localPosition = joints[i] - (Parent[i] < 0 ? Vector3.zero : joints[Parent[i]]);
                bones[i] = b;
            }
            var smrGo = new GameObject("Mesh");
            smrGo.transform.SetParent(model.transform, false);
            var smr = smrGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[BHips];
            smr.localBounds = new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(1.6f, 2.2f, 1.6f));
            smr.shadowCastingMode = ShadowCastingMode.On;
            smr.sharedMaterials = new[]
            {
                Mat(look.skin, 0f, 0.38f), Mat(look.top, 0f, 0.22f), Mat(look.bottom, 0f, 0.18f), Mat(look.shoes, 0.1f, 0.5f),
                Mat(look.hair, 0f, 0.3f), look.glow.maxColorComponent > 0.01f ? Glow(look.glow) : Mat(look.accent, 0.6f, 0.6f), Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.85f),
            };
            var rig = model.AddComponent<BountyRig>();
            rig.Hunch = 2f;
            rig.Stride = 0.72f * look.scale;
            rig.Init(parent, null);
            return rig;
        }

        /// <summary>A random passer-by dressed for a zone.</summary>
        public static HumanLook RandomLook(System.Random rng, ZoneId zone)
        {
            float R() => (float)rng.NextDouble();
            var l = new HumanLook();
            float b = R();
            l.build = b < 0.47f ? HumanBuild.Male : b < 0.9f ? HumanBuild.Female : HumanBuild.Heavy;
            l.scale = 0.94f + R() * 0.12f;
            l.skin = Skins[rng.Next(Skins.Length)];
            l.hair = Hairs[rng.Next(Hairs.Length)];
            l.hairStyle = l.build == HumanBuild.Female ? (R() < 0.55f ? 1 : R() < 0.5f ? 3 : 0) : (R() < 0.3f ? 2 : 0);
            l.shoes = Pick(rng, new[] { new Color(0.06f, 0.06f, 0.07f), new Color(0.3f, 0.2f, 0.12f), new Color(0.85f, 0.85f, 0.86f), new Color(0.15f, 0.15f, 0.2f) });
            switch (zone)
            {
                case ZoneId.Subs:
                    l.outfit = Pick(rng, l.build == HumanBuild.Female ? new[] { Outfit.Casual, Outfit.Dress, Outfit.Casual, Outfit.Jacket } : new[] { Outfit.Casual, Outfit.Casual, Outfit.Jacket, Outfit.Hoodie });
                    l.top = Pick(rng, BrightTops);
                    l.bottom = Pick(rng, new[] { new Color(0.22f, 0.3f, 0.48f), new Color(0.6f, 0.55f, 0.45f), new Color(0.2f, 0.22f, 0.26f), new Color(0.35f, 0.4f, 0.3f) });
                    break;
                case ZoneId.Slums:
                    l.outfit = Pick(rng, new[] { Outfit.Hoodie, Outfit.Jacket, Outfit.Coat, Outfit.Worker, Outfit.Casual });
                    l.top = Pick(rng, DrabTops);
                    l.bottom = Pick(rng, new[] { new Color(0.16f, 0.15f, 0.13f), new Color(0.25f, 0.22f, 0.18f), new Color(0.12f, 0.14f, 0.18f) });
                    l.accent = new Color(0.9f, 0.55f, 0.1f);
                    break;
                case ZoneId.Rich:
                    l.outfit = Pick(rng, l.build == HumanBuild.Female ? new[] { Outfit.Dress, Outfit.Coat, Outfit.Suit } : new[] { Outfit.Suit, Outfit.Suit, Outfit.Coat });
                    l.top = Pick(rng, RichTops);
                    l.bottom = l.outfit == Outfit.Suit ? l.top * 0.9f : Pick(rng, new[] { new Color(0.08f, 0.08f, 0.1f), new Color(0.75f, 0.72f, 0.66f), new Color(0.12f, 0.1f, 0.1f) });
                    l.accent = Pick(rng, new[] { new Color(0.95f, 0.78f, 0.3f), new Color(0.55f, 0.08f, 0.12f), new Color(0.85f, 0.85f, 0.9f) });
                    l.shoes = new Color(0.04f, 0.035f, 0.035f);
                    break;
                default:
                    l.outfit = Pick(rng, new[] { Outfit.Jacket, Outfit.Hoodie, Outfit.Coat, Outfit.Casual, Outfit.Suit });
                    l.top = Pick(rng, CityTops);
                    l.bottom = Pick(rng, new[] { new Color(0.07f, 0.07f, 0.09f), new Color(0.14f, 0.16f, 0.22f), new Color(0.2f, 0.2f, 0.22f) });
                    if (R() < 0.4f) l.glow = Pick(rng, new[] { new Color(0f, 2.2f, 2.6f), new Color(2.6f, 0.3f, 1.8f), new Color(2.4f, 1.6f, 0.2f) });
                    break;
            }
            l.top.a = l.bottom.a = 1f;
            return l;
        }

        /// <summary>Uniforms for staff (police, EMTs, doctors...). <paramref name="seed"/> varies the person inside.</summary>
        public static HumanLook Staff(Outfit outfit, int seed)
        {
            var rng = new System.Random(seed * 7919 + (int)outfit * 31);
            var l = RandomLook(rng, ZoneId.Subs);
            l.outfit = outfit;
            l.glow = Color.black;
            if (l.build == HumanBuild.Female && outfit != Outfit.Receptionist && outfit != Outfit.Nurse && l.hairStyle == 1) l.hairStyle = 3;
            switch (outfit)
            {
                case Outfit.Police:
                    l.top = new Color(0.08f, 0.12f, 0.24f); l.bottom = new Color(0.05f, 0.07f, 0.14f);
                    l.accent = new Color(0.95f, 0.8f, 0.3f); l.shoes = new Color(0.03f, 0.03f, 0.03f);
                    break;
                case Outfit.Emt:
                    l.top = new Color(0.82f, 0.84f, 0.86f); l.bottom = new Color(0.08f, 0.12f, 0.22f);
                    l.accent = new Color(0.85f, 0.08f, 0.1f); l.shoes = new Color(0.03f, 0.03f, 0.03f);
                    break;
                case Outfit.Doctor:
                    l.top = new Color(0.92f, 0.93f, 0.95f); l.bottom = new Color(0.45f, 0.62f, 0.72f);
                    l.accent = new Color(0.2f, 0.6f, 0.85f);
                    break;
                case Outfit.Nurse:
                    l.top = new Color(0.35f, 0.68f, 0.7f); l.bottom = l.top; l.accent = Color.white;
                    break;
                case Outfit.Croupier:
                    l.top = new Color(0.94f, 0.94f, 0.92f); l.bottom = new Color(0.04f, 0.04f, 0.05f);
                    l.accent = new Color(0.08f, 0.06f, 0.07f); l.shoes = new Color(0.02f, 0.02f, 0.02f);
                    break;
                case Outfit.Guard:
                    l.top = new Color(0.3f, 0.32f, 0.34f); l.bottom = new Color(0.08f, 0.08f, 0.09f);
                    l.accent = new Color(0.85f, 0.85f, 0.88f);
                    break;
                case Outfit.Prisoner:
                    l.top = l.bottom = new Color(0.95f, 0.42f, 0.08f); l.accent = l.top;
                    break;
                case Outfit.Receptionist:
                    l.top = new Color(0.1f, 0.1f, 0.13f); l.bottom = l.top; l.accent = new Color(0.92f, 0.78f, 0.35f);
                    break;
                case Outfit.Worker:
                    l.accent = new Color(0.85f, 1f, 0.1f);
                    break;
            }
            return l;
        }

        static T Pick<T>(System.Random rng, T[] a) => a[rng.Next(a.Length)];

        static readonly Color[] Skins =
        {
            new Color(0.96f, 0.8f, 0.69f), new Color(0.89f, 0.69f, 0.55f), new Color(0.78f, 0.57f, 0.42f), new Color(0.63f, 0.43f, 0.3f),
            new Color(0.47f, 0.31f, 0.2f), new Color(0.33f, 0.21f, 0.14f), new Color(0.92f, 0.75f, 0.6f),
        };
        static readonly Color[] Hairs =
        {
            new Color(0.06f, 0.05f, 0.04f), new Color(0.18f, 0.11f, 0.06f), new Color(0.35f, 0.22f, 0.12f), new Color(0.62f, 0.48f, 0.28f),
            new Color(0.5f, 0.2f, 0.08f), new Color(0.7f, 0.7f, 0.72f), new Color(0.75f, 0.2f, 0.6f), new Color(0.2f, 0.55f, 0.8f),
        };
        static readonly Color[] BrightTops =
        {
            new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.5f, 0.85f), new Color(0.95f, 0.8f, 0.3f), new Color(0.3f, 0.7f, 0.4f),
            new Color(0.95f, 0.95f, 0.95f), new Color(0.6f, 0.35f, 0.75f), new Color(0.95f, 0.55f, 0.6f), new Color(0.4f, 0.75f, 0.8f),
        };
        static readonly Color[] DrabTops =
        {
            new Color(0.25f, 0.24f, 0.2f), new Color(0.32f, 0.27f, 0.2f), new Color(0.2f, 0.24f, 0.22f), new Color(0.38f, 0.18f, 0.12f),
            new Color(0.18f, 0.18f, 0.2f), new Color(0.42f, 0.36f, 0.26f),
        };
        static readonly Color[] RichTops =
        {
            new Color(0.06f, 0.06f, 0.08f), new Color(0.12f, 0.14f, 0.22f), new Color(0.75f, 0.72f, 0.66f), new Color(0.35f, 0.08f, 0.12f),
            new Color(0.92f, 0.9f, 0.86f), new Color(0.2f, 0.2f, 0.22f),
        };
        static readonly Color[] CityTops =
        {
            new Color(0.08f, 0.08f, 0.1f), new Color(0.14f, 0.12f, 0.2f), new Color(0.35f, 0.1f, 0.3f), new Color(0.1f, 0.25f, 0.3f),
            new Color(0.55f, 0.55f, 0.58f), new Color(0.6f, 0.15f, 0.15f), new Color(0.2f, 0.2f, 0.22f),
        };

        // ================================================================== materials

        static Material Mat(Color c, float metallic, float smooth)
        {
            int key = Quant(c) * 37 + Mathf.RoundToInt(metallic * 10f) * 7 + Mathf.RoundToInt(smooth * 10f);
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            _lit ??= Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(_lit) { name = "Human " + ColorUtility.ToHtmlStringRGB(c), hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            Mats[key] = m;
            return m;
        }

        static Material Glow(Color hdr)
        {
            int key = -1 - Quant(hdr / Mathf.Max(1f, hdr.maxColorComponent));
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            m = Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.6f);
            m = new Material(m) { name = "Human Glow", hideFlags = HideFlags.DontSave };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", hdr);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Mats[key] = m;
            return m;
        }

        static int Quant(Color c) =>
            (Mathf.RoundToInt(Mathf.Clamp01(c.r) * 31f) << 10) | (Mathf.RoundToInt(Mathf.Clamp01(c.g) * 31f) << 5) | Mathf.RoundToInt(Mathf.Clamp01(c.b) * 31f);

        // ================================================================== meshes

        static long MeshKey(HumanBuild build, Outfit outfit, int hairStyle) => ((long)build * 64 + (long)outfit) * 8 + hairStyle;

        static readonly Outfit[] StreetOutfits = { Outfit.Casual, Outfit.Jacket, Outfit.Coat, Outfit.Dress, Outfit.Suit, Outfit.Hoodie, Outfit.Worker };
        static int _warmed;

        /// <summary>
        /// Builds one street-clothes body (a build / outfit / hair combination <see cref="RandomLook"/> can give) that
        /// isn't cached yet; false once all are. Run a step a frame from the menus: otherwise the first passer-by or
        /// driver in clothes not seen yet builds its mesh on the spot, a hitch mid-drive (~10 ms each).
        /// </summary>
        public static bool WarmStep()
        {
            int perBuild = StreetOutfits.Length * 4;
            while (_warmed < 3 * perBuild)
            {
                int i = _warmed++;
                var build = (HumanBuild)(i / perBuild);
                var outfit = StreetOutfits[i / 4 % StreetOutfits.Length];
                int hair = i % 4;
                // RandomLook: women get short / long / bun hair, men a short or buzz cut; only women wear dresses.
                if (build == HumanBuild.Female ? hair == 2 : hair == 1 || hair == 3 || outfit == Outfit.Dress) continue;
                if (Meshes.TryGetValue(MeshKey(build, outfit, hair), out var m) && m.mesh != null) continue;
                GetMesh(new HumanLook { build = build, outfit = outfit, hairStyle = hair });
                return true;
            }
            return false;
        }

        static (Mesh, Vector3[]) GetMesh(HumanLook look)
        {
            bool hat = look.outfit == Outfit.Police || look.outfit == Outfit.Guard || look.outfit == Outfit.Emt;
            long key = MeshKey(look.build, look.outfit, look.hairStyle);
            if (Meshes.TryGetValue(key, out var m) && m.mesh != null) return m;
            var built = Build(look.build, look.outfit, hat ? 2 : look.hairStyle, hat);
            Meshes[key] = built;
            return built;
        }

        sealed class Kit
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<BoneWeight> w = new List<BoneWeight>();
            public readonly List<int>[] sub = new List<int>[SubCount];
            public Kit() { for (int i = 0; i < SubCount; i++) sub[i] = new List<int>(); }

            public int Add(Vector3 p, BoneWeight bw) { v.Add(p); w.Add(bw); return v.Count - 1; }
            public void Tri(int s, int a, int b, int c) { sub[s].Add(a); sub[s].Add(b); sub[s].Add(c); }
            public void Quad(int s, int a, int b, int c, int d) { Tri(s, a, b, c); Tri(s, a, c, d); }
        }

        static BoneWeight W(int a) => new BoneWeight { boneIndex0 = a, weight0 = 1f };
        static BoneWeight W(int a, int b, float wb)
        {
            if (wb <= 0.001f) return W(a);
            if (wb >= 0.999f) return W(b);
            return new BoneWeight { boneIndex0 = a, weight0 = 1f - wb, boneIndex1 = b, weight1 = wb };
        }

        /// <summary>A loft of horizontal elliptical rings (bottom → top), each with its own weights and submesh (for the band above it).</summary>
        static void Loft(Kit k, List<(float y, float rx, float rz, float zOff, BoneWeight bw, int sub)> rings, int n, float x0, bool capBottom, bool capTop)
        {
            int[] prev = null;
            for (int r = 0; r < rings.Count; r++)
            {
                var R = rings[r];
                var cur = new int[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    cur[i] = k.Add(new Vector3(x0 + Mathf.Cos(a) * R.rx, R.y, R.zOff + Mathf.Sin(a) * R.rz), R.bw);
                }
                if (prev != null)
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        k.Quad(rings[r - 1].sub, prev[i], cur[i], cur[j], prev[j]);
                    }
                if (r == 0 && capBottom)
                {
                    int c = k.Add(new Vector3(x0, R.y - 0.02f, R.zOff), R.bw);
                    for (int i = 0; i < n; i++) k.Tri(R.sub, c, cur[i], cur[(i + 1) % n]);
                }
                if (r == rings.Count - 1 && capTop)
                {
                    int c = k.Add(new Vector3(x0, R.y + 0.01f, R.zOff), R.bw);
                    for (int i = 0; i < n; i++) k.Tri(rings[Mathf.Max(0, r - 1)].sub, c, cur[(i + 1) % n], cur[i]);
                }
                prev = cur;
            }
        }

        /// <summary>A tapered tube from a to b. Weights blend from (parent→bone) at a to (bone→child) at b.</summary>
        static void Tube(Kit k, Vector3 a, Vector3 b, float ra, float rb, int bone, int parentBone, int childBone, int s, int sEnd = -1,
                         int n = 8, int segs = 4, float blendIn = 0.35f, float blendOut = 0.25f)
        {
            var axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
            var fwd = Vector3.Cross(side, axis).normalized;
            int[] prev = null;
            for (int r = 0; r <= segs; r++)
            {
                float t = r / (float)segs;
                var c = Vector3.Lerp(a, b, t);
                float rad = Mathf.Lerp(ra, rb, t);
                BoneWeight bw;
                if (t <= 0.001f && parentBone >= 0) bw = W(bone, parentBone, blendIn);
                else if (t >= 0.999f && childBone >= 0) bw = W(bone, childBone, blendOut);
                else bw = W(bone);
                var cur = new int[n];
                for (int i = 0; i < n; i++)
                {
                    float ang = i * Mathf.PI * 2f / n;
                    cur[i] = k.Add(c + (side * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)) * rad, bw);
                }
                if (prev != null)
                {
                    int sub = sEnd >= 0 && t > 0.5f ? sEnd : s;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        k.Quad(sub, prev[i], cur[i], cur[j], prev[j]);
                    }
                }
                prev = cur;
            }
            // End caps (flat, slightly inside).
            int ca = k.Add(a, W(bone)), cb = k.Add(b, childBone >= 0 ? W(bone, childBone, blendOut) : W(bone));
            int first = k.v.Count - 2 - (segs + 1) * n;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                k.Tri(s, ca, first + i, first + j);
                int last = first + segs * n;
                k.Tri(sEnd >= 0 ? sEnd : s, cb, last + j, last + i);
            }
        }

        static void Ellipsoid(Kit k, Vector3 c, Vector3 r, BoneWeight bw, int s, int lat = 9, int lon = 14, System.Func<Vector3, bool> keep = null)
        {
            var idx = new int[lat + 1, lon];
            for (int i = 0; i <= lat; i++)
            {
                float th = Mathf.PI * i / lat;   // 0 = top
                for (int j = 0; j < lon; j++)
                {
                    float ph = Mathf.PI * 2f * j / lon;
                    var p = c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r.x, Mathf.Cos(th) * r.y, Mathf.Sin(th) * Mathf.Sin(ph) * r.z);
                    idx[i, j] = k.Add(p, bw);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int j2 = (j + 1) % lon;
                    int a = idx[i, j], b = idx[i, j2], cc = idx[i + 1, j2], d = idx[i + 1, j];
                    if (keep != null && !(keep(k.v[a]) && keep(k.v[b]) && keep(k.v[cc]) && keep(k.v[d]))) continue;
                    k.Quad(s, a, b, cc, d);
                }
        }

        static void Box(Kit k, Vector3 c, Vector3 size, BoneWeight bw, int s, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
            void F(Vector3 a, Vector3 b, Vector3 cc, Vector3 d)
            {
                int i0 = k.Add(a, bw), i1 = k.Add(b, bw), i2 = k.Add(cc, bw), i3 = k.Add(d, bw);
                k.Quad(s, i0, i1, i2, i3);
            }
            F(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));     // +z
            F(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1)); // -z
            F(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));     // +x
            F(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)); // -x
            F(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));     // +y
            F(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // -y
        }

        static (Mesh, Vector3[]) Build(HumanBuild build, Outfit outfit, int hairStyle, bool hat)
        {
            bool female = build == HumanBuild.Female, heavy = build == HumanBuild.Heavy;
            float H = female ? 1.66f : heavy ? 1.78f : 1.77f;
            float s = H / 1.77f;                     // vertical scale
            float sh = female ? 0.86f : heavy ? 1.12f : 1f;   // shoulder / chest width
            float hip = female ? 1.07f : heavy ? 1.18f : 1f;
            float belly = heavy ? 1.32f : female ? 0.9f : 1f;

            var J = new Vector3[BoneCount];
            J[BHips] = new Vector3(0f, 0.95f * s, 0f);
            J[BSpine] = new Vector3(0f, 1.08f * s, 0f);
            J[BChest] = new Vector3(0f, 1.27f * s, 0f);
            J[BNeck] = new Vector3(0f, 1.47f * s, -0.005f);
            J[BHead] = new Vector3(0f, 1.56f * s, 0.005f);
            float sx = 0.185f * sh;
            J[BLArm] = new Vector3(-sx, 1.42f * s, -0.01f);
            J[BLFore] = new Vector3(-sx - 0.035f, 1.14f * s, -0.025f);
            J[BLHand] = new Vector3(-sx - 0.05f, 0.885f * s, 0.0f);
            float lx = 0.092f * hip;
            J[BLThigh] = new Vector3(-lx, 0.925f * s, 0f);
            J[BLShin] = new Vector3(-lx - 0.005f, 0.51f * s, 0.012f);
            J[BLFoot] = new Vector3(-lx - 0.01f, 0.085f * s, -0.012f);
            for (int i = 0; i < 3; i++)
            {
                var p = J[BLArm + i]; J[BRArm + i] = new Vector3(-p.x, p.y, p.z);
                var q = J[BLThigh + i]; J[BRThigh + i] = new Vector3(-q.x, q.y, q.z);
            }

            bool longSleeves = outfit != Outfit.Casual && outfit != Outfit.Dress && outfit != Outfit.Nurse && outfit != Outfit.Prisoner;
            bool skirt = outfit == Outfit.Dress;
            bool coat = outfit == Outfit.Coat || outfit == Outfit.Doctor;
            int forearm = longSleeves ? STop : SSkin;
            var k = new Kit();

            // ---- torso (pants below the belt, top above)
            int lower = skirt ? STop : SBottom;
            var rings = new List<(float, float, float, float, BoneWeight, int)>
            {
                (0.80f * s, 0.13f * hip, 0.095f, 0f, W(BHips), lower),
                (0.88f * s, 0.165f * hip, 0.11f * belly, 0.005f, W(BHips), lower),
                (0.97f * s, 0.16f * hip, 0.11f * belly, 0.008f, W(BHips), lower),
                (1.02f * s, 0.152f * Mathf.Lerp(1f, hip, 0.5f) * Mathf.Lerp(1f, belly, 0.4f), 0.105f * belly, 0.012f, W(BHips, BSpine, 0.5f), STop),
                (1.12f * s, 0.148f * sh * Mathf.Lerp(1f, belly, 0.6f), 0.1f * belly, 0.015f * belly, W(BSpine), STop),
                (1.22f * s, 0.165f * sh, 0.112f * Mathf.Lerp(1f, belly, 0.5f), 0.012f, W(BSpine, BChest, 0.5f), STop),
                (1.32f * s, (female ? 0.165f : 0.18f) * sh, female ? 0.125f : 0.118f, female ? 0.02f : 0.01f, W(BChest), STop),
                (1.41f * s, 0.195f * sh, 0.1f, -0.005f, W(BChest), STop),
                (1.465f * s, 0.11f * sh, 0.07f, -0.01f, W(BChest, BNeck, 0.3f), STop),
            };
            Loft(k, rings, 14, 0f, true, true);

            // ---- neck + head
            Tube(k, J[BNeck] - new Vector3(0f, 0.03f, 0f), J[BHead] + new Vector3(0f, 0.05f, 0f), 0.052f * (heavy ? 1.2f : 1f), 0.048f, BNeck, BChest, BHead, SSkin, -1, 10, 2, 0.4f, 0.5f);
            var hc = new Vector3(0f, J[BHead].y + 0.095f * s, 0.018f);
            var hr = new Vector3(0.081f, 0.112f * s, 0.098f) * (female ? 0.96f : 1f);
            Ellipsoid(k, hc, hr, W(BHead), SSkin, 10, 16);
            Box(k, hc + new Vector3(0f, -0.012f, hr.z - 0.002f), new Vector3(0.024f, 0.045f, 0.03f), W(BHead), SSkin, Quaternion.Euler(12f, 0f, 0f));   // nose
            for (int e = -1; e <= 1; e += 2)
            {
                Box(k, hc + new Vector3(e * 0.031f, 0.018f, hr.z - 0.014f), new Vector3(0.022f, 0.011f, 0.012f), W(BHead), SEyes);   // eyes
                Box(k, hc + new Vector3(e * 0.032f, 0.037f, hr.z - 0.01f), new Vector3(0.03f, 0.007f, 0.012f), W(BHead), SHair);      // brows
                Box(k, hc + new Vector3(e * (hr.x - 0.004f), 0.0f, 0.0f), new Vector3(0.018f, 0.05f, 0.032f), W(BHead), SSkin);        // ears
            }
            // Hair
            if (hairStyle != 2 || hat)
            {
                var cap = hr * 1.07f;
                float fy = hc.y + hr.y * 0.42f, by = hc.y - hr.y * 0.3f;
                Ellipsoid(k, hc + new Vector3(0f, 0.008f, -0.006f), cap, W(BHead), SHair, 10, 16,
                    p => p.y >= Mathf.Lerp(by, fy, Mathf.InverseLerp(-0.06f, 0.06f, p.z - hc.z)));
            }
            else
            {
                var cap = hr * 1.02f;
                Ellipsoid(k, hc, cap, W(BHead), SHair, 10, 16, p => p.y >= hc.y + hr.y * 0.35f || (p.z < hc.z - 0.02f && p.y > hc.y - hr.y * 0.1f));
            }
            if (hairStyle == 1 && !hat)
            {
                // Long hair down the back.
                Box(k, new Vector3(0f, hc.y - 0.07f, hc.z - hr.z * 0.62f), new Vector3(hr.x * 1.9f, 0.24f, 0.07f), W(BHead), SHair);
                for (int e = -1; e <= 1; e += 2)
                    Box(k, new Vector3(e * hr.x * 0.95f, hc.y - 0.04f, hc.z - 0.02f), new Vector3(0.03f, 0.17f, 0.11f), W(BHead), SHair);
            }
            if (hairStyle == 3 && !hat) Ellipsoid(k, hc + new Vector3(0f, hr.y * 0.55f, -hr.z * 0.75f), Vector3.one * 0.045f, W(BHead), SHair, 6, 10);
            if (hat)
            {
                float hy = hc.y + hr.y * 0.55f;
                var cc = new List<(float, float, float, float, BoneWeight, int)>
                {
                    (hy, hr.x * 1.12f, hr.z * 1.1f, -0.004f, W(BHead), STop),
                    (hy + 0.07f, hr.x * 1.18f, hr.z * 1.2f, 0.004f, W(BHead), STop),
                };
                Loft(k, cc, 14, 0f, false, true);
                Box(k, new Vector3(0f, hy + 0.005f, hc.z + hr.z + 0.035f), new Vector3(hr.x * 2.1f, 0.012f, 0.09f), W(BHead), outfit == Outfit.Emt ? SAccent : SShoes, Quaternion.Euler(-8f, 0f, 0f));
                Box(k, new Vector3(0f, hy + 0.04f, hc.z + hr.z * 1.12f), new Vector3(0.035f, 0.035f, 0.01f), W(BHead), SAccent);   // badge
            }

            // ---- arms
            float uaR = (female ? 0.046f : heavy ? 0.062f : 0.052f), faR = uaR * 0.8f;
            for (int side = 0; side < 2; side++)
            {
                int arm = side == 0 ? BLArm : BRArm;
                var a = J[arm]; var e = J[arm + 1]; var w = J[arm + 2];
                Tube(k, a + new Vector3(0f, 0.035f, 0f), e, uaR, uaR * 0.84f, arm, BChest, arm + 1, STop, -1, 9, 4, 0.45f, 0.3f);
                Tube(k, e, w, faR, faR * 0.78f, arm + 1, arm, arm + 2, forearm, -1, 8, 3, 0.3f, 0.3f);
                // Hand: palm block + fingers, hanging down from the wrist.
                float sgn = side == 0 ? -1f : 1f;
                var hand = w + new Vector3(sgn * 0.006f, -0.075f * s, 0.008f);
                Box(k, hand, new Vector3(0.032f, 0.105f * s, 0.082f), W(arm + 2), SSkin, Quaternion.Euler(0f, 0f, sgn * -4f));
                Box(k, w + new Vector3(sgn * 0.01f, -0.035f, 0.045f), new Vector3(0.025f, 0.06f, 0.025f), W(arm + 2), SSkin, Quaternion.Euler(-25f, 0f, 0f));   // thumb
            }

            // ---- legs
            float thR = (female ? 0.085f : heavy ? 0.1f : 0.084f) * hip, shR = thR * 0.62f;
            for (int side = 0; side < 2; side++)
            {
                int th = side == 0 ? BLThigh : BRThigh;
                var hp = J[th]; var kn = J[th + 1]; var an = J[th + 2];
                int thighSub = skirt ? SSkin : SBottom, shinSub = skirt ? SSkin : SBottom;
                Tube(k, hp + new Vector3(0f, 0.04f, 0f), kn, thR, thR * 0.66f, th, BHips, th + 1, thighSub, -1, 10, 4, 0.35f, 0.3f);
                Tube(k, kn, an + new Vector3(0f, 0.02f, 0f), shR, shR * 0.7f, th + 1, th, th + 2, shinSub, -1, 9, 4, 0.3f, 0.25f);
                // Shoe
                Box(k, new Vector3(an.x, 0.045f, an.z + 0.045f), new Vector3(0.095f, 0.09f, 0.26f), W(th + 2), SShoes);
                Box(k, new Vector3(an.x, 0.004f, an.z + 0.045f), new Vector3(0.1f, 0.012f, 0.27f), W(th + 2), SShoes);
            }

            // ---- outfit extras
            if (skirt || coat)
            {
                // A skirt / coat tail from the waist to the knee, following the hips and thighs.
                float top = (skirt ? 1.0f : 1.02f) * s, bot = (skirt ? 0.56f : 0.52f) * s;
                int n = 16;
                int[] prev = null;
                for (int r = 0; r <= 3; r++)
                {
                    float t = r / 3f;
                    float y = Mathf.Lerp(top, bot, t);
                    float rx = Mathf.Lerp(0.16f * hip + 0.01f, (skirt ? 0.24f : 0.2f) * hip, t), rz = Mathf.Lerp(0.115f, skirt ? 0.2f : 0.16f, t);
                    var cur = new int[n];
                    for (int i = 0; i < n; i++)
                    {
                        float ang = i * Mathf.PI * 2f / n;
                        var p = new Vector3(Mathf.Cos(ang) * rx, y, 0.01f + Mathf.Sin(ang) * rz);
                        int leg = p.x < 0f ? BLThigh : BRThigh;
                        float legW = t * 0.55f * Mathf.Clamp01(Mathf.Abs(p.x) / rx * 1.4f);
                        cur[i] = k.Add(p, W(BHips, leg, legW));
                    }
                    if (prev != null)
                        for (int i = 0; i < n; i++) { int j = (i + 1) % n; k.Quad(STop, prev[i], prev[j], cur[j], cur[i]); k.Quad(STop, prev[i], cur[i], cur[j], prev[j]); }
                    prev = cur;
                }
            }
            if (outfit == Outfit.Hoodie)
                Ellipsoid(k, new Vector3(0f, 1.47f * s, -0.075f), new Vector3(0.11f, 0.07f, 0.06f), W(BChest), STop, 6, 12);
            if (outfit == Outfit.Suit || outfit == Outfit.Receptionist)
            {
                Box(k, new Vector3(0f, 1.27f * s, 0.118f * Mathf.Lerp(1f, belly, 0.5f)), new Vector3(0.028f, 0.2f, 0.012f), W(BChest), SAccent, Quaternion.Euler(-6f, 0f, 0f));   // tie
            }
            if (outfit == Outfit.Croupier)
            {
                Box(k, new Vector3(0f, 1.2f * s, 0.1f), new Vector3(0.24f * sh, 0.28f, 0.03f), W(BSpine, BChest, 0.5f), SAccent);   // vest
                Box(k, new Vector3(0f, 1.445f * s, 0.075f), new Vector3(0.07f, 0.025f, 0.02f), W(BChest), SAccent);                // bow tie
            }
            if (outfit == Outfit.Police || outfit == Outfit.Guard)
            {
                Box(k, new Vector3(-0.08f * sh, 1.33f * s, 0.12f), new Vector3(0.045f, 0.055f, 0.012f), W(BChest), SAccent);          // badge
                var belt = new List<(float, float, float, float, BoneWeight, int)>
                {
                    (0.97f * s, 0.168f * hip, 0.118f * belly, 0.008f, W(BHips), SShoes),
                    (1.02f * s, 0.16f * hip, 0.112f * belly, 0.012f, W(BHips), SShoes),
                };
                Loft(k, belt, 14, 0f, false, false);
                for (int e = -1; e <= 1; e += 2)
                    Box(k, new Vector3(e * 0.33f * sh * 0.5f, 1.4f * s, 0f), new Vector3(0.07f, 0.02f, 0.14f), W(BChest), SAccent);  // epaulettes
            }
            if (outfit == Outfit.Emt || outfit == Outfit.Worker)
            {
                // Reflective bands round the chest and arms.
                var band = new List<(float, float, float, float, BoneWeight, int)>
                {
                    (1.18f * s, 0.168f * sh * Mathf.Lerp(1f, belly, 0.6f) + 0.004f, 0.118f * Mathf.Lerp(1f, belly, 0.5f), 0.014f, W(BSpine, BChest, 0.3f), SAccent),
                    (1.23f * s, 0.17f * sh + 0.004f, 0.12f * Mathf.Lerp(1f, belly, 0.5f), 0.012f, W(BSpine, BChest, 0.5f), SAccent),
                };
                Loft(k, band, 14, 0f, false, false);
                if (outfit == Outfit.Emt)
                    Box(k, new Vector3(0f, 1.32f * s, -0.125f), new Vector3(0.12f, 0.12f, 0.01f), W(BChest), SAccent);   // star of life on the back
            }
            if (outfit == Outfit.Doctor)
                Box(k, new Vector3(0.09f * sh, 1.34f * s, 0.122f), new Vector3(0.05f, 0.03f, 0.01f), W(BChest), SAccent);   // pocket pen
            if (outfit == Outfit.Jacket)
            {
                var collar = new List<(float, float, float, float, BoneWeight, int)>
                {
                    (1.43f * s, 0.14f * sh, 0.095f, -0.01f, W(BChest), STop),
                    (1.5f * s, 0.085f, 0.07f, -0.015f, W(BChest, BNeck, 0.4f), STop),
                };
                Loft(k, collar, 12, 0f, false, false);
            }

            // ---- mesh
            var mesh = new Mesh { name = $"Human {build} {outfit} h{hairStyle}", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(k.v);
            mesh.subMeshCount = SubCount;
            for (int i = 0; i < SubCount; i++) mesh.SetTriangles(k.sub[i], i, false);
            mesh.boneWeights = k.w.ToArray();
            var bind = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++) bind[i] = Matrix4x4.Translate(-J[i]);
            mesh.bindposes = bind;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return (mesh, J);
        }
    }
}
