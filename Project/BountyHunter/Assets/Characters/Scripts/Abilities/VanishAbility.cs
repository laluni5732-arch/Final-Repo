using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Active: vanish for a few seconds. Bounties lose track of you (they can't target or hit you), you move faster,
    /// and your first hit out of hiding deals extra damage and ends it.
    /// </summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Vanish", fileName = "Vanish", order = 12)]
    public class VanishAbility : CharacterAbility
    {
        [Header("Vanish")]
        public float moveSpeed = 1.3f;
        [Tooltip("Damage multiplier of the first hit from hiding.")]
        public float ambushDamage = 2.5f;
        [Tooltip("Attacking ends the vanish.")]
        public bool breakOnAttack = true;

        void Reset()
        {
            abilityName = "Vanish";
            cooldown = 30f;
            duration = 6f;
            color = new Color(0.55f, 0.75f, 1f);
        }

        public override bool IsActive => true;

        public override void ModifyStats(ref CharacterStats s, PlayerCharacter self, bool running)
        {
            if (!running) return;
            s.hidden = true;
            s.moveSpeed *= moveSpeed;
            s.damage *= ambushDamage;
        }

        public override void Activate(PlayerCharacter self)
        {
            BountyFX.Sound(BountyFX.Whoosh, self.transform.position + Vector3.up, 0.8f, 1.4f);
        }

        public override void OnDamageDealt(PlayerCharacter self, float amount, bool killed, bool melee)
        {
            if (breakOnAttack && self.IsRunning(this))
            {
                self.EndActive();
                HUDMessages.Show("AMBUSH", color);
            }
        }

        public override string Status(PlayerCharacter self) => self.IsRunning(this) ? "HIDDEN" : null;

        public override string Details => $"{ambushDamage:0.#}x damage on the first hit from hiding";
    }
}
