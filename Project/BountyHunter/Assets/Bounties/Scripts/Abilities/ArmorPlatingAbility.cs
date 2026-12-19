using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>When it comes under fire, hardens its plating for a few seconds and shrugs off most damage.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Armor Plating", fileName = "Armor Plating", order = 12)]
    public class ArmorPlatingAbility : BountyAbility
    {
        [Header("Armor Plating")]
        public float duration = 5f;
        [Range(0f, 1f), Tooltip("Fraction of damage that still gets through while active.")]
        public float damageTaken = 0.2f;
        [Range(0f, 1f), Tooltip("Only used once its health is below this fraction.")]
        public float belowHealth = 0.85f;

        class State { public float activeUntil; public GameObject bubble; }

        void Reset()
        {
            abilityName = "Iron Hide";
            description = "Under fire it locks its reactive plating for a few seconds and shrugs off most damage. Wait it out, or reposition.";
            cooldown = 16f; minRange = 0f; maxRange = 60f; needsLineOfSight = false; chance = 0.8f;
            color = new Color(0.45f, 0.75f, 1f);
        }

        bool Active(BountyTarget self) => Time.time < self.Data<State>(this).activeUntil;

        public override bool CanUse(BountyTarget self) => self.TimeSinceDamaged < 1.2f && self.HealthFraction < belowHealth && !Active(self);

        public override IEnumerator Use(BountyTarget self)
        {
            var s = self.Data<State>(this);
            s.activeUntil = Time.time + duration;
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Roar, 0.7f);
            BountyFX.Sound(BountyFX.Boom, self.ChestPosition, 0.6f, 1.6f);
            BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.4f);
            s.bubble = BountyFX.Bubble(self.transform, Vector3.up * self.Height * 0.5f, self.Height * 0.55f, color, duration);
            yield return new WaitForSeconds(0.7f);
        }

        public override float ModifyDamageTaken(BountyTarget self, float amount) => Active(self) ? amount * damageTaken : amount;

        public override void Tick(BountyTarget self, float dt)
        {
            if (Active(self)) self.AddGlow(color * (0.9f + 0.4f * Mathf.Sin(Time.time * 10f)));
        }

        public override string Status(BountyTarget self) => Active(self) ? abilityName + " active" : null;
    }
}
