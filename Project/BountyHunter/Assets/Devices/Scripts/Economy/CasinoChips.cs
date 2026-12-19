using System;
using UnityEngine;

namespace Devices
{
    /// <summary>A hunter's casino chips (kept on their account between visits).</summary>
    [Serializable]
    public class CasinoWallet
    {
        /// <summary>Chips held now (one chip = $1).</summary>
        public long chips;
        /// <summary>Chips bought on the HSC tab that haven't gone back to HSC yet (never more than <see cref="chips"/>).</summary>
        public long tabChips;
        public long boughtBank, boughtTab, cashedBank, cashedDebt;
    }

    /// <summary>
    /// Casino chips. Buy them with bank money or put them on your HSC tab (the amount is added to your HSC debt);
    /// bet them at the tables and slots; cash them out at the cashier's desk, either to your bank or straight to
    /// HSC against your debt. House rule: chips bought on the HSC tab go back to HSC before any can go to the bank
    /// (<see cref="TabHeld"/>), so the tab can't be turned into cash, only gambled with.
    /// </summary>
    public static class CasinoChips
    {
        /// <summary>Most chips a hunter can have on their HSC tab at once.</summary>
        public const long TabLimit = 1_000_000;

        public static event Action<NetAccount> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        public static CasinoWallet Of(NetAccount a)
        {
            if (a == null) return null;
            a.casino ??= new CasinoWallet();
            return a.casino;
        }

        public static long Chips(NetAccount a) => a == null ? 0 : Of(a).chips;
        /// <summary>Chips that must go back to HSC (bought on the tab, still held).</summary>
        public static long TabHeld(NetAccount a) { var w = Of(a); return w == null ? 0 : Math.Min(w.tabChips, w.chips); }
        /// <summary>Chips that can be cashed out to the bank.</summary>
        public static long Bankable(NetAccount a) { var w = Of(a); return w == null ? 0 : w.chips - TabHeld(a); }
        /// <summary>How much more the HSC tab will cover.</summary>
        public static long TabRoom(NetAccount a) { var w = Of(a); return w == null ? 0 : Math.Max(0, TabLimit - w.tabChips); }

        /// <summary>Buys chips with bank money.</summary>
        public static bool BuyWithBank(NetAccount a, long amount, string place, out string error)
        {
            if (a == null) { error = "Not signed in."; return false; }
            if (amount <= 0) { error = "Pick an amount."; return false; }
            if (!Bank.TryWithdraw(a, amount, Place(place) + ": casino chips", out error))
            {
                if (error == "Insufficient funds.") error = "Not enough in your " + Bank.BankName + " account for " + Bank.Format(amount) + " in chips.";
                return false;
            }
            var w = Of(a);
            w.chips += amount;
            w.boughtBank += amount;
            Done(a);
            return true;
        }

        /// <summary>Buys chips on the HSC tab: the amount is added to the hunter's HSC debt.</summary>
        public static bool BuyOnTab(NetAccount a, long amount, string place, out string error)
        {
            if (a == null) { error = "Not signed in."; return false; }
            if (amount <= 0) { error = "Pick an amount."; return false; }
            long room = TabRoom(a);
            if (amount > room)
            {
                error = room <= 0 ? "Your HSC tab is maxed out (" + Bank.Format(TabLimit) + " in chips). Cash some out to HSC first."
                                  : "HSC will only cover " + Bank.Format(room) + " more on your tab.";
                return false;
            }
            var w = Of(a);
            HscDebt.AddToTab(a, amount, Place(place) + ": chips on your HSC tab");
            w.chips += amount;
            w.tabChips += amount;
            w.boughtTab += amount;
            Done(a);
            error = null;
            return true;
        }

        /// <summary>A bet went on the table (false if there aren't enough chips). Doesn't save: <see cref="Commit"/> does.</summary>
        public static bool Stake(NetAccount a, long amount)
        {
            var w = Of(a);
            if (w == null || amount <= 0 || amount > w.chips) return false;
            w.chips -= amount;
            // Lost chips come out of your own first: the tab is the last thing the house lets go of.
            w.tabChips = Math.Min(w.tabChips, w.chips);
            return true;
        }

        /// <summary>A round paid <paramref name="amount"/> back (stake included). Doesn't save: <see cref="Commit"/> does.</summary>
        public static void Win(NetAccount a, long amount)
        {
            var w = Of(a);
            if (w == null || amount <= 0) return;
            w.chips += amount;
        }

        /// <summary>Saves the chips (after a round, or when leaving the table).</summary>
        public static void Commit(NetAccount a, bool notify = false)
        {
            if (a == null) return;
            if (notify) Done(a);
            else NetAccounts.Save();
        }

        /// <summary>Cashes chips out to the bank (only <see cref="Bankable"/> chips).</summary>
        public static bool CashToBank(NetAccount a, long amount, string place, out string error)
        {
            if (a == null) { error = "Not signed in."; return false; }
            var w = Of(a);
            if (w.chips <= 0) { error = "You don't have any chips."; return false; }
            long can = Bankable(a);
            if (can <= 0) { error = "Those chips came from your HSC tab: they go back to HSC first."; return false; }
            amount = Math.Min(amount, can);
            if (amount <= 0) { error = "Pick an amount."; return false; }
            w.chips -= amount;
            w.cashedBank += amount;
            Bank.Deposit(a, amount, Place(place) + ": chips cashed out", save: false);
            Done(a);
            error = null;
            return true;
        }

        /// <summary>Cashes chips out to HSC: they come off the hunter's debt (tab chips first).</summary>
        public static bool CashToDebt(NetAccount a, long amount, string place, out string error, out long credited)
        {
            credited = 0;
            if (a == null) { error = "Not signed in."; return false; }
            var w = Of(a);
            if (w.chips <= 0) { error = "You don't have any chips."; return false; }
            long owed = HscDebt.Owed(a);
            if (owed <= 0) { error = "Your HSC debt is already clear."; return false; }
            amount = Math.Min(Math.Min(amount, w.chips), owed);
            if (amount <= 0) { error = "Pick an amount."; return false; }
            w.chips -= amount;
            w.tabChips = Math.Max(0, w.tabChips - amount);
            w.cashedDebt += amount;
            credited = HscDebt.Credit(a, amount, DebtSource.Casino, Place(place) + ": chips paid to HSC", save: false);
            Done(a);
            error = null;
            return true;
        }

        static string Place(string place) => string.IsNullOrEmpty(place) ? "Casino" : place;

        static void Done(NetAccount a)
        {
            NetAccounts.MarkChanged();
            try { Changed?.Invoke(a); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
