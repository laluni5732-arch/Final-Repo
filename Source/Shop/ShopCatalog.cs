using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Shop;

[CreateAssetMenu(menuName = "Shop/Shop Catalog", fileName = "New Shop Catalog")]
public class ShopCatalog : ScriptableObject
{
	[Serializable]
	public class Entry
	{
		public ItemDefinition item;

		[Min(1f)]
		[Tooltip("Items the player gets per purchase (e.g. 30 rounds).")]
		public int amount = 1;

		[Min(0f)]
		[Tooltip("Price of one purchase, taken from the player's bank account.")]
		public long price = 100L;

		[Min(0f)]
		[Tooltip("Only sold to hunters of at least this level (0 = the item's own Required Level).")]
		public int requiredLevel;

		public int RequiredLevel => Math.Max(requiredLevel, (item != null) ? item.requiredLevel : 0);

		public string Title
		{
			get
			{
				if (!(item == null))
				{
					if (amount <= 1)
					{
						return item.DisplayName;
					}
					return $"{item.DisplayName} x{amount}";
				}
				return "(empty)";
			}
		}
	}

	public enum ShopTab
	{
		All,
		Ammo,
		Health,
		Weapons,
		Gear,
		Other,
		Trinkets
	}

	public string shopName = "KIT & AMMO";

	[TextArea(1, 3)]
	public string tagline = "Ammo, meds and hardware. Paid straight from your VaultLine account.";

	[Tooltip("Main colour of the shop window, kiosk screen and minimap icon.")]
	public Color accent = new Color(1f, 0.71f, 0.28f);

	public List<Entry> entries = new List<Entry>();

	public const string DefaultPath = "Shop/DefaultCatalog";

	private static ShopCatalog _default;

	public static ShopCatalog Default
	{
		get
		{
			if (_default != null)
			{
				return _default;
			}
			_default = Resources.Load<ShopCatalog>("Shop/DefaultCatalog");
			List<ItemDefinition> items;
			if (_default == null)
			{
				items = new List<ItemDefinition>();
				InventoryLoadout inventoryLoadout = Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
				if (inventoryLoadout == null)
				{
					inventoryLoadout = DemoItems.RuntimeLoadout;
				}
				foreach (InventoryLoadout.Entry item in inventoryLoadout.hotbar)
				{
					Take(item.item);
				}
				foreach (InventoryLoadout.Entry item2 in inventoryLoadout.main)
				{
					Take(item2.item);
				}
				foreach (InventoryLoadout.EquippedBackpack backpack in inventoryLoadout.backpacks)
				{
					if (backpack == null)
					{
						continue;
					}
					Take(backpack.backpack);
					foreach (InventoryLoadout.Entry content in backpack.contents)
					{
						Take(content.item);
					}
				}
				_default = FromItems(items);
				_default.hideFlags = HideFlags.DontSave;
			}
			return _default;
			void Take(ItemDefinition d)
			{
				if (d != null && !items.Contains(d))
				{
					items.Add(d);
				}
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_default = null;
	}

	public static ShopCatalog FromItems(IEnumerable<ItemDefinition> items)
	{
		ShopCatalog shopCatalog = ScriptableObject.CreateInstance<ShopCatalog>();
		shopCatalog.name = "Runtime Shop Catalog";
		foreach (ItemDefinition item in items)
		{
			if (!(item == null) && item.Category != ItemCategory.Material && item.Category != ItemCategory.Misc)
			{
				int num = ((item.Category != ItemCategory.Ammo) ? 1 : Mathf.Min(item.maxStack, 30));
				shopCatalog.entries.Add(new Entry
				{
					item = item,
					amount = num,
					price = SuggestedPrice(item) * num
				});
			}
		}
		shopCatalog.entries.Sort((Entry a, Entry b) => Tab(a.item).CompareTo(Tab(b.item)));
		return shopCatalog;
	}

	public static long SuggestedPrice(ItemDefinition d)
	{
		float num = 1f + (float)d.rarity * 0.75f;
		return Math.Max(1L, (long)Mathf.Round(d.Category switch
		{
			ItemCategory.Ammo => 1.5f, 
			ItemCategory.Consumable => (d is ConsumableDefinition consumableDefinition) ? (40f + consumableDefinition.healAmount * 1.5f) : 60f, 
			ItemCategory.Weapon => 1500f, 
			ItemCategory.Backpack => (d is BackpackDefinition backpackDefinition) ? ((float)backpackDefinition.capacity * 60f) : 600f, 
			ItemCategory.Tool => 400f, 
			ItemCategory.Trinket => 1500f, 
			_ => 50f, 
		} * num));
	}

	public static ShopTab Tab(ItemDefinition d)
	{
		if (d == null)
		{
			return ShopTab.Other;
		}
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
		if (tab == ShopTab.All)
		{
			return true;
		}
		foreach (Entry entry in entries)
		{
			if (entry?.item != null && Tab(entry.item) == tab)
			{
				return true;
			}
		}
		return false;
	}
}
