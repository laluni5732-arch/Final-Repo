using System.Collections.Generic;
using System.Text;
using Characters;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// A trinket: a small keepsake that gives a bonus while it's in one of your TRINKETS slots in the inventory
    /// (e.g. Teddy Bear +10 max health, Heartbeat Locket +1 health every second). Equip by dragging it into a slot
    /// or right-clicking it; a new one goes into a free slot by itself. Wearing two of the same trinket doesn't
    /// stack. Create your own via Assets ▸ Create ▸ Game HUD ▸ Trinket and sell it in a shop catalog.
    /// </summary>
    [CreateAssetMenu(menuName = "Game HUD/Trinket", fileName = "New Trinket", order = 4)]
    public class TrinketDefinition : ItemDefinition
    {
        [Header("Bonuses while equipped")]
        [Tooltip("Extra max health (a normal hunter has 100).")]
        public float maxHealth;
        [Tooltip("Health regained every second, all the time (also straight after a hit), up to full.")]
        public float healthPerSecond;
        [Tooltip("Walk / run speed, percent (8 = 8% faster).")]
        public float moveSpeedPercent;
        [Tooltip("Damage you take, percent less (10 = 10% less).")]
        public float damageResistPercent;
        [Tooltip("Damage of every weapon, percent more.")]
        public float weaponDamagePercent;
        [Tooltip("Melee damage, percent more (on top of weapon damage).")]
        public float meleeDamagePercent;
        [Tooltip("Reload speed, percent faster.")]
        public float reloadSpeedPercent;
        [Tooltip("Bounty payouts, percent more.")]
        public float payoutPercent;
        [Tooltip("Shop and dealership prices, percent off.")]
        public float discountPercent;
        [Tooltip("Jump height, percent higher.")]
        public float jumpPercent;
        [Header("Shield")]
        [Tooltip("A shield that takes this much damage before your health does (the Chip of Defense: 20).")]
        public float shieldAbsorb;
        [Tooltip("Seconds after the shield last took a hit before it's full again.")]
        public float shieldRecharge = 10f;

        public override ItemCategory Category => ItemCategory.Trinket;

        /// <summary>Adds this trinket's bonuses to <paramref name="s"/>.</summary>
        public void Apply(ref CharacterStats s)
        {
            s.maxHealth += maxHealth;
            s.regenTrickle += healthPerSecond;
            s.moveSpeed *= 1f + moveSpeedPercent / 100f;
            s.damageTaken *= Mathf.Max(0.05f, 1f - damageResistPercent / 100f);
            s.damage *= 1f + weaponDamagePercent / 100f;
            s.meleeDamage *= 1f + meleeDamagePercent / 100f;
            s.reloadSpeed *= 1f + reloadSpeedPercent / 100f;
            s.payout *= 1f + payoutPercent / 100f;
            s.prices *= Mathf.Max(0.1f, 1f - discountPercent / 100f);
            s.jumpHeight *= 1f + jumpPercent / 100f;
        }

        /// <summary>The bonuses as short lines ("+10 max health", "+1 health / second").</summary>
        public void Describe(List<string> lines)
        {
            if (maxHealth != 0f) lines.Add(Signed(maxHealth) + " max health");
            if (healthPerSecond != 0f) lines.Add(Signed(healthPerSecond) + " health / second");
            if (moveSpeedPercent != 0f) lines.Add(Signed(moveSpeedPercent) + "% move speed");
            if (damageResistPercent != 0f) lines.Add(Signed(-damageResistPercent) + "% damage taken");
            if (weaponDamagePercent != 0f) lines.Add(Signed(weaponDamagePercent) + "% weapon damage");
            if (meleeDamagePercent != 0f) lines.Add(Signed(meleeDamagePercent) + "% melee damage");
            if (reloadSpeedPercent != 0f) lines.Add(Signed(reloadSpeedPercent) + "% reload speed");
            if (payoutPercent != 0f) lines.Add(Signed(payoutPercent) + "% bounty payouts");
            if (discountPercent != 0f) lines.Add(Signed(-discountPercent) + "% shop prices");
            if (jumpPercent != 0f) lines.Add(Signed(jumpPercent) + "% jump height");
            if (shieldAbsorb > 0f) lines.Add("Shield: absorbs " + Signed(shieldAbsorb).TrimStart('+') + " damage, recharges in " + Signed(shieldRecharge).TrimStart('+') + " s");
        }

        static string Signed(float v) => (v > 0f ? "+" : "") + (Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#"));

        static readonly List<string> Lines = new List<string>();

        public override void AppendStats(StringBuilder sb)
        {
            Lines.Clear();
            Describe(Lines);
            foreach (var l in Lines) sb.Append(l).Append('\n');
            sb.Append("Equip in a TRINKETS slot\n");
        }

        protected override void OnValidate()
        {
            maxStack = 1;
            category = ItemCategory.Trinket;
        }

        // ------------------------------------------------------------------ the local player's trinkets

        static readonly HashSet<TrinketDefinition> Seen = new HashSet<TrinketDefinition>();

        /// <summary>Every different trinket in the local player's trinket slots (each counted once).</summary>
        public static void Equipped(List<TrinketDefinition> into)
        {
            into.Clear();
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Trinkets == null) return;
            Seen.Clear();
            for (int i = 0; i < inv.Trinkets.Size; i++)
                if (inv.Trinkets[i]?.Item is TrinketDefinition t && Seen.Add(t)) into.Add(t);
        }

        static readonly List<TrinketDefinition> Scratch = new List<TrinketDefinition>();

        static void ApplyEquipped(ref CharacterStats stats, PlayerCharacter self)
        {
            if (self == null || self != PlayerCharacter.Local) return;
            Equipped(Scratch);
            foreach (var t in Scratch) t.Apply(ref stats);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            PlayerCharacter.ExtraStats -= ApplyEquipped;
            PlayerCharacter.ExtraStats += ApplyEquipped;
        }
    }
}
