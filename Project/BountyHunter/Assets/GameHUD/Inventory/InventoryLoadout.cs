using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Starting items for a <see cref="PlayerInventory"/>: what goes in the hotbar, the main inventory,
    /// and which backpacks start equipped (each with its own contents).
    /// </summary>
    [CreateAssetMenu(menuName = "Game HUD/Inventory Loadout", fileName = "New Loadout", order = 20)]
    public class InventoryLoadout : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ItemDefinition item;
            [Min(1)] public int count;

            public Entry(ItemDefinition item, int count) { this.item = item; this.count = count; }
        }

        [Serializable]
        public class EquippedBackpack
        {
            public BackpackDefinition backpack;
            [Tooltip("Items inside this backpack's own inventory.")]
            public List<Entry> contents = new List<Entry>();
        }

        [Tooltip("Placed into hotbar slots 1, 2, 3...")]
        public List<Entry> hotbar = new List<Entry>();
        [Tooltip("Placed into the main inventory.")]
        public List<Entry> main = new List<Entry>();
        [Tooltip("Equipped into the backpack slots, in order.")]
        public List<EquippedBackpack> backpacks = new List<EquippedBackpack>();
    }
}
