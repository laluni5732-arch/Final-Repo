using System.Text;
using UnityEngine;

namespace GameHUD;

[CreateAssetMenu(menuName = "Game HUD/Item (Generic)", fileName = "New Item", order = 0)]
public class ItemDefinition : ScriptableObject
{
	public string displayName = "New Item";

	[TextArea(2, 4)]
	public string description;

	[Tooltip("Category for generic items. Weapon, consumable and backpack types always report their own.")]
	public ItemCategory category = ItemCategory.Misc;

	public ItemRarity rarity;

	[Min(1f)]
	public int maxStack = 1;

	[Header("Icon")]
	[Tooltip("Optional. If empty, an icon is painted in code from the shape + tint below.")]
	public Sprite icon;

	public ItemIconShape iconShape;

	public Color iconTint = new Color(0.2f, 0.9f, 1f);

	[Header("3D model")]
	[Tooltip("Optional: your own model (prefab / FBX) for this item, in your hands, in other players' hands and on the ground. Empty = the built-in model for its Icon Shape. Model it pointing along +Z (the barrel), 1 unit = 1 m. Add empty children to place the hands: \"RightHand\" and \"LeftHand\" where each fist closes on its handle (blue Z arrow = towards the back of the hand, green Y arrow = along the handle towards the thumb), and \"Muzzle\" at the barrel's end. Without them the built-in grips for the shape are used.")]
	public GameObject model;

	[Header("Shops")]
	[Min(0f)]
	[Tooltip("Shops only sell it to hunters of at least this level (0 or 1 = anyone).")]
	public int requiredLevel;

	public virtual ItemCategory Category => category;

	public string DisplayName
	{
		get
		{
			if (!string.IsNullOrEmpty(displayName))
			{
				return displayName;
			}
			return base.name;
		}
	}

	public bool IsStackable => maxStack > 1;

	public Sprite Icon
	{
		get
		{
			if (!(icon != null))
			{
				return ItemIcons.Get(this);
			}
			return icon;
		}
	}

	public bool LockedAt(int level)
	{
		if (requiredLevel > 1)
		{
			return level < requiredLevel;
		}
		return false;
	}

	public virtual void AppendStats(StringBuilder sb)
	{
		if (maxStack > 1)
		{
			sb.Append("Stacks to ").Append(maxStack).Append('\n');
		}
	}

	protected virtual void OnValidate()
	{
		maxStack = Mathf.Max(1, maxStack);
	}
}
