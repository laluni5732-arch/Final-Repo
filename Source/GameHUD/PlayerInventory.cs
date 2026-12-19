using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace GameHUD;

[DisallowMultipleComponent]
public class PlayerInventory : MonoBehaviour
{
	[Header("Sizes")]
	[Range(1f, 10f)]
	public int hotbarSize = 9;

	[Min(1f)]
	public int mainSize = 30;

	[Range(1f, 4f)]
	[Tooltip("How many backpacks can be equipped at once.")]
	public int backpackSlots = 2;

	[Range(1f, 6f)]
	[Tooltip("How many trinkets can be worn at once.")]
	public int trinketSlots = 3;

	[Header("Starting items")]
	[Tooltip("If empty: Resources/GameHUD/DefaultLoadout is used, then the built-in demo loadout.")]
	public InventoryLoadout loadout;

	public bool useDemoLoadoutIfEmpty = true;

	public static PlayerInventory Local { get; private set; }

	public ItemContainer Hotbar { get; private set; }

	public ItemContainer Main { get; private set; }

	public ItemContainer Backpacks { get; private set; }

	public ItemContainer Trinkets { get; private set; }

	public int SelectedIndex { get; private set; }

	public ItemStack SelectedStack => Hotbar[SelectedIndex];

	public event Action<int> SelectionChanged;

	private void Awake()
	{
		Hotbar = new ItemContainer("Hotbar", hotbarSize);
		Main = new ItemContainer("Inventory", mainSize);
		Backpacks = new ItemContainer("Backpacks", backpackSlots, (ItemDefinition d) => d is BackpackDefinition, "Only backpacks go in backpack slots");
		Trinkets = new ItemContainer("Trinkets", trinketSlots, (ItemDefinition d) => d is TrinketDefinition, "Only trinkets go in trinket slots");
		InventoryLoadout inventoryLoadout = loadout;
		if (inventoryLoadout == null)
		{
			inventoryLoadout = Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
		}
		if (inventoryLoadout == null && useDemoLoadoutIfEmpty)
		{
			inventoryLoadout = DemoItems.RuntimeLoadout;
		}
		if (inventoryLoadout != null)
		{
			ApplyLoadout(inventoryLoadout);
		}
	}

	private void OnEnable()
	{
		Local = this;
	}

	private void OnDisable()
	{
		if (Local == this)
		{
			Local = null;
		}
	}

	public void ApplyLoadout(InventoryLoadout l)
	{
		foreach (InventoryLoadout.Entry item in l.hotbar)
		{
			Give(Hotbar, item.item, item.count);
		}
		foreach (InventoryLoadout.Entry item2 in l.main)
		{
			Give(Main, item2.item, item2.count);
		}
		for (int i = 0; i < l.backpacks.Count && i < Backpacks.Size; i++)
		{
			InventoryLoadout.EquippedBackpack equippedBackpack = l.backpacks[i];
			if (equippedBackpack == null || equippedBackpack.backpack == null)
			{
				continue;
			}
			ItemStack itemStack = new ItemStack(equippedBackpack.backpack);
			foreach (InventoryLoadout.Entry content in equippedBackpack.contents)
			{
				Give(itemStack.Contents, content.item, content.count);
			}
			Backpacks.Set(i, itemStack);
		}
	}

	private void Give(ItemContainer preferred, ItemDefinition item, int count)
	{
		if (item == null)
		{
			return;
		}
		count = Mathf.Max(1, count);
		while (count > 0)
		{
			ItemStack itemStack = new ItemStack(item, Mathf.Min(count, item.maxStack));
			count -= itemStack.Count;
			if (!preferred.PlaceInEmpty(itemStack) && !TryAdd(itemStack))
			{
				Debug.LogWarning($"[GameHUD] No room for {itemStack} from the loadout.");
				break;
			}
		}
	}

	public IEnumerable<ItemContainer> Storage()
	{
		yield return Hotbar;
		yield return Main;
		for (int i = 0; i < Backpacks.Size; i++)
		{
			if (Backpacks[i]?.Contents != null)
			{
				yield return Backpacks[i].Contents;
			}
		}
	}

	public int Count(ItemDefinition item)
	{
		if (item == null)
		{
			return 0;
		}
		int num = 0;
		foreach (ItemContainer item2 in Storage())
		{
			num += item2.CountOf(item);
		}
		return num;
	}

