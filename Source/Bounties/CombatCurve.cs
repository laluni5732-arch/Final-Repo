using UnityEngine;

namespace Bounties;

public static class CombatCurve
{
	private static readonly Vector3[] Points = new Vector3[10]
	{
		new Vector3(1f, 760f, 12f),
		new Vector3(3f, 930f, 14f),
		new Vector3(5f, 1100f, 16f),
		new Vector3(10f, 1350f, 17f),
		new Vector3(14f, 1500f, 18f),
		new Vector3(17f, 1780f, 21f),
		new Vector3(20f, 2050f, 23f),
		new Vector3(24f, 2350f, 25f),
		new Vector3(27f, 2700f, 29f),
		new Vector3(30f, 3800f, 36f)
	};

	public const float MissionBossHealthMin = 0.9f;

	public const float MissionBossHealthMax = 1f;

	public const float MissionBossHitShare = 0.95f;

	public const float LieutenantHealthShare = 0.8f;

	public const float GruntHealthShare = 0.22f;

	public const float GruntHitShare = 0.7f;

	public const float MaxBossHitShare = 0.45f;

	public static float BossHealth(int level)
	{
		return Lookup(level, health: true);
	}

	public static float BossHit(int level)
	{
		return Lookup(level, health: false);
	}

	public static float GruntHealth(int level, float typeBaseHealth)
	{
		return BossHealth(level) * 0.22f * Mathf.Max(0.25f, typeBaseHealth / 200f);
	}

	public static float GruntHit(int level)
	{
		return BossHit(level) * 0.7f;
	}

	public static bool IsBoss(BountyDefinition d)
	{
		if (d != null)
		{
			if (d.storyEncounter && d.threat < ThreatLevel.High)
			{
				if (d.netRecipe != null)
				{
					return d.netRecipe.StartsWith("b|");
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public static float CapSingleHit(BountyDefinition d, float maxHealth, float amount)
	{
		if (!(maxHealth > 0f) || !IsBoss(d))
		{
			return amount;
		}
		return Mathf.Min(amount, maxHealth * 0.45f);
	}

	private static float Lookup(int level, bool health)
	{
		float num = Mathf.Max(1, level);
		if (num <= Points[0].x)
		{
			if (!health)
			{
				return Points[0].z;
			}
			return Points[0].y;
		}
		for (int i = 1; i < Points.Length; i++)
		{
			if (num <= Points[i].x)
			{
				float t = Mathf.InverseLerp(Points[i - 1].x, Points[i].x, num);
				if (!health)
				{
					return Mathf.Lerp(Points[i - 1].z, Points[i].z, t);
				}
				return Mathf.Lerp(Points[i - 1].y, Points[i].y, t);
			}
		}
		Vector3 vector = Points[Points.Length - 1];
		float p = num - vector.x;
		if (!health)
		{
			return vector.z * Mathf.Pow(1.04f, p);
		}
		return vector.y * Mathf.Pow(1.06f, p);
	}
}
