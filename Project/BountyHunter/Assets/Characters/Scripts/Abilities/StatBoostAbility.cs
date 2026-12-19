using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Changes stats: more damage, speed, toughness, stealth, payouts... Always on (a passive perk), or for a while
    /// when the ability key is pressed (tick <see cref="useWithKey"/>). Most character perks are one of these.
    /// All multipliers: 1 = no change.
    /// </summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Stat Boost", fileName = "Stat Boost", order = 10)]
    public class StatBoostAbility : CharacterAbility
    {
        [Header("Stat Boost")]
        [Tooltip("Active ability: the boost lasts Duration seconds after pressing the ability key. Off: always on.")]
        public bool useWithKey;

        [Tooltip("Extra max health in hit points.")]
        public float bonusMaxHealth = 0f;
        public float moveSpeed = 1f;
        public float jumpHeight = 1f;
        [Tooltip("Damage of every weapon.")]
        public float damage = 1f;
        [Tooltip("Melee weapons only.")]
        public float meleeDamage = 1f;
        [Tooltip("1.4 = reloads 40% faster.")]
        public float reloadSpeed = 1f;
        [Tooltip("Damage taken: 0.8 = 20% less.")]
        public float damageTaken = 1f;
        [Tooltip("Knockback from hits: 0.5 = half.")]
        public float knockback = 1f;
        public float healthRegen = 1f;
        [Tooltip("Health regenerates all the way to full, not just to the top of the current quarter.")]
        public bool regenToFull;
        [Tooltip("Never take fall damage.")]
        public bool noFallDamage;
        [Tooltip("Bounties notice you from this fraction of their usual distance: 0.5 = half as far.")]
        public float noticeDistance = 1f;
        [Tooltip("Bounty payouts: 1.25 = 25% more.")]
        public float payout = 1f;

        [Header("While active")]
        [Tooltip("Screen tint while the boost is on (active abilities).")]
        public bool tintScreen = true;
        public string statusText = "";

        public override bool IsActive => useWithKey;

        public override void ModifyStats(ref CharacterStats s, PlayerCharacter self, bool running)
        {
            if (useWithKey && !running) return;
            s.maxHealth += bonusMaxHealth;
            s.moveSpeed *= moveSpeed;
            s.jumpHeight *= jumpHeight;
            s.damage *= damage;
            s.meleeDamage *= meleeDamage;
            s.reloadSpeed *= reloadSpeed;
            s.damageTaken *= damageTaken;
            s.knockback *= knockback;
            s.healthRegen *= healthRegen;
            s.regenToFull |= regenToFull;
            if (noFallDamage) s.fallDamage = false;
            s.noticeDistance *= noticeDistance;
            s.payout *= payout;
        }

        public override void Activate(PlayerCharacter self)
        {
            HUDAudio.Play(HUDAudio.SegmentBreak, 0.6f, 0.7f);
            Bounties.BountyFX.Sound(Bounties.BountyFX.Roar, self.transform.position + Vector3.up, 0.5f, 1.25f);
        }

        public override string Status(PlayerCharacter self) =>
            useWithKey && self.IsRunning(this) ? (string.IsNullOrEmpty(statusText) ? abilityName : statusText) : null;
    }
}
