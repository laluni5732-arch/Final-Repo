using System.Text;
using UnityEngine;

namespace GameHUD
{
    /// <summary>Heals the player when used from the hotbar (left click), after a short use time.</summary>
    [CreateAssetMenu(menuName = "Game HUD/Consumable", fileName = "New Consumable", order = 2)]
    public class ConsumableDefinition : ItemDefinition
    {
        [Header("Consumable")]
        public float healAmount = 25f;
        [Tooltip("Seconds it takes to use. Switching slots cancels it.")]
        public float useTime = 0.8f;

        public override ItemCategory Category => ItemCategory.Consumable;

        public override void AppendStats(StringBuilder sb)
        {
            if (healAmount > 0f) sb.Append("Heals  ").Append(healAmount.ToString("0")).Append(" HP\n");
            sb.Append("Use time  ").Append(useTime.ToString("0.0")).Append(" s\n");
            base.AppendStats(sb);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            category = ItemCategory.Consumable;
            useTime = Mathf.Max(0f, useTime);
        }
    }
}