	public int Consume(ItemDefinition item, int amount)
	{
		if (item == null || amount <= 0)
		{
			return 0;
		}
		int num = 0;
		for (int i = 0; i < Backpacks.Size; i++)
		{
			if (num >= amount)
			{
				break;
			}
			if (Backpacks[i]?.Contents != null)
			{
				num += Backpacks[i].Contents.Remove(item, amount - num);
			}
		}
		if (num < amount)
		{
			num += Main.Remove(item, amount - num);
		}
		if (num < amount)
		{
			num += Hotbar.Remove(item, amount - num);
		}
		return num;
	}

	public ItemContainer BackpackContents(int slot)
	{
		if (slot < 0 || slot >= Backpacks.Size)
		{
			return null;
		}
		return Backpacks[slot]?.Contents;
	}

	private static bool PrefersHotbar(ItemDefinition d)
	{
		if (d.Category != ItemCategory.Weapon && d.Category != ItemCategory.Consumable)
		{
			return d.Category == ItemCategory.Tool;
		}
		return true;
	}

	public bool TryAdd(ItemStack stack)
	{
		if (stack == null || stack.Count <= 0)
		{
			return true;
		}
		if (stack.Item is BackpackDefinition && Backpacks.PlaceInEmpty(stack))
		{
			return true;
		}
		if (stack.Item is TrinketDefinition && Trinkets.CountOf(stack.Item) == 0 && Trinkets.PlaceInEmpty(stack))
		{
			HUDMessages.Show("Equipped " + stack.Item.DisplayName, HUDTheme.Accent);
			return true;
		}
		if (stack.Item.IsStackable)
		{
			foreach (ItemContainer item in Storage())
			{
				if (item.Merge(stack))
				{
					return true;
				}
			}
		}
		if (PrefersHotbar(stack.Item) && Hotbar.PlaceInEmpty(stack))
		{
			return true;
		}
		if (Main.PlaceInEmpty(stack))
		{
			return true;
		}
		for (int i = 0; i < Backpacks.Size; i++)
		{
			if (Backpacks[i]?.Contents != null && Backpacks[i].Contents.PlaceInEmpty(stack))
			{
				return true;
			}
		}
		return Hotbar.PlaceInEmpty(stack);
	}

	public bool TryAdd(ItemDefinition item, int count = 1)
	{
		while (count > 0)
		{
			ItemStack itemStack = new ItemStack(item, Mathf.Min(count, item.maxStack));
			count -= itemStack.Count;
			if (!TryAdd(itemStack))
			{
				return false;
			}
		}
		return true;
	}

	public void Select(int index)
	{
		index = (index % Hotbar.Size + Hotbar.Size) % Hotbar.Size;
		if (index != SelectedIndex)
		{
			SelectedIndex = index;
			this.SelectionChanged?.Invoke(index);
		}
	}

	public void SelectNext()
	{
		Select(SelectedIndex + 1);
	}

	public void SelectPrevious()
	{
		Select(SelectedIndex - 1);
	}

	public bool QuickMove(ItemContainer from, int index, ItemContainer openBackpack)
	{
		ItemStack itemStack = from?[index];
		if (itemStack == null)
		{
			return false;
		}
		List<ItemContainer> list = new List<ItemContainer>();
		if (from == Hotbar)
		{
			list.Add(Main);
			AddBackpackStorage(list, openBackpack);
		}
		else if (from == Main)
		{
			if (itemStack.Item is BackpackDefinition)
			{
				list.Add(Backpacks);
			}
			else if (itemStack.Item is TrinketDefinition && from != Trinkets)
			{
				list.Add(Trinkets);
			}
			else
			{
				AddBackpackStorage(list, openBackpack);
				list.Add(Hotbar);
			}
		}
		else
		{
			list.Add(Main);
			list.Add(Hotbar);
		}
		int count = itemStack.Count;
		from.Set(index, null);
		foreach (ItemContainer item in list)
		{
			if (item != from && item.TryAdd(itemStack))
			{
				return true;
			}
		}
		from.Set(index, itemStack);
		if (itemStack.Count == count)
		{
			Deny("No room");
			return false;
		}
		return true;
	}

