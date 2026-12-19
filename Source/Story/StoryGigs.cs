using System;
using System.Collections.Generic;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;

namespace Story;

public static class StoryGigs
{
	private sealed class GigBoard : MonoBehaviour
	{
		private sealed class Slot
		{
			public ZoneId zone;

			public MissionDef gig;

			public StoryProp door;

			public float readyAt;

			public int level;
		}

		private readonly Dictionary<ZoneId, Slot> _slots = new Dictionary<ZoneId, Slot>();

		private float _next;

		private int _seed = Environment.TickCount & 0xFFFF;

		private bool _announced;

		internal IEnumerable<Transform> Doors()
		{
			foreach (Slot value in _slots.Values)
			{
				if (value.door != null)
				{
					yield return value.door.transform;
				}
			}
		}

		private void Update()
		{
			if (Time.time < _next)
			{
				return;
			}
			_next = Time.time + 2f;
			try
			{
				Refresh();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}

		private void Refresh()
		{
			if (!GameFlow.InGame || !CityZones.HasLayout)
			{
				return;
			}
			List<ZoneId> list = new List<ZoneId>();
			if (Unlocked)
			{
				int num = 3;
				while (num >= 0 && list.Count < 3)
				{
					if (!CityZones.IsLocked((ZoneId)num))
					{
						list.Add((ZoneId)num);
					}
					num--;
				}
			}
			foreach (ZoneId value2 in Enum.GetValues(typeof(ZoneId)))
			{
				_slots.TryGetValue(value2, out var value);
				if (!list.Contains(value2))
				{
					if (value != null && value.door != null && !InGig)
					{
						Remove(value);
					}
					continue;
				}
				if (value == null)
				{
					Dictionary<ZoneId, Slot> slots = _slots;
					Slot obj = new Slot
					{
						zone = value2
					};
					value = obj;
					slots[value2] = obj;
				}
				if (!InGig)
				{
					Range(value2, out var min, out var max);
					int num2 = Mathf.Clamp(PlayerProgress.Level, min, max);
					if (value.door != null && num2 - value.level >= 3)
					{
						Remove(value);
					}
					if (value.door == null && Time.time >= value.readyAt)
					{
						Put(value, num2);
					}
				}
			}
			if (Unlocked && !_announced && list.Count > 0)
			{
				_announced = true;
				if (!StoryState.HasFlag("gigs-intro"))
				{
					StoryState.SetFlag("gigs-intro");
					StoryMissions.Say(IntroLines, "HSC GIGS", Amber);
				}
			}
		}

		private void Put(Slot s, int lvl)
		{
			_seed = (_seed * 1103515245 + 12345) & 0x7FFFFFFF;
			MissionDef missionDef = Make(s.zone, _seed);
			if (!StoryMissionRunner.SidewalkSpot(s.zone, missionDef.id, out var pos, out var facing))
			{
				return;
			}
			Transform door = StoryMissions.Door;
			if (door != null && (door.position - pos).sqrMagnitude < 625f && !StoryMissionRunner.SidewalkSpot(s.zone, missionDef.id + "b", out pos, out facing))
			{
				return;
			}
			Transform root;
			StoryProp p = StoryMissionRunner.BuildPost(pos, facing, "HSC GIG", missionDef.doorSub, "LEVEL " + missionDef.level + "  //  $" + missionDef.cash.ToString("N0"), Amber, new Color(0.3f, 0.85f, 1f), out root);
			MissionDef gig = missionDef;
			p.prompt = () => "Take the HSC gig: " + gig.doorSub + " (level " + gig.level + ")";
			p.use = delegate
			{
				StoryMissionRunner runner = StoryMissions.Runner;
				if (!(runner == null) && !StoryMissions.InArena)
				{
					runner.EnterGig(gig, p.transform);
				}
			};
			MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, Amber, "$", "HSC Gig", clampToEdge: true, 24f, 20).category = MapCategory.Hsc;
			s.gig = missionDef;
			s.door = p;
			s.level = missionDef.level;
		}

		private void Remove(Slot s)
		{
			if (s.door != null)
			{
				GameObject obj = s.door.transform.root.gameObject;
				obj.SetActive(value: false);
				UnityEngine.Object.Destroy(obj);
			}
			s.door = null;
			s.gig = null;
		}

		internal void Done(MissionDef m)
		{
			foreach (Slot value in _slots.Values)
			{
				if (value.gig == m)
				{
					Remove(value);
					value.readyAt = Time.time + Cooldown;
				}
			}
		}

		internal bool EnterNow(ZoneId? zone)
		{
			foreach (Slot value in _slots.Values)
			{
				if (!(value.door == null) && (!zone.HasValue || value.zone == zone.Value))
				{
					value.door.Interact();
					return true;
				}
			}
			return false;
		}
	}

