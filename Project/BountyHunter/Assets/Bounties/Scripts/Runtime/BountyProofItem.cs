using System.Text;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Proof-of-kill item (a biometric tag) that dead bounties used to drop. Kills leave the whole body now (see
    /// <see cref="BountyBody"/>); tags still in inventories from older saves are kept and the police desk still takes
    /// them (hand one over to get paid). Created at runtime by the <see cref="BountyManager"/>, one per bounty.
    /// </summary>
    public class BountyProofItem : ItemDefinition
    {
        public string bountyId;
        public string caseNumber;

        public override ItemCategory Category => ItemCategory.Misc;

        public override void AppendStats(StringBuilder sb)
        {
            sb.Append("HSC case ").Append(caseNumber).Append('\n');
            sb.Append("Hand it over at a police station front desk to get paid\n");
        }

        public static BountyProofItem Create(BountyDefinition def)
        {
            var p = CreateInstance<BountyProofItem>();
            p.name = "Proof_" + def.Id;
            p.hideFlags = HideFlags.DontSave;
            p.bountyId = def.Id;
            p.caseNumber = def.caseNumber;
            p.displayName = $"{def.proofName}: {def.subjectName}";
            p.description = $"Biometric proof that {def.subjectName} ({def.DisplayAlias}) has been neutralized. Worth {Devices.Bank.Format(def.reward)} to the hunter holding the contract.";
            p.category = ItemCategory.Misc;
            p.rarity = ItemRarity.Legendary;
            p.maxStack = 5;
            p.iconShape = ItemIconShape.Tag;
            p.iconTint = new Color(1f, 0.25f, 0.35f);
            return p;
        }
    }
}
