using System;
using System.Collections.Generic;
using UnityEngine;

namespace Progression;

public static class PlayerProgress
{
	public const int MaxLevel = 50;

	public const int PointsPerLevel = 1;

	private static readonly Dictionary<string, int> _ranks = new Dictionary<string, int>();

	private static readonly List<string> _abilities = new List<string>();

	private static readonly Dictionary<string, double> _stats = new Dictionary<string, double>();

	private static readonly Dictionary<string, int> _featTiers = new Dictionary<string, int>();

	private static readonly HashSet<string> _discovered = new HashSet<string>();

	private static string _selectedAbility;

	public static int Level { get; private set; } = 1;

	public static long Xp { get; private set; }

	public static int SkillPoints { get; private set; }

	public static long XpNeeded => XpToNext(Level);

	public static float LevelFraction
	{
		get
		{
			if (Level < 50)
			{
				return Mathf.Clamp01((float)Xp / Mathf.Max(1f, XpNeeded));
			}
			return 1f;
		}
	}

	public static long TotalXp
	{
		get
		{
			long num = Xp;
			for (int i = 1; i < Level; i++)
			{
				num += XpToNext(i);
			}
			return num;
		}
	}

	public static int PointsInSkills
	{
		get
		{
			int num = 0;
			SkillDef[] all = SkillTree.All;
			foreach (SkillDef skillDef in all)
			{
				for (int j = 1; j <= RankOf(skillDef); j++)
				{
					num += skillDef.CostFor(j);
				}
			}
			return num;
		}
	}

	public static IReadOnlyList<string> UnlockedAbilities => _abilities;

	public static string SelectedAbility
	{
		get
		{
			return _selectedAbility;
		}
		set
		{
			_selectedAbility = value;
		}
	}

	public static int DiscoveredCount => _discovered.Count;

	public static event Action Changed;

	public static event Action<long, string> XpGained;

	public static event Action<int, int> LeveledUp;

