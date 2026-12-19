using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// The built-in example items + starting loadout. Used when a PlayerInventory has no loadout and no
    /// Resources/GameHUD/DefaultLoadout asset exists. "Tools ▸ Game HUD ▸ Create Demo Item Assets" saves
    /// these as editable assets.
    /// </summary>
    public static class DemoItems
    {
        public sealed class Set
        {
            public ItemDefinition lightRounds, shells, scrap, dataShard;
            public WeaponDefinition pistol, smg, shotgun, blade;
            public ConsumableDefinition medStim, traumaKit;
            public BackpackDefinition slingBag, tacticalPack, cargoHauler;

            public IEnumerable<ItemDefinition> All => new ItemDefinition[]
            {
                lightRounds, shells, scrap, dataShard, pistol, smg, shotgun, blade,
                medStim, traumaKit, slingBag, tacticalPack, cargoHauler,
            };
        }

        static Set _runtime;
        static InventoryLoadout _runtimeLoadout;

        /// <summary>Shared runtime instances (created once per session).</summary>
        public static InventoryLoadout RuntimeLoadout
        {
            get
            {
                if (_runtimeLoadout == null)
                {
                    _runtime = CreateSet();
                    _runtimeLoadout = CreateLoadout(_runtime);
                    _runtimeLoadout.hideFlags = HideFlags.DontSave;
                    foreach (var d in _runtime.All) d.hideFlags = HideFlags.DontSave;
                }
                return _runtimeLoadout;
            }
        }

        static T Make<T>(string assetName, string display, string desc, ItemRarity rarity, ItemIconShape shape, Color tint, int maxStack = 1)
            where T : ItemDefinition
        {
            var d = ScriptableObject.CreateInstance<T>();
            d.name = assetName;
            d.displayName = display;
            d.description = desc;
            d.rarity = rarity;
            d.iconShape = shape;
            d.iconTint = tint;
            d.maxStack = maxStack;
            return d;
        }

        /// <summary>Creates a fresh, unsaved set of example item definitions.</summary>
        public static Set CreateSet()
        {
            var s = new Set();

            s.lightRounds = Make<ItemDefinition>("Ammo_LightRounds", "Light Rounds", "Standard caseless rounds for pistols and SMGs.",
                ItemRarity.Common, ItemIconShape.Rounds, new Color(0.3f, 0.95f, 1f), 120);
            s.lightRounds.category = ItemCategory.Ammo;

            s.shells = Make<ItemDefinition>("Ammo_Shells", "Breach Shells", "12-gauge flechette shells.",
                ItemRarity.Common, ItemIconShape.Shells, new Color(0.95f, 0.25f, 0.3f), 48);
            s.shells.category = ItemCategory.Ammo;

            s.scrap = Make<ItemDefinition>("Material_Scrap", "Scrap Parts", "Salvaged servos, wiring and plating. Useful for crafting.",
                ItemRarity.Common, ItemIconShape.Gear, new Color(1f, 0.7f, 0.25f), 50);
            s.scrap.category = ItemCategory.Material;

            s.dataShard = Make<ItemDefinition>("Misc_DataShard", "Data Shard", "Encrypted corp data. Someone will pay for this.",
                ItemRarity.Epic, ItemIconShape.Shard, new Color(0.75f, 0.4f, 1f), 20);
            s.dataShard.category = ItemCategory.Misc;

            s.pistol = Make<WeaponDefinition>("Weapon_VoltPistol", "Volt Pistol", "Reliable semi-auto sidearm. Accurate at range.",
                ItemRarity.Uncommon, ItemIconShape.Pistol, new Color(0.25f, 0.95f, 1f));
            s.pistol.damage = 24f; s.pistol.fireRate = 5f; s.pistol.magazineSize = 12; s.pistol.reloadTime = 1.2f;
            s.pistol.spread = 0.4f; s.pistol.range = 120f; s.pistol.ammo = s.lightRounds;
            s.pistol.muzzleColor = new Color(0.4f, 0.9f, 1f);

            s.smg = Make<WeaponDefinition>("Weapon_StaticSMG", "Static SMG", "Full-auto bullet hose. Hold to fire.",
                ItemRarity.Rare, ItemIconShape.SMG, new Color(1f, 0.3f, 0.75f));
            s.smg.damage = 11f; s.smg.fireRate = 12f; s.smg.automatic = true; s.smg.magazineSize = 30; s.smg.reloadTime = 1.8f;
            s.smg.spread = 2f; s.smg.range = 80f; s.smg.ammo = s.lightRounds;
            s.smg.muzzleColor = new Color(1f, 0.45f, 0.85f);

            s.shotgun = Make<WeaponDefinition>("Weapon_BreacherShotgun", "Breacher Shotgun", "Pump-action door opener. Devastating up close.",
                ItemRarity.Epic, ItemIconShape.Shotgun, new Color(1f, 0.55f, 0.2f));
            s.shotgun.damage = 9f; s.shotgun.pellets = 8; s.shotgun.fireRate = 1.3f; s.shotgun.magazineSize = 6; s.shotgun.reloadTime = 2.4f;
            s.shotgun.spread = 5f; s.shotgun.range = 40f; s.shotgun.impactForce = 2f; s.shotgun.ammo = s.shells;
            s.shotgun.muzzleColor = new Color(1f, 0.65f, 0.3f);

            s.blade = Make<WeaponDefinition>("Weapon_MonoBlade", "Mono Blade", "Monomolecular edge. Never needs reloading.",
                ItemRarity.Legendary, ItemIconShape.Blade, new Color(1f, 0.3f, 0.5f));
            s.blade.melee = true; s.blade.damage = 40f; s.blade.fireRate = 2.2f; s.blade.range = 2.6f; s.blade.magazineSize = 0;
            s.blade.impactForce = 6f; s.blade.muzzleColor = new Color(1f, 0.35f, 0.55f);

            s.medStim = Make<ConsumableDefinition>("Consumable_MedStim", "Med Stim", "Fast-acting nano stim. Restores one health quarter.",
                ItemRarity.Common, ItemIconShape.Stim, new Color(0.35f, 1f, 0.55f), 5);
            s.medStim.healAmount = 25f; s.medStim.useTime = 0.7f;

            s.traumaKit = Make<ConsumableDefinition>("Consumable_TraumaKit", "Trauma Kit", "Full field surgery. Restores all four quarters.",
                ItemRarity.Uncommon, ItemIconShape.Medkit, new Color(0.95f, 0.22f, 0.3f), 3);
            s.traumaKit.healAmount = 100f; s.traumaKit.useTime = 2.5f;

            s.slingBag = Make<BackpackDefinition>("Backpack_SlingBag", "Sling Bag", "Small shoulder bag.",
                ItemRarity.Common, ItemIconShape.Backpack, new Color(0.45f, 0.55f, 0.7f));
            s.slingBag.capacity = 8;

            s.tacticalPack = Make<BackpackDefinition>("Backpack_TacticalPack", "Tactical Pack", "Modular military pack.",
                ItemRarity.Rare, ItemIconShape.Backpack, new Color(0.2f, 0.75f, 0.7f));
            s.tacticalPack.capacity = 12;

            s.cargoHauler = Make<BackpackDefinition>("Backpack_CargoHauler", "Cargo Hauler", "Huge frame pack for serious looting.",
                ItemRarity.Epic, ItemIconShape.Backpack, new Color(0.95f, 0.55f, 0.2f));
            s.cargoHauler.capacity = 20;

            return s;
        }

        /// <summary>Creates the example starting loadout that uses a set of items.</summary>
        public static InventoryLoadout CreateLoadout(Set s)
        {
            var l = ScriptableObject.CreateInstance<InventoryLoadout>();
            l.name = "DefaultLoadout";
            l.hotbar.Add(new InventoryLoadout.Entry(s.pistol, 1));
            l.hotbar.Add(new InventoryLoadout.Entry(s.smg, 1));
            l.hotbar.Add(new InventoryLoadout.Entry(s.shotgun, 1));
            l.hotbar.Add(new InventoryLoadout.Entry(s.blade, 1));
            l.hotbar.Add(new InventoryLoadout.Entry(s.medStim, 3));
            l.hotbar.Add(new InventoryLoadout.Entry(s.traumaKit, 1));

            l.main.Add(new InventoryLoadout.Entry(s.lightRounds, 120));
            l.main.Add(new InventoryLoadout.Entry(s.lightRounds, 45));
            l.main.Add(new InventoryLoadout.Entry(s.shells, 18));
            l.main.Add(new InventoryLoadout.Entry(s.scrap, 23));
            l.main.Add(new InventoryLoadout.Entry(s.dataShard, 2));
            l.main.Add(new InventoryLoadout.Entry(s.slingBag, 1));
            l.main.Add(new InventoryLoadout.Entry(s.cargoHauler, 1));

            var pack = new InventoryLoadout.EquippedBackpack { backpack = s.tacticalPack };
            pack.contents.Add(new InventoryLoadout.Entry(s.medStim, 2));
            pack.contents.Add(new InventoryLoadout.Entry(s.shells, 16));
            pack.contents.Add(new InventoryLoadout.Entry(s.dataShard, 3));
            pack.contents.Add(new InventoryLoadout.Entry(s.scrap, 12));
            l.backpacks.Add(pack);
            return l;
        }
    }
}
