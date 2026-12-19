using System;
using Characters;
using UnityEngine;

namespace Progression
{
    public enum SkillBranch { Survival, Combat, Mobility, Hustle }

    /// <summary>One upgrade in the skill tree: ranks bought with skill points, each needing a level.</summary>
    public sealed class SkillDef
    {
        /// <summary>Saved with the game: never change an id once players have saves.</summary>
        public string id;
        public string name;
        public SkillBranch branch;
        /// <summary>What one rank does ("+15 max health").</summary>
        public string perRank;
        /// <summary>Total effect at a rank (for the "now: ..." line).</summary>
        public Func<int, string> total;
        /// <summary>Skill points for rank 1, 2, ...</summary>
        public int[] cost;
        /// <summary>Level needed for rank 1, 2, ...</summary>
        public int[] levels;
        /// <summary>Applies <c>rank</c> ranks of this skill to the stats.</summary>
        internal StatApply effect;

        public int MaxRank => cost.Length;
        public int CostFor(int rank) => cost[Mathf.Clamp(rank - 1, 0, cost.Length - 1)];
        public int LevelFor(int rank) => levels[Mathf.Clamp(rank - 1, 0, levels.Length - 1)];
    }

    internal delegate void StatApply(ref CharacterStats s, int rank);

    /// <summary>
    /// The skill tree: four branches of upgrades bought with skill points (Skills &amp; Level window, K by default).
    /// To add a skill: add an entry to <see cref="All"/> with a new id, its cost and level per rank, and what each
    /// rank does to the stats (any <see cref="CharacterStats"/> field). Abilities you can unlock are in
    /// <see cref="AbilityCatalog"/>.
    /// </summary>
    public static class SkillTree
    {
        public static readonly SkillDef[] All =
        {
            // ---------------------------------------------------------------- SURVIVAL
            S("vitality", "Vitality", SkillBranch.Survival, "+15 max health",
                new[] { 1, 1, 2, 2, 3 }, new[] { 1, 3, 6, 10, 15 },
                (ref CharacterStats s, int r) => s.maxHealth += 15f * r, r => "+" + 15 * r + " max health"),
            S("plating", "Subdermal Plating", SkillBranch.Survival, "6% less damage taken",
                new[] { 1, 2, 2, 3 }, new[] { 2, 5, 9, 14 },
                (ref CharacterStats s, int r) => s.damageTaken *= 1f - 0.06f * r, r => Mathf.RoundToInt(6f * r) + "% less damage taken"),
            S("regen", "Nano Regen", SkillBranch.Survival, "+25% health regeneration",
                new[] { 1, 1, 2, 2 }, new[] { 1, 4, 8, 12 },
                (ref CharacterStats s, int r) => s.healthRegen *= 1f + 0.25f * r, r => "+" + 25 * r + "% regeneration"),
            S("second-wind", "Second Wind", SkillBranch.Survival, "Health regenerates all the way to full",
                new[] { 3 }, new[] { 12 },
                (ref CharacterStats s, int r) => s.regenToFull = true, r => "Regenerates to full"),
            S("absorbers", "Shock Absorbers", SkillBranch.Survival, "-20% knockback a rank; rank 2: no fall damage",
                new[] { 1, 2 }, new[] { 3, 8 },
                (ref CharacterStats s, int r) => { s.knockback *= 1f - 0.2f * r; if (r >= 2) s.fallDamage = false; },
                r => Mathf.RoundToInt(20f * r) + "% less knockback" + (r >= 2 ? ", no fall damage" : "")),

            // ---------------------------------------------------------------- COMBAT
            S("marksman", "Marksman", SkillBranch.Combat, "+6% weapon damage",
                new[] { 1, 1, 2, 2, 3 }, new[] { 1, 4, 8, 12, 18 },
                (ref CharacterStats s, int r) => s.damage *= 1f + 0.06f * r, r => "+" + 6 * r + "% weapon damage"),
            S("brawler", "Brawler", SkillBranch.Combat, "+12% melee damage",
                new[] { 1, 1, 2 }, new[] { 2, 6, 11 },
                (ref CharacterStats s, int r) => s.meleeDamage *= 1f + 0.12f * r, r => "+" + 12 * r + "% melee damage"),
            S("fast-hands", "Fast Hands", SkillBranch.Combat, "+10% reload speed",
                new[] { 1, 1, 2 }, new[] { 2, 5, 10 },
                (ref CharacterStats s, int r) => s.reloadSpeed *= 1f + 0.1f * r, r => "+" + 10 * r + "% reload speed"),
            S("overclock", "Overclock", SkillBranch.Combat, "Abilities recharge 10% faster",
                new[] { 2, 2, 3 }, new[] { 4, 9, 16 },
                (ref CharacterStats s, int r) => s.abilityCooldown *= 1f - 0.1f * r, r => Mathf.RoundToInt(10f * r) + "% shorter ability cooldowns"),

            // ---------------------------------------------------------------- MOBILITY
            S("runner", "Street Runner", SkillBranch.Mobility, "+4% movement speed",
                new[] { 1, 1, 2, 2 }, new[] { 1, 4, 8, 13 },
                (ref CharacterStats s, int r) => s.moveSpeed *= 1f + 0.04f * r, r => "+" + 4 * r + "% movement speed"),
            S("springs", "Spring Heels", SkillBranch.Mobility, "+12% jump height",
                new[] { 1, 1, 1 }, new[] { 2, 6, 10 },
                (ref CharacterStats s, int r) => s.jumpHeight *= 1f + 0.12f * r, r => "+" + 12 * r + "% jump height"),

            // ---------------------------------------------------------------- HUSTLE
            S("broker", "Bounty Broker", SkillBranch.Hustle, "+5% bounty payouts",
                new[] { 1, 1, 2, 2, 3 }, new[] { 2, 5, 9, 14, 20 },
                (ref CharacterStats s, int r) => s.payout *= 1f + 0.05f * r, r => "+" + 5 * r + "% bounty payouts"),
            S("haggler", "Haggler", SkillBranch.Hustle, "4% off at shops and car dealerships",
                new[] { 1, 1, 2, 2 }, new[] { 3, 7, 11, 16 },
                (ref CharacterStats s, int r) => s.prices *= 1f - 0.04f * r, r => Mathf.RoundToInt(4f * r) + "% off shops and cars"),
            S("low-profile", "Low Profile", SkillBranch.Hustle, "Bounties notice you 8% later",
                new[] { 1, 2, 2 }, new[] { 3, 7, 12 },
                (ref CharacterStats s, int r) => s.noticeDistance *= 1f - 0.08f * r, r => "Noticed from " + Mathf.RoundToInt(100f - 8f * r) + "% of the distance"),
        };

