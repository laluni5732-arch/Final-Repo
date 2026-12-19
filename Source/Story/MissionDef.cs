using System;
using System.Collections.Generic;
using Devices;
using Districts;
using Progression;
using UnityEngine;

namespace Story;

public sealed class MissionDef
{
	public string id;

	public int number;

	public string title;

	public string code;

	public ZoneId zone;

	public int level;

	public Giver giver;

	public CallLine[] call;

	public RadioLine[] thought;

	public ArenaKind arena;

	public int variant;

	public DoorKind door;

	public string doorTitle;

	public string doorSub;

	public string caption;

	public Color color = new Color(1f, 0.45f, 0.55f);

	public float dim = 1f;

	public bool hazards;

	public bool interiorless;

	public Func<string, IEnumerable<CallLine>> callFactory;

	public readonly List<MissionStep> steps = new List<MissionStep>();

	public long cash;

	public string[] items;

	public float xpShare = 0.45f;

	public RadioLine[] onEnter;

	public RadioLine[] onComplete;

	public bool finale;

	public string chapter;

	public int gigSeed;

	public long Xp => (long)Mathf.Round(xpShare * (float)PlayerProgress.XpToNext(Mathf.Max(1, level)) / 10f) * 10;

	public string Kicker
	{
		get
		{
			if (number > 0)
			{
				return "MISSION " + number + " / " + StoryMissionList.Count + (string.IsNullOrEmpty(code) ? "" : ("  //  " + code));
			}
			return "HSC GIG  //  LEVEL " + level;
		}
	}

	public string GiverContact => giver switch
	{
		Giver.Collector => "collector", 
		Giver.Kalisky => "dr-kalisky", 
		Giver.Reyes => "officer-reyes", 
		Giver.Juno => "juno", 
		Giver.Unknown => "unknown-caller", 
		_ => null, 
	};

	internal MissionDef Kill(Faction f, int n, string text, params RadioLine[] onStart)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Kill,
			faction = f,
			count = n,
			text = text,
			onStart = onStart
		});
		return this;
	}

	internal MissionDef Wave(Faction f, int n, string text, params RadioLine[] onStart)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Wave,
			faction = f,
			count = n,
			text = text,
			onStart = onStart
		});
		return this;
	}

	internal MissionDef Boss(string boss, string text, params RadioLine[] onStart)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Boss,
			boss = boss,
			text = text,
			onStart = onStart
		});
		return this;
	}

	internal MissionDef Use(PropKind p, string prompt, string text, string[] chips = null, params RadioLine[] onDone)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Use,
			prop = p,
			prompt = prompt,
			text = text,
			chips = chips,
			onDone = onDone
		});
		return this;
	}

	internal MissionDef Multi(PropKind p, int n, string prompt, string text, params RadioLine[] onDone)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Multi,
			prop = p,
			count = n,
			prompt = prompt,
			text = text,
			onDone = onDone
		});
		return this;
	}

	internal MissionDef Survive(Faction f, float seconds, string text, params RadioLine[] onStart)
	{
		steps.Add(new MissionStep
		{
			kind = StepKind.Survive,
			faction = f,
			seconds = seconds,
			text = text,
			onStart = onStart
		});
		return this;
	}

	internal MissionDef Then(params RadioLine[] onDone)
	{
		steps[steps.Count - 1].onDone = onDone;
		return this;
	}

	internal MissionDef Yields(string message)
	{
		steps[steps.Count - 1].yieldMessage = message;
		return this;
	}
}
