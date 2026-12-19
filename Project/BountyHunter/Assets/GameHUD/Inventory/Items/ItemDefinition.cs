using System.Text;
using UnityEngine;

namespace GameHUD
{
    // Saved as numbers: only ever add new values at the end.
    public enum ItemCategory { Weapon, Ammo, Consumable, Backpack, Tool, Material, Misc, Trinket }

    public enum ItemRarity { Common, Uncommon, Rare, Epic, Legendary }

    /// <summary>Shape used to paint an icon in code when no <see cref="ItemDefinition.icon"/> sprite is assigned.</summary>
    /// <remarks>Saved as numbers: only ever add new shapes at the end.</remarks>
    public enum ItemIconShape
    {
        Crate, Pistol, SMG, Shotgun, Blade, Medkit, Stim, Rounds, Shells, Backpack, Shard, Gear, Tablet, Tag, Rifle, Marksman,
        TeddyBear, Locket, Dice, Keychain, Shield, Knuckles, WindUp, Coin, BeerCase, Chip, Tie,
        HandCannon, MachinePistol, AssaultRifle, BattleRifle, AutoShotgun, LMG, Railgun, PlasmaRifle, Knife,
    }

    /// <summary>
    /// Base item type (ammo, crafting materials, keys, anything that just sits in the inventory).
    /// Weapons, consumables and backpacks have their own subclasses with extra settings.
    /// Create via Assets ▸ Create ▸ Game HUD.
    /// </summary>
    [CreateAssetMenu(menuName = "Game HUD/Item (Generic)", fileName = "New Item", order = 0)]
    public class ItemDefinition : ScriptableObject
    {
        public string displayName = "New Item";
        [TextArea(2, 4)] public string description;
        [Tooltip("Category for generic items. Weapon, consumable and backpack types always report their own.")]
        public ItemCategory category = ItemCategory.Misc;
        public ItemRarity rarity = ItemRarity.Common;
        [Min(1)] public int maxStack = 1;

        [Header("Icon")]
        [Tooltip("Optional. If empty, an icon is painted in code from the shape + tint below.")]
        public Sprite icon;
        public ItemIconShape iconShape = ItemIconShape.Crate;
        public Color iconTint = new Color(0.2f, 0.9f, 1f);

        [Header("3D model")]
        [Tooltip("Optional: your own model (prefab / FBX) for this item, in your hands, in other players' hands and on the " +
                 "ground. Empty = the built-in model for its Icon Shape. Model it pointing along +Z (the barrel), 1 unit = 1 m. " +
                 "Add empty children to place the hands: \"RightHand\" and \"LeftHand\" where each fist closes on its handle " +
                 "(blue Z arrow = towards the back of the hand, green Y arrow = along the handle towards the thumb), and " +
                 "\"Muzzle\" at the barrel's end. Without them the built-in grips for the shape are used.")]
        public GameObject model;

        [Header("Shops")]
        [Min(0), Tooltip("Shops only sell it to hunters of at least this level (0 or 1 = anyone).")]
        public int requiredLevel;

        public virtual ItemCategory Category => category;
        /// <summary>A hunter of <paramref name="level"/> can't buy it yet.</summary>
        public bool LockedAt(int level) => requiredLevel > 1 && level < requiredLevel;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public bool IsStackable => maxStack > 1;
        public Sprite Icon => icon != null ? icon : ItemIcons.Get(this);

        /// <summary>Extra lines for the tooltip (damage, heal amount, capacity...).</summary>
        public virtual void AppendStats(StringBuilder sb)
        {
            if (maxStack > 1) sb.Append("Stacks to ").Append(maxStack).Append('\n');
        }

        protected virtual void OnValidate()
        {
            maxStack = Mathf.Max(1, maxStack);
        }
    }
}