	public static float Cooldown = 60f;

	private static GigBoard _board;

	private static readonly Color Amber = new Color(1f, 0.72f, 0.22f);

	private static readonly string[] Titles = new string[5] { "Clear Out", "Hold the Line", "Recovery", "Sabotage", "Lieutenant" };

	internal static readonly RadioLine[] IntroLines = new RadioLine[2]
	{
		new RadioLine(Speaker.Collector, "Between my jobs, you'll take HSC gigs. Amber beacons. Small work, small pay, and it keeps your hardware warm."),
		new RadioLine(Speaker.Collector, "You'll want the levels. The Slums don't let in hunters under level twelve, and Rich wants twenty-two.")
	};

	public static bool InGig
	{
		get
		{
			if (StoryMissions.Runner != null)
			{
				return StoryMissions.Runner.InGig;
			}
			return false;
		}
	}

	public static bool Unlocked
	{
		get
		{
			if (StoryState.TutorialDone)
			{
				return StoryState.MissionIndex >= 1;
			}
			return false;
		}
	}

	public static IEnumerable<Transform> Doors
	{
		get
		{
			if (!(_board != null))
			{
				return new Transform[0];
			}
			return _board.Doors();
		}
	}

	public static int DoneThisSession { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_board = null;
		DoneThisSession = 0;
		Cooldown = 60f;
	}

	public static void Begin()
	{
		if (!(_board != null))
		{
			_board = new GameObject("HSC Gigs").AddComponent<GigBoard>();
		}
	}

	public static bool EnterNow(ZoneId? zone = null)
	{
		if (_board != null)
		{
			return _board.EnterNow(zone);
		}
		return false;
	}

	public static void Range(ZoneId z, out int min, out int max)
	{
		switch (z)
		{
		case ZoneId.Subs:
			min = 3;
			max = 14;
			break;
		case ZoneId.Slums:
			min = 12;
			max = 24;
			break;
		case ZoneId.Rich:
			min = 22;
			max = 50;
			break;
		default:
			min = 1;
			max = 7;
			break;
		}
	}

