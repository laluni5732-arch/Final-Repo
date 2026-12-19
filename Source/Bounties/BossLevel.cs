using System;
using Districts;
using UnityEngine;

namespace Bounties;

public static class BossLevel
{
	public enum Rating
	{
		Trivial,
		Even,
		Tough,
		Deadly,
		Suicide
	}

	public const float UnderTakenPerLevel = 0.13f;

	public const float MinTaken = 0.25f;

	public const float UnderDealtPerLevel = 0.1f;

	public const float MaxDealt = 2.4f;

	public const float OverTakenPerLevel = 0.04f;

	public const float MaxTaken = 1.4f;

	public const float OverDealtPerLevel = 0.03f;

	public const float MinDealt = 0.7f;

	public static Func<IBountyHunter, int> RemoteLevel;

	public static int LocalLevel => CityZones.LocalLevel;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		RemoteLevel = null;
	}

	public static int LevelOf(IBountyHunter h)
	{
		if (h == null || h == BountyHunters.Local)
		{
			return LocalLevel;
		}
		if (RemoteLevel != null)
		{
			try
			{
				int num = RemoteLevel(h);
				if (num >= 0)
				{
					return num;
				}
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		return LocalLevel;
	}

	public static int Of(BountyDefinition def)
	{
		if (!(def != null))
		{
			return 1;
		}
		return Mathf.Max(1, def.RecommendedLevel);
	}

	public static int Gap(BountyDefinition def, int hunterLevel)
	{
		return Of(def) - hunterLevel;
	}

	public static float DamageTaken(BountyDefinition def, int hunterLevel)
	{
		int num = Gap(def, hunterLevel);
		if (num > 0)
		{
			return Mathf.Max(0.25f, 1f / (1f + 0.13f * (float)num));
		}
		return Mathf.Min(1.4f, 1f + 0.04f * (float)(-num));
	}

	public static float DamageDealt(BountyDefinition def, int hunterLevel)
	{
		int num = Gap(def, hunterLevel);
		if (num > 0)
		{
			return Mathf.Min(2.4f, 1f + 0.1f * (float)num);
		}
		return Mathf.Max(0.7f, 1f - 0.03f * (float)(-num));
	}

	public static Rating Rate(BountyDefinition def, int hunterLevel)
	{
		int num = Gap(def, hunterLevel);
		if (num >= 9)
		{
			return Rating.Suicide;
		}
		if (num >= 5)
		{
			return Rating.Deadly;
		}
		if (num >= 2)
		{
			return Rating.Tough;
		}
		if (num <= -6)
		{
			return Rating.Trivial;
		}
		return Rating.Even;
	}

	public static string Label(Rating r)
	{
		return r switch
		{
			Rating.Suicide => "SUICIDE RUN", 
			Rating.Deadly => "DEADLY", 
			Rating.Tough => "TOUGH", 
			Rating.Trivial => "OUTMATCHED", 
			_ => "EVEN FIGHT", 
		};
	}

	public static Color ColorOf(Rating r)
	{
		return r switch
		{
			Rating.Suicide => new Color(1f, 0.16f, 0.22f), 
			Rating.Deadly => new Color(1f, 0.38f, 0.2f), 
			Rating.Tough => new Color(1f, 0.78f, 0.25f), 
			Rating.Trivial => new Color(0.6f, 0.66f, 0.7f), 
			_ => new Color(0.55f, 0.95f, 0.75f), 
		};
	}

	public static string Describe(BountyDefinition def, int hunterLevel)
	{
		Rating r = Rate(def, hunterLevel);
		float num = DamageTaken(def, hunterLevel);
		float num2 = DamageDealt(def, hunterLevel);
		if (Mathf.Abs(num - 1f) < 0.01f && Mathf.Abs(num2 - 1f) < 0.01f)
		{
			return $"LV {Of(def)}  //  {Label(r)}";
		}
		return $"LV {Of(def)}  //  {Label(r)}  //  YOUR DAMAGE {num:0.##}X  //  ITS DAMAGE {num2:0.##}X";
	}
}
