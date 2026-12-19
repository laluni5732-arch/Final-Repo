using System;

namespace Characters
{
    /// <summary>
    /// What a character is like right now: the base stats from its <see cref="CharacterDefinition"/>, changed by its
    /// abilities (<see cref="CharacterAbility.ModifyStats"/>). Multipliers are 1 = normal.
    /// <see cref="PlayerCharacter"/> recomputes them every frame and applies them to the player.
    /// </summary>
    [Serializable]
    public struct CharacterStats
    {
        /// <summary>Max health in hit points (a normal hunter has 100).</summary>
        public float maxHealth;
        public float moveSpeed;
        /// <summary>Jump height multiplier.</summary>
        public float jumpHeight;
        /// <summary>Damage of every weapon.</summary>
        public float damage;
        /// <summary>Extra multiplier for melee weapons (on top of <see cref="damage"/>).</summary>
        public float meleeDamage;
        /// <summary>Reload speed (1.4 = 40% faster).</summary>
        public float reloadSpeed;
        /// <summary>Damage you take (0.8 = 20% less).</summary>
        public float damageTaken;
        /// <summary>How far hits knock you back.</summary>
        public float knockback;
        /// <summary>Health regeneration speed.</summary>
        public float healthRegen;
        /// <summary>Regenerate all the way to full instead of only to the top of the current quarter.</summary>
        public bool regenToFull;
        /// <summary>Health regained every second all the time, up to full (trinkets). 0 = none.</summary>
        public float regenTrickle;
        public bool fallDamage;
        /// <summary>Bounties notice you from this fraction of their usual distance (0.5 = half as far).</summary>
        public float noticeDistance;
        /// <summary>Bounty payouts (1.25 = 25% more).</summary>
        public float payout;
        /// <summary>Bounties can't see you at all.</summary>
        public bool hidden;
        /// <summary>Active ability cooldowns (0.8 = recharge 20% faster).</summary>
        public float abilityCooldown;
        /// <summary>Shop and dealership prices (0.9 = 10% off).</summary>
        public float prices;

        public static CharacterStats Normal => new CharacterStats
        {
            maxHealth = 100f,
            moveSpeed = 1f,
            jumpHeight = 1f,
            damage = 1f,
            meleeDamage = 1f,
            reloadSpeed = 1f,
            damageTaken = 1f,
            knockback = 1f,
            healthRegen = 1f,
            fallDamage = true,
            noticeDistance = 1f,
            payout = 1f,
            abilityCooldown = 1f,
            prices = 1f,
        };
    }
}
