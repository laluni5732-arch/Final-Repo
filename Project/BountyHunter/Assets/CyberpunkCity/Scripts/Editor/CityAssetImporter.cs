using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Imports CC0 assets downloaded from ambientCG (PBR materials) and Poly Haven (models) into
    /// Assets/CyberpunkCity/ThirdParty, builds URP materials/prefabs, fills the CityPropLibrary and upgrades the
    /// city's facade and car-paint materials. Also turns on SSAO and better shadows for the PC renderer.
    /// </summary>
    public static class CityAssetImporter
    {
        public const string ThirdParty = CyberpunkCityMenu.Root + "/ThirdParty";
        public const string PropLibraryPath = CyberpunkCityMenu.Generated + "/CityPropLibrary.asset";

        static readonly (string field, string id, bool wet, float metallicOverride)[] MaterialMap =
        {
            ("asphalt", "Asphalt033", false, -1), ("pavers", "PavingStones128", true, -1), ("concreteSmooth", "Concrete034", false, -1),
            ("concreteDark", "Concrete036", false, -1), ("gravel", "Concrete049", false, -1), ("metalPanels", "MetalPlates017A", false, -1),
            ("blackMetal", "Metal027", false, -1), ("corrugated", "CorrugatedSteel009", false, -1), ("tilesDark", "Tiles140", false, -1),
            ("tilesBath", "Tiles139", false, -1), ("woodFloor", "WoodFloor064", false, -1), ("plasterWhite", "PaintedPlaster017", false, -1),
            ("plasterOld", "Plaster007", false, -1), ("leather", "Leather026", false, -1), ("carpet", "Carpet012", false, -1),
            ("rug", "Fabric026", false, -1), ("rubber", "Rubber004", false, -1), ("diamondPlate", "DiamondPlate008A", false, -1),
            ("rustyMetal", "Metal064", false, -1), ("marble", "Marble012", false, -1), ("tilesWhite", "Tiles036", false, -1),
            ("tilesTerrazzo", "Tiles043", false, -1), ("upholstery", "Fabric083", false, -1), ("lightWood", "Wood095", false, -1),
            ("brickRed", "Bricks101", false, -1), ("brickPale", "Bricks103", false, -1), ("brickDark", "Bricks058", false, -1),
            ("concreteBoard", "Concrete028", false, -1), ("concretePrecast", "Concrete042A", false, -1), ("paversSlab", "PavingStones136", false, -1),
        };

        static readonly (string field, string id)[] ModelMap =
        {
            ("armchair", "modern_arm_chair_01"), ("coffeeTable", "modern_coffee_table_01"), ("sideTable", "side_table_01"),
            ("shelves", "steel_frame_shelves_01"), ("plantSmall", "potted_plant_04"), ("plantLarge", "potted_plant_02"),
            ("deskLamp", "desk_lamp_arm_01"), ("ceilingFan", "ceiling_fan"), ("bedFrame", "old_bed_frame"), ("barStool", "bar_chair_round_01"),
            ("stove", "electric_stove"), ("laptop", "classic_laptop"), ("gameConsole", "gaming_console"), ("boombox", "boombox"),
            ("wallClock", "wall_clock"), ("ottoman", "Ottoman_01"), ("hangingLamp", "hanging_industrial_lamp"),
            ("fluorescentLight", "mounted_fluorescent_lights"), ("securityCamera", "security_camera_01"), ("trashCan", "metal_trash_can"),
            ("utilityBox1", "utility_box_01"), ("utilityBox2", "utility_box_02"), ("manhole", "water_manhole_cover"),
            ("acUnit", "exterior_aircon_unit"), ("rollerShutterDoor", "rollershutter_door"), ("rollerShutterWindow", "rollershutter_window_01"),
            ("barrelStove", "barrel_stove"), ("securityLight", "security_light"), ("barrel", "Barrel_02"),
            ("streetSeating", "modular_street_seating"), ("tyre", "old_tyre"), ("coveredCar", "covered_car"), ("hydrant", "fire_hydrant"),
            ("throwPillows", "throw_pillows_01"), ("sideboard", "modern_wooden_cabinet"), ("dresser", "drawer_cabinet"),
            ("nightstand", "ClassicNightstand_01"), ("pictureFrame1", "hanging_picture_frame_01"), ("pictureFrame2", "hanging_picture_frame_02"),
            ("standingFrame", "standing_picture_frame_01"), ("pendantLamp", "modern_ceiling_lamp_01"), ("bookshelf", "wooden_bookshelf_worn"),
            ("books", "book_encyclopedia_set_01"), ("trashBag", "trashbag"), ("streetLamp", "street_lamp_02"),
        };

        [MenuItem("Tools/Cyberpunk City/Import Realistic Assets...", priority = 21)]
        static void ImportMenu()
        {
            string dir = EditorUtility.OpenFolderPanel("Folder with 'ambientcg' and 'polyhaven' downloads", "", "");
            if (string.IsNullOrEmpty(dir)) return;
            Import(dir);
            EditorUtility.DisplayDialog("Cyberpunk City", "Realistic assets imported. Open city scenes have been rebuilt.", "OK");
        }

        /// <summary>Batch entry point: reads the download folder from the CITY_CC0_DIR environment variable.</summary>
        public static void ImportFromEnvironment()
        {
            string dir = Environment.GetEnvironmentVariable("CITY_CC0_DIR");
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) throw new DirectoryNotFoundException("Set CITY_CC0_DIR to the download folder.");
            string only = Environment.GetEnvironmentVariable("CITY_IMPORT_ONLY");
            Import(dir, string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(',')));
        }

        public static void Import(string sourceDir, HashSet<string> only = null)
        {
            var lib = CyberpunkCityMenu.EnsureLibrary(2077);
            var props = AssetDatabase.LoadAssetAtPath<CityPropLibrary>(PropLibraryPath);
            if (props == null)
            {
                props = ScriptableObject.CreateInstance<CityPropLibrary>();
                CyberpunkCityMenu.EnsureFolder(CyberpunkCityMenu.Generated);
                AssetDatabase.CreateAsset(props, PropLibraryPath);
            }
            var so = new SerializedObject(props);
            try
            {
                int i = 0;
                foreach (var (field, id, wet, metal) in MaterialMap)
                {
                    if (only != null && !only.Contains(id)) continue;
                    EditorUtility.DisplayProgressBar("Cyberpunk City", "Material " + id, i++ / (float)MaterialMap.Length * 0.4f);
                    var src = Path.Combine(sourceDir, "ambientcg", id);
                    if (!Directory.Exists(src)) { Debug.LogWarning("[Cyberpunk City] Missing ambientCG set " + id); continue; }
                    var mat = ImportAmbientCg(src, id, wet);
                    if (mat != null) so.FindProperty(field).objectReferenceValue = mat;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                CreateBasicMaterials(props);
                so.Update();

                i = 0;
                foreach (var (field, id) in ModelMap)
                {
                    if (only != null && !only.Contains(id)) continue;
                    EditorUtility.DisplayProgressBar("Cyberpunk City", "Model " + id, 0.4f + i++ / (float)ModelMap.Length * 0.5f);
                    var src = Path.Combine(sourceDir, "polyhaven", id);
                    if (!Directory.Exists(src)) { Debug.LogWarning("[Cyberpunk City] Missing Poly Haven model " + id); continue; }
                    var prefab = ImportPolyHaven(src, id);
                    if (prefab != null) so.FindProperty(field).objectReferenceValue = prefab;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(props);

                EditorUtility.DisplayProgressBar("Cyberpunk City", "Upgrading facades and car paint", 0.92f);
                lib.props = props;
                UpgradeFacades(lib, props);
                CityHDLook.Apply(lib, props);
                UpgradeCarPaint(lib);
                EditorUtility.SetDirty(lib);
                ConfigureRenderer();
                WriteCredits();
                AssetDatabase.SaveAssets();
            }
            finally { EditorUtility.ClearProgressBar(); }

            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
                if (gen.isActiveAndEnabled) { if (gen.library == null) gen.library = lib; gen.Generate(); }
        }

        // =====================================================================================
        //  ambientCG
        // =====================================================================================

        static Material ImportAmbientCg(string src, string id, bool wet)
        {
            string dst = $"{ThirdParty}/ambientCG/{id}";
            CyberpunkCityMenu.EnsureFolder(dst);
            string Find(string suffix) => Directory.GetFiles(src, "*_" + suffix + ".jpg").FirstOrDefault();
            var color = Find("Color"); var normal = Find("NormalGL"); var rough = Find("Roughness");
            var ao = Find("AmbientOcclusion"); var metal = Find("Metalness");
            if (color == null) return null;

            Texture2D colTex = Load(color), roughTex = rough != null ? Load(rough) : null;
            Texture2D aoTex = ao != null ? Load(ao) : null, metalTex = metal != null ? Load(metal) : null;
            int w = colTex.width, h = colTex.height;
            float[] puddle = wet ? PuddleMask(w, h, id.GetHashCode()) : null;

            // Albedo (darkened where wet)
            if (wet)
            {
                var px = colTex.GetPixels32();
                for (int k = 0; k < px.Length; k++)
                {
                    float d = Mathf.Lerp(1f, 0.72f, puddle[k]);
                    px[k] = new Color32((byte)(px[k].r * d), (byte)(px[k].g * d), (byte)(px[k].b * d), 255);
                }
                colTex.SetPixels32(px);
            }
            string colPath = $"{dst}/{id}_Color.jpg";
            File.WriteAllBytes(colPath, colTex.EncodeToJPG(92));

            string norPath = null;
            if (normal != null) { norPath = $"{dst}/{id}_Normal.jpg"; File.Copy(normal, norPath, true); }

            // Mask: R metallic, G occlusion, A smoothness (wet puddles are glossy)
            int mw = Mathf.Min(w, 1024), mh = Mathf.Min(h, 1024);
            var mask = new Texture2D(mw, mh, TextureFormat.RGBA32, false, true);
            var mpx = new Color32[mw * mh];
            Color32[] rp = roughTex != null ? Resample(roughTex, mw, mh) : null, ap = aoTex != null ? Resample(aoTex, mw, mh) : null;
            Color32[] mp = metalTex != null ? Resample(metalTex, mw, mh) : null;
            float[] pud = wet ? Resample(puddle, w, h, mw, mh) : null;
            for (int k = 0; k < mpx.Length; k++)
            {
                float r = rp != null ? rp[k].r / 255f : 0.6f;
                float s = 1f - r;
                if (wet) s = Mathf.Lerp(s * 0.85f, 0.94f, pud[k]);
                mpx[k] = new Color32(mp != null ? mp[k].r : (byte)0, ap != null ? ap[k].r : (byte)255, 0, (byte)(Mathf.Clamp01(s) * 255));
            }
            mask.SetPixels32(mpx);
            string maskPath = $"{dst}/{id}_Mask.png";
            File.WriteAllBytes(maskPath, mask.EncodeToPNG());
            Object.DestroyImmediate(mask); Object.DestroyImmediate(colTex);
            if (roughTex) Object.DestroyImmediate(roughTex); if (aoTex) Object.DestroyImmediate(aoTex); if (metalTex) Object.DestroyImmediate(metalTex);

            AssetDatabase.ImportAsset(colPath); AssetDatabase.ImportAsset(maskPath);
            if (norPath != null) AssetDatabase.ImportAsset(norPath);
            ConfigureTexture(colPath, TextureKind.Color, 2048);
            ConfigureTexture(maskPath, TextureKind.Linear, 1024);
            if (norPath != null) ConfigureTexture(norPath, TextureKind.Normal, 2048);

            return SaveMaterial($"{dst}/{id}.mat", MakeLit(id,
                AssetDatabase.LoadAssetAtPath<Texture2D>(colPath),
                norPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(norPath) : null,
                AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath), false));
        }

        /// <summary>Tileable low-frequency puddle mask (0 = dry, 1 = water).</summary>
        static float[] PuddleMask(int w, int h, int seed)
        {
            var m = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w, v = (float)y / h;
                    float n = 0f, amp = 0.5f, norm = 0f;
                    for (int o = 0; o < 4; o++)
                    {
                        int period = 2 << o;
                        n += ValueNoise(u * period, v * period, period, seed + o * 13) * amp;
                        norm += amp; amp *= 0.5f;
                    }
                    n /= norm;
                    float grain = ValueNoise(u * 96f, v * 96f, 96, seed + 77) * 0.08f;
                    m[y * w + x] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.76f, n + grain)) * 0.85f;
                }
            return m;
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float H(int a, int b)
            {
                a = ((a % period) + period) % period; b = ((b % period) + period) % period;
                unchecked { uint k = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041); k = (k ^ (k >> 13)) * 1274126177u; return ((k ^ (k >> 16)) & 0xFFFF) / 65535f; }
            }
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        // =====================================================================================
        //  Poly Haven
        // =====================================================================================

        static readonly Regex MapName = new Regex(@"^(?<key>.+?)_(?<map>diff|nor_gl|rough|metal|ao|arm|opacity|spec|translucent|bump|disp|alpha)_1k\.(png|jpg)$", RegexOptions.IgnoreCase);

        static GameObject ImportPolyHaven(string src, string id)
        {
            string dst = $"{ThirdParty}/PolyHaven/{id}";
            CyberpunkCityMenu.EnsureFolder(dst + "/Textures");
            string fbxSrc = Path.Combine(src, id + ".fbx");
            if (!File.Exists(fbxSrc)) return null;

            // Group texture maps into material sets.
            var sets = new Dictionary<string, Dictionary<string, string>>();
            var texDir = Path.Combine(src, "textures");
            if (Directory.Exists(texDir))
                foreach (var f in Directory.GetFiles(texDir))
                {
                    var m = MapName.Match(Path.GetFileName(f));
                    if (!m.Success) continue;
                    string key = m.Groups["key"].Value, map = m.Groups["map"].Value.ToLowerInvariant();
                    if (!sets.TryGetValue(key, out var d)) sets[key] = d = new Dictionary<string, string>();
                    d[map] = f;
                }

            var materials = new Dictionary<string, Material>();
            foreach (var kv in sets)
            {
                var mat = BuildPolyHavenMaterial(dst, kv.Key, kv.Value);
                if (mat != null) materials[kv.Key] = mat;
            }

            string fbxDst = $"{dst}/{id}.fbx";
            File.Copy(fbxSrc, fbxDst, true);
            AssetDatabase.ImportAsset(fbxDst, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(fbxDst) is ModelImporter mi)
            {
                mi.bakeAxisConversion = true;
                mi.importCameras = false;
                mi.importLights = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                // Scanned models are very dense (a fire hydrant is ~20k triangles): let Unity build Mesh LODs so
                // distant copies draw a fraction of that.
                mi.generateMeshLods = true;
                mi.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxDst);
            if (model == null) return null;

            var inst = (GameObject)Object.Instantiate(model);
            inst.name = id;
            try
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var shared = r.sharedMaterials;
                    for (int s = 0; s < shared.Length; s++)
                        shared[s] = PickMaterial(shared[s] != null ? shared[s].name : "", materials, id) ?? shared[s];
                    r.sharedMaterials = shared;
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                var bounds = new Bounds(inst.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                var col = inst.AddComponent<BoxCollider>();
                var ls = inst.transform.lossyScale;
                col.center = inst.transform.InverseTransformPoint(bounds.center);
                col.size = new Vector3(bounds.size.x / Mathf.Abs(ls.x), bounds.size.y / Mathf.Abs(ls.y), bounds.size.z / Mathf.Abs(ls.z));
                Debug.Log($"[Cyberpunk City] Imported {id}: size {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2} m, materials {materials.Count}");
                var prefab = PrefabUtility.SaveAsPrefabAsset(inst, $"{dst}/{id}.prefab");
                return prefab;
            }
            finally { Object.DestroyImmediate(inst); }
        }

        static Material PickMaterial(string slotName, Dictionary<string, Material> mats, string id)
        {
            if (mats.Count == 0) return null;
            string n = slotName.Replace(" (Instance)", "").ToLowerInvariant();
            // An exact name wins (the frame's key is the whole model id, which used to beat "..._artwork").
            foreach (var kv in mats)
                if (kv.Key.ToLowerInvariant() == n) return kv.Value;
            // Glass panes have no textures of their own: lamp glass glows (frosted), other glass is see-through.
            if (n.EndsWith("_glass") || n == "glass")
            {
                string idl = id.ToLowerInvariant();
                if (idl.Contains("lamp") || idl.Contains("light")) return LampGlass();
                var glass = AssetDatabase.LoadAssetAtPath<Material>($"{ThirdParty}/Shared/WindowGlass.mat");
                if (glass != null) return glass;
            }
            Material best = null; int bestLen = -1;
            foreach (var kv in mats)
            {
                string k = kv.Key.ToLowerInvariant();
                string shortKey = k.StartsWith(id.ToLowerInvariant() + "_") ? k.Substring(id.Length + 1) : k;
                if (n == k || n == shortKey || n.EndsWith(shortKey) || k.EndsWith(n) || n.Contains(shortKey))
                    if (shortKey.Length > bestLen) { best = kv.Value; bestLen = shortKey.Length; }
            }
            return best ?? mats.Values.First();
        }

        /// <summary>Frosted, softly lit glass for light fittings (tubes, globes, lamp covers).</summary>
        static Material LampGlass()
        {
            string path = $"{ThirdParty}/Shared/LampGlass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            CyberpunkCityMenu.EnsureFolder($"{ThirdParty}/Shared");
            m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = "LampGlass", enableInstancing = true };
            m.SetColor("_BaseColor", new Color(0.97f, 0.96f, 0.93f));
            m.SetFloat("_Smoothness", 0.55f);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.86f) * 2.2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>
        /// Re-picks the material of every slot of the imported Poly Haven prefabs from the model's own slot names
        /// (fixes pictures whose artwork and glass slots had been given the frame's material).
        /// </summary>
        [MenuItem("Tools/Cyberpunk City/Repair Model Materials", priority = 24)]
        public static void RepairModelMaterials()
        {
            int fixedSlots = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { ThirdParty + "/PolyHaven" }))
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                string dir = Path.GetDirectoryName(prefabPath).Replace(Path.DirectorySeparatorChar, '/');
                string id = Path.GetFileNameWithoutExtension(prefabPath);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{id}.fbx");
                if (model == null) continue;
                var mats = new Dictionary<string, Material>();
                foreach (var mg in AssetDatabase.FindAssets("t:Material", new[] { dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(mg));
                    string mp = AssetDatabase.GetAssetPath(m);
                    // Only the built .mat files (not the untextured materials embedded in the .fbx).
                    if (m != null && mp.EndsWith(".mat") && Path.GetDirectoryName(mp).Replace(Path.DirectorySeparatorChar, '/') == dir) mats[m.name] = m;
                }
                if (mats.Count == 0) continue;
                // Slot names straight from the FBX, by renderer path.
                var slotNames = new Dictionary<string, string[]>();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    slotNames[AnimationUtility.CalculateTransformPath(r.transform, model.transform)] = System.Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "");
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                bool changed = false;
                try
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!slotNames.TryGetValue(AnimationUtility.CalculateTransformPath(r.transform, root.transform), out var names)) continue;
                        var shared = r.sharedMaterials;
                        for (int s = 0; s < shared.Length && s < names.Length; s++)
                        {
                            var pick = PickMaterial(names[s], mats, id);
                            if (pick != null && pick != shared[s])
                            {
                                Debug.Log($"[Cyberpunk City] {id}: slot '{names[s]}' {(shared[s] != null ? shared[s].name : "none")} -> {pick.name}");
                                shared[s] = pick; changed = true; fixedSlots++;
                            }
                        }
                        r.sharedMaterials = shared;
                    }
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cyberpunk City] Repaired {fixedSlots} model material slots.");
        }

        static Material BuildPolyHavenMaterial(string dst, string key, Dictionary<string, string> maps)
        {
            if (!maps.TryGetValue("diff", out var diff)) return null;
            string texDst = dst + "/Textures";
            var col = Load(diff);
            bool cutout = maps.TryGetValue("opacity", out var opacity) || maps.TryGetValue("alpha", out opacity);
            string colPath;
            if (cutout)
            {
                var op = Load(opacity);
                var px = col.GetPixels32(); var oa = Resample(op, col.width, col.height);
                for (int k = 0; k < px.Length; k++) px[k].a = oa[k].r;
                col.SetPixels32(px);
                colPath = $"{texDst}/{key}_Color.png";
                File.WriteAllBytes(colPath, col.EncodeToPNG());
                Object.DestroyImmediate(op);
            }
            else
            {
                colPath = $"{texDst}/{key}_Color.jpg";
                File.WriteAllBytes(colPath, col.EncodeToJPG(90));
            }
            int w = col.width, h = col.height;
            Object.DestroyImmediate(col);

            string norPath = null;
            if (maps.TryGetValue("nor_gl", out var nor))
            {
                var nt = Load(nor);
                norPath = $"{texDst}/{key}_Normal.jpg";
                File.WriteAllBytes(norPath, nt.EncodeToJPG(95));
                Object.DestroyImmediate(nt);
            }

            // Packed mask at half resolution: R metallic, G AO, A smoothness.
            int mw = Mathf.Max(64, w / 2), mh = Mathf.Max(64, h / 2);
            Color32[] rp = null, mp = null, ap = null;
            if (maps.TryGetValue("arm", out var arm))
            {
                var t = Load(arm); var px = Resample(t, mw, mh); Object.DestroyImmediate(t);
                ap = px.Select(c => new Color32(c.r, c.r, c.r, 255)).ToArray();
                rp = px.Select(c => new Color32(c.g, c.g, c.g, 255)).ToArray();
                mp = px.Select(c => new Color32(c.b, c.b, c.b, 255)).ToArray();
            }
            if (maps.TryGetValue("rough", out var rough)) { var t = Load(rough); rp = Resample(t, mw, mh); Object.DestroyImmediate(t); }
            if (maps.TryGetValue("metal", out var metal)) { var t = Load(metal); mp = Resample(t, mw, mh); Object.DestroyImmediate(t); }
            if (maps.TryGetValue("ao", out var ao)) { var t = Load(ao); ap = Resample(t, mw, mh); Object.DestroyImmediate(t); }
            var mask = new Texture2D(mw, mh, TextureFormat.RGBA32, false, true);
            var mpx = new Color32[mw * mh];
            for (int k = 0; k < mpx.Length; k++)
                mpx[k] = new Color32(mp != null ? mp[k].r : (byte)0, ap != null ? ap[k].r : (byte)255, 0, (byte)(255 - (rp != null ? rp[k].r : 128)));
            mask.SetPixels32(mpx);
            string maskPath = $"{texDst}/{key}_Mask.png";
            File.WriteAllBytes(maskPath, mask.EncodeToPNG());
            Object.DestroyImmediate(mask);

            AssetDatabase.ImportAsset(colPath); AssetDatabase.ImportAsset(maskPath);
            if (norPath != null) AssetDatabase.ImportAsset(norPath);
            ConfigureTexture(colPath, TextureKind.Color, 1024);
            ConfigureTexture(maskPath, TextureKind.Linear, 512);
            if (norPath != null) ConfigureTexture(norPath, TextureKind.Normal, 1024);
            return SaveMaterial($"{dst}/{key}.mat", MakeLit(key, AssetDatabase.LoadAssetAtPath<Texture2D>(colPath),
                norPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(norPath) : null,
                AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath), cutout));
        }

        // =====================================================================================
        //  Helpers
        // =====================================================================================

        enum TextureKind { Color, Normal, Linear }

        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static Color32[] Resample(Texture2D src, int w, int h)
        {
            if (src.width == w && src.height == h) return src.GetPixels32();
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    o[y * w + x] = src.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h);
            return o;
        }

        static float[] Resample(float[] src, int sw, int sh, int w, int h)
        {
            var o = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    o[y * w + x] = src[Mathf.Min(sh - 1, y * sh / h) * sw + Mathf.Min(sw - 1, x * sw / w)];
            return o;
        }

        static void ConfigureTexture(string path, TextureKind kind, int maxSize)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = kind == TextureKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = kind == TextureKind.Color;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
        }

        static Material MakeLit(string name, Texture2D color, Texture2D normal, Texture2D mask, bool cutout)
        {
            var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = name, enableInstancing = true };
            m.SetTexture("_BaseMap", color);
            m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetTexture("_OcclusionMap", mask);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.SetFloat("_Cull", 0f);
            }
            return m;
        }

        static Material SaveMaterial(string path, Material m)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(m, existing);
                Object.DestroyImmediate(m);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void CreateBasicMaterials(CityPropLibrary props)
        {
            string dir = $"{ThirdParty}/Shared";
            CyberpunkCityMenu.EnsureFolder(dir);
            Material Lit(string n, Color c, float metal, float smooth)
            {
                var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = n, enableInstancing = true };
                m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
                return SaveMaterial($"{dir}/{n}.mat", m);
            }
            props.chrome = Lit("Chrome", new Color(0.85f, 0.86f, 0.88f), 1f, 0.93f);
            props.ceramic = Lit("Ceramic", new Color(0.92f, 0.92f, 0.9f), 0f, 0.9f);
            props.ceilingPaint = Lit("CeilingPaint", new Color(0.86f, 0.85f, 0.83f), 0f, 0.12f);
            props.mirror = Lit("Mirror", new Color(0.92f, 0.94f, 0.95f), 1f, 1f);
            props.brushedSteel = Lit("BrushedSteel", new Color(0.62f, 0.63f, 0.65f), 1f, 0.62f);
            props.paintWhite = Lit("RoadPaintWhite", new Color(0.78f, 0.78f, 0.76f), 0f, 0.55f);
            props.paintYellow = Lit("RoadPaintYellow", new Color(0.85f, 0.62f, 0.08f), 0f, 0.55f);
            var glass = Lit("WindowGlass", new Color(0.55f, 0.65f, 0.72f, 0.18f), 0.1f, 0.97f);
            CityMaterialLibrary.Transparent(glass, false, true);
            glass.SetColor("_BaseColor", new Color(0.55f, 0.65f, 0.72f, 0.18f));
            EditorUtility.SetDirty(glass);
            props.windowGlass = glass;
            // Streaks, smudges, glaze, woven textiles... instead of flat colours.
            CitySurfaceUpgrade.ApplyToProps(props);
            EditorUtility.SetDirty(props);
        }

        // =====================================================================================
        //  Upgrades of the generated city materials
        // =====================================================================================

        /// <summary>Re-applies facade/car-paint/renderer upgrades using the already imported assets.</summary>
        [MenuItem("Tools/Cyberpunk City/Upgrade City Materials", priority = 22)]
        public static void UpgradeExisting()
        {
            var lib = CyberpunkCityMenu.EnsureLibrary(2077);
            var props = AssetDatabase.LoadAssetAtPath<CityPropLibrary>(PropLibraryPath);
            if (props == null) { Debug.LogWarning("[Cyberpunk City] Import the realistic assets first."); return; }
            lib.props = props;
            CreateBasicMaterials(props);
            UpgradeFacades(lib, props);
            UpgradeCarPaint(lib);
            ApplyRealisticLook(lib);
            CityHDLook.Apply(lib, props);
            ConfigureRenderer();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
                if (gen.isActiveAndEnabled) gen.Generate();
        }

        /// <summary>
        /// Real-world night look: concrete-coloured walls with realistic window lights, a smoggy sky with sodium
        /// light pollution, dimmer neon/ads, sodium street lamps, and a neutral, filmic colour grade.
        /// </summary>
        static void ApplyRealisticLook(CityMaterialLibrary lib)
        {
            // Facade textures with the realistic window palette (same seeds/layout as the original bake).
            for (int style = 0; style < 4; style++)
            {
                CityTextures.Facade(style, new Color(0.32f, 0.32f, 0.34f), 2077 + style * 17, out var alb, out var emi);
                alb = CyberpunkCityMenu.SaveTexture(alb);
                emi = CyberpunkCityMenu.SaveTexture(emi);
                for (int v = 0; v < 2; v++)
                {
                    int i = style * 2 + v;
                    if (i >= lib.facades.Length || lib.facades[i] == null) continue;
                    var m = lib.facades[i];
                    m.SetTexture("_BaseMap", alb);
                    m.SetTexture("_EmissionMap", emi);
                    m.SetColor("_BaseColor", CityMaterialLibrary.RealWallTints[(style + v * 2) % CityMaterialLibrary.RealWallTints.Length]);
                    m.SetColor("_EmissionColor", Color.white * (1.05f + 0.15f * v));
                    EditorUtility.SetDirty(m);
                }
            }
            void Scale(Material[] mats, float factor, string prop)
            {
                if (mats == null) return;
                foreach (var m in mats)
                    if (m != null && m.HasProperty(prop))
                    {
                        var c = m.GetColor(prop);
                        float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (mx > 0.001f) m.SetColor(prop, new Color(c.r / mx * factor, c.g / mx * factor, c.b / mx * factor, c.a));
                        EditorUtility.SetDirty(m);
                    }
            }
            Scale(lib.neon, 4f, "_BaseColor");
            Scale(lib.neonFlicker, 4f, "_BaseColor");
            Scale(lib.signs, 3f, "_EmissionColor");
            Scale(lib.billboards, 1.7f, "_EmissionColor");
            Scale(lib.tickers, 2.4f, "_BaseColor");
            if (lib.lampWarm != null) { lib.lampWarm.SetColor("_BaseColor", new Color(1f, 0.6f, 0.3f) * 5f); EditorUtility.SetDirty(lib.lampWarm); }
            if (lib.lampCool != null) { lib.lampCool.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1f) * 5f); EditorUtility.SetDirty(lib.lampCool); }

            // Smooth painted drywall instead of heavy stucco
            var pl = lib.props;
            if (pl != null && pl.plasterWhite != null) { pl.plasterWhite.SetFloat("_BumpScale", 0.3f); EditorUtility.SetDirty(pl.plasterWhite); }
            if (pl != null && pl.plasterOld != null) { pl.plasterOld.SetFloat("_BumpScale", 0.6f); EditorUtility.SetDirty(pl.plasterOld); }

            // Sky + reflections
            if (lib.skybox != null)
            {
                var sky = CyberpunkCityMenu.SaveTexture(CityTextures.Sky(CityMaterialLibrary.RealHorizon, CityMaterialLibrary.RealZenith, CityMaterialLibrary.RealGlow));
                lib.skybox.SetTexture("_MainTex", sky);
                EditorUtility.SetDirty(lib.skybox);
            }
            var cube = CityTextures.ReflectionCubemap(CityMaterialLibrary.RealHorizon, CityMaterialLibrary.RealZenith, CityMaterialLibrary.RealGlow, 2087, 64, true);
            var existingCube = AssetDatabase.LoadAssetAtPath<Cubemap>(CyberpunkCityMenu.ReflectionPath);
            if (existingCube != null) { EditorUtility.CopySerialized(cube, existingCube); Object.DestroyImmediate(cube); EditorUtility.SetDirty(existingCube); lib.reflection = existingCube; }
            else { AssetDatabase.CreateAsset(cube, CyberpunkCityMenu.ReflectionPath); lib.reflection = cube; }

            // Filmic, neutral grade instead of the purple/teal stylised one
            var profile = CyberpunkCityMenu.EnsureProfile();
            if (profile.TryGet<Bloom>(out var bloom)) { bloom.threshold.Override(1.05f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.62f); }
            if (profile.TryGet<Tonemapping>(out var tone)) tone.mode.Override(TonemappingMode.ACES);
            if (profile.TryGet<ColorAdjustments>(out var ca)) { ca.postExposure.Override(0.7f); ca.contrast.Override(8f); ca.saturation.Override(-6f); ca.colorFilter.Override(Color.white); }
            if (profile.TryGet<SplitToning>(out var split)) split.active = false;
            if (profile.TryGet<WhiteBalance>(out var wb)) { wb.temperature.Override(3f); wb.tint.Override(0f); }
            if (profile.TryGet<Vignette>(out var vig)) { vig.intensity.Override(0.18f); vig.smoothness.Override(0.5f); }
            if (profile.TryGet<ChromaticAberration>(out var chroma)) chroma.active = false;
            if (profile.TryGet<FilmGrain>(out var grain)) grain.intensity.Override(0.05f);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(profile);
        }

        static void UpgradeFacades(CityMaterialLibrary lib, CityPropLibrary props)
        {
            if (lib.facades == null) return;
            Texture detailAlbedo = props.concreteDark != null ? props.concreteDark.GetTexture("_BaseMap") : null;
            Texture detailNormal = props.concreteDark != null ? props.concreteDark.GetTexture("_BumpMap") : null;
            var facadeShader = Shader.Find("CyberpunkCity/Facade");
            for (int style = 0; style < 4; style++)
            {
                CityTextures.FacadeRelief(style, 1024, out var normal, out var mask);
                normal = CyberpunkCityMenu.SaveTexture(normal);
                mask = CyberpunkCityMenu.SaveTexture(mask);
                for (int v = 0; v < 2; v++)
                {
                    int i = style * 2 + v;
                    if (i >= lib.facades.Length || lib.facades[i] == null) continue;
                    var m = lib.facades[i];
                    if (facadeShader != null)
                    {
                        m.shader = facadeShader;             // interior-mapped windows
                        m.SetFloat("_Cells", CityTextures.FacadeCells);
                        m.SetFloat("_RoomDepth", 0.9f);
                        m.SetFloat("_InteriorStrength", 1f);
                    }
                    m.SetTexture("_BumpMap", normal);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                    if (detailAlbedo != null)
                    {
                        m.SetTexture("_DetailMask", mask);
                        m.SetTexture("_DetailAlbedoMap", detailAlbedo);
                        m.SetTexture("_DetailNormalMap", detailNormal);
                        m.SetTextureScale("_DetailAlbedoMap", new Vector2(8f, 8f));
                        m.SetFloat("_DetailAlbedoMapScale", 1f);
                        m.SetFloat("_DetailNormalMapScale", 1f);
                        m.EnableKeyword("_DETAIL_MULX2");
                    }
                    EditorUtility.SetDirty(m);
                }
            }
        }

        static void UpgradeCarPaint(CityMaterialLibrary lib)
        {
            var complex = Shader.Find("Universal Render Pipeline/Complex Lit");
            if (complex == null || lib.vehicleBodies == null) return;
            foreach (var m in lib.vehicleBodies)
            {
                if (m == null) continue;
                m.shader = complex;
                m.SetTexture("_BaseMap", null);
                m.SetFloat("_Metallic", 0.55f);
                m.SetFloat("_Smoothness", 0.6f);
                m.SetFloat("_ClearCoatMask", 1f);
                m.SetFloat("_ClearCoatSmoothness", 0.94f);
                m.EnableKeyword("_CLEARCOAT");
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>SSAO + crisper, longer-range shadows on the PC quality level.</summary>
        static void ConfigureRenderer()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rendererData != null && !rendererData.rendererFeatures.Any(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion"))
            {
                var type = typeof(ScriptableRendererFeature).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (type != null)
                {
                    var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                    feature.name = "ScreenSpaceAmbientOcclusion";
                    AssetDatabase.AddObjectToAsset(feature, rendererData);
                    var fso = new SerializedObject(feature);
                    void SetF(string p, float v) { var sp = fso.FindProperty("m_Settings." + p); if (sp != null) sp.floatValue = v; }
                    SetF("Intensity", 1.6f); SetF("Radius", 0.6f); SetF("DirectLightingStrength", 0.35f); SetF("Falloff", 120f);
                    fso.ApplyModifiedPropertiesWithoutUndo();
                    var so = new SerializedObject(rendererData);
                    var list = so.FindProperty("m_RendererFeatures");
                    var map = so.FindProperty("m_RendererFeatureMap");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId) && map != null)
                    {
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(rendererData);
                }
            }
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (asset != null)
            {
                asset.shadowDistance = Mathf.Max(asset.shadowDistance, 140f);
                asset.shadowCascadeCount = 4;
                var so = new SerializedObject(asset);
                var res = so.FindProperty("m_MainLightShadowmapResolution");
                if (res != null) res.intValue = 4096;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        static void WriteCredits()
        {
            var lines = new List<string>
            {
                "# Third-party assets (all CC0 / public domain)", "",
                "No attribution is required, but credit is appreciated.", "",
                "## ambientCG (https://ambientcg.com) — PBR materials", "",
            };
            lines.AddRange(MaterialMap.Select(m => $"- {m.id}: https://ambientcg.com/view?id={m.id}"));
            lines.Add(""); lines.Add("## Poly Haven (https://polyhaven.com) — models"); lines.Add("");
            lines.AddRange(ModelMap.Select(m => $"- {m.id}: https://polyhaven.com/a/{m.id}"));
            CyberpunkCityMenu.EnsureFolder(ThirdParty);
            File.WriteAllLines($"{ThirdParty}/CREDITS.md", lines);
            AssetDatabase.ImportAsset($"{ThirdParty}/CREDITS.md");
        }
    }
}
