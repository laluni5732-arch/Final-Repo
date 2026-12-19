using System;
using System.Globalization;

namespace Devices
{
    /// <summary>
    /// The currency system: every <see cref="NetAccount"/> has a bank balance (whole dollars). Use this from any
    /// script to pay the player or charge them, e.g. <c>Bank.Deposit(NetAccounts.Current, 250, "Delivery job")</c>
    /// or <c>Bank.TryWithdraw(NetAccounts.Current, 99, "Noodles", out var error)</c>.
    /// </summary>
    public static class Bank
    {
        public const string BankName = "VaultLine";

        /// <summary>Raised after money moves: account, amount (+ in / - out), memo.</summary>
        public static event Action<NetAccount, long, string> Transaction;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Transaction = null;

        /// <summary>Balance of the logged-in account (0 when logged out).</summary>
        public static long Balance => NetAccounts.Current?.balance ?? 0;

        /// <summary>"$1,250,000"</summary>
        public static string Format(long amount) =>
            (amount < 0 ? "-$" : "$") + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>"+$500" / "-$20"</summary>
        public static string FormatSigned(long amount) => (amount >= 0 ? "+" : "") + Format(amount);

        public static bool Deposit(NetAccount account, long amount, string memo, bool save = true)
        {
            if (account == null || amount <= 0) return false;
            Record(account, amount, memo);
            if (save) NetAccounts.MarkChanged();
            Transaction?.Invoke(account, amount, memo);
            return true;
        }

        public static bool TryWithdraw(NetAccount account, long amount, string memo, out string error)
        {
            if (account == null) { error = "Not signed in."; return false; }
            if (amount <= 0) { error = "Enter an amount above $0."; return false; }
            if (account.balance < amount) { error = "Insufficient funds."; return false; }
            Record(account, -amount, memo);
            NetAccounts.MarkChanged();
            Transaction?.Invoke(account, -amount, memo);
            error = null;
            return true;
        }

        public static bool TryTransfer(NetAccount from, string toUsername, long amount, string memo, out string error)
        {
            var to = NetAccounts.Find(toUsername);
            if (from == null) { error = "Not signed in."; return false; }
            if (to == null) { error = "No account with that username."; return false; }
            if (to == from) { error = "You can't transfer to yourself."; return false; }
            if (amount <= 0) { error = "Enter an amount above $0."; return false; }
            if (from.balance < amount) { error = "Insufficient funds."; return false; }
            string note = string.IsNullOrWhiteSpace(memo) ? "" : " // " + memo.Trim();
            Record(from, -amount, "Transfer to HSC ID " + to.username + note);
            Record(to, amount, "Transfer from HSC ID " + from.username + note);
            NetAccounts.MarkChanged();
            Transaction?.Invoke(from, -amount, memo);
            Transaction?.Invoke(to, amount, memo);
            error = null;
            return true;
        }

        static void Record(NetAccount a, long amount, string memo)
        {
            a.balance += amount;
            a.transactions.Add(new BankTransaction { time = DateTime.Now.Ticks, memo = memo ?? "", amount = amount, balance = a.balance });
            if (a.transactions.Count > 250) a.transactions.RemoveRange(0, a.transactions.Count - 250);
        }
    }
}
