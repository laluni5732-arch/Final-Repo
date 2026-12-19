using Devices;
using GameHUD;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// A memory chip from the story. Use it from the hotbar (left click): the hunter slots it into the port on the
    /// wristband, where the armband's hologram comes out, then chooses to WATCH the memory as a film or LISTEN to
    /// it while playing on. The chip isn't used up: play it again whenever you like.
    /// </summary>
    [CreateAssetMenu(menuName = "Story/Memory Chip", fileName = "Chip_", order = 40)]
    public class MemoryChipDefinition : UsableItemDefinition
    {
        [Tooltip("Which recording is on the chip (MemoryLibrary id: med-0001, crash-night, med-0002, test-facility, her, him).")]
        public string memoryId = MemoryLibrary.Med0001;

        public MemoryRecord Record => MemoryLibrary.Get(memoryId);

        /// <summary>The slot-it-in animation (see the chip pose in <c>WeaponViewmodel</c>).</summary>
        public override float UseTime => 2.4f;

        public override bool CanUse(PlayerInventory user, out string reason)
        {
            reason = null;
            if (Record == null) { reason = "This chip is blank."; return false; }
            if (IntroCinematic.Playing || MemoryChooser.IsOpen || StoryFinale.Choosing) { reason = "Not now."; return false; }
            if (PhoneCall.Busy) { reason = "Finish your call first."; return false; }
            var hp = user != null ? user.GetComponent<PlayerHealth>() : null;
            if (hp != null && !hp.IsAlive) { reason = "Not now."; return false; }
            if (StoryMissions.InFight) { reason = "Not in the middle of a fight."; return false; }
            return true;
        }

        public override void Use(PlayerInventory user, ItemStack stack)
        {
            var rec = Record;
            if (rec == null) return;
            MemoryChooser.Open(rec);
        }
    }
}
