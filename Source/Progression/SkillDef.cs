using System;
using UnityEngine;

namespace Progression;

public sealed class SkillDef
{
	public string id;

	public string name;

	public SkillBranch branch;

	public string perRank;

	public Func<int, string> total;

	public int[] cost;

	public int[] levels;

	internal StatApply effect;

	public int MaxRank => cost.Length;

	public int CostFor(int rank)
	{
		return cost[Mathf.Clamp(rank - 1, 0, cost.Length - 1)];
	}

	public int LevelFor(int rank)
	{
		return levels[Mathf.Clamp(rank - 1, 0, levels.Length - 1)];
	}
}
