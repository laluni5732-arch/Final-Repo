using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Characters.EditorTools
{
    /// <summary>
    /// Sets up character models dropped into <see cref="Folder"/> so they work as playable characters straight away:
    ///  - imported as Humanoid (falls back to Generic if Unity can't map the skeleton: the procedural animation finds
    ///    bones by name, so both work),
    ///  - textures embedded in the FBX (Mixamo style) are extracted into a "Textures" folder next to the model so the
    ///    materials pick them up, and *normal* textures are imported as normal maps,
    ///  - mesh Read/Write on: your first-person arms are cut out of the character's mesh at runtime.
    /// Done automatically the first time a model is imported (your own later import settings are kept).
    /// Tools ▸ Characters ▸ Set Up Character Models does it again for every model in the folder.
    /// </summary>
    public class CharacterModelImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Characters/Models/";
        static readonly HashSet<string> Fresh = new HashSet<string>();

        static bool InFolder(string path) => path.Replace('\\', '/').StartsWith(Folder);

        void OnPreprocessModel()
        {
            if (!InFolder(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importSettingsMissing) return;
            Fresh.Add(assetPath);
            ApplyDefaults(mi);
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Fresh.Remove(assetPath)) return;
            string path = assetPath;
            EditorApplication.delayCall += () => Prepare(path);
        }

        void OnPreprocessTexture()
        {
            if (!InFolder(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            if (!ti.importSettingsMissing) return;
            if (Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant().Contains("normal"))
                ti.textureType = TextureImporterType.NormalMap;
        }

        static void ApplyDefaults(ModelImporter mi)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importAnimation = false;   // the game animates characters procedurally
            mi.isReadable = true;         // first-person arms are cut out of the mesh
            mi.importCameras = false;
            mi.importLights = false;
        }

        /// <summary>Every model file in <see cref="Folder"/>.</summary>
        public static List<string> AllModels()
        {
            var list = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder.TrimEnd('/') }))
                list.Add(AssetDatabase.GUIDToAssetPath(guid));
            return list;
        }

        /// <summary>
        /// Humanoid set-up (or Generic fallback) and texture extraction for one model. <paramref name="force"/> also
        /// converts models that were already imported with other settings (e.g. dropped somewhere else first).
        /// </summary>
        public static void Prepare(string path, bool force = false)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return;
            bool reimport = false;

            if (force && mi.animationType != ModelImporterAnimationType.Human && mi.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
            {
                ApplyDefaults(mi);
                mi.SaveAndReimport();
            }

            if (!mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var anim = model != null ? model.GetComponent<Animator>() : null;
            if (mi.animationType == ModelImporterAnimationType.Human && (anim == null || anim.avatar == null || !anim.avatar.isHuman))
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                reimport = true;
                Debug.Log($"[Characters] {Path.GetFileName(path)}: Unity couldn't map it as a Humanoid, so it was imported as Generic. " +
                          "It still animates (bones are found by name).");
            }

            string texDir = Path.GetDirectoryName(path).Replace('\\', '/') + "/Textures";
            if (!AssetDatabase.IsValidFolder(texDir))
            {
                Directory.CreateDirectory(texDir);
                if (mi.ExtractTextures(texDir) && Directory.GetFiles(texDir).Length > 0)
                {
                    AssetDatabase.Refresh();
                    reimport = true;
                    Debug.Log($"[Characters] {Path.GetFileName(path)}: extracted its embedded textures to {texDir}.");
                }
                else
                {
                    Directory.Delete(texDir, true);
                    AssetDatabase.Refresh();
                }
            }
            if (reimport) mi.SaveAndReimport();
        }
    }
}
