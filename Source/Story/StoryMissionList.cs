using System.Collections.Generic;
using Devices;
using Districts;
using UnityEngine;
using Voices;

namespace Story;

public static class StoryMissionList
{
	public const string ReyesId = "officer-reyes";

	public const string JunoId = "juno";

	public const string UnknownId = "unknown-caller";

	private static List<MissionDef> _all;

	public static readonly Color ReyesColor = new Color(0.4f, 0.62f, 1f);

	public static readonly Color JunoColor = new Color(1f, 0.72f, 0.35f);

	public static readonly Color UnknownColor = new Color(0.78f, 0.5f, 1f);

	private static bool _contacts;

	public static readonly Color DowntownColor = new Color(0.3f, 0.9f, 0.95f);

	public static readonly Color SubsColor = new Color(0.45f, 1f, 0.55f);

	public static readonly Color SlumsColor = new Color(1f, 0.5f, 0.15f);

	public static readonly Color RichColor = new Color(1f, 0.78f, 0.35f);

	public static IReadOnlyList<MissionDef> All
	{
		get
		{
			Ensure();
			return _all;
		}
	}

	public static int Count
	{
		get
		{
			Ensure();
			return _all.Count;
		}
	}

	public static VoiceProfile ReyesVoice => VoiceCast.Reyes;

	public static VoiceProfile JunoVoice => VoiceCast.Juno;

	public static VoiceProfile UnknownVoice => VoiceCast.UnknownCaller;

	public static MissionDef Get(int index)
	{
		Ensure();
		if (index < 0 || index >= _all.Count)
		{
			return null;
		}
		return _all[index];
	}

	public static int IndexOf(string id)
	{
		Ensure();
		for (int i = 0; i < _all.Count; i++)
		{
			if (_all[i].id == id)
			{
				return i;
			}
		}
		return -1;
	}

