using UnityEditor;
using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// After an update of the Cyberpunk City scripts, adds any newly required materials (e.g. interiors) to the
    /// existing material library, then rebuilds open cities. Existing materials are never overwritten.
    /// </summary>
    [InitializeOnLoad]
    static class CityLibraryUpgrader
    {
        static CityLibraryUpgrader() => EditorApplication.delayCall += Check;

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Check;
                return;
            }
            var lib = AssetDatabase.LoadAssetAtPath<CityMaterialLibrary>(CyberpunkCityMenu.LibraryPath);
            if (lib == null || !lib.IsValid || lib.HasInteriors) return;
            Debug.Log("[Cyberpunk City] Adding interior materials to " + CyberpunkCityMenu.LibraryPath);
            CyberpunkCityMenu.UpgradeInteriors(lib, 2077);
            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
                if (gen.library == lib && gen.isActiveAndEnabled) gen.Generate();
        }
    }
}
