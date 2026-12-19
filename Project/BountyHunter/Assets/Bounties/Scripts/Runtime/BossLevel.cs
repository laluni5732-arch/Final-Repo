using System;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Soft level gating for bosses. Anyone cleared for a zone can take any contract in it, but every boss has a
    /// recommended level (<see cref="BountyDefinition.RecommendedLevel"/>): under it, your shots do less (the boss
    /// shrugs off weak gear) and its blows hit harder (you don't have the health to trade with it). Over it, the
    /// opposite, a little. The boss bar shows the boss's level and how the fight looks for you.
    /// </summary>
    public static class BossLevel
    {
        /// <summary>Per level under the recommendation: damage you deal is divided by 1 + this (gap 5 = 0.6x, gap 10 = 0.45x).</summary>
        public const float UnderTakenPerLevel = 0.13f;
        /// <summary>Lowest share of your damage that still gets through, however far under you are.</summary>
        public const float MinTaken = 0.25f;
        /// <summary>Per level under the recommendation: the boss hits this much harder (gap 5 = 1.5x, gap 10 = 2x).</summary>
        public const float UnderDealtPerLevel = 0.1f;
        public const float MaxDealt = 2.4f;
        /// <summary>Per level over the recommendation: your damage goes up by this much (capped).</summary>
        public const float OverTakenPerLevel = 0.04f;
        public const float MaxTaken = 1.4f;
        /// <summary>Per level over: the boss hits this much softer (floored).</summary>
        public const float OverDealtPerLevel = 0.03f;
        public const float MinDealt = 0.7f;

        /// <summary>Co-op hook: another player's level (null = assume the same as yours).</summary>
        public static Func<IBountyHunter, int> RemoteLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => RemoteLevel = null;

        public static int LocalLevel => Districts.CityZones.LocalLevel;

        public static int LevelOf(IBountyHunter h)
        {
            if (h == null || h == BountyHunters.Local) return LocalLevel;
            if (RemoteLevel != null)
            {
                try { int l = RemoteLevel(h); if (l >= 0) return l; }
                catch (Exception e) { Debug.LogException(e); }
            }
            return LocalLevel;
        }

        /// <summary>The boss's level (its recommended level).</summary>
        public static int Of(BountyDefinition def) => def != null ? Mathf.Max(1, def.RecommendedLevel) : 1;

        /// <summary>Levels the hunter is under the boss (negative = over).</summary>
        public static int Gap(BountyDefinition def, int hunterLevel) => Of(def) - hunterLevel;

        /// <summary>Multiplier on damage a hunter of <paramref name="hunterLevel"/> deals to the boss.</summary>
        public static float DamageTaken(BountyDefinition def, int hunterLevel)
        {
            int gap = Gap(def, hunterLevel);
            if (gap > 0) return Mathf.Max(MinTaken, 1f / (1f + UnderTakenPerLevel * gap));
            return Mathf.Min(MaxTaken, 1f + OverTakenPerLevel * -gap);
        }

        /// <summary>Multiplier on damage the boss deals to a hunter of <paramref name="hunterLevel"/>.</summary>
        public static float DamageDealt(BountyDefinition def, int hunterLevel)
        {
            int gap = Gap(def, hunterLevel);
            if (gap > 0) return Mathf.Min(MaxDealt, 1f + UnderDealtPerLevel * gap);
            return Mathf.Max(MinDealt, 1f - OverDealtPerLevel * -gap);
        }

        public enum Rating { Trivial, Even, Tough, Deadly, Suicide }

        public static Rating Rate(BountyDefinition def, int hunterLevel)
        {
            int gap = Gap(def, hunterLevel);
            if (gap >= 9) return Rating.Suicide;
            if (gap >= 5) return Rating.Deadly;
            if (gap >= 2) return Rating.Tough;
            if (gap <= -6) return Rating.Trivial;
            return Rating.Even;
        }

        public static string Label(Rating r) => r switch
        {
            Rating.Suicide => "SUICIDE RUN",
            Rating.Deadly => "DEADLY",
            Rating.Tough => "TOUGH",
            Rating.Trivial => "OUTMATCHED",
            _ => "EVEN FIGHT",
        };

        public static Color ColorOf(Rating r) => r switch
        {
            Rating.Suicide => new Color(1f, 0.16f, 0.22f),
            Rating.Deadly => new Color(1f, 0.38f, 0.2f),
            Rating.Tough => new Color(1f, 0.78f, 0.25f),
            Rating.Trivial => new Color(0.6f, 0.66f, 0.7f),
            _ => new Color(0.55f, 0.95f, 0.75f),
        };

        /// <summary>One line for the HSC board / tracker: "LV 12 // TOUGH: your hits 0.79x, its hits 1.3x".</summary>
        public static string Describe(BountyDefinition def, int hunterLevel)
        {
            var r = Rate(def, hunterLevel);
            float dealt = DamageTaken(def, hunterLevel), taken = DamageDealt(def, hunterLevel);
            if (Mathf.Abs(dealt - 1f) < 0.01f && Mathf.Abs(taken - 1f) < 0.01f) return $"LV {Of(def)}  //  {Label(r)}";
            return $"LV {Of(def)}  //  {Label(r)}  //  YOUR DAMAGE {dealt:0.##}X  //  ITS DAMAGE {taken:0.##}X";
        }
    }
}