	private void AddBackpackStorage(List<ItemContainer> list, ItemContainer first)
	{
		if (first != null)
		{
			list.Add(first);
		}
		for (int i = 0; i < Backpacks.Size; i++)
		{
			ItemContainer itemContainer = Backpacks[i]?.Contents;
			if (itemContainer != null && itemContainer != first)
			{
				list.Add(itemContainer);
			}
		}
	}

	public bool TryEquip(ItemContainer from, int index)
	{
		ItemStack itemStack = from?[index];
		if (itemStack == null)
		{
			return false;
		}
		if (itemStack.Item is BackpackDefinition)
		{
			if (from == Backpacks)
			{
				from.Set(index, null);
				if (Main.PlaceInEmpty(itemStack) || Hotbar.PlaceInEmpty(itemStack))
				{
					HUDAudio.Play(HUDAudio.UIClick, 0.8f);
					return true;
				}
				from.Set(index, itemStack);
				Deny("No room to unequip");
				return false;
			}
			int num = Backpacks.FirstEmpty();
			ItemContainer.TransferResult transferResult = ItemContainer.Transfer(from, index, Backpacks, (num >= 0) ? num : 0, itemStack.Count);
			if (transferResult == ItemContainer.TransferResult.Moved || transferResult == ItemContainer.TransferResult.Swapped)
			{
				HUDAudio.Play(HUDAudio.UIClick, 0.8f);
				HUDMessages.Show("Equipped " + itemStack.Item.DisplayName, HUDTheme.Accent);
				return true;
			}
			return false;
		}
		if (itemStack.Item is TrinketDefinition)
		{
			if (from == Trinkets)
			{
				from.Set(index, null);
				if (Main.PlaceInEmpty(itemStack) || Hotbar.PlaceInEmpty(itemStack))
				{
					HUDAudio.Play(HUDAudio.UIClick);
					return true;
				}
				from.Set(index, itemStack);
				Deny("No room to take it off");
				return false;
			}
			int num2 = Trinkets.FirstEmpty();
			ItemContainer.TransferResult transferResult2 = ItemContainer.Transfer(from, index, Trinkets, (num2 >= 0) ? num2 : 0, itemStack.Count);
			if (transferResult2 == ItemContainer.TransferResult.Moved || transferResult2 == ItemContainer.TransferResult.Swapped)
			{
				HUDAudio.Play(HUDAudio.UIClick);
				HUDMessages.Show("Equipped " + itemStack.Item.DisplayName, HUDTheme.Accent);
				return true;
			}
			return false;
		}
		if (from == Hotbar)
		{
			Select(index);
			return true;
		}
		int num3 = Hotbar.FirstEmpty();
		switch (ItemContainer.Transfer(from, index, Hotbar, (num3 >= 0) ? num3 : SelectedIndex, itemStack.Count))
		{
		case ItemContainer.TransferResult.Rejected:
			Deny(from.RejectMessage);
			return false;
		case ItemContainer.TransferResult.Nothing:
			return false;
		default:
			HUDAudio.Play(HUDAudio.UIClick);
			return true;
		}
	}

	public ItemPickup Drop(ItemContainer from, int index, int amount)
	{
		ItemStack itemStack = from?[index];
		if (itemStack == null)
		{
			return null;
		}
		ItemStack stack;
		if (amount >= itemStack.Count)
		{
			stack = itemStack;
			from.Set(index, null);
		}
		else
		{
			stack = itemStack.Split(amount);
			from.MarkChanged();
		}
		Camera camera = AimCamera();
		Transform transform = ((camera != null) ? camera.transform : base.transform);
		Vector3 position = transform.position + transform.forward * 0.7f - Vector3.up * 0.25f;
		Vector3 velocity = transform.forward * 3.5f + Vector3.up * 1.5f;
		return ItemPickup.Spawn(stack, position, velocity);
	}

	internal Camera AimCamera()
	{
		CityPlayerController component = GetComponent<CityPlayerController>();
		if (component != null && component.playerCamera != null)
		{
			return component.playerCamera;
		}
		Camera componentInChildren = GetComponentInChildren<Camera>();
		if (!(componentInChildren != null))
		{
			return Camera.main;
		}
		return componentInChildren;
	}

	private static void Deny(string msg)
	{
		HUDAudio.Play(HUDAudio.Deny);
		HUDMessages.Show(msg, HUDTheme.Hot);
	}
}