	public static event Action<FeatDef, int, int> FeatReached;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Reset();
		PlayerProgress.Changed = null;
		PlayerProgress.XpGained = null;
		PlayerProgress.LeveledUp = null;
		PlayerProgress.FeatReached = null;
	}

	private static void Reset()
	{
		Level = 1;
		Xp = 0L;
		SkillPoints = 0;
		_ranks.Clear();
		_abilities.Clear();
		_stats.Clear();
		_featTiers.Clear();
		_discovered.Clear();
		_selectedAbility = null;
	}

	public static long XpToNext(int level)
	{
		if (level >= 50)
		{
			return 0L;
		}
		int num = Mathf.Max(0, level - 1);
		return 500 + 175L * (long)num + 6L * (long)num * num;
	}

	public static void AddXp(long amount, string reason = null)
	{
		if (amount <= 0)
		{
			return;
		}
		if (Level >= 50)
		{
			Raise(delegate
			{
				PlayerProgress.XpGained?.Invoke(amount, reason);
			});
			return;
		}
		Xp += amount;
		Raise(delegate
		{
			PlayerProgress.XpGained?.Invoke(amount, reason);
		});
		while (Level < 50 && Xp >= XpNeeded)
		{
			Xp -= XpNeeded;
			Level++;
			SkillPoints++;
			int lv = Level;
			Raise(delegate
			{
				PlayerProgress.LeveledUp?.Invoke(lv, 1);
			});
			SetStatAtLeast("level", Level);
		}
		if (Level >= 50)
		{
			Xp = 0L;
		}
		RaiseChanged();
	}

	public static void AddSkillPoints(int points)
	{
		if (points > 0)
		{
			SkillPoints += points;
			RaiseChanged();
		}
	}

	public static int RankOf(string skillId)
	{
		if (skillId == null || !_ranks.TryGetValue(skillId, out var value))
		{
			return 0;
		}
		return value;
	}

	public static int RankOf(SkillDef s)
	{
		if (s == null)
		{
			return 0;
		}
		return RankOf(s.id);
	}

	public static string CheckUpgrade(SkillDef s)
	{
		if (s == null)
		{
			return "Unknown skill.";
		}
		int num = RankOf(s);
		if (num >= s.MaxRank)
		{
			return "Maxed out.";
		}
		if (Level < s.LevelFor(num + 1))
		{
			return "Needs level " + s.LevelFor(num + 1) + ".";
		}
		if (SkillPoints < s.CostFor(num + 1))
		{
			return "Needs " + s.CostFor(num + 1) + " skill point" + ((s.CostFor(num + 1) == 1) ? "" : "s") + ".";
		}
		return null;
	}

	public static bool Upgrade(SkillDef s)
	{
		if (CheckUpgrade(s) != null)
		{
			return false;
		}
		int num = RankOf(s);
		SkillPoints -= s.CostFor(num + 1);
		_ranks[s.id] = num + 1;
		RaiseChanged();
		return true;
	}

	public static void Respec()
	{
		SkillPoints += PointsInSkills;
		_ranks.Clear();
		RaiseChanged();
	}

	public static bool HasAbility(string id)
	{
		if (id != null)
		{
			return _abilities.Contains(id);
		}
		return false;
	}

	public static string CheckUnlock(AbilityUnlock a)
	{
		if (a == null)
		{
			return "Unknown ability.";
		}
		if (HasAbility(a.id))
		{
			return "Already unlocked.";
		}
		if (Level < a.level)
		{
			return "Needs level " + a.level + ".";
		}
		if (SkillPoints < a.cost)
		{
			return "Needs " + a.cost + " skill points.";
		}
		return null;
	}

	public static bool UnlockAbility(AbilityUnlock a)
	{
		if (CheckUnlock(a) != null)
		{
			return false;
		}
		SkillPoints -= a.cost;
		_abilities.Add(a.id);
		RaiseChanged();
		return true;
	}

	public static double Stat(string id)
	{
		if (id == null || !_stats.TryGetValue(id, out var value))
		{
			return 0.0;
		}
		return value;
	}

	public static void AddStat(string id, double amount)
	{
		if (!string.IsNullOrEmpty(id) && !(amount <= 0.0))
		{
			_stats[id] = Stat(id) + amount;
			CheckFeats(id);
		}
	}

	public static void SetStatAtLeast(string id, double value)
	{
		if (!string.IsNullOrEmpty(id) && !(value <= Stat(id)))
		{
			_stats[id] = value;
			CheckFeats(id);
		}
	}

	public static int FeatTier(FeatDef f)
	{
		if (f == null || !_featTiers.TryGetValue(f.id, out var value))
		{
			return 0;
		}
		return value;
	}

	private static void CheckFeats(string statId)
	{
		bool flag = false;
		FeatDef[] all = Feats.All;
		foreach (FeatDef featDef in all)
		{
			if (featDef.stat != statId)
			{
				continue;
			}
			double num = Stat(statId);
			int num2 = FeatTier(featDef);
			while (num2 < featDef.thresholds.Length && num >= featDef.thresholds[num2])
			{
				int points = featDef.points[Mathf.Min(num2, featDef.points.Length - 1)];
				num2++;
				_featTiers[featDef.id] = num2;
				SkillPoints += points;
				flag = true;
				FeatDef feat = featDef;
				int t = num2;
				Raise(delegate
				{
					PlayerProgress.FeatReached?.Invoke(feat, t, points);
				});
				long num3 = featDef.xpPerTier * t;
				if (num3 > 0)
				{
					AddXp(num3, feat.title);
				}
			}
		}
		if (flag)
		{
			RaiseChanged();
		}
	}

	public static bool IsDiscovered(string key)
	{
		if (key != null)
		{
			return _discovered.Contains(key);
		}
		return false;
	}

	public static bool Discover(string key)
	{
		if (string.IsNullOrEmpty(key) || !_discovered.Add(key))
		{
			return false;
		}
		AddStat("places", 1.0);
		RaiseChanged();
		return true;
	}

	public static ProgressData Capture()
	{
		ProgressData progressData = new ProgressData
		{
			level = Level,
			xp = Xp,
			skillPoints = SkillPoints,
			selectedAbility = _selectedAbility
		};
		foreach (KeyValuePair<string, int> rank in _ranks)
		{
			progressData.ranks.Add(new NamedInt
			{
				id = rank.Key,
				value = rank.Value
			});
		}
		progressData.abilities.AddRange(_abilities);
		foreach (KeyValuePair<string, double> stat in _stats)
		{
			progressData.stats.Add(new NamedDouble
			{
				id = stat.Key,
				value = stat.Value
			});
		}
		foreach (KeyValuePair<string, int> featTier in _featTiers)
		{
			progressData.featTiers.Add(new NamedInt
			{
				id = featTier.Key,
				value = featTier.Value
			});
		}
		progressData.discovered.AddRange(_discovered);
		return progressData;
	}

	public static void Load(ProgressData d)
	{
		Reset();
		if (d != null)
		{
			Level = Mathf.Clamp(d.level, 1, 50);
			Xp = Math.Max(0L, d.xp);
			SkillPoints = Math.Max(0, d.skillPoints);
			_selectedAbility = d.selectedAbility;
			if (d.ranks != null)
			{
				foreach (NamedInt rank in d.ranks)
				{
					SkillDef skillDef = SkillTree.Find(rank.id);
					if (skillDef != null)
					{
						_ranks[rank.id] = Mathf.Clamp(rank.value, 0, skillDef.MaxRank);
					}
				}
			}
			if (d.abilities != null)
			{
				foreach (string ability in d.abilities)
				{
					if (!string.IsNullOrEmpty(ability) && !_abilities.Contains(ability))
					{
						_abilities.Add(ability);
					}
				}
			}
			if (d.stats != null)
			{
				foreach (NamedDouble stat in d.stats)
				{
					if (!string.IsNullOrEmpty(stat.id))
					{
						_stats[stat.id] = stat.value;
					}
				}
			}
			if (d.featTiers != null)
			{
				foreach (NamedInt featTier in d.featTiers)
				{
					if (!string.IsNullOrEmpty(featTier.id))
					{
						_featTiers[featTier.id] = featTier.value;
					}
				}
			}
			if (d.discovered != null)
			{
				foreach (string item in d.discovered)
				{
					if (!string.IsNullOrEmpty(item))
					{
						_discovered.Add(item);
					}
				}
			}
		}
		RaiseChanged();
	}

	public static void RaiseChanged()
	{
		Raise(delegate
		{
			PlayerProgress.Changed?.Invoke();
		});
	}

	private static void Raise(Action a)
	{
		try
		{
			a();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
