using System;
using System.Collections.Generic;
using Bounties;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using Voices;

namespace Districts;

public class PoliceOfficer : StaffNpc
{
	private const string OneTagSpoken = "That a tag I see? HSC said you were on it. Put it on the desk and I'll book 'em.";

	private const string TagsSpoken = "A stack of tags? Busy night, hunter. Put them on the desk one at a time.";

	private const string OneBodySpoken = "Is that who I think it is over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.";

	private const string BodiesSpoken = "More than one for me? Busy night, hunter. I'll book them one at a time.";

	private const string TrunkSpoken = "Got a body in your trunk? Carry it in here. I'm not walking out to the lot.";

	private const string AllBookedSpoken = "Subjects booked. The money's in your account. Don't spend it all at the casino.";

	private const string RefusedSpoken = "No can do, hunter. Get that sorted and come back.";

	private static readonly string[] HuntingGreetings = new string[3] { "Desk's open, but I can't pay out without a body. Bring them in and you get paid.", "No body, no payout. HSC rules, not mine.", "Still hunting? Bring the body in and the money's yours." };

	private static readonly string[] Greetings = new string[3] { "Precinct front desk. You here to turn someone in, or just out of the rain?", "Evening. Bounty payouts at this desk, complaints at the next one. Next one's closed.", "Hunters. Always walking in like they own the place. What do you need?" };

	private static readonly string[] BookedLeads = new string[3] { "{0}, booked and processed. ", "Prints match. That's our guy. ", "HSC confirms the ID. " };

	private static readonly string[] BookedSpoken = new string[3] { "Booked and processed. The payout's in your account.", "Prints match. That's our guy. The payout's in your account.", "HSC confirms the ID. The payout's in your account." };

	private const string OpenWarrantsSpoken = "HSC has warrants open at your clearance. Check the bounty app on your phone.";

	private const string NoWarrantsLine = "Nothing at your clearance right now.";

	private const string NextZoneSpoken = " Level up and they'll let you into the next district.";

	private const string AllClearSpoken = " You're cleared for everything in the city, hunter.";

	private static readonly string[] Farewells = new string[3] { "Stay safe out there.", "Don't make me book you next.", "Back to work, hunter." };

	private static readonly Collider[] DeskHits = new Collider[32];

	private readonly HashSet<ItemPickup> _deskSeen = new HashSet<ItemPickup>();

	private BountyDefinition _deskWaiting;

	private float _deskWaitUntil;

	private float _nextDesk;

	private const float DeskBodyRange = 2.6f;

	private readonly Dictionary<BountyBody, float> _deskBodyTried = new Dictionary<BountyBody, float>();

	protected override StaffRole VoiceRole => StaffRole.Police;

	public override string Prompt
	{
		get
		{
			int num = 0;
			foreach (BountyDefinition item in BountyManager.Catalog)
			{
				if (Turnable(item))
				{
					num++;
				}
			}
			if (num <= 0)
			{
				return "Talk to " + personName;
			}
			return $"Turn in bounty ({num}) to {personName}";
		}
	}

	private static bool Turnable(BountyDefinition d)
	{
		ContractState contractState = BountyManager.StateOf(d);
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
		{
			return false;
		}
		if (BountyManager.ProofCount(d) > 0)
		{
			return true;
		}
		return BodyHere(d) != null;
	}

	private static BountyBody BodyHere(BountyDefinition d)
	{
		BountyBody bountyBody = BountyBody.Find(d);
		if (bountyBody == null)
		{
			return null;
		}
		if (bountyBody.CarriedOnFootByLocal)
		{
			return bountyBody;
		}
		if (bountyBody.Mode != BodyMode.Ground || bountyBody.Animating)
		{
			return null;
		}
		GameObject go = LocalPlayer.Go;
		if (go == null)
		{
			return null;
		}
		float num = 4f;
		if (!((bountyBody.Position - go.transform.position).sqrMagnitude <= num * num))
		{
			return null;
		}
		return bountyBody;
	}

