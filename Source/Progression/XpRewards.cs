namespace Progression;

public static class XpRewards
{
	public static readonly long[] BountyPaid = new long[4] { 1000L, 1300L, 1700L, 2300L };

	public static readonly long[] TargetDown = new long[4] { 200L, 300L, 450L, 650L };

	public const float DamagePerXp = 8f;

	public const long StoryKillBase = 15L;

	public const long StoryKillPerLevel = 2L;

	public const long StoryBossBase = 250L;

	public const long StoryBossPerLevel = 10L;

	public const float StoryDamageFactor = 0.25f;

	public const long StealCar = 40L;

	public const long BuyCar = 300L;

	public const long DrivePer250m = 12L;

	public const long FootPer250m = 8L;

	public const long DiscoverPlace = 100L;

	public const long ShopPurchase = 15L;

	public const long AbilityUse = 20L;

	public const long GarageStore = 15L;
}
