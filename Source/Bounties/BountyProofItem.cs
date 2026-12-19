using System.Text;
using Devices;
using GameHUD;
using UnityEngine;

namespace Bounties;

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
		BountyProofItem bountyProofItem = ScriptableObject.CreateInstance<BountyProofItem>();
		bountyProofItem.name = "Proof_" + def.Id;
		bountyProofItem.hideFlags = HideFlags.DontSave;
		bountyProofItem.bountyId = def.Id;
		bountyProofItem.caseNumber = def.caseNumber;
		bountyProofItem.displayName = def.proofName + ": " + def.subjectName;
		bountyProofItem.description = "Biometric proof that " + def.subjectName + " (" + def.DisplayAlias + ") has been neutralized. Worth " + Bank.Format(def.reward) + " to the hunter holding the contract.";
		bountyProofItem.category = ItemCategory.Misc;
		bountyProofItem.rarity = ItemRarity.Legendary;
		bountyProofItem.maxStack = 5;
		bountyProofItem.iconShape = ItemIconShape.Tag;
		bountyProofItem.iconTint = new Color(1f, 0.25f, 0.35f);
		return bountyProofItem;
	}
}
