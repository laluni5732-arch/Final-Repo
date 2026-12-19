using System.Collections.Generic;
using GameHUD;
using GameMenu;
using Progression;
using Voices;

namespace Districts;

public class HotelClerk : StaffNpc
{
	private static readonly string[] GuestGreetings = new string[3] { "Welcome back. Your room's ready. The elevator's right behind me.", "Evening. Your key card still works.", "Need anything for your room?" };

	private static readonly string[] NewGreetings = new string[2] { "Looking for a room? Bed, a safe for your gear, and nobody asks where you've been.", "Checking in?" };

	private const string WelcomeSpoken = "Welcome in. Rooms are one price a stay, as long as you like.";

	private const string CheckedOutLine = "All checked out. Anything in your room's stash stays in our safe; book again to get it back.";

	private const string HouseSpoken = "There's a house for sale you're cleared to live in. Comes with a garage. I've put it on your map.";

	private const string NoHouseLine = "Nothing for sale that you're cleared to live in. Keep levelling up.";

	private const string UpstairsLine = "Your room's upstairs. Take the elevator behind me.";

	private static readonly string[] Farewells = new string[3] { "Enjoy your stay.", "Have a good night.", "Come again." };

	protected override StaffRole VoiceRole => StaffRole.Clerk;

	private long Price
	{
		get
		{
			Facility facility = base.Facility;
			if (facility == null || facility.price <= 0)
			{
				if (facility == null)
				{
					return 400L;
				}
				return CityZones.Get(facility.zone).hotelPrice;
			}
			return facility.price;
		}
	}

	private HotelTower Tower => HotelTower.For(facilityId);

	private int MyRoom
	{
		get
		{
			HotelTower tower = Tower;
			if (!(tower != null))
			{
				return 0;
			}
			return tower.MyRoom;
		}
	}

	public override string Prompt
	{
		get
		{
			if (!DistrictState.HasHotelRoom(facilityId))
			{
				return "Book a room (" + StaffNpc.Money(Price) + ") with " + personName;
			}
			int myRoom = MyRoom;
			if (myRoom == 0)
			{
				return "Talk to " + personName + " (you're a guest)";
			}
			return $"Talk to {personName} (you're in room {myRoom}, floor {HotelTower.FloorOf(myRoom)})";
		}
	}

	private static string RoomWords(int room)
	{
		return ApartmentClerk.Words(room / 100) + " oh " + ApartmentClerk.Words(room % 100);
	}

	private static string WhereText(int room)
	{
		int num = HotelTower.FloorOf(room);
		return $"You're in room {room}, on the {num}{ApartmentClerk.Suffix(num)} floor. The elevator's right behind me: press {num}, and look for the door lit green.";
	}

	private static string WhereSpoken(int room)
	{
		int n = HotelTower.FloorOf(room);
		return "You're in room " + RoomWords(room) + ", on the " + ApartmentClerk.Ordinal(n) + " floor. The elevator's right behind me. Press " + ApartmentClerk.Words(n) + ", and look for the door lit green.";
	}

	private void TellRoom(NpcDialog d, int room, string before = "", string after = "")
	{
		if (room == 0)
		{
			d.Say(before + "Your room's upstairs. Take the elevator behind me." + after, (string.IsNullOrEmpty(before) && string.IsNullOrEmpty(after)) ? null : "Your room's upstairs. Take the elevator behind me.");
			return;
		}
		d.Say(before + WhereText(room) + after, WhereSpoken(room));
		HUDMessages.Show($"ROOM {room}  //  FLOOR {HotelTower.FloorOf(room)}  //  ELEVATOR BEHIND THE FRONT DESK", accent);
	}

	private static string AroundLine(ZoneDefinition zone)
	{
		if (!zone.neutral)
		{
			return $"{zone.displayName}. {zone.tagline} Hunters need level {zone.requiredLevel} to work here; {zone.recommendedLevel} if you want to sleep well.";
		}
		return "Downtown: neutral ground, no warrants served. Police, hospital, shops; all close by.";
	}

	public override string Greeting()
	{
		return GreetingLine().text;
	}

