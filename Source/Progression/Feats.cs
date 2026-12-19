using UnityEngine;

namespace Progression;

public static class Feats
{
	public const string LevelStat = "level";

	public const string PlacesStat = "places";

	public const string BountiesStat = "bounties";

	public const string TakedownsStat = "takedowns";

	public const string DamageStat = "damage";

	public const string DriveStat = "drive-m";

	public const string FootStat = "foot-m";

	public const string StolenStat = "cars-stolen";

	public const string BoughtStat = "cars-bought";

	public const string GarageStat = "garage-stores";

	public const string AbilitiesStat = "abilities-used";

	public const string SpentStat = "money-spent";

	public static readonly FeatDef[] All = new FeatDef[12]
	{
		F("rising-star", "Rising Star", "level", "Reach level {0}", new double[6] { 5.0, 10.0, 20.0, 30.0, 40.0, 50.0 }, new int[6] { 1, 1, 1, 2, 2, 3 }, 0L),
		F("bounty-hunter", "Bounty Hunter", "bounties", "Get paid for {0} bounties", new double[6] { 1.0, 3.0, 5.0, 10.0, 20.0, 35.0 }, new int[6] { 1, 1, 1, 1, 2, 2 }, 250L, km: false, money: false, "Get paid for your first bounty"),
		F("takedowns", "Takedowns", "takedowns", "Take down {0} bounty targets", new double[5] { 1.0, 5.0, 15.0, 30.0, 60.0 }, new int[5] { 1, 1, 1, 1, 2 }, 150L, km: false, money: false, "Take down your first bounty target"),
		F("heavy-hitter", "Heavy Hitter", "damage", "Deal {0} damage", new double[4] { 1000.0, 5000.0, 20000.0, 60000.0 }, new int[4] { 1, 1, 1, 2 }, 150L),
		F("road-warrior", "Road Warrior", "drive-m", "Drive {0}", new double[4] { 2000.0, 10000.0, 30000.0, 80000.0 }, new int[4] { 1, 1, 1, 1 }, 150L, km: true),
		F("street-walker", "Street Walker", "foot-m", "Travel {0} on foot", new double[3] { 1000.0, 5000.0, 15000.0 }, new int[3] { 1, 1, 1 }, 120L, km: true),
		F("grand-theft", "Grand Theft", "cars-stolen", "Steal {0} cars", new double[4] { 1.0, 5.0, 15.0, 40.0 }, new int[4] { 1, 1, 1, 1 }, 120L, km: false, money: false, "Steal your first car"),
		F("collector", "Collector", "cars-bought", "Buy {0} cars", new double[3] { 1.0, 3.0, 5.0 }, new int[3] { 1, 1, 1 }, 200L, km: false, money: false, "Buy your first car"),
		F("valet", "Valet", "garage-stores", "Store a car in a garage {0} times", new double[2] { 1.0, 10.0 }, new int[2] { 1, 1 }, 100L, km: false, money: false, "Store a car in a public garage"),
		F("explorer", "Explorer", "places", "Discover {0} places", new double[4] { 3.0, 7.0, 12.0, 16.0 }, new int[4] { 1, 1, 1, 1 }, 150L),
		F("power-user", "Power User", "abilities-used", "Use abilities {0} times", new double[4] { 5.0, 25.0, 75.0, 200.0 }, new int[4] { 1, 1, 1, 1 }, 120L),
		F("big-spender", "Big Spender", "money-spent", "Spend {0}", new double[4] { 5000.0, 50000.0, 250000.0, 1000000.0 }, new int[4] { 1, 1, 1, 1 }, 150L, km: false, money: true)
	};

	private static FeatDef F(string id, string title, string stat, string desc, double[] thresholds, int[] points, long xp, bool km = false, bool money = false, string first = null)
	{
		return new FeatDef
		{
			id = id,
			title = title,
			stat = stat,
			description = desc,
			thresholds = thresholds,
			points = points,
			xpPerTier = xp,
			kilometres = km,
			money = money,
			first = first
		};
	}

	public static string Goal(FeatDef f, int tier)
	{
		double num = f.thresholds[Mathf.Clamp(tier, 0, f.thresholds.Length - 1)];
		if (num == 1.0 && !string.IsNullOrEmpty(f.first))
		{
			return f.first;
		}
		return string.Format(f.description, f.Format(num));
	}
}