	internal static void Completed(MissionDef m)
	{
		long xp = m.Xp;
		if (xp > 0)
		{
			PlayerProgress.AddXp(xp, "HSC gig");
		}
		if (m.cash > 0)
		{
			NetAccount current = NetAccounts.Current;
			if (current != null)
			{
				Bank.Deposit(current, m.cash, "HSC // gig: " + m.title);
				HscDebt.WorkPaid(current, m.cash, DebtSource.Mission, "Gig: " + m.title);
			}
		}
		DoneThisSession++;
		HUDFeed.Post("GIG COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP  //  $" + m.cash.ToString("N0"), m.color);
		PlayerProgress.AddStat("gigs", 1.0);
		StoryState.GigsDone++;
		if (_board != null)
		{
			_board.Done(m);
		}
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	internal static void CrewCompleted(MissionDef m)
	{
		long xp = m.Xp;
		if (xp > 0)
		{
			PlayerProgress.AddXp(xp, "Crew gig");
		}
		if (m.cash > 0)
		{
			NetAccount current = NetAccounts.Current;
			if (current != null)
			{
				Bank.Deposit(current, m.cash, "HSC // crew gig: " + m.title);
				HscDebt.WorkPaid(current, m.cash, DebtSource.Mission, "Crew gig: " + m.title);
			}
		}
		DoneThisSession++;
		HUDFeed.Post("CREW GIG COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP  //  $" + m.cash.ToString("N0"), m.color);
		PlayerProgress.AddStat("gigs", 1.0);
		StoryState.GigsDone++;
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	internal static MissionDef Make(ZoneId zone, int seed)
	{
		Range(zone, out var min, out var max);
		return Make(zone, seed, Mathf.Clamp(PlayerProgress.Level, min, max));
	}

	internal static MissionDef Make(ZoneId zone, int seed, int level)
	{
		System.Random random = new System.Random(seed);
		int num = random.Next(Titles.Length);
		Faction f = PickFaction(zone, random);
		(ArenaKind, int) tuple = PickArena(zone, random);
		ArenaKind item = tuple.Item1;
		int item2 = tuple.Item2;
		MissionDef missionDef = new MissionDef
		{
			id = "gig-" + zone.ToString().ToLowerInvariant() + "-" + seed,
			number = 0,
			title = "HSC Gig: " + Titles[num],
			zone = zone,
			level = level,
			giver = Giver.Collector,
			arena = item,
			variant = item2,
			doorTitle = "HSC GIG",
			doorSub = Titles[num],
			caption = "HSC GIG  //  " + Titles[num].ToUpperInvariant(),
			color = Amber,
			xpShare = 0.22f,
			cash = 2000 + 1500L * (long)level,
			interiorless = (item == ArenaKind.Yard || item == ArenaKind.Scrapyard),
			gigSeed = seed
		};
		int num2 = 4 + level / 8;
		switch (num)
		{
		case 0:
			missionDef.Kill(f, num2 + 1, "Clear the place out");
			missionDef.Wave(f, 2 + level / 10, "Deal with their backup");
			break;
		case 1:
			missionDef.Kill(f, 3, "Take the place");
			missionDef.Survive(f, 40f, "Hold it for HSC");
			break;
		case 2:
			missionDef.Kill(f, num2, "Clear out the squatters");
			missionDef.Use(PropKind.Crate, "Grab the HSC crate", "Recover the HSC crate", null);
			break;
		case 3:
			missionDef.Kill(f, num2 - 1, "Take out the guards");
			missionDef.Multi(PropKind.Charge, 3, "Plant the charge", "Plant the charges");
			break;
		default:
			missionDef.Kill(f, num2 - 1, "Take out the lieutenant's crew");
			missionDef.Boss("lt:" + f, "Take down the lieutenant");
			missionDef.xpShare = 0.26f;
			missionDef.cash += 1000L * (long)level;
			break;
		}
		missionDef.onEnter = new RadioLine[1]
		{
			new RadioLine(Speaker.Collector, GigLine(num, random))
		};
		return missionDef;
	}

	private static string GigLine(int kind, System.Random rng)
	{
		string[][] array = new string[5][]
		{
			new string[2] { "HSC wants this building empty. You're the eviction notice.", "Clear it out. Bill us for the ammunition. We won't pay it." },
			new string[2] { "HSC is moving in. Hold the place until the paperwork clears.", "Hold it. They'll come back for it. Make them regret it." },
			new string[2] { "Somebody lifted an HSC crate. It's in there. Bring it back sealed.", "One crate, HSC seal. Don't open it. I'll know." },
			new string[2] { "The owners refused our offer. Make the building... less valuable.", "Three charges. Then it's a demolition, and demolitions are cheap." },
			new string[2] { "There's a lieutenant in there who owes HSC more than you do. Collect.", "A mid-level nobody with a big mouth. Close it." }
		};
		string[] array2 = array[Mathf.Clamp(kind, 0, array.Length - 1)];
		return array2[rng.Next(array2.Length)];
	}

	private static Faction PickFaction(ZoneId z, System.Random rng)
	{
		Faction[] array = z switch
		{
			ZoneId.Subs => new Faction[3]
			{
				Faction.Smuggler,
				Faction.Thug,
				Faction.Security
			}, 
			ZoneId.Slums => new Faction[5]
			{
				Faction.Crew,
				Faction.Ghoul,
				Faction.Scrapper,
				Faction.Cook,
				Faction.Enforcer
			}, 
			ZoneId.Rich => new Faction[3]
			{
				Faction.Security,
				Faction.Enforcer,
				Faction.Security
			}, 
			_ => new Faction[3]
			{
				Faction.Thug,
				Faction.Security,
				Faction.Droid
			}, 
		};
		return array[rng.Next(array.Length)];
	}

	private static (ArenaKind, int) PickArena(ZoneId z, System.Random rng)
	{
		(ArenaKind, int)[] array = z switch
		{
			ZoneId.Subs => new(ArenaKind, int)[5]
			{
				(ArenaKind.House, 0),
				(ArenaKind.House, 1),
				(ArenaKind.Garage, 1),
				(ArenaKind.Yard, 0),
				(ArenaKind.Warehouse, 0)
			}, 
			ZoneId.Slums => new(ArenaKind, int)[6]
			{
				(ArenaKind.Warehouse, 1),
				(ArenaKind.Tunnel, 0),
				(ArenaKind.House, 3),
				(ArenaKind.Yard, 1),
				(ArenaKind.Lab, 3),
				(ArenaKind.Scrapyard, 0)
			}, 
			ZoneId.Rich => new(ArenaKind, int)[5]
			{
				(ArenaKind.Mansion, 0),
				(ArenaKind.Office, 2),
				(ArenaKind.Garage, 2),
				(ArenaKind.Vault, 0),
				(ArenaKind.Pawn, 1)
			}, 
			_ => new(ArenaKind, int)[5]
			{
				(ArenaKind.Garage, 0),
				(ArenaKind.Warehouse, 0),
				(ArenaKind.Office, 0),
				(ArenaKind.Lab, 1),
				(ArenaKind.ServerRoom, 0)
			}, 
		};
		return array[rng.Next(array.Length)];
	}
}
