using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Bounties.EditorTools
{
    /// <summary>
    /// Sets up character models dropped into Assets/Bounties/Characters so they work as bounties straight away:
    ///  - imported as Humanoid (falls back to Generic if Unity can't map the skeleton - the bounty animator finds
    ///    bones by name, so both work),
    ///  - textures embedded in the FBX (Mixamo style) are extracted into a "Textures" folder next to the model so the
    ///    materials pick them up, and *normal* textures are imported as normal maps.
    /// Only done the first time a model is imported, so your own later import settings are kept.
    /// </summary>
    public class BountyCharacterImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Bounties/Characters/";
        static readonly HashSet<string> Fresh = new HashSet<string>();

        static bool InFolder(string path) => path.Replace('\\', '/').StartsWith(Folder);

        void OnPreprocessModel()
        {
            if (!InFolder(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importSettingsMissing) return;
            Fresh.Add(assetPath);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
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

        /// <summary>Generic fallback + texture extraction for one character model. Safe to call repeatedly.</summary>
        public static void Prepare(string path)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return;
            bool reimport = false;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var anim = model != null ? model.GetComponent<Animator>() : null;
            if (mi.animationType == ModelImporterAnimationType.Human && (anim == null || anim.avatar == null || !anim.avatar.isHuman))
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                reimport = true;
                Debug.Log($"[HSC] {Path.GetFileName(path)}: Unity couldn't map it as a Humanoid, so it was imported as Generic. " +
                          "Bounties still animate it (bones are found by name).");
            }

            string texDir = Path.GetDirectoryName(path).Replace('\\', '/') + "/Textures";
            if (!AssetDatabase.IsValidFolder(texDir))
            {
                Directory.CreateDirectory(texDir);
                if (mi.ExtractTextures(texDir) && Directory.GetFiles(texDir).Length > 0)
                {
                    AssetDatabase.Refresh();
                    reimport = true;
                    Debug.Log($"[HSC] {Path.GetFileName(path)}: extracted its embedded textures to {texDir}.");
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
