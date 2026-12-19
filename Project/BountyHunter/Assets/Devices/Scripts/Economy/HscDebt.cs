using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Devices
{
    /// <summary>Where a change to the HSC debt came from.</summary>
    public enum DebtSource { Bounty = 0, Mission = 1, Casino = 2, Direct = 3, CasinoTab = 4 }

    /// <summary>One line of the debt's history (positive = paid off, negative = added).</summary>
    [Serializable]
    public class DebtEntry
    {
        public long time;       // DateTime ticks (local)
        public string memo;
        public long amount;
        public int source;      // DebtSource
        public long owedAfter;
    }

    /// <summary>
    /// A hunter's reconstruction debt to HSC (the story's $100,000,000 bill), kept on their <see cref="NetAccount"/>:
    /// what's left, what's been paid off and how (bounties, missions, the casino, payments at the desk), and what the
    /// casino's HSC tab added on top.
    /// </summary>
    [Serializable]
    public class DebtLedger
    {
        public bool opened;
        public long original;
        public long owed;
        public long paidBounties, paidMissions, paidCasino, paidDirect;
        public long addedCasinoTab;
        public int bountiesCounted, missionsCounted;
        /// <summary>When the debt first reached $0 (DateTime ticks), 0 until then.</summary>
        public long clearedAt;
        public List<DebtEntry> history = new List<DebtEntry>();

        public long PaidTotal => paidBounties + paidMissions + paidCasino + paidDirect;
        /// <summary>Everything ever owed: the bill plus what the casino tab added.</summary>
        public long TotalOwedEver => original + addedCasinoTab;
        /// <summary>0..1: how much of everything owed has been paid off.</summary>
        public float Progress => TotalOwedEver <= 0 ? 1f : Mathf.Clamp01((float)((double)(TotalOwedEver - owed) / TotalOwedEver));
        public bool IsCleared => opened && owed <= 0;
    }

    /// <summary>
    /// The HSC debt: every bounty and story mission / HSC gig the hunter completes pays it down by its payout (their
    /// cash is still paid to the bank as before: the work pays the debt). The casino can add to it (chips on the HSC
    /// tab) or pay it down (chips cashed out to HSC), and the HSC front desk takes direct payments.
    /// See the tracker at the HSC Headquarters front desk.
    /// <code>HscDebt.Owed(NetAccounts.Current)          // what's left
    /// HscDebt.WorkPaid(acc, 50000, DebtSource.Mission, "Mission: Cold Open")</code>
    /// </summary>
    public static class HscDebt
    {
        /// <summary>History lines kept per hunter.</summary>
        public const int HistoryMax = 60;
        public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);

        /// <summary>The debt changed: account, amount (+ paid off / - added), source.</summary>
        public static event Action<NetAccount, long, DebtSource> Changed;
        /// <summary>The debt reached $0.</summary>
        public static event Action<NetAccount> Cleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            Cleared = null;
        }

        // Bounty payouts (your own turn-in or a crew share) pay the debt down. BountyManager clears its events at
        // SubsystemRegistration, so this hooks in after that.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            Bounties.BountyManager.Paid -= OnBountyPaid;
            Bounties.BountyManager.Paid += OnBountyPaid;
        }

        static void OnBountyPaid(Bounties.BountyDefinition def, long amount)
        {
            var acc = NetAccounts.Current;
            if (acc == null || amount <= 0) return;
            WorkPaid(acc, amount, DebtSource.Bounty, "Bounty: " + (def != null ? def.subjectName : "subject"));
        }

        // ------------------------------------------------------------------ reading

        /// <summary>The account's ledger (opened at the full bill the first time it's looked at).</summary>
        public static DebtLedger Ledger(NetAccount a)
        {
            if (a == null) return null;
            a.hscDebt ??= new DebtLedger();
            var l = a.hscDebt;
            l.history ??= new List<DebtEntry>();
            if (!l.opened)
            {
                l.opened = true;
                l.original = StoryContacts.MedicalDebt;
                l.owed = StoryContacts.MedicalDebt;
            }
            return l;
        }

        /// <summary>What the hunter still owes HSC (the full bill when nobody is signed in).</summary>
        public static long Owed(NetAccount a) => a == null ? StoryContacts.MedicalDebt : Ledger(a).owed;
        public static long Owed() => Owed(NetAccounts.Current);
        public static long PaidTotal(NetAccount a) => a == null ? 0 : Ledger(a).PaidTotal;
        public static bool IsCleared(NetAccount a) => a != null && Ledger(a).IsCleared;

        /// <summary>"0.15%" (two decimals under 10%, one above).</summary>
        public static string Percent(float progress)
        {
            float p = progress * 100f;
            if (p > 0f && p < 0.01f) return "<0.01%";
            return p.ToString(p < 10f ? "0.00" : "0.0", CultureInfo.InvariantCulture) + "%";
        }

        public static string SourceName(DebtSource s) => s switch
        {
            DebtSource.Bounty => "Bounties",
            DebtSource.Mission => "Missions & gigs",
            DebtSource.Casino => "Casino",
            DebtSource.Direct => "Direct payments",
            _ => "Casino tab",
        };

        // ------------------------------------------------------------------ paying it down

        /// <summary>
        /// A bounty or mission paid out <paramref name="payout"/>: the same amount comes off the HSC debt (the cash in
        /// the bank isn't touched), and an outstanding bank loan takes its share of the cash (<see cref="Loans.AutoRepay"/>).
        /// </summary>
        public static void WorkPaid(NetAccount a, long payout, DebtSource source, string memo)
        {
            if (a == null || payout <= 0) return;
            try
            {
                var l = Ledger(a);
                if (source == DebtSource.Bounty) l.bountiesCounted++;
                else if (source == DebtSource.Mission) l.missionsCounted++;
                long credited = Credit(a, payout, source, memo, save: false);
                if (credited > 0)
                    GameHUD.HUDFeed.Post("HSC DEBT  -" + Bank.Format(credited), Bank.Format(l.owed) + " left  //  " + Percent(l.Progress) + " paid off", Cyan);
            }
            catch (Exception e) { Debug.LogException(e); }
            try { Loans.AutoRepay(a, payout, source == DebtSource.Bounty ? "bounty" : "mission"); }
            catch (Exception e) { Debug.LogException(e); }
            NetAccounts.MarkChanged();
        }

        /// <summary>
        /// Takes up to <paramref name="amount"/> off the debt (never below $0). Returns what actually came off.
        /// Doesn't touch the bank: callers that charge the hunter do that first (see <see cref="TryPay"/>).
        /// </summary>
        public static long Credit(NetAccount a, long amount, DebtSource source, string memo, bool save = true)
        {
            if (a == null || amount <= 0) return 0;
            var l = Ledger(a);
            long take = Math.Min(amount, Math.Max(0, l.owed));
            if (take <= 0) return 0;
            l.owed -= take;
            switch (source)
            {
                case DebtSource.Bounty: l.paidBounties += take; break;
                case DebtSource.Mission: l.paidMissions += take; break;
                case DebtSource.Casino: l.paidCasino += take; break;
                default: l.paidDirect += take; break;
            }
            Add(l, take, source, memo);
            bool cleared = l.owed <= 0;
            if (cleared && l.clearedAt == 0) l.clearedAt = DateTime.Now.Ticks;
            if (save) NetAccounts.MarkChanged();
            Raise(a, take, source);
            if (cleared) OnCleared(a);
            return take;
        }

        /// <summary>Pays the debt from the hunter's bank balance (the HSC front desk). False + a reason if they can't.</summary>
        public static bool TryPay(NetAccount a, long amount, out string error)
        {
            if (a == null) { error = "Not signed in."; return false; }
            var l = Ledger(a);
            if (l.owed <= 0) { error = "Your account is clear. Nothing to pay."; return false; }
            amount = Math.Min(amount, l.owed);
            if (amount <= 0) { error = "Enter an amount above $0."; return false; }
            if (!Bank.TryWithdraw(a, amount, "HSC // reconstruction debt payment", out error)) return false;
            Credit(a, amount, DebtSource.Direct, "Payment at the HSC front desk");
            return true;
        }

        /// <summary>The casino's HSC tab: adds <paramref name="amount"/> to the debt.</summary>
        public static void AddToTab(NetAccount a, long amount, string memo)
        {
            if (a == null || amount <= 0) return;
            var l = Ledger(a);
            l.owed += amount;
            l.addedCasinoTab += amount;
            Add(l, -amount, DebtSource.CasinoTab, memo);
            NetAccounts.MarkChanged();
            Raise(a, -amount, DebtSource.CasinoTab);
        }

        static void Add(DebtLedger l, long amount, DebtSource source, string memo)
        {
            l.history.Add(new DebtEntry { time = DateTime.Now.Ticks, memo = memo ?? "", amount = amount, source = (int)source, owedAfter = l.owed });
            if (l.history.Count > HistoryMax) l.history.RemoveRange(0, l.history.Count - HistoryMax);
        }

        static void Raise(NetAccount a, long amount, DebtSource source)
        {
            try { Changed?.Invoke(a, amount, source); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnCleared(NetAccount a)
        {
            if (a != NetAccounts.Current) return;
            GameHUD.HUDMessages.Show("HSC DEBT CLEARED  //  your reconstruction account is paid in full", Cyan);
            GameHUD.HUDFeed.Post("DEBT CLEARED", "HSC reconstruction account: $0 owed. You're free and clear.", Cyan);
            DeviceSounds.Success();
            try { Cleared?.Invoke(a); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
