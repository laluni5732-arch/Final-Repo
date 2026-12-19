using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Base class for character abilities. Each ability is an asset (Assets ▸ Create ▸ Characters ▸ Abilities), so the
    /// same ability can be given to several characters with different tuning, and is listed on the select screen.
    ///
    /// A character has one <b>active</b> ability (used with the ability key, G) and any number of <b>passive</b> ones
    /// (always on). To make a new one: derive from CharacterAbility, add a [CreateAssetMenu], and override
    ///  - <see cref="ModifyStats"/> to change health, speed, damage, toughness, stealth, payouts... (most abilities only need this),
    ///  - <see cref="Activate"/> for an instant effect when the key is pressed (set <see cref="IsActive"/> true),
    ///  - <see cref="OnDamageDealt"/>, <see cref="Tick"/>, <see cref="OnEquip"/> for anything else.
    /// Per-player state goes in <c>self.Data&lt;MyState&gt;(this)</c> (abilities are shared assets).
    /// </summary>
    public abstract class CharacterAbility : ScriptableObject
    {
        [Header("Shown on the character select screen")]
        public string abilityName = "Ability";
        [TextArea(2, 4)] public string description = "";
        public Color color = new Color(0.3f, 0.85f, 1f);

        [Header("Active use (ability key)")]
        [Tooltip("Seconds before it can be used again, counted from when its effect ends.")]
        public float cooldown = 30f;
        [Tooltip("How long its effect lasts once used (0 = instant).")]
        public float duration = 0f;

        /// <summary>Used with the ability key. Put active abilities in a character's Active Ability slot; the rest are always on.</summary>
        public virtual bool IsActive => false;

        /// <summary>The player became this character.</summary>
        public virtual void OnEquip(PlayerCharacter self) { }

        /// <summary>The player stopped being this character (or left the game).</summary>
        public virtual void OnUnequip(PlayerCharacter self) { }

        /// <summary>Every frame.</summary>
        public virtual void Tick(PlayerCharacter self, float dt) { }

        /// <summary>Active: extra conditions on top of the cooldown. <paramref name="reason"/> is shown when it can't be used.</summary>
        public virtual bool CanActivate(PlayerCharacter self, out string reason) { reason = null; return true; }

        /// <summary>Active: the key was pressed. Effects that last <see cref="duration"/> check <c>running</c> in <see cref="ModifyStats"/>.</summary>
        public virtual void Activate(PlayerCharacter self) { }

        /// <summary>Active: its effect ended (ran out, or <see cref="PlayerCharacter.EndActive"/>).</summary>
        public virtual void OnEnd(PlayerCharacter self) { }

        /// <summary>
        /// Changes the character's stats. Passive abilities: always. Active abilities: <paramref name="running"/> is
        /// true while the effect lasts. <paramref name="self"/> is null on the select screen (showing base stats).
        /// </summary>
        public virtual void ModifyStats(ref CharacterStats stats, PlayerCharacter self, bool running) { }

        /// <summary>The player's weapon hit something (damage already includes all multipliers).</summary>
        public virtual void OnDamageDealt(PlayerCharacter self, float amount, bool killed, bool melee) { }

        /// <summary>Short status for the HUD while the effect is on ("HIDDEN"), or null.</summary>
        public virtual string Status(PlayerCharacter self) => null;

        /// <summary>Extra numbers for the select screen ("150 damage, 7 m radius").</summary>
        public virtual string Details => null;

        /// <summary>"Cooldown 30 s  //  lasts 8 s" for active abilities.</summary>
        public string TimingText
        {
            get
            {
                if (!IsActive) return null;
                string s = "Cooldown " + Mathf.RoundToInt(cooldown) + " s";
                if (duration > 0f) s += "  //  lasts " + duration.ToString("0.#") + " s";
                return s;
            }
        }
    }
}
