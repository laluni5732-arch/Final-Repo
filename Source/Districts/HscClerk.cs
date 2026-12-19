using System.Collections.Generic;
using Bounties;
using Devices;
using UnityEngine;
using Voices;

namespace Districts;

public class HscClerk : StaffNpc
{
	private static readonly string[] BusyGreetings = new string[2] { "Welcome back to H.S.C. Your contract is still open. Our clients are patient. We are not.", "H.S.C. Headquarters. You already have a contract, hunter. Finish it and the board refreshes." };

	private static readonly string[] Greetings = new string[3] { "Welcome to Human Systems Check. Here for all your needs. How can H.S.C. serve you today?", "H.S.C. Bounty Division. The board is open. Pick a warrant and we'll locate the subject for you.", "Good evening. Every contract you close takes a little off your balance. Shall we begin?" };

	private const string NoTargetLine = "Nothing on the board you're cleared for yet. Level up in the Subs.";

	private const string TargetSpoken = "At your level? I have just the subject for you. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard.";

	private static readonly string[] AboutHsc = new string[2] { "Human Systems Check. Biotechnology, human augmentation, and since the wars, public safety. We rebuilt half this city's citizens. Including you.", "We were here before the wars and we'll be here after the next one. Synths, cyborgs, reconstructions: if it's human, or was, H.S.C. checks it." };

	private const string DebtSpoken = "Here's your reconstruction account. Every bounty and every mission you complete comes off it. You can pay toward it here too.";

	private const string DebtClearedSpoken = "Your reconstruction account is paid in full. H.S.C. thanks you for your service. Try not to need us again.";

	private static readonly string[] Farewells = new string[3] { "H.S.C. thanks you for your service.", "Here for all your needs.", "Don't keep the Collector waiting." };

	protected override StaffRole VoiceRole => StaffRole.Corporate;

	public override string Greeting()
	{
		if (BountyManager.ActiveContractCount > 0)
		{
			return StaffNpc.Pick(BusyGreetings);
		}
		return StaffNpc.Pick(Greetings);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		List<DialogOption> list = new List<DialogOption>();
		list.Add(new DialogOption("Show me the open contracts", delegate
		{
			d.Close();
			Armband.Open("HSC");
		}));
		list.Add(new DialogOption("Which target is right for me?", delegate
		{
			int localLevel = BossLevel.LocalLevel;
			BountyDefinition bountyDefinition = null;
			foreach (BountyDefinition item in BountyManager.Catalog)
			{
				if (!(item == null) && CityZones.LocalLevel >= item.RequiredLevel && (bountyDefinition == null || Mathf.Abs(BossLevel.Gap(item, localLevel)) < Mathf.Abs(BossLevel.Gap(bountyDefinition, localLevel))))
				{
					bountyDefinition = item;
				}
			}
			if (bountyDefinition == null)
			{
				d.Say("Nothing on the board you're cleared for yet. Level up in the Subs.");
			}
			else
			{
				d.Say($"At level {localLevel}? {bountyDefinition.subjectName}, in {bountyDefinition.ZoneName}. Recommended level {BossLevel.Of(bountyDefinition)}. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard.", "At your level? I have just the subject for you. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard.");
			}
		}));
		list.Add(new DialogOption("What is HSC?", delegate
		{
			d.Say(StaffNpc.Pick(AboutHsc));
		}));
		list.Add(Leave(d, Farewells));
		list.Insert(1, new DialogOption("How much of my debt have I paid off?", delegate
		{
			ShowDebt(d);
		}));
		return list;
	}

	private static void ShowDebt(NpcDialog d)
	{
		DebtLedger debtLedger = HscDebt.Ledger(NetAccounts.EnsureSignedIn());
		if (debtLedger == null)
		{
			d.Say("Here's your reconstruction account. Every bounty and every mission you complete comes off it. You can pay toward it here too.");
			return;
		}
		if (debtLedger.IsCleared)
		{
			d.Say("Your reconstruction account is paid in full. H.S.C. thanks you for your service. Try not to need us again.");
		}
		else
		{
			d.Say("Your reconstruction account shows " + Bank.Format(debtLedger.owed) + " outstanding. You've paid off " + Bank.Format(debtLedger.PaidTotal) + " so far, " + HscDebt.Percent(debtLedger.Progress) + ". Every bounty and every mission you complete comes off it.", "Here's your reconstruction account. Every bounty and every mission you complete comes off it. You can pay toward it here too.");
		}
		HscDebtWindow.Show();
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		bool flag = HumanFactory.Staff(Outfit.Suit, 9041).build == HumanBuild.Female;
		VoiceProfile voiceProfile = VoiceCast.Staff(StaffNpc.NameFor(Outfit.Suit, 9041, flag), flag, StaffRole.Corporate);
		List<string> list = new List<string>(BusyGreetings);
		list.AddRange(Greetings);
		list.AddRange(new string[2] { "Nothing on the board you're cleared for yet. Level up in the Subs.", "At your level? I have just the subject for you. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard." });
		list.AddRange(AboutHsc);
		list.Add("Here's your reconstruction account. Every bounty and every mission you complete comes off it. You can pay toward it here too.");
		list.Add("Your reconstruction account is paid in full. H.S.C. thanks you for your service. Try not to need us again.");
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(new VoiceProfile[1] { voiceProfile }, "City: HSC contracts clerk", list);
	}
}
