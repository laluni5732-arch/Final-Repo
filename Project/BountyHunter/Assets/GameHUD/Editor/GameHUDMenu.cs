using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameHUD.EditorTools
{
    /// <summary>Tools ▸ Game HUD menu items.</summary>
    public static class GameHUDMenu
    {
        const string Root = "Assets/GameHUD";
        const string ItemsFolder = Root + "/Items";
        const string ResourcesFolder = Root + "/Resources/GameHUD";
        const string LoadoutPath = ResourcesFolder + "/DefaultLoadout.asset";

        /// <summary>
        /// Saves the built-in example items as editable assets in Assets/GameHUD/Items and creates
        /// Resources/GameHUD/DefaultLoadout (used automatically by every PlayerInventory without a loadout).
        /// Existing assets are kept, never overwritten.
        /// </summary>
        [MenuItem("Tools/Game HUD/Create Demo Item Assets", priority = 0)]
        public static void CreateDemoAssets()
        {
            EnsureFolder(ItemsFolder);
            EnsureFolder(ResourcesFolder);

            var set = DemoItems.CreateSet();
            var map = new Dictionary<ItemDefinition, ItemDefinition>();
            var unused = new List<Object>();
            foreach (var def in set.All)
            {
                string path = $"{ItemsFolder}/{def.name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (existing != null) { map[def] = existing; unused.Add(def); continue; }
                map[def] = def;
            }
            foreach (var kv in map)
            {
                if (kv.Key != kv.Value) continue;   // already an asset
                if (kv.Value is WeaponDefinition w && w.ammo != null && map.TryGetValue(w.ammo, out var saved)) w.ammo = saved;
                AssetDatabase.CreateAsset(kv.Value, $"{ItemsFolder}/{kv.Value.name}.asset");
            }

            var loadout = AssetDatabase.LoadAssetAtPath<InventoryLoadout>(LoadoutPath);
            if (loadout == null)
            {
                loadout = DemoItems.CreateLoadout(set);
                Remap(loadout.hotbar, map);
                Remap(loadout.main, map);
                foreach (var bp in loadout.backpacks)
                {
                    if (bp.backpack != null && map.TryGetValue(bp.backpack, out var b)) bp.backpack = (BackpackDefinition)b;
                    Remap(bp.contents, map);
                }
                AssetDatabase.CreateAsset(loadout, LoadoutPath);
            }
            foreach (var o in unused) Object.DestroyImmediate(o);
            // Re-save everything we created so cross references (weapon -> ammo, loadout -> items) are written.
            foreach (var kv in map) if (EditorUtility.IsPersistent(kv.Value)) EditorUtility.SetDirty(kv.Value);
            EditorUtility.SetDirty(loadout);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = loadout;
            EditorGUIUtility.PingObject(loadout);
            Debug.Log($"[GameHUD] Demo items in {ItemsFolder}, default loadout at {LoadoutPath}.");
        }

        static void Remap(List<InventoryLoadout.Entry> list, Dictionary<ItemDefinition, ItemDefinition> map)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.item != null && map.TryGetValue(e.item, out var saved)) e.item = saved;
                list[i] = e;
            }
        }

        [MenuItem("Tools/Game HUD/Add HUD To Selected Player", priority = 20)]
        public static void AddToSelected()
        {
            var go = Selection.activeGameObject;
            if (go.GetComponent<PlayerHUD>() == null) Undo.AddComponent<PlayerHUD>(go);
            EditorGUIUtility.PingObject(go);
        }

        [MenuItem("Tools/Game HUD/Add HUD To Selected Player", true)]
        static bool AddToSelectedValidate() => Selection.activeGameObject != null;

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
