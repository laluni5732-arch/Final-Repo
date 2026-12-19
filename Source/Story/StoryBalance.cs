using Bounties;
using UnityEngine;

namespace Story;

public static class StoryBalance
{
	private const float SmallBossBase = 800f;

	private const float BigBossBase = 1900f;

	private const float RoomHealthShare = 1f;

	private const int CalmRoom = 4;

	private const float MinCrowdHit = 0.55f;

	public static float BountyHealth(int level)
	{
		return CombatCurve.BossHealth(level);
	}

	public static float BountyHit(int level)
	{
		return CombatCurve.BossHit(level);
	}

	public static void FitBoss(BountyDefinition d, int level)
	{
		if (!(d == null))
		{
			float num = BountyHealth(level);
			float num2;
			if (d.bountyId == "storylieutenant")
			{
				num2 = 0.8f;
			}
			else
			{
				float value = d.maxHealth / StoryEnemies.HealthScale(level);
				num2 = Mathf.Lerp(0.9f, 1f, Mathf.InverseLerp(800f, 1900f, value));
			}
			d.maxHealth = Mathf.Round(num * num2);
			CapHit(d, 0.95f * BountyHit(level));
		}
	}

	public static void FitGrunt(BountyDefinition d, int level, float baseHealth, int room)
	{
		if (!(d == null))
		{
			float num = BountyHealth(level);
			float num2 = CombatCurve.GruntHealth(level, baseHealth);
			if (room > 0)
			{
				num2 = Mathf.Min(num2, num * 1f / (float)room);
			}
			d.maxHealth = Mathf.Round(Mathf.Max(Mathf.Min(d.maxHealth, num2), Mathf.Min(d.maxHealth, 35f)));
			CapHit(d, CombatCurve.GruntHit(level));
			if (room > 4)
			{
				Rescale(d, Mathf.Max(0.55f, 4f / (float)room));
			}
		}
	}

	private static void CapHit(BountyDefinition d, float cap)
	{
		if (cap > 0f && d.meleeDamage > cap)
		{
			Rescale(d, cap / d.meleeDamage);
		}
	}

	private static void Rescale(BountyDefinition d, float k)
	{
		if (k >= 0.999f)
		{
			return;
		}
		d.meleeDamage *= k;
		foreach (BountyAbility ability in d.abilities)
		{
			if (!(ability is BlasterAbility blasterAbility))
			{
				if (!(ability is ChargeAbility chargeAbility))
				{
					if (!(ability is GroundSlamAbility groundSlamAbility))
					{
						if (!(ability is LeapStrikeAbility leapStrikeAbility))
						{
							if (!(ability is BlinkDashAbility blinkDashAbility))
							{
								if (ability is AcidSpitAbility acidSpitAbility)
								{
									acidSpitAbility.damage *= k;
									acidSpitAbility.puddleDamagePerSecond *= k;
								}
							}
							else
							{
								blinkDashAbility.damage *= k;
							}
						}
						else
						{
							leapStrikeAbility.damage *= k;
						}
					}
					else
					{
						groundSlamAbility.damage *= k;
					}
				}
				else
				{
					chargeAbility.damage *= k;
				}
			}
			else
			{
				blasterAbility.damage *= k;
			}
		}
	}
}
