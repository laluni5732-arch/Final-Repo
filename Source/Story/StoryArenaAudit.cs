using System;
using System.Collections.Generic;
using System.Text;
using Districts;
using UnityEngine;

namespace Story;

public static class StoryArenaAudit
{
	public static int Run(bool logMoves = false)
	{
		if (!Application.isPlaying)
		{
			Debug.LogWarning("[Arena audit] Run it in play mode.");
			return -1;
		}
		List<MissionDef> list = new List<MissionDef>();
		HashSet<string> seen = new HashSet<string>();
		foreach (MissionDef item in StoryMissionList.All)
		{
			Add(item, list, seen);
		}
		foreach (ZoneId value in Enum.GetValues(typeof(ZoneId)))
		{
			StoryGigs.Range(value, out var min, out var max);
			for (int i = 0; i < 60; i++)
			{
				Add(StoryGigs.Make(value, i, (min + max) / 2), list, seen);
			}
		}
		int num = 0;
		int num2 = 0;
		StringBuilder stringBuilder = new StringBuilder();
		foreach (MissionDef item2 in list)
		{
			Vector3 vector = new Vector3(-30000f + (float)num2++ * 200f, 0f, -30000f);
			List<string> list2 = new List<string>();
			List<string> list3 = new List<string>();
			StoryArena storyArena = null;
			try
			{
				storyArena = StoryArenas.Build(item2, vector, Vector3.back, vector + Vector3.back * 3f, Quaternion.identity, "Audit Hotel");
				if (storyArena == null)
				{
					list2.Add("didn't build");
				}
				else
				{
					StoryArenas.AuditLayout(storyArena, list2);
					foreach (MissionStep step in item2.steps)
					{
						if (step.kind == StepKind.Use && storyArena.loot == null)
						{
							Pose pose = StoryArenas.UsePose(storyArena);
							StoryArenas.PlaceProp(storyArena, step.prop, pose, out var root);
							StoryArenas.AuditProp(storyArena, root, pose, list2, list3);
						}
						else if (step.kind == StepKind.Multi)
						{
							for (int j = 0; j < Mathf.Max(1, step.count); j++)
							{
								Pose pose2 = StoryArenas.MultiPose(storyArena, j);
								StoryArenas.PlaceProp(storyArena, step.prop, pose2, out var root2);
								StoryArenas.AuditProp(storyArena, root2, pose2, list2, list3);
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				list2.Add("threw " + ex.GetType().Name + ": " + ex.Message);
				Debug.LogException(ex);
			}
			finally
			{
				if (storyArena != null && storyArena.root != null)
				{
					UnityEngine.Object.DestroyImmediate(storyArena.root.gameObject);
				}
			}
			num += list2.Count;
			if (list2.Count == 0 && (!logMoves || list3.Count == 0))
			{
				continue;
			}
			stringBuilder.Append("\n").Append(Name(item2)).Append(':');
			foreach (string item3 in list2)
			{
				stringBuilder.Append("\n   ! ").Append(item3);
			}
			if (!logMoves)
			{
				continue;
			}
			foreach (string item4 in list3)
			{
				stringBuilder.Append("\n   - ").Append(item4);
			}
		}
		string text = "[Arena audit] " + list.Count + " arena set-ups checked, " + num + " problem(s).";
		if (num > 0)
		{
			Debug.LogWarning(text + stringBuilder);
		}
		else
		{
			Debug.Log(text + stringBuilder);
		}
		return num;
	}

	private static void Add(MissionDef m, List<MissionDef> todo, HashSet<string> seen)
	{
		if (m == null)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder().Append(m.arena).Append('/').Append(m.variant)
			.Append('/')
			.Append(m.hazards);
		foreach (MissionStep step in m.steps)
		{
			if (step.kind == StepKind.Use || step.kind == StepKind.Multi)
			{
				stringBuilder.Append('/').Append(step.kind).Append(step.prop)
					.Append(step.count);
			}
		}
		if (seen.Add(stringBuilder.ToString()))
		{
			todo.Add(m);
		}
	}

	private static string Name(MissionDef m)
	{
		return m.arena.ToString() + " v" + m.variant + " (" + ((m.number > 0) ? ("mission " + m.number + " " + m.id) : m.id) + ")";
	}
}
