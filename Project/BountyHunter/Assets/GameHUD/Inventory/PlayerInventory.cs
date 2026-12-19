using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// The player's items: a hotbar, a main inventory, and a section of backpack slots. Every equipped backpack
    /// has its own separate inventory (its <see cref="ItemStack.Contents"/>), on top of the main inventory.
    /// Trinkets (<see cref="TrinketDefinition"/>) give their bonuses while they're in the <see cref="Trinkets"/> slots.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInventory : MonoBehaviour
    {
        [Header("Sizes")]
        [Range(1, 10)] public int hotbarSize = 9;
        [Min(1)] public int mainSize = 30;
        [Range(1, 4), Tooltip("How many backpacks can be equipped at once.")]
        public int backpackSlots = 2;
        [Range(1, 6), Tooltip("How many trinkets can be worn at once.")]
        public int trinketSlots = 3;

        [Header("Starting items")]
        [Tooltip("If empty: Resources/GameHUD/DefaultLoadout is used, then the built-in demo loadout.")]
        public InventoryLoadout loadout;
        public bool useDemoLoadoutIfEmpty = true;

        public static PlayerInventory Local { get; private set; }

        public ItemContainer Hotbar { get; private set; }
        public ItemContainer Main { get; private set; }
        /// <summary>The backpack slots section (only backpacks fit here).</summary>
        public ItemContainer Backpacks { get; private set; }
        /// <summary>The trinket slots (only trinkets fit; their bonuses apply while they're here).</summary>
        public ItemContainer Trinkets { get; private set; }

        public int SelectedIndex { get; private set; }
        public ItemStack SelectedStack => Hotbar[SelectedIndex];
        public event Action<int> SelectionChanged;

        void Awake()
        {
            Hotbar = new ItemContainer("Hotbar", hotbarSize);
            Main = new ItemContainer("Inventory", mainSize);
            Backpacks = new ItemContainer("Backpacks", backpackSlots, d => d is BackpackDefinition, "Only backpacks go in backpack slots");
            Trinkets = new ItemContainer("Trinkets", trinketSlots, d => d is TrinketDefinition, "Only trinkets go in trinket slots");

            var l = loadout;
            if (l == null) l = Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
            if (l == null && useDemoLoadoutIfEmpty) l = DemoItems.RuntimeLoadout;
            if (l != null) ApplyLoadout(l);
        }

        void OnEnable() => Local = this;
        void OnDisable() { if (Local == this) Local = null; }

        // ------------------------------------------------------------------ setup

        public void ApplyLoadout(InventoryLoadout l)
        {
            foreach (var e in l.hotbar) Give(Hotbar, e.item, e.count);
            foreach (var e in l.main) Give(Main, e.item, e.count);
            for (int i = 0; i < l.backpacks.Count && i < Backpacks.Size; i++)
            {
                var bp = l.backpacks[i];
                if (bp == null || bp.backpack == null) continue;
                var stack = new ItemStack(bp.backpack);
                foreach (var e in bp.contents) Give(stack.Contents, e.item, e.count);
                Backpacks.Set(i, stack);
            }
        }

        /// <summary>Adds <paramref name="count"/> of an item to a container (falls back to anywhere if it's full).</summary>
        void Give(ItemContainer preferred, ItemDefinition item, int count)
        {
            if (item == null) return;
            count = Mathf.Max(1, count);
            while (count > 0)
            {
                var s = new ItemStack(item, Mathf.Min(count, item.maxStack));
                count -= s.Count;
                if (!preferred.PlaceInEmpty(s) && !TryAdd(s))
                {
                    Debug.LogWarning($"[GameHUD] No room for {s} from the loadout.");
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Hotbar, main inventory, then the inside of every equipped backpack.</summary>
        public IEnumerable<ItemContainer> Storage()
        {
            yield return Hotbar;
            yield return Main;
            for (int i = 0; i < Backpacks.Size; i++)
                if (Backpacks[i]?.Contents != null) yield return Backpacks[i].Contents;
        }

        public int Count(ItemDefinition item)
        {
            if (item == null) return 0;
            int n = 0;
            foreach (var c in Storage()) n += c.CountOf(item);
            return n;
        }

        /// <summary>Removes up to <paramref name="amount"/> (backpacks first, hotbar last). Returns how many were removed.</summary>
        public int Consume(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0) return 0;
            int got = 0;
            for (int i = 0; i < Backpacks.Size && got < amount; i++)
                if (Backpacks[i]?.Contents != null) got += Backpacks[i].Contents.Remove(item, amount - got);
            if (got < amount) got += Main.Remove(item, amount - got);
            if (got < amount) got += Hotbar.Remove(item, amount - got);
            return got;
        }

        /// <summary>The storage inside the backpack in backpack slot <paramref name="slot"/> (null if empty).</summary>
        public ItemContainer BackpackContents(int slot) =>
            slot >= 0 && slot < Backpacks.Size ? Backpacks[slot]?.Contents : null;

        static bool PrefersHotbar(ItemDefinition d) =>
            d.Category == ItemCategory.Weapon || d.Category == ItemCategory.Consumable || d.Category == ItemCategory.Tool;

        // ------------------------------------------------------------------ adding

        /// <summary>
        /// Picks an item up: backpacks auto-equip into a free backpack slot, stacks top up existing ones,
        /// weapons/consumables prefer the hotbar, everything else goes to the main inventory, then backpacks.
        /// Returns true if it all fit (otherwise <paramref name="stack"/>.Count is what's left over).
        /// </summary>
        public bool TryAdd(ItemStack stack)
        {
            if (stack == null || stack.Count <= 0) return true;
            if (stack.Item is BackpackDefinition && Backpacks.PlaceInEmpty(stack)) return true;
            // A new trinket goes straight into a free trinket slot (unless you're already wearing one like it).
            if (stack.Item is TrinketDefinition && Trinkets.CountOf(stack.Item) == 0 && Trinkets.PlaceInEmpty(stack))
            {
                HUDMessages.Show("Equipped " + stack.Item.DisplayName, HUDTheme.Accent);
                return true;
            }

            if (stack.Item.IsStackable)
                foreach (var c in Storage())
                    if (c.Merge(stack)) return true;

            if (PrefersHotbar(stack.Item) && Hotbar.PlaceInEmpty(stack)) return true;
            if (Main.PlaceInEmpty(stack)) return true;
            for (int i = 0; i < Backpacks.Size; i++)
                if (Backpacks[i]?.Contents != null && Backpacks[i].Contents.PlaceInEmpty(stack)) return true;
            return Hotbar.PlaceInEmpty(stack);
        }

        public bool TryAdd(ItemDefinition item, int count = 1)
        {
            while (count > 0)
            {
                var s = new ItemStack(item, Mathf.Min(count, item.maxStack));
                count -= s.Count;
                if (!TryAdd(s)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ hotbar selection

        public void Select(int index)
        {
            index = (index % Hotbar.Size + Hotbar.Size) % Hotbar.Size;
            if (index == SelectedIndex) return;
            SelectedIndex = index;
            SelectionChanged?.Invoke(index);
        }

        public void SelectNext() => Select(SelectedIndex + 1);
        public void SelectPrevious() => Select(SelectedIndex - 1);

        // ------------------------------------------------------------------ moving things around

        /// <summary>
        /// Shift-click: sends a stack to "the other side". Hotbar → inventory, inventory → open backpack (or hotbar),
        /// backpack → inventory, backpack slot → inventory. Backpacks clicked in the inventory get equipped.
        /// </summary>
        public bool QuickMove(ItemContainer from, int index, ItemContainer openBackpack)
        {
            var s = from?[index];
            if (s == null) return false;

            var targets = new List<ItemContainer>();
            if (from == Hotbar) { targets.Add(Main); AddBackpackStorage(targets, openBackpack); }
            else if (from == Main)
            {
                if (s.Item is BackpackDefinition) targets.Add(Backpacks);
                else if (s.Item is TrinketDefinition && from != Trinkets) targets.Add(Trinkets);
                else
                {
                    AddBackpackStorage(targets, openBackpack);
                    targets.Add(Hotbar);
                }
            }
            else { targets.Add(Main); targets.Add(Hotbar); }   // backpack slot or backpack contents

            int before = s.Count;
            from.Set(index, null);
            foreach (var t in targets)
            {
                if (t == from) continue;
                if (t.TryAdd(s)) return true;
            }
            from.Set(index, s);   // put back whatever didn't fit
            if (s.Count == before) { Deny("No room"); return false; }
            return true;
        }

        void AddBackpackStorage(List<ItemContainer> list, ItemContainer first)
        {
            if (first != null) list.Add(first);
            for (int i = 0; i < Backpacks.Size; i++)
            {
                var c = Backpacks[i]?.Contents;
                if (c != null && c != first) list.Add(c);
            }
        }

        /// <summary>
        /// Right-click: backpacks equip into / unequip from the backpack slots; weapons and other items
        /// go to the hotbar (swapping with the selected slot if the hotbar is full).
        /// </summary>
        public bool TryEquip(ItemContainer from, int index)
        {
            var s = from?[index];
            if (s == null) return false;

            if (s.Item is BackpackDefinition)
            {
                if (from == Backpacks)
                {
                    from.Set(index, null);
                    if (Main.PlaceInEmpty(s) || Hotbar.PlaceInEmpty(s)) { HUDAudio.Play(HUDAudio.UIClick, 0.8f); return true; }
                    from.Set(index, s);
                    Deny("No room to unequip");
                    return false;
                }
                int free = Backpacks.FirstEmpty();
                var res = ItemContainer.Transfer(from, index, Backpacks, free >= 0 ? free : 0, s.Count);
                if (res == ItemContainer.TransferResult.Moved || res == ItemContainer.TransferResult.Swapped)
                {
                    HUDAudio.Play(HUDAudio.UIClick, 0.8f);
                    HUDMessages.Show("Equipped " + s.Item.DisplayName, HUDTheme.Accent);
                    return true;
                }
                return false;
            }

            if (s.Item is TrinketDefinition)
            {
                if (from == Trinkets)
                {
                    from.Set(index, null);
                    if (Main.PlaceInEmpty(s) || Hotbar.PlaceInEmpty(s)) { HUDAudio.Play(HUDAudio.UIClick); return true; }
                    from.Set(index, s);
                    Deny("No room to take it off");
                    return false;
                }
                int free = Trinkets.FirstEmpty();
                var res = ItemContainer.Transfer(from, index, Trinkets, free >= 0 ? free : 0, s.Count);
                if (res == ItemContainer.TransferResult.Moved || res == ItemContainer.TransferResult.Swapped)
                {
                    HUDAudio.Play(HUDAudio.UIClick);
                    HUDMessages.Show("Equipped " + s.Item.DisplayName, HUDTheme.Accent);
                    return true;
                }
                return false;
            }

            if (from == Hotbar) { Select(index); return true; }
            int slot = Hotbar.FirstEmpty();
            var r = ItemContainer.Transfer(from, index, Hotbar, slot >= 0 ? slot : SelectedIndex, s.Count);
            if (r == ItemContainer.TransferResult.Rejected) { Deny(from.RejectMessage); return false; }
            if (r == ItemContainer.TransferResult.Nothing) return false;
            HUDAudio.Play(HUDAudio.UIClick);
            return true;
        }

        /// <summary>Removes items from a slot and throws them into the world as a pickup.</summary>
        public ItemPickup Drop(ItemContainer from, int index, int amount)
        {
            var s = from?[index];
            if (s == null) return null;
            ItemStack dropped;
            if (amount >= s.Count) { dropped = s; from.Set(index, null); }
            else { dropped = s.Split(amount); from.MarkChanged(); }

            var cam = AimCamera();
            var origin = cam != null ? cam.transform : transform;
            var pos = origin.position + origin.forward * 0.7f - Vector3.up * 0.25f;
            var vel = origin.forward * 3.5f + Vector3.up * 1.5f;
            return ItemPickup.Spawn(dropped, pos, vel);
        }

        internal Camera AimCamera()
        {
            var pc = GetComponent<CityPlayerController>();
            if (pc != null && pc.playerCamera != null) return pc.playerCamera;
            var cam = GetComponentInChildren<Camera>();
            return cam != null ? cam : Camera.main;
        }

        static void Deny(string msg)
        {
            HUDAudio.Play(HUDAudio.Deny);
            HUDMessages.Show(msg, HUDTheme.Hot);
        }
    }
}
