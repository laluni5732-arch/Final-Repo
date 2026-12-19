using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using Voices;

namespace Districts;

public class JailGuard : StaffNpc
{
	private const string BusyGreeting = "Another hunter. You lot keep us in business.";

	private const string VisitingSpoken = "Visiting hours are over. Your catch isn't going anywhere, if that's what you're worried about.";

	private const string CatchesSpoken = "We've got some of your catches in the block. Quiet ones, mostly.";

	private static readonly string[] EmptyGreetings = new string[3] { "Cells are empty tonight. Go fill them.", "Nobody in holding. Bring us someone and the precinct will send them here.", "Detention center. Staff only past the line, hunter." };

	private const string NobodyLine = "Nobody right now. Turn in a bounty at any police station and they'll be transferred here.";

	private const string BlockSpoken = "Take a look in the block. All brought in by hunters like you.";

	private const string HowLine = "You bring a tag to a police station front desk. They pay you and book the subject. Anyone wanted in this district ends up in these cells.";

	private const string PrecinctSpoken = "Nearest precinct, front desk. I've put it on your map.";

	private const string AnyPrecinctLine = "Any precinct front desk.";

	private static readonly string[] Farewells = new string[3] { "Keep your nose clean.", "Move along.", "See you when you bring the next one." };

	protected override StaffRole VoiceRole => StaffRole.Guard;

	public override string Greeting()
	{
		return GreetingLine().text;
	}

	public override (string text, string spoken) GreetingLine()
	{
		List<string> list = Inmates();
		if (list.Count > 0)
		{
			return StaffNpc.PickIndex(3) switch
			{
				0 => (text: "Visiting hours are over. " + list[0] + "'s not going anywhere, if that's what you're worried about.", spoken: "Visiting hours are over. Your catch isn't going anywhere, if that's what you're worried about."), 
				1 => (text: $"We've got {list.Count} of your catches in the block. Quiet ones, mostly.", spoken: "We've got some of your catches in the block. Quiet ones, mostly."), 
				_ => (text: "Another hunter. You lot keep us in business.", spoken: null), 
			};
		}
		return (text: StaffNpc.Pick(EmptyGreetings), spoken: null);
	}

	private List<string> Inmates()
	{
		List<string> list = new List<string>();
		Facility facility = base.Facility;
		if (facility == null)
		{
			return list;
		}
		Transform[] componentsInChildren = facility.root.GetComponentsInChildren<Transform>();
		foreach (Transform transform in componentsInChildren)
		{
			if (transform.name.StartsWith("Inmate - "))
			{
				list.Add(transform.name.Substring(9));
			}
		}
		return list;
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		return new List<DialogOption>
		{
			new DialogOption("Who's locked up?", delegate
			{
				List<string> list = Inmates();
				if (list.Count == 0)
				{
					d.Say("Nobody right now. Turn in a bounty at any police station and they'll be transferred here.");
				}
				else
				{
					d.Say("In the block: " + string.Join(", ", list) + ". All brought in by hunters like you.", "Take a look in the block. All brought in by hunters like you.");
				}
			}),
			new DialogOption("How do prisoners get here?", delegate
			{
				d.Say("You bring a tag to a police station front desk. They pay you and book the subject. Anyone wanted in this district ends up in these cells.");
			}),
			new DialogOption("Where do I turn in bounties?", delegate
			{
				Facility facility = CityFacilities.Nearest(FacilityKind.Police, base.transform.position);
				if (facility != null)
				{
					MapWaypoint.Set(facility.door, "POLICE STATION");
				}
				if (facility != null)
				{
					d.Say(facility.name + ", front desk. I've put it on your map.", "Nearest precinct, front desk. I've put it on your map.");
				}
				else
				{
					d.Say("Any precinct front desk.");
				}
			}),
			Leave(d, Farewells)
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string> { "Visiting hours are over. Your catch isn't going anywhere, if that's what you're worried about.", "We've got some of your catches in the block. Quiet ones, mostly.", "Another hunter. You lot keep us in business." };
		list.AddRange(EmptyGreetings);
		list.AddRange(new string[5] { "Nobody right now. Turn in a bounty at any police station and they'll be transferred here.", "Take a look in the block. All brought in by hunters like you.", "You bring a tag to a police station front desk. They pay you and book the subject. Anyone wanted in this district ends up in these cells.", "Nearest precinct, front desk. I've put it on your map.", "Any precinct front desk." });
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: jail guard", list);
	}
}
