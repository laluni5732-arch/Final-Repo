using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity.EditorTools
{
    /// <summary>Menu items: create the demo scene, add a city to the open scene, (re)bake materials, bake to prefab.</summary>
    public static class CyberpunkCityMenu
    {
        public const string Root = "Assets/CyberpunkCity";
        public const string Generated = Root + "/Generated";
        public const string TexturesFolder = Generated + "/Textures";
        public const string MaterialsFolder = Generated + "/Materials";
        public const string LibraryPath = Generated + "/CityMaterialLibrary.asset";
        public const string ProfilePath = Generated + "/CityPostFX.asset";
        public const string ReflectionPath = Generated + "/CityReflection.cubemap";
        public const string ScenePath = Root + "/Scenes/CyberpunkCity.unity";
        public const string PrefabFolder = Root + "/Prefabs";

        // =====================================================================================
        //  Menu items
        // =====================================================================================

        [MenuItem("Tools/Cyberpunk City/Create City Scene", priority = 0)]
        public static void CreateCitySceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateCityScene();
            EditorUtility.DisplayDialog("Cyberpunk City",
                "City scene created at\n" + ScenePath + "\n\nPress Play to fly around:\n" +
                "  Right mouse = look, WASD = move, Q/E = down/up, Shift = fast\n" +
                "  Scroll = speed, C = toggle cinematic orbit", "Nice");
        }

        [MenuItem("Tools/Cyberpunk City/Add City To Open Scene", priority = 1)]
        [MenuItem("GameObject/3D Object/Cyberpunk City", priority = 30)]
        public static void AddCityToScene()
        {
            var go = new GameObject("Cyberpunk City");
            Undo.RegisterCreatedObjectUndo(go, "Create Cyberpunk City");
            var gen = go.AddComponent<CyberpunkCityGenerator>();
            gen.library = EnsureLibrary(gen.seed);
            gen.Generate();
            Selection.activeGameObject = go;
        }

        [MenuItem("Tools/Cyberpunk City/Rebuild Textures And Materials", priority = 20)]
        public static void RebuildMaterialsMenu()
        {
            BakeLibrary(2077);
            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
            {
                gen.library = AssetDatabase.LoadAssetAtPath<CityMaterialLibrary>(LibraryPath);
                gen.Generate();
            }
        }

        // =====================================================================================
        //  Scene creation
        // =====================================================================================

        public static void CreateCityScene()
        {
            var lib = EnsureLibrary(2077);
            var profile = EnsureProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // City
            var cityGo = new GameObject("Cyberpunk City");
            var gen = cityGo.AddComponent<CyberpunkCityGenerator>();
            gen.library = lib;
            gen.Generate();
            DynamicGI.UpdateEnvironment();

            // Post processing
            var volGo = new GameObject("Post Processing");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10;
            vol.sharedProfile = profile;

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3500f;
            cam.fieldOfView = 55f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            float r = gen.CityHalfExtent;
            camGo.transform.position = new Vector3(r * 0.7f, gen.maxHeight * 0.55f, -r * 0.7f);
            camGo.transform.LookAt(new Vector3(0, gen.maxHeight * 0.25f, 0));

            gen.ApplyEnvironment();
            DynamicGI.UpdateEnvironment();

            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // =====================================================================================
        //  Material library baking
        // =====================================================================================

        public static CityMaterialLibrary EnsureLibrary(int seed)
        {
            var lib = AssetDatabase.LoadAssetAtPath<CityMaterialLibrary>(LibraryPath);
            if (lib != null && lib.IsValid && lib.reflection != null)
            {
                if (!lib.HasInteriors) UpgradeInteriors(lib, seed);
                return lib;
            }
            return BakeLibrary(seed);
        }

        /// <summary>Adds only the interior textures/materials to an existing library (other materials are left untouched).</summary>
        public static void UpgradeInteriors(CityMaterialLibrary lib, int seed)
        {
            EnsureFolder(TexturesFolder);
            EnsureFolder(MaterialsFolder);
            CityMaterialLibrary.AddInteriors(lib, seed, SaveTexture, SaveMaterial);
            CitySurfaceUpgrade.ApplyToLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        public static CityMaterialLibrary BakeLibrary(int seed)
        {
            EnsureFolder(TexturesFolder);
            EnsureFolder(MaterialsFolder);

            int step = 0;
            var lib = CityMaterialLibrary.Create(seed,
                tex => { EditorUtility.DisplayProgressBar("Cyberpunk City", "Saving " + tex.name, (step++ % 30) / 30f); return SaveTexture(tex); },
                SaveMaterial);
            EditorUtility.ClearProgressBar();

            if (lib.reflection != null)
            {
                var existingCube = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
                if (existingCube != null)
                {
                    EditorUtility.CopySerialized(lib.reflection, existingCube);
                    Object.DestroyImmediate(lib.reflection);
                    lib.reflection = existingCube;
                    EditorUtility.SetDirty(existingCube);
                }
                else AssetDatabase.CreateAsset(lib.reflection, ReflectionPath);
            }

            var existing = AssetDatabase.LoadAssetAtPath<CityMaterialLibrary>(LibraryPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(lib, existing);
                existing.name = "CityMaterialLibrary";
                Object.DestroyImmediate(lib);
                lib = existing;
                EditorUtility.SetDirty(lib);
            }
            else AssetDatabase.CreateAsset(lib, LibraryPath);
            CitySurfaceUpgrade.ApplyToLibrary(lib);
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            return lib;
        }

        internal static Texture2D SaveTexture(Texture2D tex)
        {
            string path = $"{TexturesFolder}/{tex.name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            bool isNormal = tex.name.EndsWith("_Normal");
            bool isLinear = isNormal || tex.name.Contains("Mask");
            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !isLinear;
            imp.mipmapEnabled = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.wrapModeU = tex.wrapModeU;
            imp.wrapModeV = tex.wrapModeV;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            Object.DestroyImmediate(tex);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static Material SaveMaterial(Material m)
        {
            string path = $"{MaterialsFolder}/{m.name}.mat";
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

        public static VolumeProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;
            EnsureFolder(Generated);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.25f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.75f);
            color.contrast.Override(15f);
            color.saturation.Override(20f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.35f, 0.5f, 0.62f));
            split.highlights.Override(new Color(0.75f, 0.5f, 0.68f));
            split.balance.Override(-20f);

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(-8f);
            wb.tint.Override(6f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.3f);
            vig.smoothness.Override(0.45f);

            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.06f);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);

            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // =====================================================================================
        //  Prefab baking
        // =====================================================================================

        /// <summary>Saves the generated city (meshes + objects) as a standalone, editable prefab.</summary>
        public static string BakeToPrefab(CyberpunkCityGenerator gen)
        {
            var root = gen.GeneratedRoot;
            if (root == null) { gen.Generate(); root = gen.GeneratedRoot; }
            EnsureFolder(PrefabFolder);
            string meshPath = AssetDatabase.GenerateUniqueAssetPath($"{PrefabFolder}/CyberpunkCity_{gen.seed}_Meshes.asset");
            string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{PrefabFolder}/CyberpunkCity_{gen.seed}.prefab");

            var copy = Object.Instantiate(root.gameObject);
            copy.name = $"Cyberpunk City {gen.seed}";
            try
            {
                var meshes = new HashSet<Mesh>();
                foreach (var mf in copy.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh)) meshes.Add(mf.sharedMesh);

                var container = ScriptableObject.CreateInstance<CityMeshBundle>();
                AssetDatabase.CreateAsset(container, meshPath);
                int i = 0;
                foreach (var m in meshes)
                {
                    if (i++ % 50 == 0) EditorUtility.DisplayProgressBar("Cyberpunk City", "Saving meshes", (float)i / meshes.Count);
                    m.hideFlags = HideFlags.None;
                    AssetDatabase.AddObjectToAsset(m, container);
                }
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(copy, prefabPath);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(copy);
            }
            return prefabPath;
        }

        // =====================================================================================

        public static void EnsureFolder(string path)
        {
            path = path.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
