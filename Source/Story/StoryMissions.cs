using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;
using Voices;

namespace Story;

public static class StoryMissions
{
	public enum Stage
	{
		None,
		HospitalCall,
		Hospital,
		SlumsCall,
		Slums,
		HotelCall,
		Hotel,
		RevelationCall,
		Rooftop,
		Epilogue
	}

	public static float CallDelay = 25f;

	public static bool IgnoreLevels;

	private static StoryMissionRunner _runner;

	private static MainStoryQuest _quest;

	public static Func<int, int> CrewCount;

	public static Func<Vector3, string, bool> JoinCrewAt;

	public static int Index => Mathf.Clamp(StoryState.MissionIndex, 0, StoryMissionList.Count);

	public static bool Finished => Index >= StoryMissionList.Count;

	public static MissionDef Mission
	{
		get
		{
			if (!Finished)
			{
				return StoryMissionList.Get(Index);
			}
			return null;
		}
	}

	public static bool Accepted
	{
		get
		{
			if (StoryState.MissionActive)
			{
				return !Finished;
			}
			return false;
		}
	}

	public static Stage Current => (Stage)Mathf.Clamp(StoryState.MissionStage, 0, 9);

	public static StoryArena Arena
	{
		get
		{
			if (!(_runner != null))
			{
				return null;
			}
			return _runner.arena;
		}
	}

	public static bool InArena => Arena != null;

	public static bool InFight
	{
		get
		{
			if (_runner != null)
			{
				return _runner.InFight;
			}
			return false;
		}
	}

	public static string Objective
	{
		get
		{
			if (!(_runner != null))
			{
				return "";
			}
			return _runner.ObjectiveText;
		}
	}

	public static Vector3? ObjectiveTarget
	{
		get
		{
			if (!(_runner != null))
			{
				return null;
			}
			return _runner.ObjectiveTarget;
		}
	}

	public static Transform Door
	{
		get
		{
			if (!(_runner != null) || !_runner.DoorCurrent)
			{
				return null;
			}
			return _runner.door.transform;
		}
	}

	public static CrewMissionSpec CrewSpec
	{
		get
		{
			if (!(_runner != null))
			{
				return null;
			}
			return _runner.Spec;
		}
	}

	public static bool Following
	{
		get
		{
			if (_runner != null)
			{
				return _runner.Following;
			}
			return false;
		}
	}

	public static bool OwnsArena
	{
		get
		{
			if (_runner != null && _runner.arena != null)
			{
				return !_runner.Following;
			}
			return false;
		}
	}

	public static CrewMissionStatus? OwnStatus
	{
		get
		{
			if (!OwnsArena)
			{
				return null;
			}
			return _runner.OwnStatusNow();
		}
	}

	public static bool CanJoinCrew
	{
		get
		{
			string why;
			if (_runner != null)
			{
				return _runner.CanJoin(out why);
			}
			return false;
		}
	}

	internal static StoryMissionRunner Runner => _runner;

	public static event Action<CrewMissionSpec> CrewOpened;

	public static event Action<CrewMissionStatus> CrewProgress;

	public static event Action<int, bool> CrewClosed;

