using System;
using System.IO;
using GameHUD;
using UnityEditor;
using UnityEngine;

namespace Story.EditorTools
{
    /// <summary>
    /// Makes the items the forty story missions hand out that aren't memory chips: the Chip of Defense (S02's reward,
    /// a trinket shield that absorbs 20 damage and recharges in 10 seconds). Runs by itself when it's missing;
    /// Tools ▸ Story ▸ Build Mission Items rebuilds it.
    /// </summary>
    public static class MissionAssetsBuilder
    {
        const string ItemFolder = "Assets/GameHUD/Items";
        public const string ChipOfDefensePath = ItemFolder + "/Trinket_ChipOfDefense.asset";

        [InitializeOnLoadMethod]
        static void AutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(ChipOfDefensePath))
                {
                    try { Build(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            };
        }

        [MenuItem("Tools/Story/Build Mission Items")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(ItemFolder)) Directory.CreateDirectory(ItemFolder);
            var chip = AssetDatabase.LoadAssetAtPath<TrinketDefinition>(ChipOfDefensePath);
            bool create = chip == null;
            if (create) chip = ScriptableObject.CreateInstance<TrinketDefinition>();
            chip.displayName = "Chip of Defense";
            chip.description = "An HSC defence chip, pulled from the hacker Vex's rig. Slotted behind the ear, it throws up a hard-light shield that takes the first 20 damage of any fight and recharges 10 seconds after its last hit.";
            chip.category = ItemCategory.Trinket;
            chip.rarity = ItemRarity.Epic;
            chip.maxStack = 1;
            chip.iconShape = ItemIconShape.Shield;
            chip.iconTint = new Color(0.35f, 0.85f, 1f);
            chip.shieldAbsorb = 20f;
            chip.shieldRecharge = 10f;
            if (create) AssetDatabase.CreateAsset(chip, ChipOfDefensePath);
            else EditorUtility.SetDirty(chip);
            AssetDatabase.SaveAssets();
            try { GameMenu.EditorTools.SaveItemCatalogBuilder.Refresh(); }
            catch (Exception e) { Debug.LogWarning("[Story] Save item catalog: " + e.Message); }
            Debug.Log("[Story] Mission items built (" + ChipOfDefensePath + ").");
        }

        /// <summary>Batch mode: -executeMethod Story.EditorTools.MissionAssetsBuilder.Run</summary>
        public static void Run()
        {
            Build();
            AssetDatabase.Refresh();
        }
    }
}
