using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>Once badly hurt, roars and becomes faster and hits harder for the rest of the fight.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Enrage", fileName = "Enrage", order = 13)]
    public class EnrageAbility : BountyAbility
    {
        [Header("Enrage")]
        [Range(0f, 1f), Tooltip("Triggers when health drops below this fraction.")]
        public float healthThreshold = 0.35f;
        public float speedMultiplier = 1.35f;
        public float damageMultiplier = 1.3f;
        public float roarTime = 1.1f;

        class State { public bool enraged; }

        void Reset()
        {
            abilityName = "Berserk";
            description = "When badly wounded it flies into a rage: faster and hits harder until it drops.";
            cooldown = 0f; firstUseDelay = 0f; minRange = 0f; maxRange = 999f; needsLineOfSight = false; chance = 1f;
            color = new Color(1f, 0.15f, 0.2f);
        }

        public override bool CanUse(BountyTarget self) => !self.Data<State>(this).enraged && self.HealthFraction <= healthThreshold;

        public override IEnumerator Use(BountyTarget self)
        {
            self.Data<State>(this).enraged = true;
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Roar, roarTime);
            BountyFX.Sound(BountyFX.Roar, self.HeadPosition, 1f, 0.75f);
            BountyFX.Flash(self.HeadPosition, color, 8f, 10f, 0.6f);
            BountyFX.Shockwave(self.transform.position, 4f, color, 0.7f);
            BountyFX.Shake(0.5f, 0.8f, self.transform.position);
            yield return new WaitForSeconds(roarTime);
        }

        bool On(BountyTarget self) => self.Data<State>(this).enraged;

        public override float SpeedMultiplier(BountyTarget self) => On(self) ? speedMultiplier : 1f;
        public override float DamageMultiplier(BountyTarget self) => On(self) ? damageMultiplier : 1f;

        public override void Tick(BountyTarget self, float dt)
        {
            if (On(self)) self.AddGlow(color * (0.5f + 0.35f * Mathf.Sin(Time.time * 6f)));
        }

        public override string Status(BountyTarget self) => On(self) ? abilityName : null;
    }
}
