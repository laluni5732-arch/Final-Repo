using Devices;
using GameHUD;
using UnityEngine;

namespace Story;

[CreateAssetMenu(menuName = "Story/Memory Chip", fileName = "Chip_", order = 40)]
public class MemoryChipDefinition : UsableItemDefinition
{
	[Tooltip("Which recording is on the chip (MemoryLibrary id: med-0001, crash-night, med-0002, test-facility, her, him).")]
	public string memoryId = "med-0001";

	public MemoryRecord Record => MemoryLibrary.Get(memoryId);

	public override float UseTime => 2.4f;

	public override bool CanUse(PlayerInventory user, out string reason)
	{
		reason = null;
		if (Record == null)
		{
			reason = "This chip is blank.";
			return false;
		}
		if (IntroCinematic.Playing || MemoryChooser.IsOpen || StoryFinale.Choosing)
		{
			reason = "Not now.";
			return false;
		}
		if (PhoneCall.Busy)
		{
			reason = "Finish your call first.";
			return false;
		}
		PlayerHealth playerHealth = ((user != null) ? user.GetComponent<PlayerHealth>() : null);
		if (playerHealth != null && !playerHealth.IsAlive)
		{
			reason = "Not now.";
			return false;
		}
		if (StoryMissions.InFight)
		{
			reason = "Not in the middle of a fight.";
			return false;
		}
		return true;
	}

	public override void Use(PlayerInventory user, ItemStack stack)
	{
		MemoryRecord record = Record;
		if (record != null)
		{
			MemoryChooser.Open(record);
		}
	}
}
