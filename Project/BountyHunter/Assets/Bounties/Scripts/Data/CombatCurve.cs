using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// The one level curve every enemy is tuned from: how much health a boss of a level has and how hard it hits.
    /// <list type="bullet">
    /// <item>HSC bounties: a bounty's <see cref="BountyDefinition.maxHealth"/> and <see cref="BountyDefinition.meleeDamage"/>
    /// are this curve at its recommended level (the assets hold the numbers; BossSetup / Create Default Bounties write
    /// them from here; abilities are scaled to match).</item>
    /// <item>Story missions: a mission boss gets 90-100% of the same health (bigger bosses more) and hits 95% as hard,
    /// so a mission boss of level L is within about 10% of the bounty of level L and never above it. Grunts are shares of
    /// it (see Story.StoryBalance).</item>
    /// </list>
    /// Change the numbers here (and re-run BossSetup's sync, or edit the bounty assets to match) to retune everything.
    /// </summary>
    public static class CombatCurve
    {
        /// <summary>(level, boss health, boss melee hit), in level order. Between points: straight line; past the last: +6% health, +4% hit a level.</summary>
        static readonly Vector3[] Points =
        {
            new Vector3(1, 760, 12),
            new Vector3(3, 930, 14),
            new Vector3(5, 1100, 16),
            new Vector3(10, 1350, 17),
            new Vector3(14, 1500, 18),
            new Vector3(17, 1780, 21),
            new Vector3(20, 2050, 23),
            new Vector3(24, 2350, 25),
            new Vector3(27, 2700, 29),
            new Vector3(30, 3800, 36),   // the board's last boss
        };

        /// <summary>Health of a boss of <paramref name="level"/> (an HSC bounty recommended at that level).</summary>
        public static float BossHealth(int level) => Lookup(level, true);

        /// <summary>How hard that boss's melee blow hits (abilities hit about 1.2-1.6x this).</summary>
        public static float BossHit(int level) => Lookup(level, false);

        // ---- story missions (Story.StoryBalance applies these)
        /// <summary>A mission boss's health: this share of <see cref="BossHealth"/> for a small boss, up to <see cref="MissionBossHealthMax"/> for the biggest.</summary>
        public const float MissionBossHealthMin = 0.9f, MissionBossHealthMax = 1f;
        /// <summary>A mission boss hits at most this share of <see cref="BossHit"/>.</summary>
        public const float MissionBossHitShare = 0.95f;
        /// <summary>A gig's lieutenant (a tougher one of the crew, not a named boss): this share of the boss health.</summary>
        public const float LieutenantHealthShare = 0.8f;
        /// <summary>One grunt (a 200-health type) has this share of the boss health; tougher types in proportion.</summary>
        public const float GruntHealthShare = 0.22f;
        /// <summary>A grunt hits at most this share of <see cref="BossHit"/>.</summary>
        public const float GruntHitShare = 0.7f;

        public static float GruntHealth(int level, float typeBaseHealth) => BossHealth(level) * GruntHealthShare * Mathf.Max(0.25f, typeBaseHealth / 200f);
        public static float GruntHit(int level) => BossHit(level) * GruntHitShare;

        // ---- one hit
        /// <summary>No single hit (a railgun headshot from an over-levelled hunter...) takes more than this share of a boss's max health.</summary>
        public const float MaxBossHitShare = 0.45f;

        /// <summary>A boss (HSC bounty, named mission boss, gig lieutenant) rather than a grunt.</summary>
        public static bool IsBoss(BountyDefinition d) =>
            d != null && (!d.storyEncounter || d.threat >= ThreatLevel.High || (d.netRecipe != null && d.netRecipe.StartsWith("b|")));

        /// <summary>A hit on a boss, capped so nothing one-shots it (grunts take the hit as it is).</summary>
        public static float CapSingleHit(BountyDefinition d, float maxHealth, float amount) =>
            maxHealth > 0f && IsBoss(d) ? Mathf.Min(amount, maxHealth * MaxBossHitShare) : amount;

        static float Lookup(int level, bool health)
        {
            float L = Mathf.Max(1, level);
            if (L <= Points[0].x) return health ? Points[0].y : Points[0].z;
            for (int i = 1; i < Points.Length; i++)
                if (L <= Points[i].x)
                {
                    float t = Mathf.InverseLerp(Points[i - 1].x, Points[i].x, L);
                    return health ? Mathf.Lerp(Points[i - 1].y, Points[i].y, t) : Mathf.Lerp(Points[i - 1].z, Points[i].z, t);
                }
            var last = Points[Points.Length - 1];
            float extra = L - last.x;
            return health ? last.y * Mathf.Pow(1.06f, extra) : last.z * Mathf.Pow(1.04f, extra);
        }
    }
}
