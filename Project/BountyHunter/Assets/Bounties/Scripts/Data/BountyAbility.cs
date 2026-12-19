using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Base class for bounty special abilities. Each ability is an asset (Assets ▸ Create ▸ Bounties ▸ Abilities),
    /// so the same ability can be shared and tuned per bounty, and listed on the HSC case file.
    ///
    /// To make a new one: derive from BountyAbility, add a [CreateAssetMenu], and override
    ///  - <see cref="Use"/> for an active move (a coroutine: wind up, do damage, recover), and/or
    ///  - <see cref="Tick"/>, <see cref="ModifyDamageTaken"/>, <see cref="SpeedMultiplier"/>... for passive effects.
    /// The <see cref="BountyTarget"/> passed in has helpers for moving, facing, animation, damaging the player and FX.
    /// Per-target state goes in <c>self.Data&lt;MyState&gt;(this)</c> (abilities are shared assets).
    /// </summary>
    public abstract class BountyAbility : ScriptableObject
    {
        [Header("Shown on the HSC case file")]
        public string abilityName = "Ability";
        [TextArea(2, 4)] public string description = "";
        public Color color = new Color(1f, 0.3f, 0.36f);

        [Header("When it is used")]
        [Tooltip("Seconds before it can be used again.")]
        public float cooldown = 10f;
        [Tooltip("Seconds after the fight starts before the first use.")]
        public float firstUseDelay = 2f;
        [Tooltip("Only used when the player is between these distances (metres).")]
        public float minRange = 0f;
        public float maxRange = 12f;
        public bool needsLineOfSight = true;
        [Range(0f, 1f), Tooltip("Chance to use it when it is ready and in range (checked a few times a second).")]
        public float chance = 0.6f;

        /// <summary>Passive abilities never activate; they work through Tick and the modifiers.</summary>
        public virtual bool IsPassive => false;

        /// <summary>Extra conditions on top of cooldown, range and line of sight.</summary>
        public virtual bool CanUse(BountyTarget self) => true;

        /// <summary>The active move, run as a coroutine. The target does nothing else (no chasing / melee) while it runs.</summary>
        public virtual IEnumerator Use(BountyTarget self) { yield break; }

        /// <summary>Called once when the target spawns.</summary>
        public virtual void OnSpawned(BountyTarget self) { }

        /// <summary>Every frame while the target is alive.</summary>
        public virtual void Tick(BountyTarget self, float dt) { }

        /// <summary>Change incoming damage (armour, shields).</summary>
        public virtual float ModifyDamageTaken(BountyTarget self, float amount) => amount;

        public virtual float SpeedMultiplier(BountyTarget self) => 1f;
        public virtual float DamageMultiplier(BountyTarget self) => 1f;

        /// <summary>Short status shown under the HUD health bar while the effect is on (e.g. "IRON HIDE"), or null.</summary>
        public virtual string Status(BountyTarget self) => null;
    }
}