        static SkillDef S(string id, string name, SkillBranch branch, string perRank, int[] cost, int[] levels, StatApply effect, Func<int, string> total) =>
            new SkillDef { id = id, name = name, branch = branch, perRank = perRank, cost = cost, levels = levels, effect = effect, total = total };

        public static SkillDef Find(string id) => Array.Find(All, s => s.id == id);

        public static string BranchName(SkillBranch b) => b switch
        {
            SkillBranch.Survival => "SURVIVAL",
            SkillBranch.Combat => "COMBAT",
            SkillBranch.Mobility => "MOBILITY",
            _ => "HUSTLE",
        };

        public static Color BranchColor(SkillBranch b) => b switch
        {
            SkillBranch.Survival => new Color(0.4f, 1f, 0.55f),
            SkillBranch.Combat => new Color(1f, 0.38f, 0.32f),
            SkillBranch.Mobility => new Color(0.3f, 0.85f, 1f),
            _ => new Color(1f, 0.78f, 0.25f),
        };

        /// <summary>Applies every bought rank to the player's stats (hooked into PlayerCharacter.ExtraStats).</summary>
        public static void Apply(ref CharacterStats stats, PlayerCharacter self)
        {
            if (self == null || self != PlayerCharacter.Local) return;   // only the local player's own skills
            foreach (var s in All)
            {
                int r = PlayerProgress.RankOf(s);
                if (r > 0) s.effect(ref stats, r);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            PlayerCharacter.ExtraStats -= Apply;
            PlayerCharacter.ExtraStats += Apply;
        }
    }

    /// <summary>A milestone: when a lifetime stat reaches each threshold you get skill points (and some XP).</summary>
    public sealed class FeatDef
    {
        public string id, title, stat;
        /// <summary>"Complete {0} bounties" (the threshold goes in {0}).</summary>
        public string description;
        /// <summary>The goal when the threshold is 1 ("Get paid for your first bounty"); empty = use <see cref="description"/>.</summary>
        public string first;
        public double[] thresholds;
        public int[] points;
        public long xpPerTier;
        /// <summary>Shows the stat in km (distance stats are counted in metres).</summary>
        public bool kilometres;
        /// <summary>Shows the stat as money.</summary>
        public bool money;

        public string Format(double v) =>
            kilometres ? (v / 1000d).ToString(v < 10000d ? "0.0" : "0") + " km"
            : money ? "$" + Math.Floor(v).ToString("N0")
            : Math.Floor(v).ToString("N0");
    }

    /// <summary>
    /// Feats: things you get skill points for doing again and again (bounties, takedowns, driving, stealing cars,
    /// buying cars, exploring, levelling up...). To add one: count something with
    /// <c>PlayerProgress.AddStat("my-stat", 1)</c> and add a <see cref="FeatDef"/> here with that stat.
    /// </summary>
    public static class Feats
    {
        public const string LevelStat = "level", PlacesStat = "places", BountiesStat = "bounties", TakedownsStat = "takedowns",
            DamageStat = "damage", DriveStat = "drive-m", FootStat = "foot-m", StolenStat = "cars-stolen", BoughtStat = "cars-bought",
            GarageStat = "garage-stores", AbilitiesStat = "abilities-used", SpentStat = "money-spent";