	private static bool BodyInTrunk()
	{
		foreach (BountyBody value in BountyBody.All.Values)
		{
			if (!(value == null) && value.Mode == BodyMode.Trunk)
			{
				ContractState contractState = BountyManager.StateOf(value.Definition);
				if (contractState == ContractState.Active || contractState == ContractState.TargetDown)
				{
					return true;
				}
			}
		}
		return false;
	}

	private static string DistrictLine(ZoneDefinition def)
	{
		if (!def.neutral)
		{
			return $"{def.displayName}. {def.description} HSC clears hunters from level {def.requiredLevel}; I'd want level {def.recommendedLevel} before I went looking for trouble.";
		}
		return def.displayName + "'s neutral ground. Hunters sleep here, nobody hunts here: no warrants are ever served in " + def.displayName + ". Subs is south, Slums west, Rich east.";
	}

	public override string Greeting()
	{
		return GreetingLine().text;
	}

	public override (string text, string spoken) GreetingLine()
	{
		List<BountyDefinition> list = new List<BountyDefinition>();
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			if (Turnable(item))
			{
				list.Add(item);
			}
		}
		int num = 0;
		foreach (BountyDefinition item2 in list)
		{
			if (BodyHere(item2) != null)
			{
				num++;
			}
		}
		if (num > 0)
		{
			if (num != 1 || list.Count != 1)
			{
				return (text: $"{list.Count} for me? Busy night, hunter. I'll book them one at a time.", spoken: "More than one for me? Busy night, hunter. I'll book them one at a time.");
			}
			return (text: "Is that " + list[0].subjectName + " over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.", spoken: "Is that who I think it is over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.");
		}
		if (list.Count > 0)
		{
			if (list.Count != 1)
			{
				return (text: $"{list.Count} tags? Busy night, hunter. Put them on the desk one at a time.", spoken: "A stack of tags? Busy night, hunter. Put them on the desk one at a time.");
			}
			return (text: "That a " + list[0].proofName + " I see? " + list[0].subjectName + "... HSC said you were on it. Put it on the desk and I'll book 'em.", spoken: "That a tag I see? HSC said you were on it. Put it on the desk and I'll book 'em.");
		}
		if (BodyInTrunk())
		{
			return (text: "Got a body in your trunk? Carry it in here. I'm not walking out to the lot.", spoken: null);
		}
		if (BountyManager.ActiveContractCount > 0)
		{
			return (text: StaffNpc.Pick(HuntingGreetings), spoken: null);
		}
		return (text: StaffNpc.Pick(Greetings), spoken: null);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		List<DialogOption> list = new List<DialogOption>();
		List<BountyDefinition> ready = new List<BountyDefinition>();
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			if (Turnable(item))
			{
				ready.Add(item);
			}
		}
		int num = 0;
		foreach (BountyDefinition item2 in ready)
		{
			if (num == 3 && ready.Count > 4)
			{
				break;
			}
			BountyDefinition target = item2;
			ContractRecord contractRecord = BountyManager.RecordOf(item2);
			long amount = ((contractRecord != null && contractRecord.reward > 0) ? contractRecord.reward : item2.reward);
			list.Add(new DialogOption("Turn in " + item2.subjectName + " (" + StaffNpc.Money(amount) + ")", delegate
			{
				TurnIn(d, target);
			}));
			num++;
		}
		if (ready.Count > num)
		{
			list.Add(new DialogOption($"Turn them all in ({ready.Count})", delegate
			{
				long balance = Bank.Balance;
				int num2 = 0;
				string line = null;
				foreach (BountyDefinition item3 in ready)
				{
					if (BountyManager.Instance.SubmitProof(item3, out var message, atStation: true))
					{
						num2++;
						Booked(item3);
					}
					else
					{
						line = message;
					}
				}
				long amount2 = Bank.Balance - balance;
				if (num2 > 0)
				{
					d.Say($"{num2} subjects booked. {StaffNpc.Money(amount2)} is in your account. Don't spend it all at the casino.", "Subjects booked. The money's in your account. Don't spend it all at the casino.");
				}
				else
				{
					d.Say(line, "No can do, hunter. Get that sorted and come back.");
				}
				d.SetOptions(Options(d));
			}));
		}
		list.Add(new DialogOption("What's this district like?", delegate
		{
			d.Say(DistrictLine(CityZones.Get(CityZones.ZoneAt(base.transform.position))));
		}));
		list.Add(new DialogOption("Any warrants I can take?", delegate
		{
			(string, string) tuple = WarrantLine();
			d.Say(tuple.Item1, tuple.Item2);
		}));
		list.Add(Leave(d, Farewells));
		return list;
	}

	private void TurnIn(NpcDialog d, BountyDefinition def)
	{
		if (BountyManager.Instance.SubmitProof(def, out var message, atStation: true))
		{
			Booked(def);
			int num = StaffNpc.PickIndex(BookedLeads.Length);
			d.Say(string.Format(BookedLeads[num], def.subjectName) + message, BookedSpoken[num]);
		}
		else
		{
			DeviceSounds.Deny();
			d.Say(message, "No can do, hunter. Get that sorted and come back.");
		}
		d.SetOptions(Options(d));
	}

	private static void Booked(BountyDefinition def)
	{
		PlayerProgress.AddStat("bounties_turned_in", 1.0);
		JailBlock.Book(def);
	}

	protected override void OnSpawned()
	{
		GameObject obj = new GameObject("Desk (talk)");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.2f, 0.85f);
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.size = new Vector3(1.8f, 0.9f, 1.1f);
	}

	protected override void Update()
	{
		base.Update();
		if (Time.time < _nextDesk)
		{
			return;
		}
		_nextDesk = Time.time + 0.25f;
		try
		{
			DeskTurnIn();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void DeskTurnIn()
	{
		GameObject go = LocalPlayer.Go;
		BountyManager instance = BountyManager.Instance;
		if (go == null || instance == null || (go.transform.position - base.transform.position).sqrMagnitude > 144f)
		{
			return;
		}
		DeskBodies();
		if (_deskWaiting != null)
		{
			if (BountyManager.ProofCount(_deskWaiting) > 0)
			{
				BountyDefinition deskWaiting = _deskWaiting;
				_deskWaiting = null;
				DeskBook(deskWaiting);
			}
			else if (Time.time > _deskWaitUntil)
			{
				_deskWaiting = null;
			}
		}
		_deskSeen.RemoveWhere((ItemPickup x) => x == null);
		int num = Physics.OverlapSphereNonAlloc(base.transform.position + base.transform.forward * 0.95f + Vector3.up * 1.1f, 2f, DeskHits, -1, QueryTriggerInteraction.Collide);
		for (int num2 = 0; num2 < num; num2++)
		{
			ItemPickup itemPickup = ((DeskHits[num2] != null) ? DeskHits[num2].GetComponentInParent<ItemPickup>() : null);
			if (itemPickup == null || _deskSeen.Contains(itemPickup))
			{
				continue;
			}
			BountyProofItem bountyProofItem = ((itemPickup.Stack != null) ? (itemPickup.Stack.Item as BountyProofItem) : null);
			if (bountyProofItem == null)
			{
				continue;
			}
			_deskSeen.Add(itemPickup);
			BountyDefinition bountyDefinition = BountyManager.Find(bountyProofItem.bountyId);
			if (bountyDefinition == null)
			{
				continue;
			}
			ContractState contractState = BountyManager.StateOf(bountyDefinition);
			if (contractState == ContractState.Active || contractState == ContractState.TargetDown)
			{
				if (itemPickup.NetId != 0)
				{
					itemPickup.Interact();
					_deskWaiting = bountyDefinition;
					_deskWaitUntil = Time.time + 4f;
				}
				else if (itemPickup.GiveTo(PlayerInventory.Local) <= 0)
				{
					DeskBook(bountyDefinition);
				}
			}
		}
	}

	private void DeskBodies()
	{
		Vector3 vector = base.transform.position + base.transform.forward * 0.95f;
		foreach (BountyBody value2 in BountyBody.All.Values)
		{
			if (value2 == null || value2.Mode != BodyMode.Ground || value2.Animating || value2.Definition == null)
			{
				continue;
			}
			Vector3 vector2 = value2.Position - vector;
			if (Mathf.Abs(vector2.y) > 2.5f)
			{
				continue;
			}
			vector2.y = 0f;
			if (!(vector2.sqrMagnitude > 6.7599993f) && (!(BodyCarrier.LastPutDown != value2) || BountyBody.GrabRequest == null) && (!_deskBodyTried.TryGetValue(value2, out var value) || !(Time.time < value)))
			{
				_deskBodyTried[value2] = Time.time + 6f;
				ContractState contractState = BountyManager.StateOf(value2.Definition);
				if (contractState == ContractState.Active || contractState == ContractState.TargetDown)
				{
					DeskBook(value2.Definition, value2);
					break;
				}
			}
		}
	}

	private void DeskBook(BountyDefinition def, BountyBody body = null)
	{
		if (!(body == null) || Turnable(def))
		{
			if (BountyManager.Instance.SubmitProof(def, out var message, atStation: true, body))
			{
				Booked(def);
				DeviceSounds.Success();
				HUDMessages.Show(personName + ": " + string.Format(BookedLeads[StaffNpc.PickIndex(BookedLeads.Length)], def.subjectName) + message, HUDTheme.Heal);
			}
			else
			{
				DeviceSounds.Deny();
				HUDMessages.Show(personName + ": " + message, HUDTheme.Hot);
			}
		}
	}

	private static (string text, string spoken) WarrantLine()
	{
		int localLevel = CityZones.LocalLevel;
		int num = 0;
		int num2 = 0;
		int num3 = int.MaxValue;
		string arg = "";
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			if (BountyManager.Accessible(item))
			{
				num++;
				continue;
			}
			num2++;
			if (item.RequiredLevel < num3)
			{
				num3 = item.RequiredLevel;
				arg = item.ZoneName;
			}
		}
		string text = ((num > 0) ? string.Format("HSC has {0} warrant{1} open at your clearance. Check the bounty app on your phone.", num, (num == 1) ? "" : "s") : "Nothing at your clearance right now.");
		string text2 = ((num > 0) ? "HSC has warrants open at your clearance. Check the bounty app on your phone." : "Nothing at your clearance right now.");
		if (num2 <= 0)
		{
			return (text: text + " You're cleared for everything in the city, hunter. Lvl " + localLevel + ".", spoken: text2 + " You're cleared for everything in the city, hunter.");
		}
		return (text: text + $" Get to level {num3} and they'll let you into {arg} work.", spoken: text2 + " Level up and they'll let you into the next district.");
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string> { "That a tag I see? HSC said you were on it. Put it on the desk and I'll book 'em.", "A stack of tags? Busy night, hunter. Put them on the desk one at a time.", "Is that who I think it is over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.", "More than one for me? Busy night, hunter. I'll book them one at a time.", "Got a body in your trunk? Carry it in here. I'm not walking out to the lot." };
		list.AddRange(HuntingGreetings);
		list.AddRange(Greetings);
		list.AddRange(BookedSpoken);
		list.Add("Subjects booked. The money's in your account. Don't spend it all at the casino.");
		list.Add("No can do, hunter. Get that sorted and come back.");
		foreach (ZoneDefinition item in CityZones.All)
		{
			list.Add(DistrictLine(item));
		}
		string[] array = new string[2] { "HSC has warrants open at your clearance. Check the bounty app on your phone.", "Nothing at your clearance right now." };
		foreach (string text in array)
		{
			list.Add(text + " Level up and they'll let you into the next district.");
			list.Add(text + " You're cleared for everything in the city, hunter.");
		}
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: police desk sergeant", list);
	}
}
