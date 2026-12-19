using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Shop
{
    /// <summary>
    /// What a shop sells: a list of items, how many you get per purchase, and the price (in bank dollars).
    /// Create one via Assets ▸ Create ▸ Shop ▸ Shop Catalog, or edit the default one at
    /// Assets/Shop/Resources/Shop/DefaultCatalog. Any <see cref="ItemDefinition"/> can be sold: ammo, heals,
    /// weapons, backpacks, your own items. Items show up under tabs by their category.
    /// </summary>
    [CreateAssetMenu(menuName = "Shop/Shop Catalog", fileName = "New Shop Catalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public ItemDefinition item;
            [Min(1), Tooltip("Items the player gets per purchase (e.g. 30 rounds).")]
            public int amount = 1;
            [Min(0), Tooltip("Price of one purchase, taken from the player's bank account.")]
            public long price = 100;
            [Min(0), Tooltip("Only sold to hunters of at least this level (0 = the item's own Required Level).")]
            public int requiredLevel;

            /// <summary>The level this entry unlocks at: the higher of the entry's and the item's.</summary>
            public int RequiredLevel => Math.Max(requiredLevel, item != null ? item.requiredLevel : 0);

            public string Title => item == null ? "(empty)" : amount > 1 ? $"{item.DisplayName} x{amount}" : item.DisplayName;
        }

        public string shopName = "KIT & AMMO";
        [TextArea(1, 3)] public string tagline = "Ammo, meds and hardware. Paid straight from your VaultLine account.";
        [Tooltip("Main colour of the shop window, kiosk screen and minimap icon.")]
        public Color accent = new Color(1f, 0.71f, 0.28f);
        public List<Entry> entries = new List<Entry>();

        public const string DefaultPath = "Shop/DefaultCatalog";
        static ShopCatalog _default;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _default = null;

        /// <summary>
        /// Resources/Shop/DefaultCatalog, or (if that asset is missing) a catalog of every item in the
        /// player's starting loadout at suggested prices.
        /// </summary>
        public static ShopCatalog Default
        {
            get
            {
                if (_default != null) return _default;
                _default = Resources.Load<ShopCatalog>(DefaultPath);
                if (_default == null)
                {
                    var items = new List<ItemDefinition>();
                    var loadout = Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
                    if (loadout == null) loadout = DemoItems.RuntimeLoadout;
                    void Take(ItemDefinition d) { if (d != null && !items.Contains(d)) items.Add(d); }
                    foreach (var e in loadout.hotbar) Take(e.item);
                    foreach (var e in loadout.main) Take(e.item);
                    foreach (var b in loadout.backpacks)
                    {
                        if (b == null) continue;
                        Take(b.backpack);
                        foreach (var e in b.contents) Take(e.item);
                    }
                    _default = FromItems(items);
                    _default.hideFlags = HideFlags.DontSave;
                }
                return _default;
            }
        }

        /// <summary>Builds a runtime catalog selling <paramref name="items"/> at <see cref="SuggestedPrice"/>.</summary>
        public static ShopCatalog FromItems(IEnumerable<ItemDefinition> items)
        {
            var c = CreateInstance<ShopCatalog>();
            c.name = "Runtime Shop Catalog";
            foreach (var d in items)
            {
                if (d == null || d.Category == ItemCategory.Material || d.Category == ItemCategory.Misc) continue;
                int amount = d.Category == ItemCategory.Ammo ? Mathf.Min(d.maxStack, 30) : 1;
                c.entries.Add(new Entry { item = d, amount = amount, price = SuggestedPrice(d) * amount });
            }
            c.entries.Sort((a, b) => Tab(a.item).CompareTo(Tab(b.item)));
            return c;
        }

        /// <summary>A rough price for one item, from its category and rarity.</summary>
        public static long SuggestedPrice(ItemDefinition d)
        {
            float rarity = 1f + (int)d.rarity * 0.75f;
            float baseP = d.Category switch
            {
                ItemCategory.Ammo => 1.5f,
                ItemCategory.Consumable => d is ConsumableDefinition c ? 40f + c.healAmount * 1.5f : 60f,
                ItemCategory.Weapon => 1500f,
                ItemCategory.Backpack => d is BackpackDefinition b ? b.capacity * 60f : 600f,
                ItemCategory.Tool => 400f,
                ItemCategory.Trinket => 1500f,
                _ => 50f,
            };
            return Math.Max(1L, (long)Mathf.Round(baseP * rarity));
        }

        // ------------------------------------------------------------------ tabs

        public enum ShopTab { All, Ammo, Health, Weapons, Gear, Other, Trinkets }

        public static ShopTab Tab(ItemDefinition d)
        {
            if (d == null) return ShopTab.Other;
            return d.Category switch
            {
                ItemCategory.Ammo => ShopTab.Ammo,
                ItemCategory.Consumable => ShopTab.Health,
                ItemCategory.Weapon => ShopTab.Weapons,
                ItemCategory.Backpack => ShopTab.Gear,
                ItemCategory.Tool => ShopTab.Gear,
                ItemCategory.Trinket => ShopTab.Trinkets,
                _ => ShopTab.Other,
            };
        }

        public bool HasTab(ShopTab tab)
        {
            if (tab == ShopTab.All) return true;
            foreach (var e in entries) if (e?.item != null && Tab(e.item) == tab) return true;
            return false;
        }
    }
}