	public static event Action<int, int, int> CrewUseRequested;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_runner = null;
		_quest = null;
		CallDelay = 25f;
		IgnoreLevels = false;
		StoryMissions.CrewOpened = null;
		StoryMissions.CrewProgress = null;
		StoryMissions.CrewClosed = null;
		StoryMissions.CrewUseRequested = null;
		CrewCount = null;
		JoinCrewAt = null;
	}

	public static bool JoinCrew(CrewMissionSpec spec, CrewMissionStatus? status)
	{
		if (_runner != null)
		{
			return _runner.JoinCrew(spec, status);
		}
		return false;
	}

	public static void CrewStatus(CrewMissionStatus s)
	{
		_runner?.ApplyCrew(s, catchingUp: false);
	}

	public static void CrewEnded(int token, bool complete)
	{
		_runner?.CrewEnded(token, complete);
	}

	public static void CrewUse(int token, int step, int prop)
	{
		_runner?.CrewUse(token, step, prop);
	}

	internal static void RaiseOpened(CrewMissionSpec s)
	{
		try
		{
			StoryMissions.CrewOpened?.Invoke(s);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	internal static void RaiseProgress(CrewMissionStatus s)
	{
		try
		{
			StoryMissions.CrewProgress?.Invoke(s);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	internal static void RaiseClosed(int token, bool complete)
	{
		try
		{
			StoryMissions.CrewClosed?.Invoke(token, complete);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	internal static void RaiseUse(int token, int step, int prop)
	{
		try
		{
			StoryMissions.CrewUseRequested?.Invoke(token, step, prop);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	internal static int Crew(int token)
	{
		if (CrewCount == null || token == 0)
		{
			return 1;
		}
		try
		{
			return Mathf.Max(1, CrewCount(token));
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			return 1;
		}
	}

	public static void Begin()
	{
		if (_runner == null)
		{
			_runner = new GameObject("Story Missions").AddComponent<StoryMissionRunner>();
		}
		if (_quest == null)
		{
			_quest = new MainStoryQuest();
		}
		SideQuests.Register(_quest);
		StoryMissionList.RegisterContacts();
		ApplyIdentity();
		SaveSystem.PositionOverride = () => (Arena == null) ? (((Vector3, float)?)null) : new(Vector3, float)?((Arena.exit, Arena.exitRot.eulerAngles.y));
		CityZones.OffStreetsCheck = () => Arena != null;
		StoryContacts.CollectorStory = CollectorLines;
		SyncLegacy();
		_runner.Changed();
		StoryGigs.Begin();
		MissionWaypoint.Ensure();
	}

	public static void CallSoon(float delay)
	{
		if (_runner != null)
		{
			_runner.callAt = Time.time + Mathf.Max(0f, delay);
		}
	}

	public static void ApplyIdentity()
	{
		if (StoryState.PlaysDaughter)
		{
			PhoneCall.PlayerVoice = () => VoiceCast.Daughter;
		}
	}

	public static void SetStage(Stage s)
	{
		if (s == Stage.Epilogue)
		{
			SetMission(StoryMissionList.Count, active: false);
			return;
		}
		StoryMissionList.FromLegacyStage((int)s, out var index, out var active);
		SetMission(index, active);
	}

	public static void SetMission(int index, bool active)
	{
		index = Mathf.Clamp(index, 0, StoryMissionList.Count);
		if (index == StoryState.MissionIndex && active == StoryState.MissionActive)
		{
			return;
		}
		bool flag = index != StoryState.MissionIndex;
		StoryState.MissionIndex = index;
		StoryState.MissionActive = active && index < StoryMissionList.Count;
		SyncLegacy();
		Debug.Log("[Story] Mission " + (index + 1) + " / " + StoryMissionList.Count + (StoryState.MissionActive ? " (active)" : "") + ((index < StoryMissionList.Count) ? (": " + StoryMissionList.Get(index).title) : " (story done)"));
		if (_runner != null)
		{
			if (flag)
			{
				_runner.Changed();
			}
			_runner.DoorNow();
		}
		if (_quest != null)
		{
			SideQuests.Notify(_quest, Finished ? "done" : "step");
		}
	}

	private static void SyncLegacy()
	{
		if (StoryState.TutorialDone || StoryState.MissionIndex != 0 || StoryState.MissionActive)
		{
			int missionIndex = StoryState.MissionIndex;
			bool missionActive = StoryState.MissionActive;
			int num = StoryMissionList.IndexOf("bar");
			int num2 = StoryMissionList.IndexOf("penthouse");
			int num3 = StoryMissionList.IndexOf("roof");
			int missionStage = ((missionIndex >= StoryMissionList.Count) ? 9 : ((missionIndex >= num3) ? (missionActive ? 8 : 7) : ((missionIndex >= num2) ? ((missionIndex == num2 && !missionActive) ? 5 : 6) : ((missionIndex < num) ? ((missionIndex == 0 && !missionActive) ? 1 : 2) : ((missionIndex == num && !missionActive) ? 3 : 4)))));
			StoryState.MissionStage = missionStage;
		}
	}

	public static void Skip(string id, bool active = false)
	{
		int num = StoryMissionList.IndexOf(id);
		if (num < 0)
		{
			Debug.LogWarning("[Story] No mission " + id);
			return;
		}
		SetMission(num, active);
		if (_runner != null)
		{
			_runner.Changed();
			_runner.callAt = Time.time;
		}
	}

	public static void Skip(Stage s)
	{
		SetStage(s);
		if (_runner != null)
		{
			_runner.Changed();
			_runner.callAt = Time.time;
		}
	}

	public static bool EnterNow()
	{
		if (_runner == null || _runner.door == null)
		{
			return false;
		}
		_runner.door.Interact();
		return true;
	}

	public static void Hush()
	{
		_runner?.Hush();
	}

	public static bool ForceStep()
	{
		if (_runner != null)
		{
			return _runner.ForceStep();
		}
		return false;
	}

	public static void Leave()
	{
		_runner?.ExitArena(complete: false);
	}

	internal static int PlayerLevel()
	{
		return PlayerProgress.Level;
	}

	internal static bool LevelOk(MissionDef m)
	{
		if (m != null && !IgnoreLevels)
		{
			return PlayerLevel() >= m.level;
		}
		return true;
	}

	private static IEnumerable<CallLine> CollectorLines()
	{
		MissionDef mission = Mission;
		if (!Finished && (mission == null || !StoryState.TutorialDone))
		{
			return null;
		}
		return CollectorLinesFor(Finished, StoryState.PlaysDaughter, StoryState.Ending, mission, Accepted, mission != null && LevelOk(mission));
	}

	internal static IEnumerable<CallLine> CollectorLinesFor(bool finished, bool daughter, string ending, MissionDef m, bool accepted, bool levelOk)
	{
		if (finished)
		{
			if (daughter)
			{
				return new CallLine[3]
				{
					CallLine.Them("Zero zero zero two. You're not supposed to have this number."),
					CallLine.Me("I have his. Give him back."),
					CallLine.Them("Come and take him.")
				};
			}
			if (ending == "ended")
			{
				return new CallLine[2]
				{
					CallLine.Them("Your balance is lower than it's ever been. Don't make me regret it."),
					CallLine.Me("You won't see me coming.")
				};
			}
			return null;
		}
		if (m == null)
		{
			return null;
		}
		if (!accepted)
		{
			if (levelOk)
			{
				return new CallLine[1] { CallLine.Them("I'll call you. Don't call me.") };
			}
			return new CallLine[3]
			{
				CallLine.Them("I don't have work for a hunter your size. Come back at level " + m.level + "."),
				CallLine.Me("And until then?"),
				CallLine.Them("Bounties. HSC gigs. Anything that makes you worth the hardware.")
			};
		}
		switch (m.id)
		{
		case "bar":
			return new CallLine[3]
			{
				CallLine.Them("The Rusty Halo. Rook. I wasn't unclear."),
				CallLine.Me("I'm on my way."),
				CallLine.Them("Then walk faster.")
			};
		case "penthouse":
			return new CallLine[3]
			{
				CallLine.Them("Marchetti. The penthouse. My component. Go."),
				CallLine.Me("And then?"),
				CallLine.Them("And then you get to keep existing.")
			};
		case "roof":
			return new CallLine[3]
			{
				CallLine.Them("It's on the roof. Terminate it."),
				CallLine.Me("Who is she?"),
				CallLine.Them("Property. Go.")
			};
		default:
			if (m.giver != Giver.Collector)
			{
				return new CallLine[1] { CallLine.Them("Aren't you busy with someone else's errand? Finish it. Then you're mine again.") };
			}
			return (m.number % 3) switch
			{
				0 => new CallLine[2]
				{
					CallLine.Them(m.title + ". You have the address. Go."),
					CallLine.Me("Going.")
				}, 
				1 => new CallLine[2]
				{
					CallLine.Them("Every minute on this line is a minute you're not doing " + m.title.ToLowerInvariant() + "."),
					CallLine.Me("I'm on it.")
				}, 
				_ => new CallLine[2]
				{
					CallLine.Them("Follow the beacon. It's not complicated. Neither are you."),
					CallLine.Me("Charming.")
				}, 
			};
		}
	}

	public static void GiveChip(string memoryId)
	{
		MemoryRecord memoryRecord = MemoryLibrary.Get(memoryId);
		if (memoryRecord == null)
		{
			Debug.LogWarning("[Story] No memory " + memoryId);
			return;
		}
		if (HasChip(memoryId))
		{
			HUDMessages.Show("You already have the memory chip: " + memoryRecord.title + ".", memoryRecord.accent);
			return;
		}
		ItemDefinition itemDefinition = SaveSystem.FindItem(memoryRecord.itemKey);
		if (itemDefinition == null)
		{
			MemoryChipDefinition memoryChipDefinition = ScriptableObject.CreateInstance<MemoryChipDefinition>();
			memoryChipDefinition.name = memoryRecord.itemKey;
			memoryChipDefinition.hideFlags = HideFlags.DontSave;
			memoryChipDefinition.displayName = "Memory Chip: " + memoryRecord.title;
			memoryChipDefinition.description = memoryRecord.blurb;
			memoryChipDefinition.category = ItemCategory.Tool;
			memoryChipDefinition.rarity = ItemRarity.Legendary;
			memoryChipDefinition.iconShape = ItemIconShape.Chip;
			memoryChipDefinition.iconTint = memoryRecord.accent;
			memoryChipDefinition.memoryId = memoryRecord.id;
			itemDefinition = memoryChipDefinition;
			Debug.LogWarning("[Story] Chip item " + memoryRecord.itemKey + " is missing: run Tools > Story > Build Story Items.");
		}
		GiveItem(itemDefinition, 1);
		StoryState.SetFlag("chip:" + memoryId);
		HUDFeed.Post("MEMORY CHIP", memoryRecord.label + "  //  " + memoryRecord.title, memoryRecord.accent);
		HUDMessages.Show("Memory chip: " + memoryRecord.title + ". Select it on your hotbar and use it to remember.", memoryRecord.accent);
		DeviceSounds.Success();
	}

	public static bool HasChip(string memoryId)
	{
		return StoryState.HasFlag("chip:" + memoryId);
	}

	internal static void GiveItem(ItemDefinition item, int count)
	{
		if (!(item == null) && count > 0)
		{
			PlayerInventory local = PlayerInventory.Local;
			ItemStack stack = new ItemStack(item, count);
			if (!(local != null) || !local.TryAdd(stack))
			{
				GameObject player = CityPlayerSpawner.Player;
				Vector3 position = ((player != null) ? (player.transform.position + player.transform.forward * 0.8f + Vector3.up * 0.3f) : Vector3.zero);
				GameObject gameObject = new GameObject("Pickup - " + item.DisplayName);
				gameObject.transform.position = position;
				ItemPickup itemPickup = gameObject.AddComponent<ItemPickup>();
				itemPickup.item = item;
				itemPickup.count = count;
			}
		}
	}

	internal static StoryRadio.Line ToRadio(RadioLine l)
	{
		if (l.contact != Giver.None)
		{
			ContactLook(l.contact, out var voice, out var name, out var color);
			return new StoryRadio.Line(VoiceCast.OverArmband(voice), name, color, l.text, l.spoken);
		}
		VoiceProfile voiceProfile = MemoryLibrary.VoiceOf(l.who);
		Speaker who = l.who;
		if ((who == Speaker.Kalisky || who == Speaker.Collector) ? true : false)
		{
			voiceProfile = VoiceCast.OverArmband(voiceProfile);
		}
		string who2 = ((l.who == Speaker.FatherCyborg) ? "You" : MemoryLibrary.NameOf(l.who));
		return new StoryRadio.Line(voiceProfile, who2, MemoryLibrary.ColorOf(l.who), l.text, l.spoken);
	}

	internal static void ContactLook(Giver g, out VoiceProfile voice, out string name, out Color color)
	{
		switch (g)
		{
		case Giver.Collector:
			voice = VoiceCast.Collector;
			name = "The Collector";
			color = MemoryLibrary.ColorOf(Speaker.Collector);
			break;
		case Giver.Kalisky:
			voice = VoiceCast.DrKalisky;
			name = "Dr. Kalisky";
			color = MemoryLibrary.ColorOf(Speaker.Kalisky);
			break;
		case Giver.Reyes:
			voice = StoryMissionList.ReyesVoice;
			name = "Officer Reyes";
			color = StoryMissionList.ReyesColor;
			break;
		case Giver.Juno:
			voice = StoryMissionList.JunoVoice;
			name = "Juno";
			color = StoryMissionList.JunoColor;
			break;
		case Giver.Unknown:
			voice = StoryMissionList.UnknownVoice;
			name = "Unknown Caller";
			color = StoryMissionList.UnknownColor;
			break;
		default:
			voice = MemoryLibrary.HunterVoice;
			name = "You";
			color = MemoryLibrary.ColorOf(Speaker.FatherCyborg);
			break;
		}
	}

	internal static void Say(RadioLine[] lines, string header = null, Color? accent = null, Action done = null)
	{
		if (lines == null || lines.Length == 0)
		{
			done?.Invoke();
			return;
		}
		List<StoryRadio.Line> list = new List<StoryRadio.Line>(lines.Length);
		foreach (RadioLine l in lines)
		{
			list.Add(ToRadio(l));
		}
		if (_runner != null)
		{
			_runner.Queue(list, header, accent, done);
		}
		else
		{
			StoryRadio.Play(list, header, accent, done);
		}
	}
}
