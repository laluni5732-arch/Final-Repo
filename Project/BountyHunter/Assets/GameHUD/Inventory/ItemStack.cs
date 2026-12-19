using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// A runtime item instance in a slot: the definition, a count, and per-instance state
    /// (rounds loaded in a weapon, the separate inventory inside a backpack).
    /// </summary>
    public sealed class ItemStack
    {
        public ItemDefinition Item { get; }
        public int Count { get; set; }

        /// <summary>Weapons: rounds currently loaded.</summary>
        public int Magazine { get; set; }

        /// <summary>Backpacks: the backpack's own inventory (null for every other item).</summary>
        public ItemContainer Contents { get; }

        public ItemStack(ItemDefinition item, int count = 1)
        {
            Item = item;
            Count = Mathf.Clamp(count, 1, Mathf.Max(1, item.maxStack));
            if (item is WeaponDefinition w) Magazine = w.UsesMagazine ? w.magazineSize : 0;
            if (item is BackpackDefinition b)
                Contents = new ItemContainer(b.DisplayName, b.capacity, d => d is not BackpackDefinition,
                                             "Backpacks can't go inside other backpacks");
        }

        public int SpaceLeft => Item.maxStack - Count;

        public bool CanMergeWith(ItemStack other) =>
            other != null && other != this && other.Item == Item && Item.maxStack > 1;

        /// <summary>Takes <paramref name="amount"/> off this stack into a new stack (this stack keeps at least one).</summary>
        public ItemStack Split(int amount)
        {
            amount = Mathf.Clamp(amount, 1, Count - 1);
            Count -= amount;
            return new ItemStack(Item, amount);
        }

        public override string ToString() => Count > 1 ? $"{Item.DisplayName} x{Count}" : Item.DisplayName;
    }
}