	public override (string text, string spoken) GreetingLine()
	{
		if (DistrictState.HasHotelRoom(facilityId))
		{
			return (text: StaffNpc.Pick(GuestGreetings), spoken: null);
		}
		int num = StaffNpc.PickIndex(NewGreetings.Length + 1);
		if (num == NewGreetings.Length)
		{
			return (text: "Welcome to " + place + ". Rooms are " + StaffNpc.Money(Price) + " a stay.", spoken: "Welcome in. Rooms are one price a stay, as long as you like.");
		}
		return (text: NewGreetings[num], spoken: null);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		List<DialogOption> list = new List<DialogOption>();
		if (!DistrictState.HasHotelRoom(facilityId))
		{
			list.Add(new DialogOption("Book a room (" + StaffNpc.Money(Price) + ")", delegate
			{
				Facility facility = CityFacilities.Find(DistrictState.Hotel);
				if (!StaffNpc.Charge(Price, "Hotel room: " + place, out var why))
				{
					d.Say(why, "Sorry, the payment didn't go through.");
				}
				else
				{
					HotelTower tower = Tower;
					int room = ((tower != null) ? tower.RandomRoom() : 0);
					DistrictState.BookHotel(facilityId, room);
					if (string.IsNullOrEmpty(DistrictState.Home) || (facility != null && DistrictState.Home == facility.id))
					{
						DistrictState.SetHome(facilityId);
					}
					PlayerProgress.AddStat("hotel_stays", 1.0);
					GameFlow.Save(manual: false);
					room = MyRoom;
					string before = ((facility != null) ? ("Here's your key card. I'll let " + facility.name + " know you've moved out; your things there stay in their safe. ") : "Here's your key card. ");
					TellRoom(d, room, before, " Bed, wardrobe and a stash for your gear.");
					d.SetOptions(Options(d));
				}
			}));
		}
		else
		{
			list.Add(new DialogOption("Where's my room?", delegate
			{
				TellRoom(d, MyRoom);
			}));
			list.Add(new DialogOption("Check out", delegate
			{
				DistrictState.CheckOut();
				GameFlow.Save(manual: false);
				d.Say("All checked out. Anything in your room's stash stays in our safe; book again to get it back.");
				d.SetOptions(Options(d));
			}));
		}
		list.Add(new DialogOption("What's around here?", delegate
		{
			d.Say(AroundLine(CityZones.Get(CityZones.ZoneAt(base.transform.position))));
		}));
		list.Add(new DialogOption("Rather own a place?", delegate
		{
			Facility facility = null;
			foreach (Facility item in CityFacilities.OfKind(FacilityKind.House))
			{
				if (!DistrictState.OwnsHouse(item.id) && !CityZones.IsLocked(item.zone) && (facility == null || item.price < facility.price))
				{
					facility = item;
				}
			}
			if (facility != null)
			{
				MapWaypoint.Set(facility.door, facility.name.ToUpperInvariant());
			}
			if (facility != null)
			{
				d.Say("There's a house for sale at " + facility.name + " for " + StaffNpc.Money(facility.price) + ". Comes with a garage. I've put it on your map.", "There's a house for sale you're cleared to live in. Comes with a garage. I've put it on your map.");
			}
			else
			{
				d.Say("Nothing for sale that you're cleared to live in. Keep levelling up.");
			}
		}));
		list.Add(Leave(d, Farewells));
		return list;
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>(GuestGreetings);
		list.AddRange(NewGreetings);
		list.AddRange(new string[6] { "Welcome in. Rooms are one price a stay, as long as you like.", "Sorry, the payment didn't go through.", "All checked out. Anything in your room's stash stays in our safe; book again to get it back.", "There's a house for sale you're cleared to live in. Comes with a garage. I've put it on your map.", "Nothing for sale that you're cleared to live in. Keep levelling up.", "Your room's upstairs. Take the elevator behind me." });
		foreach (ZoneDefinition item in CityZones.All)
		{
			list.Add(AroundLine(item));
		}
		list.AddRange(Farewells);
		for (int i = 0; i < 9; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				list.Add(WhereSpoken(HotelTower.RoomNumber(i, j)));
			}
		}
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: hotel clerk", list);
	}
}
