using System;
using System.Collections.Generic;
using UnityEngine;

namespace Story;

public static class StoryState
{
	private static readonly HashSet<string> Flags = new HashSet<string>();

	private static readonly HashSet<string> Memories = new HashSet<string>();

	public static bool IntroSeen { get; set; }

	public static bool WokeUp { get; set; }

	public static int TutorialStep { get; set; }

	public static bool TutorialDone { get; set; }

	public static int MissionStage { get; set; }

	public static int MissionIndex { get; set; }

	public static bool MissionActive { get; set; }

	public static int GigsDone { get; set; }

	public static string Ending { get; set; } = "";

	public static string FormerCharacter { get; set; } = "";

	public static bool PlaysDaughter => Ending == "spared";

	public static IEnumerable<string> AllMemories => Memories;

	public static event Action Loaded;

	public static bool HasMemory(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			return Memories.Contains(id);
		}
		return false;
	}

	public static void AddMemory(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			Memories.Add(id);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		bool num = (TutorialDone = false);
		WokeUp = num;
		IntroSeen = num;
		TutorialStep = 0;
		MissionStage = 0;
		MissionIndex = 0;
		MissionActive = false;
		GigsDone = 0;
		Ending = (FormerCharacter = "");
		Flags.Clear();
		Memories.Clear();
		StoryState.Loaded = null;
	}

	public static bool HasFlag(string flag)
	{
		if (!string.IsNullOrEmpty(flag))
		{
			return Flags.Contains(flag);
		}
		return false;
	}

	public static void SetFlag(string flag, bool on = true)
	{
		if (!string.IsNullOrEmpty(flag))
		{
			if (on)
			{
				Flags.Add(flag);
			}
			else
			{
				Flags.Remove(flag);
			}
		}
	}

	public static StorySaveData Capture()
	{
		return new StorySaveData
		{
			version = 2,
			missionIndex = MissionIndex,
			missionActive = MissionActive,
			gigsDone = GigsDone,
			introSeen = IntroSeen,
			wokeUp = WokeUp,
			tutorialStep = TutorialStep,
			tutorialDone = TutorialDone,
			flags = new List<string>(Flags),
			missionStage = MissionStage,
			ending = (Ending ?? ""),
			memories = new List<string>(Memories),
			formerCharacter = (FormerCharacter ?? "")
		};
	}

	public static void Load(StorySaveData data, bool newGame = false)
	{
		Flags.Clear();
		Memories.Clear();
		MissionStage = 0;
		MissionIndex = 0;
		MissionActive = false;
		GigsDone = 0;
		Ending = (FormerCharacter = "");
		if (data == null || data.version == 0)
		{
			bool num = (TutorialDone = !newGame);
			WokeUp = num;
			IntroSeen = num;
			TutorialStep = 0;
		}
		else
		{
			IntroSeen = data.introSeen;
			WokeUp = data.wokeUp;
			TutorialStep = data.tutorialStep;
			TutorialDone = data.tutorialDone;
			if (data.flags != null)
			{
				foreach (string flag2 in data.flags)
				{
					if (!string.IsNullOrEmpty(flag2))
					{
						Flags.Add(flag2);
					}
				}
			}
			MissionStage = Mathf.Max(0, data.missionStage);
			Ending = data.ending ?? "";
			FormerCharacter = data.formerCharacter ?? "";
			if (data.memories != null)
			{
				foreach (string memory in data.memories)
				{
					if (!string.IsNullOrEmpty(memory))
					{
						Memories.Add(memory);
					}
				}
			}
			GigsDone = Mathf.Max(0, data.gigsDone);
			if (data.version >= 2)
			{
				MissionIndex = Mathf.Max(0, data.missionIndex);
				MissionActive = data.missionActive;
			}
			else
			{
				StoryMissionList.FromLegacyStage(MissionStage, out var index, out var active);
				MissionIndex = index;
				MissionActive = active;
			}
		}
		StoryState.Loaded?.Invoke();
	}
}
