using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using Voices;

namespace Districts;

public class HospitalReceptionist : StaffNpc
{
	private const string BleedingGreeting = "You're bleeding on my desk. Sit down, we'll get you seen.";

	private static readonly string[] Greetings = new string[3] { "Admissions. Emergency, appointment, or just lost?", "Welcome to the ER. Insurance card? No? Card card, then.", "Hunters keep us busy. What can I do for you?" };

	private static readonly string[] PatchedLines = new string[3] { "All done. Try not to come back tonight.", "Stitched, scanned, sent home. That's the job.", "There. Good as new, or close enough." };

	private const string NotHurtReason = "You're not hurt.";

	private const string DownLine = "If you go down out there, a crewmate can get you back up. If nobody can, our EMTs come for you in an ambulance and bring you to the hospital in that district. You wake up in one of our beds. The bill comes out of your account.";

	private static readonly string[] Farewells = new string[3] { "Stay in one piece.", "Next!", "Drink some water." };

	protected override StaffRole VoiceRole => StaffRole.Clerk;

	private long TreatmentPrice
	{
		get
		{
			Facility facility = base.Facility;
			long num = ((facility != null) ? CityZones.Get(facility.zone).hospitalBill : 1000);
			PlayerHealth health = LocalPlayer.Health;
			float num2 = ((health != null) ? (1f - health.Fraction) : 0f);
			return Math.Max(50L, (long)Mathf.Round((float)num * 0.5f * num2 / 10f) * 10);
		}
	}

	private static string StayLine(long bill, string where)
	{
		return "Ambulance, treatment and a bed: " + StaffNpc.Money(bill) + " in " + where + ". If your account can't cover it, we take what's there.";
	}

	public override string Greeting()
	{
		PlayerHealth health = LocalPlayer.Health;
		if (health != null && health.Fraction < 0.5f)
		{
			return "You're bleeding on my desk. Sit down, we'll get you seen.";
		}
		return StaffNpc.Pick(Greetings);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		PlayerHealth hp = LocalPlayer.Health;
		bool flag = hp != null && hp.IsAlive && hp.Current < hp.Max - 0.5f;
		long price = TreatmentPrice;
		return new List<DialogOption>
		{
			new DialogOption(flag ? ("Patch me up (" + StaffNpc.Money(price) + ")") : "Patch me up", delegate
			{
				if (!StaffNpc.Charge(price, "Hospital treatment: " + place, out var why))
				{
					d.Say(why, "Sorry, the payment didn't go through.");
				}
				else
				{
					hp.Heal(hp.Max);
					HUDAudio.Play(HUDAudio.HealSound);
					d.Say(StaffNpc.Pick(PatchedLines));
					d.SetOptions(Options(d));
				}
			}, flag ? null : "You're not hurt."),
			new DialogOption("What happens if I go down?", delegate
			{
				d.Say("If you go down out there, a crewmate can get you back up. If nobody can, our EMTs come for you in an ambulance and bring you to the hospital in that district. You wake up in one of our beds. The bill comes out of your account.");
			}),
			new DialogOption("How much is a stay here?", delegate
			{
				Facility facility = base.Facility;
				long bill = ((facility != null) ? CityZones.Get(facility.zone).hospitalBill : 1000);
				d.Say(StayLine(bill, (facility != null) ? facility.ZoneName : "this district"));
			}),
			Leave(d, Farewells)
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string> { "You're bleeding on my desk. Sit down, we'll get you seen." };
		list.AddRange(Greetings);
		list.Add("Sorry, the payment didn't go through.");
		list.AddRange(PatchedLines);
		list.Add("You're not hurt.");
		list.Add("If you go down out there, a crewmate can get you back up. If nobody can, our EMTs come for you in an ambulance and bring you to the hospital in that district. You wake up in one of our beds. The bill comes out of your account.");
		foreach (ZoneDefinition item in CityZones.All)
		{
			list.Add(StayLine(item.hospitalBill, item.displayName));
		}
		list.Add(StayLine(1000L, "this district"));
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: hospital admissions", list);
	}
}
