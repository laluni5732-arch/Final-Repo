using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameHUD;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameMenu.EditorTools
{
    /// <summary>Tools ▸ Main Menu: scene setup, build settings, play-mode start scene, save / settings helpers.</summary>
    [InitializeOnLoad]
    public static class MainMenuEditor
    {
        public const string Root = "Assets/MainMenu";
        public const string ScenePath = Root + "/Scenes/MainMenu.unity";
        public const string BackgroundsFolder = Root + "/Resources/" + MenuBackground.DefaultFolder;
        const string MenuRoot = "Tools/Main Menu/";
        const string PlayFromMenuPref = "GameMenu.PlayModeStartsFromMainMenu";
        const string PlayFromMenuItem = MenuRoot + "Play Mode Starts From Main Menu";

        static MainMenuEditor()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                EnsureInBuildSettings();
                ApplyPlayModeStartScene();
                SaveItemCatalogBuilder.EnsureExists();
            };
        }

        // ================================================================== scene

        [MenuItem(MenuRoot + "Open Main Menu Scene", false, 0)]
        static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { CreateScene(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem(MenuRoot + "Rebuild Main Menu Scene", false, 1)]
        static void RebuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Main Menu Scene",
                    "Replace " + ScenePath + " with a fresh one? Inspector changes on its Main Menu object are lost.", "Rebuild", "Cancel"))
                return;
            CreateScene();
        }

        /// <summary>Creates the main menu scene (one object with a MainMenuController) and puts it first in the build.</summary>
        public static void CreateScene()
        {
            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            var go = new GameObject("Main Menu");
            go.AddComponent<MainMenuController>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EnsureInBuildSettings(makeFirst: true);
            ApplyPlayModeStartScene();
            Debug.Log("[GameMenu] Main menu scene saved to " + ScenePath);
        }

        /// <summary>Adds the main menu scene to the build scene list (first, so the built game starts on it).</summary>
        public static void EnsureInBuildSettings(bool makeFirst = false)
        {
            if (!File.Exists(ScenePath)) return;
            var scenes = EditorBuildSettings.scenes.ToList();
            int i = scenes.FindIndex(s => s.path == ScenePath);
            if (i == 0) return;
            if (i > 0)
            {
                if (!makeFirst) return;
                var e = scenes[i];
                scenes.RemoveAt(i);
                e.enabled = true;
                scenes.Insert(0, e);
            }
            else scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[GameMenu] Added the main menu as the first scene of the build.");
        }

        // ================================================================== play mode start scene

        static bool PlayFromMenu
        {
            get => EditorPrefs.GetBool(PlayFromMenuPref, true);
            set => EditorPrefs.SetBool(PlayFromMenuPref, value);
        }

        [MenuItem(PlayFromMenuItem, false, 20)]
        static void TogglePlayFromMenu()
        {
            PlayFromMenu = !PlayFromMenu;
            ApplyPlayModeStartScene();
            Debug.Log(PlayFromMenu
                ? "[GameMenu] Pressing Play now always starts on the main menu."
                : "[GameMenu] Pressing Play now starts the open scene directly (it continues your save if there is one).");
        }

        [MenuItem(PlayFromMenuItem, true)]
        static bool TogglePlayFromMenuValidate()
        {
            Menu.SetChecked(PlayFromMenuItem, PlayFromMenu);
            return true;
        }

        public static void ApplyPlayModeStartScene()
        {
            EditorSceneManager.playModeStartScene = PlayFromMenu ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) : null;
        }

        // ================================================================== helpers

        [MenuItem(MenuRoot + "Show Backgrounds Folder", false, 40)]
        static void ShowBackgrounds()
        {
            EnsureFolder(BackgroundsFolder);
            var folder = AssetDatabase.LoadAssetAtPath<Object>(BackgroundsFolder);
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        [MenuItem(MenuRoot + "Show Save Files (Explorer)", false, 60)]
        static void ShowSaveFolder() => EditorUtility.RevealInFinder(SaveSystem.FilePath);

        [MenuItem(MenuRoot + "Delete Saved Game", false, 61)]
        static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog("Delete Saved Game", "Delete the saved game (" + SaveSystem.FilePath + ")?\nCity network accounts are kept.", "Delete", "Cancel")) return;
            SaveSystem.Delete();
            Debug.Log("[GameMenu] Saved game deleted.");
        }

        [MenuItem(MenuRoot + "Reset Settings", false, 62)]
        static void ResetSettings()
        {
            try { if (File.Exists(GameSettings.FilePath)) File.Delete(GameSettings.FilePath); } catch { }
            GameSettings.Load();
            Debug.Log("[GameMenu] Settings reset to defaults.");
        }

        [MenuItem(MenuRoot + "Refresh Save Item Catalog", false, 80)]
        static void RefreshCatalog() => SaveItemCatalogBuilder.Refresh(log: true);

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>
    /// Import settings for menu background images (full resolution, no mipmaps, no power-of-two scaling, high quality
    /// compression). Only applied the first time a file is imported, so you can still change them by hand.
    /// </summary>
    class MenuBackgroundImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/" + MenuBackground.DefaultFolder + "/") && !p.Contains("/Resources/MainMenu/")) return;
            var ti = (TextureImporter)assetImporter;
            if (!ti.importSettingsMissing) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }

    /// <summary>
    /// Import settings for menu music (Resources/Music): streamed from disk as Vorbis instead of being decompressed
    /// into memory, in the background. Only applied the first time a file is imported (a replacement track dropped in
    /// with a new name gets them too), so you can still change them by hand.
    /// </summary>
    class MenuMusicImporter : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/" + MenuMusic.Folder + "/")) return;
            var ai = (AudioImporter)assetImporter;
            if (!ai.importSettingsMissing) return;
            var s = ai.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = false;
            ai.defaultSampleSettings = s;
            ai.loadInBackground = true;
        }
    }

    /// <summary>Keeps Resources/MainMenu/SaveItemCatalog listing every ItemDefinition asset (saved inventories find items through it).</summary>
    public static class SaveItemCatalogBuilder
    {
        public const string AssetPath = MainMenuEditor.Root + "/Resources/" + SaveItemCatalog.ResourcePath + ".asset";
        static bool _scheduled;

        public static void EnsureExists()
        {
            if (AssetDatabase.LoadAssetAtPath<SaveItemCatalog>(AssetPath) == null) Refresh();
        }

        public static void Schedule()
        {
            if (_scheduled) return;
            _scheduled = true;
            EditorApplication.delayCall += () => { _scheduled = false; Refresh(); };
        }

        public static void Refresh(bool log = false)
        {
            var items = AssetDatabase.FindAssets("t:" + nameof(ItemDefinition))
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(i => i != null)
                .Distinct()
                .OrderBy(i => i.name, System.StringComparer.Ordinal)
                .ToList();

            var catalog = AssetDatabase.LoadAssetAtPath<SaveItemCatalog>(AssetPath);
            if (catalog == null)
            {
                MainMenuEditor.EnsureFolder(Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
                catalog = ScriptableObject.CreateInstance<SaveItemCatalog>();
                catalog.items = items;
                AssetDatabase.CreateAsset(catalog, AssetPath);
                AssetDatabase.SaveAssets();
            }
            else if (!catalog.items.SequenceEqual(items))
            {
                catalog.items = items;
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            if (log) Debug.Log($"[GameMenu] Save item catalog: {items.Count} items ({string.Join(", ", items.Select(i => i.name))}).");
        }
    }

    class SaveItemCatalogPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool relevant = deleted.Any(p => p.EndsWith(".asset"));
            if (!relevant)
                foreach (var p in imported.Concat(moved))
                {
                    if (!p.EndsWith(".asset") || p == SaveItemCatalogBuilder.AssetPath) continue;
                    var t = AssetDatabase.GetMainAssetTypeAtPath(p);
                    if (t != null && typeof(ItemDefinition).IsAssignableFrom(t)) { relevant = true; break; }
                }
            if (relevant) SaveItemCatalogBuilder.Schedule();
        }
    }

    class SaveItemCatalogBuildStep : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => SaveItemCatalogBuilder.Refresh();
    }
}
