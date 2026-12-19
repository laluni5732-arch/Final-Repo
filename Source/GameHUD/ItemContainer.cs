using System;
using UnityEngine;

namespace GameHUD;

public sealed class ItemContainer
{
	public enum TransferResult
	{
		Moved,
		Merged,
		Swapped,
		Nothing,
		Rejected
	}

	private readonly ItemStack[] _slots;

	public string Name { get; set; }

	public Func<ItemDefinition, bool> Filter { get; set; }

	public string RejectMessage { get; set; }

	public int Size => _slots.Length;

	public ItemStack this[int index] => _slots[index];

	public int UsedSlots
	{
		get
		{
			int num = 0;
			ItemStack[] slots = _slots;
			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] != null)
				{
					num++;
				}
			}
			return num;
		}
	}

	public event Action Changed;

	public ItemContainer(string name, int size, Func<ItemDefinition, bool> filter = null, string rejectMessage = null)
	{
		Name = name;
		_slots = new ItemStack[Mathf.Max(0, size)];
		Filter = filter;
		RejectMessage = rejectMessage ?? "That doesn't fit there";
	}

	public bool Accepts(ItemDefinition def)
	{
		if (!(def == null) && Filter != null)
		{
			return Filter(def);
		}
		return true;
	}

	public bool Accepts(ItemStack stack)
	{
		if (stack != null)
		{
			return Accepts(stack.Item);
		}
		return true;
	}

	public void Set(int index, ItemStack stack)
	{
		_slots[index] = stack;
		MarkChanged();
	}

	public void MarkChanged()
	{
		this.Changed?.Invoke();
	}

	public int FirstEmpty()
	{
		for (int i = 0; i < _slots.Length; i++)
		{
			if (_slots[i] == null)
			{
				return i;
			}
		}
		return -1;
	}

	public int CountOf(ItemDefinition def)
	{
		int num = 0;
		ItemStack[] slots = _slots;
		foreach (ItemStack itemStack in slots)
		{
			if (itemStack != null && itemStack.Item == def)
			{
				num += itemStack.Count;
			}
		}
		return num;
	}

	public bool Merge(ItemStack stack)
	{
		if (stack == null || !stack.Item.IsStackable || !Accepts(stack))
		{
			return stack == null;
		}
		bool flag = false;
		for (int i = 0; i < _slots.Length; i++)
		{
			if (stack.Count <= 0)
			{
				break;
			}
			ItemStack itemStack = _slots[i];
			if (itemStack != null && itemStack.CanMergeWith(stack) && itemStack.SpaceLeft > 0)
			{
				int num = Mathf.Min(itemStack.SpaceLeft, stack.Count);
				itemStack.Count += num;
				stack.Count -= num;
				flag = true;
			}
		}
		if (flag)
		{
			MarkChanged();
		}
		return stack.Count <= 0;
	}

	public bool PlaceInEmpty(ItemStack stack)
	{
		if (stack == null || stack.Count <= 0 || !Accepts(stack))
		{
			return false;
		}
		int num = FirstEmpty();
		if (num < 0)
		{
			return false;
		}
		Set(num, stack);
		return true;
	}

	public bool TryAdd(ItemStack stack)
	{
		if (Accepts(stack))
		{
			if (!Merge(stack))
			{
				return PlaceInEmpty(stack);
			}
			return true;
		}
		return false;
	}

	public int Remove(ItemDefinition def, int amount)
	{
		int num = 0;
		int num2 = _slots.Length - 1;
		while (num2 >= 0 && num < amount)
		{
			ItemStack itemStack = _slots[num2];
			if (itemStack != null && !(itemStack.Item != def))
			{
				int num3 = Mathf.Min(itemStack.Count, amount - num);
				itemStack.Count -= num3;
				num += num3;
				if (itemStack.Count <= 0)
				{
					_slots[num2] = null;
				}
			}
			num2--;
		}
		if (num > 0)
		{
			MarkChanged();
		}
		return num;
	}

	public static TransferResult Transfer(ItemContainer from, int fromIndex, ItemContainer to, int toIndex, int amount)
	{
		ItemStack itemStack = from[fromIndex];
		if (itemStack == null || (from == to && fromIndex == toIndex))
		{
			return TransferResult.Nothing;
		}
		amount = Mathf.Clamp(amount, 1, itemStack.Count);
		bool flag = amount >= itemStack.Count;
		ItemStack itemStack2 = to[toIndex];
		if (!to.Accepts(itemStack))
		{
			return TransferResult.Rejected;
		}
		if (itemStack2 == null)
		{
			if (flag)
			{
				from._slots[fromIndex] = null;
				to._slots[toIndex] = itemStack;
			}
			else
			{
				to._slots[toIndex] = itemStack.Split(amount);
			}
			from.MarkChanged();
			if (to != from)
			{
				to.MarkChanged();
			}
			return TransferResult.Moved;
		}
		if (itemStack2.CanMergeWith(itemStack))
		{
			int num = Mathf.Min(amount, itemStack2.SpaceLeft);
			if (num <= 0)
			{
				return TransferResult.Nothing;
			}
			itemStack2.Count += num;
			itemStack.Count -= num;
			if (itemStack.Count <= 0)
			{
				from._slots[fromIndex] = null;
			}
			from.MarkChanged();
			if (to != from)
			{
				to.MarkChanged();
			}
			return TransferResult.Merged;
		}
		if (!flag)
		{
			return TransferResult.Nothing;
		}
		if (!from.Accepts(itemStack2))
		{
			return TransferResult.Rejected;
		}
		from._slots[fromIndex] = itemStack2;
		to._slots[toIndex] = itemStack;
		from.MarkChanged();
		if (to != from)
		{
			to.MarkChanged();
		}
		return TransferResult.Swapped;
	}
}
