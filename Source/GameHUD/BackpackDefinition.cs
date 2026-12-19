using System.Text;
using UnityEngine;

namespace GameHUD;

[CreateAssetMenu(menuName = "Game HUD/Backpack", fileName = "New Backpack", order = 3)]
public class BackpackDefinition : ItemDefinition
{
	[Header("Backpack")]
	[Min(1f)]
	[Tooltip("Number of slots in this backpack's own inventory.")]
	public int capacity = 12;

	public override ItemCategory Category => ItemCategory.Backpack;

	public override void AppendStats(StringBuilder sb)
	{
		sb.Append("Storage  ").Append(capacity).Append(" slots\n");
	}

	protected override void OnValidate()
	{
		maxStack = 1;
		category = ItemCategory.Backpack;
		capacity = Mathf.Max(1, capacity);
	}
}
