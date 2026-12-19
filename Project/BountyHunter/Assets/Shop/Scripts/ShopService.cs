using System;
using Devices;
using GameHUD;
using UnityEngine;

namespace Shop
{
    /// <summary>
    /// Buying: checks the player is signed in, can afford it and has room, takes the money out of their
    /// VaultLine bank account (it shows up in the Bank app's history) and puts the items straight into the
    /// inventory (stacks are topped up first, then free hotbar / inventory / backpack slots).
    /// Use it from your own scripts too: <c>ShopService.TryBuy(PlayerInventory.Local, catalog, entry, 1, out var msg)</c>.
    /// </summary>
    public static class ShopService
    {
        /// <summary>Raised after a successful purchase: catalog, entry, purchases made, total paid.</summary>
        public static event Action<ShopCatalog, ShopCatalog.Entry, int, long> Purchased;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Purchased = null; PriceMultiplier = 1f; }

        /// <summary>Multiplies every price the player pays (0.9 = 10% off; set by the Haggler skill).</summary>
        public static float PriceMultiplier = 1f;

        /// <summary>What one purchase of <paramref name="entry"/> costs this player (with any discount).</summary>
        public static long PriceOf(ShopCatalog.Entry entry) => entry == null ? 0 : Discounted(entry.price);

        /// <summary>A list price with this player's discount.</summary>
        public static long Discounted(long listPrice) =>
            listPrice <= 0 ? 0 : Math.Max(1, (long)Math.Round(listPrice * (double)Mathf.Clamp(PriceMultiplier, 0.1f, 2f)));

        /// <summary>How many of <paramref name="item"/> still fit in the player's hotbar, inventory and backpacks.</summary>
        public static int SpaceFor(PlayerInventory inv, ItemDefinition item)
        {
            if (inv == null || item == null) return 0;
            long space = 0;
            if (item is BackpackDefinition)
                for (int i = 0; i < inv.Backpacks.Size; i++)
                    if (inv.Backpacks[i] == null) space++;
            if (item is TrinketDefinition && inv.Trinkets != null && inv.Trinkets.CountOf(item) == 0)
                for (int i = 0; i < inv.Trinkets.Size; i++)
                    if (inv.Trinkets[i] == null) space++;
            foreach (var c in inv.Storage())
            {
                if (!c.Accepts(item)) continue;
                for (int i = 0; i < c.Size; i++)
                {
                    var s = c[i];
                    if (s == null) space += item.maxStack;
                    else if (s.Item == item && item.IsStackable) space += Mathf.Max(0, s.SpaceLeft);
                }
            }
            return (int)Math.Min(space, int.MaxValue);
        }

        /// <summary>The local hunter's level: what shop level locks are checked against.</summary>
        public static int PlayerLevel => Districts.CityZones.LocalLevel;

        /// <summary>The hunter isn't a high enough level for this entry yet.</summary>
        public static bool Locked(ShopCatalog.Entry entry) => entry != null && entry.RequiredLevel > 1 && PlayerLevel < entry.RequiredLevel;

        /// <summary>Why a purchase can't happen right now (null = it can).</summary>
        public static string CheckBuy(PlayerInventory inv, ShopCatalog.Entry entry, int quantity)
        {
            if (entry == null || entry.item == null) return "That item isn't available.";
            if (Locked(entry)) return "Reach level " + entry.RequiredLevel + " to buy this (you're level " + PlayerLevel + ").";
            if (quantity < 1) return "Pick how many to buy.";
            var acc = NetAccounts.Current;
            if (acc == null) return "Sign in to " + Bank.BankName + " on your armband or laptop to pay.";
            long total = PriceOf(entry) * quantity;
            if (acc.balance < total) return "Insufficient funds: you need " + Bank.Format(total - acc.balance) + " more.";
            if (inv == null) return "No inventory to put it in.";
            if (SpaceFor(inv, entry.item) < entry.amount * quantity) return "Not enough room in your inventory.";
            return null;
        }

        /// <summary>
        /// Buys <paramref name="quantity"/> purchases of <paramref name="entry"/> (each gives entry.amount items).
        /// On success the money has left the bank and the items are in the inventory.
        /// </summary>
        public static bool TryBuy(PlayerInventory inv, ShopCatalog catalog, ShopCatalog.Entry entry, int quantity, out string message)
        {
            message = CheckBuy(inv, entry, quantity);
            if (message != null) return false;

            var item = entry.item;
            int units = entry.amount * quantity;
            long total = PriceOf(entry) * quantity;
            string shopName = catalog != null && !string.IsNullOrEmpty(catalog.shopName) ? catalog.shopName : "Shop";
            string memo = $"{shopName}: {item.DisplayName} x{units}";
            if (total > 0 && !Bank.TryWithdraw(NetAccounts.Current, total, memo, out message)) return false;

            int dropped = 0;
            int left = units;
            while (left > 0)
            {
                var s = new ItemStack(item, Mathf.Min(left, item.maxStack));
                left -= s.Count;
                if (inv.TryAdd(s)) continue;
                // Shouldn't happen (room was checked), but never lose what was paid for: drop the rest at the player's feet.
                dropped += s.Count;
                var cam = inv.AimCamera();
                var origin = cam != null ? cam.transform : inv.transform;
                ItemPickup.Spawn(s, origin.position + origin.forward * 0.6f, origin.forward * 1.5f + Vector3.up);
            }

            message = $"Bought {item.DisplayName} x{units} for {Bank.Format(total)}.";
            if (dropped > 0) message += $" {dropped} didn't fit and were dropped at your feet.";
            Purchased?.Invoke(catalog, entry, quantity, total);
            return true;
        }
    }
}
