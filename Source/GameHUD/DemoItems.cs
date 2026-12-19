using System.Collections.Generic;
using UnityEngine;

namespace GameHUD;

public static class DemoItems
{
	public sealed class Set
	{
		public ItemDefinition lightRounds;

		public ItemDefinition shells;

		public ItemDefinition scrap;

		public ItemDefinition dataShard;

		public WeaponDefinition pistol;

		public WeaponDefinition smg;

		public WeaponDefinition shotgun;

		public WeaponDefinition blade;

		public ConsumableDefinition medStim;

		public ConsumableDefinition traumaKit;

		public BackpackDefinition slingBag;

		public BackpackDefinition tacticalPack;

		public BackpackDefinition cargoHauler;

		public IEnumerable<ItemDefinition> All => new ItemDefinition[13]
		{
			lightRounds, shells, scrap, dataShard, pistol, smg, shotgun, blade, medStim, traumaKit,
			slingBag, tacticalPack, cargoHauler
		};
	}

	private static Set _runtime;

	private static InventoryLoadout _runtimeLoadout;

	public static InventoryLoadout RuntimeLoadout
	{
		get
		{
			if (_runtimeLoadout == null)
			{
				_runtime = CreateSet();
				_runtimeLoadout = CreateLoadout(_runtime);
				_runtimeLoadout.hideFlags = HideFlags.DontSave;
				foreach (ItemDefinition item in _runtime.All)
				{
					item.hideFlags = HideFlags.DontSave;
				}
			}
			return _runtimeLoadout;
		}
	}

	private static T Make<T>(string assetName, string display, string desc, ItemRarity rarity, ItemIconShape shape, Color tint, int maxStack = 1) where T : ItemDefinition
	{
		T val = ScriptableObject.CreateInstance<T>();
		val.name = assetName;
		val.displayName = display;
		val.description = desc;
		val.rarity = rarity;
		val.iconShape = shape;
		val.iconTint = tint;
		val.maxStack = maxStack;
		return val;
	}

