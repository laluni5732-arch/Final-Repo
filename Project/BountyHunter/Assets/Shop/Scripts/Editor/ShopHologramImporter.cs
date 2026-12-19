using UnityEditor;

namespace Shop.EditorTools
{
    /// <summary>
    /// Import settings for the hologram shopkeeper model (Resources/Shop/Hologram): a Generic rig (the shopkeeper's
    /// procedural pose finds the bones by name), no materials (it's drawn with the hologram shader), no animation,
    /// cameras or lights. Only applied the first time it's imported: your own later settings are kept.
    /// </summary>
    public class ShopHologramImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Shop/Resources/Shop/Hologram/";

        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importSettingsMissing) return;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
        }
    }
}
