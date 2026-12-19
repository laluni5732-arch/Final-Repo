using UnityEngine;

namespace Bounties
{
    /// <summary>Passive: heals quickly whenever it hasn't been hurt for a few seconds.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Regeneration", fileName = "Regeneration", order = 16)]
    public class RegenerationAbility : BountyAbility
    {
        [Header("Regeneration")]
        [Tooltip("Seconds without taking damage before it starts healing.")]
        public float delay = 4f;
        [Tooltip("Fraction of max health healed per second.")]
        public float healPerSecond = 0.025f;

        class State { public bool healing; }

        public override bool IsPassive => true;

        void Reset()
        {
            abilityName = "Regeneration";
            description = "Its tissue knits back together in seconds. Stop shooting for a moment and it heals - keep the pressure on.";
            color = new Color(0.4f, 1f, 0.55f);
        }

        public override void Tick(BountyTarget self, float dt)
        {
            var s = self.Data<State>(this);
            s.healing = self.TimeSinceDamaged > delay && self.Health < self.MaxHealth && self.Engaged;
            if (!s.healing) return;
            self.Heal(self.MaxHealth * healPerSecond * dt);
            self.AddGlow(color * (0.35f + 0.25f * Mathf.Sin(Time.time * 5f)));
        }

        public override string Status(BountyTarget self) => self.Data<State>(this).healing ? "Regenerating" : null;
    }
}
