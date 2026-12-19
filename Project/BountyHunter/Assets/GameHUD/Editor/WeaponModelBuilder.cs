using System;
using System.Collections.Generic;
using System.IO;
using Shop;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD.EditorTools
{
    /// <summary>
    /// Turns the imported gun models in <c>Assets/GameHUD/Models/Weapons</c> into weapons the game can hold, and sets
    /// up every gun-shop item:
    ///  - <b>Build Weapon Models</b>: each FBX becomes a prefab in <c>Models/Weapons/Prefabs</c> (barrel along +Z,
    ///    1 unit = 1 m, real-world size, cameras and lights stripped) with proper URP materials (the untextured
    ///    meshes are re-cut into gunmetal / polymer / grip / accent parts), hand markers ("RightHand", "LeftHand",
    ///    "MagGrip"), "Muzzle", "Stock" and "Sight", and a rendered inventory icon.
    ///  - <b>Build Weapon Items</b>: the starter guns (those four models plus a knife), the six older guns
    ///    rebalanced as level-locked shop weapons, the procedural gun-shop weapons, higher-tier meds and gear,
    ///    the default shop catalog (prices and level locks) and the starting loadout.
    /// Tools ▸ Weapons ▸ Build All runs both (also <see cref="Build"/>, headless).
    /// </summary>
    public static class WeaponModelBuilder
    {
        const string Root = "Assets/GameHUD/Models/Weapons";
        const string PrefabDir = Root + "/Prefabs";
        const string MatDir = Root + "/Materials";
        const string MeshDir = Root + "/Meshes";
        const string IconDir = Root + "/Icons";
        const string ItemDir = "Assets/GameHUD/Items";
        const string CatalogPath = "Assets/Shop/Resources/Shop/DefaultCatalog.asset";
        const string LoadoutPath = "Assets/GameHUD/Resources/GameHUD/DefaultLoadout.asset";

        [MenuItem("Tools/Weapons/Build All (Models + Items)", priority = 0)]
        public static void Build()
        {
            BuildModels();
            BuildItems();
        }

        [MenuItem("Tools/Weapons/Build Weapon Models", priority = 1)]
        public static void BuildModels()
        {
            foreach (var d in new[] { PrefabDir, MatDir, MeshDir, IconDir }) EnsureFolder(d);
            foreach (var spec in Specs())
            {
                try { BuildModel(spec); }
                catch (Exception e) { Debug.LogException(e); Debug.LogError("[Weapons] Couldn't build " + spec.key + ": " + e.Message); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // URP's material import can reset keywords: make sure the glowing parts still glow.
            bool again = false;
            foreach (var kv in Mats)
            {
                var m = kv.Value;
                if (m == null) continue;
                bool glow = m.GetColor("_EmissionColor").maxColorComponent > 0.0001f;
                if (m.IsKeywordEnabled("_EMISSION") != glow)
                {
                    if (glow) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                    EditorUtility.SetDirty(m);
                    again = true;
                }
            }
            if (again) AssetDatabase.SaveAssets();
            Debug.Log("[Weapons] Weapon models built in " + PrefabDir);
        }

        // ================================================================== model specs

        sealed class Marker
        {
            public string name;
            public Vector3 pos, up = Vector3.up, fwd = Vector3.forward;
            public bool hand;
            public GripKind kind = GripKind.Rod;
            public float fingers = -1f, index = -1f, thumb = -1f;
        }

        sealed class Spec
        {
            public string key, fbx;
            /// <summary>Turns the model so the barrel points along +Z, top up.</summary>
            public Vector3 euler;
            /// <summary>Overall length along Z after scaling (metres).</summary>
            public float length;
            /// <summary>Re-cut single-mesh models into material regions: (item-space centroid, item-space normal) → material key.</summary>
            public Func<Vector3, Vector3, string> region;
            /// <summary>Material for an imported part: (object name, imported material name) → material key.</summary>
            public Func<string, string, string> part;
            public float crease = 48f;
            /// <summary>Simplify the re-cut mesh on a grid this fine (item-space metres; 0 = keep every triangle).</summary>
            public float cluster;
            public readonly List<Marker> markers = new List<Marker>();
            public float sightRelief = 0.2f;
            /// <summary>Extra work on the finished model (e.g. a reflex dot): root, material lookup.</summary>
            public Action<Transform, Func<string, Material>> extra;
            public Vector3 iconView = new Vector3(1f, 0.16f, 0.1f);
            /// <summary>Icon tilt (degrees, muzzle up): long guns fill the square icon corner to corner.</summary>
            public float iconRoll;

            public Spec Hand(string name, Vector3 pos, Vector3 up, Vector3 back, GripKind kind = GripKind.Rod, float fingers = -1f, float index = -1f, float thumb = -1f)
            {
                markers.Add(new Marker { name = name, pos = pos, up = up, fwd = back, hand = true, kind = kind, fingers = fingers, index = index, thumb = thumb });
                return this;
            }

            public Spec Point(string name, Vector3 pos)
            {
                markers.Add(new Marker { name = name, pos = pos });
                return this;
            }
        }

        static Vector3 Cm(float x, float y, float z) => new Vector3(x, y, z) * 0.01f;

        static IEnumerable<Spec> Specs()
        {
            // ---- Gun.fbx: sci-fi service pistol. Barrel already along +Z; 1.9 units long as imported.
            // Measured at 0.19 m; built a little bigger (0.205 m) so a full hand fits the grip.
            const float rk = 0.205f / 0.19f;
            var ranger = new Spec
            {
                key = "RangerPistol", fbx = "Gun.fbx", euler = Vector3.zero, length = 0.205f,
                region = (c, n) =>
                {
                    float z = c.z * 100f / rk, y = c.y * 100f / rk, ax = Mathf.Abs(n.x);
                    if ((new Vector2(z + 2.95f, y - 2.2f)).magnitude < 0.78f && ax > 0.5f) return "GlowCyan";     // emblem button
                    if (z > -7.95f && z < -7.15f && y > -4.85f && y < -3.05f && ax > 0.5f) return "GlowCyan";      // grip inlay
                    if (z > -1.5f && z < 2.3f && y > 3.6f && y < 5.6f && ax < 0.45f) return "GlowCyan";           // slide slot
                    if (z > -7.9f && z < -5.3f && y > 5.3f && y < 6.4f && ax < 0.45f) return "GlowCyan";          // rear slots
                    if (z > -0.8f && z < 0.9f && y > 0.1f && y < 2.5f && Mathf.Abs(c.x) < 0.0065f) return "Steel"; // trigger
                    if (y > 2.85f) return z > 9.15f && y > 3.6f && y < 6.4f ? "Bore" : "Gunmetal";               // slide, muzzle face
                    if (z > 5.3f && y > 0.9f) return "DarkSteel";                                                 // under-barrel rail
                    if (y < -1.2f) return "Rubber";                                                               // grip
                    return "Polymer";
                },
                sightRelief = 0.27f,
            };
            ranger.Hand("RightHand", new Vector3(0f, -0.033f, -0.0625f) * rk, new Vector3(0f, 0.962f, 0.272f), new Vector3(1f, 0.2f, 0f))
                  .Hand("LeftHand", new Vector3(-0.022f, -0.046f, -0.047f) * rk, new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f))
                  .Hand("MagGrip", new Vector3(0f, -0.076f, -0.073f) * rk, new Vector3(0f, 0.15f, 1f), new Vector3(0f, -1f, 0.1f), GripKind.Palm, 0.35f, -1f, 0.4f)
                  .Point("Muzzle", new Vector3(0f, 0.049f, 0.096f) * rk)
                  .Point("Sight", new Vector3(0f, 0.0725f, -0.07f) * rk)
                  .Point("Stock", new Vector3(0f, -0.01f, -0.09f) * rk);
            yield return ranger;

            // ---- Revolver_FBX: long-barrel revolver with a flip-up reflex window. Barrel along -Z as imported.
            var bulldog = new Spec
            {
                key = "BulldogRevolver", fbx = "Revolver_FBX.fbx", euler = new Vector3(0f, 180f, 0f), length = 0.36f,
                part = (obj, mat) =>
                {
                    if (obj.StartsWith("Grip")) return "Wood";
                    if (obj.StartsWith("Revoler_Drum") || obj.StartsWith("Dram") || obj.StartsWith("Drum")) return "Steel";
                    if (obj.StartsWith("Bullet")) return "Brass";
                    if (obj.StartsWith("Scope_Glass")) return "Glass";
                    if (obj.StartsWith("Scope")) return "DarkSteel";
                    if (obj.StartsWith("Trigger")) return "DarkSteel";
                    if (obj.StartsWith("Sight")) return "GlowAmber";
                    return "Blued";
                },
                sightRelief = 0.45f,
            };
            bulldog.Hand("RightHand", new Vector3(0f, -0.035f, -0.1435f), new Vector3(0f, 0.936f, 0.351f), new Vector3(1f, 0.2f, 0f))
                   .Hand("LeftHand", new Vector3(-0.022f, -0.049f, -0.1265f), new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f))
                   .Hand("MagGrip", new Vector3(-0.036f, 0.021f, -0.04f), new Vector3(0f, 0.3f, 1f), new Vector3(-1f, 0f, 0f), GripKind.Palm, 0.45f, -1f, 0.4f)
                   .Point("Muzzle", new Vector3(0f, 0.029f, 0.181f))
                   .Point("Sight", new Vector3(0f, 0.068f, 0.06f))
                   .Point("Stock", new Vector3(0f, -0.01f, -0.165f));
            bulldog.extra = AddReflexDot;
            yield return bulldog;

            // ---- HaloPulse: compact pulse carbine, pistol grip at the back, no stock. Front faces -Z as imported.
            const float k = 0.903f;   // measured at 0.62 m long, built at 0.56 m
            var pulse = new Spec
            {
                key = "PulseCarbine", fbx = "cgtrader_optimized_HaloPulse.fbx", euler = new Vector3(0f, 180f, 0f), length = 0.56f,
                cluster = 0.0042f,   // the scan is 575k triangles: far too many for a gun in your hands
                iconRoll = 12f,
                region = (c, n) =>
                {
                    float z = c.z * 100f / k, y = c.y * 100f / k, ax = Mathf.Abs(n.x);
                    bool In(float z0, float z1, float y0, float y1) => z > z0 && z < z1 && y > y0 && y < y1;
                    if (ax < 0.35f && (In(8f, 19.5f, 2.9f, 8.3f) || In(-19f, -7f, 9.2f, 10.9f) || In(-26.8f, -21.8f, 2.5f, 4.1f))) return "GlowBlue";
                    if (y < -0.5f && z < -5f) return "Polymer";
                    if (y < 0.5f && z >= -5f) return "CeramicGrey";
                    if (z > 26f) return "Gunmetal";
                    if (z < -24.5f && y > 4f) return "Gunmetal";
                    if (y > 12.4f) return "DarkSteel";
                    return "Ceramic";
                },
                sightRelief = 0.19f,
            };
            pulse.Hand("RightHand", new Vector3(0f, -0.044f, -0.143f), new Vector3(0f, 0.909f, 0.418f), new Vector3(1f, 0.2f, 0f))
                 .Hand("LeftHand", new Vector3(0f, -0.026f, 0.12f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), GripKind.Rod, 0.62f, -1f, 0.6f)
                 .Hand("MagGrip", new Vector3(-0.058f, 0.05f, 0.0f), new Vector3(0f, 0.2f, 1f), new Vector3(-1f, 0f, 0f), GripKind.Palm, 0.4f, -1f, 0.4f)
                 .Point("Muzzle", new Vector3(0f, 0.059f, 0.284f))
                 .Point("Sight", new Vector3(0f, 0.137f, -0.15f))
                 .Point("Stock", new Vector3(0f, 0.06f, -0.282f));
            yield return pulse;

            // ---- FBX_SniperRifle_Shark: scoped sniper. Long axis +X as imported.
            var shark = new Spec
            {
                key = "SharkRifle", fbx = "FBX_SniperRifle_Shark.fbx", euler = new Vector3(0f, -90f, 0f), length = 1.4f,
                part = (obj, mat) =>
                {
                    if (mat.StartsWith("Svetla_seda_leskla")) return "Ceramic";
                    if (mat.StartsWith("Svetla_seda_matna")) return "CeramicMatte";
                    if (mat.StartsWith("Siva")) return "CeramicGrey";
                    if (mat.StartsWith("Tmava_siva_leskla")) return "Gunmetal";
                    if (mat.StartsWith("Tmava_siva")) return "DarkSteel";
                    if (mat.StartsWith("Oranzova")) return "Paint";
                    if (mat.StartsWith("cocka")) return "Lens";
                    if (mat.StartsWith("lambert")) return "Polymer";
                    return "CeramicGrey";
                },
                sightRelief = 0.09f,
                iconView = new Vector3(1f, 0.1f, 0.05f),
                iconRoll = 32f,
            };
            SharkMarkers(shark);
            yield return shark;
        }

        /// <summary>The sniper's hand / sight points (measured on the 1.4 m model).</summary>
        static void SharkMarkers(Spec s)
        {
            s.Hand("RightHand", new Vector3(0f, -0.05f, -0.482f), new Vector3(0f, 0.91f, 0.42f), new Vector3(1f, 0.2f, 0f))
             .Hand("LeftHand", new Vector3(0f, -0.008f, 0.12f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), GripKind.Rod, 0.8f, -1f, 0.7f)
             .Hand("MagGrip", new Vector3(-0.004f, -0.088f, -0.352f), new Vector3(0f, 1f, 0.05f), new Vector3(-1f, 0f, -0.2f), GripKind.Rod, 0.85f, -1f, 0.7f)
             .Point("Muzzle", new Vector3(0f, 0.032f, 0.702f))
             .Point("Sight", new Vector3(0f, 0.085f, -0.40f))
             .Point("Stock", new Vector3(0f, -0.022f, -0.69f));
        }

        /// <summary>A small glowing dot in the middle of the revolver's flip-up reflex window: on the sight line, so
        /// aiming puts it on the centre of the screen like a red dot.</summary>
        static void AddReflexDot(Transform root, Func<string, Material> mat)
        {
            Transform glass = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Scope_Glass")) glass = t;
            var r = glass != null ? glass.GetComponent<Renderer>() : null;
            if (r == null) return;
            var c = root.InverseTransformPoint(r.bounds.center);
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(dot.GetComponent<Collider>());
            dot.name = "ReflexDot";
            dot.transform.SetParent(root, false);
            dot.transform.localPosition = new Vector3(0f, c.y, c.z);
            dot.transform.localScale = Vector3.one * 0.0016f;
            var mr = dot.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat("ReflexDot");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            // The sight line runs through the window's centre.
            var sight = root.Find("Sight");
            if (sight != null) sight.localPosition = new Vector3(0f, c.y, c.z);
        }

        // ================================================================== materials

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        static Material MatFor(string key)
        {
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            switch (key)
            {
                // Metals keep some diffuse colour so they still read in a dark street (few reflection probes there).
                case "Gunmetal": m = MakeMat(key, new Color(0.34f, 0.355f, 0.38f), 0.6f, 0.6f); break;
                case "Blued": m = MakeMat(key, new Color(0.11f, 0.12f, 0.135f), 0.64f, 0.7f); break;
                case "Steel": m = MakeMat(key, new Color(0.6f, 0.62f, 0.64f), 0.72f, 0.8f); break;
                case "DarkSteel": m = MakeMat(key, new Color(0.085f, 0.088f, 0.095f), 0.45f, 0.5f); break;
                case "Polymer": m = MakeMat(key, new Color(0.075f, 0.078f, 0.085f), 0.34f, 0f); break;
                case "Rubber": m = MakeMat(key, new Color(0.04f, 0.04f, 0.045f), 0.14f, 0f); break;
                case "Wood": m = MakeMat(key, new Color(0.26f, 0.13f, 0.06f), 0.5f, 0f); break;
                case "Brass": m = MakeMat(key, new Color(0.7f, 0.52f, 0.24f), 0.72f, 1f); break;
                case "Ceramic": m = MakeMat(key, new Color(0.78f, 0.8f, 0.82f), 0.6f, 0f); break;
                case "CeramicMatte": m = MakeMat(key, new Color(0.7f, 0.72f, 0.74f), 0.35f, 0f); break;
                case "CeramicGrey": m = MakeMat(key, new Color(0.36f, 0.38f, 0.41f), 0.48f, 0.2f); break;
                case "Paint": m = MakeMat(key, new Color(0.95f, 0.6f, 0.04f), 0.5f, 0f); break;
                case "Bore": m = MakeMat(key, new Color(0.008f, 0.008f, 0.009f), 0.25f, 0f); break;
                case "GlowCyan": m = MakeMat(key, new Color(0.03f, 0.2f, 0.25f), 0.6f, 0f, new Color(0.25f, 0.9f, 1f) * 2.2f); break;
                case "GlowAmber": m = MakeMat(key, new Color(0.25f, 0.12f, 0.02f), 0.6f, 0f, new Color(1f, 0.55f, 0.12f) * 2.2f); break;
                case "GlowBlue": m = MakeMat(key, new Color(0.04f, 0.1f, 0.3f), 0.6f, 0f, new Color(0.3f, 0.6f, 1f) * 2.4f); break;
                case "Lens": m = MakeMat(key, new Color(0.02f, 0.04f, 0.05f), 0.95f, 0.3f, new Color(0.005f, 0.02f, 0.03f)); break;
                case "Glass": m = MakeMat(key, new Color(0.22f, 0.3f, 0.32f, 0.08f), 0.9f, 0f, default, true); break;
                case "ReflexDot": m = MakeMat(key, new Color(0.3f, 0.03f, 0.02f), 0.4f, 0f, new Color(1f, 0.12f, 0.08f) * 8f); break;
                default: m = MakeMat(key, new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.3f); break;
            }
            Mats[key] = m;
            return m;
        }

        static Material MakeMat(string key, Color baseColor, float smooth, float metal, Color emission = default, bool transparent = false)
        {
            string path = MatDir + "/WM_" + key + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_Color", baseColor);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            bool glow = emission.maxColorComponent > 0.0001f;
            m.SetColor("_EmissionColor", glow ? emission : Color.black);
            m.globalIlluminationFlags = glow ? MaterialGlobalIlluminationFlags.None : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(shader, "_EMISSION"), glow);
            if (glow) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_AlphaClip", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== building one model

        static void BuildModel(Spec spec)
        {
            string fbxPath = Root + "/" + spec.fbx;
            if (AssetImporter.GetAtPath(fbxPath) is ModelImporter imp && (imp.importCameras || imp.importLights))
            {
                // The guns came with a camera and a light in them: not wanted in the game.
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
            }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) throw new FileNotFoundException("Model not found", fbxPath);

            var root = new GameObject(spec.key).transform;
            var holder = new GameObject("Model").transform;
            holder.SetParent(root, false);
            var inst = (GameObject)UnityEngine.Object.Instantiate(src, holder, false);
            inst.name = spec.fbx.Replace(".fbx", "");
            foreach (var c in inst.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (var l in inst.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);

            // Normalise: barrel along +Z, the requested length, centred on the origin.
            holder.localRotation = Quaternion.Euler(spec.euler);
            var b = RendererBounds(root);
            float scale = spec.length / Mathf.Max(1e-5f, b.size.z);
            holder.localScale = Vector3.one * scale;
            b = RendererBounds(root);
            holder.localPosition = -b.center;

            // Materials.
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (spec.region != null && mf != null && mf.sharedMesh != null)
                {
                    var toItem = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    var mesh = Recut(mf.sharedMesh, toItem, spec.region, spec.crease, spec.cluster, out var keys);
                    mesh = SaveMesh(mesh, MeshDir + "/" + spec.key + (inst.GetComponentsInChildren<Renderer>(true).Length > 1 ? "_" + r.name : "") + ".asset");
                    mf.sharedMesh = mesh;
                    var mats = new Material[keys.Count];
                    for (int i = 0; i < keys.Count; i++) mats[i] = MatFor(keys[i]);
                    r.sharedMaterials = mats;
                }
                else if (spec.part != null)
                {
                    var old = r.sharedMaterials;
                    var mats = new Material[old.Length];
                    for (int i = 0; i < old.Length; i++) mats[i] = MatFor(spec.part(r.name, old[i] != null ? old[i].name : ""));
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            // Markers.
            foreach (var mk in spec.markers)
            {
                var t = new GameObject(mk.name).transform;
                t.SetParent(root, false);
                t.localPosition = mk.pos;
                if (mk.hand)
                {
                    var up = Nrm(mk.up);
                    var fwd = Vector3.ProjectOnPlane(mk.fwd, up);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(Vector3.right, up);
                    t.localRotation = Quaternion.LookRotation(fwd.normalized, up);
                    if (mk.fingers >= 0f || mk.kind != GripKind.Rod)
                    {
                        var gm = t.gameObject.AddComponent<ItemGripMarker>();
                        gm.kind = mk.kind;
                        if (mk.fingers >= 0f) gm.fingers = mk.fingers;
                        gm.index = mk.index;
                        if (mk.thumb >= 0f) gm.thumb = mk.thumb;
                    }
                }
            }
            var info = root.gameObject.AddComponent<ItemModelInfo>();
            info.sightRelief = spec.sightRelief;
            spec.extra?.Invoke(root, MatFor);

            string prefabPath = PrefabDir + "/" + spec.key + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, prefabPath);
            UnityEngine.Object.DestroyImmediate(root.gameObject);

            // Inventory icon.
            var icon = RenderIcon(prefab, spec.iconView, spec.iconRoll, IconDir + "/" + spec.key + ".png");
            var b2 = ItemModelsBounds(prefab);
            Debug.Log($"[Weapons] {spec.key}: scale {scale:F4}, bounds {b2.size.x:F3} x {b2.size.y:F3} x {b2.size.z:F3} m, icon {(icon != null ? "ok" : "missing")}");
        }

        static Bounds ItemModelsBounds(GameObject prefab)
        {
            var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
            var b = RendererBounds(go.transform);
            UnityEngine.Object.DestroyImmediate(go);
            return b;
        }

        static Bounds RendererBounds(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            var b = new Bounds();
            foreach (var r in rs)
            {
                if (r.name == "ReflexDot") continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);   // keep the asset (and its GUID)
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        static Vector3 Nrm(Vector3 a)
        {
            // Vector3.normalized gives zero below 1e-5: these meshes are in tiny local units.
            double m = Math.Sqrt((double)a.x * a.x + (double)a.y * a.y + (double)a.z * a.z);
            return m > 1e-30 ? new Vector3((float)(a.x / m), (float)(a.y / m), (float)(a.z / m)) : Vector3.zero;
        }

        /// <summary>
        /// Rebuilds an untextured mesh with one submesh per material region: (optionally) simplifies it, welds it,
        /// gives it smooth normals that stay sharp across creases, and sorts every triangle into a region by where it
        /// is and which way it faces in item space.
        /// </summary>
        static Mesh Recut(Mesh src, Matrix4x4 toItem, Func<Vector3, Vector3, string> region, float creaseDeg, float cluster, out List<string> keys)
        {
            var v = src.vertices;
            var srcN = src.normals;
            var tris = new List<int>();
            for (int sm = 0; sm < src.subMeshCount; sm++) tris.AddRange(src.GetTriangles(sm));
            int inTris = tris.Count / 3;
            if (srcN == null || srcN.Length != v.Length)
            {
                // No normals imported: area-weighted from the triangles as they are.
                srcN = new Vector3[v.Length];
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    var f = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]);
                    srcN[tris[t]] += f; srcN[tris[t + 1]] += f; srcN[tris[t + 2]] += f;
                }
                for (int i = 0; i < v.Length; i++) srcN[i] = Nrm(srcN[i]);
            }
            float itemScale = toItem.MultiplyVector(Vector3.right).magnitude;
            if (cluster > 0f && itemScale > 0f) Simplify(ref v, ref srcN, tris, cluster / itemScale);

            var sb = src.bounds;
            float q = Mathf.Max(sb.size.x, Mathf.Max(sb.size.y, sb.size.z)) * 2e-5f;
            var weld = new Dictionary<Vector3Int, int>();
            var pos = new List<Vector3>();
            var remap = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x / q), Mathf.RoundToInt(v[i].y / q), Mathf.RoundToInt(v[i].z / q));
                if (!weld.TryGetValue(key, out int id)) { id = pos.Count; weld[key] = id; pos.Add(v[i]); }
                remap[i] = id;
            }
            int T = tris.Count / 3;
            var fn = new Vector3[T];
            var idx = new int[T * 3];
            var keep = new bool[T];
            var count = new int[pos.Count + 1];
            // The models' winding is consistent (checked against their imported normals); keep it as it is.
            int agree = 0, disagree = 0;
            for (int t = 0; t < T; t++)
            {
                var f = Vector3.Cross(v[tris[t * 3 + 1]] - v[tris[t * 3]], v[tris[t * 3 + 2]] - v[tris[t * 3]]);
                if (Vector3.Dot(f, srcN[tris[t * 3]] + srcN[tris[t * 3 + 1]] + srcN[tris[t * 3 + 2]]) >= 0f) agree++; else disagree++;
            }
            for (int t = 0; t < T; t++)
            {
                int a = remap[tris[t * 3]], b = remap[tris[t * 3 + 1]], c = remap[tris[t * 3 + 2]];
                if (a == b || b == c || a == c) continue;
                var f = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                if (Nrm(f) == Vector3.zero) continue;
                idx[t * 3] = a; idx[t * 3 + 1] = b; idx[t * 3 + 2] = c;
                fn[t] = f;
                keep[t] = true;
                count[a]++; count[b]++; count[c]++;
            }
            // Triangles round each vertex.
            var start = new int[pos.Count + 1];
            for (int i = 0; i < pos.Count; i++) start[i + 1] = start[i] + count[i];
            var fill = new int[pos.Count];
            var around = new int[start[pos.Count]];
            for (int t = 0; t < T; t++)
            {
                if (!keep[t]) continue;
                for (int j = 0; j < 3; j++) { int p = idx[t * 3 + j]; around[start[p] + fill[p]++] = t; }
            }
            var unit = new Vector3[T];
            for (int t = 0; t < T; t++) if (keep[t]) unit[t] = Nrm(fn[t]);
            float cosC = Mathf.Cos(creaseDeg * Mathf.Deg2Rad);
            var outPos = new List<Vector3>();
            var outNrm = new List<Vector3>();
            var corner = new Dictionary<(int, int), int>();
            var lists = new Dictionary<string, List<int>>();
            keys = new List<string>();
            int outTris = 0;
            for (int t = 0; t < T; t++)
            {
                if (!keep[t]) continue;
                var nt = unit[t];
                var centroid = toItem.MultiplyPoint3x4((pos[idx[t * 3]] + pos[idx[t * 3 + 1]] + pos[idx[t * 3 + 2]]) / 3f);
                var nItem = Nrm(toItem.MultiplyVector(nt));
                string key = region(centroid, nItem);
                if (!lists.TryGetValue(key, out var list)) { lists[key] = list = new List<int>(); keys.Add(key); }
                outTris++;
                for (int j = 0; j < 3; j++)
                {
                    int p = idx[t * 3 + j];
                    var sum = Vector3.zero;
                    for (int k = start[p]; k < start[p + 1]; k++)
                    {
                        int o2 = around[k];
                        if (Vector3.Dot(unit[o2], nt) >= cosC) sum += fn[o2];
                    }
                    var n = Nrm(sum);
                    if (n == Vector3.zero) n = nt;
                    int nk = (Mathf.RoundToInt(n.x * 127f) + 128) | ((Mathf.RoundToInt(n.y * 127f) + 128) << 8) | ((Mathf.RoundToInt(n.z * 127f) + 128) << 16);
                    if (!corner.TryGetValue((p, nk), out int o))
                    {
                        o = outPos.Count;
                        corner[(p, nk)] = o;
                        outPos.Add(pos[p]);
                        outNrm.Add(n);
                    }
                    list.Add(o);
                }
            }
            keys.Sort(StringComparer.Ordinal);
            var counts = new System.Text.StringBuilder();
            foreach (var k in keys) counts.Append(k).Append(' ').Append(lists[k].Count / 3).Append(", ");
            Debug.Log($"[Weapons] Recut {src.name}: {inTris} → {outTris} triangles, {outPos.Count} vertices, winding agrees {agree} / disagrees {disagree}; {counts}");
            var mesh = new Mesh { name = src.name + " (recut)" };
            mesh.indexFormat = outPos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(outPos);
            mesh.subMeshCount = keys.Count;
            for (int i = 0; i < keys.Count; i++) mesh.SetTriangles(lists[keys[i]], i, false);
            // Vertices are already split where the surface creases: Unity's own normals smooth within each side.
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }

        /// <summary>
        /// Simplifies a dense mesh by vertex clustering on a <paramref name="cell"/> grid. Each cell's vertices become
        /// one (two if the cell holds both sides of a thin wall), placed where it best fits all the planes of the
        /// triangles it came from, so edges and corners stay crisp.
        /// </summary>
        static void Simplify(ref Vector3[] v, ref Vector3[] n, List<int> tris, float cell)
        {
            int nv = v.Length;
            var min = v[0];
            for (int i = 1; i < nv; i++) min = Vector3.Min(min, v[i]);
            var cellOf = new long[nv];
            var cellN = new Dictionary<long, Vector3>(nv / 4);
            for (int i = 0; i < nv; i++)
            {
                long ix = (long)Math.Floor((v[i].x - min.x) / cell), iy = (long)Math.Floor((v[i].y - min.y) / cell), iz = (long)Math.Floor((v[i].z - min.z) / cell);
                long k = (ix * 1048576L + iy) * 1048576L + iz;
                cellOf[i] = k;
                cellN.TryGetValue(k, out var acc);
                cellN[k] = acc + n[i];
            }
            var index = new Dictionary<long, int>(nv / 4);
            var of = new int[nv];
            var sumP = new List<Vector3>();
            var sumN = new List<Vector3>();
            var cnt = new List<int>();
            for (int i = 0; i < nv; i++)
            {
                long k = cellOf[i] * 2 + (Vector3.Dot(n[i], cellN[cellOf[i]]) >= 0f ? 0 : 1);
                if (!index.TryGetValue(k, out int c))
                {
                    c = sumP.Count;
                    index[k] = c;
                    sumP.Add(Vector3.zero); sumN.Add(Vector3.zero); cnt.Add(0);
                }
                sumP[c] += v[i]; sumN[c] += n[i]; cnt[c]++;
                of[i] = c;
            }
            int C = sumP.Count;
            var Q = new double[C * 9];   // A (6: xx xy xz yy yz zz), b (3)
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                var f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                double fx = f.x, fy = f.y, fz = f.z;
                double area = Math.Sqrt(fx * fx + fy * fy + fz * fz);
                if (area < 1e-30) continue;
                fx /= area; fy /= area; fz /= area;
                double d = -(fx * v[a].x + fy * v[a].y + fz * v[a].z);
                foreach (int vi in new[] { a, b, c })
                {
                    int o = of[vi] * 9;
                    Q[o] += area * fx * fx; Q[o + 1] += area * fx * fy; Q[o + 2] += area * fx * fz;
                    Q[o + 3] += area * fy * fy; Q[o + 4] += area * fy * fz; Q[o + 5] += area * fz * fz;
                    Q[o + 6] += area * fx * d; Q[o + 7] += area * fy * d; Q[o + 8] += area * fz * d;
                }
            }
            var nvP = new Vector3[C];
            var nvN = new Vector3[C];
            float maxMove = cell * 0.9f;
            for (int c = 0; c < C; c++)
            {
                var mean = sumP[c] / cnt[c];
                nvN[c] = Nrm(sumN[c]);
                int o = c * 9;
                double tr = Q[o] + Q[o + 3] + Q[o + 5];
                double lam = tr * 0.02 + 1e-30;
                // (A + λI) x = -b + λ mean
                double a00 = Q[o] + lam, a01 = Q[o + 1], a02 = Q[o + 2], a11 = Q[o + 3] + lam, a12 = Q[o + 4], a22 = Q[o + 5] + lam;
                double r0 = -Q[o + 6] + lam * mean.x, r1 = -Q[o + 7] + lam * mean.y, r2 = -Q[o + 8] + lam * mean.z;
                double det = a00 * (a11 * a22 - a12 * a12) - a01 * (a01 * a22 - a12 * a02) + a02 * (a01 * a12 - a11 * a02);
                var p = mean;
                if (Math.Abs(det) > 1e-300)
                {
                    double x = (r0 * (a11 * a22 - a12 * a12) - a01 * (r1 * a22 - a12 * r2) + a02 * (r1 * a12 - a11 * r2)) / det;
                    double y = (a00 * (r1 * a22 - a12 * r2) - r0 * (a01 * a22 - a12 * a02) + a02 * (a01 * r2 - r1 * a02)) / det;
                    double z = (a00 * (a11 * r2 - r1 * a12) - a01 * (a01 * r2 - r1 * a02) + r0 * (a01 * a12 - a11 * a02)) / det;
                    var sol = new Vector3((float)x, (float)y, (float)z);
                    var off = sol - mean;
                    if (!(float.IsNaN(sol.x) || float.IsNaN(sol.y) || float.IsNaN(sol.z)))
                        p = off.magnitude > maxMove ? mean + Nrm(off) * maxMove : sol;
                }
                nvP[c] = p;
            }
            // Triangles between three different clusters survive (once per winding).
            var seen = new HashSet<(int, int, int)>();
            var outT = new List<int>(tris.Count / 4);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = of[tris[t]], b = of[tris[t + 1]], c = of[tris[t + 2]];
                if (a == b || b == c || a == c) continue;
                // Canonical rotation keeps the winding.
                (int, int, int) key = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
                if (!seen.Add(key)) continue;
                outT.Add(a); outT.Add(b); outT.Add(c);
            }
            tris.Clear();
            tris.AddRange(outT);
            v = nvP;
            n = nvN;
        }

        // ================================================================== icons and previews

        /// <summary>Renders the model side-on (from +X, barrel to the right) with a transparent background.</summary>
        public static Texture2D Render(GameObject prefab, Vector3 view, int w, int h, float pad = 0.08f, bool transparent = true, Color? background = null, float roll = 0f)
        {
            const int Layer = 31;
            var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
            go.transform.position = new Vector3(0f, 2000f, 0f);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            var b = RendererBounds(go.transform);
            b.center += go.transform.position;

            var camGo = new GameObject("Weapon Icon Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            view = view.normalized;
            cam.transform.position = b.center + view * (b.extents.magnitude * 4f);
            cam.transform.LookAt(b.center, Vector3.up);
            if (roll != 0f) cam.transform.Rotate(0f, 0f, -roll, Space.Self);   // long guns corner to corner
            // Fit the bounds' corners in view.
            float hx = 0f, hy = 0f;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var lp = cam.transform.InverseTransformPoint(c);
                hx = Mathf.Max(hx, Mathf.Abs(lp.x));
                hy = Mathf.Max(hy, Mathf.Abs(lp.y));
            }
            float aspect = w / (float)h;
            cam.aspect = aspect;
            cam.orthographicSize = Mathf.Max(hy, hx / aspect) * (1f + pad);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = b.extents.magnitude * 10f;

            var key = new GameObject("Weapon Icon Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.6f;
            key.cullingMask = 1 << Layer;
            key.transform.rotation = Quaternion.LookRotation(-view + Vector3.down * 0.9f + Vector3.back * 0.4f);
            var fill = new GameObject("Weapon Icon Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.55f;
            fill.cullingMask = 1 << Layer;
            fill.transform.rotation = Quaternion.LookRotation(-view + Vector3.up * 0.6f + Vector3.forward * 0.8f);
            var oldMode = RenderSettings.ambientMode;
            var oldAmb = RenderSettings.ambientLight;
            var oldProbe = RenderSettings.ambientProbe;
            var oldRefl = RenderSettings.defaultReflectionMode;
            var oldCube = RenderSettings.customReflectionTexture;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
            // URP lights from the ambient probe, which an editor scene may never have computed.
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.42f, 0.44f, 0.48f));
            sh.AddDirectionalLight(Vector3.up, new Color(0.25f, 0.26f, 0.28f), 1f);
            RenderSettings.ambientProbe = sh;
            // Something for the metal to reflect.
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/CyberpunkCity/Generated/CityReflection.cubemap");
            if (cube != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = cube;
            }

            Color[] Shot(Color bg)
            {
                cam.backgroundColor = bg;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 8);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                var px = tex.GetPixels();
                UnityEngine.Object.DestroyImmediate(tex);
                return px;
            }

            Texture2D result;
            try
            {
                var bgc = background ?? new Color(0.55f, 0.6f, 0.65f, 1f);
                if (!transparent)
                {
                    var px = Shot(bgc);
                    result = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    result.SetPixels(px);
                    result.Apply();
                }
                else
                {
                    // Black and white backgrounds: the difference is the coverage.
                    var k = Shot(Color.black);
                    var wh = Shot(Color.white);
                    var px = new Color[k.Length];
                    for (int i = 0; i < px.Length; i++)
                    {
                        float a = 1f - ((wh[i].r - k[i].r) + (wh[i].g - k[i].g) + (wh[i].b - k[i].b)) / 3f;
                        a = Mathf.Clamp01(a);
                        px[i] = a > 0.004f ? new Color(Mathf.Clamp01(k[i].r / a), Mathf.Clamp01(k[i].g / a), Mathf.Clamp01(k[i].b / a), a) : Color.clear;
                    }
                    result = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    result.SetPixels(px);
                    result.Apply();
                }
            }
            finally
            {
                RenderSettings.ambientMode = oldMode;
                RenderSettings.ambientLight = oldAmb;
                RenderSettings.ambientProbe = oldProbe;
                RenderSettings.defaultReflectionMode = oldRefl;
                RenderSettings.customReflectionTexture = oldCube;
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(key.gameObject);
                UnityEngine.Object.DestroyImmediate(fill.gameObject);
                UnityEngine.Object.DestroyImmediate(go);
            }
            return result;
        }

        /// <summary>Renders the icon, adds the dark outline the painted icons have, saves it and imports it as a sprite.</summary>
        static Sprite RenderIcon(GameObject prefab, Vector3 view, float roll, string path)
        {
            const int N = 160;
            var tex = Render(prefab, view, N, N, 0.04f, true, null, roll);
            var px = tex.GetPixels();
            var outPx = new Color[px.Length];
            var ink = new Color(0.02f, 0.03f, 0.05f, 1f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = y * N + x;
                    float near = 0f;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            if (dx * dx + dy * dy > 5) continue;
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                            near = Mathf.Max(near, px[yy * N + xx].a);
                        }
                    var c = px[i];
                    // Outline under the model, model on top.
                    float oa = near * (1f - c.a);
                    float a = c.a + oa;
                    outPx[i] = a > 0f ? new Color((c.r * c.a + ink.r * oa) / a, (c.g * c.a + ink.g * oa) / a, (c.b * c.a + ink.b * oa) / a, a) : Color.clear;
                }
            tex.SetPixels(outPx);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.filterMode = FilterMode.Trilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== items, shop catalog, loadout

        [MenuItem("Tools/Weapons/Build Weapon Items", priority = 2)]
        public static void BuildItems()
        {
            var light = Load("Ammo_LightRounds");
            var heavy = Load("Ammo_HeavyRounds");
            var shells = Load("Ammo_Shells");
            Color cyan = new Color(0.3f, 0.85f, 1f);

            // ---- starter guns (the imported models) and a knife: not very strong, strong enough. The Ranger P9 is no longer
            // handed out or sold (the revolver is the starter pistol); its item stays so old saves that hold one still load.
            var ranger = Weapon("Weapon_RangerPistol", "Ranger P9", ItemRarity.Common, ItemIconShape.Pistol, 1, cyan, w =>
            {
                w.description = "Hunter-issue sidearm. Light, accurate and forgiving. It won't win a war, but it'll get you through your first one.";
                Gun(w, 24f, 4.5f, false, light, 12, 1.3f, 90f, 0.9f, 1.1f, 4f);
                Falloff(w, 25f, 70f, 0.6f);
                Aim(w, SightType.IronSights, 1.2f, 0.16f);
                w.muzzleColor = new Color(0.4f, 0.9f, 1f);
            }, "RangerPistol");
            var bulldog = Weapon("Weapon_BulldogRevolver", "Bulldog .44", ItemRarity.Common, ItemIconShape.Pistol, 1, new Color(1f, 0.62f, 0.22f), w =>
            {
                w.description = "Six heavy rounds and a flip-up reflex window. Slow to reload, hits like a truck.";
                Gun(w, 52f, 1.6f, false, heavy, 6, 2.4f, 110f, 0.7f, 3.0f, 9f);
                Falloff(w, 30f, 90f, 0.65f);
                Aim(w, SightType.IronSights, 1.3f, 0.2f);
                w.muzzleColor = new Color(1f, 0.7f, 0.35f);
            }, "BulldogRevolver");
            var pulse = Weapon("Weapon_PulseCarbine", "HX Pulse Carbine", ItemRarity.Common, ItemIconShape.Rifle, 1, new Color(0.35f, 0.65f, 1f), w =>
            {
                w.description = "Compact automatic. A storm of light rounds at close range; it wanders at a distance.";
                Gun(w, 13f, 9f, true, light, 32, 2.0f, 80f, 1.8f, 0.55f, 3f);
                Falloff(w, 18f, 60f, 0.55f);
                Aim(w, SightType.IronSights, 1.25f, 0.2f);
                w.muzzleColor = new Color(0.4f, 0.7f, 1f);
            }, "PulseCarbine");
            var shark = Weapon("Weapon_SharkRifle", "Shark Longrifle", ItemRarity.Uncommon, ItemIconShape.Marksman, 1, new Color(1f, 0.75f, 0.1f), w =>
            {
                w.description = "Bolt-action longrifle with a 5x scope. One careful shot at a time.";
                Gun(w, 170f, 0.9f, false, heavy, 5, 3.0f, 350f, 3.0f, 4.5f, 14f);   // a big chunk of a same-level boss, never a one-shot
                Aim(w, SightType.Scope, 5f, 0.32f, 0.05f, 0.4f, 0.5f);
                w.muzzleColor = new Color(1f, 0.85f, 0.4f);
            }, "SharkRifle");
            var knife = Weapon("Weapon_CombatKnife", "Combat Knife", ItemRarity.Common, ItemIconShape.Knife, 1, new Color(0.4f, 0.95f, 1f), w =>
            {
                w.description = "A short blade with a charged edge. Quiet, quick, always there.";
                Melee(w, 34f, 2.6f, 2.0f, 6f);
            });

            // ---- the older guns: shop weapons now, unlocked as you level.
            var volt = Retune("Weapon_VoltPistol", 3, w => { Gun(w, 32f, 5f, false, light, 15, 1.2f, 120f, 0.7f, 1.0f, 4f); Falloff(w, 30f, 90f, 0.6f); w.description = "Reliable semi-auto sidearm. Accurate at range, quick to reload."; });
            var smg = Retune("Weapon_StaticSMG", 5, w => { Gun(w, 19f, 12f, true, light, 30, 1.8f, 80f, 1.6f, 0.6f, 3f); Falloff(w, 20f, 65f, 0.55f); });
            var breacher = Retune("Weapon_BreacherShotgun", 7, w => { Gun(w, 16f, 1.3f, false, shells, 6, 2.4f, 40f, 5f, 3.5f, 6f); w.pellets = 8; Falloff(w, 8f, 28f, 0.25f); });
            var mono = Retune("Weapon_MonoBlade", 8, w => Melee(w, 80f, 2.2f, 2.6f, 10f));
            var ion = Retune("Weapon_IonCarbine", 10, w => { Gun(w, 33f, 9.5f, true, heavy, 30, 2.0f, 140f, 1.2f, 0.75f, 4f); Falloff(w, 45f, 120f, 0.7f); });
            var dmr = Retune("Weapon_LongshotDMR", 14, w => Gun(w, 150f, 1.6f, false, heavy, 10, 2.6f, 400f, 2.2f, 3.0f, 12f));

            // ---- gun-shop weapons: stronger the higher their level, the ones you want for the late bosses.
            var wasp = Weapon("Weapon_WaspMachinePistol", "Wasp MP-30", ItemRarity.Uncommon, ItemIconShape.MachinePistol, 6, new Color(0.75f, 1f, 0.2f), w =>
            {
                w.description = "Machine pistol with a 30-round stick. Empties fast, hits everything in the room.";
                Gun(w, 18f, 14f, true, light, 30, 1.6f, 60f, 2.2f, 0.5f, 3f);
                Falloff(w, 15f, 50f, 0.5f);
                Aim(w, SightType.IronSights, 1.2f, 0.15f);
                w.muzzleColor = new Color(0.8f, 1f, 0.4f);
            });
            var judge = Weapon("Weapon_JudgeHandCannon", "Judge .50 Hand Cannon", ItemRarity.Rare, ItemIconShape.HandCannon, 12, new Color(1f, 0.35f, 0.2f), w =>
            {
                w.description = "Fifty-calibre semi-auto with a compensator and a red dot. Seven rounds of verdict.";
                Gun(w, 110f, 2.2f, false, heavy, 7, 1.9f, 140f, 1.0f, 4.0f, 14f);
                Falloff(w, 35f, 110f, 0.65f);
                Aim(w, SightType.RedDot, 1.35f, 0.2f);
                w.muzzleColor = new Color(1f, 0.5f, 0.25f);
            });
            var warden = Weapon("Weapon_WardenAR", "Warden AR-9", ItemRarity.Rare, ItemIconShape.AssaultRifle, 16, new Color(0.2f, 1f, 0.8f), w =>
            {
                w.description = "Full-auto rifle on heavy rounds with a holo sight. The Slums' favourite argument.";
                Gun(w, 47f, 10f, true, heavy, 36, 2.1f, 160f, 1.1f, 0.85f, 5f);
                Falloff(w, 55f, 140f, 0.7f);
                Aim(w, SightType.Holographic, 1.45f, 0.22f);
                w.muzzleColor = new Color(0.4f, 1f, 0.85f);
            });
            var ravager = Weapon("Weapon_RavagerShotgun", "Ravager AS-12", ItemRarity.Epic, ItemIconShape.AutoShotgun, 18, new Color(1f, 0.55f, 0.1f), w =>
            {
                w.description = "Drum-fed auto shotgun: twenty shells, as fast as you can pull. Clears a boss's escort in a heartbeat.";
                Gun(w, 17f, 3.5f, false, shells, 20, 3.0f, 45f, 4.2f, 2.6f, 8f);
                Falloff(w, 10f, 32f, 0.25f);
                w.pellets = 10;
                Aim(w, SightType.RedDot, 1.3f, 0.24f);
                w.muzzleColor = new Color(1f, 0.6f, 0.25f);
            });
            var arbiter = Weapon("Weapon_ArbiterBR", "Arbiter BR-7", ItemRarity.Epic, ItemIconShape.BattleRifle, 20, new Color(0.6f, 1f, 0.3f), w =>
            {
                w.description = "Heavy battle rifle with a 2.5x scope. Hard-hitting, accurate, made for long Slums streets.";
                Gun(w, 92f, 4.5f, false, heavy, 20, 2.4f, 300f, 0.6f, 2.0f, 10f);
                Falloff(w, 100f, 260f, 0.8f);
                Aim(w, SightType.Scope, 2.5f, 0.26f, 0.12f, 0.5f, 0.55f);
                w.muzzleColor = new Color(0.7f, 1f, 0.45f);
            });
            var siege = Weapon("Weapon_SiegeLMG", "Siege LMG", ItemRarity.Epic, ItemIconShape.LMG, 23, new Color(1f, 0.25f, 0.3f), w =>
            {
                w.description = "A hundred heavy rounds without a reload. Slow to aim, impossible to ignore. Bosses hate it.";
                Gun(w, 53f, 11f, true, heavy, 100, 4.6f, 180f, 1.6f, 0.9f, 6f);
                Falloff(w, 60f, 160f, 0.7f);
                Aim(w, SightType.Holographic, 1.4f, 0.34f, 0.3f, 0.6f, 0.45f);
                w.muzzleColor = new Color(1f, 0.4f, 0.35f);
            });
            var lancer = Weapon("Weapon_LancerRailgun", "Lancer Railgun", ItemRarity.Legendary, ItemIconShape.Railgun, 26, new Color(0.4f, 0.75f, 1f), w =>
            {
                w.description = "Magnetic coil railgun. Four shots a charge, each one punches through armour like paper. Built for the Rich district's worst.";
                Gun(w, 620f, 0.7f, false, heavy, 4, 3.4f, 600f, 2.5f, 5.5f, 40f);
                Aim(w, SightType.Scope, 6f, 0.36f, 0.05f, 0.4f, 0.45f);
                w.muzzleColor = new Color(0.6f, 0.9f, 1f);
                w.reticleColor = new Color(0.3f, 0.8f, 1f);
            });
            var helix = Weapon("Weapon_HelixPlasmaRifle", "Helix Plasma Rifle", ItemRarity.Legendary, ItemIconShape.PlasmaRifle, 29, new Color(1f, 0.3f, 0.9f), w =>
            {
                w.description = "Military plasma rifle that HSC swears doesn't exist. Full-auto bolts of superheated gas: the last gun you'll need.";
                Gun(w, 80f, 9f, true, heavy, 40, 2.2f, 200f, 0.9f, 0.7f, 8f);
                Falloff(w, 70f, 180f, 0.75f);
                Aim(w, SightType.Holographic, 1.45f, 0.22f);
                w.muzzleColor = new Color(1f, 0.4f, 1f);
                w.reticleColor = new Color(1f, 0.3f, 0.9f);
            });

            // ---- higher-tier meds and gear.
            var medStim = Load("Consumable_MedStim");
            var trauma = Load("Consumable_TraumaKit");
            var nano = Item<ConsumableDefinition>("Consumable_NanoStim", "Nano-Stim", ItemRarity.Rare, ItemIconShape.Stim, 10, new Color(0.3f, 0.75f, 1f), c =>
            {
                c.description = "Military nanite stim. Restores two health quarters, fast.";
                c.healAmount = 50f;
                c.useTime = 0.6f;
                c.maxStack = 10;
            });
            var medkit = Item<ConsumableDefinition>("Consumable_CombatMedkit", "Combat Medkit", ItemRarity.Epic, ItemIconShape.Medkit, 20, new Color(1f, 0.5f, 0.2f), c =>
            {
                c.description = "Auto-suturing trauma case. Restores all four quarters in half the time of a trauma kit.";
                c.healAmount = 100f;
                c.useTime = 1.2f;
                c.maxStack = 5;
            });
            var sling = Load("Backpack_SlingBag");
            var tactical = Load("Backpack_TacticalPack");
            var cargo = Load("Backpack_CargoHauler");
            var mule = Item<BackpackDefinition>("Backpack_MuleRig", "Mule Rig", ItemRarity.Legendary, ItemIconShape.Backpack, 20, new Color(0.7f, 0.4f, 1f), bp =>
            {
                bp.description = "Exoframe load carrier. More room than anything else on the market.";
                bp.capacity = 24;
            });

            // ---- the shop catalog: every gun shop / store picks from this by kind and zone (ShopDirectory).
            var cat = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<ShopCatalog>();
                AssetDatabase.CreateAsset(cat, CatalogPath);
            }
            var keepTrinkets = new List<ShopCatalog.Entry>();
            foreach (var e in cat.entries)
                if (e?.item != null && ShopCatalog.Tab(e.item) == ShopCatalog.ShopTab.Trinkets) keepTrinkets.Add(e);
            var beer = Load("Misc_CaseOfBeer");
            cat.entries.Clear();
            void Add(ItemDefinition item, int amount, long price, int level = 0)
            {
                if (item != null) cat.entries.Add(new ShopCatalog.Entry { item = item, amount = amount, price = price, requiredLevel = level });
            }
            Add(light, 30, 45); Add(light, 120, 160);
            Add(shells, 12, 40); Add(shells, 40, 110);
            Add(heavy, 20, 90); Add(heavy, 60, 240);
            Add(medStim, 1, 75); Add(medStim, 5, 340); Add(trauma, 1, 250);
            Add(nano, 1, 1200); Add(medkit, 1, 4000);
            // Weapons by level.
            Add(knife, 1, 300); Add(bulldog, 1, 1500); Add(pulse, 1, 2200); Add(shark, 1, 3000);
            Add(volt, 1, 5500); Add(smg, 1, 18000); Add(wasp, 1, 24000); Add(breacher, 1, 32000); Add(mono, 1, 40000);
            Add(ion, 1, 65000); Add(judge, 1, 95000); Add(dmr, 1, 140000); Add(warden, 1, 230000); Add(ravager, 1, 320000);
            Add(arbiter, 1, 420000); Add(siege, 1, 750000); Add(lancer, 1, 1400000); Add(helix, 1, 2000000);
            // Gear.
            Add(sling, 1, 600); Add(tactical, 1, 2400, 5); Add(cargo, 1, 30000, 12); Add(mule, 1, 120000);
            // Trinkets: unlocked through the early levels.
            var trinketLevels = new Dictionary<string, (int level, long price)>
            {
                ["Trinket_RunnersKeychain"] = (2, 2500), ["Trinket_LuckyDice"] = (3, 3000), ["Trinket_BrassKnuckleCharm"] = (4, 4000),
                ["Trinket_WindUpMouse"] = (5, 5000), ["Trinket_HeartbeatLocket"] = (7, 12000), ["Trinket_KevlarPatch"] = (9, 15000),
                ["Trinket_HagglersCoin"] = (10, 20000),
            };
            keepTrinkets.Sort((a, b) => Level(a).CompareTo(Level(b)));
            int Level(ShopCatalog.Entry e) => trinketLevels.TryGetValue(e.item.name, out var v) ? v.level : 0;
            foreach (var e in keepTrinkets)
            {
                if (trinketLevels.TryGetValue(e.item.name, out var v)) Add(e.item, e.amount, v.price, v.level);
                else Add(e.item, e.amount, e.price, e.requiredLevel);
            }
            Add(beer, 1, 35);
            EditorUtility.SetDirty(cat);

            // ---- starting loadout: the revolver (the only starter pistol), carbine, rifle and knife (stowed in the apartment gun locker by the story).
            var lo = AssetDatabase.LoadAssetAtPath<InventoryLoadout>(LoadoutPath);
            if (lo != null)
            {
                lo.hotbar.Clear();
                lo.hotbar.Add(new InventoryLoadout.Entry(bulldog, 1));
                lo.hotbar.Add(new InventoryLoadout.Entry(pulse, 1));
                lo.hotbar.Add(new InventoryLoadout.Entry(shark, 1));
                lo.hotbar.Add(new InventoryLoadout.Entry(knife, 1));
                lo.hotbar.Add(new InventoryLoadout.Entry(medStim, 3));
                lo.hotbar.Add(new InventoryLoadout.Entry(trauma, 1));
                lo.main.Clear();
                lo.main.Add(new InventoryLoadout.Entry(light, 120));
                lo.main.Add(new InventoryLoadout.Entry(light, 45));
                lo.main.Add(new InventoryLoadout.Entry(heavy, 40));
                lo.main.Add(new InventoryLoadout.Entry(Load("Material_Scrap"), 23));
                lo.main.Add(new InventoryLoadout.Entry(Load("Misc_DataShard"), 2));
                lo.main.Add(new InventoryLoadout.Entry(sling, 1));
                lo.backpacks.Clear();
                var pack = new InventoryLoadout.EquippedBackpack { backpack = tactical as BackpackDefinition };
                pack.contents.Add(new InventoryLoadout.Entry(medStim, 2));
                pack.contents.Add(new InventoryLoadout.Entry(heavy, 20));
                pack.contents.Add(new InventoryLoadout.Entry(Load("Misc_DataShard"), 3));
                pack.contents.Add(new InventoryLoadout.Entry(Load("Material_Scrap"), 12));
                lo.backpacks.Add(pack);
                EditorUtility.SetDirty(lo);
            }

            AssetDatabase.SaveAssets();
            // Saved inventories find items by name through this list.
            try { GameMenu.EditorTools.SaveItemCatalogBuilder.Refresh(); } catch (Exception e) { Debug.LogWarning("[Weapons] Save item catalog: " + e.Message); }
            Debug.Log($"[Weapons] Items built: {cat.entries.Count} catalog entries.");
        }

        static ItemDefinition Load(string name) => AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemDir + "/" + name + ".asset");

        static T Item<T>(string file, string display, ItemRarity rarity, ItemIconShape shape, int level, Color tint, Action<T> set) where T : ItemDefinition
        {
            string path = ItemDir + "/" + file + ".asset";
            var it = AssetDatabase.LoadAssetAtPath<T>(path);
            if (it == null)
            {
                it = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(it, path);
            }
            it.displayName = display;
            it.rarity = rarity;
            it.iconShape = shape;
            it.iconTint = tint;
            it.requiredLevel = level;
            set(it);
            it.category = it.Category;
            if (it is BackpackDefinition) it.maxStack = 1;
            EditorUtility.SetDirty(it);
            return it;
        }

        /// <summary>A weapon asset (made if missing) with its stats; <paramref name="model"/> = one of the built prefabs (and its icon).</summary>
        static WeaponDefinition Weapon(string file, string display, ItemRarity rarity, ItemIconShape shape, int level, Color tint, Action<WeaponDefinition> set, string model = null)
        {
            return Item<WeaponDefinition>(file, display, rarity, shape, level, tint, w =>
            {
                w.maxStack = 1;
                w.category = ItemCategory.Weapon;
                set(w);
                if (model != null)
                {
                    w.model = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + model + ".prefab");
                    var icon = AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "/" + model + ".png");
                    if (icon != null) w.icon = icon;
                    if (w.model == null) Debug.LogWarning("[Weapons] " + file + ": model prefab missing, run Build Weapon Models first.");
                }
            });
        }

        static WeaponDefinition Retune(string file, int level, Action<WeaponDefinition> set)
        {
            var w = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ItemDir + "/" + file + ".asset");
            if (w == null) { Debug.LogWarning("[Weapons] Missing " + file); return null; }
            w.requiredLevel = level;
            set(w);
            EditorUtility.SetDirty(w);
            return w;
        }

        static void Gun(WeaponDefinition w, float damage, float rate, bool auto, ItemDefinition ammo, int mag, float reload, float range, float spread, float recoil, float force)
        {
            w.melee = false;
            w.damage = damage;
            w.fireRate = rate;
            w.automatic = auto;
            w.pellets = 1;
            w.ammo = ammo;
            w.magazineSize = mag;
            w.reloadTime = reload;
            w.range = range;
            w.spread = spread;
            w.recoil = recoil;
            w.impactForce = force;
            w.canAim = true;
            w.falloffStart = 0f; w.falloffEnd = 0f; w.falloffMinDamage = 1f;   // none unless Falloff() says so
        }

        /// <summary>Full damage out to <paramref name="start"/> metres, easing down to <paramref name="min"/> of it at <paramref name="end"/>.</summary>
        static void Falloff(WeaponDefinition w, float start, float end, float min)
        {
            w.falloffStart = start;
            w.falloffEnd = end;
            w.falloffMinDamage = min;
        }

        static void Melee(WeaponDefinition w, float damage, float rate, float reach, float force)
        {
            w.melee = true;
            w.damage = damage;
            w.fireRate = rate;
            w.range = reach;
            w.impactForce = force;
            w.automatic = false;
            w.pellets = 1;
            w.canAim = false;
            w.ammo = null;
            w.magazineSize = 0;
        }

        static void Aim(WeaponDefinition w, SightType sight, float zoom, float time, float spread = 0.25f, float recoil = 0.6f, float move = 0.65f)
        {
            w.sight = sight;
            w.aimZoom = zoom;
            w.aimTime = time;
            w.aimSpread = spread;
            w.aimRecoil = recoil;
            w.aimMoveSpeed = move;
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