	public static Set CreateSet()
	{
		Set set = new Set();
		set.lightRounds = Make<ItemDefinition>("Ammo_LightRounds", "Light Rounds", "Standard caseless rounds for pistols and SMGs.", ItemRarity.Common, ItemIconShape.Rounds, new Color(0.3f, 0.95f, 1f), 120);
		set.lightRounds.category = ItemCategory.Ammo;
		set.shells = Make<ItemDefinition>("Ammo_Shells", "Breach Shells", "12-gauge flechette shells.", ItemRarity.Common, ItemIconShape.Shells, new Color(0.95f, 0.25f, 0.3f), 48);
		set.shells.category = ItemCategory.Ammo;
		set.scrap = Make<ItemDefinition>("Material_Scrap", "Scrap Parts", "Salvaged servos, wiring and plating. Useful for crafting.", ItemRarity.Common, ItemIconShape.Gear, new Color(1f, 0.7f, 0.25f), 50);
		set.scrap.category = ItemCategory.Material;
		set.dataShard = Make<ItemDefinition>("Misc_DataShard", "Data Shard", "Encrypted corp data. Someone will pay for this.", ItemRarity.Epic, ItemIconShape.Shard, new Color(0.75f, 0.4f, 1f), 20);
		set.dataShard.category = ItemCategory.Misc;
		set.pistol = Make<WeaponDefinition>("Weapon_VoltPistol", "Volt Pistol", "Reliable semi-auto sidearm. Accurate at range.", ItemRarity.Uncommon, ItemIconShape.Pistol, new Color(0.25f, 0.95f, 1f));
		set.pistol.damage = 24f;
		set.pistol.fireRate = 5f;
		set.pistol.magazineSize = 12;
		set.pistol.reloadTime = 1.2f;
		set.pistol.spread = 0.4f;
		set.pistol.range = 120f;
		set.pistol.ammo = set.lightRounds;
		set.pistol.muzzleColor = new Color(0.4f, 0.9f, 1f);
		set.smg = Make<WeaponDefinition>("Weapon_StaticSMG", "Static SMG", "Full-auto bullet hose. Hold to fire.", ItemRarity.Rare, ItemIconShape.SMG, new Color(1f, 0.3f, 0.75f));
		set.smg.damage = 11f;
		set.smg.fireRate = 12f;
		set.smg.automatic = true;
		set.smg.magazineSize = 30;
		set.smg.reloadTime = 1.8f;
		set.smg.spread = 2f;
		set.smg.range = 80f;
		set.smg.ammo = set.lightRounds;
		set.smg.muzzleColor = new Color(1f, 0.45f, 0.85f);
		set.shotgun = Make<WeaponDefinition>("Weapon_BreacherShotgun", "Breacher Shotgun", "Pump-action door opener. Devastating up close.", ItemRarity.Epic, ItemIconShape.Shotgun, new Color(1f, 0.55f, 0.2f));
		set.shotgun.damage = 9f;
		set.shotgun.pellets = 8;
		set.shotgun.fireRate = 1.3f;
		set.shotgun.magazineSize = 6;
		set.shotgun.reloadTime = 2.4f;
		set.shotgun.spread = 5f;
		set.shotgun.range = 40f;
		set.shotgun.impactForce = 2f;
		set.shotgun.ammo = set.shells;
		set.shotgun.muzzleColor = new Color(1f, 0.65f, 0.3f);
		set.blade = Make<WeaponDefinition>("Weapon_MonoBlade", "Mono Blade", "Monomolecular edge. Never needs reloading.", ItemRarity.Legendary, ItemIconShape.Blade, new Color(1f, 0.3f, 0.5f));
		set.blade.melee = true;
		set.blade.damage = 40f;
		set.blade.fireRate = 2.2f;
		set.blade.range = 2.6f;
		set.blade.magazineSize = 0;
		set.blade.impactForce = 6f;
		set.blade.muzzleColor = new Color(1f, 0.35f, 0.55f);
		set.medStim = Make<ConsumableDefinition>("Consumable_MedStim", "Med Stim", "Fast-acting nano stim. Restores one health quarter.", ItemRarity.Common, ItemIconShape.Stim, new Color(0.35f, 1f, 0.55f), 5);
		set.medStim.healAmount = 25f;
		set.medStim.useTime = 0.7f;
		set.traumaKit = Make<ConsumableDefinition>("Consumable_TraumaKit", "Trauma Kit", "Full field surgery. Restores all four quarters.", ItemRarity.Uncommon, ItemIconShape.Medkit, new Color(0.95f, 0.22f, 0.3f), 3);
		set.traumaKit.healAmount = 100f;
		set.traumaKit.useTime = 2.5f;
		set.slingBag = Make<BackpackDefinition>("Backpack_SlingBag", "Sling Bag", "Small shoulder bag.", ItemRarity.Common, ItemIconShape.Backpack, new Color(0.45f, 0.55f, 0.7f));
		set.slingBag.capacity = 8;
		set.tacticalPack = Make<BackpackDefinition>("Backpack_TacticalPack", "Tactical Pack", "Modular military pack.", ItemRarity.Rare, ItemIconShape.Backpack, new Color(0.2f, 0.75f, 0.7f));
		set.tacticalPack.capacity = 12;
		set.cargoHauler = Make<BackpackDefinition>("Backpack_CargoHauler", "Cargo Hauler", "Huge frame pack for serious looting.", ItemRarity.Epic, ItemIconShape.Backpack, new Color(0.95f, 0.55f, 0.2f));
		set.cargoHauler.capacity = 20;
		return set;
	}

	public static InventoryLoadout CreateLoadout(Set s)
	{
		InventoryLoadout inventoryLoadout = ScriptableObject.CreateInstance<InventoryLoadout>();
		inventoryLoadout.name = "DefaultLoadout";
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.pistol, 1));
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.smg, 1));
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.shotgun, 1));
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.blade, 1));
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.medStim, 3));
		inventoryLoadout.hotbar.Add(new InventoryLoadout.Entry(s.traumaKit, 1));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.lightRounds, 120));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.lightRounds, 45));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.shells, 18));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.scrap, 23));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.dataShard, 2));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.slingBag, 1));
		inventoryLoadout.main.Add(new InventoryLoadout.Entry(s.cargoHauler, 1));
		InventoryLoadout.EquippedBackpack equippedBackpack = new InventoryLoadout.EquippedBackpack
		{
			backpack = s.tacticalPack
		};
		equippedBackpack.contents.Add(new InventoryLoadout.Entry(s.medStim, 2));
		equippedBackpack.contents.Add(new InventoryLoadout.Entry(s.shells, 16));
		equippedBackpack.contents.Add(new InventoryLoadout.Entry(s.dataShard, 3));
		equippedBackpack.contents.Add(new InventoryLoadout.Entry(s.scrap, 12));
		inventoryLoadout.backpacks.Add(equippedBackpack);
		return inventoryLoadout;
	}
}
