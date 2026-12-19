using System;
using System.Collections.Generic;
using Bounties;
using Districts;
using Progression;
using UnityEngine;
using Voices;

namespace Devices;

public static class StoryContacts
{
	public const string Collector = "collector";

	public const string Dispatch = "hsc-dispatch";

	public const string Kalisky = "dr-kalisky";

	public const long MedicalDebt = 100000000L;

	public static Func<IEnumerable<CallLine>> CollectorStory;

	private const string DebtSpoken = "Your balance has barely moved. Minus pocket change. Why are you calling me?";

	private const string DebtMovingSpoken = "Your balance is moving. Not fast enough. Why are you calling me?";

	private const string DebtClearedSpoken = "Your account is clear. Don't get comfortable. Maintenance isn't free.";

	internal static IEnumerable<Contact> Presets()
	{
		yield return new Contact
		{
			id = "collector",
			name = "The Collector",
			role = "HSC Debt Recovery",
			number = "HSC-0000-REC",
			accent = new Color(1f, 0.32f, 0.38f),
			voice = VoiceCast.Collector,
			startsKnown = true,
			onPlayerCall = (Contact c) => CollectorCall(),
			voicemailGreeting = "You don't call me. I call you."
		};
		yield return new Contact
		{
			id = "hsc-dispatch",
			name = "HSC Dispatch",
			role = "Bounty contract desk",
			number = "HSC-4472-BTY",
			accent = new Color(0.3f, 0.85f, 1f),
			voice = VoiceCast.HscDispatch,
			startsKnown = true,
			onPlayerCall = (Contact c) => DispatchCall(),
			voicemailGreeting = "H.S.C. Dispatch. All operators are busy. Contracts can be accepted in the H.S.C. app."
		};
		yield return new Contact
		{
			id = "dr-kalisky",
			name = "Dr. Kalisky",
			role = "HSC Medical // your surgeon",
			number = "HSC-MED-0001",
			accent = new Color(0.5f, 1f, 0.7f),
			voice = VoiceCast.DrKalisky,
			startsKnown = true,
			onPlayerCall = (Contact c) => KaliskyCall(),
			voicemailGreeting = "Dr. Kalisky's office. Patients, please keep your weekly maintenance appointment."
		};
	}

