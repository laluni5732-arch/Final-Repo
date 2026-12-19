using System;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Shop;

public static class ShopService
{
	public static float PriceMultiplier = 1f;

	public static int PlayerLevel => CityZones.LocalLevel;

	public static event Action<ShopCatalog, ShopCatalog.Entry, int, long> Purchased;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		ShopService.Purchased = null;
		PriceMultiplier = 1f;
	}

	public static long PriceOf(ShopCatalog.Entry entry)
	{
		if (entry != null)
		{
			return Discounted(entry.price);
		}
		return 0L;
	}

	public static long Discounted(long listPrice)
	{
		if (listPrice > 0)
		{
			return Math.Max(1L, (long)Math.Round((double)listPrice * (double)Mathf.Clamp(PriceMultiplier, 0.1f, 2f)));
		}
		return 0L;
	}

	public static int SpaceFor(PlayerInventory inv, ItemDefinition item)
	{
		if (inv == null || item == null)
		{
			return 0;
		}
		long num = 0L;
		if (item is BackpackDefinition)
		{
			for (int i = 0; i < inv.Backpacks.Size; i++)
			{
				if (inv.Backpacks[i] == null)
				{
					num++;
				}
			}
		}
		if (item is TrinketDefinition && inv.Trinkets != null && inv.Trinkets.CountOf(item) == 0)
		{
			for (int j = 0; j < inv.Trinkets.Size; j++)
			{
				if (inv.Trinkets[j] == null)
				{
					num++;
				}
			}
		}
		foreach (ItemContainer item2 in inv.Storage())
		{
			if (!item2.Accepts(item))
			{
				continue;
			}
			for (int k = 0; k < item2.Size; k++)
			{
				ItemStack itemStack = item2[k];
				if (itemStack == null)
				{
					num += item.maxStack;
				}
				else if (itemStack.Item == item && item.IsStackable)
				{
					num += Mathf.Max(0, itemStack.SpaceLeft);
				}
			}
		}
		return (int)Math.Min(num, 2147483647L);
	}

	public static bool Locked(ShopCatalog.Entry entry)
	{
		if (entry != null && entry.RequiredLevel > 1)
		{
			return PlayerLevel < entry.RequiredLevel;
		}
		return false;
	}

	public static string CheckBuy(PlayerInventory inv, ShopCatalog.Entry entry, int quantity)
	{
		if (entry == null || entry.item == null)
		{
			return "That item isn't available.";
		}
		if (Locked(entry))
		{
			return "Reach level " + entry.RequiredLevel + " to buy this (you're level " + PlayerLevel + ").";
		}
		if (quantity < 1)
		{
			return "Pick how many to buy.";
		}
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			return "Sign in to VaultLine on your armband or laptop to pay.";
		}
		long num = PriceOf(entry) * quantity;
		if (current.balance < num)
		{
			return "Insufficient funds: you need " + Bank.Format(num - current.balance) + " more.";
		}
		if (inv == null)
		{
			return "No inventory to put it in.";
		}
		if (SpaceFor(inv, entry.item) < entry.amount * quantity)
		{
			return "Not enough room in your inventory.";
		}
		return null;
	}

	public static bool TryBuy(PlayerInventory inv, ShopCatalog catalog, ShopCatalog.Entry entry, int quantity, out string message)
	{
		message = CheckBuy(inv, entry, quantity);
		if (message != null)
		{
			return false;
		}
		ItemDefinition item = entry.item;
		int num = entry.amount * quantity;
		long num2 = PriceOf(entry) * quantity;
		string arg = ((catalog != null && !string.IsNullOrEmpty(catalog.shopName)) ? catalog.shopName : "Shop");
		string memo = $"{arg}: {item.DisplayName} x{num}";
		if (num2 > 0 && !Bank.TryWithdraw(NetAccounts.Current, num2, memo, out message))
		{
			return false;
		}
		int num3 = 0;
		int num4 = num;
		while (num4 > 0)
		{
			ItemStack itemStack = new ItemStack(item, Mathf.Min(num4, item.maxStack));
			num4 -= itemStack.Count;
			if (!inv.TryAdd(itemStack))
			{
				num3 += itemStack.Count;
				Camera camera = inv.AimCamera();
				Transform transform = ((camera != null) ? camera.transform : inv.transform);
				ItemPickup.Spawn(itemStack, transform.position + transform.forward * 0.6f, transform.forward * 1.5f + Vector3.up);
			}
		}
		message = $"Bought {item.DisplayName} x{num} for {Bank.Format(num2)}.";
		if (num3 > 0)
		{
			message += $" {num3} didn't fit and were dropped at your feet.";
		}
		ShopService.Purchased?.Invoke(catalog, entry, quantity, num2);
		return true;
	}
}
