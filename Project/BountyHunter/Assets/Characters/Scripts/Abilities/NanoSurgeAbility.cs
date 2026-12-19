using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Active: a burst of medical nanites. Heals part of your max health at once, then for a few seconds you
    /// regenerate much faster (all the way to full) and take a little less damage.
    /// </summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Nano Surge", fileName = "Nano Surge", order = 14)]
    public class NanoSurgeAbility : CharacterAbility
    {
        [Header("Nano Surge")]
        [Range(0f, 1f), Tooltip("Share of max health healed straight away.")]
        public float healFraction = 0.4f;
        [Tooltip("Health regeneration multiplier while it lasts.")]
        public float regenBoost = 4f;
        [Tooltip("Damage taken while it lasts (0.85 = 15% less).")]
        public float damageTaken = 0.85f;

        void Reset()
        {
            abilityName = "Nano Surge";
            cooldown = 45f;
            duration = 6f;
            color = new Color(0.35f, 1f, 0.6f);
        }

        public override bool IsActive => true;

        public override bool CanActivate(PlayerCharacter self, out string reason)
        {
            reason = null;
            if (self.Health != null && self.Health.Current >= self.Health.Max - 0.5f) { reason = "Already at full health"; return false; }
            return true;
        }

        public override void Activate(PlayerCharacter self)
        {
            if (self.Health != null) self.Health.Heal(self.Health.Max * healFraction);
            HUDAudio.Play(HUDAudio.HealSound, 0.9f, 1.25f);
            var p = self.transform.position + Vector3.up;
            BountyFX.Flash(p, color, 4f, 5f, 0.4f);
        }

        public override void ModifyStats(ref CharacterStats s, PlayerCharacter self, bool running)
        {
            if (!running) return;
            s.healthRegen *= regenBoost;
            s.regenToFull = true;
            s.damageTaken *= damageTaken;
        }

        public override string Status(PlayerCharacter self) => self.IsRunning(this) ? "REGENERATING" : null;

        public override string Details => $"Heals {Mathf.RoundToInt(healFraction * 100f)}% at once, then {regenBoost:0.#}x regeneration";
    }
}
