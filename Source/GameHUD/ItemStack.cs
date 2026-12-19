using UnityEngine;

namespace GameHUD;

public sealed class ItemStack
{
	public ItemDefinition Item { get; }

	public int Count { get; set; }

	public int Magazine { get; set; }

	public ItemContainer Contents { get; }

	public int SpaceLeft => Item.maxStack - Count;

	public ItemStack(ItemDefinition item, int count = 1)
	{
		Item = item;
		Count = Mathf.Clamp(count, 1, Mathf.Max(1, item.maxStack));
		if (item is WeaponDefinition weaponDefinition)
		{
			Magazine = (weaponDefinition.UsesMagazine ? weaponDefinition.magazineSize : 0);
		}
		if (item is BackpackDefinition backpackDefinition)
		{
			Contents = new ItemContainer(backpackDefinition.DisplayName, backpackDefinition.capacity, (ItemDefinition d) => !(d is BackpackDefinition), "Backpacks can't go inside other backpacks");
		}
	}

	public bool CanMergeWith(ItemStack other)
	{
		if (other != null && other != this && other.Item == Item)
		{
			return Item.maxStack > 1;
		}
		return false;
	}

	public ItemStack Split(int amount)
	{
		amount = Mathf.Clamp(amount, 1, Count - 1);
		Count -= amount;
		return new ItemStack(Item, amount);
	}

	public override string ToString()
	{
		if (Count <= 1)
		{
			return Item.DisplayName;
		}
		return $"{Item.DisplayName} x{Count}";
	}
}
