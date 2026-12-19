using System.Collections.Generic;
using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Active: an EMP shockwave from where you stand. Damages everything around you (falling off with distance)
    /// and stuns bounties caught in it. Never hurts you.
    /// </summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Shock Pulse", fileName = "Shock Pulse", order = 15)]
    public class ShockPulseAbility : CharacterAbility
    {
        [Header("Shock Pulse")]
        public float radius = 9f;
        [Tooltip("Damage at the centre (half at the edge). Multiplied by the character's damage stat.")]
        public float damage = 80f;
        [Tooltip("Seconds bounties caught in it are stunned.")]
        public float stunSeconds = 3.5f;

        void Reset()
        {
            abilityName = "Shock Pulse";
            cooldown = 35f;
            duration = 0f;
            color = new Color(0.45f, 0.7f, 1f);
        }

        public override bool IsActive => true;

        public override void Activate(PlayerCharacter self)
        {
            var point = self.transform.position + Vector3.up * 0.9f;
            BountyFX.Shockwave(self.transform.position + Vector3.up * 0.1f, radius, color, 0.55f);
            BountyFX.Flash(point, color, 9f, radius * 1.8f, 0.3f);
            BountyFX.Sound(BountyFX.Boom, point, 0.8f, 1.6f);
            BountyFX.Shake(0.35f, 0.3f, point, radius * 3f);

            float mul = self.Stats.damage;
            var done = new HashSet<Component>();
            foreach (var col in Physics.OverlapSphere(point, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || !(dmg is Component c) || !done.Add(c) || !dmg.IsAlive) continue;
                if (c.transform.IsChildOf(self.transform)) continue;   // never yourself
                var bounty = c as BountyTarget;
                var at = bounty != null ? bounty.ChestPosition : col.bounds.center;
                float dist = Vector3.Distance(point, col.ClosestPoint(point));
                float amount = damage * mul * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(dist / radius));
                dmg.TakeDamage(amount, at, (at - point).normalized);
                self.ReportDamage(amount, !dmg.IsAlive, false);
                if (bounty != null && bounty.IsAlive && stunSeconds > 0f) bounty.Stun(stunSeconds);
            }
        }

        public override string Details => $"{Mathf.RoundToInt(damage)} damage in {radius:0.#} m around you, stuns bounties for {stunSeconds:0.#} s";
    }
}