	private static IEnumerable<CallLine> CollectorCall()
	{
		try
		{
			IEnumerable<CallLine> enumerable = CollectorStory?.Invoke();
			if (enumerable != null)
			{
				return enumerable;
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		List<CallLine> list = new List<CallLine>();
		DebtLedger debtLedger = HscDebt.Ledger(NetAccounts.Current);
		string text = "$" + (debtLedger?.owed ?? 100000000).ToString("N0");
		if (debtLedger != null && debtLedger.IsCleared)
		{
			list.Add(CallLine.Them("Your account is clear. Don't get comfortable. Maintenance isn't free.", "Your account is clear. Don't get comfortable. Maintenance isn't free."));
			list.Add(CallLine.Me("Understood."));
			return list;
		}
		if (!ContactsBook.HasFlag("collector-first-call"))
		{
			list.Add(CallLine.Them("Calling me already? Cute. You know what you owe."));
			list.Add(CallLine.Me("A hundred million. For a life I didn't ask to keep."));
			list.Add(CallLine.Them("For a life we gave back. Bring in bounties and the number goes down. Stop, and we shut you down."));
			return list;
		}
		switch (UnityEngine.Random.Range(0, 3))
		{
		case 0:
			if (debtLedger != null && debtLedger.Progress >= 0.01f)
			{
				list.Add(CallLine.Them("Your balance is down to " + text + ". Moving, not fast enough. Why are you calling me?", "Your balance is moving. Not fast enough. Why are you calling me?"));
			}
			else
			{
				list.Add(CallLine.Them("Your balance is still " + text + ", minus pocket change. Why are you calling me?", "Your balance has barely moved. Minus pocket change. Why are you calling me?"));
			}
			list.Add(CallLine.Me("Just checking you're still there."));
			list.Add(CallLine.Them("Always. Get back to work."));
			break;
		case 1:
			list.Add(CallLine.Them("Every minute on this line is a minute you're not hunting."));
			list.Add(CallLine.Me("I'm on it."));
			break;
		default:
			list.Add(CallLine.Them("H.S.C. is here for all your needs. Right now, H.S.C. needs a bounty."));
			list.Add(CallLine.Me("Understood."));
			break;
		}
		return list;
	}

	private static IEnumerable<CallLine> DispatchCall()
	{
		List<CallLine> list = new List<CallLine>();
		BountyManager instance = BountyManager.Instance;
		BountyDefinition bountyDefinition = ((instance != null) ? instance.Tracked : null);
		if (bountyDefinition != null)
		{
			ContractState contractState = BountyManager.StateOf(bountyDefinition);
			string[] array = DispatchLines(bountyDefinition);
			list.Add(CallLine.Them(array[0]));
			list.Add(CallLine.Them((contractState == ContractState.TargetDown) ? array[1] : array[2]));
		}
		else
		{
			list.Add(CallLine.Them("H.S.C. Dispatch. You have no active contract."));
			if (PlayerProgress.Level < CityZones.Get(ZoneId.Subs).requiredLevel)
			{
				list.Add(CallLine.Them(SubsLine(CityZones.Get(ZoneId.Subs).requiredLevel)));
			}
			else
			{
				list.Add(CallLine.Them("Open the H.S.C. app on your armband to accept one. Start with the Subs. The targets there won't kill you. Probably."));
			}
		}
		return list;
	}

	private static string[] DispatchLines(BountyDefinition def)
	{
		return new string[3]
		{
			"H.S.C. Dispatch. Your active contract is " + def.subjectName + ", in " + def.ZoneName + ".",
			"Target is down. Pick up the body and bring it to any police front desk to get paid.",
			"Recommended level " + def.RecommendedLevel + ". Follow your waypoint. Don't die, it's bad for business."
		};
	}

	private static string SubsLine(int level)
	{
		return "Warrants start in the Subs, and the Subs don't let in hunters under level " + level + ". Take H.S.C. gigs downtown until then. Look for the amber beacons.";
	}

	private static IEnumerable<CallLine> KaliskyCall()
	{
		return new CallLine[5]
		{
			CallLine.Them("Ah, my patient. How is the new body treating you?"),
			CallLine.Me("I keep remembering things. A crash. A little girl."),
			CallLine.Them("Phantom memories. Very common after reconstruction. Come in for your weekly maintenance and they'll go away."),
			CallLine.Me("And if I don't want them to go away?"),
			CallLine.Them("Everyone wants them to go away. Eventually.")
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Script()
	{
		VoiceProfile col = VoiceCast.OverArmband(VoiceCast.Collector);
		VoiceProfile dis = VoiceCast.OverArmband(VoiceCast.HscDispatch);
		VoiceProfile kal = VoiceCast.OverArmband(VoiceCast.DrKalisky);
		VoiceProfile me = VoiceCast.Player;
		yield return new ScriptedLine(col, "You don't call me. I call you.", null, "Contacts: Collector voicemail");
		yield return new ScriptedLine(col, "Calling me already? Cute. You know what you owe.", null, "Contacts: Collector");
		yield return new ScriptedLine(me, "A hundred million. For a life I didn't ask to keep.", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "For a life we gave back. Bring in bounties and the number goes down. Stop, and we shut you down.", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "Your balance has barely moved. Minus pocket change. Why are you calling me?", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "Your balance is moving. Not fast enough. Why are you calling me?", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "Your account is clear. Don't get comfortable. Maintenance isn't free.", null, "Contacts: Collector");
		yield return new ScriptedLine(me, "Just checking you're still there.", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "Always. Get back to work.", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "Every minute on this line is a minute you're not hunting.", null, "Contacts: Collector");
		yield return new ScriptedLine(me, "I'm on it.", null, "Contacts: Collector");
		yield return new ScriptedLine(col, "H.S.C. is here for all your needs. Right now, H.S.C. needs a bounty.", null, "Contacts: Collector");
		yield return new ScriptedLine(me, "Understood.", null, "Contacts: Collector");
		yield return new ScriptedLine(dis, "H.S.C. Dispatch. All operators are busy. Contracts can be accepted in the H.S.C. app.", null, "Contacts: Dispatch");
		yield return new ScriptedLine(dis, "H.S.C. Dispatch. You have no active contract.", null, "Contacts: Dispatch");
		BountyDefinition[] array = Resources.LoadAll<BountyDefinition>("Bounties");
		foreach (BountyDefinition def in array)
		{
			if (!(def == null))
			{
				string[] array2 = DispatchLines(def);
				foreach (string text in array2)
				{
					yield return new ScriptedLine(dis, text, null, "Contacts: Dispatch (" + def.subjectName + ")");
				}
			}
		}
		yield return new ScriptedLine(dis, SubsLine(CityZones.Get(ZoneId.Subs).requiredLevel), null, "Contacts: Dispatch");
		yield return new ScriptedLine(dis, "Open the H.S.C. app on your armband to accept one. Start with the Subs. The targets there won't kill you. Probably.", null, "Contacts: Dispatch");
		yield return new ScriptedLine(kal, "Dr. Kalisky's office. Patients, please keep your weekly maintenance appointment.", null, "Contacts: Kalisky");
		yield return new ScriptedLine(kal, "Ah, my patient. How is the new body treating you?", null, "Contacts: Kalisky");
		yield return new ScriptedLine(me, "I keep remembering things. A crash. A little girl.", null, "Contacts: Kalisky");
		yield return new ScriptedLine(kal, "Phantom memories. Very common after reconstruction. Come in for your weekly maintenance and they'll go away.", null, "Contacts: Kalisky");
		yield return new ScriptedLine(me, "And if I don't want them to go away?", null, "Contacts: Kalisky");
		yield return new ScriptedLine(kal, "Everyone wants them to go away. Eventually.", null, "Contacts: Kalisky");
	}
}
