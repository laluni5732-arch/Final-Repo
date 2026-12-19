using System;
using UnityEngine;

namespace Devices
{
    /// <summary>A hunter's VaultLine loan (one at a time). <see cref="owed"/> &gt; 0 while it's open.</summary>
    [Serializable]
    public class LoanRecord
    {
        public long principal;      // what was lent
        public long fee;            // the flat fee on top
        public long owed;           // what's left to pay back (principal + fee - repaid)
        public long repaid;         // paid back so far on this loan
        public long taken;          // DateTime ticks
        public int loansTaken;      // lifetime count
        public long lifetimeBorrowed;
        public bool notified;       // the "running on empty" notice was shown since the balance last recovered

        public bool Active => owed > 0;
        public long Total => principal + fee;
    }

    /// <summary>
    /// VaultLine loans for hunters who run out of money. When the balance drops under <see cref="EligibleBelow"/>
    /// (and no loan is open) the bank offers one sized by level (<see cref="MaxLoan"/>), for a flat
    /// <see cref="FeeRate"/> fee. It's paid back by hand in the Bank app, and automatically: <see cref="AutoShare"/>
    /// of every bounty and mission payout goes to the loan until it's clear.
    /// </summary>
    public static class Loans
    {
        /// <summary>Loans are offered when the balance is under this.</summary>
        public const long EligibleBelow = 1000;
        /// <summary>The "running on empty" notice shows when the balance drops under this.</summary>
        public const long NotifyBelow = 100;
        /// <summary>Flat fee on every loan (15%: borrow $10,000, pay back $11,500).</summary>
        public const float FeeRate = 0.15f;
        /// <summary>Share of each bounty / mission payout that goes to an open loan.</summary>
        public const float AutoShare = 0.25f;
        public static readonly Color Mint = new Color(0.24f, 0.95f, 0.71f);

        /// <summary>A loan was taken, repaid (in part) or cleared: account.</summary>
        public static event Action<NetAccount> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            Bank.Transaction -= OnTransaction;
            Bank.Transaction += OnTransaction;
        }

        public static LoanRecord Of(NetAccount a)
        {
            if (a == null) return null;
            a.loan ??= new LoanRecord();
            return a.loan;
        }

        static int Level
        {
            get { try { return Mathf.Max(1, Progression.PlayerProgress.Level); } catch { return 1; } }
        }

        /// <summary>Biggest loan the bank gives at a level: $10K (1-4), $50K (5-11), $250K (12-21), $500K (22+).</summary>
        public static long MaxLoan(int level) => level >= 22 ? 500_000 : level >= 12 ? 250_000 : level >= 5 ? 50_000 : 10_000;
        public static long MaxLoan() => MaxLoan(Level);

        /// <summary>The three amounts the Bank app offers: a quarter, half and all of <see cref="MaxLoan"/>.</summary>
        public static long[] Offers() { long m = MaxLoan(); return new[] { m / 4, m / 2, m }; }

        public static long FeeFor(long amount) => (long)Math.Round(amount * (double)FeeRate);

        /// <summary>Can this hunter take a loan now? (no open loan, and running low)</summary>
        public static bool CanBorrow(NetAccount a, out string reason)
        {
            var l = Of(a);
            if (a == null) { reason = "Not signed in."; return false; }
            if (l.Active) { reason = "Pay off your current loan first (" + Bank.Format(l.owed) + " left)."; return false; }
            if (a.balance >= EligibleBelow) { reason = "Loans open up when your balance drops under " + Bank.Format(EligibleBelow) + "."; return false; }
            reason = null;
            return true;
        }

        /// <summary>Lends <paramref name="amount"/> (up to <see cref="MaxLoan"/>) into the hunter's account.</summary>
        public static bool TryTake(NetAccount a, long amount, out string error)
        {
            if (!CanBorrow(a, out error)) return false;
            long max = MaxLoan();
            if (amount <= 0) { error = "Pick an amount."; return false; }
            if (amount > max) { error = "At level " + Level + " the most VaultLine lends is " + Bank.Format(max) + "."; return false; }
            var l = Of(a);
            l.principal = amount;
            l.fee = FeeFor(amount);
            l.owed = l.principal + l.fee;
            l.repaid = 0;
            l.taken = DateTime.Now.Ticks;
            l.loansTaken++;
            l.lifetimeBorrowed += amount;
            l.notified = false;
            Bank.Deposit(a, amount, Bank.BankName + " loan // pay back " + Bank.Format(l.owed) + " (" + Mathf.RoundToInt(FeeRate * 100f) + "% fee)");
            Raise(a);
            error = null;
            return true;
        }

