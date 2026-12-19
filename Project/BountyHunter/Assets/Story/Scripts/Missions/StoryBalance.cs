using Bounties;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// Puts the story missions and HSC gigs on the same level curve as the HSC bounties (<see cref="CombatCurve"/>), so a
    /// mission of level L is about as hard as the bounty recommended at L: never harder, at most ~10% easier. One rule for
    /// every mission enemy (<see cref="StoryEnemies"/> applies it as it makes them):
    /// <list type="bullet">
    /// <item>a named boss gets 90-100% of the curve's health (the bigger the boss, the bigger the share) and hits at most
    /// 95% as hard as the bounty; a gig's lieutenant gets 80% of the health;</item>
    /// <item>one grunt has at most 22% of the boss health (for a 200-health type; tougher types in proportion) and hits at
    /// most 70% as hard; a whole room of them (the step's count for one hunter) has at most the boss health between them,
    /// and from five in a room on, each hits softer.</item>
    /// </list>
    /// A crew still makes rooms busier and enemies tougher on top (the co-op per-hunter scaling and extra enemies), the
    /// same way a crew makes a bounty tougher.
    /// </summary>
    public static class StoryBalance
    {
        /// <summary>The base health (before level scaling) that gets the smallest / biggest boss share.</summary>
        const float SmallBossBase = 800f, BigBossBase = 1900f;
        const float RoomHealthShare = 1f;
        /// <summary>Up to this many in a room hit at full strength; more, and each one hits softer (not below <see cref="MinCrowdHit"/>).</summary>
        const int CalmRoom = 4;
        const float MinCrowdHit = 0.55f;

        // ================================================================== the yardstick

        /// <summary>The health of the HSC bounty recommended at <paramref name="level"/> (<see cref="CombatCurve.BossHealth"/>).</summary>
        public static float BountyHealth(int level) => CombatCurve.BossHealth(level);

        /// <summary>How hard that bounty hits (its melee damage, <see cref="CombatCurve.BossHit"/>).</summary>
        public static float BountyHit(int level) => CombatCurve.BossHit(level);

        // ================================================================== fitting

        /// <summary>A named boss (or a gig's lieutenant) at <paramref name="level"/>: as tough as that level's bounty, within 10%, never more.</summary>
        public static void FitBoss(BountyDefinition d, int level)
        {
            if (d == null) return;
            float hp = BountyHealth(level);
            float share;
            if (d.bountyId == "storylieutenant") share = CombatCurve.LieutenantHealthShare;
            else
            {
                float baseHealth = d.maxHealth / StoryEnemies.HealthScale(level);
                share = Mathf.Lerp(CombatCurve.MissionBossHealthMin, CombatCurve.MissionBossHealthMax, Mathf.InverseLerp(SmallBossBase, BigBossBase, baseHealth));
            }
            d.maxHealth = Mathf.Round(hp * share);
            CapHit(d, CombatCurve.MissionBossHitShare * BountyHit(level));
        }

        /// <summary>
        /// A grunt at <paramref name="level"/> whose type has <paramref name="baseHealth"/>, one of <paramref name="room"/>
        /// in the room (0: not part of a room count, e.g. a lieutenant before it's made a boss).
        /// </summary>
        public static void FitGrunt(BountyDefinition d, int level, float baseHealth, int room)
        {
            if (d == null) return;
            float hp = BountyHealth(level);
            float cap = CombatCurve.GruntHealth(level, baseHealth);
            if (room > 0) cap = Mathf.Min(cap, hp * RoomHealthShare / room);
            d.maxHealth = Mathf.Round(Mathf.Max(Mathf.Min(d.maxHealth, cap), Mathf.Min(d.maxHealth, 35f)));
            CapHit(d, CombatCurve.GruntHit(level));
            if (room > CalmRoom) Rescale(d, Mathf.Max(MinCrowdHit, (float)CalmRoom / room));
        }

        static void CapHit(BountyDefinition d, float cap)
        {
            if (cap > 0f && d.meleeDamage > cap) Rescale(d, cap / d.meleeDamage);
        }

        /// <summary>Everything the enemy hits with, times <paramref name="k"/>.</summary>
        static void Rescale(BountyDefinition d, float k)
        {
            if (k >= 0.999f) return;
            d.meleeDamage *= k;
            foreach (var a in d.abilities)
                switch (a)
                {
                    case BlasterAbility b: b.damage *= k; break;
                    case ChargeAbility c: c.damage *= k; break;
                    case GroundSlamAbility g: g.damage *= k; break;
                    case LeapStrikeAbility l: l.damage *= k; break;
                    case BlinkDashAbility bd: bd.damage *= k; break;
                    case AcidSpitAbility s: s.damage *= k; s.puddleDamagePerSecond *= k; break;
                }
        }
    }
}
