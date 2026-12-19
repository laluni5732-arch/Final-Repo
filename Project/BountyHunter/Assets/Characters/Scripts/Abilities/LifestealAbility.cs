using UnityEngine;

namespace Characters
{
    /// <summary>Passive: heals a share of every bit of damage you deal (more while the character's active ability is on).</summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Life Steal", fileName = "Life Steal", order = 11)]
    public class LifestealAbility : CharacterAbility
    {
        [Header("Life Steal")]
        [Range(0f, 1f), Tooltip("Share of the damage you deal that heals you (0.1 = 10%).")]
        public float share = 0.1f;
        [Range(0f, 1f), Tooltip("Share while the character's active ability is on (e.g. a frenzy).")]
        public float shareWhileActive = 0.3f;
        [Tooltip("Most health one hit can give back.")]
        public float maxPerHit = 25f;

        class State { public float healed; public float lastFx; }

        public override void OnDamageDealt(PlayerCharacter self, float amount, bool killed, bool melee)
        {
            if (self.Health == null || !self.Health.IsAlive) return;
            float k = self.ActiveRunning ? shareWhileActive : share;
            float healed = self.Health.Heal(Mathf.Min(maxPerHit, amount * k));
            if (healed <= 0f) return;
            var s = self.Data<State>(this);
            s.healed += healed;
            if (Time.time - s.lastFx > 0.4f)
            {
                s.lastFx = Time.time;
                GameHUD.HUDAudio.Play(GameHUD.HUDAudio.HealSound, 0.25f, 1.6f);
            }
        }

        public override string Details => $"{Mathf.RoundToInt(share * 100f)}% of damage dealt" +
                                           (shareWhileActive > share ? $", {Mathf.RoundToInt(shareWhileActive * 100f)}% while your active ability is on" : "");
    }
}