	public static void FromLegacyStage(int stage, out int index, out bool active)
	{
		switch (stage)
		{
		case 1:
			index = IndexOf("hospital");
			active = false;
			break;
		case 2:
			index = IndexOf("hospital");
			active = true;
			break;
		case 3:
			index = IndexOf("bar");
			active = false;
			break;
		case 4:
			index = IndexOf("bar");
			active = true;
			break;
		case 5:
			index = IndexOf("penthouse");
			active = false;
			break;
		case 6:
			index = IndexOf("penthouse");
			active = true;
			break;
		case 7:
			index = IndexOf("roof");
			active = false;
			break;
		case 8:
			index = IndexOf("roof");
			active = true;
			break;
		case 9:
			index = Count;
			active = false;
			break;
		default:
			index = 0;
			active = false;
			break;
		}
		if (index < 0)
		{
			index = 0;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_contacts = false;
		_all = null;
	}

	public static void RegisterContacts()
	{
		if (_contacts && ContactsBook.Get("officer-reyes") != null)
		{
			return;
		}
		_contacts = true;
		foreach (Contact item in MissionContacts())
		{
			ContactsBook.Register(item);
		}
	}

	internal static IEnumerable<Contact> MissionContacts()
	{
		yield return new Contact
		{
			id = "officer-reyes",
			name = "Officer Dana Reyes",
			role = "Helix PD // HSC liaison",
			number = "HPD-2210-LSN",
			accent = ReyesColor,
			voice = ReyesVoice,
			onPlayerCall = (Contact c) => new CallLine[3]
			{
				CallLine.Them("Reyes. If this is about a bounty, the front desk handles turn-ins."),
				CallLine.Me("Just checking in."),
				CallLine.Them("Then check in with a body. I've got a city to not fix.")
			},
			voicemailGreeting = "Reyes. Leave it short, leave it useful."
		};
		yield return new Contact
		{
			id = "juno",
			name = "Juno",
			role = "The Slums // knew you before",
			number = "SLM-7781-JNO",
			accent = JunoColor,
			voice = JunoVoice,
			onPlayerCall = (Contact c) => new CallLine[3]
			{
				CallLine.Them("Hey, stranger. Still can't get used to that voice of yours."),
				CallLine.Me("Was it different? Before?"),
				CallLine.Them("Warmer. Come by the laundromat sometime. I'll tell you about the you I knew.")
			},
			voicemailGreeting = "It's Juno. I'm probably on a shift. Don't leave anything HSC can read."
		};
		yield return new Contact
		{
			id = "unknown-caller",
			name = "Unknown Caller",
			role = "No caller ID",
			number = "PRIVATE NUMBER",
			accent = UnknownColor,
			voice = UnknownVoice,
			onPlayerCall = (Contact c) => new CallLine[1] { CallLine.Them("This number doesn't exist, hunter. Neither do we. We'll call you.") },
			voicemailGreeting = ""
		};
	}

	private static CallLine T(string text, string spoken = null)
	{
		return CallLine.Them(text, spoken);
	}

	private static CallLine Me(string text, string spoken = null)
	{
		return CallLine.Me(text, spoken);
	}

	private static RadioLine You(string text, string spoken = null)
	{
		return new RadioLine(Speaker.FatherCyborg, text, spoken);
	}

	private static RadioLine Col(string text, string spoken = null)
	{
		return new RadioLine(Speaker.Collector, text, spoken);
	}

	private static RadioLine Kal(string text, string spoken = null)
	{
		return new RadioLine(Speaker.Kalisky, text, spoken);
	}

	private static RadioLine Hsc(string text, string spoken = null)
	{
		return new RadioLine(Speaker.Hsc, text, spoken);
	}

	private static RadioLine News(string text, string spoken = null)
	{
		return new RadioLine(Speaker.News, text, spoken);
	}

	private static RadioLine Unk(string text, string spoken = null)
	{
		return new RadioLine(Giver.Unknown, text, spoken);
	}

	private static RadioLine Rey(string text, string spoken = null)
	{
		return new RadioLine(Giver.Reyes, text, spoken);
	}

	private static RadioLine Jun(string text, string spoken = null)
	{
		return new RadioLine(Giver.Juno, text, spoken);
	}

	private static string[] Chips(params string[] ids)
	{
		return ids;
	}

	public static Color ZoneColor(ZoneId z)
	{
		return z switch
		{
			ZoneId.Subs => SubsColor, 
			ZoneId.Slums => SlumsColor, 
			ZoneId.Rich => RichColor, 
			_ => DowntownColor, 
		};
	}

	private static void Add(MissionDef m)
	{
		m.number = _all.Count + 1;
		if (m.color == new Color(1f, 0.45f, 0.55f))
		{
			m.color = ZoneColor(m.zone);
		}
		_all.Add(m);
	}

	private static void Ensure()
	{
		if (_all == null)
		{
			_all = new List<MissionDef>(40);
			Downtown();
			Subs();
			Slums();
			Rich();
		}
	}

	private static void Downtown()
	{
		MissionDef missionDef = new MissionDef();
		missionDef.id = "hospital";
		missionDef.title = "Emergency at HSC Medical";
		missionDef.code = "M00";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 1;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[5]
		{
			T("Hunter. This is Doctor Kalisky. We have an emergency at HSC Medical.", "Hunter. This is Doctor Kalisky. We have an emergency at H.S.C. Medical."),
			T("The maintenance droids in the restricted wing have gone rogue. They're... treating anyone they find."),
			Me("Don't you have security for that?"),
			T("We have you. The corporation saved your life. In return, you are required to serve it."),
			T("Use the restricted wing entrance beside the main doors. And hunter... don't touch anything in OR-3.")
		};
		missionDef.arena = ArenaKind.Hospital;
		missionDef.door = DoorKind.Hospital;
		missionDef.doorTitle = "RESTRICTED WING";
		missionDef.doorSub = "HSC MEDICAL";
		missionDef.caption = "HSC MEDICAL  //  RESTRICTED WING";
		missionDef.color = DowntownColor;
		missionDef.cash = 2000L;
		missionDef.xpShare = 0.6f;
		Add(missionDef.Kill(Faction.Droid, 5, "Destroy the rogue droids").Then(Kal("The wing is secure. Thank you, hunter. You can leave now."), You("OR-3... that's where they rebuilt me. What's on that terminal?")).Use(PropKind.Terminal, "Download the record", "Download the record from the terminal in OR-3", Chips("wipe-log"), You("My record. And a maintenance log... 'weekly wipe'. Weekly?")));
		missionDef = new MissionDef();
		missionDef.id = "repo";
		missionDef.title = "Repossession";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 2;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("You're up and walking. Good. Walking costs money, hunter, and you have none."),
			T("A chop crew boosted an HSC patient-transport van. The van I don't care about. The black box in it is ours."),
			Me("What's on it?"),
			T("Patient routes. Names. Things that are none of your business. Get it back.")
		};
		missionDef.arena = ArenaKind.Garage;
		missionDef.doorTitle = "BAY 9";
		missionDef.doorSub = "UNDERGROUND PARKING";
		missionDef.caption = "DOWNTOWN  //  BAY 9 PARKING";
		missionDef.cash = 2500L;
		missionDef.xpShare = 0.55f;
		Add(missionDef.Kill(Faction.Thug, 5, "Take out the chop crew").Use(PropKind.Car, "Pull the black box", "Pull the black box out of the HSC van", null, Col("Routes, names, pickups. Don't read it. Bring it home."), You("Pickups from the Slums, drop-offs at HSC Medical. All at night.")));
		missionDef = new MissionDef();
		missionDef.id = "relics";
		missionDef.title = "War Relics";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 2;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Old war cyborgs squatting in a warehouse off the main drag. A whole platoon that never got the memo the war ended."),
			Me("They're veterans."),
			T("They're obsolete. Like the hardware in your arms will be, if you don't earn its upkeep."),
			T("Clear them out. HSC wants the building.")
		};
		missionDef.arena = ArenaKind.Warehouse;
		missionDef.doorTitle = "DEPOT 4";
		missionDef.doorSub = "WAREHOUSE";
		missionDef.caption = "DOWNTOWN  //  DEPOT 4";
		missionDef.cash = 3000L;
		Add(missionDef.Kill(Faction.WarCyborg, 5, "Take out the squatting war cyborgs", You("Faded unit patches. Mess tins. They've been living here for years.")).Boss("kade7", "Defeat Sergeant Kade-7", Hsc("Notice: obsolete combat units are property of the Helix City Defence Reclamation Program.")).Then(You("He kept saying the same thing. 'Hold the line. They're coming back for us.' Nobody came back for them.")));
		missionDef = new MissionDef();
		missionDef.id = "chopclinic";
		missionDef.title = "Chop Shop";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 3;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. Kalisky again. Someone is selling stolen HSC implants out of a back-room clinic."),
			T("Our implants. Pulled out of our patients. Some of them were still using them."),
			Me("You want the implants back?"),
			T("I want the freezers destroyed. HSC doesn't take back contaminated stock. Discretion, please.")
		};
		missionDef.arena = ArenaKind.Lab;
		missionDef.variant = 1;
		missionDef.doorTitle = "CLINIC";
		missionDef.doorSub = "BACK ROOM";
		missionDef.caption = "DOWNTOWN  //  BACK-ROOM CLINIC";
		missionDef.dim = 0.7f;
		missionDef.cash = 3000L;
		Add(missionDef.Kill(Faction.Security, 6, "Take out the clinic's hired guns").Multi(PropKind.Freezer, 3, "Smash the freezer", "Destroy the implant freezers", You("Serial numbers on every implant. HSC-MED... the same prefix as mine."), Kal("Good. Nothing here ever existed. Neither did your visit.")));
		missionDef = new MissionDef();
		missionDef.id = "rallytape";
		missionDef.title = "The Rally Tape";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 4;
		missionDef.giver = Giver.Unknown;
		missionDef.call = new CallLine[4]
		{
			T("Don't hang up, hunter. You don't know us, but we know what's in your head. And what keeps getting taken out of it."),
			Me("Who is this?"),
			T("Someone who remembers 3026. A data broker called Moss is about to sell the last copy of Stalbert's rally to HSC."),
			T("HSC buys history so nobody else can have it. Take the tape before they do. Watch it. Then decide who you work for.")
		};
		missionDef.arena = ArenaKind.Office;
		missionDef.doorTitle = "MOSS ARCHIVES";
		missionDef.doorSub = "DATA BROKER";
		missionDef.caption = "DOWNTOWN  //  MOSS ARCHIVES";
		missionDef.cash = 3500L;
		Add(missionDef.Kill(Faction.Security, 6, "Get past Moss's security").Boss("moss", "Deal with Archivist Moss").Use(PropKind.Tape, "Take the rally tape", "Take the rally tape from Moss's vault", Chips("stalbert-3026"), Unk("Now you have it. Born, built, augmented or assembled. Remember that, if they let you."), You("Stalbert. I remember the posters... I remember being in that crowd.")));
		missionDef = new MissionDef();
		missionDef.id = "lastsunday";
		missionDef.title = "Collection Day";
		missionDef.zone = ZoneId.Downtown;
		missionDef.level = 4;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("A family behind on their HSC payments has decided to barricade themselves in. With friends."),
			T("An HSC technician is going in to recover the father's implants. You keep the friends away from him."),
			Me("Recover his implants. While he's still using them?"),
			T("He stopped paying for them. Read your own contract, hunter. Section nine.")
		};
		missionDef.arena = ArenaKind.House;
		missionDef.doorTitle = "UNIT 12";
		missionDef.doorSub = "COLLECTION ORDER";
		missionDef.caption = "DOWNTOWN  //  COLLECTION ORDER";
		missionDef.cash = 4000L;
		Add(missionDef.Kill(Faction.Thug, 4, "Clear the debtors' friends out of the house").Survive(Faction.Thug, 45f, "Hold the house while the HSC technician works", Hsc("Recovery in progress. HSC thanks you for your patience."), You("A kid's drawing on the fridge. A man, a girl, a dog. I've seen this drawing before.")).Then(Col("Recovered. See how easy that was? Now imagine it's you on the table. Keep paying."))
			.With(delegate(MissionDef m)
			{
				m.onComplete = new RadioLine[1] { You("Section nine. 'Hardware remains property of HSC until the debt is cleared.' Mine too.") };
			}));
	}

	private static void Subs()
	{
		MissionDef missionDef = new MissionDef();
		missionDef.id = "subs-welcome";
		missionDef.title = "Welcome to the Subs";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 5;
		missionDef.giver = Giver.Collector;
		missionDef.chapter = "subs";
		missionDef.call = new CallLine[4]
		{
			T("The Subs. Lawns, fences, two cars a driveway. And under the cul-de-sacs, the biggest smuggling ring outside the Slums."),
			T("Wendell Pike runs it out of a show home on the edge of the district. HSC medicine goes in his trucks, and never comes out the other end."),
			Me("So it's about money."),
			T("It's always about money. Yours especially. Go and say hello to Mr. Pike.")
		};
		missionDef.arena = ArenaKind.House;
		missionDef.variant = 1;
		missionDef.doorTitle = "PIKE RESIDENCE";
		missionDef.doorSub = "SHOW HOME";
		missionDef.caption = "THE SUBS  //  PIKE RESIDENCE";
		missionDef.cash = 9000L;
		Add(missionDef.Kill(Faction.Smuggler, 6, "Take out Pike's runners").Boss("pike", "Defeat Wendell Pike", You("Crates of HSC insulin, stacked in a garage. Pike sells it at half HSC's price.")).Then(Col("The Subs are yours to walk now. Don't get comfortable.")));
		missionDef = new MissionDef();
		missionDef.id = "nightshift";
		missionDef.title = "Night Shift";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 6;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[3]
		{
			T("Hunter. An HSC courier is stranded in a freight yard in the Subs. Her van broke down, and word got out what she's carrying."),
			Me("What is she carrying?"),
			T("Spare parts. For people like you. Keep her alive until the recovery truck gets there.")
		};
		missionDef.arena = ArenaKind.Yard;
		missionDef.doorTitle = "FREIGHT YARD";
		missionDef.doorSub = "HSC COURIER";
		missionDef.caption = "THE SUBS  //  FREIGHT YARD";
		missionDef.dim = 0.75f;
		missionDef.cash = 10000L;
		Add(missionDef.Kill(Faction.Smuggler, 4, "Clear the yard around the courier's van").Survive(Faction.Smuggler, 60f, "Hold the yard until the recovery truck arrives", Kal("They're coming over the fences. Hold, hunter. The truck is ninety seconds out.")).Then(Kal("The parts are safe. Thank you."), You("Spare hands in a cooler. Each one with a patient number on the wrist.")));
		missionDef = new MissionDef();
		missionDef.id = "gardenparty";
		missionDef.title = "Garden Party";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 6;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Mr. Lacey fences stolen HSC tech, and he's throwing a garden party to sell the latest batch."),
			T("You're not invited. Go anyway. I want his ledger. Every buyer, every price."),
			Me("And the guests?"),
			T("Will leave in a hurry. Or not at all. Their choice.")
		};
		missionDef.arena = ArenaKind.House;
		missionDef.variant = 2;
		missionDef.doorTitle = "LACEY RESIDENCE";
		missionDef.doorSub = "GARDEN PARTY";
		missionDef.caption = "THE SUBS  //  THE LACEY GARDEN PARTY";
		missionDef.cash = 11000L;
		Add(missionDef.Kill(Faction.Security, 7, "Get through Lacey's party security").Boss("lacey", "Defeat Mr. Lacey").Use(PropKind.Case, "Take the ledger", "Take Lacey's ledger", null, You("Half the buyers in this ledger have HSC addresses."), Col("Don't read it. I said don't read it.")));
		missionDef = new MissionDef();
		missionDef.id = "pawnshop";
		missionDef.title = "Buttons for Eyes";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 7;
		missionDef.giver = Giver.None;
		missionDef.thought = new RadioLine[2]
		{
			You("There's a pawn shop on the edge of the Subs. I keep dreaming about its window."),
			You("A teddy bear with buttons for eyes. I know it. I have to see it.")
		};
		missionDef.arena = ArenaKind.Pawn;
		missionDef.doorTitle = "CASH 4 ANYTHING";
		missionDef.doorSub = "PAWN SHOP";
		missionDef.caption = "THE SUBS  //  CASH 4 ANYTHING";
		missionDef.dim = 0.85f;
		missionDef.cash = 9000L;
		Add(missionDef.Kill(Faction.Thug, 5, "Deal with the robbers emptying the shop", You("Someone got here first. They're cleaning the place out.")).Use(PropKind.Display, "Open the display case", "Find the teddy bear in the display case", Chips("birthday"), You("Buttons for eyes. One sewn back on with the wrong colour thread. I sewed that. I did.")));
		missionDef = new MissionDef();
		missionDef.id = "pestcontrol";
		missionDef.title = "Pest Control";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 8;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[4]
		{
			T("The Subs water plant. Our maintenance droids there have caught the same fault as the hospital's."),
			T("And three valves have been opened that should never be opened. Close them. Before the Subs start drinking it."),
			Me("Drinking what?"),
			T("Close the valves, hunter.")
		};
		missionDef.arena = ArenaKind.Lab;
		missionDef.variant = 2;
		missionDef.doorTitle = "WATER PLANT";
		missionDef.doorSub = "SUBS UTILITY";
		missionDef.caption = "THE SUBS  //  WATER TREATMENT";
		missionDef.dim = 0.8f;
		missionDef.cash = 12000L;
		Add(missionDef.Kill(Faction.Droid, 8, "Destroy the faulty droids").Multi(PropKind.Valve, 3, "Close the valve", "Close the three open valves", You("HSC Pharma tanks feeding straight into the water supply. 'Compliance additive'?"), Kal("Thank you. The Subs will sleep soundly tonight.")));
		missionDef = new MissionDef();
		missionDef.id = "copycat";
		missionDef.title = "Copycat";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 8;
		missionDef.giver = Giver.Reyes;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. Officer Dana Reyes, Helix PD. HSC tells me you're the one I talk to now."),
			T("Someone's been shaking down families in the Subs wearing your face. HSC hunter, badge and all."),
			Me("My face?"),
			T("Close enough. He's working out of a body shop. Go and show him what the real thing looks like.")
		};
		missionDef.arena = ArenaKind.Garage;
		missionDef.variant = 1;
		missionDef.doorTitle = "BODY SHOP";
		missionDef.doorSub = "CUSTOM WORK";
		missionDef.caption = "THE SUBS  //  THE BODY SHOP";
		missionDef.cash = 13000L;
		Add(missionDef.Kill(Faction.Thug, 6, "Take out the impostor's crew").Boss("impostor", "Defeat the impostor", You("He even walks like me. Where did he get the scans?")).Then(Rey("Nice work. HSC sold his crew the face mod, by the way. Off the record."), You("HSC sells copies of its own hunters. Of course it does.")));
		missionDef = new MissionDef();
		missionDef.id = "signalfire";
		missionDef.title = "Signal Fire";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 9;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Synth extremists are broadcasting from an old relay station in the Subs. Propaganda. Lies about HSC."),
			T("Three transmitters. Destroy them. Leave nothing they can rebuild."),
			Me("What lies?"),
			T("The kind that end with you unemployed and unplugged.")
		};
		missionDef.arena = ArenaKind.ServerRoom;
		missionDef.doorTitle = "RELAY STATION";
		missionDef.doorSub = "DECOMMISSIONED";
		missionDef.caption = "THE SUBS  //  RELAY STATION 3";
		missionDef.dim = 0.8f;
		missionDef.cash = 14000L;
		Add(missionDef.Kill(Faction.Security, 6, "Take out the station's guards", Unk("Hunter. It's us again. Before you destroy anything... look at what they're broadcasting.")).Use(PropKind.Terminal, "Read the broadcast", "Read the broadcast on the main terminal", Chips("free-synth"), Unk("That's all it is. People asking not to be scrapped. Your call, hunter.")).Multi(PropKind.Transmitter, 3, "Destroy the transmitter", "Destroy the three transmitters", Col("Off the air. Good."), You("I did what I was told. I always do what I'm told.")));
		missionDef = new MissionDef();
		missionDef.id = "forger";
		missionDef.title = "Medical Cards";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 10;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[3]
		{
			T("Hunter. A forger in the Subs is printing fake HSC medical cards. People are getting treatment they haven't paid for."),
			Me("People are getting treatment."),
			T("People are getting treatment they haven't paid for. Bring me her files. All of them.")
		};
		missionDef.arena = ArenaKind.Office;
		missionDef.variant = 1;
		missionDef.doorTitle = "PRINT SHOP";
		missionDef.doorSub = "COPIES & CARDS";
		missionDef.caption = "THE SUBS  //  INKJET'S PRINT SHOP";
		missionDef.cash = 15000L;
		Add(missionDef.Kill(Faction.Smuggler, 7, "Take out the forger's crew").Boss("inkjet", "Defeat Inkjet Lu", You("She's printing medical cards. That's all. A card would have saved...")).Use(PropKind.Files, "Take the files", "Take Inkjet's files", Chips("the-bill"), You("A copy of an HSC bill in her files. A hundred million. My name on it.")));
		missionDef = new MissionDef();
		missionDef.id = "fightnight";
		missionDef.title = "Fight Night";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 11;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Iron Molly. Forty-one fights, forty-one wins, and every one of them on illegal HSC combat mods."),
			T("The pit she fights in is in a drained pool under a Subs leisure centre. Tonight, you're on the card."),
			Me("You booked me a fight?"),
			T("I booked you a lesson. Win it.")
		};
		missionDef.arena = ArenaKind.Pit;
		missionDef.doorTitle = "THE DEEP END";
		missionDef.doorSub = "MEMBERS ONLY";
		missionDef.caption = "THE SUBS  //  THE DEEP END";
		missionDef.dim = 0.8f;
		missionDef.cash = 18000L;
		Add(missionDef.Wave(Faction.Brawler, 4, "Survive the undercard").Wave(Faction.Brawler, 5, "Survive the second round").Boss("molly", "Beat Iron Molly", Hsc("Ladies and gentlemen. Undefeated. Forty-one and oh. Iron... Molly!"))
			.Then(You("Forty-one and one.")));
		missionDef = new MissionDef();
		missionDef.id = "lowstreet-road";
		missionDef.title = "The Road to the Slums";
		missionDef.zone = ZoneId.Subs;
		missionDef.level = 11;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Next stop, the Slums. The service tunnel under the Subs wall is the only way in that HSC doesn't charge a toll for."),
			T("Something lives down there. Ghouls, the locals call them. Junkies with bad implants."),
			Me("Former patients."),
			T("Former customers. Clear the tunnel. I need it open.")
		};
		missionDef.arena = ArenaKind.Tunnel;
		missionDef.doorTitle = "SERVICE TUNNEL";
		missionDef.doorSub = "SUBS WALL";
		missionDef.caption = "UNDER THE SUBS WALL";
		missionDef.dim = 0.6f;
		missionDef.cash = 20000L;
		Add(missionDef.Kill(Faction.Ghoul, 7, "Clear the ghouls out of the tunnel").Survive(Faction.Ghoul, 40f, "Hold the tunnel while the gate cycles open", You("That smell. Rain and rust and fried noodles. I know where this tunnel comes out.")).Then(Col("The Slums. Home sweet home, from what I read in your file.")));
	}

	private static void Slums()
	{
		MissionDef missionDef = new MissionDef();
		missionDef.id = "bar";
		missionDef.title = "The Rusty Halo";
		missionDef.code = "S01";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 12;
		missionDef.giver = Giver.Collector;
		missionDef.chapter = "slums";
		missionDef.call = new CallLine[7]
		{
			T("There's a bar in the Slums. The Rusty Halo. The man who runs it calls himself Rook."),
			T("His product is rotting that whole neighbourhood. Close him down."),
			Me("Since when does HSC care about the Slums?", "Since when does H.S.C. care about the Slums?"),
			T("Since you can't pay off your tab, you will work for me until your debt is paid."),
			Me("But what if I don't want to work with you?"),
			T("Then we'll shut you down permanently."),
			Me("Okay, you win. I'll work for you.")
		};
		missionDef.arena = ArenaKind.Bar;
		missionDef.door = DoorKind.Bar;
		missionDef.doorTitle = "THE RUSTY HALO";
		missionDef.doorSub = "BAR";
		missionDef.caption = "THE SLUMS  //  THE RUSTY HALO";
		missionDef.cash = 30000L;
		Add(missionDef.Kill(Faction.Rook, 4, "Take out Rook's crew").Boss("rook", "Defeat Rook", You("Rook. He knows me. He's looking at me like he knows me.")).Use(PropKind.Safe, "Crack Rook's safe", "Crack Rook's safe in his office", Chips("crash-night"), You("A memory chip in a bar safe. Dated the night of a crash. Why would Rook have this?")));
		missionDef = new MissionDef();
		missionDef.id = "den";
		missionDef.title = "First Encounter";
		missionDef.code = "S02";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 13;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Rook's records point to a hacker called Vex. He's been breaking into HSC Medical's archives from a den in the Slums."),
			T("He stole two records. I want them back, and I want him to stop."),
			Me("Whose records?"),
			T("Watch the traps. Vex is a coward, but his den isn't.")
		};
		missionDef.arena = ArenaKind.Den;
		missionDef.doorTitle = "VEX";
		missionDef.doorSub = "NO ENTRY";
		missionDef.caption = "THE SLUMS  //  THE HACKER'S DEN";
		missionDef.hazards = true;
		missionDef.dim = 0.7f;
		missionDef.cash = 100000L;
		missionDef.items = new string[1] { "Trinket_ChipOfDefense" };
		Add(missionDef.Kill(Faction.Droid, 6, "Get past Vex's security droids", You("Shock plates in the floor, laser tripwires. Watch your feet.")).Boss("vex", "Defeat Vex").Use(PropKind.Terminal, "Search Vex's rig", "Search Vex's rig for the stolen records", Chips("med-0001", "med-0002"), You("Two medical records. One of them is mine. The other... HSC-MED-0002."), Col("I'll take those. Here's your cut. And a chip of ours to keep you in one piece. Don't say HSC never gave you anything.")));
		missionDef = new MissionDef();
		missionDef.id = "warehouse";
		missionDef.title = "Sugar's Network I: The Warehouse";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 14;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[3]
		{
			T("Dez Malloy. Sugar, the Slums call him, because what he sells is sweet and it kills you slowly."),
			T("He's a small crime lord who thinks he's a big one. We take him apart from the bottom. His warehouse first."),
			T("Plant three charges. I want it to look like an accident.")
		};
		missionDef.arena = ArenaKind.Warehouse;
		missionDef.variant = 1;
		missionDef.doorTitle = "SUGAR'S";
		missionDef.doorSub = "WAREHOUSE";
		missionDef.caption = "THE SLUMS  //  SUGAR'S WAREHOUSE";
		missionDef.cash = 32000L;
		Add(missionDef.Kill(Faction.Crew, 7, "Take out Sugar's warehouse crew").Multi(PropKind.Charge, 3, "Plant the charge", "Plant the three charges", Col("Charges armed. Walk away slowly. Don't look back, it ruins the effect.")));
		missionDef = new MissionDef();
		missionDef.id = "lab";
		missionDef.title = "Sugar's Network II: The Lab";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 15;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Sugar's cooks moved into an old dye works. They're brewing his product in the vats."),
			T("Shut the three gas valves on the vats and get out. HSC hazmat will clean up after you."),
			Me("Why does HSC want his recipe?"),
			T("Who said anything about the recipe?")
		};
		missionDef.arena = ArenaKind.Lab;
		missionDef.variant = 3;
		missionDef.doorTitle = "DYE WORKS";
		missionDef.doorSub = "CONDEMNED";
		missionDef.caption = "THE SLUMS  //  SUGAR'S LAB";
		missionDef.dim = 0.75f;
		missionDef.cash = 36000L;
		Add(missionDef.Kill(Faction.Cook, 7, "Take out Sugar's cooks").Multi(PropKind.Valve, 3, "Shut the valve", "Shut the three gas valves", You("HSC Pharma drums. Sugar's product is cut with HSC stock."), Col("Hazmat's on the way. You were never there.")));
		missionDef = new MissionDef();
		missionDef.id = "lair";
		missionDef.title = "Sugar's Network III: The Lair";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 16;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[3]
		{
			T("No warehouse. No lab. Sugar's back in his club, counting what he has left. It isn't much."),
			T("He's rigged the place. Lasers, shock floors. He knows you're coming."),
			T("Finish it.")
		};
		missionDef.arena = ArenaKind.Club;
		missionDef.doorTitle = "CLUB SUGAR";
		missionDef.doorSub = "VIP";
		missionDef.caption = "THE SLUMS  //  CLUB SUGAR";
		missionDef.hazards = true;
		missionDef.dim = 0.7f;
		missionDef.cash = 45000L;
		Add(missionDef.Kill(Faction.Crew, 7, "Fight through Sugar's crew").Boss("sugar", "Defeat Dez \"Sugar\" Malloy", You("He's laughing. 'HSC sold me the cut, hunter. Who do you think my supplier is?'")).Then(Col("The Slums are a little sweeter today. Get some rest. You're on the clock tomorrow.")));
		missionDef = new MissionDef();
		missionDef.id = "oldfriend";
		missionDef.title = "An Old Friend";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 17;
		missionDef.giver = Giver.Juno;
		missionDef.call = new CallLine[4]
		{
			T("Is this... it's you. It's really you. You don't remember me, do you? Juno. From the building above the laundromat."),
			T("Listen. Tomas Vale. You two grew up together. HSC put a bounty on him for stealing medicine for the block."),
			T("They'll send someone. Better it's you. Please. Just talk to him."),
			Me("I'll try.")
		};
		missionDef.arena = ArenaKind.House;
		missionDef.variant = 3;
		missionDef.doorTitle = "TOMAS";
		missionDef.doorSub = "TENEMENT 4B";
		missionDef.caption = "THE SLUMS  //  TENEMENT 4B";
		missionDef.dim = 0.8f;
		missionDef.cash = 42000L;
		Add(missionDef.Kill(Faction.Thug, 6, "Get past Tomas's crew", You("They're kids. Guarding a man who stole insulin for a building.")).Boss("tomas", "Stop Tomas Vale").Yields("Tomas drops his revolver. \"You used to have a laugh like a car alarm,\" he says. \"Go on. Tell them you found nothing.\"")
			.Then(Jun("You let him go. Thank you. You're still in there."), You("I told the Collector the place was empty. I've never lied to HSC before. I think.")));
		missionDef = new MissionDef();
		missionDef.id = "laundromat";
		missionDef.title = "Above the Laundromat";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 17;
		missionDef.giver = Giver.None;
		missionDef.thought = new RadioLine[2]
		{
			You("The laundromat on the corner. The stairs with the broken rail. Juno said 'the building above the laundromat'."),
			You("I lived there. Someone else lives there now... or something does.")
		};
		missionDef.arena = ArenaKind.House;
		missionDef.variant = 4;
		missionDef.doorTitle = "FLAT 3";
		missionDef.doorSub = "ABOVE THE LAUNDROMAT";
		missionDef.caption = "THE SLUMS  //  ABOVE THE LAUNDROMAT";
		missionDef.dim = 0.6f;
		missionDef.cash = 30000L;
		Add(missionDef.Kill(Faction.Ghoul, 5, "Clear the squatters out of the old flat").Use(PropKind.Locker, "Lift the loose floorboard", "Search the old flat", Chips("home"), You("Under the floorboard where I hid the rent money. A chip. I hid this here for myself.")));
		missionDef = new MissionDef();
		missionDef.id = "soupkitchen";
		missionDef.title = "Soup Kitchen";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 18;
		missionDef.giver = Giver.Unknown;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. You let Tomas Vale walk. We noticed. Now let's see if it wasn't a fluke."),
			T("There's a soup kitchen in the Slums that feeds synths and unregistered cyborgs. HSC paid a gang to burn it down tonight."),
			Me("HSC paid a gang. Not me?"),
			T("You're too expensive to waste on arson. Keep the doors standing until sunrise.")
		};
		missionDef.arena = ArenaKind.Kitchen;
		missionDef.doorTitle = "ST. ANYONE'S";
		missionDef.doorSub = "SOUP KITCHEN";
		missionDef.caption = "THE SLUMS  //  ST. ANYONE'S KITCHEN";
		missionDef.dim = 0.85f;
		missionDef.cash = 40000L;
		Add(missionDef.Survive(Faction.Crew, 75f, "Defend the kitchen until the gang gives up", Unk("They're coming in from the alley. Nobody inside can fight. Only you.")).Then(Unk("Every one of them still breathing. Or humming. Welcome to the right side, hunter.")));
		missionDef = new MissionDef();
		missionDef.id = "scrapyard";
		missionDef.title = "Scrapyard";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 19;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("The Slums scrapyard. Decommissioned cyborgs go in one end and come out as scrap metal the other."),
			T("The scrappers there woke up an old war frame instead of cutting it up. Rustjaw. It's guarding the yard now."),
			Me("Guarding it from what?"),
			T("From HSC's scrap quota. Put it down.")
		};
		missionDef.arena = ArenaKind.Scrapyard;
		missionDef.doorTitle = "SCRAPYARD";
		missionDef.doorSub = "DECOMMISSIONING";
		missionDef.caption = "THE SLUMS  //  THE SCRAPYARD";
		missionDef.interiorless = true;
		missionDef.cash = 50000L;
		Add(missionDef.Kill(Faction.Scrapper, 8, "Take out the scrappers").Boss("rustjaw", "Put down Rustjaw", You("RJ-40. It's dragging a crusher lid like a shield. Protecting the scrap piles. Bodies.")).Use(PropKind.Body, "Pull the memory chip", "Search the decommissioned bodies", Chips("decommissioned"), You("A chip still in a skull. Someone's whole life, on its way to the smelter.")));
		missionDef = new MissionDef();
		missionDef.id = "ronin";
		missionDef.title = "Ronin";
		missionDef.code = "B01";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 20;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("A rogue samurai cyborg is cutting through the Slums. Skeletal frame, a blade that hums, projects holograms of itself."),
			T("Dispatch calls him Ronin. He's killed four hunters. You'll be the fifth, or you'll be the one."),
			Me("Why is he killing hunters?"),
			T("Because we sent them. He's in the old metro line under Lowstreet.")
		};
		missionDef.arena = ArenaKind.Tunnel;
		missionDef.variant = 1;
		missionDef.doorTitle = "LOWSTREET";
		missionDef.doorSub = "OLD METRO";
		missionDef.caption = "THE SLUMS  //  LOWSTREET STATION";
		missionDef.dim = 0.7f;
		missionDef.cash = 60000L;
		Add(missionDef.Boss("ronin", "Defeat Ronin", You("Holograms. Watch for the one that casts a shadow.")).Then(Col("Four hunters. You were worth the investment after all.")));
		missionDef = new MissionDef();
		missionDef.id = "hunter0417";
		missionDef.title = "Hunter 0417";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 20;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. One of our hunters went offline in the Slums. Unit 0417. Ronin's work, probably."),
			T("His body is in a back-alley clinic, and the ghouls are picking it clean. Recover his memory chip. It's HSC property."),
			Me("Like mine."),
			T("Exactly like yours.")
		};
		missionDef.arena = ArenaKind.Lab;
		missionDef.variant = 1;
		missionDef.doorTitle = "CLINIC";
		missionDef.doorSub = "NO QUESTIONS";
		missionDef.caption = "THE SLUMS  //  NO-QUESTIONS CLINIC";
		missionDef.dim = 0.6f;
		missionDef.cash = 55000L;
		Add(missionDef.Kill(Faction.Ghoul, 8, "Drive off the ghouls").Use(PropKind.Body, "Pull Hunter 0417's chip", "Recover Hunter 0417's memory chip", Chips("hunter-0417"), You("I'm keeping this one, Doctor. Tell them the ghouls got it.")));
		missionDef = new MissionDef();
		missionDef.id = "breakpoint";
		missionDef.title = "Breaking Point";
		missionDef.zone = ZoneId.Slums;
		missionDef.level = 21;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("The Slums are rioting. HSC enforcers have put up suppression pylons on the main street to keep it orderly."),
			T("The rioters keep pulling them down, so HSC wants the street cleared and the pylons... recalibrated. You'll have the codes."),
			Me("Recalibrated to what?"),
			T("To a higher setting.")
		};
		missionDef.arena = ArenaKind.Yard;
		missionDef.variant = 1;
		missionDef.doorTitle = "MAIN STREET";
		missionDef.doorSub = "HSC CORDON";
		missionDef.caption = "THE SLUMS  //  MAIN STREET CORDON";
		missionDef.interiorless = true;
		missionDef.cash = 65000L;
		Add(missionDef.Kill(Faction.Enforcer, 7, "Get through the HSC enforcers", Unk("Hunter. Those pylons are tuned to neural implants. At a higher setting they'll fry every cyborg on the street.")).Multi(PropKind.Pylon, 3, "Wreck the pylon", "Sabotage the three suppression pylons", Col("You were supposed to recalibrate them, not wreck them."), You("They overloaded. Faulty hardware. Must be going around.")).With(delegate(MissionDef m)
		{
			m.onComplete = new RadioLine[1] { Col("I'll be watching your next job very closely. The Rich district. Don't embarrass me.") };
		}));
	}

	private static void Rich()
	{
		MissionDef missionDef = new MissionDef();
		missionDef.id = "gala";
		missionDef.title = "Gilded Cage";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 22;
		missionDef.giver = Giver.Collector;
		missionDef.chapter = "rich";
		missionDef.call = new CallLine[3]
		{
			T("The Rich district. Medicine costs triple, cars cost a million, and nobody looks at you twice unless you're on fire."),
			T("Silvio Marchetti's accountant, Percival Crane, is hosting a charity gala. The charity is Marchetti."),
			T("Crane carries the books in a briefcase chained to his wrist. I want the briefcase. The wrist is optional.")
		};
		missionDef.arena = ArenaKind.Mansion;
		missionDef.doorTitle = "CRANE ESTATE";
		missionDef.doorSub = "CHARITY GALA";
		missionDef.caption = "THE RICH DISTRICT  //  THE CRANE GALA";
		missionDef.cash = 90000L;
		Add(missionDef.Kill(Faction.Security, 8, "Get through the gala security").Boss("crane", "Defeat Percival Crane").Use(PropKind.Case, "Open Crane's briefcase", "Take Crane's briefcase", null, You("Payments from Marchetti to HSC. Every month. Marchetti isn't HSC's rival. He's a client.")));
		missionDef = new MissionDef();
		missionDef.id = "watchmaker";
		missionDef.title = "The Watchmaker";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 23;
		missionDef.giver = Giver.None;
		missionDef.thought = new RadioLine[2]
		{
			You("A jeweller's window in the Rich district. A gold watch with a cracked face, priced like a car."),
			You("I've worn that watch. Someone gave it to me... the girl from the chips.")
		};
		missionDef.arena = ArenaKind.Pawn;
		missionDef.variant = 1;
		missionDef.doorTitle = "VOGEL & DAUGHTER";
		missionDef.doorSub = "FINE WATCHES";
		missionDef.caption = "THE RICH DISTRICT  //  VOGEL & DAUGHTER";
		missionDef.cash = 95000L;
		Add(missionDef.Kill(Faction.Security, 6, "Stop the robbers in the jeweller's").Use(PropKind.Display, "Take the gold watch", "Find the gold watch", Chips("the-watch"), You("Engraved on the back: 'Tick tock, Dad.' I know whose handwriting that is.")));
		missionDef = new MissionDef();
		missionDef.id = "vault";
		missionDef.title = "The House Always Wins";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 24;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Marchetti keeps his cash in a private vault under a Rich district casino. HSC would like to... audit it."),
			T("An HSC cracking rig is already on the door. It needs seventy seconds, and Marchetti's guards will notice in about ten."),
			Me("So I'm the seventy seconds."),
			T("You're catching on.")
		};
		missionDef.arena = ArenaKind.Vault;
		missionDef.doorTitle = "CASINO VAULT";
		missionDef.doorSub = "STAFF ONLY";
		missionDef.caption = "THE RICH DISTRICT  //  THE CASINO VAULT";
		missionDef.cash = 120000L;
		Add(missionDef.Kill(Faction.Security, 7, "Take out the vault guards").Survive(Faction.Security, 70f, "Hold the vault while the HSC rig cracks it", Hsc("Cracking sequence engaged. Please stand by.")).Use(PropKind.Safe, "Open the deposit box", "Open Marchetti's deposit box", null, You("Cash. Bearer bonds. And a hotel keycard with an HSC logo. Penthouse level."), Col("Keep the keycard. You'll need it soon.")));
		missionDef = new MissionDef();
		missionDef.id = "stalbert";
		missionDef.title = "Stalbert's Ghost";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 25;
		missionDef.giver = Giver.Unknown;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. You've seen the rally. You know what Stalbert promised. Now find out what happened to him."),
			T("His old fixer, Sloane, lives in a penthouse office in the Rich district. Her files have everything HSC paid her to bury."),
			Me("And if she doesn't want to share?"),
			T("She never wanted to. That's why she's rich.")
		};
		missionDef.arena = ArenaKind.Office;
		missionDef.variant = 2;
		missionDef.doorTitle = "SLOANE & PARTNERS";
		missionDef.doorSub = "PRIVATE OFFICE";
		missionDef.caption = "THE RICH DISTRICT  //  SLOANE & PARTNERS";
		missionDef.cash = 110000L;
		Add(missionDef.Kill(Faction.Security, 7, "Get past Sloane's security").Boss("sloane", "Defeat Sloane").Use(PropKind.Files, "Read Sloane's files", "Search Sloane's files", null, You("'Candidate Stalbert: origin HSC Synthetic Division. Term: managed.' He was built. By them."), Unk("Now you know. HSC didn't win the election. HSC was the election.")));
		missionDef = new MissionDef();
		missionDef.id = "glasstower";
		missionDef.title = "Glass Tower";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 26;
		missionDef.giver = Giver.Kalisky;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. Someone is breaking into HSC's research tower in the Rich district. Floor forty, the trial archive."),
			T("Wipe the three archive terminals before they're copied. And please, don't read anything."),
			Me("You keep saying that."),
			T("And you keep reading. I've noticed.")
		};
		missionDef.arena = ArenaKind.Lab;
		missionDef.variant = 4;
		missionDef.doorTitle = "HSC RESEARCH";
		missionDef.doorSub = "GLASS TOWER";
		missionDef.caption = "THE RICH DISTRICT  //  HSC RESEARCH, FLOOR 40";
		missionDef.cash = 130000L;
		Add(missionDef.Kill(Faction.Security, 8, "Take out the intruders' hired guns").Multi(PropKind.Terminal, 3, "Wipe the terminal", "Wipe the three archive terminals").Use(PropKind.Terminal, "Read the last record", "Check the archive's last record", Chips("trial-40"), You("Trial forty. 'Subject 0002: complete compatibility. Subject 0001: partial.' Zero zero zero one. That's me.")));
		missionDef = new MissionDef();
		missionDef.id = "valet";
		missionDef.title = "Valet";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 27;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Marchetti's men are moving something out of the Rich district tonight in three armoured cars."),
			T("They're parked under a members' club. Tag all three with HSC trackers. Then I'll know where it's going."),
			Me("Where what is going?"),
			T("The component.")
		};
		missionDef.arena = ArenaKind.Garage;
		missionDef.variant = 2;
		missionDef.doorTitle = "MEMBERS' GARAGE";
		missionDef.doorSub = "VALET PARKING";
		missionDef.caption = "THE RICH DISTRICT  //  THE MEMBERS' GARAGE";
		missionDef.cash = 140000L;
		Add(missionDef.Kill(Faction.Security, 8, "Take out Marchetti's drivers").Multi(PropKind.Car, 3, "Tag the car", "Tag the three armoured cars", Col("All three are moving. And all three are heading for the same hotel.")));
		missionDef = new MissionDef();
		missionDef.id = "auction";
		missionDef.title = "The Auction";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 28;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[3]
		{
			T("Marchetti is selling HSC property at a private auction. Lot forty-one. Bidders from every family in the city."),
			T("The Auctioneer runs the room. He has never once let a lot leave without being paid for."),
			T("Today he will. Bring me lot forty-one.")
		};
		missionDef.arena = ArenaKind.Mansion;
		missionDef.variant = 1;
		missionDef.doorTitle = "THE AUCTION HOUSE";
		missionDef.doorSub = "BY INVITATION";
		missionDef.caption = "THE RICH DISTRICT  //  THE AUCTION";
		missionDef.cash = 160000L;
		Add(missionDef.Kill(Faction.Security, 9, "Get through the bidders' bodyguards").Boss("auctioneer", "Defeat the Auctioneer").Use(PropKind.Case, "Open lot forty-one", "Take lot forty-one", null, You("Lot forty-one. 'HSC-MED-0002, housing, spare.' A body. Her size."), Col("Leave it. It's not the part we're missing.")));
		missionDef = new MissionDef();
		missionDef.id = "security";
		missionDef.title = "Private Security";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 29;
		missionDef.giver = Giver.Collector;
		missionDef.call = new CallLine[4]
		{
			T("Marchetti has hired Commander Hale's private army to guard the hotel. That's a problem."),
			T("Hale runs his men out of an office block across the street. Take Hale out, and the hotel is wide open."),
			Me("And then the penthouse."),
			T("And then the penthouse.")
		};
		missionDef.arena = ArenaKind.Office;
		missionDef.variant = 3;
		missionDef.doorTitle = "HALE SECURITY";
		missionDef.doorSub = "HEADQUARTERS";
		missionDef.caption = "THE RICH DISTRICT  //  HALE SECURITY HQ";
		missionDef.cash = 180000L;
		Add(missionDef.Kill(Faction.Security, 8, "Take out Hale's guards").Wave(Faction.Enforcer, 5, "Hold off Hale's reinforcements").Boss("hale", "Defeat Commander Hale"));
		missionDef = new MissionDef();
		missionDef.id = "kalisky";
		missionDef.title = "Kalisky's Office";
		missionDef.zone = ZoneId.Rich;
		missionDef.level = 29;
		missionDef.giver = Giver.Unknown;
		missionDef.call = new CallLine[4]
		{
			T("Hunter. Doctor Kalisky has a private practice in the Rich district. The kind with no patients."),
			T("His safe holds the one record HSC never digitised. The night they found you. The night they found her."),
			Me("Kalisky saved my life."),
			T("Kalisky ended it. Go and see.")
		};
		missionDef.arena = ArenaKind.Office;
		missionDef.variant = 4;
		missionDef.doorTitle = "DR. KALISKY";
		missionDef.doorSub = "PRIVATE PRACTICE";
		missionDef.caption = "THE RICH DISTRICT  //  KALISKY'S PRACTICE";
		missionDef.dim = 0.8f;
		missionDef.cash = 150000L;
		Add(missionDef.Kill(Faction.Enforcer, 8, "Take out the HSC guards").Boss("warden", "Destroy the HSC Warden Unit").Use(PropKind.Safe, "Open Kalisky's safe", "Open Kalisky's safe", Chips("orchestrated"), You("It wasn't an accident. It was a trial. They crashed us on purpose.")));
		Add(new MissionDef
		{
			id = "penthouse",
			title = "The Missing Component",
			code = "H01",
			zone = ZoneId.Rich,
			level = 30,
			giver = Giver.Collector,
			chapter = "hotel",
			callFactory = HotelCall,
			arena = ArenaKind.Penthouse,
			door = DoorKind.Hotel,
			doorTitle = "PENTHOUSE",
			caption = "THE PENTHOUSE",
			cash = 250000L
		}.Kill(Faction.Guard, 3, "Clear the penthouse").Wave(Faction.Guard, 3, "Clear the penthouse", You("The elevator. More of Marchetti's men.")).Boss("marchetti", "Defeat Silvio Marchetti, the Host")
			.Use(PropKind.Case, "Open the component case", "Open the component case on Marchetti's desk", Chips("test-facility"), You("That's the component? A memory chip... and a newspaper."), You("HSC-MED-0002. Female. Perfect compatibility. Rogue cyborg levels HSC facility...")));
		Add(new MissionDef
		{
			id = "lockdown",
			title = "Lockdown",
			zone = ZoneId.Rich,
			level = 30,
			giver = Giver.Collector,
			callFactory = LockdownCall,
			arena = ArenaKind.Lobby,
			door = DoorKind.Hotel,
			doorTitle = "LOBBY",
			caption = "THE HOTEL  //  LOCKDOWN",
			cash = 200000L
		}.Survive(Faction.Enforcer, 60f, "Survive the HSC lockdown", Hsc("Attention. This building is under HSC quarantine. Remain where you are."), Col("Don't take it personally. Procedure.")).Boss("hunterkiller", "Destroy the HSC Hunter-Killer", You("They sent a hunter after the hunter.")).Then(Col("You passed. Congratulations. Now go up to the roof and finish the job you were rebuilt for.")));
		Add(new MissionDef
		{
			id = "roof",
			title = "Rogue Unit",
			code = "FINALE",
			zone = ZoneId.Rich,
			level = 30,
			giver = Giver.Collector,
			callFactory = RoofCall,
			arena = ArenaKind.Roof,
			door = DoorKind.Hotel,
			doorTitle = "ROOF ACCESS",
			caption = "THE ROOF",
			color = new Color(1f, 0.35f, 0.45f),
			finale = true,
			xpShare = 0f
		}.Boss("daughter", "Terminate the rogue cyborg", Col("There it is. HSC-MED-0002. Terminate it.", "There it is. H.S.C. Med, zero zero zero two. Terminate it.")));
	}

	private static IEnumerable<CallLine> HotelCall(string hotel)
	{
		return new CallLine[6]
		{
			T("Next job. " + hotel + ". The penthouse belongs to Silvio Marchetti. They call him the Host."),
			T("He took a component that belongs to HSC, and now he wants to sell it back to us.", "He took a component that belongs to H.S.C., and now he wants to sell it back to us."),
			Me("What part am I missing?"),
			T("Well, that's for you to find out."),
			Me("Ahh, I see. Make me do your dirty work."),
			T("Yeah. Unless you want to be shut down.")
		};
	}

	private static IEnumerable<CallLine> LockdownCall(string hotel)
	{
		return new CallLine[4]
		{
			T("You opened the case. Don't bother lying, the seals report back."),
			Me("HSC-MED-0002. Who is she?", "H.S.C. Med, zero zero zero two. Who is she?"),
			T("Something you weren't cleared to see. HSC has locked down " + hotel + ". Nobody leaves until we know what you know."),
			T("Come back to the lobby and hold still. It'll be quick.")
		};
	}

	private static IEnumerable<CallLine> RoofCall(string hotel)
	{
		return new CallLine[4]
		{
			T("Still running? Fine. Have it your way. Here's your last job."),
			T("A rogue unit. It levelled one of our test facilities, and now it's on the roof of " + hotel + ". Waiting for you."),
			Me("It has a name. Doesn't it?"),
			T("It has a serial number. Terminate it.")
		};
	}
}