        /// <summary>Pays up to <paramref name="amount"/> of the loan from the balance (capped at what's owed and what they have).</summary>
        public static bool TryRepay(NetAccount a, long amount, out string error)
        {
            var l = Of(a);
            if (a == null) { error = "Not signed in."; return false; }
            if (!l.Active) { error = "You don't have a loan."; return false; }
            amount = Math.Min(Math.Min(amount, l.owed), a.balance);
            if (amount <= 0) { error = "Insufficient funds."; return false; }
            return Repay(a, amount, Bank.BankName + " loan repayment", out error);
        }

        static bool Repay(NetAccount a, long amount, string memo, out string error)
        {
            var l = Of(a);
            // Count it before the withdrawal fires Bank.Transaction (so listeners see the new loan figure).
            l.owed -= amount;
            l.repaid += amount;
            if (!Bank.TryWithdraw(a, amount, memo, out error))
            {
                l.owed += amount;
                l.repaid -= amount;
                return false;
            }
            if (!l.Active)
            {
                l.owed = 0;
                if (a == NetAccounts.Current)
                {
                    GameHUD.HUDMessages.Show(Bank.BankName + " LOAN PAID OFF  //  thanks for banking with us", Mint);
                    GameHUD.HUDFeed.Post("LOAN PAID OFF", Bank.BankName + ": you're clear. Borrow again any time you run low.", Mint);
                }
            }
            NetAccounts.MarkChanged();
            Raise(a);
            return true;
        }

        /// <summary>
        /// A bounty / mission paid <paramref name="payout"/>: <see cref="AutoShare"/> of it (never more than the loan
        /// or the balance) goes to an open loan.
        /// </summary>
        public static long AutoRepay(NetAccount a, long payout, string what)
        {
            var l = Of(a);
            if (a == null || l == null || !l.Active || payout <= 0) return 0;
            long share = (long)Math.Ceiling(payout * (double)AutoShare);
            long take = Math.Min(Math.Min(share, l.owed), a.balance);
            if (take <= 0) return 0;
            if (!Repay(a, take, Bank.BankName + " loan // auto-repayment (" + Mathf.RoundToInt(AutoShare * 100f) + "% of your " + what + " payout)", out _)) return 0;
            if (a == NetAccounts.Current)
                GameHUD.HUDFeed.Post("LOAN REPAYMENT  -" + Bank.Format(take), l.Active ? Bank.Format(l.owed) + " left on your " + Bank.BankName + " loan" : "Loan paid off", Mint);
            return take;
        }

        // The "running on empty" notice: once each time the balance drops under NotifyBelow (re-armed once it's
        // back over EligibleBelow).
        static void OnTransaction(NetAccount a, long amount, string memo)
        {
            if (a == null || a != NetAccounts.Current) return;
            var l = Of(a);
            if (a.balance >= EligibleBelow) { l.notified = false; return; }
            if (amount >= 0 || a.balance >= NotifyBelow || l.notified || l.Active) return;
            if (memo != null && memo.StartsWith(Bank.BankName + " loan")) return;   // paying a loan off isn't "running out"
            l.notified = true;
            NotifyBroke();
        }

        /// <summary>Tells the hunter the bank can front them a loan.</summary>
        public static void NotifyBroke()
        {
            string key;
            try { key = CyberpunkCity.Keybinds.Name(CyberpunkCity.GameAction.Armband); } catch { key = "B"; }
            GameHUD.HUDMessages.Show("Running on empty? " + Bank.BankName + " can front you up to " + Bank.Format(MaxLoan()) + ". Open Bank on your armband (" + key + ").", Mint);
            GameHUD.HUDFeed.Post(Bank.BankName + " BANK", "Balance " + Bank.Format(NetAccounts.Current != null ? NetAccounts.Current.balance : 0) + ". A loan is available in the Bank app.", Mint);
            GameHUD.HUDAudio.Play(GameHUD.HUDAudio.UIClick, 0.6f, 0.8f);
        }

        static void Raise(NetAccount a)
        {
            try { Changed?.Invoke(a); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
