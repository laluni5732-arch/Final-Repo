using System;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// A fixed number of item slots: the hotbar, the main inventory, the backpack slots,
    /// and the separate inventory inside every backpack are all ItemContainers.
    /// </summary>
    public sealed class ItemContainer
    {
        readonly ItemStack[] _slots;

        public string Name { get; set; }

        /// <summary>Which items may be placed here (null = anything).</summary>
        public Func<ItemDefinition, bool> Filter { get; set; }

        /// <summary>Shown to the player when the filter refuses an item.</summary>
        public string RejectMessage { get; set; }

        /// <summary>Raised whenever a slot's contents change.</summary>
        public event Action Changed;

        public ItemContainer(string name, int size, Func<ItemDefinition, bool> filter = null, string rejectMessage = null)
        {
            Name = name;
            _slots = new ItemStack[Mathf.Max(0, size)];
            Filter = filter;
            RejectMessage = rejectMessage ?? "That doesn't fit there";
        }

        public int Size => _slots.Length;
        public ItemStack this[int index] => _slots[index];

        public bool Accepts(ItemDefinition def) => def == null || Filter == null || Filter(def);
        public bool Accepts(ItemStack stack) => stack == null || Accepts(stack.Item);

        public void Set(int index, ItemStack stack)
        {
            _slots[index] = stack;
            MarkChanged();
        }

        public void MarkChanged() => Changed?.Invoke();

        public int UsedSlots
        {
            get
            {
                int n = 0;
                foreach (var s in _slots) if (s != null) n++;
                return n;
            }
        }

        public int FirstEmpty()
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] == null) return i;
            return -1;
        }

        public int CountOf(ItemDefinition def)
        {
            int n = 0;
            foreach (var s in _slots) if (s != null && s.Item == def) n += s.Count;
            return n;
        }

        /// <summary>Tops up existing stacks of the same item. Returns true if nothing is left in <paramref name="stack"/>.</summary>
        public bool Merge(ItemStack stack)
        {
            if (stack == null || !stack.Item.IsStackable || !Accepts(stack)) return stack == null;
            bool changed = false;
            for (int i = 0; i < _slots.Length && stack.Count > 0; i++)
            {
                var s = _slots[i];
                if (s == null || !s.CanMergeWith(stack) || s.SpaceLeft <= 0) continue;
                int move = Mathf.Min(s.SpaceLeft, stack.Count);
                s.Count += move;
                stack.Count -= move;
                changed = true;
            }
            if (changed) MarkChanged();
            return stack.Count <= 0;
        }

        /// <summary>Puts the whole stack into the first empty slot.</summary>
        public bool PlaceInEmpty(ItemStack stack)
        {
            if (stack == null || stack.Count <= 0 || !Accepts(stack)) return false;
            int i = FirstEmpty();
            if (i < 0) return false;
            Set(i, stack);
            return true;
        }

        /// <summary>Merge, then place in an empty slot. Returns true if the stack was fully stored (else its Count is what's left).</summary>
        public bool TryAdd(ItemStack stack) => Accepts(stack) && (Merge(stack) || PlaceInEmpty(stack));

        /// <summary>Removes up to <paramref name="amount"/> of an item (last slots first). Returns how many were removed.</summary>
        public int Remove(ItemDefinition def, int amount)
        {
            int removed = 0;
            for (int i = _slots.Length - 1; i >= 0 && removed < amount; i--)
            {
                var s = _slots[i];
                if (s == null || s.Item != def) continue;
                int take = Mathf.Min(s.Count, amount - removed);
                s.Count -= take;
                removed += take;
                if (s.Count <= 0) _slots[i] = null;
            }
            if (removed > 0) MarkChanged();
            return removed;
        }

        public enum TransferResult { Moved, Merged, Swapped, Nothing, Rejected }

        /// <summary>
        /// Drag-and-drop logic: move <paramref name="amount"/> from one slot to another. Empty target = move,
        /// same stackable item = merge (overflow stays behind), different item = swap (whole stacks only).
        /// </summary>
        public static TransferResult Transfer(ItemContainer from, int fromIndex, ItemContainer to, int toIndex, int amount)
        {
            var src = from[fromIndex];
            if (src == null || (from == to && fromIndex == toIndex)) return TransferResult.Nothing;
            amount = Mathf.Clamp(amount, 1, src.Count);
            bool whole = amount >= src.Count;
            var dst = to[toIndex];

            if (!to.Accepts(src)) return TransferResult.Rejected;

            if (dst == null)
            {
                if (whole)
                {
                    from._slots[fromIndex] = null;
                    to._slots[toIndex] = src;
                }
                else to._slots[toIndex] = src.Split(amount);
                from.MarkChanged();
                if (to != from) to.MarkChanged();
                return TransferResult.Moved;
            }

            if (dst.CanMergeWith(src))
            {
                int move = Mathf.Min(amount, dst.SpaceLeft);
                if (move <= 0) return TransferResult.Nothing;
                dst.Count += move;
                src.Count -= move;
                if (src.Count <= 0) from._slots[fromIndex] = null;
                from.MarkChanged();
                if (to != from) to.MarkChanged();
                return TransferResult.Merged;
            }

            // Swap: only whole stacks, and the other item must be allowed where this one came from.
            if (!whole) return TransferResult.Nothing;
            if (!from.Accepts(dst)) return TransferResult.Rejected;
            from._slots[fromIndex] = dst;
            to._slots[toIndex] = src;
            from.MarkChanged();
            if (to != from) to.MarkChanged();
            return TransferResult.Swapped;
        }
    }
}
