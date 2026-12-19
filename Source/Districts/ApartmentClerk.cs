using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using Voices;

namespace Districts;

public class ApartmentClerk : StaffNpc
{
	public int floor = 10;

	public string unit = UnitFor(10);

	public const int DefaultFloor = 10;

	private const int UnitOnFloor = 4;

	private const string KioskLine = "The kiosk by the entrance sells ammo and meds, charged to your bank. The shops outside carry the rest.";

	private const string KeyLine = "Your door slides open when you walk up to it. Your number is on the sign above it.";

	private static readonly string[] Farewells = new string[3] { "Have a good night.", "Mind yourself out there.", "Front desk's open all night." };

	protected override StaffRole VoiceRole => StaffRole.Clerk;

	public static ApartmentClerk Instance { get; private set; }

	public override string Prompt => "Talk to " + personName + " (front desk)";

	public static string UnitFor(int floor)
	{
		return (Mathf.Max(1, floor) * 100 + 4).ToString();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
	}

	public static ApartmentClerk Create(Transform parent, Vector3 floorPoint, Vector3 facing, int apartmentFloor, int seed)
	{
		ApartmentClerk apartmentClerk = StaffNpc.Spawn<ApartmentClerk>(parent, floorPoint, facing, Outfit.Receptionist, seed, "Concierge", "Your apartment tower", new Color(0.35f, 0.85f, 1f), "");
		apartmentClerk.floor = Mathf.Max(1, apartmentFloor);
		apartmentClerk.unit = UnitFor(apartmentClerk.floor);
		return apartmentClerk;
	}

	protected override void OnSpawned()
	{
		Instance = this;
		MinimapMarker minimapMarker = MinimapMarker.Add(base.gameObject, MinimapIcon.Dot, accent, "", "Concierge (your apartment)", clampToEdge: false, 14f, 5);
		minimapMarker.category = MapCategory.Home;
		minimapMarker.mapOnly = true;
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	internal static string Ordinal(int n)
	{
		string[] array = new string[10] { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth" };
		string[] array2 = new string[10] { "tenth", "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth", "nineteenth" };
		string[] array3 = new string[4] { "", "", "twenty", "thirty" };
		if (n >= 1 && n <= 9)
		{
			return array[n];
		}
		if (n >= 10 && n <= 19)
		{
			return array2[n - 10];
		}
		if (n >= 20 && n <= 39)
		{
			if (n % 10 != 0)
			{
				return array3[n / 10] + " " + array[n % 10];
			}
			return array3[n / 10].TrimEnd('y') + "ieth";
		}
		return n + "th";
	}

	internal static string Words(int n)
	{
		string[] array = new string[20]
		{
			"zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
			"ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
		};
		string[] array2 = new string[4] { "", "", "twenty", "thirty" };
		if (n >= 0 && n < 20)
		{
			return array[n];
		}
		if (n < 40)
		{
			if (n % 10 != 0)
			{
				return array2[n / 10] + "-" + array[n % 10];
			}
			return array2[n / 10];
		}
		return n.ToString();
	}

	private static string UnitSpoken(int floor)
	{
		return Words(floor) + " oh " + Words(4);
	}

	internal static string Suffix(int n)
	{
		int num = n % 100;
		if ((uint)(num - 11) <= 2u)
		{
			return "th";
		}
		return (n % 10) switch
		{
			1 => "st", 
			2 => "nd", 
			3 => "rd", 
			_ => "th", 
		};
	}

	private static string WhereText(int floor)
	{
		return $"You're in apartment {UnitFor(floor)}, on the {floor}{Suffix(floor)} floor. Take the elevator at the back of the lobby, press {floor}, and it's the door straight down the corridor.";
	}

	private static string WhereSpoken(int floor)
	{
		return "You're in apartment " + UnitSpoken(floor) + ", on the " + Ordinal(floor) + " floor. Take the elevator at the back of the lobby, press " + Words(floor) + ", and it's the door straight down the corridor.";
	}

	private static string GreetText(int i, int floor)
	{
		return i switch
		{
			0 => $"Welcome home. Apartment {UnitFor(floor)}, {floor}{Suffix(floor)} floor, in case the city wiped it again.", 
			1 => $"Evening, resident. You're up in {UnitFor(floor)}. {floor}{Suffix(floor)} floor.", 
			_ => $"Front desk. If you've lost track: apartment {UnitFor(floor)}, on the {floor}{Suffix(floor)} floor.", 
		};
	}

	private static string GreetSpoken(int i, int floor)
	{
		return i switch
		{
			0 => "Welcome home. Apartment " + UnitSpoken(floor) + ", " + Ordinal(floor) + " floor, in case the city wiped it again.", 
			1 => "Evening, resident. You're up in " + UnitSpoken(floor) + ". " + Ordinal(floor) + " floor.", 
			_ => "Front desk. If you've lost track: apartment " + UnitSpoken(floor) + ", on the " + Ordinal(floor) + " floor.", 
		};
	}

	private static string ElevatorText(int floor)
	{
		return $"Elevator's behind me, at the back of the lobby. Call it, step in and press {floor}. Your door is at the end of the corridor when the doors open.";
	}

	private static string ElevatorSpoken(int floor)
	{
		return "Elevator's behind me, at the back of the lobby. Call it, step in and press " + Words(floor) + ". Your door is at the end of the corridor when the doors open.";
	}

	public override string Greeting()
	{
		return GreetingLine().text;
	}

	public override (string text, string spoken) GreetingLine()
	{
		int i = StaffNpc.PickIndex(3);
		return (text: GreetText(i, floor), spoken: GreetSpoken(i, floor));
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		return new List<DialogOption>
		{
			new DialogOption("Which apartment is mine?", delegate
			{
				d.Say(WhereText(floor), WhereSpoken(floor));
				HUDMessages.Show("YOUR APARTMENT: " + unit + "  //  FLOOR " + floor, accent);
			}),
			new DialogOption("How do I get up there?", delegate
			{
				d.Say(ElevatorText(floor), ElevatorSpoken(floor));
			}),
			new DialogOption("Can I get into my place?", delegate
			{
				d.Say("Your door slides open when you walk up to it. Your number is on the sign above it.");
			}),
			new DialogOption("Where do I buy supplies?", delegate
			{
				d.Say("The kiosk by the entrance sells ammo and meds, charged to your bank. The shops outside carry the rest.");
			}),
			Leave(d, Farewells)
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>();
		for (int i = 0; i < 3; i++)
		{
			list.Add(GreetSpoken(i, 10));
		}
		list.Add(WhereSpoken(10));
		list.Add(ElevatorSpoken(10));
		list.Add("The kiosk by the entrance sells ammo and meds, charged to your bank. The shops outside carry the rest.");
		list.Add("Your door slides open when you walk up to it. Your number is on the sign above it.");
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: apartment concierge", list);
	}
}
