using System;
using Characters;
using UnityEngine;

namespace Progression;

public static class SkillTree
{
	public static readonly SkillDef[] All = new SkillDef[14]
	{
		S("vitality", "Vitality", SkillBranch.Survival, "+15 max health", new int[5] { 1, 1, 2, 2, 3 }, new int[5] { 1, 3, 6, 10, 15 }, delegate(ref CharacterStats s, int r)
		{
			s.maxHealth += 15f * (float)r;
		}, (int r) => "+" + 15 * r + " max health"),
		S("plating", "Subdermal Plating", SkillBranch.Survival, "6% less damage taken", new int[4] { 1, 2, 2, 3 }, new int[4] { 2, 5, 9, 14 }, delegate(ref CharacterStats s, int r)
		{
			s.damageTaken *= 1f - 0.06f * (float)r;
		}, (int r) => Mathf.RoundToInt(6f * (float)r) + "% less damage taken"),
		S("regen", "Nano Regen", SkillBranch.Survival, "+25% health regeneration", new int[4] { 1, 1, 2, 2 }, new int[4] { 1, 4, 8, 12 }, delegate(ref CharacterStats s, int r)
		{
			s.healthRegen *= 1f + 0.25f * (float)r;
		}, (int r) => "+" + 25 * r + "% regeneration"),
		S("second-wind", "Second Wind", SkillBranch.Survival, "Health regenerates all the way to full", new int[1] { 3 }, new int[1] { 12 }, delegate(ref CharacterStats s, int r)
		{
			s.regenToFull = true;
		}, (int r) => "Regenerates to full"),
		S("absorbers", "Shock Absorbers", SkillBranch.Survival, "-20% knockback a rank; rank 2: no fall damage", new int[2] { 1, 2 }, new int[2] { 3, 8 }, delegate(ref CharacterStats s, int r)
		{
			s.knockback *= 1f - 0.2f * (float)r;
			if (r >= 2)
			{
				s.fallDamage = false;
			}
		}, (int r) => Mathf.RoundToInt(20f * (float)r) + "% less knockback" + ((r >= 2) ? ", no fall damage" : "")),
		S("marksman", "Marksman", SkillBranch.Combat, "+6% weapon damage", new int[5] { 1, 1, 2, 2, 3 }, new int[5] { 1, 4, 8, 12, 18 }, delegate(ref CharacterStats s, int r)
		{
			s.damage *= 1f + 0.06f * (float)r;
		}, (int r) => "+" + 6 * r + "% weapon damage"),
		S("brawler", "Brawler", SkillBranch.Combat, "+12% melee damage", new int[3] { 1, 1, 2 }, new int[3] { 2, 6, 11 }, delegate(ref CharacterStats s, int r)
		{
			s.meleeDamage *= 1f + 0.12f * (float)r;
		}, (int r) => "+" + 12 * r + "% melee damage"),
		S("fast-hands", "Fast Hands", SkillBranch.Combat, "+10% reload speed", new int[3] { 1, 1, 2 }, new int[3] { 2, 5, 10 }, delegate(ref CharacterStats s, int r)
		{
			s.reloadSpeed *= 1f + 0.1f * (float)r;
		}, (int r) => "+" + 10 * r + "% reload speed"),
		S("overclock", "Overclock", SkillBranch.Combat, "Abilities recharge 10% faster", new int[3] { 2, 2, 3 }, new int[3] { 4, 9, 16 }, delegate(ref CharacterStats s, int r)
		{
			s.abilityCooldown *= 1f - 0.1f * (float)r;
		}, (int r) => Mathf.RoundToInt(10f * (float)r) + "% shorter ability cooldowns"),
		S("runner", "Street Runner", SkillBranch.Mobility, "+4% movement speed", new int[4] { 1, 1, 2, 2 }, new int[4] { 1, 4, 8, 13 }, delegate(ref CharacterStats s, int r)
		{
			s.moveSpeed *= 1f + 0.04f * (float)r;
		}, (int r) => "+" + 4 * r + "% movement speed"),
		S("springs", "Spring Heels", SkillBranch.Mobility, "+12% jump height", new int[3] { 1, 1, 1 }, new int[3] { 2, 6, 10 }, delegate(ref CharacterStats s, int r)
		{
			s.jumpHeight *= 1f + 0.12f * (float)r;
		}, (int r) => "+" + 12 * r + "% jump height"),
		S("broker", "Bounty Broker", SkillBranch.Hustle, "+5% bounty payouts", new int[5] { 1, 1, 2, 2, 3 }, new int[5] { 2, 5, 9, 14, 20 }, delegate(ref CharacterStats s, int r)
		{
			s.payout *= 1f + 0.05f * (float)r;
		}, (int r) => "+" + 5 * r + "% bounty payouts"),
		S("haggler", "Haggler", SkillBranch.Hustle, "4% off at shops and car dealerships", new int[4] { 1, 1, 2, 2 }, new int[4] { 3, 7, 11, 16 }, delegate(ref CharacterStats s, int r)
		{
			s.prices *= 1f - 0.04f * (float)r;
		}, (int r) => Mathf.RoundToInt(4f * (float)r) + "% off shops and cars"),
		S("low-profile", "Low Profile", SkillBranch.Hustle, "Bounties notice you 8% later", new int[3] { 1, 2, 2 }, new int[3] { 3, 7, 12 }, delegate(ref CharacterStats s, int r)
		{
			s.noticeDistance *= 1f - 0.08f * (float)r;
		}, (int r) => "Noticed from " + Mathf.RoundToInt(100f - 8f * (float)r) + "% of the distance")
	};

	private static SkillDef S(string id, string name, SkillBranch branch, string perRank, int[] cost, int[] levels, StatApply effect, Func<int, string> total)
	{
		return new SkillDef
		{
			id = id,
			name = name,
			branch = branch,
			perRank = perRank,
			cost = cost,
			levels = levels,
			effect = effect,
			total = total
		};
	}

	public static SkillDef Find(string id)
	{
		return Array.Find(All, (SkillDef s) => s.id == id);
	}

	public static string BranchName(SkillBranch b)
	{
		return b switch
		{
			SkillBranch.Survival => "SURVIVAL", 
			SkillBranch.Combat => "COMBAT", 
			SkillBranch.Mobility => "MOBILITY", 
			_ => "HUSTLE", 
		};
	}

	public static Color BranchColor(SkillBranch b)
	{
		return b switch
		{
			SkillBranch.Survival => new Color(0.4f, 1f, 0.55f), 
			SkillBranch.Combat => new Color(1f, 0.38f, 0.32f), 
			SkillBranch.Mobility => new Color(0.3f, 0.85f, 1f), 
			_ => new Color(1f, 0.78f, 0.25f), 
		};
	}

	public static void Apply(ref CharacterStats stats, PlayerCharacter self)
	{
		if (self == null || self != PlayerCharacter.Local)
		{
			return;
		}
		SkillDef[] all = All;
		foreach (SkillDef skillDef in all)
		{
			int num = PlayerProgress.RankOf(skillDef);
			if (num > 0)
			{
				skillDef.effect(ref stats, num);
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		PlayerCharacter.ExtraStats -= Apply;
		PlayerCharacter.ExtraStats += Apply;
	}
}
