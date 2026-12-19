using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using Voices;

namespace Districts;

public class HospitalDoctor : StaffNpc
{
	private float _lastFreebie = -999f;

	private static readonly string[] WokeGreetings = new string[3] { "Welcome back. The EMTs said you were flatlining in the street. You're fine now; stitched and scanned.", "Easy. You took a beating out there. We patched you up; the billing desk will want a word.", "You're awake. Good. Whoever did that to you, I'd stay away for a bit." };

	private static readonly string[] Greetings = new string[3] { "Busy shift. What's wrong?", "Doctor's in. Make it quick, the ER's full.", "Hunter, right? I can tell by the scars." };

	private const string FreebieLine = "Quick shot of nano-gel. On the house. For the rest, see admissions.";

	private const string AlreadyReason = "Already had a look.";

	private static readonly string[] Advice = new string[3] { "Bring medkits. The pharmacy sells them. They work faster than I do.", "Fight with a crew. A crewmate can get you up before the EMTs have to.", "Check the recommended level before you take a warrant. Below it, you'll be seeing me a lot." };

	private static readonly string[] Farewells = new string[3] { "Off you go.", "Don't make me see you again tonight.", "Rest up." };

	protected override StaffRole VoiceRole => StaffRole.Medical;

	public override string Greeting()
	{
		if (Downed.WokeAt(facilityId))
		{
			return StaffNpc.Pick(WokeGreetings);
		}
		return StaffNpc.Pick(Greetings);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		PlayerHealth hp = LocalPlayer.Health;
		bool flag = Time.time - _lastFreebie > 300f;
		return new List<DialogOption>
		{
			new DialogOption("Can you take a quick look at me?", delegate
			{
				_lastFreebie = Time.time;
				if (hp != null && hp.IsAlive)
				{
					hp.Heal(hp.Max * 0.35f);
				}
				HUDAudio.Play(HUDAudio.HealSound);
				d.Say("Quick shot of nano-gel. On the house. For the rest, see admissions.");
				d.SetOptions(Options(d));
			}, flag ? null : "Already had a look."),
			new DialogOption("Any advice?", delegate
			{
				d.Say(StaffNpc.Pick(Advice));
			}),
			Leave(d, Farewells)
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>(WokeGreetings);
		list.AddRange(Greetings);
		list.Add("Quick shot of nano-gel. On the house. For the rest, see admissions.");
		list.Add("Already had a look.");
		list.AddRange(Advice);
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: hospital doctor", list);
	}
}