        public static readonly FeatDef[] All =
        {
            F("rising-star", "Rising Star", LevelStat, "Reach level {0}", new double[] { 5, 10, 20, 30, 40, 50 }, new[] { 1, 1, 1, 2, 2, 3 }, 0),
            F("bounty-hunter", "Bounty Hunter", BountiesStat, "Get paid for {0} bounties", new double[] { 1, 3, 5, 10, 20, 35 }, new[] { 1, 1, 1, 1, 2, 2 }, 250, first: "Get paid for your first bounty"),
            F("takedowns", "Takedowns", TakedownsStat, "Take down {0} bounty targets", new double[] { 1, 5, 15, 30, 60 }, new[] { 1, 1, 1, 1, 2 }, 150, first: "Take down your first bounty target"),
            F("heavy-hitter", "Heavy Hitter", DamageStat, "Deal {0} damage", new double[] { 1000, 5000, 20000, 60000 }, new[] { 1, 1, 1, 2 }, 150),
            F("road-warrior", "Road Warrior", DriveStat, "Drive {0}", new double[] { 2000, 10000, 30000, 80000 }, new[] { 1, 1, 1, 1 }, 150, km: true),
            F("street-walker", "Street Walker", FootStat, "Travel {0} on foot", new double[] { 1000, 5000, 15000 }, new[] { 1, 1, 1 }, 120, km: true),
            F("grand-theft", "Grand Theft", StolenStat, "Steal {0} cars", new double[] { 1, 5, 15, 40 }, new[] { 1, 1, 1, 1 }, 120, first: "Steal your first car"),
            F("collector", "Collector", BoughtStat, "Buy {0} cars", new double[] { 1, 3, 5 }, new[] { 1, 1, 1 }, 200, first: "Buy your first car"),
            F("valet", "Valet", GarageStat, "Store a car in a garage {0} times", new double[] { 1, 10 }, new[] { 1, 1 }, 100, first: "Store a car in a public garage"),
            F("explorer", "Explorer", PlacesStat, "Discover {0} places", new double[] { 3, 7, 12, 16 }, new[] { 1, 1, 1, 1 }, 150),
            F("power-user", "Power User", AbilitiesStat, "Use abilities {0} times", new double[] { 5, 25, 75, 200 }, new[] { 1, 1, 1, 1 }, 120),
            F("big-spender", "Big Spender", SpentStat, "Spend {0}", new double[] { 5000, 50000, 250000, 1000000 }, new[] { 1, 1, 1, 1 }, 150, money: true),
        };

        static FeatDef F(string id, string title, string stat, string desc, double[] thresholds, int[] points, long xp, bool km = false, bool money = false, string first = null) =>
            new FeatDef { id = id, title = title, stat = stat, description = desc, thresholds = thresholds, points = points, xpPerTier = xp, kilometres = km, money = money, first = first };

        /// <summary>"Drive 10.0 km" for a tier (0-based).</summary>
        public static string Goal(FeatDef f, int tier)
        {
            double t = f.thresholds[Mathf.Clamp(tier, 0, f.thresholds.Length - 1)];
            if (t == 1d && !string.IsNullOrEmpty(f.first)) return f.first;
            return string.Format(f.description, f.Format(t));
        }
    }

    /// <summary>How much XP things are worth. Tune freely.</summary>
    public static class XpRewards
    {
        /// <summary>Getting paid for a bounty, by threat level (Low, Moderate, High, Critical).</summary>
        public static readonly long[] BountyPaid = { 1000, 1300, 1700, 2300 };
        /// <summary>Taking a bounty target down, by threat level.</summary>
        public static readonly long[] TargetDown = { 200, 300, 450, 650 };
        /// <summary>Damage dealt to bounty targets per 1 XP.</summary>
        public const float DamagePerXp = 8f;
        /// <summary>Story mission / gig enemies: XP per takedown (base + per enemy level). The mission's own reward is the big one.</summary>
        public const long StoryKillBase = 15, StoryKillPerLevel = 2;
        /// <summary>Story mission bosses: XP for the takedown (base + per boss level).</summary>
        public const long StoryBossBase = 250, StoryBossPerLevel = 10;
        /// <summary>Damage to story enemies counts this much toward damage XP.</summary>
        public const float StoryDamageFactor = 0.25f;
        public const long StealCar = 40;
        public const long BuyCar = 300;
        public const long DrivePer250m = 12;
        public const long FootPer250m = 8;
        public const long DiscoverPlace = 100;
        public const long ShopPurchase = 15;
        public const long AbilityUse = 20;
        public const long GarageStore = 15;
    }
}
